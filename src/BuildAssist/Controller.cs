using System;
using System.IO;
using ColossalFramework.IO;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Owns the settings for one loaded city and runs the parts of the mod. A part that fails gives the game its own back and stays off,
    /// and the others go on.
    /// </summary>
    public class Controller : MonoBehaviour
    {
        private const int Toolbars = 0, Tabs = 1, Snaps = 2, Measures = 3, Steps = 4, Rulers = 5, Views = 6, Icons = 7, Window = 8;
        private static readonly string[] InLog = { "Toolbar", "Road tabs", "Snapping", "Measuring", "Angle steps", "Ruler", "View", "Problem icons", "Window" };
        private static readonly string[] InWindow = { Text.Toolbar, Text.RoadTabs, Text.Snapping, Text.Measures, Text.AngleSteps, Text.Ruler, Text.View, Text.ProblemIcons };
        private const float SaveAfter = 1f;

        public static Controller Current { get; private set; }
        public static string FilePath { get { return Path.Combine(DataLocation.localApplicationData, "CS1_BuildAssist.xml"); } }

        public Settings Settings { get; private set; }

        private readonly bool[] _broken = new bool[InLog.Length];
        private OldMods _old;
        private Toolbar _toolbar;
        private RoadTabs _tabs;
        private Snapping _snapping;
        /// <summary>Used by the ruler, and by the numbers while the player builds. Never by both at the same time.</summary>
        private Readouts _numbers;
        private Measuring _measuring;
        private Ruler _ruler;
        private volatile AngleSteps _steps;
        private View _view;
        private ProblemIcons _icons;
        private Panel _panel;
        private Action _tickToolbar, _tickSnapping, _tickMeasures, _tickRuler, _tickSteps, _lateSteps, _tickPanel, _example, _drawMeasures, _drawRuler;
        private Action _tickView, _viewRendering, _viewRendered, _viewDrawing, _iconsRendering, _iconsRendered, _iconsDrawing;
        private RenderManager.CameraInfo _camera;
        private Camera _main;
        private bool _folded, _closed, _unsaved, _shown;
        private float _saveAt;

        public static void Begin()
        {
            Controller c = new GameObject("CS1_BuildAssist").AddComponent<Controller>();
            c.Open();
            Current = c;
        }

        public static void Stop()
        {
            if (Current == null) return;
            Controller c = Current;
            Current = null;
            c.Close();
            Destroy(c.gameObject);
        }

        private void Open()
        {
            float since = Time.realtimeSinceStartup;
            Settings = Settings.Load(FilePath, Mod.Log);
            _old = new OldMods();
            Try(Toolbars, delegate { _old = OldMods.Find(); });
            Try(Tabs, delegate { _tabs = new RoadTabs(); });
            Try(Toolbars, delegate { _toolbar = new Toolbar(ToggleFold, ToggleWindow, ToggleRuler, delegate(Action what) { Try(Toolbars, what); }); });
            Try(Snaps, delegate { _snapping = new Snapping(); });
            Try(Measures, delegate { _measuring = new Measuring(OnMap()); });
            Try(Steps, delegate { _steps = new AngleSteps(); });
            Try(Rulers, delegate { _ruler = new Ruler(OnMap(), delegate(Action what) { Try(Rulers, what); }); });
            Try(Views, delegate { _view = new View(); Overlay.Make(); });
            Try(Icons, delegate { _icons = new ProblemIcons(); Overlay.Make(); });
            Try(Views, CopyToggleIt);
            Camera.onPreCull += BeforeDrawing;
            _tickToolbar = delegate { _toolbar.ShowRuler(HasRuler, HasRuler && _ruler.On); _toolbar.Tick(); };
            _tickSnapping = delegate { if (_snapping.Tick(Settings)) { SaveSoon(); if (_panel != null) _panel.Refresh(); } };
            _tickMeasures = TickMeasures;
            _tickRuler = TickRuler;
            _tickSteps = TickSteps;
            _lateSteps = delegate { _steps.LateTick(); };
            _drawMeasures = delegate { _measuring.Draw(_camera); };
            _drawRuler = delegate { _ruler.Draw(_camera); };
            _tickView = _view == null ? (Action)null : _view.Tick;
            _viewRendering = delegate { _view.BeforeRendering(); };
            _viewRendered = delegate { _view.Release(); };
            _viewDrawing = delegate { _view.BeforeDrawing(_main); };
            _iconsRendering = delegate { _icons.BeforeRendering(); };
            _iconsRendered = delegate { _icons.Release(); };
            _iconsDrawing = delegate { _icons.BeforeDrawing(); };
            _tickPanel = delegate { if (_panel.Outdated) RebuildPanel(); _panel.Tick(); };
            _example = delegate { _panel.Example(_numbers); };
            Apply();
            Mod.Log("Ready in " + Mathf.RoundToInt((Time.realtimeSinceStartup - since) * 1000f) + " ms. " + (Names(_old) ?? "None of the mods it replaces are on."));
        }

        /// <summary>
        /// Toggle It! is still on, so this part is off. What is chosen there is copied every time, and the city looks the same on the day the
        /// player turns it off.
        /// </summary>
        private void CopyToggleIt()
        {
            if (_old.ToggleIt == null) return;
            try
            {
                if (!ToggleItFile.Copy(ToggleItFile.Name, Settings)) return;
                Mod.Log("Copied the choices from " + _old.ToggleIt);
                SaveSoon();
            }
            catch (Exception e) { Mod.Log("The choices from " + _old.ToggleIt + " could not be read. " + e); }
        }

        /// <summary>The numbers on the map. The first who needs them makes them, so one part can go on without the other.</summary>
        private Readouts OnMap()
        {
            if (_numbers != null) return _numbers;
            Readouts r = new Readouts();
            r.Prepare(Settings.TextSize);
            Overlay.Make();
            return _numbers = r;
        }

        private void Close()
        {
            _closed = true;
            Camera.onPreCull -= BeforeDrawing;
            if (_unsaved) Save();
            for (int part = 0; part < _broken.Length; part++) if (!_broken[part]) GiveBack(part);
            if (_numbers != null) _numbers.Destroy();
            Roads.Forget();
        }

        /// <summary>After the game's tools, and before the game draws its interface.</summary>
        private void Update()
        {
            if (_closed) return;
            AfterRendering();
            if (!Shortcuts.Typing)
            {
                if (Shortcuts.Pressed(Settings.OpenKey)) ToggleWindow();
                if (Shortcuts.Pressed(Settings.FoldKey) && _toolbar != null && _toolbar.Showing) ToggleFold();
                if (Shortcuts.Pressed(Settings.RulerKey)) ToggleRuler();
                if (HasIcons && Shortcuts.Pressed(Settings.IconsKey)) Change(delegate(Settings s) { s.ProblemIcons = !s.ProblemIcons; });
            }
            _shown = false;
            Try(Steps, _tickSteps);
            Try(Measures, _tickMeasures);
            Try(Rulers, _tickRuler);
            if (_shown || _numbers == null) return;
            if (_panel != null && _panel.OnNumbers && (HasMeasures || HasRuler)) Try(Window, _example);
            else _numbers.Hide();
        }

        private void TickSteps()
        {
            bool was = _steps.On;
            _steps.Tick(_old.Precision == null && !Shortcuts.Typing && Shortcuts.Held(Settings.StepKey), Settings.AngleStep);
            // What the player has chosen for this kind of road, also when it was changed while the key was down.
            if (was && !_steps.On) Try(Snaps, delegate { _snapping.Refresh(Settings); });
        }

        private void TickMeasures()
        {
            if (!HasMeasures) _measuring.Stop();
            else _shown |= _measuring.Tick(Settings, More, _broken[Steps] ? Vector3.zero : _steps.Basis);
        }

        private void TickRuler()
        {
            if (!HasRuler) _ruler.Close();
            else _shown |= _ruler.Tick(Settings, More, Shortcuts.Held(Settings.StepKey) && !Shortcuts.Typing ? Settings.AngleStep : 0);
        }

        /// <summary>True when the player asks for every number there is.</summary>
        private bool More { get { return Settings.AllNumbers || Shortcuts.Shift; } }

        private bool HasMeasures { get { return Settings.Measure && _old.MeasureIt == null && _old.Precision == null && !_broken[Measures]; } }

        private bool HasRuler { get { return Settings.Ruler && _old.MeasureIt == null && !_broken[Rulers]; } }

        private void ToggleRuler() { if (HasRuler) Try(Rulers, _ruler.Toggle); }

        private bool HasIcons { get { return _old.ToggleIt == null && _old.NoProblems == null && !_broken[Icons]; } }

        /// <summary>The game puts its picture together now. What the player does not want to see is left out until it is done.</summary>
        public void BeforeRendering()
        {
            if (_closed) return;
            Try(Views, _viewRendering);
            Try(Icons, _iconsRendering);
        }

        public void AfterRendering()
        {
            if (_closed) return;
            Try(Views, _viewRendered);
            Try(Icons, _iconsRendered);
        }

        /// <summary>Unity calls this for every camera, right before it looks at the city.</summary>
        private void BeforeDrawing(Camera camera)
        {
            if (_closed) return;
            if (_main == null) _main = Camera.main;
            if (_main != camera) return;
            Try(Views, _viewDrawing);
            Try(Icons, _iconsDrawing);
        }

        /// <summary>The game draws its lines on the map now.</summary>
        public void Draw(RenderManager.CameraInfo camera)
        {
            if (_closed) return;
            // Last of all, so everything the game wanted to draw is there. Our own lines have the colors of the game's tools.
            AfterRendering();
            _camera = camera;
            Try(Measures, _drawMeasures);
            Try(Rulers, _drawRuler);
        }

        /// <summary>Used by the simulation, which runs beside everything else here. Null while there is nothing to do.</summary>
        public AngleSteps Holding { get { return _closed ? null : _steps; } }

        /// <summary>After the game has handled the mouse and the keys.</summary>
        private void LateUpdate()
        {
            if (_closed) return;
            Try(Steps, _lateSteps);
            Try(Views, _tickView);
            Try(Toolbars, _tickToolbar);
            // While the key for whole steps is down, the snapping is not what the player has chosen.
            if (_steps == null || !_steps.On) Try(Snaps, _tickSnapping);
            if (_panel != null) Try(Window, _tickPanel);
            if (_unsaved && Time.realtimeSinceStartup > _saveAt) Save();
        }

        /// <summary>Changes a setting and uses it at once.</summary>
        public void Change(Action<Settings> change)
        {
            change(Settings);
            Settings.Repair();
            Apply();
            SaveSoon();
            if (_panel != null) Try(Window, _panel.Refresh);
        }

        /// <summary>True while the player has folded the toolbar to one row.</summary>
        public bool Folded { get { return _folded; } }

        /// <summary>For the place of the window, which changes nothing else.</summary>
        public void SaveSoon()
        {
            _unsaved = true;
            _saveAt = Time.realtimeSinceStartup + SaveAfter;
        }

        /// <summary>The most columns there is room for on this screen, at the size the player has chosen.</summary>
        public int MostColumns { get { return _toolbar == null ? Layout.MostColumns : _toolbar.MostColumns(Settings.Size / 100f); } }

        /// <summary>Where the toolbar ends, or null when there is none.</summary>
        public Vector2? ToolbarCorner { get { return _toolbar == null ? (Vector2?)null : _toolbar.TopRight; } }

        /// <summary>What the player should know, or null when all is well.</summary>
        public string Problem
        {
            get
            {
                for (int i = 0; i < InWindow.Length; i++) if (_broken[i]) return string.Format(Text.Broken, InWindow[i]);
                return Names(_old);
            }
        }

        private static string Names(OldMods old)
        {
            string names = old.Names;
            if (names == null) return null;
            string[] each = names.Split(',');
            int many = each.Length;
            // There is room for five of the names.
            if (many > 5) names = string.Format(Text.AndMore, string.Join(",", each, 0, 4), many - 4);
            return string.Format(many == 1 ? Text.OldMod : many < 4 ? Text.OldMods : Text.ManyOldMods, names);
        }

        private void Apply()
        {
            Try(Tabs, delegate { _tabs.Set(Settings.RoadTabs && _old.RoadTabs == null); });
            Try(Toolbars, delegate { _toolbar.Use(Settings, Settings.OwnToolbar && _old.Toolbar == null, _folded); });
            Try(Snaps, delegate { _snapping.Set(Settings.OwnSnapping && _old.Snapping == null); _snapping.Refresh(Settings); });
            Try(Views, delegate { _view.Use(_old.ToggleIt == null ? Settings : null, Settings.Chirper); });
            Try(Icons, delegate { _icons.Use(HasIcons ? Settings : null); });
        }

        private void ToggleFold()
        {
            if (Settings.Rows < 2) return;
            _folded = !_folded;
            Apply();
        }

        private void ToggleWindow()
        {
            Try(Window, delegate
            {
                if (_panel == null) _panel = new Panel(this);
                _panel.Toggle();
            });
        }

        /// <summary>Everything in the window is drawn for one size of the screen.</summary>
        private void RebuildPanel()
        {
            bool open = _panel.IsOpen;
            _panel.Destroy();
            _panel = new Panel(this);
            if (open) _panel.Toggle();
        }

        /// <summary>An error would come back in every frame, so the first one turns the part off.</summary>
        private void Try(int part, Action what)
        {
            if (_broken[part]) return;
            try { what(); }
            catch (Exception e)
            {
                _broken[part] = true;
                Debug.LogError("[CS1_BuildAssist] " + InLog[part] + " stopped. " + e);
                GiveBack(part);
                if (_panel != null && part != Window) Try(Window, _panel.Refresh);
            }
        }

        private void GiveBack(int part)
        {
            try
            {
                if (part == Toolbars && _toolbar != null) _toolbar.Remove();
                if (part == Tabs && _tabs != null) _tabs.Set(false);
                if (part == Snaps && _snapping != null) _snapping.Set(false);
                if (part == Measures && _measuring != null) _measuring.Stop();
                if (part == Rulers && _ruler != null) _ruler.Destroy();
                if (part == Steps && _steps != null) { AngleSteps s = _steps; _steps = null; s.Release(); }
                if (part == Views && _view != null) _view.Use(null, true);
                if (part == Icons && _icons != null) _icons.Use(null);
                if (part == Window && _panel != null) { Panel p = _panel; _panel = null; p.Destroy(); }
            }
            catch (Exception e) { Debug.LogError("[CS1_BuildAssist] " + e); }
        }

        private void Save()
        {
            _unsaved = false;
            try { Settings.Save(FilePath); }
            catch (Exception e) { Mod.Log("Settings could not be saved. " + e); }
        }
    }
}
