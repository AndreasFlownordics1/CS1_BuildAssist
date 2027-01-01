using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ColossalFramework.UI;
using CS1BuildAssist;
using ICities;
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>Uses the window with the settings the way a player would.</summary>
    public class WindowTest : BenchTest
    {
        protected override IEnumerator Play()
        {
            yield return StartMod();
            yield return OpenPage(0);
            yield return OpenAndClose();
            yield return Pages();
            CheckHelp();
            yield return Turn(0);
            yield return TheToolbar();
            yield return Switches();
            yield return Turn(1);
            yield return Snapping();
            yield return Turn(2);
            yield return Measuring();
            yield return Turn(3);
            yield return OnTheMap();
            yield return Turn(4);
            yield return Icons();
            yield return Turn(2);
            yield return Options();
            yield return Reset();
            yield return Move();
            yield return Resize();
            yield return Problem();
        }

        private UIPanel Root { get { return UIView.Find<UIPanel>(Panel.RootName); } }
        private bool IsOpen { get { return Root != null && Root.isVisible; } }
        private IEnumerator Turn(int page) { return Click(Button(Text.Pages[page])); }
        private UIComponent Gear { get { return UIView.Find("CS1_BuildAssist_Open"); } }

        private UILabel Label(string text) { foreach (UILabel l in All<UILabel>(Root)) if (l.text == text) return l; throw new Exception("The window does not say: " + text); }
        private bool Says(string text) { foreach (UILabel l in All<UILabel>(Root)) if (l.text == text) return true; return false; }
        private UIButton Button(string text) { foreach (UIButton b in All<UIButton>(Root)) if (b.text == text) return b; throw new Exception("The window has no button called " + text); }
        private UISlider Slider(string name) { return Label(name).parent.GetComponentInChildren<UISlider>(); }

        private UIButton Icon(string name, string icon)
        {
            foreach (UIButton b in All<UIButton>(Label(name).parent)) if (b.normalFgSprite == icon) return b;
            throw new Exception(name + " has no " + icon);
        }

        /// <summary>A switch or a headline is one wide button with the text on it.</summary>
        private UIButton Switch(string name) { foreach (UILabel l in All<UILabel>(Root)) if (l.text == name && l.parent is UIButton) return (UIButton)l.parent; throw new Exception("There is no switch called " + name); }

        private IEnumerator OpenAndClose()
        {
            Check(!IsOpen, "the window starts closed");
            yield return Click(Gear);
            Check(IsOpen, "the button on the toolbar opens it");
            Rect r = Place(Root);
            Check(r.xMin >= 0 && r.yMin >= 0 && r.yMax <= Place(Tabs).yMin && Mathf.Abs(r.xMax - Place(Area).xMax) < 1f, "it stands on the right end of the toolbar: " + r + " and " + Place(Area));
            yield return Click(Gear);
            Check(!IsOpen, "the same button closes it");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            Check(IsOpen, "the shortcut opens it");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            Check(!IsOpen, "and closes it");
            yield return Shortcut(KeyCode.B);
            Check(!IsOpen, "B alone does nothing");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            yield return Key(KeyCode.Escape);
            Check(!IsOpen, "Esc closes it");
            // While the player types, letters are letters.
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
            Page.Find<UITextField>("SearchTextField").Focus();
            yield return Frames(2);
            yield return Shortcut(KeyCode.T);
            Check(!Mod.Folded, "T in the search field does not fold the toolbar");
            Page.Find<UITextField>("SearchTextField").Unfocus();
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
            yield return Click(Gear);
            Check(IsOpen, "the window is open for the rest");
        }

        private IEnumerator Pages()
        {
            string[] first = { Text.LargerToolbar, Text.RememberSnapping, Text.Measures, Text.Contours, Text.ProblemIcons };
            for (int i = 0; i < first.Length; i++)
            {
                yield return Turn(i);
                string others = "";
                for (int k = 0; k < first.Length; k++) if (Says(first[k]) != (k == i)) others += " " + first[k];
                Check(others == "", "one page at a time: " + Text.Pages[i] + others);
                CheckTexts("the page " + Text.Pages[i]);
                yield return PointAway();
                yield return Shoot("1 " + Text.Pages[i]);
            }
            yield return Turn(2);
            yield return Click(Gear);
            yield return Click(Gear);
            Check(Says(Text.Measures), "it opens on the page the player saw last");
            yield return Click(Icon(Text.TextSize, UiKit.More));
            yield return Key(KeyCode.Escape);
            Check(!IsOpen, "Esc closes it after a click in it too");
            yield return Frames(2);
            Check(OnCard == "", "and the example goes with it: " + OnCard);
            yield return Click(Gear);
            yield return Click(Icon(Text.TextSize, UiKit.Less));
            yield return PointAway();
        }

        /// <summary>The game cuts off text that is too wide or too tall.</summary>
        private void CheckTexts(string when)
        {
            string cut = "";
            Rect all = Place(Root);
            foreach (UILabel l in All<UILabel>(Root)) if (!Fits(l, l.text)) cut += " | " + l.text;
            foreach (UIButton b in All<UIButton>(Root)) if (!Fits(b, b.text)) cut += " | " + b.text;
            foreach (UIComponent c in All<UIComponent>(Root))
            {
                Rect r = Place(c);
                bool shadow = c is UISlicedSprite && ((UISlicedSprite)c).spriteName == UiKit.Shadow;
                if (!shadow && (r.xMin < all.xMin - 0.6f || r.xMax > all.xMax + 0.6f || r.yMin < all.yMin - 0.6f || r.yMax > all.yMax + 0.6f)) cut += " | " + c.GetType().Name + " at " + r;
            }
            Check(cut == "", when + " has room for everything in it" + cut);
        }

        /// <summary>Tries everything that can be said at the bottom.</summary>
        private void CheckHelp()
        {
            UILabel help = Label(Text.Help);
            List<string> texts = new List<string>();
            foreach (FieldInfo f in typeof(Text).GetFields()) if (f.Name.EndsWith("Help") && f.FieldType == typeof(string)) texts.Add(string.Format((string)f.GetRawConstantValue(), "Ctrl+Shift+B"));
            foreach (string s in Text.SnapsHelp) foreach (string k in Text.Kinds) texts.Add(string.Format(s, k));
            texts.Add(Text.AlreadyRecommended);
            texts.Add(string.Format(Text.OldMod, "Sane Snapping Settings"));
            OldMods all = new OldMods();
            foreach (string old in new string[] { "YetAnotherToolbar", "BetterRoadToolbar", "SaneSnappingSettings", "MeasureIt", "PrecisionEngineering" }) all.Notice(old);
            texts.Add(string.Format(Text.ManyOldMods, all.Names));
            texts.Add(string.Format(Text.ManyOldMods, string.Format(Text.AndMore, "Yet Another Toolbar, Better Road Toolbar, Sane Snapping Settings, Precision Engineering", 3)));
            texts.Add(string.Format(Text.ProblemIconsHelp, "Ctrl+Shift+N"));
            foreach (ProblemIcons.Kind k in ProblemIcons.All()) foreach (bool hidden in new bool[] { false, true }) texts.Add(Panel.ProblemHelp(k.Title, hidden));
            texts.Add(string.Format(Text.OldMods, "Yet Another Toolbar, Sane Snapping Settings, Precision Engineering"));
            foreach (string part in new string[] { Text.Toolbar, Text.RoadTabs, Text.Snapping, Text.Measures, Text.AngleSteps, Text.Ruler, Text.View, Text.ProblemIcons }) texts.Add(string.Format(Text.Broken, part));
            string cut = "";
            foreach (string t in texts) if (!Fits(help, t)) cut += "\n    " + t;
            Check(texts.Count > 40 && cut == "", "every text fits at the bottom" + cut);
        }

        private IEnumerator TheToolbar()
        {
            yield return Point(Button("3"));
            Check(Says(Text.RowsHelp), "pointing at something tells what it does");
            yield return Click(Button("3"));
            Check(Now.Rows == 3, "three rows");
            CheckPage("three rows");
            yield return PointAway();
            Check(Says(Text.Help), "the usual help comes back");
            yield return Shoot("2 three rows");
            yield return Click(Button("2"));
            Check(Now.Rows == 2, "two rows");

            int most = Mod.MostColumns;
            Note("There is room for " + most + " columns.");
            yield return Drag(Slider(Text.Columns), 0.02f);
            Check(Now.Columns == 7, "the slider goes to 7 columns: " + Now.Columns);
            CheckPage("7 columns");
            yield return Click(Icon(Text.Columns, UiKit.More));
            Check(Now.Columns == 8, "plus moves one step: " + Now.Columns);
            yield return Drag(Slider(Text.Columns), 0.99f);
            Check(Now.Columns == Mathf.Max(12, most), "the end of the slider is as many as there is room for: " + Now.Columns);
            Check(Says(string.Format(Text.ColumnsHelp, most)), "and the help says how many");
            CheckPage("all columns");
            Check(Now.IsRecommended == (most <= 12), "which is what is recommended on an ordinary screen");

            yield return Click(Icon(Text.Size, UiKit.More));
            Check(Now.Size == 105 && Says("105%"), "one step larger: " + Now.Size);
            yield return Point(Icon(Text.Size, UiKit.Less));
            yield return Press(true);
            yield return Wait(1f);
            yield return Press(false);
            int held = Now.Size;
            Check(held <= 90 && held >= 60, "holding minus keeps going: " + held);
            yield return Wait(0.4f);
            Check(Now.Size == held, "and stops when it is let go");
            CheckPage("a smaller toolbar");
            CheckKnobs();
            yield return Shoot("3 smaller");
            yield return Drag(Slider(Text.Size), 0.5f);
            Check(Now.Size == 90, "the middle of the slider is 90%: " + Now.Size);
            yield return Drag(Slider(Text.Background), 0.5f);
            Check(Now.Background == 50, "half a background: " + Now.Background);
            yield return PointAway();
            yield return Shoot("4 half a background");
        }

        /// <summary>Each knob is where its value is, also when the end of the slider has moved.</summary>
        private void CheckKnobs()
        {
            string wrong = "";
            foreach (UISlider s in All<UISlider>(Root))
            {
                Rect track = Place(s);
                float at = track.xMin + (s.value - s.minValue) / (s.maxValue - s.minValue) * track.width, knob = Place(s.thumbObject).center.x;
                if (Mathf.Abs(at - knob) > 1f) wrong += " " + s.value + " of " + s.maxValue + " is at " + knob + " and not " + at;
            }
            Check(wrong == "", "the knobs are in the right place" + wrong);
        }

        private IEnumerator Drag(UISlider slider, float to)
        {
            // The outer part of the knob, where a hurried player would grab it.
            yield return Point(slider.thumbObject, slider.value > (slider.minValue + slider.maxValue) / 2f ? 0.8f : 0.2f, 0.5f);
            yield return Press(true);
            yield return Point(slider, (to + 0.5f) / 2f, 0.5f);
            yield return Point(slider, to, 0.5f);
            yield return Press(false);
        }

        private IEnumerator Switches()
        {
            yield return Click(Switch(Text.Tooltips));
            Check(!Now.ClearTooltips, "the switch for tooltips");
            yield return Click(Switch(Text.RoadTabs));
            Check(!Now.RoadTabs && Tabs.childCount == 10, "the switch for road tabs");
            yield return Click(Switch(Text.RoadTabs));
            Check(Now.RoadTabs && Tabs.childCount == 15, "and back");
            yield return Click(Switch(Text.LargerToolbar));
            Check(!Now.OwnToolbar && Mathf.Abs(Place(Area).width - 859f) < 0.1f && !Gear.isVisible, "the switch for the toolbar gives the game's own: " + Place(Area));
            Check(IsOpen, "and the window stays");
            int rows = Now.Rows;
            yield return Click(Button("4"));
            yield return Click(Slider(Text.Size), 0.9f, 0.5f);
            Check(Now.Rows == rows && Now.Size == 90, "what belongs to it cannot be changed while it is off");
            yield return PointAway();
            yield return Shoot("5 toolbar off");
            yield return Shortcut(KeyCode.T);
            Check(!Mod.Folded, "and there is nothing to fold");
            yield return Click(Switch(Text.LargerToolbar));
            Check(Now.OwnToolbar && Gear.isVisible, "and on again");
            CheckPage("on again");
        }

        private IEnumerator Snapping()
        {
            string wrong = "";
            List<UIButton> boxes = new List<UIButton>();
            foreach (UIButton b in All<UIButton>(Label(Text.Kinds[0]).parent)) boxes.Add(b);
            Check(boxes.Count == 16, "there are 16 boxes: " + boxes.Count);
            for (int i = 0; i < boxes.Count; i++)
            {
                Kind kind = (Kind)(i / 4);
                int flag = Snaps.Flags[i % 4], was = Now.Snap(kind);
                yield return Click(boxes[i]);
                if (Now.Snap(kind) != (was ^ flag)) wrong += " " + kind + " " + flag;
                // In the row and the column it says.
                Rect r = Place(boxes[i]), row = Place(Label(Text.Kinds[i / 4])), column = Place(Label(Text.Snaps[i % 4]));
                if (Mathf.Abs(r.center.y - row.center.y) > 4f || Mathf.Abs(r.center.x - column.center.x) > 2f) wrong += " " + i + " is in the wrong place";
            }
            Check(wrong == "", "each box changes its own snapping" + wrong);
            yield return PointAway();
            yield return Shoot("6 snapping");
            yield return Click(Switch(Text.RememberSnapping));
            Check(!Now.OwnSnapping, "the switch for snapping");
            int before = Now.SnapRoad;
            yield return Click(boxes[0]);
            Check(Now.SnapRoad == before, "the boxes are off with it");

            string[] names = { "Off", "1\u00b0", "5\u00b0", "15\u00b0", "45\u00b0" };
            wrong = "";
            for (int i = 0; i < names.Length; i++)
            {
                yield return Click(Button(names[i]));
                if (Now.AngleStep != CS1BuildAssist.Settings.AngleSteps[i] || Button(names[i]).normalBgSprite != UiKit.Box) wrong += " " + names[i] + " gives " + Now.AngleStep;
            }
            Check(wrong == "", "the angle steps" + wrong);
            Check(Says("Hold Ctrl while you build to turn in whole steps"), "and which key to hold");
        }

        private IEnumerator Measuring()
        {
            yield return PointAway();
            Check(OnCard == "100 m 12.5 cells, Slope +2.5%, Example", "there is an example of the numbers: " + OnCard);
            Rect card = Place(Card), window = Place(Root);
            Check(Mathf.Abs(card.xMax - (window.xMin - 12f)) < 1f && card.yMin > window.yMin && card.yMax < window.yMax, "right beside the window: " + card + " and " + window);
            CheckSharp("the example", Numbers);
            yield return Click(Button("Feet"));
            Check(Now.Feet && OnCard == "328 ft 12.5 cells, Slope +2.5%, Example", "feet: " + OnCard);
            yield return Click(Switch(Text.Cells));
            Check(!Now.Squares && OnCard == "328 ft, Slope +2.5%, Example", "without cells: " + OnCard);
            yield return Click(Button("Always"));
            Check(Now.AllNumbers && OnCard == "328 ft, Slope +2.5%, Rise +8 ft, Direction 45\u00b0 NE, Above sea 197 ft, Example", "all numbers: " + OnCard);
            yield return Click(Switch(Text.Angles));
            Check(!Now.Angles, "without angles");
            yield return Drag(Slider(Text.TextSize), 0.99f);
            Check(Now.TextSize == 160 && Mathf.Abs(Place(Card).width / card.width - 1.6f) < 0.02f && Mathf.Abs(Place(Card).xMax - card.xMax) < 1.5f, "the largest text: " + Now.TextSize + " and " + Place(Card));
            yield return PointAway();
            yield return Shoot("6 measuring");
            yield return Drag(Slider(Text.TextSize), 0.01f);
            Check(Now.TextSize == 80, "the smallest text: " + Now.TextSize);
            CheckKnobs();

            yield return Click(Switch(Text.Measures));
            Check(!Now.Measure && OnCard != "", "the ruler still needs the rest");
            yield return Click(Switch(Text.Ruler));
            Check(!Now.Ruler && OnCard == "", "with both off there is nothing to see");
            yield return Click(Button("Meters"));
            Check(Now.Feet, "or to change");
            yield return PointAway();
            yield return Shoot("6 measuring off");
            yield return Click(Switch(Text.Ruler));
            Check(Now.Ruler && !Now.Measure && OnCard != "", "and the example comes back");

            // Everything is drawn again for each size, while the player drags the slider.
            Action update = (Action)Delegate.CreateDelegate(typeof(Action), Mod, "Update");
            double each = double.MaxValue;
            // The fastest one counts, because the computer can be busy with something else.
            for (int size = 80; size <= 160; size += 10)
            {
                int to = size;
                Stopwatch one = Stopwatch.StartNew();
                Mod.Change(delegate(CS1BuildAssist.Settings s) { s.TextSize = to; });
                update();
                each = Math.Min(each, one.Elapsed.TotalMilliseconds);
            }
            Stopwatch clock = Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) update();
            double still = clock.Elapsed.TotalMilliseconds;
            Note("Another text size takes " + each.ToString("0.0") + " ms, and the example " + still.ToString("0.0") + " microseconds in a frame.");
            Check(each < 33 && still < 100, "the example costs too much");

            // At the left side of the screen there is only room on the other side.
            // The game rounds the place it tells of, and the window would not stand on whole pixels when it is put back there.
            Vector3 was = Root.transform.position;
            Root.relativePosition = Vector3.zero;
            yield return Frames(2);
            Check(Place(Card).xMin > Place(Root).xMax, "the example goes to the other side when it has to: " + Place(Card));
            Root.transform.position = was;
            yield return Frames(2);
        }

        /// <summary>Every choice on the page changes its own setting and nothing else.</summary>
        private IEnumerator OnTheMap()
        {
            string wrong = "";
            FieldInfo[] all = typeof(CS1BuildAssist.Settings).GetFields();
            string[] three = { Text.Contours, "Contours", Text.Zones, "Zones", Text.Districts, "Districts" };
            for (int i = 0; i < three.Length; i += 2)
            {
                List<UIButton> names = new List<UIButton>(All<UIButton>(Label(three[i]).parent));
                foreach (int to in new int[] { 1, 2, 0 })
                {
                    yield return Click(names[to]);
                    if ((int)typeof(CS1BuildAssist.Settings).GetField(three[i + 1]).GetValue(Now) != to || names[to].normalBgSprite != UiKit.Box) wrong += " " + three[i] + " " + to;
                }
            }
            string[] boxes = { Text.RoadNames, "RoadNames", Text.DistrictNames, "DistrictNames", Text.DistrictIcons, "DistrictIcons", Text.Borders, "Borders", Text.Buildings, "Buildings", Text.ZoneGrid, "ZoneGrid",
                Text.ZoneColors, "ZoneColors", Text.ToolColors, "ToolColors", Text.ToolText, "ToolText", Text.ToolLengths, "ToolLengths", Text.InfoViews, "InfoViews", Text.DarkInfoViews, "DarkInfoViews",
                Text.Chirper, "Chirper" };
            for (int i = 0; i < boxes.Length; i += 2)
            {
                object[] was = Array.ConvertAll<FieldInfo, object>(all, delegate(FieldInfo f) { return f.GetValue(Now); });
                yield return Click(Switch(boxes[i]));
                for (int k = 0; k < all.Length; k++) if (all[k].GetValue(Now).Equals(was[k]) == (all[k].Name == boxes[i + 1])) wrong += " " + boxes[i] + " and " + all[k].Name;
            }
            Check(wrong == "", "each choice changes its own setting" + wrong);
            Check(Mod.Problem == null, "and the part runs: " + Mod.Problem);
            yield return PointAway();
            yield return Shoot("6 view");
            for (int i = 0; i < boxes.Length; i += 2) yield return Click(Switch(boxes[i]));
            Check(Now.RoadNames && Now.ZoneColors && !Now.DarkInfoViews && Now.Chirper, "and back");
        }

        private IEnumerator Icons()
        {
            List<ProblemIcons.Kind> kinds = ProblemIcons.All();
            List<UISprite> pictures = new List<UISprite>();
            foreach (UISprite p in All<UISprite>(Root)) if (p.atlas == ProblemIcons.Atlas) pictures.Add(p);
            Note("There are " + kinds.Count + " kinds of problems.");
            string unnamed = "";
            foreach (ProblemIcons.Kind k in kinds) if (k.Title == Text.UnknownProblem) unnamed += " " + k.Index;
            Check(unnamed == "", "every kind has a name, except" + unnamed);
            Check(kinds.Count > 70 && pictures.Count == kinds.Count, "all have a picture in the window: " + pictures.Count);
            string wrong = "";
            for (int i = 0; i < kinds.Count; i++)
            {
                // The mouse takes a while, so it only tries some of them.
                if (i % 8 == 0 || i == kinds.Count - 1) yield return Click((UIButton)pictures[i].parent);
                else ((UIButton)pictures[i].parent).SimulateClick();
                for (int k = 0; k < kinds.Count; k++) if (Now.Hides(kinds[k].Index) != (k <= i)) wrong += " " + kinds[i].Title + " and " + kinds[k].Title;
                if (pictures[i].opacity > 0.5f || i % 8 == 0 && !Says(Panel.ProblemHelp(kinds[i].Title, true))) wrong += " " + kinds[i].Title;
            }
            Check(wrong == "", "each picture hides its own kind" + wrong);
            yield return Click(Button(Text.ShowAll));
            Check(Now.HiddenProblems == 0 && Now.HiddenProblems2 == 0 && pictures[0].opacity == 1f, "the button shows all");
            yield return Click((UIButton)pictures[3].parent);
            yield return Click((UIButton)pictures[20].parent);
            yield return PointAway();
            yield return Shoot("6 problems");
            yield return Click(Button(Text.HideAll));
            Check(Now.HiddenProblems == Problems.AllFirst && Now.HiddenProblems2 == Problems.AllSecond, "the other one hides all");
            yield return Click(Button(Text.SeriousNames[1]));
            Check(!Now.HideSerious, "the serious ones");
            yield return Click(Switch(Text.ProblemIcons));
            Check(!Now.ProblemIcons, "the switch for all of them");
            yield return Click(Button(Text.ShowAll));
            Check(Now.HiddenProblems != 0, "the kinds cannot be changed while it is off");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.N);
            Check(Now.ProblemIcons, "the shortcut turns them on");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.N);
            Check(!Now.ProblemIcons, "and off");
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.N);
        }

        /// <summary>Stands in for the page the game makes for a mod in its options.</summary>
        private class Helper : UIHelperBase
        {
            public readonly List<string> Names = new List<string>();
            public readonly List<string[]> Choices = new List<string[]>();
            public readonly List<int> Chosen = new List<int>();
            public readonly List<OnDropdownSelectionChanged> Pick = new List<OnDropdownSelectionChanged>();
            public OnButtonClicked Press;

            public UIHelperBase AddGroup(string text) { return this; }
            public object AddButton(string text, OnButtonClicked click) { Press = click; return null; }
            public object AddSpace(int height) { return null; }
            public object AddCheckbox(string text, bool on, OnCheckChanged change) { return null; }
            public object AddSlider(string text, float min, float max, float step, float value, OnValueChanged change) { return null; }
            public object AddTextfield(string text, string value, OnTextChanged change, OnTextSubmitted submit) { return null; }

            public object AddDropdown(string text, string[] options, int chosen, OnDropdownSelectionChanged change)
            {
                Names.Add(text);
                Choices.Add(options);
                Chosen.Add(chosen);
                Pick.Add(change);
                return null;
            }
        }

        /// <summary>The shortcuts in the game's options.</summary>
        private IEnumerator Options()
        {
            Helper page = new Helper();
            OptionsPage.Build(page);
            string all = "";
            for (int i = 0; i < page.Names.Count; i++) all += page.Choices[i][page.Chosen[i]] + " ";
            Check(all == "Ctrl+Shift+B T N Ctrl+Shift+N Ctrl ", "the five shortcuts: " + all);
            int ruler = page.Names.IndexOf(Text.OptionsRuler), steps = page.Names.IndexOf(Text.OptionsSteps);
            string said = "";
            for (int i = 0; i < Shortcuts.Ruler.Length; i++)
            {
                page.Pick[ruler](i);
                yield return Frames(1);
                CheckTexts("the ruler on " + Now.RulerKey);
                said += (Says(string.Format(Text.RulerLine, Now.RulerKey)) ? Now.RulerKey : Says(Text.RulerButtonLine) ? "button" : "nothing") + " ";
            }
            Check(said == "N J Alt+J button ", "the window tells how to open the ruler: " + said);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnToolbar = false; });
            Check(Says(Text.RulerNoKeyLine), "and what to do when there is no way");
            CheckTexts("no way to the ruler");
            page.Pick[ruler](0);
            yield return Frames(1);
            Check(Now.RulerKey == "N" && Says("Press N to measure anything on the map"), "the key alone");
            CheckTexts("only a key for the ruler");
            page.Pick[steps](1);
            Check(Now.StepKey == "Alt", "the key for the angle steps");
            page.Pick[steps](0);
            page.Press();
            yield return Frames(2);
            Check(Now.IsRecommended && Now.OwnToolbar, "the button starts over");
            yield return Click(Switch(Text.Angles));
            yield return Click(Button("Feet"));
        }

        private IEnumerator Reset()
        {
            Check(!Now.IsRecommended && Button(Text.Reset).isEnabled, "a lot was changed");
            yield return Click(Button(Text.Reset));
            Check(Now.IsRecommended && !Button(Text.Reset).isEnabled, "one click brings the recommended settings back");
            CheckPage("reset");
            yield return Wait(1.3f);
            CS1BuildAssist.Settings file = CS1BuildAssist.Settings.Load(Controller.FilePath, delegate(string problem) { Check(false, problem); });
            Check(file.IsRecommended, "the settings are saved");
        }

        private IEnumerator Move()
        {
            float unit = Stage.Camera.pixelHeight / 1080f;
            CheckSharp("a new window", Root);
            Rect was = Place(Root);
            yield return Point(Root, 0.3f, 0.03f);
            yield return Press(true);
            // A real mouse moves in whole pixels.
            Input.mousePosition += new Vector3(Mathf.Round(-101f * unit), Mathf.Round(57f * unit));
            yield return Frames(2);
            CheckSharp("a window on its way", Root);
            yield return Press(false);
            Check(Mathf.Abs(Place(Root).xMin - (was.xMin - 101f)) < 2f && Mathf.Abs(Place(Root).yMin - (was.yMin - 57f)) < 2f, "the window follows the mouse: " + Place(Root));
            CheckSharp("a window that has been moved", Root);
            yield return PointAway();
            yield return Shoot("6 moved");
            was = Place(Root);
            yield return Point(Root, 0.3f, 0.03f);
            yield return Press(true);
            // Far below the screen.
            Input.mousePosition += new Vector3(-400f / 1080f * Stage.Camera.pixelHeight, 0f);
            yield return Frames(2);
            Input.mousePosition = new Vector3(Input.mousePosition.x, 2f);
            yield return Frames(2);
            yield return Press(false);
            Rect now = Place(Root);
            Check(Now.HasPosition && Mathf.Abs(now.xMin - (was.xMin - 400f)) < 2f && Mathf.Abs(now.yMax - 1080f) < 1f, "the window can be moved, but not off the screen: " + now);
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            yield return Shortcut(KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.B);
            Check(IsOpen && Near(Place(Root), now), "it opens where it was: " + Place(Root) + " and before " + now);
        }

        private IEnumerator Resize()
        {
            int wide = Stage.Camera.pixelWidth, tall = Stage.Camera.pixelHeight;
            foreach (int other in new int[] { 1024 * 65536 + 768, 2560 * 65536 + 1440 })
            {
                Aim(Stage.Camera, other >> 16, other & 65535);
                yield return Frames(5);
                Rect r = Place(Root);
                Check(IsOpen && Mathf.Abs(r.width - 400f) < 1f && r.xMin >= 0 && r.yMin >= 0 && r.yMax <= 1080.5f, "the window on a screen of " + (other >> 16) + ": " + r);
                Check(Says(Text.Measures), "and it is still on the same page");
                CheckSharp("the window on a screen of " + (other >> 16), Root);
                CheckSharp("the example on a screen of " + (other >> 16), Numbers);
                for (int i = 0; i < Text.Pages.Length; i++)
                {
                    yield return Turn(i);
                    CheckTexts("the page " + Text.Pages[i] + " on a screen of " + (other >> 16));
                    CheckKnobs();
                }
                yield return Turn(2);
                yield return PointAway();
                yield return Shoot("7 screen " + (other >> 16));
            }
            // The game can run in a window of any size. Here only the width changes the last time.
            foreach (int across in new int[] { 1920, 2561 })
            {
                Aim(Stage.Camera, across, 1009);
                yield return Frames(5);
                CheckSharp("the window on a screen of " + across + " x 1009", Root);
                CheckSharp("the example on a screen of " + across + " x 1009", Numbers);
            }
            Aim(Stage.Camera, wide, tall);
            yield return Frames(5);
            CheckSharp("the window back on the first screen", Root);
            CheckSharp("the example back on the first screen", Numbers);
        }

        /// <summary>One part breaks. The game's own takes over, the rest goes on and the window says so.</summary>
        private IEnumerator Problem()
        {
            Expect("[CS1_BuildAssist] Toolbar stopped.");
            object toolbar = typeof(Controller).GetField("_toolbar", Hidden).GetValue(Mod);
            IDictionary pages = (IDictionary)typeof(Toolbar).GetField("_known", Hidden).GetValue(toolbar);
            Stage.Set(pages[MainTabs.tabPages.components[4]], "Strip", null);
            yield return OpenPage(4);
            yield return PointAway();
            Check(Mod.Problem == string.Format(Text.Broken, Text.Toolbar) && IsOpen && Says(Mod.Problem), "a part that breaks is told");
            yield return OpenPage(1);
            Check(Mathf.Abs(Place(Area).width - 859f) < 0.1f && UIView.Find("CS1_BuildAssist_Open") == null && List.horizontalScrollbar != null, "and the game's own toolbar is back: " + Place(Area));
            yield return Shoot("8 problem");
            yield return Turn(0);
            yield return Click(Switch(Text.RoadTabs));
            yield return OpenPage(0);
            Check(!Now.RoadTabs && Tabs.childCount == 10, "the other parts still work");
        }
    }
}
