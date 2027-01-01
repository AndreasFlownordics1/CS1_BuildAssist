using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;

namespace Bench
{
    /// <summary>
    /// What is shown on the map. The game's own switches are read twice: while it draws, where the player's choice must be, and at all other
    /// times, where nothing may be changed.
    /// </summary>
    public class ViewTest : MapTest
    {
        private static readonly string[] Grid = { "_ZoneEdgeColor", "_ZoneEdgeColorInfo", "_ZoneEdgeColorOccupied", "_ZoneEdgeColorOccupiedInfo" };
        private static readonly string[] Fill = { "_ZoneFillColor", "_ZoneFillColorInfo" };
        private static readonly FieldInfo Border = typeof(GameAreaManager).GetField("m_borderAlpha", Hidden);

        private Probe _seen;
        private DistrictProperties _areas;

        protected override IEnumerator Play()
        {
            Managers();
            MakeChirper();
            _seen = new Probe { Read = Read };
            RenderManager.RegisterRenderableManager(_seen);
            yield return StartMod();
            MakeRoad();
            yield return Choices();
            yield return TheGameChanges();
            yield return Text();
            yield return Colors();
            yield return Kinds();
            yield return Serious();
            yield return InfoViews();
            yield return Chirper();
            yield return Cost();
            yield return Stopping();
        }

        /// <summary>The parts of the game that hold the switches. They are asleep, as the rest of the city is.</summary>
        private void Managers()
        {
            GameObject shelf = InfoManager.instance.gameObject;
            Stage.Single<ElectricityManager>(shelf);
            Stage.Single<WaterManager>(shelf);
            Stage.Single<ImmaterialResourceManager>(shelf);
            Stage.Single<DisasterManager>(shelf);
            Stage.Single<WeatherManager>(shelf);
            Stage.Set(NetManager.instance, "m_pathVisualizer", shelf.AddComponent<PathVisualizer>());
            Stage.Set(NetManager.instance, "m_netAdjust", shelf.AddComponent<NetAdjust>());
            _areas = shelf.AddComponent<DistrictProperties>();
            _areas.m_areaIconAtlas = Stage.View.defaultAtlas;
            DistrictManager.instance.m_properties = _areas;
            DistrictManager.instance.NamesVisible = true;
            NetManager.instance.m_roadNamesVisibleSetting = true;
            Border.SetValue(GameAreaManager.instance, 0.8f);
            foreach (string c in Grid) Shader.SetGlobalColor(c, new Color(0.5f, 0.4f, 0.3f, 0.6f));
            foreach (string c in Fill) Shader.SetGlobalColor(c, new Color(1f, 1f, 1f, 0.75f));
            Shader.SetGlobalColor("_InfoObjectColor", new Color(0.49f, 0.49f, 0.49f, 1f));
        }

        /// <summary>Draws nothing, and looks at the switches when the game's own managers do.</summary>
        private class Probe : IRenderableManager
        {
            public Func<string> Read;
            public string Last = "";
            public void EndOverlay(RenderManager.CameraInfo camera) { if (Read != null) Last = Read(); }
            public string GetName() { return "Probe"; }
            public DrawCallData GetDrawCallData() { return new DrawCallData(); }
            public void BeginRendering(RenderManager.CameraInfo camera) { }
            public void EndRendering(RenderManager.CameraInfo camera) { }
            public void BeginOverlay(RenderManager.CameraInfo camera) { }
            public void UndergroundOverlay(RenderManager.CameraInfo camera) { }
            public void CheckReferences() { }
            public void InitRenderData() { }
            public bool CalculateGroupData(int groupX, int groupZ, int layer, ref int vertexCount, ref int triangleCount, ref int objectCount, ref RenderGroup.VertexArrays vertexArrays) { return false; }
            public void PopulateGroupData(int groupX, int groupZ, int layer, ref int vertexIndex, ref int triangleIndex, Vector3 groupPosition, RenderGroup.MeshData data, ref Vector3 min, ref Vector3 max, ref float maxRenderDistance, ref float maxInstanceDistance, ref bool requireSurfaceMaps) { }
        }

        /// <summary>The names of everything that is on.</summary>
        private string Read()
        {
            string on = "";
            if (TerrainManager.instance.RenderTopography) on += "contours ";
            if (TerrainManager.instance.RenderZones) on += "zones ";
            if (DistrictManager.instance.DistrictsVisible) on += "districts ";
            if (DistrictManager.instance.ParksVisible) on += "parks ";
            if (DistrictManager.instance.NamesVisible) on += "names ";
            if (_areas.m_areaIconAtlas != null) on += "icons ";
            if (NetManager.instance.m_roadNamesVisibleSetting) on += "roads ";
            if ((float)Border.GetValue(GameAreaManager.instance) == 0.8f) on += "borders ";
            int layer = LayerMask.NameToLayer("Buildings");
            if (layer < 0 || (City.Eye.cullingMask & 1 << layer) != 0) on += "buildings ";
            ToolController t = City.Tools;
            float tools = t.m_validColor.a + t.m_warningColor.a + t.m_errorColor.a + t.m_validColorInfo.a + t.m_warningColorInfo.a + t.m_errorColorInfo.a;
            if (tools > 0f) on += "tools ";
            return on;
        }

        /// <summary>What the game sees at all times, and what is drawn.</summary>
        private IEnumerator Sees(string when, string game, string drawn)
        {
            _seen.Last = "nothing was drawn";
            yield return Frames(3);
            Check(Read() == game, when + ", the game still has its own: " + Read() + "and not " + game);
            Check(_seen.Last == drawn, when + ", what is drawn is: " + _seen.Last + "and not " + drawn);
            // The other time the game looks at them.
            Mod.BeforeRendering();
            string now = Read();
            Mod.AfterRendering();
            foreach (string part in new string[] { "contours ", "zones ", "districts ", "parks ", "icons ", "tools " }) Check(now.Contains(part) == drawn.Contains(part), when + ", the picture is put together with: " + now);
            Check(Read() == game, when + ", and nothing is left behind: " + Read());
        }

        private const string Usual = "names icons roads borders buildings tools ";

        private IEnumerator Choices()
        {
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(2);
            if (LayerMask.NameToLayer("Buildings") < 0) Note("The editor has no layer for buildings, so hiding them is only tried in the game.");
            yield return Sees("from the start", Usual, Usual);
            yield return Try("contour lines", delegate(CS1BuildAssist.Settings s) { s.Contours = Show.Always; }, "contours " + Usual);
            yield return Try("zones", delegate(CS1BuildAssist.Settings s) { s.Zones = Show.Always; }, "zones " + Usual);
            yield return Try("district areas", delegate(CS1BuildAssist.Settings s) { s.Districts = Show.Always; }, "districts parks " + Usual);
            yield return Try("no district names", delegate(CS1BuildAssist.Settings s) { s.DistrictNames = false; }, Usual.Replace("names ", ""));
            yield return Try("no district icons", delegate(CS1BuildAssist.Settings s) { s.DistrictIcons = false; }, Usual.Replace("icons ", ""));
            yield return Try("no road names", delegate(CS1BuildAssist.Settings s) { s.RoadNames = false; }, Usual.Replace("roads ", ""));
            yield return Try("no borders", delegate(CS1BuildAssist.Settings s) { s.Borders = false; }, Usual.Replace("borders ", ""));
            yield return Try("no tool colors", delegate(CS1BuildAssist.Settings s) { s.ToolColors = false; }, Usual.Replace("tools ", ""));
            if (LayerMask.NameToLayer("Buildings") >= 0) yield return Try("no buildings", delegate(CS1BuildAssist.Settings s) { s.Buildings = false; }, Usual.Replace("buildings ", ""));
        }

        private IEnumerator Try(string what, Action<CS1BuildAssist.Settings> change, string drawn)
        {
            yield return Change(change);
            yield return Sees(what, Usual, drawn);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            yield return Sees("back from " + what, Usual, Usual);
        }

        /// <summary>The tools go on turning things on and off below the player's choice.</summary>
        private IEnumerator TheGameChanges()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.None);
            yield return Point(City.Land(40f, 60f));
            yield return Sees("with the road tool", "zones " + Usual, "zones " + Usual);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Zones = Show.Never; s.Contours = Show.Always; });
            yield return Sees("without zones", "zones " + Usual, "contours " + Usual);
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Sees("when the tool is put away", Usual, "contours " + Usual);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            yield return Sees("and the choice too", Usual, Usual);
            // The free camera and pictures of the city hide the names. That is not undone by a choice from before.
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.DistrictNames = false; });
            DistrictManager.instance.NamesVisible = false;
            yield return Frames(2);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.DistrictNames = true; });
            Check(!DistrictManager.instance.NamesVisible, "the names stay away in the free camera");
            DistrictManager.instance.NamesVisible = true;
        }

        private IEnumerator Text()
        {
            yield return Pick(Road, NetTool.Mode.Straight, NetTool.Snapping.Angle);
            yield return Click(City.Land(0f, 0f));
            yield return Point(City.Land(60f, 80f));
            Check(ToolBase.cursorInfoLabel.isVisible && ToolBase.cursorInfoLabel.opacity == 1f, "the game's price is there");
            string card = OnCard;
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolText = false; });
            Check(ToolBase.cursorInfoLabel.opacity == 0f, "the game's text can be hidden");
            Check(OnCard == card && card != "", "our numbers stay: " + OnCard);
            yield return Shoot("1 no price");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolText = true; s.Angles = false; });
            Check(ToolBase.cursorInfoLabel.opacity == 1f && ToolBase.extraInfoLabel.opacity == 1f, "and it comes back, and so does the game's angle without ours");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolLengths = false; });
            Check(ToolBase.extraInfoLabel.opacity == 0f, "the game's angle can be hidden");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolLengths = true; });
            Check(ToolBase.extraInfoLabel.opacity == 1f, "and shown again");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolLengths = false; s.Angles = true; });
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ToolLengths = true; });
            Check(ToolBase.extraInfoLabel.opacity == 0f, "our own angles still hide it");
            yield return Drop();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
        }

        private static string Colored(string[] names)
        {
            string all = "";
            foreach (string n in names) all += Shader.GetGlobalColor(n).ToString("0.00") + " ";
            return all;
        }

        private IEnumerator Colors()
        {
            string grid = Colored(Grid), fill = Colored(Fill);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ZoneGrid = false; });
            foreach (string n in Grid) Check(Shader.GetGlobalColor(n).a == 0f, "no lines between the squares: " + n);
            Check(Colored(Fill) == fill, "their colors stay");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ZoneGrid = true; s.ZoneColors = false; });
            foreach (string n in Fill) Check(Shader.GetGlobalColor(n).a == 0f, "no colors in the squares: " + n);
            Check(Colored(Grid) == grid, "the lines are back: " + Colored(Grid));
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ZoneColors = true; s.DarkInfoViews = true; });
            Check(Colored(Fill) == fill && Shader.GetGlobalColor("_InfoObjectColor").r < 0.1f, "the colors are back, and info views are dark");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.DarkInfoViews = false; });
            Check(Mathf.Abs(Shader.GetGlobalColor("_InfoObjectColor").r - 0.49f) < 0.001f, "and light again");
        }

        // Problems

        private const int Garbage = 0, Power = 1, Serious1 = Problems.Count, NoEvent = 62 + 8;
        private static Notification.ProblemStruct Has(params int[] kinds)
        {
            Notification.ProblemStruct p = new Notification.ProblemStruct();
            foreach (int k in kinds) p |= Notification.ProblemStruct.All[k];
            return p;
        }

        /// <summary>Lets the game choose the icon of one building, and tells which one is drawn. 77 is added for a serious one, and -1 is none.</summary>
        private int Drawn(Notification.ProblemStruct problems)
        {
            RenderManager.CameraInfo camera = new RenderManager.CameraInfo();
            FastList<NotificationManager.BufferedItem> all = NotificationManager.instance.m_bufferedItems;
            all.Clear();
            Mod.BeforeRendering();
            Notification.RenderInstance(camera, problems, Vector3.zero, 1f);
            Mod.AfterRendering();
            typeof(Controller).GetMethod("BeforeDrawing", Hidden).Invoke(Mod, new object[] { City.Eye });
            int drawn = all.m_size == 0 ? -1 : all.m_buffer[0].m_regionIndex;
            Mod.AfterRendering();
            all.Clear();
            return drawn;
        }

        private IEnumerator Kinds()
        {
            NotificationManager.instance.NotificationsHidden = Has(NoEvent);
            Check(Drawn(Has(Garbage)) == Garbage && Drawn(Has(Power)) == Power && Drawn(Has(NoEvent)) == -1, "the game's own icons and its own list");
            string wrong = "";
            for (int i = 0; i < Problems.Count; i++)
            {
                int kind = i;
                Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Hide(kind, true); });
                for (int k = 0; k < Problems.Count; k++) if (Drawn(Has(k)) != (k == i || k == NoEvent ? -1 : k)) wrong += " " + i + "/" + k;
                Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Hide(kind, false); });
            }
            Check(wrong == "", "each kind hides its own icon" + wrong);
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Hide(Garbage, true); });
            Check(Drawn(Has(Garbage, Power)) == Power, "a building with two problems shows the other one");
            Check(NotificationManager.instance.NotificationsHidden.Equals(Has(NoEvent)), "the game's own list is not changed");
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.ProblemIcons = false; });
            Check(Drawn(Has(Power)) == -1 && Drawn(Has(Power) | Notification.ProblemStruct.Fatal) == -1, "none at all");
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            Check(Drawn(Has(Garbage)) == Garbage, "and all again");
            yield return null;
        }

        private IEnumerator Serious()
        {
            Notification.ProblemStruct major = Has(Garbage) | Notification.ProblemStruct.Major, fatal = Has(Garbage) | Notification.ProblemStruct.Fatal;
            Check(Drawn(major) == Garbage + Serious1 && Drawn(fatal) == Garbage + 2 * Serious1, "the game has other icons for serious problems");
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Hide(Garbage, true); });
            Check(Drawn(major) == -1 && Drawn(fatal) == -1, "a hidden kind is hidden when it is serious too");
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.HideSerious = false; });
            Check(Drawn(Has(Garbage)) == -1 && Drawn(major) == Garbage + Serious1 && Drawn(fatal) == Garbage + 2 * Serious1 && Drawn(Has(Power)) == Power, "or only until then");
            Mod.Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            yield return null;
        }

        // Info views

        private static InfoManager Info { get { return InfoManager.instance; } }
        private static bool Wires { get { return ElectricityManager.instance.ElectricityMapVisible; } }

        /// <summary>The game does this once in each frame, right before it puts its picture together.</summary>
        private void Render()
        {
            Info.UpdateInfoMode();
            Mod.BeforeRendering();
            Mod.AfterRendering();
        }

        private IEnumerator Use(NetInfo net)
        {
            yield return Pick(net, NetTool.Mode.Straight, NetTool.Snapping.None);
            Render();
            yield return Frames(1);
            Render();
        }

        private IEnumerator InfoViews()
        {
            NetInfo wires = Net("Power Line"), pipes = Net("Water Pipe");
            yield return Use(wires);
            Check(Info.CurrentMode == InfoManager.InfoMode.Electricity && Wires, "the game opens a view with the power lines: " + Info.CurrentMode);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.InfoViews = false; });
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.None && Info.NextMode == InfoManager.InfoMode.None && Wires, "without it the city keeps its colors, and the map of the power is there: " + Info.CurrentMode + Wires);
            string opened = "";
            for (int i = 0; i < 20; i++) { yield return Frames(1); Info.UpdateInfoMode(); if (Info.CurrentMode != InfoManager.InfoMode.None) opened += " " + i; Render(); }
            Check(opened == "" && Wires, "and it stays closed" + opened);
            yield return Use(pipes);
            Check(Info.CurrentMode == InfoManager.InfoMode.None && !Wires && (WaterManager.instance.WaterMapVisible || WaterManager.instance.HeatingMapVisible), "pipes have their own map: " + Info.CurrentMode + Wires);
            yield return Use(Road);
            Check(Info.CurrentMode == InfoManager.InfoMode.None && !Wires && !WaterManager.instance.WaterMapVisible && !WaterManager.instance.HeatingMapVisible, "and a road has none");

            // What the player opens stays open, with a tool and without.
            yield return Use(wires);
            ToolBase.OverrideInfoMode = true;
            Info.SetCurrentMode(InfoManager.InfoMode.Traffic, InfoManager.SubInfoMode.Default);
            yield return Frames(3);
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.Traffic && !Wires, "a view the player opens stays: " + Info.CurrentMode);
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(2);
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.None, "and goes away with the tool, as in the game: " + Info.CurrentMode);
            ToolBase.OverrideInfoMode = false;
            Info.SetCurrentMode(InfoManager.InfoMode.Electricity, InfoManager.SubInfoMode.Default);
            yield return Frames(3);
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.Electricity, "the player can open the same view without a tool");
            Info.SetCurrentMode(InfoManager.InfoMode.None, InfoManager.SubInfoMode.Default);
            Render();

            yield return Use(wires);
            Check(Info.CurrentMode == InfoManager.InfoMode.None && Wires, "closed again");
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(2);
            Render();
            Check(!Wires, "the map goes away with the tool");
            yield return Use(wires);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.InfoViews = true; });
            yield return Frames(2);
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.Electricity && Wires, "when it is allowed, the view opens again: " + Info.CurrentMode);
            City.Tools.CurrentTool = City.Tools.GetComponent<DefaultTool>();
            yield return Frames(2);
            Render();
            Check(Info.CurrentMode == InfoManager.InfoMode.None && !Wires, "and closes with the tool");
        }

        private IEnumerator Cost()
        {
            yield return Change(Everything);
            CheckCost("with everything hidden");
            MethodInfo m = typeof(Controller).GetMethod("BeforeDrawing", Hidden);
            Camera.CameraCallback draw = (Camera.CameraCallback)Delegate.CreateDelegate(typeof(Camera.CameraCallback), Mod, m);
            const int times = 3000;
            draw(City.Eye); Mod.AfterRendering();
            long memory = GC.GetTotalMemory(true);
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < times; i++) { Mod.BeforeRendering(); Mod.AfterRendering(); draw(City.Eye); Mod.AfterRendering(); }
            double each = clock.Elapsed.TotalMilliseconds * 1000 / times;
            long left = (GC.GetTotalMemory(false) - memory) / times;
            Note("The choices for the map take " + each.ToString("0.0") + " microseconds and " + left + " bytes in each frame.");
            Check(each < 100 && left == 0, "the choices for the map cost next to nothing");
        }

        private static void Everything(CS1BuildAssist.Settings s)
        {
            s.Contours = s.Districts = Show.Always;
            s.Zones = Show.Never;
            s.RoadNames = s.DistrictNames = s.DistrictIcons = s.Borders = s.Buildings = s.ZoneGrid = s.ZoneColors = s.ToolColors = s.ToolText = s.ToolLengths = s.InfoViews = s.ProblemIcons = s.Chirper = false;
            s.DarkInfoViews = true;
        }

        private IEnumerator Stopping()
        {
            yield return Change(Everything);
            yield return Sees("with everything changed", Usual, "contours districts parks " + (LayerMask.NameToLayer("Buildings") < 0 ? "buildings " : ""));
            yield return Shoot("2 everything");
            yield return StopMod();
            _seen.Last = "";
            yield return Frames(3);
            Check(Read() == Usual && _seen.Last == Usual, "when the mod stops, everything is the game's own: " + Read() + "and " + _seen.Last);
            Check(Shader.GetGlobalColor(Grid[0]).a > 0.5f && Shader.GetGlobalColor(Fill[0]).a > 0.5f && Shader.GetGlobalColor("_InfoObjectColor").r > 0.4f, "and so are the colors");
            Check(ToolBase.cursorInfoLabel.opacity == 1f && ToolBase.extraInfoLabel.opacity == 1f, "and the text");
            Check(ChirpPanel.instance == null || ChirpPanel.instance.component.isVisible && ChirpPanel.instance.m_NotificationSound == _chirpSound, "and Chirper");
            _seen.Read = null;
        }

        // Chirper

        private AudioClip _chirpSound;

        /// <summary>
        /// The game's Chirper without its own start, which needs Steam and a city. The bird, the messages and the sound are still the ones
        /// the mod has to hide.
        /// </summary>
        private void MakeChirper()
        {
            GameObject root = new GameObject("ChirperPanel");
            root.SetActive(false);
            UIPanel panel = root.AddComponent<UIPanel>();
            panel.size = new Vector2(38f, 45f);
            UILabel counter = Child<UILabel>(root, "Counter");
            UIPanel chirps = Child<UIPanel>(root, "Chirps");
            UIScrollablePanel container = Child<UIScrollablePanel>(chirps.gameObject, "Container");
            ChirpPanel chirp = root.AddComponent<ChirpPanel>();
            chirp.enabled = false;
            _chirpSound = AudioClip.Create("Chirp", 1, 1, 44100, false);
            chirp.m_NotificationSound = _chirpSound;
            Stage.Set(chirp, "m_Counter", counter);
            Stage.Set(chirp, "m_Chirps", chirps);
            Stage.Set(chirp, "m_Container", container);
            Stage.Set(chirp, "m_DefaultSize", new Vector2(400f, 300f));
            typeof(ChirpPanel).GetField("sInstance", Hidden).SetValue(null, chirp);
            chirps.Hide();
            panel.isVisible = true;
        }

        private static T Child<T>(GameObject parent, string name) where T : UIComponent
        {
            GameObject o = new GameObject(name);
            o.transform.SetParent(parent.transform, false);
            return o.AddComponent<T>();
        }

        private IEnumerator Chirper()
        {
            ChirpPanel chirp = ChirpPanel.instance;
            Check(chirp != null && chirp.component.isVisible && chirp.m_NotificationSound == _chirpSound, "Chirper is there from the start");
            chirp.Show(0f);
            Check(chirp.isShowing, "and its messages can open");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Chirper = false; });
            yield return Frames(2);
            Check(!chirp.component.isVisible && !chirp.isShowing && chirp.m_NotificationSound == null, "Chirper can be hidden, with its sound");
            chirp.Show(0f);
            chirp.component.isVisible = true;
            chirp.m_NotificationSound = _chirpSound;
            yield return Frames(2);
            Check(!chirp.component.isVisible && !chirp.isShowing && chirp.m_NotificationSound == null, "a new message cannot keep it open");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Chirper = true; });
            Check(chirp.component.isVisible && chirp.m_NotificationSound == _chirpSound, "and it comes back");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
        }
    }
}
