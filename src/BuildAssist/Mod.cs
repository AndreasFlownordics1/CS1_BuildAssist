using System.Reflection;
using ICities;
using UnityEngine;

[assembly: AssemblyTitle("CS1_BuildAssist")]
[assembly: AssemblyVersion("1.2.0." + CS1BuildAssist.Mod.Copy)]

namespace CS1BuildAssist
{
    public class Mod : IUserMod
    {
        /// <summary>
        /// The end of the version. The game takes two files with the same name and version for one, and then only the copy from the Workshop is
        /// there, also when that one is turned off. So the copy that install.ps1 puts in Addons\Mods has a version of its own.
        /// </summary>
#if WORKSHOP
        internal const string Copy = "0";
#else
        internal const string Copy = "1";
#endif

        public string Name { get { return Text.Name; } }
        public string Description { get { return Text.Description; } }

        public void OnSettingsUI(UIHelperBase helper) { OptionsPage.Build(helper); }

        /// <summary>The game calls this when the mod is turned off or its file is replaced while a city is open.</summary>
        public void OnDisabled() { Controller.Stop(); }

        public static void Log(string message) { Debug.Log("[CS1_BuildAssist] " + message); }
    }

    public class Loading : LoadingExtensionBase
    {
        /// <summary>The game calls this when it starts to load. It can happen more than once.</summary>
        public override void OnCreated(ILoading loading)
        {
            base.OnCreated(loading);
            LoadingManager.instance.m_simulationDataReady -= FilterRows.BeforeFill;
            LoadingManager.instance.m_simulationDataReady += FilterRows.BeforeFill;
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            FilterRows.AfterFill();
            Controller.Stop();
            bool city = mode == LoadMode.NewGame || mode == LoadMode.LoadGame || mode == LoadMode.NewGameFromScenario || mode == LoadMode.LoadScenario;
            if (city) Controller.Begin();
        }

        public override void OnLevelUnloading() { Controller.Stop(); base.OnLevelUnloading(); }

        public override void OnReleased()
        {
            Controller.Stop();
            LoadingManager.instance.m_simulationDataReady -= FilterRows.BeforeFill;
            base.OnReleased();
        }
    }

    /// <summary>The game calls this in its simulation, also while it is paused.</summary>
    public class Ticks : ThreadingExtensionBase
    {
        public override void OnBeforeSimulationTick()
        {
            AngleSteps s = Holding;
            if (s != null) s.Before();
        }

        public override void OnAfterSimulationTick()
        {
            AngleSteps s = Holding;
            if (s != null) s.After();
        }

        private static AngleSteps Holding { get { Controller c = Controller.Current; return ReferenceEquals(c, null) ? null : c.Holding; } }
    }
}
