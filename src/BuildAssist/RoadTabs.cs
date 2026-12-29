using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using UnityEngine;

namespace CS1BuildAssist
{
    /// <summary>
    /// Replaces the page with roads by one with better tabs. The game's own page is only put aside, so nothing in the game is changed
    /// and it can be put back at any time.
    /// </summary>
    public class RoadTabs
    {
        private const string PageTemplate = "ScrollableSubPanelTemplate", ShelfName = "CS1_BuildAssist_Shelf", TabRow = "GroupToolstrip";
        private readonly UITabstrip _strip;
        private readonly UIComponent _game;
        private UIComponent _ours;
        private bool _on;

        public RoadTabs()
        {
            _strip = UIView.Find<UITabstrip>("MainToolstrip");
            if (_strip == null || _strip.tabPages == null) throw new InvalidOperationException("The game's toolbar was not found.");
            foreach (UIComponent page in _strip.tabPages.components)
            {
                RoadsGroupPanel roads = page.GetComponent<RoadsGroupPanel>();
                if (roads != null && roads.GetType() == typeof(RoadsGroupPanel)) _game = page;
            }
            if (_game == null) throw new InvalidOperationException("The game's page with roads was not found.");
        }

        public bool On { get { return _on; } }

        public void Set(bool on)
        {
            if (on == _on) return;
            if (on && _ours == null) _ours = FindShelved();
            Swap(on);
            _on = on;
        }

        private void Swap(bool on)
        {
            UITabContainer pages = _strip.tabPages;
            int open = _strip.selectedIndex;
            // The game does the same while it fills its toolbar. Without it the player's tool would change.
            SortedRoadsPage.Refreshing = true;
            try
            {
                _strip.selectedIndex = -1;
                UIComponent old = on ? _game : _ours;
                int place = old.zOrder;
                // The old page goes first, because both use the same tags and the last one to appear gets them.
                pages.RemoveUIComponent(old);
                old.gameObject.SetActive(false);
                old.transform.SetParent(Shelf().transform, false);
                if (on && _ours == null) _ours = Build(pages);
                else NameFilters(pages.AttachUIComponent((on ? _ours : _game).gameObject));
                UIComponent page = on ? _ours : _game;
                page.transform.localScale = Vector3.one;
                page.isVisible = false;
                page.zOrder = place;
                page.GetComponent<RoadsGroupPanel>().RefreshPanel();
                OpenNoTab(page.Find<UITabstrip>(TabRow));
                TakeOptionTags(on ? typeof(SortedRoadsPage) : typeof(RoadsPanel));
            }
            finally
            {
                _strip.selectedIndex = open;
                SortedRoadsPage.Refreshing = false;
                KeepTab(on ? _ours : _game);
            }
        }

        /// <summary>The game's filters lose their tooltips when a page has been away, because they look for a translation without a name.</summary>
        private static void NameFilters(UIComponent page)
        {
            const string picture = "UIFilter";
            foreach (UIMultiStateButton b in page.GetComponentsInChildren<UIMultiStateButton>(true))
            {
                string sprite = b.foregroundSprites[0].normal;
                if (b.isTooltipLocalized && string.IsNullOrEmpty(b.tooltipLocaleID) && sprite.StartsWith(picture)) b.tooltip = Locale.Get("UIFILTER", sprite.Substring(picture.Length));
            }
        }

        /// <summary>Until it has been shown, a page believes that its first tab is open, and then the game would not open it.</summary>
        private static void OpenNoTab(UITabstrip tabs)
        {
            int open = tabs.selectedIndex;
            if (open < 0 || tabs.tabPages.components[open].isVisibleSelf) return;
            tabs.selectedIndex = -1;
            tabs.tabPages.selectedIndex = -1;
        }

        /// <summary>A row of tabs goes back to its start in its first frame. If the page is open then, that would leave it empty.</summary>
        private static void KeepTab(UIComponent page)
        {
            UITabstrip tabs = page == null ? null : page.Find<UITabstrip>(TabRow);
            if (tabs != null) tabs.startSelectedIndex = tabs.selectedIndex;
        }

        /// <summary>Made in the same way as the game makes its own.</summary>
        private UIComponent Build(UITabContainer pages)
        {
            GameObject o = UITemplateManager.GetAsGameObject(PageTemplate);
            o.name = _game.gameObject.name;
            UIComponent page = pages.AttachUIComponent(o);
            page.isVisible = false;
            page.isInteractive = true;
            RoadsGroupPanel game = _game.GetComponent<RoadsGroupPanel>();
            SortedRoads ours = o.AddComponent<SortedRoads>();
            ours.m_OptionsBar = game.m_OptionsBar;
            ours.m_DefaultInfoTooltipAtlas = game.m_DefaultInfoTooltipAtlas;
            return page;
        }

        private static GameObject Shelf()
        {
            GameObject shelf = GameObject.Find(ShelfName);
            return shelf != null ? shelf : new GameObject(ShelfName);
        }

        /// <summary>
        /// The page from before, if the mod was turned off and on again in the same city. Pages are never destroyed while a city is
        /// open, because the game would forget its tooltips with them.
        /// </summary>
        private static UIComponent FindShelved()
        {
            SortedRoads[] all = Shelf().GetComponentsInChildren<SortedRoads>(true);
            return all.Length == 0 ? null : all[0].GetComponent<UIComponent>();
        }

        /// <summary>The buttons for straight and curved roads exist once for each kind of page, and the shortcuts go to the last one that asked.</summary>
        private void TakeOptionTags(Type page)
        {
            UIComponent bar = _game.GetComponent<RoadsGroupPanel>().m_OptionsBar;
            UIComponent options = bar == null ? null : bar.Find("RoadsOptionPanel(" + page + ")");
            if (options == null) return;
            foreach (TutorialUITag t in options.GetComponentsInChildren<TutorialUITag>(true)) if (!string.IsNullOrEmpty(t.m_Tag)) t.tutorialTag = t.m_Tag;
        }
    }

    /// <summary>The page with roads. The game finds and refreshes it like its own.</summary>
    public class SortedRoads : RoadsGroupPanel
    {
        private const string ButtonTemplate = "SubbarButtonTemplate";
        private List<string> _tabs;
        private UITextField _search;

        protected override bool CustomRefreshPanel()
        {
            // The roads in a city never change, and the game keeps its tabs in place too.
            if (_tabs == null) _tabs = FindTabs();
            for (int i = 0; i < _tabs.Count; i++) Fill(i, _tabs[i]);
            if (_search == null)
            {
                _search = component.Find<UITextField>("SearchTextField");
                if (_search != null) _search.eventTextChanged += HideTwins;
            }
            return true;
        }

        private List<string> FindTabs()
        {
            ItemClass.Availability mode = ToolManager.instance.m_properties.m_mode;
            List<string> found = new List<string>();
            for (uint i = 0; i < PrefabCollection<NetInfo>.LoadedCount(); i++)
            {
                NetInfo n = PrefabCollection<NetInfo>.GetLoaded(i);
                if (n == null || !IsServiceValid(n) || (n.m_availableIn & mode) == 0 || n.m_placementStyle != ItemClass.Placement.Manual) continue;
                RoadFacts r = Roads.Of(n);
                foreach (string tab in RoadSort.Sorted) if (!found.Contains(tab) && RoadSort.Belongs(r, tab)) found.Add(tab);
                foreach (string tab in RoadSort.Kept) if (!found.Contains(tab) && RoadSort.Belongs(r, tab)) found.Add(tab);
            }
            for (uint i = 0; i < PrefabCollection<BuildingInfo>.LoadedCount(); i++)
            {
                BuildingInfo b = PrefabCollection<BuildingInfo>.GetLoaded(i);
                if (b == null || !IsServiceValid(b) || !IsCategoryRelevant(b.category) || (b.m_availableIn & mode) == 0 || b.m_placementStyle != ItemClass.Placement.Manual) continue;
                string tab = RoadSort.TabOfBuilding(b.category);
                if (!found.Contains(tab)) found.Add(tab);
            }
            found.Sort(delegate(string a, string b) { return RoadSort.Place(a).CompareTo(RoadSort.Place(b)); });
            return found;
        }

        private void Fill(int index, string tab)
        {
            UIButton b = index < m_Strip.childCount
                ? m_Strip.components[index] as UIButton
                : m_Strip.AddTab(tab, UITemplateManager.GetAsGameObject(ButtonTemplate), FilterRows.Waiting(UITemplateManager.GetAsGameObject(kSubbarPanelTemplate)), typeof(SortedRoadsPage)) as UIButton;
            b.isEnabled = true;
            b.GetComponent<TutorialUITag>().tutorialTag = tab + "Group";
            SortedRoadsPage page = m_Strip.GetComponentInContainer(b, typeof(SortedRoadsPage)) as SortedRoadsPage;
            page.component.isInteractive = true;
            page.m_OptionsBar = m_OptionsBar;
            page.m_DefaultInfoTooltipAtlas = m_DefaultInfoTooltipAtlas;
            page.category = tab;
            page.RefreshPanel();
            Dress(b, tab);
        }

        private static void Dress(UIButton b, string tab)
        {
            string sprite = "SubBar" + tab, tip = null;
            switch (tab)
            {
                case RoadSort.Pedestrian: tip = Text.PedestrianTab; break;
                case RoadSort.Bike: tip = Text.BikeTab; break;
                case RoadSort.Bus: sprite = "SubBarPublicTransportBus"; tip = Text.BusTab; break;
                case RoadSort.Tram: sprite = "SubBarPublicTransportTram"; tip = Text.TramTab; break;
                case RoadSort.Trolleybus: sprite = "SubBarPublicTransportTrolleybus"; tip = Text.TrolleybusTab; break;
                case RoadSort.Monorail: sprite = "SubBarPublicTransportMonorail"; tip = Text.MonorailTab; break;
                case RoadSort.Industry: sprite = "SubBarDistrictSpecializationIndustrial"; tip = Text.IndustryTab; break;
            }
            b.normalFgSprite = sprite;
            b.focusedFgSprite = sprite + "Focused";
            b.hoveredFgSprite = sprite + "Hovered";
            b.pressedFgSprite = sprite + "Pressed";
            b.disabledFgSprite = sprite + "Disabled";
            // The game has no tab for bikes, but it has two small bikes in the same two colors as its tabs.
            if (tab == RoadSort.Bike)
            {
                b.normalFgSprite = b.hoveredFgSprite = b.pressedFgSprite = b.disabledFgSprite = "IconCitizenBicycleVehicle";
                b.focusedFgSprite = "IconTouristBicycleVehicle";
            }
            b.tooltip = tip ?? Locale.Get("MAIN_CATEGORY", tab);
        }

        /// <summary>A road can be in more than one tab, but a search should find it once.</summary>
        private void HideTwins(UIComponent c, string text)
        {
            UIComponent results = component.Find("SearchResultsPanel");
            UIScrollablePanel list = results == null ? null : results.GetComponentInChildren<UIScrollablePanel>();
            if (list == null) return;
            List<object> seen = new List<object>();
            for (int i = 0; i < list.childCount; i++)
            {
                UIComponent hit = list.components[i];
                UIButton road = hit.isVisibleSelf ? hit.objectUserData as UIButton : null;
                if (road == null || road.objectUserData == null) continue;
                if (seen.Contains(road.objectUserData)) hit.isVisible = false;
                else seen.Add(road.objectUserData);
            }
        }
    }

    /// <summary>The roads in one tab.</summary>
    public class SortedRoadsPage : GeneratedScrollPanel
    {
        /// <summary>While true, the game leaves the player's tool alone when pages are shown and hidden.</summary>
        internal static bool Refreshing { get { return m_IsRefreshing; } set { m_IsRefreshing = value; } }

        public override ItemClass.Service service { get { return ItemClass.Service.Road; } }

        protected override bool IsServiceValid(NetInfo info)
        {
            ItemClass.Service s = info.GetService();
            return (s == ItemClass.Service.Road && (info.m_vehicleTypes & VehicleInfo.VehicleType.Car) != 0) || s == ItemClass.Service.Race;
        }

        protected override bool IsCategoryValid(NetInfo info, bool ignore) { return ignore || RoadSort.Belongs(Roads.Of(info), category); }

        protected override bool IsCategoryValid(BuildingInfo info, bool ignore)
        {
            return ignore || (info.category != "PublicTransportHubs" && RoadSort.TabOfBuilding(info.category) == category);
        }

        public override void RefreshPanel()
        {
            base.RefreshPanel();
            PopulateAssets(AssetFilter.Net | AssetFilter.Building, Compare);
        }

        private int Compare(PrefabInfo a, PrefabInfo b)
        {
            NetInfo x = a as NetInfo, y = b as NetInfo;
            return x == null || y == null || RoadSort.Keeps(category) ? ItemsTypeSort(a, b) : RoadSort.Compare(Roads.Of(x), Roads.Of(y));
        }

        /// <summary>Picks up the road or the intersection, as the game's own page does.</summary>
        protected override void OnButtonClicked(UIComponent comp)
        {
            NetInfo net = comp.objectUserData as NetInfo;
            BuildingInfo building = comp.objectUserData as BuildingInfo;
            if (net != null)
            {
                ShowRoadsOptionPanel();
                NetTool tool = SetTool<NetTool>();
                if (tool != null) tool.Prefab = net;
            }
            else if (building != null)
            {
                HideRoadsOptionPanel();
                BuildingTool tool = SetTool<BuildingTool>();
                if (tool == null) return;
                tool.m_prefab = building;
                tool.m_relocate = 0;
            }
        }
    }
}
