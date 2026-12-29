using System;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Shows or hides names, lines, zones and more on the map. The game's own choices are only changed while it draws, and put back right
    /// after. So the game and its tools never see anything but what they chose themselves, and there is nothing to clean up in the city.
    /// </summary>
    public class View
    {
        /// <summary>No tool in the game uses this number, so the game puts its maps away as soon as anything else asks for a view.</summary>
        private const InfoManager.SubInfoMode Ours = (InfoManager.SubInfoMode)(-2);
        private const float Dark = 0.27f;
        private static readonly string[] GridColors = { "_ZoneEdgeColor", "_ZoneEdgeColorInfo", "_ZoneEdgeColorOccupied", "_ZoneEdgeColorOccupiedInfo" };
        private static readonly string[] FillColors = { "_ZoneFillColor", "_ZoneFillColorInfo" };
        private static readonly string[] ObjectColor = { "_InfoObjectColor" };

        private readonly Func<GameAreaManager, float> _border;
        private readonly Action<GameAreaManager, float> _setBorder;
        private readonly FieldInfo _forced;
        private readonly int _buildings;
        private readonly Hidden _grid = new Hidden(GridColors), _fill = new Hidden(FillColors), _object = new Hidden(ObjectColor);
        private readonly Maps _maps = new Maps();
        private UILabel _text, _lengths;
        private bool _icons = true;
        private Settings _s;
        /// <summary>False hides Chirper, also while Toggle It! has the rest of the map.</summary>
        private bool _chirper = true;
        private ChirpPanel _chirp;
        private AudioClip _sound;
        private bool _chirpHeld, _chirpVisible;

        // What the game chose, while something else is there.
        private bool _held, _heldForCamera, _contours, _zones, _districts, _parks, _names, _roadNames;
        private float _borderWas;
        private int _mask;
        private Camera _camera;
        private UITextureAtlas _atlas;
        private float _valid, _warning, _error, _validInfo, _warningInfo, _errorInfo;

        public View()
        {
            _border = Fields.Reader<GameAreaManager, float>("m_borderAlpha");
            _setBorder = Fields.Writer<GameAreaManager, float>("m_borderAlpha");
            _forced = typeof(ToolBase).GetField("m_forcedInfoMode", BindingFlags.Static | BindingFlags.NonPublic);
            if (_forced == null || _forced.FieldType != typeof(InfoManager.InfoMode)) throw new MissingFieldException("The game's ToolBase no longer has m_forcedInfoMode.");
            _buildings = LayerMask.NameToLayer("Buildings");
        }

        /// <param name="s">Null leaves the map to the game.</param>
        /// <param name="chirper">False hides Chirper, its sound, and a message that tries to open it.</param>
        public void Use(Settings s, bool chirper)
        {
            Release();
            _s = s;
            _chirper = chirper;
            _grid.Hide(s != null && !s.ZoneGrid, Color.clear);
            _fill.Hide(s != null && !s.ZoneColors, Color.clear);
            _object.Hide(s != null && s.DarkInfoViews, new Color(Dark, Dark, Dark, 1f).linear);
            if (s == null || s.ToolText) GiveBack(ref _text);
            if (s == null || s.ToolLengths) GiveBack(ref _lengths);
            if (s == null || s.InfoViews) _maps.Close();
            if (chirper) RestoreChirper();
            else HoldChirper();
            bool icons = s == null || s.DistrictIcons;
            if (icons == _icons) return;
            _icons = icons;
            // The names are drawn once and kept. The simulation changes the same tables, so the game has to ask for it there.
            SimulationManager.instance.AddAction(delegate { DistrictManager.instance.NamesModified(); DistrictManager.instance.ParkNamesModified(); });
        }

        /// <summary>After the game has handled the mouse and the keys.</summary>
        public void Tick()
        {
            if (_s != null)
            {
                if (!_s.ToolText) Clear(ToolBase.cursorInfoLabel, ref _text);
                if (!_s.ToolLengths) Clear(ToolBase.extraInfoLabel, ref _lengths);
            }
            // A new message can open Chirper again, and Auto-open in the game's options does the same. Hide() is only called while it is
            // showing, so the closing animation is not started again in every frame.
            if (!_chirper) HoldChirper();
        }

        /// <summary>
        /// Hides the bird and the messages, and takes the sound away. The volume is left alone, because the game would write a new one to
        /// its own settings.
        /// </summary>
        private void HoldChirper()
        {
            ChirpPanel panel = ChirpPanel.instance;
            if (panel == null) return;
            if (!_chirpHeld)
            {
                _chirp = panel;
                _sound = panel.m_NotificationSound;
                _chirpVisible = panel.component != null && panel.component.isVisible;
                _chirpHeld = true;
            }
            panel.m_NotificationSound = null;
            if (panel.isShowing) panel.Hide();
            if (panel.component != null && panel.component.isVisible) panel.component.isVisible = false;
        }

        /// <summary>The bird, the sound and the game's own choice of when the messages open.</summary>
        private void RestoreChirper()
        {
            if (!_chirpHeld) return;
            _chirpHeld = false;
            if (_chirp != null)
            {
                _chirp.m_NotificationSound = _sound;
                if (_chirp.component != null) _chirp.component.isVisible = _chirpVisible;
            }
            _chirp = null;
            _sound = null;
        }

        /// <summary>The game writes the text and shows it again in every frame, but never touches how solid it is.</summary>
        private static void Clear(UILabel label, ref UILabel hidden)
        {
            if (label == null) return;
            hidden = label;
            if (label.opacity != 0f) label.opacity = 0f;
        }

        private static void GiveBack(ref UILabel hidden)
        {
            if (hidden != null) hidden.opacity = 1f;
            hidden = null;
        }

        /// <summary>The game has moved everything and starts to put its picture together.</summary>
        public void BeforeRendering()
        {
            Release();
            if (_s == null) return;
            if (!_s.InfoViews) KeepInfoViewsClosed();
            Hold();
        }

        /// <summary>The camera is about to draw what is on the map, and then the lines and names on it.</summary>
        public void BeforeDrawing(Camera camera)
        {
            Release();
            if (_s == null) return;
            Hold();
            _heldForCamera = true;
            _names = DistrictManager.instance.NamesVisible;
            if (!_s.DistrictNames) DistrictManager.instance.NamesVisible = false;
            _roadNames = NetManager.instance.m_roadNamesVisibleSetting;
            if (!_s.RoadNames) NetManager.instance.m_roadNamesVisibleSetting = false;
            _borderWas = _border(GameAreaManager.instance);
            if (!_s.Borders) _setBorder(GameAreaManager.instance, 0f);
            _camera = camera;
            _mask = camera.cullingMask;
            if (!_s.Buildings && _buildings >= 0) camera.cullingMask = _mask & ~(1 << _buildings);
        }

        private void Hold()
        {
            _held = true;
            TerrainManager land = TerrainManager.instance;
            _contours = land.RenderTopography;
            land.RenderTopography = Chosen(_s.Contours, _contours);
            _zones = land.RenderZones;
            land.RenderZones = Chosen(_s.Zones, _zones);
            DistrictManager areas = DistrictManager.instance;
            _districts = areas.DistrictsVisible;
            areas.DistrictsVisible = Chosen(_s.Districts, _districts);
            _parks = areas.ParksVisible;
            areas.ParksVisible = Chosen(_s.Districts, _parks);
            if (areas.m_properties != null)
            {
                _atlas = areas.m_properties.m_areaIconAtlas;
                if (!_s.DistrictIcons) areas.m_properties.m_areaIconAtlas = null;
            }
            ToolController t = ToolsModifierControl.toolController;
            if (t == null) return;
            _valid = t.m_validColor.a; _warning = t.m_warningColor.a; _error = t.m_errorColor.a;
            _validInfo = t.m_validColorInfo.a; _warningInfo = t.m_warningColorInfo.a; _errorInfo = t.m_errorColorInfo.a;
            if (!_s.ToolColors) t.m_validColor.a = t.m_warningColor.a = t.m_errorColor.a = t.m_validColorInfo.a = t.m_warningColorInfo.a = t.m_errorColorInfo.a = 0f;
        }

        private static bool Chosen(int choice, bool game) { return choice == Show.Auto ? game : choice == Show.Always; }

        /// <summary>Puts everything back that the game chose itself.</summary>
        public void Release()
        {
            if (!_held) return;
            _held = false;
            TerrainManager.instance.RenderTopography = _contours;
            TerrainManager.instance.RenderZones = _zones;
            DistrictManager areas = DistrictManager.instance;
            areas.DistrictsVisible = _districts;
            areas.ParksVisible = _parks;
            if (areas.m_properties != null) areas.m_properties.m_areaIconAtlas = _atlas;
            _atlas = null;
            ToolController t = ToolsModifierControl.toolController;
            if (t != null)
            {
                t.m_validColor.a = _valid; t.m_warningColor.a = _warning; t.m_errorColor.a = _error;
                t.m_validColorInfo.a = _validInfo; t.m_warningColorInfo.a = _warningInfo; t.m_errorColorInfo.a = _errorInfo;
            }
            if (!_heldForCamera) return;
            _heldForCamera = false;
            areas.NamesVisible = _names;
            NetManager.instance.m_roadNamesVisibleSetting = _roadNames;
            _setBorder(GameAreaManager.instance, _borderWas);
            if (_camera != null) _camera.cullingMask = _mask;
            _camera = null;
        }

        /// <summary>
        /// Some tools open an info view. It is closed again before it is drawn, in the same way as when the player closes it. The map that
        /// belongs to it stays, because nobody can lay a water pipe without seeing the others.
        /// </summary>
        private void KeepInfoViewsClosed()
        {
            _maps.Show();
            InfoManager info = InfoManager.instance;
            if (info.NextMode == InfoManager.InfoMode.None || ToolBase.OverrideInfoMode) return;
            ToolController tools = ToolsModifierControl.toolController;
            ToolBase t = tools == null ? null : tools.CurrentTool;
            if (!(t is NetTool || t is BuildingTool || t is TransportTool || t is DistrictTool)) return;
            // What the player has opened stays open.
            if ((InfoManager.InfoMode)_forced.GetValue(null) != info.NextMode) return;
            // The game can wait some frames before it opens a view. Until then there is no map to keep.
            if (info.CurrentMode != info.NextMode || info.CurrentSubMode != info.NextSubMode) return;
            _maps.Keep();
            ToolBase.OverrideInfoMode = true;
            info.SetCurrentMode(InfoManager.InfoMode.None, Ours);
            info.UpdateInfoMode();
            _maps.Show();
        }

        /// <summary>Colors that the game sets once, when a city opens.</summary>
        private class Hidden
        {
            private readonly string[] _names;
            private readonly Color[] _was;
            private bool _on;

            public Hidden(string[] names) { _names = names; _was = new Color[names.Length]; }

            public void Hide(bool on, Color color)
            {
                if (on == _on) return;
                _on = on;
                for (int i = 0; i < _names.Length; i++)
                {
                    if (on) { _was[i] = Shader.GetGlobalColor(_names[i]); Shader.SetGlobalColor(_names[i], new Color(color.r, color.g, color.b, color.a * _was[i].a)); }
                    else Shader.SetGlobalColor(_names[i], _was[i]);
                }
            }
        }

        /// <summary>The pipes, lines, tunnels and colors on the ground that belong to an info view, kept while the view itself is closed.</summary>
        private class Maps
        {
            private bool _kept, _shown;
            private ImmaterialResourceManager.Resource _resource;
            private DistrictPark.ParkGroup _parkGroups;
            private int _hazard, _lines;
            private bool _power, _water, _heat, _districts, _parks, _tunnels, _wind, _contours, _clear, _arrows, _paths, _path;

            public void Keep()
            {
                _kept = true;
                _shown = false;
                _resource = ImmaterialResourceManager.instance.ResourceMapVisible;
                _hazard = DisasterManager.instance.HazardMapVisible;
                _power = ElectricityManager.instance.ElectricityMapVisible;
                _water = WaterManager.instance.WaterMapVisible;
                _heat = WaterManager.instance.HeatingMapVisible;
                _districts = DistrictManager.instance.DistrictsInfoVisible;
                _parks = DistrictManager.instance.ParksInfoVisible;
                _parkGroups = DistrictManager.instance.ParkGroupsInfoVisible;
                _tunnels = TransportManager.instance.TunnelsVisibleInfo;
                _lines = TransportManager.instance.LinesVisible;
                _wind = WeatherManager.instance.WindMapVisible;
                _contours = TerrainManager.instance.RenderTopographyInfo;
                _clear = TerrainManager.instance.TransparentWater;
                _arrows = NetManager.instance.RenderDirectionArrowsInfo;
                _paths = NetManager.instance.PathVisualizer.PathsVisible;
                _path = NetManager.instance.NetAdjust.PathVisible;
            }

            /// <summary>Once, after the game has closed the view. That can take it a few frames.</summary>
            public void Show()
            {
                if (!_kept) return;
                InfoManager info = InfoManager.instance;
                // Something else has asked for a view since, and the game has put its maps away itself.
                if (info.NextMode != InfoManager.InfoMode.None || info.NextSubMode != Ours)
                {
                    _kept = _shown = false;
                    // Another tool. The game believes that the player closed the view, and would not open it for a tool that needs the same one.
                    if (info.NextMode == InfoManager.InfoMode.None) ToolBase.OverrideInfoMode = false;
                    return;
                }
                if (_shown || info.CurrentMode != InfoManager.InfoMode.None || info.CurrentSubMode != Ours) return;
                _shown = true;
                ImmaterialResourceManager.instance.ResourceMapVisible = _resource;
                DisasterManager.instance.HazardMapVisible = _hazard;
                ElectricityManager.instance.ElectricityMapVisible = _power;
                WaterManager.instance.WaterMapVisible = _water;
                WaterManager.instance.HeatingMapVisible = _heat;
                DistrictManager.instance.DistrictsInfoVisible = _districts;
                DistrictManager.instance.ParksInfoVisible = _parks;
                DistrictManager.instance.ParkGroupsInfoVisible = _parkGroups;
                TransportManager.instance.TunnelsVisibleInfo = _tunnels;
                TransportManager.instance.LinesVisible = _lines;
                WeatherManager.instance.WindMapVisible = _wind;
                TerrainManager.instance.RenderTopographyInfo = _contours;
                TerrainManager.instance.TransparentWater = _clear;
                NetManager.instance.RenderDirectionArrowsInfo = _arrows;
                NetManager.instance.PathVisualizer.PathsVisible = _paths;
                NetManager.instance.NetAdjust.PathVisible = _path;
            }

            /// <summary>The game opens the view again if the tool in use still wants it.</summary>
            public void Close()
            {
                if (!_kept) return;
                _kept = _shown = false;
                InfoManager info = InfoManager.instance;
                if (info.NextMode != InfoManager.InfoMode.None || info.NextSubMode != Ours) return;
                info.SetCurrentMode(InfoManager.InfoMode.None, InfoManager.SubInfoMode.Default);
                ToolBase.OverrideInfoMode = false;
            }
        }
    }
}
