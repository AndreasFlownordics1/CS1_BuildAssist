using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using CS1BuildAssist;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using Input = CS1BuildAssist.Input;

namespace Bench
{
    /// <summary>Opens the game's own toolbar and gives the tests a mouse, a keyboard and a camera.</summary>
    public abstract class BenchTest : MonoBehaviour
    {
        protected const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string Out = Path.GetFullPath("Out");
        protected Stage Stage;
        /// <summary>The map, for the tests that build on it.</summary>
        protected City City;
        private readonly List<string> _errors = new List<string>();
        private readonly Dictionary<string, int> _errorCount = new Dictionary<string, int>();
        private string _report = "", _expected;
        private int _passed, _failed;

        /// <summary>Started by the editor. The rest happens in play mode, where the interface behaves as in the game.</summary>
        public static void Run()
        {
#if UNITY_EDITOR
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject o = new GameObject("BenchTest");
            switch (Setup[2])
            {
                case "plain": o.AddComponent<PlainTest>(); break;
                case "back": o.AddComponent<BackTest>(); break;
                case "roads": o.AddComponent<RoadsTest>(); break;
                case "window": o.AddComponent<WindowTest>(); break;
                case "measure": o.AddComponent<MeasureTest>(); break;
                case "steps": o.AddComponent<StepsTest>(); break;
                case "ruler": o.AddComponent<RulerTest>(); break;
                case "view": o.AddComponent<ViewTest>(); break;
                case "findit": o.AddComponent<FindItTest>(); break;
                case "rico": o.AddComponent<RicoTest>(); break;
                default: o.AddComponent<ToolbarTest>(); break;
            }
            EditorApplication.isPlaying = true;
#endif
        }

        /// <summary>The size of the screen, the game's folder and the name of the test.</summary>
        protected static string[] Setup { get { return File.ReadAllLines("setup.txt"); } }

        protected virtual bool WithMod { get { return true; } }
        protected virtual bool WithCity { get { return false; } }

        protected abstract IEnumerator Play();

        private void Awake() { Application.logMessageReceived += OnLog; }

        private void Update() { if (Stage != null) Stage.Hold(); }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert && !message.StartsWith("Localization")) return;
            if (_expected != null && message.StartsWith(_expected)) { _expected = null; return; }
            string key = message + "\n" + stack;
            int n;
            if (!_errorCount.TryGetValue(key, out n)) _errors.Add(key);
            _errorCount[key] = n + 1;
        }

        /// <summary>An error the test makes on purpose. It must come, and only once.</summary>
        protected void Expect(string message) { _expected = message; }

        private void Finish()
        {
            if (City != null) foreach (string e in City.Errors) OnLog("In the simulation: " + e, "", LogType.Exception);
            Check(_expected == null, "the test expected an error: " + _expected);
            foreach (string e in _errors) _report += "ERROR " + _errorCount[e] + " times: " + e + "\n";
            File.WriteAllText("test.txt", _report + _passed + " passed, " + _failed + " failed, " + _errors.Count + " errors\n");
#if UNITY_EDITOR
            EditorApplication.Exit(_failed == 0 && _errors.Count == 0 && _passed > 0 ? 0 : 1);
#endif
        }

        private void Start()
        {
            Directory.CreateDirectory(Out);
            StartCoroutine(Safely(Begin()));
        }

        /// <summary>Runs a test with everything it waits for. It always ends, and tells how far it got.</summary>
        private IEnumerator Safely(IEnumerator test)
        {
            const float longest = 130;
            Stack<IEnumerator> waiting = new Stack<IEnumerator>();
            waiting.Push(test);
            while (waiting.Count > 0)
            {
                IEnumerator now = waiting.Peek();
                bool more;
                try
                {
                    if (Time.realtimeSinceStartup > longest) throw new Exception("The test took too long.");
                    more = now.MoveNext();
                }
                catch (Exception e) { OnLog(e.ToString(), "", LogType.Exception); break; }
                if (!more) waiting.Pop();
                else if (now.Current is IEnumerator) waiting.Push((IEnumerator)now.Current);
                else yield return now.Current;
            }
            Finish();
        }

        private IEnumerator Begin()
        {
            string[] screen = Setup[0].Split('x');
            Stage = new Stage(Setup[1], LoadFont, delegate(Camera c) { Aim(c, int.Parse(screen[0]), int.Parse(screen[1])); return c; });
            foreach (string n in Stage.Notes) Note(n);
            BenchMouse.Wide = Stage.Camera.pixelWidth;
            BenchMouse.Tall = Stage.Camera.pixelHeight;
            BenchMouse.Visible = true;
            if (WithCity) City = Stage.MakeCity(Shader.Find("Bench/Lines"));
            Stage.Open();
            yield return null;
            if (WithMod) _loading.OnCreated(null);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Stage.LevelLoaded();
            Note("The game filled its toolbar in " + clock.ElapsedMilliseconds + " ms, with " + Stage.Nets.Count + " nets and " + Stage.Buildings.Count + " buildings.");
            yield return Play();
        }

        protected void Note(string line) { _report += "  " + line + "\n"; }

        protected void Check(bool ok, string name) { if (ok) _passed++; else { _failed++; _report += "FAILED: " + name + "\n"; } }

        private static Font LoadFont(string name)
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/" + (name.Contains("Semibold") ? "OpenSansSemibold" : "OpenSans") + ".ttf");
#else
            return null;
#endif
        }

        // The mod

        private readonly Loading _loading = new Loading();
        protected Controller Mod { get { return Controller.Current; } }
        protected CS1BuildAssist.Settings Now { get { return Mod.Settings; } }

        protected IEnumerator StartMod()
        {
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            _loading.OnLevelLoaded(ICities.LoadMode.LoadGame);
            Note("The mod started in " + clock.ElapsedMilliseconds + " ms.");
            Check(Mod != null && Mod.Problem == null, "the mod starts without a problem");
            return Frames(3);
        }

        protected IEnumerator StopMod() { _loading.OnLevelUnloading(); return Frames(3); }

        /// <summary>What the window does when the player changes something.</summary>
        protected IEnumerator Change(Action<CS1BuildAssist.Settings> what) { Mod.Change(what); return Frames(3); }

        // Finding things

        protected UITabstrip MainTabs { get { return UIView.Find<UITabstrip>("MainToolstrip"); } }
        /// <summary>The page that is open.</summary>
        protected UIComponent Page { get { return MainTabs.tabPages.components[MainTabs.selectedIndex]; } }
        protected UITabstrip Tabs { get { return Page.Find<UITabstrip>("GroupToolstrip"); } }
        /// <summary>The dark area behind the icons.</summary>
        protected UITabContainer Area { get { return Page.Find<UITabContainer>("GTSContainer"); } }
        protected UIScrollablePanel List { get { return Area.components[Area.selectedIndex].Find<UIScrollablePanel>("ScrollablePanel"); } }

        protected static List<UIComponent> Icons(UIScrollablePanel list)
        {
            List<UIComponent> icons = new List<UIComponent>();
            foreach (UIComponent c in list.components) if (c.isVisible) icons.Add(c);
            return icons;
        }

        /// <summary>False for the lines between the groups, and for the entries that open a window of their own.</summary>
        protected bool HasIcons(int mainTab) { return MainTabs.tabPages.components[mainTab].GetComponent<GeneratedGroupPanel>() != null; }

        protected UIComponent Tab(string name)
        {
            foreach (UIComponent c in Tabs.components) if (c.name == name) return c;
            throw new Exception("There is no tab called " + name + ".");
        }

        protected static IEnumerable<T> All<T>(Component inside) where T : UIComponent
        {
            foreach (T c in inside.GetComponentsInChildren<T>()) if (c.isVisible) yield return c;
        }

        // The numbers on the map

        protected UIPanel Numbers { get { return UIView.Find<UIPanel>(Readouts.RootName); } }

        /// <summary>It is always the first part.</summary>
        protected UIPanel Card
        {
            get
            {
                UIPanel root = Numbers;
                return root == null || root.childCount == 0 ? null : (UIPanel)root.components[0];
            }
        }

        /// <summary>Everything on the card, with a comma between its lines. Nothing when there is no card.</summary>
        protected string OnCard
        {
            get
            {
                if (Card == null || !Card.isVisible) return "";
                string all = "";
                float line = 0f;
                foreach (UILabel l in All<UILabel>(Card))
                {
                    if (l.text == "") continue;
                    float middle = Place(l).center.y;
                    all += (all == "" ? "" : Mathf.Abs(middle - line) > 4f ? ", " : " ") + l.text;
                    line = middle;
                }
                return all;
            }
        }

        /// <summary>Where something is on the screen, in the interface's own units.</summary>
        protected Rect Place(UIComponent c)
        {
            // They go around: top left, top right, bottom right, bottom left.
            Vector3[] corners = c.GetCorners();
            float units = Stage.View.PixelsToUnits(), left = -Stage.View.GetScreenResolution().x / 2, top = Stage.View.GetScreenResolution().y / 2;
            Vector3 origin = Stage.View.transform.position;
            Vector2 a = (corners[0] - origin) / units, b = (corners[2] - origin) / units;
            return Rect.MinMaxRect(a.x - left, top - a.y, b.x - left, top - b.y);
        }

        /// <summary>Every part of something stands on whole pixels of the screen, so its lines and text are sharp.</summary>
        protected void CheckSharp(string what, UIComponent root)
        {
            string blurred = "";
            int count = 0;
            foreach (UIComponent c in root.GetComponentsInChildren<UIComponent>())
            {
                // The knob of a slider is round and stands where the value is.
                UISlider s = c.GetComponentInParent<UISlider>();
                if (c.size.x * c.size.y == 0f || s != null && c.transform.IsChildOf(s.thumbObject.transform)) continue;
                Vector3[] corners = c.GetCorners();
                Vector3 a = Stage.Camera.WorldToScreenPoint(corners[0]), b = Stage.Camera.WorldToScreenPoint(corners[2]);
                if (Whole(a) && Whole(b) || ++count > 3) continue;
                blurred += " | " + c.GetType().Name + " from " + a.x + ", " + a.y + " to " + b.x + ", " + b.y;
            }
            Check(count == 0, what + " is sharp" + (count > 0 ? ", but " + count + " parts are not" + blurred : ""));
        }

        private static bool Whole(Vector3 v) { return Mathf.Abs(v.x - Mathf.Round(v.x)) < 0.03f && Mathf.Abs(v.y - Mathf.Round(v.y)) < 0.03f; }

        /// <summary>Where the icons in a list can be seen. The game cuts them off at the padding.</summary>
        protected Rect Seen(UIScrollablePanel list)
        {
            Rect all = Place(list);
            float scale = all.height / list.height;
            RectOffset pad = list.scrollPadding;
            return Rect.MinMaxRect(all.xMin + pad.left * scale, all.yMin + pad.top * scale, all.xMax - pad.right * scale, all.yMax - pad.bottom * scale);
        }

        protected static bool Near(Rect a, Rect b) { return Mathf.Abs(a.xMin - b.xMin) + Mathf.Abs(a.yMin - b.yMin) + Mathf.Abs(a.xMax - b.xMax) + Mathf.Abs(a.yMax - b.yMax) < 1f; }

        /// <summary>The game cuts off text that is too wide or too tall.</summary>
        protected static bool Fits(UITextComponent c, string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            UILabel l = c as UILabel;
            bool wrap = l != null && l.wordWrap;
            float wide = c.width - (l == null ? ((UIButton)c).textPadding.horizontal : 0);
            using (UIFontRenderer r = c.font.ObtainRenderer())
            {
                r.maxSize = new Vector2(wrap ? wide : 9999f, 9999f);
                r.wordWrap = wrap;
                r.multiLine = true;
                r.pixelRatio = 1f;
                r.textScale = c.textScale;
                Vector2 size = r.MeasureString(text);
                return size.x <= wide && size.y <= c.height + 1f;
            }
        }

        // The mouse and the keys. The game reads them once in each frame.

        protected IEnumerator Point(UIComponent c) { return Point(c, 0.5f, 0.5f); }

        protected IEnumerator Point(UIComponent c, float across, float down)
        {
            if (c == null) throw new Exception("The test did not find what it wanted to point at.");
            Vector3[] corners = c.GetCorners();
            Input.mousePosition = Stage.Camera.WorldToScreenPoint(corners[0] + (corners[1] - corners[0]) * across + (corners[3] - corners[0]) * down);
            return Frames(2);
        }

        /// <summary>Points at a place on the map. The numbers there follow in the same frame.</summary>
        protected IEnumerator Point(Vector3 place) { Input.mousePosition = City.OnScreen(place); return Frames(3); }

        /// <summary>A click on the map where the mouse is.</summary>
        protected IEnumerator Click(int button) { City.Click(button); return Frames(3); }

        protected IEnumerator Click(Vector3 place) { yield return Point(place); yield return Click(0); }

        protected IEnumerator PointAway() { Input.mousePosition = new Vector3(Stage.Camera.pixelWidth * 0.5f, Stage.Camera.pixelHeight * 0.9f); return Frames(2); }

        protected IEnumerator Press(bool down) { Input.Down = down; return Frames(2); }

        protected IEnumerator Click(UIComponent c) { return Click(c, 0.5f, 0.5f); }

        protected IEnumerator Click(UIComponent c, float across, float down)
        {
            yield return Point(c, across, down);
            yield return Press(true);
            yield return Press(false);
        }

        protected IEnumerator Wheel(float turns) { Input.Wheel = turns; yield return null; Input.Wheel = 0; yield return Frames(2); }

        /// <summary>For the mod's own shortcuts.</summary>
        protected IEnumerator Shortcut(params KeyCode[] keys)
        {
            Input.Keys = keys;
            Input.PressedAt = Time.frameCount + 1;
            yield return Frames(2);
            Input.Keys = new KeyCode[0];
            yield return null;
        }

        /// <summary>For the part of the interface that has the focus.</summary>
        protected IEnumerator Key(KeyCode key)
        {
            typeof(UIInput).GetMethod("ProcessKeyEvent", Hidden).Invoke(Stage.View.GetComponent<UIInput>(), new object[] { UnityEngine.EventType.KeyDown, key, EventModifiers.None });
            return Frames(2);
        }

        protected IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        protected IEnumerator Wait(float seconds) { for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;) yield return null; }

        /// <summary>A click on the page that is open would close it.</summary>
        protected IEnumerator OpenPage(int mainTab) { return MainTabs.selectedIndex == mainTab ? Frames(1) : Click(MainTabs.components[mainTab]); }

        /// <summary>
        /// Opens the same pages in the same order and picks the same things with and without the mod, so that what is left behind can be
        /// compared. The game makes some of its parts the first time they are used.
        /// </summary>
        protected IEnumerator Tour()
        {
            for (int i = 0; i < MainTabs.childCount; i++)
            {
                if (!HasIcons(i)) continue;
                yield return OpenPage(i);
                List<UIComponent> icons = Icons(List);
                if (icons.Count == 0) continue;
                ((UIButton)icons[icons.Count - 1]).SimulateClick();
                ((UIButton)icons[0]).SimulateClick();
            }
            yield return OpenPage(0);
            for (int i = Tabs.childCount - 1; i >= 0; i--) yield return Click(Tabs.components[i]);
            yield return PointAway();
            yield return Wait(1f);
        }

        /// <summary>Judges the open page as a player would: is everything there, whole and out of the way of the rest?</summary>
        protected void CheckPage(string when)
        {
            int rows = Mod.Folded ? 1 : Now.Rows;
            UIScrollablePanel list = List;
            Rect area = Place(Area), seen = Seen(list), bar = Place(UIView.Find("TSBar")), close = Place(UIView.Find("TSCloseButton"));
            List<UIComponent> icons = Icons(list);
            float scale = Place(list).height / list.height;
            string bad = "";
            if (scale > Now.Size / 100f + 0.001f || (scale < Now.Size / 100f - 0.001f && area.xMax < close.xMin - 1f)) bad += ", the size is " + scale;
            if (Mathf.Abs(area.yMax - bar.yMin) > 2.5f || Mathf.Abs(area.height - (5 + 104 * rows) * scale) > 1f) bad += ", the area is " + area;
            if (area.xMax > close.xMin + 0.1f || area.yMin < 0) bad += ", it is in the way of the close button: " + area.xMax + " and " + close.xMin;
            if (seen.xMin < area.xMin || seen.xMax > area.xMax) bad += ", the icons go outside";

            // Whole icons in whole rows, and as many in a row as chosen or as there is room for.
            int whole = 0, cut = 0, wide = 0;
            float first = float.NaN;
            foreach (UIComponent i in icons)
            {
                Rect r = Place(i);
                if (Mathf.Abs(r.width - 109 * scale) > 0.5f || Mathf.Abs(r.height - 100 * scale) > 0.5f) bad += ", an icon is " + r.width + " by " + r.height;
                if (r.xMin > seen.xMin - 0.5f && r.xMax < seen.xMax + 0.5f && r.yMin > seen.yMin - 0.5f && r.yMax < seen.yMax + 0.5f)
                {
                    whole++;
                    if (float.IsNaN(first)) first = r.yMin;
                    if (Mathf.Abs(r.yMin - first) < 0.5f) wide++;
                }
                else if (r.xMax > seen.xMin + 0.5f && r.xMin < seen.xMax - 0.5f && r.yMax > seen.yMin + 0.5f && r.yMin < seen.yMax - 0.5f) cut++;
            }
            int columns = Mathf.Clamp(Mathf.FloorToInt((close.xMin - area.xMin) / scale / 109f - 97f / 109f), 7, Now.Columns);
            if (cut > 0) bad += ", " + cut + " icons are cut";
            if (icons.Count > 0 && wide != Mathf.Min(columns, icons.Count)) bad += ", " + wide + " in a row instead of " + columns;
            int left = icons.Count - rows * columns;
            if (list.scrollPosition == Vector2.zero && whole != Mathf.Min(icons.Count, rows * columns)) bad += ", " + whole + " of " + icons.Count + " icons are seen";

            UIComponent scroll = list.parent.Find("CS1_BuildAssist_Scrollbar"), fold = UIView.Find("CS1_BuildAssist_Fold"), open = UIView.Find("CS1_BuildAssist_Open");
            if (rows > 1 && scroll.isVisible != left > 0) bad += ", the scrollbar is wrong";
            if (rows == 1 && scroll != null && scroll.isVisible) bad += ", the scrollbar is still there";
            if (scroll != null && scroll.isVisible && (Place(scroll).xMin < seen.xMax || Place(scroll).xMax > area.xMax || Place(scroll).yMax > area.yMax)) bad += ", the scrollbar is at " + Place(scroll);

            // The buttons at the end of the row of tabs.
            UIComponent ruler = UIView.Find("CS1_BuildAssist_Ruler");
            if (!open.isVisible || fold.isVisible != Now.Rows > 1 || ruler.isVisible != Now.Ruler) bad += ", a button is wrong";
            Rect end = Place(ruler.isVisible ? ruler : fold.isVisible ? fold : open), last = Place(open);
            if (Mathf.Abs(last.xMax - end.xMin - ((ruler.isVisible ? 1 : 0) + (fold.isVisible ? 1 : 0)) * 32f * scale - 30f * scale) > 0.5f) bad += ", the buttons are from " + end.xMin + " to " + last.xMax;
            if (last.xMax > area.xMax || Mathf.Abs(last.yMax - area.yMin) > 1f) bad += ", the button is at " + last;
            foreach (UIComponent t in Tabs.components) if (t.isVisible && Tabs.isVisible && Place(t).xMax > end.xMin) bad += ", " + t.name + " is under the button";
            Check(bad == "", when + bad);
        }

        /// <summary>What the mod does in every frame has to be too little to notice, and must leave nothing for the game to clean up.</summary>
        protected void CheckCost(string when)
        {
            const int times = 3000;
            Action keys = (Action)Delegate.CreateDelegate(typeof(Action), Mod, typeof(Controller).GetMethod("Update", Hidden));
            Action rest = (Action)Delegate.CreateDelegate(typeof(Action), Mod, typeof(Controller).GetMethod("LateUpdate", Hidden));
            keys(); rest();
            long memory = GC.GetTotalMemory(true);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < times; i++) { keys(); rest(); }
            double each = clock.Elapsed.TotalMilliseconds * 1000 / times;
            long left = (GC.GetTotalMemory(false) - memory) / times;
            Note("The mod uses " + each.ToString("0") + " microseconds and " + left + " bytes in each frame " + when + ".");
            Check(each < 100 && left == 0, "the mod costs next to nothing in a frame");
            // The toolbar changes for every step the player drags the slider for columns, and has to keep up with the mouse.
            const int steps = 20;
            int columns = Now.Columns;
            clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < steps; i++) Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Columns = 7 + i % 2; });
            double step = clock.Elapsed.TotalMilliseconds / steps;
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Columns = columns; });
            Note("Another number of columns takes " + step.ToString("0") + " ms.");
            Check(step < 100, "the toolbar keeps up with the slider for columns");
        }

        /// <summary>True when the icon that is chosen can be seen.</summary>
        protected bool SeesChosen()
        {
            foreach (UIComponent c in Icons(List))
            {
                UIButton b = c as UIButton;
                if (b == null || b.state != UIButton.ButtonState.Focused) continue;
                Rect r = Place(b), seen = Seen(List);
                return r.xMin > seen.xMin - 0.5f && r.xMax < seen.xMax + 0.5f && r.yMin > seen.yMin - 0.5f && r.yMax < seen.yMax + 0.5f;
            }
            return false;
        }

        // Pictures

        protected static void Aim(Camera camera, int wide, int tall)
        {
            // The editor complains when a camera in use gets another target.
            camera.enabled = false;
            camera.targetTexture = new RenderTexture(wide, tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.enabled = true;
        }

        protected IEnumerator Shoot(string name)
        {
            yield return Frames(3);
            Camera camera = Stage.Camera;
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = camera.targetTexture;
            // About the color of a meadow, so the edges of the toolbar can be judged.
            camera.clearFlags = City == null ? CameraClearFlags.SolidColor : CameraClearFlags.Depth;
            camera.backgroundColor = new Color(0.32f, 0.38f, 0.24f);
            if (City != null) City.Draw();
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            Texture2D t = new Texture2D(camera.pixelWidth, camera.pixelHeight, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), t.EncodeToPNG());
            Destroy(t);
        }
    }
}
