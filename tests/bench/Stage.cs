using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.IO;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bench
{
    /// <summary>
    /// The game's toolbar without the game: its real code, its interface and its roads, read from its files. There is no city, no
    /// money and nothing to unlock.
    /// </summary>
    public class Stage
    {
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
        /// <summary>Parts of the screen that have nothing to do with the toolbar, or need a city to run.</summary>
        private static readonly string[] Closed = { "PoliciesPanel", "EconomyPanel", "UnlockingPanel", "ChirperPanel", "RadioPanel", "ThumbnailBar", "InfoPanel" };
        /// <summary>The game's own scripts that run. All of the interface code around them does too.</summary>
        private static readonly string[] Running = { "GameMainToolbar", "TutorialUITag", "TutorialAdvisorPanel", "AssetSearchBar", "PoliciesPanel", "EconomyPanel", "UnlockingPanel", "SnapSettingsPanel" };

        public readonly UIView View;
        public readonly Camera Camera;
        public readonly GameFiles Files;
        public readonly List<NetInfo> Nets;
        public readonly List<BuildingInfo> Buildings;
        public readonly List<string> Notes = new List<string>();
        private readonly GameObject _root, _shelf;
        private ToolController _tools;
        private readonly Dictionary<Type, ToolBase> _toolList = new Dictionary<Type, ToolBase>();

        public Stage(string game, Func<string, Font> fonts, Func<Camera, Camera> aim)
        {
            // Before anything else: the game saves next to this project, and never where the player's own cities and settings are.
            string here = Path.GetFullPath(".");
            DataLocation.companyName = Path.Combine(here, "Data");
            DataLocation.productName = "Game";
            DataLocation.isEditor = true;
            if (!DataLocation.localApplicationData.StartsWith(here, StringComparison.OrdinalIgnoreCase)) throw new Exception("The game would use " + DataLocation.localApplicationData);

            // Nothing in here wakes up, so the managers only answer what they are asked.
            GameObject shelf = _shelf = new GameObject("Shelf");
            shelf.SetActive(false);
            Single<GameSettings>(shelf);
            foreach (string file in new string[] { Settings.gameSettingsFile, Settings.userGameState, Settings.sharedSettings, Settings.devGameSettingsFile, "colossal" }) GameSettings.AddSettingsFile(new SettingsFile { fileName = file });
            UIMarkupTokenizer.settingsLocaleID = "KEYNAME";
            UIMarkupTokenizer.settingsFile = Settings.inputSettingsFile;
            UIMarkupTokenizer.settingsClass = typeof(DefaultSettings);
            UIMarkupTokenizer.settingsColor = new Color32(10, 33, 64, 255);
            Single<PluginManager>(shelf);
            Single<LoadingManager>(shelf);
            Single<SimulationManager>(shelf).m_metaData = new SimulationMetaData();
            Set(SimulationManager.instance, "m_simulationActions", new Queue<AsyncTaskBase>());
            Single<InfoManager>(shelf);
            Single<TerrainManager>(shelf).m_properties = shelf.AddComponent<TerrainProperties>();
            Set(Single<EconomyManager>(shelf), "m_EconomyWrapper", System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(EconomyWrapper)));
            _tools = shelf.AddComponent<ToolController>();
            foreach (Type t in typeof(ToolBase).Assembly.GetTypes()) if (typeof(ToolBase).IsAssignableFrom(t) && !t.IsAbstract) _toolList[t] = (ToolBase)shelf.AddComponent(t);
            Set(_tools, "m_tools", new List<ToolBase>(_toolList.Values).ToArray());
            Single<ToolManager>(shelf).m_properties = _tools;
            Hold();

            Files = new GameFiles(Path.Combine(game, "Cities_Data"), fonts, typeof(ToolBase).Assembly, typeof(UIView).Assembly);
            Files.Wants = delegate(Type t) { return t.Assembly == typeof(UIView).Assembly || typeof(OptionPanelBase).IsAssignableFrom(t) || t == typeof(NotificationProperties) || Array.IndexOf(Running, t.Name) >= 0; };
            Files.Hollow = delegate(string name) { return Array.IndexOf(Closed, name) >= 0; };

            // The icons above the buildings, with the game's own pictures.
            NotificationManager icons = Single<NotificationManager>(shelf);
            icons.m_properties = Files.Make("level12", typeof(NotificationProperties), shelf.transform).GetComponent<NotificationProperties>();
            icons.m_bufferedItems = new FastList<NotificationManager.BufferedItem>();

            Nets = Prefabs<NetInfo>(shelf.transform, "m_lanes", delegate(NetInfo n) { n.InitializePrefab(); });
            Buildings = Prefabs<BuildingInfo>(shelf.transform, "m_autoRemove", delegate(BuildingInfo b)
            {
                b.m_cachedName = b.name;
                b.m_buildingAI = b.GetComponent<BuildingAI>();
                b.m_buildingAI.m_info = b;
            });

            _root = Files.Make("level9", typeof(UIView), shelf.transform);
            _root.SetActive(false);
            _root.transform.SetParent(null, false);
            foreach (string name in Closed) { UIComponent c = Named(name); if (c != null) c.isVisible = false; }
            Camera = _root.AddComponent<Camera>();
            Camera.orthographic = true;
            Camera.orthographicSize = 1f;
            Camera.nearClipPlane = -10f;
            aim(Camera);
            View = _root.GetComponent<UIView>();
            Set(View, "m_UICamera", Camera);
            Set(View, "m_MeshRenderer", _root.GetComponent<MeshRenderer>());
            Set(View, "m_MeshFilter", _root.GetComponent<MeshFilter>());
            Set(_root.GetComponent<UIInput>(), "m_UICamera", Camera);
            Set(View, "m_PanelsLibrary", Windows(shelf.transform, "sharedassets9.assets", typeof(SnapSettingsPanel)));
            _root.AddComponent<TestMouse>();
        }

        /// <summary>A map to build on. It has to be made before the interface wakes up.</summary>
        public City MakeCity(Shader lines) { return new City(this, _shelf, lines); }

        /// <summary>Puts tools that are awake in the place of the ones that are not.</summary>
        public void Use(ToolController tools)
        {
            _tools = tools;
            foreach (ToolBase t in tools.GetComponents<ToolBase>()) _toolList[t.GetType()] = t;
            ToolManager.instance.m_properties = tools;
            Hold();
        }

        /// <summary>The interface wakes up as when a city is loaded.</summary>
        public void Open() { _root.SetActive(true); }

        /// <summary>The game tells everybody that the city is there, and then fills its toolbar.</summary>
        public void LevelLoaded()
        {
            Tell("m_simulationDataReady");
            Tell("m_levelLoaded", SimulationManager.UpdateMode.LoadGame);
        }

        private static void Tell(string what, params object[] about)
        {
            Delegate d = (Delegate)typeof(LoadingManager).GetField(what, Hidden).GetValue(Singleton<LoadingManager>.instance);
            if (d != null) d.DynamicInvoke(about);
        }

        /// <summary>The game lets go of its tools whenever a part of the toolbar is destroyed, and finds them again in the city.</summary>
        public void Hold()
        {
            typeof(ToolsModifierControl).GetField("m_ToolController", Hidden).SetValue(null, _tools);
            typeof(ToolsModifierControl).GetField("m_Tools", Hidden).SetValue(null, _toolList);
        }

        /// <summary>The windows the game opens by name. The toolbar needs only one of them.</summary>
        private UIDynamicPanels Windows(Transform shelf, string file, Type window)
        {
            UIDynamicPanels.DynamicPanelInfo info = new UIDynamicPanels.DynamicPanelInfo();
            Set(info, "m_Name", window.Name);
            Set(info, "m_PanelRoot", Files.Make(file, window, shelf).GetComponent<UIComponent>());
            UIDynamicPanels all = ScriptableObject.CreateInstance<UIDynamicPanels>();
            all.m_DynamicPanels = new UIDynamicPanels.DynamicPanelInfo[] { info };
            return all;
        }

        private UIComponent Named(string name)
        {
            foreach (UIComponent c in _root.GetComponentsInChildren<UIComponent>(true)) if (c.gameObject.name == name) return c;
            Notes.Add(name + " was not found.");
            return null;
        }

        private List<T> Prefabs<T>(Transform shelf, string last, Action<T> start) where T : PrefabInfo
        {
            List<T> ready = new List<T>();
            FastList<PrefabCollection<T>.PrefabData> all = (FastList<PrefabCollection<T>.PrefabData>)typeof(PrefabCollection<T>).GetField("m_scenePrefabs", Hidden).GetValue(null);
            Dictionary<string, PrefabCollection<T>.PrefabData> names = (Dictionary<string, PrefabCollection<T>.PrefabData>)typeof(PrefabCollection<T>).GetField("m_prefabDict", Hidden).GetValue(null);
            List<T> found = Files.Prefabs<T>(shelf, last, delegate(Hashtable p)
            {
                return ((ItemClass.Availability)p["m_availableIn"] & ItemClass.Availability.Game) != 0 && (ItemClass.Placement)p["m_placementStyle"] == ItemClass.Placement.Manual && p["m_class"] != null;
            });
            foreach (T p in found)
            {
                try
                {
                    start(p);
                    p.m_prefabInitialized = true;
                    // The toolbar asks for this text. What cannot give it without a city is left out.
                    p.GetLocalizedTooltip();
                }
                catch (Exception e) { Notes.Add(typeof(T).Name + " " + p.name + " was left out: " + e.Message + " " + e.StackTrace.Split('\n')[0].Trim()); continue; }
                PrefabCollection<T>.PrefabData d = new PrefabCollection<T>.PrefabData { m_name = p.name, m_refcount = 1, m_prefab = p };
                p.m_prefabDataIndex = all.m_size;
                all.Add(d);
                names[p.name] = d;
                ready.Add(p);
            }
            return ready;
        }

        public static T Single<T>(GameObject shelf) where T : Component
        {
            T one = shelf.AddComponent<T>();
            typeof(Singleton<T>).GetField("sInstance", Hidden).SetValue(null, one);
            return one;
        }

        public static void Set(object target, string field, object value)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, Hidden | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (f == null) continue;
                f.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, field);
        }
    }
}
