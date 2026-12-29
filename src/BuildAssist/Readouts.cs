using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// The numbers on the map: small chips at lines and angles, and a card at the mouse. In every frame, whoever measures says what there
    /// is to show, between Begin and End. A text is only written again when it is another one.
    /// </summary>
    public class Readouts
    {
        public const string RootName = "CS1_BuildAssist_Readouts";
        private const float ChipHigh = 20, ChipSide = 8, ChipText = 12.5f, Apart = 4;
        private const float CardWide = 152, CardSide = 10, CardEnd = 7, HeadHigh = 23, HeadText = 16, RowHigh = 18, RowText = 12.5f;
        /// <summary>The height of the game's own text at the mouse, when it has one line.</summary>
        private const float GameText = 24;
        /// <summary>In units on the screen. A shorter line has no room for a number.</summary>
        private const float RoomForNumber = 80;
        /// <summary>In units. How far a number can be from its line, when there are only a few of them and when there are many. Then it is left out.</summary>
        private const float Farthest = 200, FarthestOfMany = 32;
        private const int Many = 12;

        private class Chip
        {
            public UIPanel Root;
            public UISlicedSprite Ground, Edge;
            public UILabel Label;
            public Unit Unit;
            public int Tenths;
            public float Wide;
            public bool Held;
            /// <summary>Where the middle should be, and where the chip is, in screen pixels.</summary>
            public Vector2 At, Is;
        }

        private class Row
        {
            public UILabel Name, Value;
            public string Text;
            public Unit Unit;
            public int Tenths;
            public float Top;
        }

        private readonly List<Chip> _chips = new List<Chip>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<Rect> _taken = new List<Rect>(), _near = new List<Rect>();
        private readonly List<float> _across = new List<float>(), _down = new List<float>();
        private UiKit _kit;
        private UIPanel _root, _card;
        private UISlicedSprite _ground, _edge;
        private UILabel _head, _cells;
        private int _headTenths, _cellTenths, _chipsUsed, _rowsUsed, _size;
        private float _high;
        private Vector2 _screen, _cardIs;
        private bool _feet, _hasHead;
        private Camera _camera, _flat;

        /// <summary>Drawing the shapes takes a moment, so it is done while the city still loads.</summary>
        public void Prepare(int size) { Build(size); Hide(); }

        /// <param name="size">In percent.</param>
        public void Begin(Camera camera, int size, bool feet)
        {
            // Everything is drawn for one size and one screen.
            if (_kit == null || _size != size || _kit.Outdated) Build(size);
            if (_feet != feet) Forget();
            _feet = feet;
            _camera = camera;
            // The camera of the city can leave out the bottom of the screen, but the one of the interface never does.
            _flat = _root.GetUIView().uiCamera;
            Vector2 screen = new Vector2(_flat.pixelWidth, _flat.pixelHeight);
            if (screen != _screen) UiKit.Stand(_root, Vector2.zero);
            _screen = screen;
            _chipsUsed = _rowsUsed = 0;
            _hasHead = false;
            _taken.Clear();
            Show(_root, true);
        }

        public void End()
        {
            for (int i = 0; i < _chips.Count; i++)
            {
                Chip c = _chips[i];
                Rect mine = new Rect();
                bool on = i < _chipsUsed && Nearest(c.At, c.Root.size, out mine);
                Show(c.Root, on);
                if (!on) continue;
                MoveTo(c.Root, ref c.Is, mine.position);
                _taken.Add(mine);
            }
            if (!_hasHead && _rowsUsed == 0) Show(_card, false);
        }

        public void Hide() { if (_root != null) Show(_root, false); }

        public void Destroy()
        {
            if (_kit == null) return;
            if (_root != null) { _root.isVisible = false; Object.Destroy(_root.gameObject); }
            _kit.Destroy();
            _kit = null;
            _root = null;
            _chips.Clear();
            _rows.Clear();
        }

        // What to show

        /// <summary>A number with its middle at a place on the map. The first ones keep their places when there is little room.</summary>
        /// <param name="held">True while the player holds the number to whole steps.</param>
        public void Mark(Vector3 at, Unit unit, float value, bool held)
        {
            Vector2 p;
            if (!OnScreen(at, out p) || p.x < 0f || p.y < 0f || p.x > _screen.x || p.y > _screen.y) return;
            if (_chipsUsed == _chips.Count) _chips.Add(NewChip());
            Chip c = _chips[_chipsUsed++];
            c.At = p;
            int tenths = Numbers.Round(unit, value, _feet);
            if (tenths != c.Tenths || unit != c.Unit)
            {
                c.Tenths = tenths;
                c.Unit = unit;
                string text = Numbers.Write(unit, tenths, _feet);
                c.Label.text = text;
                float wide = Mathf.Ceil(_kit.Measure(text, ChipText, true)) + 2 * ChipSide;
                if (wide != c.Wide) Widen(c, wide);
            }
            if (held == c.Held) return;
            c.Held = held;
            c.Label.textColor = held ? UiKit.Accent : UiKit.Light;
        }

        /// <summary>The length of a line, on the middle of it. A line that is short on the screen gets no number.</summary>
        public void Leg(Vector3 a, Vector3 b, float metres) { if (Between(a, b) > RoomForNumber) Mark((a + b) / 2f, Unit.Length, metres, false); }

        /// <summary>How far two places are from each other on the screen, in units. 0 when one of them cannot be seen.</summary>
        public float Between(Vector3 a, Vector3 b)
        {
            Vector2 p, q;
            return OnScreen(a, out p) && OnScreen(b, out q) ? (p - q).magnitude / _kit.Scale : 0f;
        }

        /// <summary>The large number at the top of the card.</summary>
        public void Head(float metres, bool cells)
        {
            _hasHead = true;
            int tenths = Numbers.Round(Unit.Length, metres, _feet), count = cells ? Numbers.Round(Unit.Cells, metres, _feet) : -1;
            if (tenths != _headTenths) { _headTenths = tenths; _head.text = Numbers.Write(Unit.Length, tenths, _feet); }
            if (count != _cellTenths) { _cellTenths = count; _cells.text = cells ? Numbers.Write(Unit.Cells, count, _feet) : ""; }
        }

        /// <summary>A line on the card. A number that would show as nothing is left out, except when it is asked for.</summary>
        public void Line(string name, Unit unit, float value, bool always)
        {
            int tenths = Numbers.Round(unit, value, _feet);
            if (tenths == 0 && !always) return;
            Row r = NextRow(name);
            if (tenths == r.Tenths && unit == r.Unit) return;
            r.Tenths = tenths;
            r.Unit = unit;
            r.Value.text = Numbers.Write(unit, tenths, _feet);
        }

        /// <summary>A line on the card without a number.</summary>
        public void Say(string text)
        {
            Row r = NextRow(text);
            if (r.Tenths == int.MinValue) return;
            r.Tenths = int.MinValue;
            r.Value.text = "";
        }

        private Row NextRow(string name)
        {
            if (_rowsUsed == _rows.Count) _rows.Add(NewRow());
            Row r = _rows[_rowsUsed++];
            if (!ReferenceEquals(name, r.Text)) { r.Text = name; r.Name.text = name; }
            return r;
        }

        /// <summary>Puts the card below the game's own text about the same place. When there is none, the card is where it would be if there was.</summary>
        public void Card(Vector3 at, UILabel text)
        {
            Vector2 p;
            bool any = (_hasHead || _rowsUsed > 0) & OnScreen(at, out p);
            Show(_card, any);
            if (!any) return;
            Arrange();
            float pixels = UiKit.ScreenScale, wide = _card.width, high = _card.height;
            Vector2 to = p;
            if (text != null && text.isVisible && text.opacity > 0f)
            {
                Rect its = Place(text);
                _taken.Add(its);
                // At the bottom of the screen there is only room above the text.
                to = new Vector2(its.xMin, its.yMax + high <= _screen.y ? Mathf.Ceil(its.yMax) : Mathf.Floor(its.yMin - high));
            }
            else if (text != null) to += new Vector2(text.pivot.UpperLeftToTransform(text.size, text.arbitraryPivotOffset).x, GameText / 2f) * pixels;
            Rect mine = new Rect(Within(to.x, wide, _screen.x), Within(to.y, high, _screen.y), wide, high);
            MoveTo(_card, ref _cardIs, mine.position);
            _taken.Add(mine);
        }

        /// <summary>Puts the card beside something on the screen, where there is room for it.</summary>
        /// <param name="other">In units.</param>
        public void Beside(Rect other)
        {
            Show(_card, true);
            Arrange();
            float pixels = UiKit.ScreenScale, gap = 12 * pixels, left = other.xMin * pixels - gap - _card.width;
            if (left < 0f) left = other.xMax * pixels + gap;
            MoveTo(_card, ref _cardIs, new Vector2(Within(left, _card.width, _screen.x), Within(other.yMin * pixels, _card.height, _screen.y)));
        }

        /// <summary>Where a part of the game's interface is, in screen pixels. The game itself only knows it in whole units.</summary>
        private Rect Place(UIComponent c)
        {
            // The first is the upper left one, and they go around.
            Vector3[] corners = c.GetCorners();
            Vector3 a = _flat.WorldToScreenPoint(corners[0]), b = _flat.WorldToScreenPoint(corners[2]);
            return Rect.MinMaxRect(a.x, _screen.y - a.y, b.x, _screen.y - b.y);
        }

        /// <summary>A whole pixel, and on the screen.</summary>
        private static float Within(float to, float size, float screen) { return Mathf.Round(Mathf.Clamp(to, 0f, Mathf.Max(0f, screen - size))); }

        /// <summary>Puts the lines of the card below each other and makes the card as high as they need.</summary>
        private void Arrange()
        {
            Show(_head, _hasHead);
            Show(_cells, _hasHead);
            float top = CardEnd + (_hasHead ? HeadHigh : 0);
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                Show(r.Name, i < _rowsUsed);
                Show(r.Value, i < _rowsUsed);
                if (i >= _rowsUsed) continue;
                if (r.Top != top)
                {
                    r.Top = top;
                    r.Name.relativePosition = r.Value.relativePosition = new Vector3(0f, Mathf.Round(top * _kit.Scale) + UiKit.TextDrop);
                }
                top += RowHigh;
            }
            top += CardEnd;
            if (top == _high) return;
            _high = top;
            _kit.Put(_ground, 0, 0, CardWide, top);
            _kit.Put(_edge, 0, 0, CardWide, top);
            _card.size = _ground.size;
        }

        /// <summary>
        /// The free place that is nearest to the wanted one. It is either the wanted one itself, or right beside something that is already
        /// there, so there are only a few to try. False when there is none close enough.
        /// </summary>
        private bool Nearest(Vector2 middle, Vector2 size, out Rect best)
        {
            Rect wanted = new Rect(Within(middle.x - size.x / 2f, size.x, _screen.x), Within(middle.y - size.y / 2f, size.y, _screen.y), size.x, size.y);
            best = wanted;
            float gap = Mathf.Round(Apart * _kit.Scale), reach = (_chipsUsed > Many ? FarthestOfMany : Farthest) * _kit.Scale, nearest = reach * reach;
            _near.Clear();
            for (int i = 0; i < _taken.Count; i++) if (Touch(_taken[i], wanted, gap + reach)) _near.Add(_taken[i]);
            if (Free(wanted, gap)) return true;
            _across.Clear();
            _down.Clear();
            _across.Add(wanted.x);
            _down.Add(wanted.y);
            for (int i = 0; i < _near.Count; i++)
            {
                Rect r = _near[i];
                Try(_across, Mathf.Floor(r.xMin - gap - size.x), wanted.x, reach, _screen.x - size.x);
                Try(_across, Mathf.Ceil(r.xMax + gap), wanted.x, reach, _screen.x - size.x);
                Try(_down, Mathf.Floor(r.yMin - gap - size.y), wanted.y, reach, _screen.y - size.y);
                Try(_down, Mathf.Ceil(r.yMax + gap), wanted.y, reach, _screen.y - size.y);
            }
            bool any = false;
            for (int x = 0; x < _across.Count; x++)
            {
                float dx = _across[x] - wanted.x;
                if (dx * dx >= nearest) break;
                for (int y = 0; y < _down.Count; y++)
                {
                    float dy = _down[y] - wanted.y, far = dx * dx + dy * dy;
                    if (far >= nearest) break;
                    Rect r = new Rect(_across[x], _down[y], size.x, size.y);
                    if (!Free(r, gap)) continue;
                    nearest = far;
                    best = r;
                    any = true;
                    break;
                }
            }
            return any;
        }

        /// <summary>Adds a place to try. The closest ones come first, so the search can stop early.</summary>
        private static void Try(List<float> places, float place, float wanted, float reach, float last)
        {
            float far = Mathf.Abs(place - wanted);
            if (place < 0f || place > last || far >= reach) return;
            int i = places.Count;
            places.Add(place);
            for (; i > 0 && Mathf.Abs(places[i - 1] - wanted) > far; i--) places[i] = places[i - 1];
            places[i] = place;
        }

        private bool Free(Rect r, float gap)
        {
            for (int i = 0; i < _near.Count; i++) if (Touch(_near[i], r, gap)) return false;
            return true;
        }

        private static bool Touch(Rect a, Rect b, float gap) { return a.xMin < b.xMax + gap && b.xMin < a.xMax + gap && a.yMin < b.yMax + gap && b.yMin < a.yMax + gap; }

        /// <summary>The game does a lot of work when something is moved, also when it is moved to where it already is.</summary>
        private static void MoveTo(UIComponent c, ref Vector2 now, Vector2 to)
        {
            if (now == to) return;
            now = to;
            c.relativePosition = to;
        }

        // Building

        private void Build(int size)
        {
            Destroy();
            _size = size;
            _kit = new UiKit(size / 100f);
            _root = _kit.Root<UIPanel>(RootName, 1, 1);
            _screen = Vector2.zero;
            // The map below can still be clicked.
            _root.isInteractive = false;
            // Behind the game's windows, like its own text at the mouse.
            _root.SendToBack();
            _card = _kit.Area(_root, 0, 0, CardWide, 10);
            _card.isInteractive = false;
            _card.isVisible = false;
            _ground = _kit.Shape(_card, UiKit.Box, Glass, 0, 0, CardWide, 10);
            _edge = _kit.Shape(_card, UiKit.Thin, UiKit.Line, 0, 0, CardWide, 10);
            _cardIs = Vector2.zero;
            _head = _kit.Label(_card, "", HeadText, true, UiKit.Light, CardSide, CardEnd - 1, CardWide - 2 * CardSide, HeadHigh, UIHorizontalAlignment.Left);
            _cells = _kit.Label(_card, "", RowText, false, UiKit.Soft, CardSide, CardEnd, CardWide - 2 * CardSide, HeadHigh, UIHorizontalAlignment.Right);
            _high = 0;
            Forget();
        }

        /// <summary>The same dark color as the window, with a little of the map behind it.</summary>
        private static Color32 Glass { get { Color32 c = UiKit.Ground; c.a = 232; return c; } }

        /// <summary>Every text is written again the next time it is used.</summary>
        private void Forget()
        {
            _headTenths = _cellTenths = int.MinValue;
            foreach (Chip c in _chips) c.Tenths = int.MinValue;
            foreach (Row r in _rows) r.Tenths = int.MinValue;
        }

        private Chip NewChip()
        {
            Chip c = new Chip();
            c.Tenths = int.MinValue;
            c.Root = _kit.Area(_root, 0, 0, 40, ChipHigh);
            c.Root.isInteractive = false;
            c.Ground = _kit.Shape(c.Root, UiKit.Box, Glass, 0, 0, 40, ChipHigh);
            c.Edge = _kit.Shape(c.Root, UiKit.Thin, UiKit.Line, 0, 0, 40, ChipHigh);
            c.Label = _kit.Label(c.Root, "", ChipText, true, UiKit.Light, 0, 0, 40, ChipHigh, UIHorizontalAlignment.Center);
            return c;
        }

        private void Widen(Chip c, float wide)
        {
            c.Wide = wide;
            _kit.Put(c.Ground, 0, 0, wide, ChipHigh);
            _kit.Put(c.Edge, 0, 0, wide, ChipHigh);
            c.Root.size = c.Ground.size;
            c.Label.width = c.Ground.width;
        }

        private Row NewRow()
        {
            Row r = new Row();
            r.Tenths = int.MinValue;
            r.Name = _kit.Label(_card, "", RowText, false, UiKit.Soft, 0, 0, CardWide, RowHigh, UIHorizontalAlignment.Left);
            r.Value = _kit.Label(_card, "", RowText, false, UiKit.Light, 0, 0, CardWide, RowHigh, UIHorizontalAlignment.Right);
            int side = Mathf.RoundToInt(CardSide * _kit.Scale);
            r.Name.padding = r.Value.padding = new RectOffset(side, side, 0, 0);
            return r;
        }

        /// <summary>The game does some work even when nothing changes.</summary>
        private static void Show(UIComponent c, bool on) { if (c.isVisibleSelf != on) c.isVisible = on; }

        /// <summary>Where a place on the map is on the screen, in pixels from the upper left corner. False when it is behind the camera.</summary>
        private bool OnScreen(Vector3 at, out Vector2 p)
        {
            Vector3 s = _camera.WorldToScreenPoint(at);
            p = new Vector2(s.x, _screen.y - s.y);
            return s.z > _camera.nearClipPlane;
        }
    }
}
