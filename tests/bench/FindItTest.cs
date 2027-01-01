using System;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace Bench
{
    /// <summary>Find It by sway2020, SamsamTS and others. Its page is built like the game's, with a list of its own in the only tab.</summary>
    public class FindItTest : GuestTest
    {
        protected override ulong Number { get { return 2133885971; } }
        protected override string Button { get { return "FindItMainButton"; } }
        protected override UIComponent Around { get { return Area; } }
        protected override UIScrollablePanel Guest { get { return List; } }
        protected override bool HasScrollbar { get { return true; } }
        protected override int Kinds { get { return Menu.items.Length; } }
        // There are no trees in the test.
        protected override int None { get { return Kinds - 1; } }
        protected override void Choose(int kind) { Menu.selectedIndex = kind; }

        /// <summary>Where the player chooses between roads, houses and so on.</summary>
        private static UIDropDown Menu { get { return UIView.Find<UIDropDown>("FindIt_AssetTypeFilter"); } }

        protected override void Begin()
        {
            City.Ready<NetInfo>();
            City.Ready<BuildingInfo>();
            Assembly mod = Assembly.Load("FindIt");
            // It would tell what is new in a window of its own.
            mod.GetType("FindIt.Settings").GetField("disableUpdateNotice", Hidden).SetValue(null, true);
            Type tags = mod.GetType("FindIt.AssetTagList"), main = mod.GetType("FindIt.FindIt");
            object list = Activator.CreateInstance(tags);
            tags.GetField("instance").SetValue(null, list);
            tags.GetMethod("Init").Invoke(list, null);
            main.GetField("instance").SetValue(null, new GameObject("FindIt").AddComponent(main));
        }
    }
}
