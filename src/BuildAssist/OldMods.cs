using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework.Plugins;

namespace CS1BuildAssist
{
    /// <summary>
    /// The mods this one replaces. Two mods that arrange the same buttons would fight, so while an old one is on, its part of this mod
    /// stays off.
    /// </summary>
    public class OldMods
    {
        /// <summary>The name of the old mod that is on, or null.</summary>
        public string Toolbar { get; private set; }
        public string RoadTabs { get; private set; }
        public string Snapping { get; private set; }
        /// <summary>Has a ruler and shows numbers while the player builds.</summary>
        public string MeasureIt { get; private set; }
        /// <summary>Shows numbers while the player builds, and holds angles to whole steps.</summary>
        public string Precision { get; private set; }
        /// <summary>Has switches for what is shown on the map, and one of them is for the problem icons.</summary>
        public string ToggleIt { get; private set; }
        public string NoProblems { get; private set; }

        public static OldMods Find()
        {
            OldMods found = new OldMods();
            foreach (PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo())
            {
                if (!p.isEnabled) continue;
                foreach (Assembly a in p.GetAssemblies()) found.Notice(a.GetName().Name);
            }
            return found;
        }

        public void Notice(string assembly)
        {
            switch (assembly)
            {
                case "YetAnotherToolbar": Toolbar = "Yet Another Toolbar"; break;
                case "BetterRoadToolbar": RoadTabs = "Better Road Toolbar"; break;
                case "SaneSnappingSettings": Snapping = "Sane Snapping Settings"; break;
                case "MeasureIt": MeasureIt = "Measure It!"; break;
                case "PrecisionEngineering": Precision = "Precision Engineering"; break;
                case "ToggleIt": ToggleIt = "Toggle It!"; break;
                case "NoProblems": NoProblems = "No Problem Notifications"; break;
            }
        }

        /// <summary>The names in one line, or null.</summary>
        public string Names
        {
            get
            {
                List<string> names = new List<string>();
                foreach (string n in new string[] { Toolbar, RoadTabs, Snapping, MeasureIt, Precision, ToggleIt, NoProblems }) if (n != null) names.Add(n);
                return names.Count == 0 ? null : string.Join(", ", names.ToArray());
            }
        }
    }
}
