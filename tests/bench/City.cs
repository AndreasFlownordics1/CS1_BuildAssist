using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using ColossalFramework.Threading;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bench
{
    /// <summary>
    /// A piece of land with a few of the game's own roads, and the game's own road tool in use on it. The tables are made here, but all
    /// the code that looks in them is the game's. Nothing grows, drives or lives here.
    /// </summary>
    public class City
    {
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
        /// <summary>In metres. The land is flat, and north of the line it rises 1 m for every 10 m. The shader for the lines knows it too.</summary>
        public const float Ground = 60f, HillFrom = 256f, Rise = 0.1f, Sea = 40f;

        public readonly Camera Eye;
        public readonly ToolController Tools;
        public readonly NetTool Roads;
        /// <summary>What went wrong in the simulation, which has no log of its own here.</summary>
        public readonly List<string> Errors = new List<string>();
        /// <summary>False while a second thread runs the simulation, as in the game.</summary>
        public bool StepsAlone = true;
        /// <summary>In milliseconds. What the rest of a large city takes in every step, between the tool and the mod.</summary>
        public int RestOfCity;
        private readonly RenderManager.CameraInfo _view = new RenderManager.CameraInfo();
        private readonly Ticks _ticks = new Ticks();
        private readonly GameObject _land = new GameObject("Land");
        private readonly Material _asphalt;

        public City(Stage stage, GameObject shelf, Shader lines)
        {
            Tables(shelf);

            LoadingManager.instance.m_loadingProfilerMain = new LoadingProfiler();
            // These wake up, and run in the same order as in the game.
            GameObject tools = new GameObject("Tools");
            tools.SetActive(false);
            Tools = tools.AddComponent<ToolController>();
            Tools.m_brushMaterial = new Material(Shader.Find("Unlit/Color"));
            Tools.m_brushes = new Texture2D[0];
            // As in the game's files. The values in the code are others.
            Tools.m_validColor = new Color(0f, 0.7103448f, 1f, 1f);
            Tools.m_warningColor = new Color(1f, 0.5068966f, 0.1875f, 0.7490196f);
            Tools.m_validColorInfo = new Color(0.3745944f, 0.6544118f, 0f, 0.9568627f);
            Tools.m_warningColorInfo = new Color(1f, 0.6301724f, 0.1875f, 0.7490196f);
            tools.AddComponent<DefaultTool>().enabled = false;
            Roads = tools.AddComponent<NetTool>();
            Roads.enabled = false;
            stage.Use(Tools);
            tools.SetActive(true);

            GameObject eye = new GameObject("Main Camera");
            eye.tag = "MainCamera";
            Eye = eye.AddComponent<Camera>();
            Eye.fieldOfView = 45f;
            Eye.nearClipPlane = 5f;
            Eye.farClipPlane = 10000f;
            Eye.clearFlags = CameraClearFlags.SolidColor;
            Eye.backgroundColor = new Color(0.55f, 0.66f, 0.76f);
            Eye.targetTexture = stage.Camera.targetTexture;
            eye.AddComponent<Painter>().City = this;
            Look(new Vector3(0f, Ground, 0f), 420f, 50f, 0f);

            GameObject overlay = new GameObject("Overlay");
            overlay.SetActive(false);
            OverlayEffect effect = overlay.AddComponent<OverlayEffect>();
            effect.m_overlayShader = effect.m_shapeShader = effect.m_shapeShaderBlend = lines;
            overlay.SetActive(true);
            Stage.Set(RenderManager.instance, "m_overlay", effect);
            Stage.Set(RenderManager.instance, "m_overlayBuffer", new CommandBuffer());
            RenderManager.RegisterRenderableManager(ToolManager.instance);

            Mesh land = new Mesh();
            Vector3[] corners = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float x = i % 2 == 0 ? -3000f : 3000f, z = i < 2 ? -3000f : i < 4 ? HillFrom : 3000f;
                corners[i] = new Vector3(x, Height(x, z), z);
            }
            land.vertices = corners;
            land.triangles = new int[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            Show(land, new Color(0.32f, 0.38f, 0.24f));
            _asphalt = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.27f, 0.28f, 0.29f) };

            new GameObject("Clock").AddComponent<Clock>().City = this;
            LoadingManager.instance.m_loadingComplete = true;
        }

        public static float Height(float x, float z) { return Ground + Mathf.Max(0f, z - HillFrom) * Rise; }
        public static Vector3 Land(float x, float z) { return new Vector3(x, Height(x, z), z); }

        // The game's tables

        private static void Tables(GameObject shelf)
        {
            GuideManager guides = Stage.Single<GuideManager>(shelf);
            guides.m_serviceNotUsed = new ServiceTypeGuide[64];
            guides.m_serviceNeeded = new ServiceTypeGuide[64];
            for (int i = 0; i < 64; i++) { guides.m_serviceNotUsed[i] = new ServiceTypeGuide(); guides.m_serviceNeeded[i] = new ServiceTypeGuide(); }
            guides.m_notEnoughMoney = new GenericGuide();
            Fill(Stage.Single<InstanceManager>(shelf));
            Stage.Single<TransportManager>(shelf);
            Fill(Stage.Single<CoverageManager>(shelf));
            InfoProperties views = shelf.AddComponent<InfoProperties>();
            views.m_modeProperties = new InfoProperties.ModeProperties[Enum.GetValues(typeof(InfoManager.InfoMode)).Length + 1];
            for (int i = 0; i < views.m_modeProperties.Length; i++) views.m_modeProperties[i] = new InfoProperties.ModeProperties();
            InfoManager.instance.m_properties = views;
            Stage.Single<EventManager>(shelf);
            Stage.Single<EffectManager>(shelf);
            Stage.Single<AudioManager>(shelf);
            Stage.Single<RenderManager>(shelf);
            SimulationManager.instance.m_randomizer = new Randomizer(1);
            Stage.Set(SimulationManager.instance, "m_simulationActions", new Queue<AsyncTaskBase>());

            GameAreaManager areas = Stage.Single<GameAreaManager>(shelf);
            areas.m_areaGrid = new int[25];
            for (int i = 0; i < 25; i++) areas.m_areaGrid[i] = i + 1;
            areas.m_areaCount = 25;

            DistrictManager districts = Stage.Single<DistrictManager>(shelf);
            districts.m_districtGrid = new DistrictManager.Cell[512 * 512];
            districts.m_parkGrid = new DistrictManager.Cell[512 * 512];
            districts.m_districts = new Array8<District>(128);
            districts.m_parks = new Array8<DistrictPark>(128);

            TerrainManager land = TerrainManager.instance;
            ushort[] heights = new ushort[1081 * 1081];
            for (int z = 0; z < 1081; z++) for (int x = 0; x < 1081; x++) heights[z * 1081 + x] = (ushort)Mathf.RoundToInt(Height((x - 540) * 16f, (z - 540) * 16f) * 64f);
            foreach (string name in new string[] { "m_rawHeights", "m_rawHeights2", "m_backupHeights", "m_finalHeights", "m_blockHeights", "m_blockHeights2" }) Stage.Set(land, name, heights);
            land.m_patches = new TerrainPatch[81];
            // Without the finer ground that the game keeps for the tiles that are bought.
            for (int i = 0; i < 81; i++)
            {
                land.m_patches[i] = (TerrainPatch)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(TerrainPatch));
                land.m_patches[i].m_x = i % 9;
                land.m_patches[i].m_z = i / 9;
            }
            WaterSimulation water = (WaterSimulation)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(WaterSimulation));
            Stage.Set(water, "m_waterBuffers", new WaterSimulation.Cell[][] { new WaterSimulation.Cell[1081 * 1081], new WaterSimulation.Cell[1081 * 1081] });
            foreach (FieldInfo f in typeof(WaterSimulation).GetFields(Hidden)) if (f.FieldType == typeof(object)) f.SetValue(water, new object());
            water.m_currentSeaLevel = water.m_nextSeaLevel = Sea;
            Stage.Set(land, "m_waterSimulation", water);

            NetManager nets = Stage.Single<NetManager>(shelf);
            nets.m_nodes = new Array16<NetNode>(32768u);
            nets.m_segments = new Array16<NetSegment>(36864u);
            nets.m_lanes = new Array32<NetLane>(262144u);
            nets.m_updatedNodes = new ulong[512];
            nets.m_updatedSegments = new ulong[576];
            nets.m_adjustedSegments = new ulong[576];
            nets.m_nodeGrid = new ushort[270 * 270];
            nets.m_segmentGrid = new ushort[270 * 270];
            nets.m_angleBuffer = new float[16];
            Stage.Set(nets, "m_tileNodesCount", new int[1050]);
            FastList<ushort>[] services = new FastList<ushort>[42];
            for (int i = 0; i < services.Length; i++) services[i] = new FastList<ushort>();
            Stage.Set(nets, "m_serviceSegments", services);
            Fill(nets);
            foreach (FieldInfo f in typeof(NetManager).GetFields()) if (typeof(GuideTriggerBase).IsAssignableFrom(f.FieldType) && !f.FieldType.IsAbstract) f.SetValue(nets, Activator.CreateInstance(f.FieldType));
            ushort nothing;
            uint none;
            nets.m_nodes.CreateItem(out nothing);
            nets.m_segments.CreateItem(out nothing);
            nets.m_lanes.CreateItem(out none);

            BuildingManager buildings = Stage.Single<BuildingManager>(shelf);
            buildings.m_buildings = new Array16<Building>(49152u);
            buildings.m_buildingGrid = new ushort[270 * 270];
            buildings.m_buildings.CreateItem(out nothing);
            Fill(buildings);

            // A road in the city knows its kind by a number.
            Ready<NetInfo>();
            Ready<BuildingInfo>();
            // Without squares to build houses on.
            NetTool.m_zoneGridFlags = NetSegment.Flags2.ZoneNone;
        }

        /// <summary>The empty lists and locks that a part of the game makes when it wakes up.</summary>
        private static void Fill(object o)
        {
            foreach (FieldInfo f in o.GetType().GetFields(Hidden | BindingFlags.Public))
            {
                Type t = f.FieldType;
                if (f.IsStatic || t.IsValueType || t.IsArray || t.IsAbstract || f.GetValue(o) != null) continue;
                if (t == typeof(object) || (t.IsGenericType && !typeof(Delegate).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)) f.SetValue(o, Activator.CreateInstance(t));
            }
        }

        public static void Ready<T>() where T : PrefabInfo
        {
            FastList<PrefabCollection<T>.PrefabData> all = (FastList<PrefabCollection<T>.PrefabData>)typeof(PrefabCollection<T>).GetField("m_scenePrefabs", Hidden).GetValue(null);
            FastList<PrefabCollection<T>.PrefabData> used = (FastList<PrefabCollection<T>.PrefabData>)typeof(PrefabCollection<T>).GetField("m_simulationPrefabs", Hidden).GetValue(null);
            for (int i = 0; i < all.m_size; i++) used.Add(all.m_buffer[i]);
        }

        // Roads

        /// <summary>A straight road through some places. There is a node at each of them, and the last one is returned.</summary>
        public ushort Road(NetInfo kind, params Vector3[] places)
        {
            ushort last = 0;
            for (int i = 0; i < places.Length; i++)
            {
                ushort node = Node(kind, places[i]);
                if (i > 0) Segment(kind, last, node, (places[i] - places[i - 1]).normalized, (places[i - 1] - places[i]).normalized);
                last = node;
            }
            return last;
        }

        public ushort Node(NetInfo kind, Vector3 at)
        {
            ushort node;
            if (!NetManager.instance.CreateNode(out node, ref SimulationManager.instance.m_randomizer, kind, at, SimulationManager.instance.m_currentBuildIndex++)) throw new Exception("No node was made.");
            return node;
        }

        public ushort Segment(NetInfo kind, ushort from, ushort to, Vector3 start, Vector3 end)
        {
            ushort segment;
            uint index = SimulationManager.instance.m_currentBuildIndex++;
            start.y = end.y = 0f;
            if (!NetManager.instance.CreateSegment(out segment, ref SimulationManager.instance.m_randomizer, kind, null, from, to, start.normalized, end.normalized, index, index, false)) throw new Exception("No road was made.");
            return segment;
        }

        /// <summary>What the game does with new roads in its next step, and then their picture.</summary>
        public void Finish()
        {
            NetManager nets = NetManager.instance;
            for (int i = 1; i < nets.m_nodes.m_buffer.Length; i++) if (nets.m_nodes.m_buffer[i].m_flags != 0) nets.m_nodes.m_buffer[i].CalculateNode((ushort)i);
            for (int i = 1; i < nets.m_segments.m_buffer.Length; i++)
            {
                if (nets.m_segments.m_buffer[i].m_flags == 0) continue;
                nets.m_segments.m_buffer[i].CalculateSegment((ushort)i);
                nets.m_segments.m_buffer[i].UpdateBounds((ushort)i);
            }
            Array.Clear(nets.m_updatedNodes, 0, nets.m_updatedNodes.Length);
            Array.Clear(nets.m_updatedSegments, 0, nets.m_updatedSegments.Length);
            nets.m_nodesUpdated = nets.m_segmentsUpdated = false;

            foreach (Transform old in _land.transform) if (old.name == "Road") UnityEngine.Object.Destroy(old.gameObject);
            for (int i = 1; i < nets.m_segments.m_buffer.Length; i++) if (nets.m_segments.m_buffer[i].m_flags != 0) Picture(ref nets.m_segments.m_buffer[i]);
        }

        private void Picture(ref NetSegment s)
        {
            Bezier3 b;
            b.a = NetManager.instance.m_nodes.m_buffer[s.m_startNode].m_position;
            b.d = NetManager.instance.m_nodes.m_buffer[s.m_endNode].m_position;
            NetSegment.CalculateMiddlePoints(b.a, s.m_startDirection, b.d, s.m_endDirection, true, true, out b.b, out b.c);
            const int parts = 16;
            Vector3[] sides = new Vector3[2 * (parts + 1)];
            int[] triangles = new int[6 * parts];
            for (int i = 0; i <= parts; i++)
            {
                Vector3 at = b.Position(i / (float)parts), along = b.Tangent(i / (float)parts).normalized, across = new Vector3(along.z, 0f, -along.x).normalized * s.Info.m_halfWidth;
                sides[2 * i] = at - across + Vector3.up * 0.3f;
                sides[2 * i + 1] = at + across + Vector3.up * 0.3f;
                if (i == parts) continue;
                int[] two = { 0, 2, 1, 1, 2, 3 };
                for (int j = 0; j < 6; j++) triangles[6 * i + j] = 2 * i + two[j];
            }
            Mesh m = new Mesh();
            m.vertices = sides;
            m.triangles = triangles;
            GameObject o = Show(m, Color.white);
            o.name = "Road";
            o.GetComponent<MeshRenderer>().sharedMaterial = _asphalt;
        }

        private GameObject Show(Mesh m, Color color)
        {
            GameObject o = new GameObject("Ground");
            o.transform.SetParent(_land.transform, false);
            m.RecalculateBounds();
            o.AddComponent<MeshFilter>().sharedMesh = m;
            o.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Unlit/Color")) { color = color };
            return o;
        }

        /// <summary>The road can also be built in the air. The game has a kind of its own for that, and here it looks the same.</summary>
        public void Raise(NetInfo kind)
        {
            RoadAI ground = (RoadAI)kind.m_netAI;
            GameObject o = UnityEngine.Object.Instantiate(kind.gameObject, kind.transform.parent, false);
            o.name = kind.name + " Elevated";
            UnityEngine.Object.DestroyImmediate(o.GetComponent<NetAI>());
            NetInfo raised = o.GetComponent<NetInfo>();
            raised.m_prefabInitialized = false;
            RoadBridgeAI bridge = o.AddComponent<RoadBridgeAI>();
            bridge.m_constructionCost = 2 * ground.m_constructionCost;
            raised.InitializePrefab();
            FastList<PrefabCollection<NetInfo>.PrefabData> used = (FastList<PrefabCollection<NetInfo>.PrefabData>)typeof(PrefabCollection<NetInfo>).GetField("m_simulationPrefabs", Hidden).GetValue(null);
            raised.m_prefabDataIndex = used.m_size;
            used.Add(new PrefabCollection<NetInfo>.PrefabData { m_name = o.name, m_refcount = 1, m_prefab = raised });
            ground.m_elevatedInfo = raised;
        }

        // Looking and clicking

        /// <summary>
        /// Like the camera of the city: at a place, from a distance, down at an angle, and turned. It is always turned a little, because a
        /// line of sight right along the edge between two squares of land can miss both.
        /// </summary>
        public void Look(Vector3 at, float distance, float down, float turn)
        {
            Eye.transform.rotation = Quaternion.Euler(down, turn + 0.21f, 0f);
            Eye.transform.position = at - Eye.transform.forward * distance;
        }

        /// <summary>The place on the screen where the middle of the mouse has to be to point at something on the map.</summary>
        public Vector3 OnScreen(Vector3 at) { return Eye.WorldToScreenPoint(at); }

        /// <summary>A click on the map, as the tool in use hears about it.</summary>
        public void Click(int button)
        {
            Event e = new Event();
            e.type = UnityEngine.EventType.MouseDown;
            e.button = button;
            typeof(ToolBase).GetMethod("OnToolGUI", Hidden).Invoke(Tools.CurrentTool, new object[] { e });
        }

        // The simulation

        /// <summary>One step in the same order as in the game: first what the player asked for, then the mod, the tool in use, and the mod again.</summary>
        public void Step()
        {
            try
            {
                Queue<AsyncTaskBase> waiting = (Queue<AsyncTaskBase>)typeof(SimulationManager).GetField("m_simulationActions", Hidden).GetValue(SimulationManager.instance);
                while (true)
                {
                    AsyncTaskBase next;
                    lock (waiting) { if (waiting.Count == 0) break; next = waiting.Dequeue(); }
                    next.Execute();
                }
                _ticks.OnBeforeSimulationTick();
                ToolBase tool = Tools.CurrentTool;
                if (!ReferenceEquals(tool, null)) tool.SimulationStep();
                if (RestOfCity > 0) System.Threading.Thread.Sleep(RestOfCity);
                _ticks.OnAfterSimulationTick();
                // The game would show these in a window.
                Queue<Exception> caught = (Queue<Exception>)typeof(UIView).GetField("sLastException", Hidden).GetValue(null);
                while (caught.Count > 0) Fail(caught.Dequeue());
            }
            catch (Exception e) { Fail(e); }
        }

        private void Fail(Exception e) { lock (Errors) if (Errors.Count < 5) Errors.Add(e.ToString()); }

        /// <summary>For a picture. The map would come out upside down below the interface, so here it is drawn the other way up.</summary>
        public void Draw()
        {
            Eye.projectionMatrix = Matrix4x4.Scale(new Vector3(1f, -1f, 1f)) * Eye.projectionMatrix;
            GL.invertCulling = true;
            Eye.Render();
            GL.invertCulling = false;
            Eye.ResetProjectionMatrix();
        }

        /// <summary>The camera of the city has drawn the land. Now come the lines on it.</summary>
        private void Paint()
        {
            Transform t = Eye.transform;
            _view.m_camera = Eye;
            _view.m_position = t.position;
            _view.m_rotation = t.rotation;
            _view.m_forward = t.forward;
            _view.m_right = t.right;
            _view.m_up = t.up;
            _view.m_near = Eye.nearClipPlane;
            _view.m_far = Eye.farClipPlane;
            _view.m_height = Mathf.Max(0f, t.position.y - Height(t.position.x, t.position.z));
            _view.m_bounds = new Bounds(t.position, new Vector3(20000f, 20000f, 20000f));
            _view.m_nearBounds = new Bounds(t.position, new Vector3(20f, 20f, 20f));
            RenderManager.Managers_RenderOverlay(_view);
        }

        private class Painter : MonoBehaviour
        {
            public City City;
            private void OnPostRender() { City.Paint(); }
        }

        /// <summary>The simulation comes after everything that the interface does in a frame.</summary>
        [DefaultExecutionOrder(2000)]
        private class Clock : MonoBehaviour
        {
            public City City;
            private void LateUpdate() { if (City.StepsAlone) City.Step(); }
        }
    }
}
