using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// The part of the window that moves it. The game's own one moves a window in units of the game's interface, and when it is let go it moves
    /// everything in the window to them too. On most screens they are not whole pixels, and then neither lines nor text are sharp.
    /// </summary>
    public class Grip : UIDragHandle
    {
        public Action Dropped;
        private Vector3 _mouse, _from;

        protected override void OnMouseDown(UIMouseEventParameter p)
        {
            base.OnMouseDown(p);
            _mouse = Input.mousePosition;
            _from = target.transform.position;
        }

        protected override void OnMouseMove(UIMouseEventParameter p)
        {
            p.Use();
            if ((p.buttons & UIMouseButton.Left) == 0) return;
            // The mouse is always on a whole pixel, so the window stays on them.
            Camera camera = GetUIView().uiCamera;
            target.transform.position = _from + camera.ScreenToWorldPoint(Input.mousePosition) - camera.ScreenToWorldPoint(_mouse);
        }

        protected override void OnMouseUp(UIMouseEventParameter p) { p.Use(); Dropped(); }
    }

    /// <summary>The window with all choices, on five pages. Everything works at once, so the player sees the result behind the window.</summary>
    public class Panel
    {
        public const string RootName = "CS1_BuildAssist_Window";
        private const float Width = 400, Height = 548, Pad = 20, Inner = Width - 2 * Pad, Top = 102, Foot = Height - 94;
        private const float ChoiceLeft = 128, ChoiceHeight = 26, TrackLeft = 24, Track = Inner - 2 * TrackLeft, TrackTop = 31;
        private const float SnapLeft = 136, SnapStep = (Inner - SnapLeft) / 4, SnapRow = 28, BoxSize = 18;
        private const float IconStep = 32, IconPicture = 26, HalfLeft = 188, HalfWidth = Inner - HalfLeft;
        private const float RepeatAfter = 0.4f, RepeatEvery = 0.12f, Dim = 0.35f;
        private const int Numbers = 2;

        /// <summary>The page the player saw last. The window is built again when the screen changes.</summary>
        private static int _page;

        private readonly Controller _controller;
        private readonly UiKit _kit;
        private readonly UIPanel _root;
        private readonly UIPanel[] _pages = new UIPanel[Text.Pages.Length];
        private readonly UIButton[] _tabs = new UIButton[Text.Pages.Length];
        private readonly UISlicedSprite[] _underlines = new UISlicedSprite[Text.Pages.Length];
        private readonly List<Action<Settings>> _refresh = new List<Action<Settings>>();
        private UILabel _help;
        private UIButton _reset;
        private Func<string> _pointed;
        private bool _filling;
        private Action _step;
        private float _stepAt;

        public Panel(Controller controller)
        {
            _controller = controller;
            _kit = new UiKit(1f);
            _root = _kit.Root<UIPanel>(RootName, Width, Height);
            _root.isVisible = false;
            _root.canFocus = true;
            _root.eventMouseWheel += delegate(UIComponent c, UIMouseEventParameter e) { e.Use(); };
            _root.eventKeyDown += CloseOnEscape;
            const float around = UiKit.ShadowSize;
            _kit.Shape(_root, UiKit.Shadow, new Color(0f, 0f, 0f, 0.66f), -around, 8 - around, Width + 2 * around, Height + 2 * around);
            _kit.Shape(_root, UiKit.Sheet, UiKit.Ground, 0, 0, Width, Height);

            BuildHeader();
            BuildTabs();
            BuildToolbar(_pages[0]);
            BuildSnapping(_pages[1]);
            BuildMeasuring(_pages[Numbers]);
            BuildView(_pages[3]);
            BuildProblems(_pages[4]);
            BuildFooter();
            Open(_page);
            Refresh();
        }

        public bool IsOpen { get { return _root.isVisible; } }

        /// <summary>True when the player has chosen another resolution. Everything in the window is drawn for one size.</summary>
        public bool Outdated { get { return _kit.Outdated; } }

        public void Destroy()
        {
            // Unity removes it at the end of the frame, and a new window can be there before that.
            if (_root != null) { _root.isVisible = false; UnityEngine.Object.Destroy(_root.gameObject); }
            _kit.Destroy();
        }

        public void Toggle()
        {
            bool open = !_root.isVisible;
            _root.isVisible = open;
            if (!open) return;
            Place(false);
            Refresh();
            _root.BringToFront();
            _root.Focus();
        }

        /// <summary>True while the player can change how the numbers on the map look.</summary>
        public bool OnNumbers { get { return _root.isVisible && _page == Numbers; } }

        /// <summary>Shows an example beside the window. The real numbers are away while the mouse is on the window.</summary>
        public void Example(Readouts numbers)
        {
            Settings s = _controller.Settings;
            numbers.Begin(Camera.main, s.TextSize, s.Feet);
            numbers.Head(100f, s.Squares);
            numbers.Line(Text.Slope, Unit.Slope, 2.5f, true);
            if (s.AllNumbers)
            {
                numbers.Line(Text.Rise, Unit.Rise, 2.5f, true);
                numbers.Line(Text.Direction, Unit.Compass, 45f, true);
                numbers.Line(Text.AboveSea, Unit.Height, 60f, true);
            }
            numbers.Say(Text.Example);
            numbers.Beside(new Rect(_root.relativePosition.x, _root.relativePosition.y + Top, Width, Height - Top));
            numbers.End();
        }

        /// <summary>Called every frame while the window exists.</summary>
        public void Tick()
        {
            if (_root.isVisible) UiKit.Settle(_root);
            if (_step == null) return;
            if (!Input.GetMouseButton(0)) { _step = null; return; }
            if (Time.realtimeSinceStartup < _stepAt) return;
            _stepAt = Time.realtimeSinceStartup + RepeatEvery;
            _step();
        }

        public void Refresh()
        {
            Settings s = _controller.Settings;
            _filling = true;
            foreach (Action<Settings> show in _refresh) show(s);
            _filling = false;
            _reset.isEnabled = !s.IsRecommended;
            ShowHelp();
        }

        // Building

        private void BuildHeader()
        {
            UIPanel header = _kit.Area(_root, 0, 0, Width, 50);
            Grip drag = UiKit.Add<Grip>(header);
            drag.target = _root;
            // The game would measure the window in the wrong pixels, so the edges of the screen are checked when it is let go.
            drag.constrainToScreen = false;
            _kit.Put(drag, 0, 0, Width, 50);
            drag.Dropped = delegate
            {
                Settings s = _controller.Settings;
                s.HasPosition = true;
                s.WindowX = _root.relativePosition.x;
                s.WindowY = _root.relativePosition.y;
                Place(true);
                _controller.SaveSoon();
            };
            _kit.Label(header, Text.Title, 16, true, UiKit.Light, Pad, 13, 240, 24, UIHorizontalAlignment.Left);
            Explain(_kit.IconButton(header, UiKit.Close, Width - Pad - 21, 13, Toggle), delegate { return Text.CloseHelp; });
        }

        private void BuildTabs()
        {
            UIPanel tabs = _kit.Area(_root, Pad, 50, Inner, 38);
            _kit.Rule(tabs, 0, 36, Inner);
            float left = 0, all = 0;
            float[] wides = new float[_tabs.Length];
            for (int i = 0; i < wides.Length; i++) all += wides[i] = _kit.Measure(Text.Pages[i], 14, false);
            float gap = Mathf.Min(28, (Inner - all) / (wides.Length - 1));
            for (int i = 0; i < _tabs.Length; i++)
            {
                int page = i;
                float wide = wides[i];
                _tabs[i] = _kit.Button(tabs, Text.Pages[i], 14, left - gap / 2, 2, wide + gap, 32, delegate { Open(page); });
                _underlines[i] = _kit.Shape(tabs, UiKit.Bar, UiKit.Accent, left, 35, wide, 2);
                left += wide + gap;
                _pages[i] = _kit.Area(_root, Pad, Top, Inner, Foot - Top);
            }
        }

        private void Open(int page)
        {
            _page = page;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].isVisible = _underlines[i].isVisible = i == page;
                UiKit.ShowIcon(_tabs[i], "");
                UiKit.Ink(_tabs[i], i == page ? UiKit.Light : UiKit.Soft);
            }
        }

        private void BuildToolbar(UIPanel page)
        {
            UIPanel part = Section(page, 248, Text.LargerToolbar, ToolbarHelp, delegate(Settings s) { return s.OwnToolbar; }, delegate(Settings s, bool on) { s.OwnToolbar = on; });
            string[] rows = new string[Layout.MostRows];
            for (int i = 0; i < rows.Length; i++) rows[i] = (i + 1).ToString();
            Choice(part, 4, Text.Rows, false, rows, delegate(Settings s) { return s.Rows - 1; }, delegate(Settings s, int i) { s.Rows = i + 1; }, delegate { return Text.RowsHelp; });
            Slider(part, 40, Text.Columns, Layout.GameColumns, 1, "{0}", delegate { return _controller.MostColumns; }, delegate(Settings s) { return s.Columns; },
                // At the end of the slider the toolbar is as wide as recommended, only the screen is not.
                delegate(Settings s, int v) { s.Columns = v == _controller.MostColumns ? Math.Max(v, new Settings().Columns) : v; },
                delegate { return string.Format(Text.ColumnsHelp, _controller.MostColumns); });
            Slider(part, 88, Text.Size, Layout.SmallestSize, Layout.SizeStep, "{0}%", delegate { return Layout.LargestSize; }, delegate(Settings s) { return s.Size; }, delegate(Settings s, int v) { s.Size = v; },
                delegate { return Text.SizeHelp; });
            Slider(part, 136, Text.Background, 0, 10, "{0}%", delegate { return 100; }, delegate(Settings s) { return s.Background; }, delegate(Settings s, int v) { s.Background = v; },
                delegate { return Text.BackgroundHelp; });
            Switch(part, 184, Text.Tooltips, 14, false, delegate { return Text.TooltipsHelp; }, delegate(Settings s) { return s.ClearTooltips; }, delegate(Settings s, bool on) { s.ClearTooltips = on; });

            _kit.Rule(page, 0, 252, Inner);
            Switch(page, 264, Text.RoadTabs, 15, true, delegate { return Text.RoadTabsHelp; }, delegate(Settings s) { return s.RoadTabs; }, delegate(Settings s, bool on) { s.RoadTabs = on; });
            Under(page, 290, delegate { return Text.RoadTabsLine; });
        }

        /// <summary>The button that opens this window goes away with the rest of the toolbar.</summary>
        private string ToolbarHelp()
        {
            string key = _controller.Settings.OpenKey;
            return key == Shortcuts.Off ? Text.ToolbarNoKeyHelp : string.Format(Text.ToolbarHelp, key);
        }

        private void BuildSnapping(UIPanel page)
        {
            UIPanel part = Section(page, 164, Text.RememberSnapping, delegate { return Text.SnappingHelp; }, delegate(Settings s) { return s.OwnSnapping; }, delegate(Settings s, bool on) { s.OwnSnapping = on; });
            for (int f = 0; f < Snaps.Flags.Length; f++) _kit.Label(part, Text.Snaps[f], 12.5f, false, UiKit.Soft, SnapLeft + f * SnapStep, 0, SnapStep, 20, UIHorizontalAlignment.Center);
            for (int k = 0; k < Snaps.Kinds; k++)
            {
                float top = 22 + k * SnapRow;
                _kit.Label(part, Text.Kinds[k], 14, false, UiKit.Light, 0, top, SnapLeft, SnapRow, UIHorizontalAlignment.Left);
                for (int f = 0; f < Snaps.Flags.Length; f++) SnapBox(part, (Kind)k, f, SnapLeft + f * SnapStep, top);
            }

            _kit.Rule(page, 0, 180, Inner);
            string[] steps = new string[Settings.AngleSteps.Length];
            for (int i = 0; i < steps.Length; i++) steps[i] = Settings.AngleSteps[i] == 0 ? Text.NoSteps : Settings.AngleSteps[i] + "\u00b0";
            Choice(page, 192, Text.AngleSteps, true, steps, delegate(Settings s) { return Array.IndexOf(Settings.AngleSteps, s.AngleStep); }, delegate(Settings s, int i) { s.AngleStep = Settings.AngleSteps[i]; }, delegate { return Text.StepsHelp; });
            Under(page, 220, delegate(Settings s) { return string.Format(Text.StepsLine, s.StepKey); });
        }

        private void SnapBox(UIComponent part, Kind kind, int index, float x, float y)
        {
            int flag = Snaps.Flags[index];
            UIButton b = _kit.Button(part, "", 12, x, y, SnapStep, SnapRow, delegate { _controller.Change(delegate(Settings s) { s.SetSnap(kind, s.Snap(kind) ^ flag); }); });
            UiKit.ShowIcon(b, "");
            CheckBox(b, (SnapStep - BoxSize) / 2, delegate(Settings s) { return (s.Snap(kind) & flag) != 0; });
            Explain(b, delegate { return string.Format(Text.SnapsHelp[index], Text.Kinds[(int)kind]); });
        }

        /// <summary>A small box with its name beside it, half as wide as the page.</summary>
        private void Box(UIComponent page, bool right, float y, string title, Func<Settings, bool> get, Action<Settings, bool> set, string help)
        {
            UIButton b = _kit.Button(page, "", 12, right ? HalfLeft : 0, y, HalfWidth, SnapRow, delegate { _controller.Change(delegate(Settings s) { set(s, !get(s)); }); });
            UiKit.ShowIcon(b, "");
            CheckBox(b, 0, get);
            _kit.Label(b, title, 14, false, UiKit.Light, BoxSize + 10, 0, HalfWidth - BoxSize - 10, SnapRow, UIHorizontalAlignment.Left);
            Explain(b, delegate { return help; });
        }

        /// <summary>The box in a button, with a check mark while it is on.</summary>
        private void CheckBox(UIButton b, float left, Func<Settings, bool> get)
        {
            float top = (SnapRow - BoxSize) / 2, icon = (BoxSize - UiKit.IconSize) / 2;
            UISlicedSprite box = _kit.Shape(b, UiKit.Thin, UiKit.Line, left, top, BoxSize, BoxSize);
            UISlicedSprite check = _kit.Shape(b, UiKit.Check, UiKit.Ground, left + icon, top + icon, UiKit.IconSize, UiKit.IconSize);
            bool over = false;
            Action<Settings> show = delegate(Settings s)
            {
                bool on = get(s);
                box.spriteName = on ? UiKit.Box : UiKit.Thin;
                UiKit.Paint(box, on ? UiKit.Accent : over ? UiKit.Soft : UiKit.Line);
                check.isVisible = on;
            };
            _refresh.Add(show);
            b.eventMouseEnter += delegate { over = true; show(_controller.Settings); };
            b.eventMouseLeave += delegate { over = false; show(_controller.Settings); };
        }

        private void BuildMeasuring(UIPanel page)
        {
            Switch(page, 0, Text.Measures, 15, true, delegate { return Text.MeasuresHelp; }, delegate(Settings s) { return s.Measure; }, delegate(Settings s, bool on) { s.Measure = on; });
            Under(page, 26, delegate { return Text.MeasuresLine; });
            Switch(page, 56, Text.Ruler, 15, true, delegate { return Text.RulerHelp; }, delegate(Settings s) { return s.Ruler; }, delegate(Settings s, bool on) { s.Ruler = on; });
            Under(page, 82, RulerLine);

            // For both of them.
            _kit.Rule(page, 0, 114, Inner);
            UIPanel part = _kit.Area(page, 0, 126, Inner, 180);
            Dimmed(part, delegate(Settings s) { return s.Measure || s.Ruler; });
            Choice(part, 0, Text.Units, false, Text.UnitNames, delegate(Settings s) { return s.Feet ? 1 : 0; }, delegate(Settings s, int i) { s.Feet = i == 1; }, delegate { return Text.UnitsHelp; });
            Choice(part, 32, Text.More, false, Text.MoreNames, delegate(Settings s) { return s.AllNumbers ? 1 : 0; }, delegate(Settings s, int i) { s.AllNumbers = i == 1; }, delegate { return Text.MoreHelp; });
            Switch(part, 66, Text.Angles, 14, false, delegate { return Text.AnglesHelp; }, delegate(Settings s) { return s.Angles; }, delegate(Settings s, bool on) { s.Angles = on; });
            Switch(part, 94, Text.Cells, 14, false, delegate { return Text.CellsHelp; }, delegate(Settings s) { return s.Squares; }, delegate(Settings s, bool on) { s.Squares = on; });
            Slider(part, 128, Text.TextSize, Settings.SmallestText, Settings.TextStep, "{0}%", delegate { return Settings.LargestText; }, delegate(Settings s) { return s.TextSize; }, delegate(Settings s, int v) { s.TextSize = v; },
                delegate { return Text.TextSizeHelp; });
        }

        private void BuildView(UIPanel page)
        {
            Choice(page, 0, Text.Contours, false, Text.ShowNames, delegate(Settings s) { return s.Contours; }, delegate(Settings s, int i) { s.Contours = i; }, delegate { return Text.ContoursHelp; });
            Choice(page, 34, Text.Zones, false, Text.ShowNames, delegate(Settings s) { return s.Zones; }, delegate(Settings s, int i) { s.Zones = i; }, delegate { return Text.ZonesHelp; });
            Choice(page, 68, Text.Districts, false, Text.ShowNames, delegate(Settings s) { return s.Districts; }, delegate(Settings s, int i) { s.Districts = i; }, delegate { return Text.DistrictsHelp; });
            _kit.Rule(page, 0, 110, Inner);
            const float top = 122, row = 32;
            Box(page, false, top, Text.RoadNames, delegate(Settings s) { return s.RoadNames; }, delegate(Settings s, bool on) { s.RoadNames = on; }, Text.RoadNamesHelp);
            Box(page, false, top + row, Text.DistrictNames, delegate(Settings s) { return s.DistrictNames; }, delegate(Settings s, bool on) { s.DistrictNames = on; }, Text.DistrictNamesHelp);
            Box(page, false, top + 2 * row, Text.DistrictIcons, delegate(Settings s) { return s.DistrictIcons; }, delegate(Settings s, bool on) { s.DistrictIcons = on; }, Text.DistrictIconsHelp);
            Box(page, false, top + 3 * row, Text.Borders, delegate(Settings s) { return s.Borders; }, delegate(Settings s, bool on) { s.Borders = on; }, Text.BordersHelp);
            Box(page, false, top + 4 * row, Text.Buildings, delegate(Settings s) { return s.Buildings; }, delegate(Settings s, bool on) { s.Buildings = on; }, Text.BuildingsHelp);
            Box(page, false, top + 5 * row, Text.ZoneGrid, delegate(Settings s) { return s.ZoneGrid; }, delegate(Settings s, bool on) { s.ZoneGrid = on; }, Text.ZoneGridHelp);
            Box(page, true, top, Text.ZoneColors, delegate(Settings s) { return s.ZoneColors; }, delegate(Settings s, bool on) { s.ZoneColors = on; }, Text.ZoneColorsHelp);
            Box(page, true, top + row, Text.ToolColors, delegate(Settings s) { return s.ToolColors; }, delegate(Settings s, bool on) { s.ToolColors = on; }, Text.ToolColorsHelp);
            Box(page, true, top + 2 * row, Text.ToolText, delegate(Settings s) { return s.ToolText; }, delegate(Settings s, bool on) { s.ToolText = on; }, Text.ToolTextHelp);
            Box(page, true, top + 3 * row, Text.ToolLengths, delegate(Settings s) { return s.ToolLengths; }, delegate(Settings s, bool on) { s.ToolLengths = on; }, Text.ToolLengthsHelp);
            Box(page, true, top + 4 * row, Text.InfoViews, delegate(Settings s) { return s.InfoViews; }, delegate(Settings s, bool on) { s.InfoViews = on; }, Text.InfoViewsHelp);
            Box(page, true, top + 5 * row, Text.DarkInfoViews, delegate(Settings s) { return s.DarkInfoViews; }, delegate(Settings s, bool on) { s.DarkInfoViews = on; }, Text.DarkInfoViewsHelp);
            Box(page, false, top + 6 * row, Text.Chirper, delegate(Settings s) { return s.Chirper; }, delegate(Settings s, bool on) { s.Chirper = on; }, Text.ChirperHelp);
        }

        private void BuildProblems(UIPanel page)
        {
            UIPanel part = Section(page, 320, Text.ProblemIcons, ProblemsHelp, delegate(Settings s) { return s.ProblemIcons; }, delegate(Settings s, bool on) { s.ProblemIcons = on; });
            List<ProblemIcons.Kind> kinds = ProblemIcons.All();
            UITextureAtlas pictures = ProblemIcons.Atlas;
            int across = (int)(Inner / IconStep);
            for (int i = 0; i < kinds.Count; i++) ProblemBox(part, kinds[i], pictures, (Inner - across * IconStep) / 2 + i % across * IconStep, i / across * IconStep);
            if (kinds.Count == 0) _kit.Label(part, Text.NoPictures, 14, false, UiKit.Soft, 0, 0, Inner, 24, UIHorizontalAlignment.Left);
            Choice(part, 226, Text.Serious, false, Text.SeriousNames, delegate(Settings s) { return s.HideSerious ? 0 : 1; }, delegate(Settings s, int i) { s.HideSerious = i == 0; }, delegate { return Text.SeriousHelp; });
            Wide(part, 0, Text.ShowAll, Text.ShowAllHelp, 0, 0);
            Wide(part, HalfLeft, Text.HideAll, Text.HideAllHelp, Problems.AllFirst, Problems.AllSecond);
        }

        private string ProblemsHelp()
        {
            string key = _controller.Settings.IconsKey;
            return key == Shortcuts.Off ? Text.ProblemIconsNoKeyHelp : string.Format(Text.ProblemIconsHelp, key);
        }

        /// <summary>The game's own picture of a problem, dimmed while the player hides it.</summary>
        private void ProblemBox(UIComponent part, ProblemIcons.Kind kind, UITextureAtlas pictures, float x, float y)
        {
            UIButton b = _kit.Button(part, "", 12, x, y, IconStep, IconStep, delegate { _controller.Change(delegate(Settings s) { s.Hide(kind.Index, !s.Hides(kind.Index)); }); });
            UISprite picture = UiKit.Add<UISprite>(b);
            picture.atlas = pictures;
            picture.spriteName = kind.Icon;
            picture.isInteractive = false;
            _kit.Put(picture, (IconStep - IconPicture) / 2, (IconStep - IconPicture) / 2, IconPicture, IconPicture);
            _refresh.Add(delegate(Settings s) { picture.opacity = s.Hides(kind.Index) ? 0.2f : 1f; });
            Explain(b, delegate { return ProblemHelp(kind.Title, _controller.Settings.Hides(kind.Index)); });
        }

        /// <summary>One of the game's names is so long that there is only room for the name.</summary>
        public static string ProblemHelp(string title, bool hidden)
        {
            if (title.Length > 70) return hidden ? string.Format(Text.HiddenProblemHelp, title) : title;
            return string.Format(hidden ? Text.ShowProblemHelp : Text.HideProblemHelp, title);
        }

        /// <summary>A button that hides exactly these kinds of problems.</summary>
        private void Wide(UIComponent part, float x, string title, string help, long first, long second)
        {
            _kit.Shape(part, UiKit.Thin, UiKit.Line, x, 257, HalfWidth, 26);
            UIButton b = _kit.Button(part, title, 13, x, 257, HalfWidth, 26, delegate { _controller.Change(delegate(Settings s) { s.HiddenProblems = first; s.HiddenProblems2 = second; }); });
            UiKit.Ink(b, UiKit.Light);
            Explain(b, delegate { return help; });
        }

        private static string RulerLine(Settings s)
        {
            if (s.RulerKey == Shortcuts.Off) return s.OwnToolbar ? Text.RulerButtonLine : Text.RulerNoKeyLine;
            return string.Format(s.OwnToolbar ? Text.RulerLine : Text.RulerKeyLine, s.RulerKey);
        }

        private void BuildFooter()
        {
            UIPanel footer = _kit.Area(_root, Pad, Foot, Inner, Height - Foot);
            _kit.Rule(footer, 0, 0, Inner);
            _help = _kit.Label(footer, "", 12, false, UiKit.Soft, 0, 10, Inner, 34, UIHorizontalAlignment.Left);
            _kit.Shape(footer, UiKit.Thin, UiKit.Line, 0, 48, Inner, 30);
            _reset = _kit.Button(footer, Text.Reset, 13, 0, 48, Inner, 30, delegate { _controller.Change(delegate(Settings s) { s.Reset(); }); });
            UiKit.Ink(_reset, UiKit.Light);
            Explain(_reset, delegate { return _controller.Settings.IsRecommended ? Text.AlreadyRecommended : Text.ResetHelp; });
        }

        /// <summary>A headline with a switch at the top of a page, and room below it that is dimmed while the switch is off.</summary>
        private UIPanel Section(UIPanel page, float high, string title, Func<string> help, Func<Settings, bool> get, Action<Settings, bool> set)
        {
            Switch(page, 0, title, 15, true, help, get, set);
            UIPanel part = _kit.Area(page, 0, 30, Inner, high - 30);
            Dimmed(part, get);
            return part;
        }

        /// <summary>What belongs to something that is off can still be read, but not changed.</summary>
        private void Dimmed(UIPanel part, Func<Settings, bool> on) { _refresh.Add(delegate(Settings s) { part.isEnabled = on(s); part.opacity = on(s) ? 1f : Dim; }); }

        /// <summary>A quiet line under a headline.</summary>
        private void Under(UIComponent parent, float y, Func<Settings, string> text)
        {
            UILabel line = _kit.Label(parent, "", 12.5f, false, UiKit.Soft, 0, y, Inner, 20, UIHorizontalAlignment.Left);
            _refresh.Add(delegate(Settings s) { line.text = text(s); });
        }

        private void Switch(UIComponent parent, float y, string title, float size, bool bold, Func<string> help, Func<Settings, bool> get, Action<Settings, bool> set)
        {
            const float tall = 24, knob = 12;
            // The whole line can be clicked.
            UIButton b = _kit.Button(parent, "", 12, 0, y, Inner, tall, delegate { _controller.Change(delegate(Settings s) { set(s, !get(s)); }); });
            UiKit.ShowIcon(b, "");
            _kit.Label(b, title, size, bold, UiKit.Light, 0, 0, Inner - UiKit.PillWidth - 10, tall, UIHorizontalAlignment.Left);
            const float left = Inner - UiKit.PillWidth, top = (tall - UiKit.PillHeight) / 2, inset = (UiKit.PillHeight - knob) / 2;
            UISlicedSprite pill = _kit.Shape(b, UiKit.Pill, UiKit.Chosen, left, top, UiKit.PillWidth, UiKit.PillHeight);
            UISlicedSprite dot = _kit.Shape(b, UiKit.Dot, UiKit.Soft, left + inset, top + inset, knob, knob);
            _refresh.Add(delegate(Settings s)
            {
                bool on = get(s);
                UiKit.Paint(pill, on ? UiKit.Accent : UiKit.Chosen);
                UiKit.Paint(dot, on ? UiKit.Ground : UiKit.Soft);
                _kit.Put(dot, on ? Inner - inset - knob : left + inset, top + inset, knob, knob);
            });
            Explain(b, help);
        }

        /// <summary>A few names side by side, with one of them chosen.</summary>
        private void Choice(UIComponent parent, float y, string title, bool headline, string[] names, Func<Settings, int> get, Action<Settings, int> set, Func<string> help)
        {
            UIPanel row = _kit.Area(parent, 0, y, Inner, ChoiceHeight);
            Explain(row, help);
            _kit.Label(row, title, headline ? 15 : 14, headline, UiKit.Light, 0, 0, ChoiceLeft, ChoiceHeight, UIHorizontalAlignment.Left);
            _kit.Shape(row, UiKit.Thin, UiKit.Line, ChoiceLeft, 0, Inner - ChoiceLeft, ChoiceHeight);
            float wide = (Inner - ChoiceLeft - 4) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int mine = i;
                UIButton b = _kit.Button(row, names[i], 12.5f, ChoiceLeft + 2 + i * wide, 2, wide, ChoiceHeight - 4, delegate { _controller.Change(delegate(Settings s) { set(s, mine); }); });
                Explain(b, help);
                _refresh.Add(delegate(Settings s) { UiKit.Choose(b, get(s) == mine); });
            }
        }

        private void Slider(UIComponent parent, float y, string title, int min, int step, string format, Func<int> max, Func<Settings, int> get, Action<Settings, int> set, Func<string> help)
        {
            UIPanel block = _kit.Area(parent, 0, y, Inner, 44);
            Explain(block, help);
            _kit.Label(block, title, 14, false, UiKit.Light, 0, 0, 220, 20, UIHorizontalAlignment.Left);
            UILabel value = _kit.Label(block, "", 13, false, UiKit.Light, Inner - 60, 0, 60, 20, UIHorizontalAlignment.Right);
            Action<int> move = delegate(int v)
            {
                v = Mathf.Clamp(v, min, max());
                if (v != Mathf.Min(get(_controller.Settings), max())) _controller.Change(delegate(Settings s) { set(s, v); });
            };
            Stepper(block, UiKit.Less, -7, delegate { move(Mathf.Min(get(_controller.Settings), max()) - step); });
            Stepper(block, UiKit.More, Inner - 17, delegate { move(get(_controller.Settings) + step); });
            _kit.Shape(block, UiKit.Bar, UiKit.Line, TrackLeft, TrackTop - 1, Track, 2);
            UISlicedSprite fill = _kit.Shape(block, UiKit.Bar, UiKit.Soft, TrackLeft, TrackTop - 1, Track, 2);

            UISlider slider = UiKit.Add<UISlider>(block);
            slider.atlas = _kit.Atlas;
            _kit.Put(slider, TrackLeft, TrackTop - 11, Track, 22);
            slider.minValue = min;
            slider.maxValue = Mathf.Max(max(), min + step);
            slider.stepSize = step;
            // The wheel and the arrow keys belong to the camera.
            slider.enableMouseWheel = false;
            // The dark ring keeps the knob apart from the line below it.
            UISlicedSprite thumb = _kit.Shape(slider, UiKit.Dot, UiKit.Ground, 0, 3, 16, 16);
            _kit.Shape(thumb, UiKit.Dot, UiKit.Light, 2.5f, 2.5f, 11, 11);
            // At the ends half of the knob is outside the slider, and that half can be grabbed too.
            thumb.isInteractive = true;
            slider.thumbObject = thumb;
            slider.eventValueChanged += delegate(UIComponent c, float v) { if (!_filling) move(Mathf.RoundToInt(v)); };
            _refresh.Add(delegate(Settings s)
            {
                int most = max(), now = Mathf.Min(get(s), most);
                value.text = string.Format(format, now);
                // On a small screen there may be nothing to choose between, and the game's slider cannot start and end at the same place.
                slider.isEnabled = most > min;
                float end = Mathf.Max(most, min + step);
                // The knob moves with the value, but not when only the end of the slider moves.
                if (slider.maxValue != end) { slider.maxValue = end; slider.value = min; }
                slider.value = now;
                float share = (now - min) / (end - min);
                _kit.Put(fill, TrackLeft, TrackTop - 1, Mathf.Max(1f, 8 + share * (Track - 16)), 2);
            });
        }

        /// <summary>A button that moves a slider one step, and keeps going while it is held.</summary>
        private void Stepper(UIComponent block, string icon, float x, Action step)
        {
            UIButton b = _kit.IconButton(block, icon, x, TrackTop - 12, null);
            b.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter e)
            {
                if ((e.buttons & UIMouseButton.Left) == 0) return;
                _step = step;
                _stepAt = Time.realtimeSinceStartup + RepeatAfter;
                step();
            };
        }

        // Help at the bottom

        private void Explain(UIComponent c, Func<string> text)
        {
            // A part inside another one gets the event first and uses it up, so its own help wins.
            c.eventMouseEnter += delegate(UIComponent x, UIMouseEventParameter e) { e.Use(); _pointed = text; ShowHelp(); };
            c.eventMouseLeave += delegate(UIComponent x, UIMouseEventParameter e) { e.Use(); _pointed = null; ShowHelp(); };
        }

        /// <summary>A problem stays until it is gone, except while the mouse points at something.</summary>
        private void ShowHelp()
        {
            string problem = _controller.Problem;
            _help.text = _pointed != null ? _pointed() : problem ?? Text.Help;
            _help.textColor = _pointed == null && problem != null ? UiKit.Accent : UiKit.Soft;
        }

        // The place on the screen

        /// <summary>Just above the right end of the toolbar, or where the player has moved it. Always inside the screen.</summary>
        private void Place(bool moved)
        {
            Settings s = _controller.Settings;
            Vector2 screen = UIView.GetAView().GetScreenResolution(), at;
            Vector2? corner = _controller.ToolbarCorner;
            if (moved || s.HasPosition) at = new Vector2(s.WindowX, s.WindowY);
            else if (corner.HasValue) at = corner.Value - new Vector2(Width, Height + 12);
            else at = new Vector2(screen.x - Width - 20, 100);
            UiKit.Stand(_root, new Vector2(Mathf.Clamp(at.x, 0, Mathf.Max(0, screen.x - Width)), Mathf.Clamp(at.y, 0, Mathf.Max(0, screen.y - Height))));
        }

        private void CloseOnEscape(UIComponent c, UIKeyEventParameter e)
        {
            if (e.keycode != KeyCode.Escape || !_root.isVisible) return;
            e.Use();
            Toggle();
        }
    }
}
