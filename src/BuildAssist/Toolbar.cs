using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Gives the toolbar more rows and columns, another size and a lighter background. The game's own controls are only arranged in
    /// another way, and everything goes back to where it was when this is turned off.
    /// </summary>
    /// <remarks>The idea of a toolbar with more rows comes from Yet Another Toolbar by sway2020. The code is our own.</remarks>
    public class Toolbar
    {
        private const string Behind = "SubcategoriesPanel", Results = "SearchResultsPanel";
        private const float TabHeight = 25, ButtonWidth = 30, ButtonStep = ButtonWidth + 2, Edge = 5;

        /// <summary>The icons in one tab, and how the game had arranged them.</summary>
        private class Icons
        {
            public UIScrollablePanel List;
            /// <summary>The game's arrows for one row.</summary>
            public UIScrollbar Arrows;
            /// <summary>Our scrollbar for more rows, made the first time it is needed.</summary>
            public UIScrollbar Bar;
            public RectOffset Padding, Between;
            public LayoutStart Start;
            public UIOrientation Wheel;
            public bool Wraps;
            public int Count;
            /// <summary>True for a list from another mod, such as Find It. It puts its icons in their places itself.</summary>
            public bool Theirs;
            /// <summary>The last change of the toolbar that a list from another mod has followed.</summary>
            public int Told;
            /// <summary>True when another mod has fitted its list to the last change by itself, because the player was looking at it.</summary>
            public bool Heard;
            /// <summary>What another mod has put beside its list, such as arrows, and how far down.</summary>
            public Dictionary<UIComponent, float> Beside;
        }

        /// <summary>What one button in the main toolbar opens, such as Roads.</summary>
        private class Page
        {
            public UIComponent Root;
            public UITabstrip Strip;
            /// <summary>Null when another mod, such as Ploppable RICO, has made the page in its own way, with one list and its own tabs.</summary>
            public UITabContainer Tabs;
            /// <summary>The game makes this the first time the player searches.</summary>
            public UIPanel Found;
            public readonly Dictionary<UIComponent, Icons> Icons = new Dictionary<UIComponent, Icons>();
            /// <summary>True when another mod shows its icons here.</summary>
            public bool Theirs;
            public int Parts = -1, TabCount = -1, StripCount = -1;
            /// <summary>The last change of the toolbar that the page has followed.</summary>
            public int Laid;
            /// <summary>True when something has come to the page that is not in its place yet.</summary>
            public bool Unsorted;

            public bool Changed { get { return Parts != Root.childCount || Tabs != null && (TabCount != Tabs.childCount || StripCount != Strip.childCount); } }
        }

        private readonly UITabContainer _pages;
        private readonly UIComponent _bar, _close;
        private readonly UITextureAtlas _atlas;
        /// <summary>Null for the entries that open a window of their own, such as Economy.</summary>
        private readonly Dictionary<UIComponent, Page> _known = new Dictionary<UIComponent, Page>();
        private readonly UIButton _fold, _open, _ruler;
        /// <summary>The picture on the ruler's button. The game has none, so it is drawn for the size of the toolbar.</summary>
        private readonly UISprite _mark;
        private UiKit _kit;
        private float _kitScale;
        private readonly UISlicedSprite _ground;
        private Settings _settings;
        private Layout _layout = Layout.Game;
        /// <summary>Goes up when the toolbar gets another width or height.</summary>
        private int _changes = 1;
        private bool _on, _folded, _showing, _hasRuler, _ruling;
        /// <summary>True while the page that is open shows icons from another mod.</summary>
        private bool _theirs;
        private float _room;
        private readonly Action<Action> _safely;
        private readonly Action _tick, _lift;
        private UIComponent _hovered;

        /// <param name="safely">Runs what the game's events start, so that an error never reaches the game.</param>
        public Toolbar(Action fold, Action open, Action ruler, Action<Action> safely)
        {
            _safely = safely;
            _tick = Tick;
            _lift = LiftTooltip;
            UITabstrip strip = UIView.Find<UITabstrip>("MainToolstrip");
            _pages = strip == null ? null : strip.tabPages;
            _bar = UIView.Find("TSBar");
            _close = _bar == null ? null : _bar.Find("TSCloseButton");
            UISprite look = _bar as UISprite;
            if (_pages == null || _close == null || look == null || _pages.parent != _bar) throw new InvalidOperationException("The game's toolbar was not found.");
            _atlas = look.atlas;
            _ground = _bar.AddUIComponent<UISlicedSprite>();
            _ground.name = "CS1_BuildAssist_Background";
            _ground.atlas = _atlas;
            _ground.spriteName = Behind;
            _ground.isInteractive = false;
            _ground.isVisible = false;
            // Behind the icons, in front of the bar.
            _ground.zOrder = _pages.zOrder;
            _fold = Button("CS1_BuildAssist_Fold", 0.75f, fold);
            _open = Button("CS1_BuildAssist_Open", 0.8f, open);
            Icon(_open, "Options");
            _ruler = Button("CS1_BuildAssist_Ruler", 1f, ruler);
            _mark = Add<UISprite>(_ruler);
            _mark.isInteractive = false;
            _mark.size = new Vector2(UiKit.IconSize, UiKit.IconSize);
            _mark.relativePosition = new Vector3((ButtonWidth - UiKit.IconSize) / 2f, (TabHeight - UiKit.IconSize) / 2f);
            _mark.color = Quiet;
            _ruler.eventMouseEnter += delegate { _mark.color = Color.white; };
            _ruler.eventMouseLeave += delegate { _mark.color = Quiet; };
        }

        /// <summary>The color of the game's pictures beside it.</summary>
        private static readonly Color32 Quiet = new Color32(186, 214, 219, 255);

        /// <summary>Called every frame before the tick.</summary>
        /// <param name="there">False when the player has turned the ruler off.</param>
        /// <param name="on">True while the player measures with it.</param>
        public void ShowRuler(bool there, bool on)
        {
            if (!_on) return;
            if (there != _hasRuler)
            {
                _hasRuler = there;
                ShowParts(_showing);
            }
            if (there && (_kit == null || _kit.Outdated || _kitScale != _layout.Scale)) DrawMark();
            if (on == _ruling) return;
            _ruling = on;
            // Like the tab that is open.
            _ruler.normalBgSprite = _ruler.focusedBgSprite = on ? "SubBarButtonBaseFocused" : "SubBarButtonBase";
        }

        private void Listen(bool on)
        {
            _pages.eventTooltipHover -= TooltipMoved;
            _pages.eventSelectedIndexChanged -= PageOpened;
            if (!on) return;
            _pages.eventTooltipHover += TooltipMoved;
            // At once, so a page never shows for a frame without its background.
            _pages.eventSelectedIndexChanged += PageOpened;
        }

        private void PageOpened(UIComponent c, int index) { _safely(_tick); }

        private void TooltipMoved(UIComponent c, UIMouseEventParameter e)
        {
            _hovered = e.source;
            _safely(_lift);
        }

        /// <summary>The most columns there is room for at a size.</summary>
        public int MostColumns(float scale) { return Layout.ColumnsThatFit(Room(), scale); }

        /// <summary>True while the player has a page with icons open.</summary>
        public bool Showing { get { return _showing; } }

        /// <summary>Where the toolbar ends, for placing the settings next to it.</summary>
        public Vector2 TopRight { get { return new Vector2(_pages.absolutePosition.x + _layout.Width * _layout.Scale, _pages.absolutePosition.y - TabHeight * _layout.Scale); } }

        /// <param name="on">False puts the game's own toolbar back.</param>
        /// <param name="folded">True for one row, no matter what the player has chosen.</param>
        public void Use(Settings s, bool on, bool folded)
        {
            _settings = s;
            _folded = folded;
            _room = Room();
            if (!on && !_on) return;
            Listen(on);
            _on = on;
            Layout wanted = s.Layout;
            if (folded) wanted.Rows = 1;
            wanted = on ? wanted.Within(_room) : Layout.Game;
            int before = _changes;
            LookAround();
            Take(wanted);
            // A page that is closed waits until it is opened. But nothing looks after the pages when this is turned off, so then they all go back at once.
            if (!on) foreach (Page p in _known.Values) if (p != null && p.Root != null) Dress(p);
            string key = " (" + s.FoldKey + ")";
            Icon(_fold, folded ? "IconUpArrow2" : "IconDownArrow2");
            _fold.tooltip = (folded ? Text.Unfold : Text.Fold) + (s.FoldKey == Shortcuts.Off ? "" : key);
            _open.tooltip = Text.Settings + (s.OpenKey == Shortcuts.Off ? "" : " (" + s.OpenKey + ")");
            _ruler.tooltip = Text.Ruler + (s.RulerKey == Shortcuts.Off ? "" : " (" + s.RulerKey + ")");
            _showing = false;
            ShowParts(false);
            Tick();
            if (_showing && _changes != before) ShowChosen();
        }

        private void Take(Layout layout)
        {
            Dictionary<UIComponent, Vector2> sizes = new Dictionary<UIComponent, Vector2>();
            foreach (Page p in _known.Values)
            {
                if (p == null || !p.Theirs) continue;
                foreach (Icons i in p.Icons.Values)
                {
                    if (!i.Theirs || i.List == null) continue;
                    // From two rows to three, for one, its scrollbar keeps the old length, so then it has to be told again.
                    i.Heard = i.Told == _changes && i.List.isVisible && (layout.Rows == _layout.Rows || !layout.Wraps || !_layout.Wraps);
                    Keep(i.List, sizes);
                    // Some parts from another mod are as wide as the toolbar, but only get their width once.
                    foreach (UIComponent c in i.List.parent.GetComponentsInChildren<UIComponent>(true)) if (c != i.List.parent && Mathf.Abs(c.width - _layout.Width) < 0.5f) sizes[c] = new Vector2(layout.Width, c.height);
                }
            }
            if (layout.Width != _layout.Width || layout.Height != _layout.Height) _changes++;
            _layout = layout;
            float left = _pages.relativePosition.x;
            _pages.transform.localScale = new Vector3(layout.Scale, layout.Scale, 1f);
            _pages.size = new Vector2(layout.Width, layout.Height);
            _pages.relativePosition = new Vector3(left, -(layout.Height * layout.Scale + 1f));
            GiveBack(sizes);
        }

        /// <summary>
        /// When a list with nothing in it gets another size, the game loses the size of the icons that wait there, and nobody could see
        /// them later. So their sizes are kept before a change and given back after it.
        /// </summary>
        private static void Keep(UIScrollablePanel list, Dictionary<UIComponent, Vector2> sizes) { foreach (UIComponent icon in list.components) sizes[icon] = icon.size; }

        private static void GiveBack(Dictionary<UIComponent, Vector2> sizes) { foreach (KeyValuePair<UIComponent, Vector2> s in sizes) if (s.Key != null) s.Key.size = s.Value; }

        /// <summary>Puts the game's toolbar back and removes everything of ours. It also has to work after an error.</summary>
        public void Remove()
        {
            Listen(false);
            _on = _showing = false;
            foreach (UIComponent c in new UIComponent[] { _ground, _fold, _open, _ruler }) Drop(c);
            if (_kit != null) _kit.Destroy();
            _kit = null;
            try { LookAround(); }
            catch (Exception e) { Mod.Log("The toolbar has something new that could not be read. " + e); }
            Take(Layout.Game);
            foreach (Page p in _known.Values)
            {
                if (p == null) continue;
                // One bad page must not keep the game's look from the others.
                try
                {
                    if (p.Root != null) Dress(p);
                    foreach (Icons i in p.Icons.Values) Drop(i.Bar);
                }
                catch (Exception e) { Mod.Log("A page in the toolbar could not be put back. " + e); }
            }
            _known.Clear();
        }

        /// <summary>A part that was never shown does not tell the part around it that it is gone, and the game would trip over it.</summary>
        private static void Drop(UIComponent c)
        {
            if (c == null) return;
            if (c.parent != null) c.parent.RemoveUIComponent(c);
            UnityEngine.Object.Destroy(c.gameObject);
        }

        /// <summary>Called every frame. The game can add tabs and icons at any time, so the page that is open is checked.</summary>
        public void Tick()
        {
            if (!_on) return;
            // Another resolution gives room for more or fewer columns.
            if (Mathf.Abs(Room() - _room) > 0.5f) { Use(_settings, true, _folded); return; }
            int index = _pages.selectedIndex;
            UIComponent c = index >= 0 && index < _pages.childCount ? _pages.components[index] : null;
            Page p = c != null && c.isVisible ? Know(c) : null;
            bool changed = p != null && (p.Changed || p.Unsorted || p.Laid != _changes);
            if (changed) Dress(p);
            bool theirs = p != null && p.Theirs;
            if (_showing != (p != null) || _theirs != theirs)
            {
                _showing = p != null;
                _theirs = theirs;
                ShowParts(_showing);
            }
            if (p == null) return;
            if (!changed) FitTabs(p);
            Paint(p);
            Icons icons = Open(p);
            if (icons == null) return;
            Arrange(icons);
            Tell(icons);
            if (icons.Count == icons.List.childCount) return;
            icons.Count = icons.List.childCount;
            foreach (UIComponent icon in icons.List.components) icon.transform.localScale = Vector3.one;
        }

        private float Room() { return _close.relativePosition.x - _pages.relativePosition.x; }

        /// <summary>Finds what has come to the toolbar since the last time.</summary>
        private void LookAround()
        {
            for (int i = 0; i < _pages.childCount; i++) Know(_pages.components[i]);
            foreach (Page p in _known.Values) if (p != null && p.Root != null) Look(p);
        }

        private Page Know(UIComponent root)
        {
            Page p;
            if (_known.TryGetValue(root, out p)) return p;
            p = new Page();
            p.Root = root;
            if (root.GetComponent<GeneratedGroupPanel>() != null)
            {
                p.Strip = root.Find<UITabstrip>("GroupToolstrip");
                p.Tabs = root.Find<UITabContainer>("GTSContainer");
                if (p.Strip == null || p.Tabs == null) p = null;
            }
            else
            {
                bool icons = false;
                foreach (UIComponent c in root.components) icons |= c is UIScrollablePanel && IsTheirs((UIScrollablePanel)c);
                if (!icons || !(root is UIPanel)) p = null;
            }
            _known[root] = p;
            return p;
        }

        /// <summary>The game has only one kind of list. A list of another kind comes from another mod.</summary>
        private static bool IsTheirs(UIScrollablePanel list) { return list.GetType() != typeof(UIScrollablePanel); }

        /// <summary>The icons the player looks at, either in a tab or found by a search.</summary>
        private static Icons Open(Page p)
        {
            Icons i;
            UIComponent tab = p.Tabs == null ? p.Root
                : p.Found != null && p.Found.gameObject.activeSelf ? p.Found
                : p.Tabs.selectedIndex >= 0 && p.Tabs.selectedIndex < p.Tabs.childCount ? p.Tabs.components[p.Tabs.selectedIndex] : null;
            return tab != null && p.Icons.TryGetValue(tab, out i) ? i : null;
        }

        private void Look(Page p)
        {
            if (!p.Changed) return;
            p.Unsorted = true;
            p.Parts = p.Root.childCount;
            if (p.Tabs != null)
            {
                p.TabCount = p.Tabs.childCount;
                p.StripCount = p.Strip.childCount;
                if (p.Found == null) p.Found = p.Root.Find<UIPanel>(Results);
            }
            Level(p.Root);
            foreach (UIScrollablePanel list in p.Root.GetComponentsInChildren<UIScrollablePanel>(true))
            {
                if (p.Icons.ContainsKey(list.parent)) continue;
                p.Icons[list.parent] = Remember(list);
                p.Theirs |= IsTheirs(list);
            }
        }

        private void Dress(Page p)
        {
            Look(p);
            // What was scrolled to is in another place now, and could leave the player with an empty list.
            if (p.Laid != _changes) foreach (Icons i in p.Icons.Values) if (i.List != null && !i.Theirs) i.List.scrollPosition = Vector2.zero;
            p.Laid = _changes;
            p.Unsorted = false;
            // The game gives its tabs their size when one of them is shown, but not when the toolbar around them grows.
            if (p.Tabs != null) foreach (UIComponent tab in p.Tabs.components) tab.size = p.Tabs.size;
            foreach (Icons i in p.Icons.Values)
            {
                Arrange(i);
                Tell(i);
            }
            FitTabs(p);
            Paint(p);
        }

        /// <summary>Unity lets new parts keep their size on the screen, so they have to be told to follow the toolbar.</summary>
        private static void Level(UIComponent root)
        {
            foreach (UIComponent c in root.GetComponentsInChildren<UIComponent>(true))
            {
                if (c.transform.localScale == Vector3.one) continue;
                // Another mod's icon comes whole, and what is inside it can have a size of its own.
                UIScrollablePanel list = c.transform.parent.parent.GetComponent<UIScrollablePanel>();
                if (list == null || !IsTheirs(list)) c.transform.localScale = Vector3.one;
            }
        }

        private static Icons Remember(UIScrollablePanel list)
        {
            Icons i = new Icons();
            i.List = list;
            i.Theirs = IsTheirs(list);
            i.Arrows = list.horizontalScrollbar;
            i.Padding = list.scrollPadding;
            i.Between = list.autoLayoutPadding;
            i.Start = list.autoLayoutStart;
            i.Wheel = list.scrollWheelDirection;
            if (!i.Theirs) return i;
            i.Beside = new Dictionary<UIComponent, float>();
            foreach (UIComponent c in list.parent.components) if (c != list && c.relativePosition.y + c.height <= Layout.Game.Height) i.Beside[c] = c.relativePosition.y;
            return i;
        }

        /// <summary>One row scrolls sideways like the game's. More rows scroll up and down.</summary>
        private void Arrange(Icons i)
        {
            if (i.Wraps == _layout.Wraps || i.List == null || i.Theirs) return;
            i.Wraps = _layout.Wraps;
            UIScrollablePanel list = i.List;
            // Off while the lines below are changed, so the icons are arranged once.
            list.autoLayout = false;
            if (i.Wraps)
            {
                if (i.Bar == null) i.Bar = BuildScrollbar(list);
                list.horizontalScrollbar = null;
                if (i.Arrows != null) i.Arrows.Hide();
                list.scrollPadding = new RectOffset(0, 0, (int)Layout.Above, 0);
                list.autoLayoutPadding = new RectOffset(0, 0, (int)Layout.Gap, 0);
                list.autoLayoutStart = LayoutStart.TopLeft;
                list.wrapLayout = true;
                list.scrollWheelDirection = UIOrientation.Vertical;
            }
            else
            {
                list.verticalScrollbar = null;
                i.Bar.Hide();
                list.scrollPadding = i.Padding;
                list.autoLayoutPadding = i.Between;
                list.autoLayoutStart = i.Start;
                list.wrapLayout = false;
                list.scrollWheelDirection = i.Wheel;
            }
            list.autoLayout = true;
            if (i.Wraps) list.verticalScrollbar = i.Bar;
            else list.horizontalScrollbar = i.Arrows;
        }

        /// <summary>The ones who listen when a part gets another size. Only the part itself can call them.</summary>
        private static readonly FieldInfo Resized = typeof(UIComponent).GetField("eventSizeChanged", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Another mod fits its own list when the toolbar gets another size, but only while the player looks at the list. A list that was
        /// closed, or made later, has missed that, so it is told when it is opened. It hears of one row first, because its scrollbar only
        /// gets the right length when it goes from one row to more.
        /// </summary>
        private void Tell(Icons i)
        {
            if (!i.Theirs || i.Told == _changes || i.List == null) return;
            if (!i.List.isVisible)
            {
                if (!_on) TellLater(i);
                return;
            }
            i.Told = _changes;
            if (!i.Heard) Tell(i.List);
            i.Heard = false;
            Level(i.List.parent);
            // One row is always as tall as the game's, so there the parts beside it belong where they were first. Ploppable RICO moves one of its arrows up.
            if (!_layout.Wraps) foreach (KeyValuePair<UIComponent, float> c in i.Beside) if (c.Key != null) c.Key.relativePosition = new Vector3(c.Key.relativePosition.x, c.Value);
        }

        private static void Tell(UIScrollablePanel list)
        {
            UIComponent around = list.parent.parent;
            PropertyChangedEventHandler<Vector2> listeners = Resized == null ? null : Resized.GetValue(around) as PropertyChangedEventHandler<Vector2>;
            if (listeners == null) return;
            Dictionary<UIComponent, Vector2> sizes = new Dictionary<UIComponent, Vector2>();
            Keep(list, sizes);
            // An error in another mod is not a reason to take the larger toolbar away.
            try
            {
                listeners(around, new Vector2(around.width, Layout.Game.Height));
                listeners(around, around.size);
            }
            catch (Exception e) { Mod.Log("The icons from another mod could not follow the size of the toolbar. " + e); }
            GiveBack(sizes);
        }

        /// <summary>Nothing looks after the pages when the toolbar has been turned off, so a list that is closed then is told the next time it is opened.</summary>
        private void TellLater(Icons i)
        {
            PropertyChangedEventHandler<bool> shown = null;
            shown = delegate(UIComponent list, bool visible)
            {
                if (!visible) return;
                list.eventVisibilityChanged -= shown;
                if (!_on) Tell(i);
            };
            i.List.eventVisibilityChanged += shown;
        }

        private UIScrollbar BuildScrollbar(UIScrollablePanel list)
        {
            const float wide = 12, thin = 6;
            UIComponent page = list.parent;
            UIScrollbar bar = Add<UIScrollbar>(page);
            bar.name = "CS1_BuildAssist_Scrollbar";
            bar.orientation = UIOrientation.Vertical;
            bar.size = new Vector2(wide, page.height - Layout.Above - 2 * Layout.Gap);
            bar.relativePosition = new Vector3(page.width - (Layout.Right + wide) / 2f, Layout.Above + Layout.Gap);
            bar.anchor = UIAnchorStyle.Top | UIAnchorStyle.Bottom | UIAnchorStyle.Right;
            UISlicedSprite track = Add<UISlicedSprite>(bar);
            track.atlas = _atlas;
            track.spriteName = "ScrollbarTrack";
            track.size = bar.size;
            track.relativePosition = Vector3.zero;
            track.anchor = UIAnchorStyle.All;
            UISlicedSprite thumb = Add<UISlicedSprite>(track);
            thumb.atlas = _atlas;
            thumb.spriteName = "ScrollbarThumb";
            thumb.size = new Vector2(thin, 24);
            thumb.minimumSize = new Vector2(thin, 24);
            bar.trackObject = track;
            bar.thumbObject = thumb;
            // Always whole rows.
            bar.stepSize = bar.incrementAmount = Layout.RowStep;
            bar.autoHide = true;
            // The game's list listens only to the scrollbars it had from the start.
            bar.eventValueChanged += delegate(UIComponent c, float v) { if (list != null && list.verticalScrollbar == bar) list.scrollPosition = new Vector2(list.scrollPosition.x, v); };
            return bar;
        }

        /// <summary>The game makes tabs narrower when there are many. Here there is more room, but also buttons to keep clear of.</summary>
        private void FitTabs(Page p)
        {
            int tabs = p.Tabs == null ? 0 : p.Strip.childCount;
            if (tabs == 0) return;
            RectOffset pad = p.Strip.padding;
            float wide = _on ? Layout.TabWidth(p.Strip.width - pad.left - (_hasRuler ? 3 : 2) * ButtonStep, tabs, pad.horizontal) : tabs > 13 ? 810f / tabs - 2f : Layout.GameTabWidth;
            if (Mathf.Abs(p.Strip.components[0].width - wide) < 0.01f) return;
            for (int i = 0; i < tabs; i++) p.Strip.components[i].width = wide;
        }

        /// <summary>A lighter background is drawn by itself, because the icons would fade together with the game's own.</summary>
        private void Paint(Page p)
        {
            string sprite = Lighter ? "" : Behind;
            if (p.Tabs == null) ((UIPanel)p.Root).backgroundSprite = sprite;
            else p.Tabs.backgroundSprite = sprite;
            if (p.Found == null) return;
            p.Found.backgroundSprite = sprite;
            if (p.Found.size == p.Root.size) return;
            p.Found.size = p.Root.size;
            p.Found.relativePosition = Vector3.zero;
        }

        private bool Lighter { get { return _on && _settings.Background < 100; } }

        private void ShowParts(bool on)
        {
            PlaceButtons();
            bool buttons = on && End * _layout.Scale <= _room;
            _open.isVisible = buttons;
            _fold.isVisible = buttons && _settings.Rows > 1;
            _ruler.isVisible = buttons && _hasRuler;
            _ground.isVisible = on && Lighter && _settings.Background > 0;
        }

        /// <summary>
        /// Where our buttons end. The tabs on the game's pages make room for them. What another mod has there stays as it is, but it is
        /// made for the width of the game's toolbar, so the buttons stand after that.
        /// </summary>
        private float End { get { return (_theirs ? Mathf.Max(_layout.Width, Layout.Game.Width + 3 * ButtonStep + Edge) : _layout.Width) - Edge; } }

        private void PlaceButtons()
        {
            float s = _layout.Scale, top = _pages.relativePosition.y, right = _pages.relativePosition.x + End * s;
            Place(_open, right - ButtonWidth * s, top - TabHeight * s, s);
            Place(_fold, right - (ButtonStep + ButtonWidth) * s, top - TabHeight * s, s);
            // Without the arrow the ruler takes its place.
            Place(_ruler, right - ((_settings.Rows > 1 ? 2 : 1) * ButtonStep + ButtonWidth) * s, top - TabHeight * s, s);
            _ground.size = _pages.size;
            Place(_ground, _pages.relativePosition.x, top, s);
            _ground.opacity = _settings.Background / 100f;
        }

        private void DrawMark()
        {
            if (_kit != null) _kit.Destroy();
            _kitScale = _layout.Scale;
            _kit = new UiKit(_kitScale, UiKit.Ruler);
            _mark.atlas = _kit.Atlas;
            _mark.spriteName = UiKit.Ruler;
        }

        private static void Place(UIComponent c, float x, float y, float scale)
        {
            c.transform.localScale = new Vector3(scale, scale, 1f);
            c.relativePosition = new Vector3(x, y);
        }

        private UIButton Button(string name, float icon, Action click)
        {
            UIButton b = _bar.AddUIComponent<UIButton>();
            b.name = name;
            b.atlas = _atlas;
            b.size = new Vector2(ButtonWidth, TabHeight);
            // The same look as the game's search button in the other end of the row.
            b.normalBgSprite = b.focusedBgSprite = "SubBarButtonBase";
            b.hoveredBgSprite = "SubBarButtonBaseHovered";
            b.pressedBgSprite = "SubBarButtonBasePressed";
            b.foregroundSpriteMode = UIForegroundSpriteMode.Scale;
            b.scaleFactor = icon;
            b.isVisible = false;
            b.eventClick += delegate(UIComponent c, UIMouseEventParameter e) { e.Use(); click(); };
            // The game reports a quick second click only as a double click.
            b.eventDoubleClick += delegate(UIComponent c, UIMouseEventParameter e) { e.Use(); click(); };
            return b;
        }

        private static void Icon(UIButton b, string sprite)
        {
            b.normalFgSprite = b.focusedFgSprite = sprite;
            b.hoveredFgSprite = sprite + "Hovered";
            b.pressedFgSprite = sprite + "Pressed";
        }

        private static T Add<T>(UIComponent parent) where T : UIComponent
        {
            T c = parent.AddUIComponent<T>();
            c.transform.localScale = Vector3.one;
            return c;
        }

        /// <summary>After a change of the layout, the player should still see what is chosen.</summary>
        private void ShowChosen()
        {
            Icons icons = Open(Know(_pages.components[_pages.selectedIndex]));
            if (icons == null || icons.Theirs) return;
            int before = 0;
            foreach (UIComponent c in icons.List.components)
            {
                if (!c.isVisibleSelf) continue;
                UIButton b = c as UIButton;
                if (b != null && b.state == UIButton.ButtonState.Focused)
                {
                    float across = Mathf.Max(0, before - _layout.Columns + 1) * Layout.ItemWidth, down = Mathf.Max(0, before / _layout.Columns - _layout.Rows + 1) * Layout.RowStep;
                    icons.List.scrollPosition = _layout.Wraps ? new Vector2(0f, down) : new Vector2(across, 0f);
                    return;
                }
                before++;
            }
        }

        /// <summary>The game puts the large tooltip on top of the icon, where it would cover the rows above. This runs right after that.</summary>
        private void LiftTooltip()
        {
            if (!_on || !_settings.ClearTooltips || _hovered == null || !(_hovered.parent is UIScrollablePanel)) return;
            UIComponent box = _hovered.tooltipBox;
            if (box == null) return;
            Vector3 at = box.absolutePosition;
            float highest = Mathf.Max(0f, TopRight.y - Layout.Gap - box.height);
            if (at.y > highest) box.absolutePosition = new Vector3(at.x, highest);
        }
    }
}
