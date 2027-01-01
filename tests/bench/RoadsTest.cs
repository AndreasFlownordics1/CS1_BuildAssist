using System;
using System.Collections;
using System.Collections.Generic;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;

namespace Bench
{
    /// <summary>Looks for roads in the new tabs, picks them up and tries the snapping that belongs to them.</summary>
    public class RoadsTest : BenchTest
    {
        protected override IEnumerator Play()
        {
            Dictionary<string, List<string>> game = Contents(MainTabs.tabPages.components[0]);
            Snapping();
            Check(SnapNow == Snaps.All, "a city starts with all snapping on");
            yield return StartMod();
            yield return OpenPage(0);
            Compare(game, Contents(Page));
            yield return EachTab();
            yield return PickUp();
            yield return Filters();
            yield return TurnOffAndOn();
            yield return SnapEachKind();
            yield return StopMod();
            Check(SnapNow == Snaps.All, "all snapping is on again when the mod stops");
        }

        /// <summary>The names of everything in each tab of a page.</summary>
        private static Dictionary<string, List<string>> Contents(UIComponent page)
        {
            Dictionary<string, List<string>> all = new Dictionary<string, List<string>>();
            foreach (GeneratedScrollPanel p in page.GetComponentsInChildren<GeneratedScrollPanel>(true))
            {
                List<string> names = new List<string>();
                foreach (UIComponent c in p.component.Find<UIScrollablePanel>("ScrollablePanel").components) names.Add(((PrefabInfo)c.objectUserData).name);
                all[p.category] = names;
            }
            return all;
        }

        private void Compare(Dictionary<string, List<string>> game, Dictionary<string, List<string>> ours)
        {
            List<string> mine = new List<string>();
            foreach (List<string> l in ours.Values) mine.AddRange(l);
            string missing = "", counts = "", extra = "";
            List<string> theirs = new List<string>();
            foreach (KeyValuePair<string, List<string>> tab in game)
            {
                counts += " " + tab.Key + " " + tab.Value.Count;
                theirs.AddRange(tab.Value);
                foreach (string n in tab.Value) if (!mine.Contains(n)) missing += "\n    " + n + " from " + tab.Key;
            }
            Note("The game's tabs:" + counts);
            counts = "";
            foreach (KeyValuePair<string, List<string>> tab in ours) counts += " " + tab.Key + " " + tab.Value.Count;
            Note("Our tabs:" + counts);
            foreach (string n in mine) if (!theirs.Contains(n)) extra += ", " + n;
            Check(theirs.Count > 100 && missing == "", "everything in the game's tabs is in ours" + missing);
            if (extra != "") Note("Only in ours: " + extra.Substring(2));
        }

        private IEnumerator EachTab()
        {
            for (int i = 0; i < Tabs.childCount; i++)
            {
                UIButton tab = (UIButton)Tabs.components[i];
                yield return Click(tab);
                Check(Tabs.selectedIndex == i && Area.selectedIndex == i, tab.name + " opens");
                CheckPage(tab.name);
                CheckFilters(tab.name);
                Check(!string.IsNullOrEmpty(tab.tooltip) && !tab.tooltip.Contains("MAIN_CATEGORY"), tab.name + " has a name: " + tab.tooltip);
                foreach (string sprite in new string[] { tab.normalFgSprite, tab.focusedFgSprite, tab.hoveredFgSprite, tab.pressedFgSprite }) Check(tab.atlas[sprite] != null, tab.name + " has the picture " + sprite);
                Check(((UIComponent)((Component)MonoTutorialTag.Find(tab.name + "Group")).GetComponent<UIComponent>()) == tab, "the game's adviser finds " + tab.name);
                yield return Shoot("1 tab " + i.ToString("00") + " " + tab.name);
            }
        }

        /// <summary>The small filters above the icons are in one row, from the same place as in the game.</summary>
        private void CheckFilters(string when)
        {
            UIPanel row = Area.components[Area.selectedIndex].Find<UIPanel>("FilterPanel");
            float end = float.NaN;
            string bad = "";
            foreach (UIComponent c in row.components)
            {
                if (!c.isVisible) continue;
                if (c is UIMultiStateButton && string.IsNullOrEmpty(c.tooltip)) bad += " " + c.name + " has no text";
                Rect r = Place(c);
                if (float.IsNaN(end) ? Mathf.Abs(r.xMin - Place(Area).xMin - 42) > 0.5f : r.xMin < end + 3f || r.xMin > end + 5f) bad += " " + c.name + " at " + r.xMin;
                end = r.xMax;
            }
            Check(bad == "" && row.autoLayout, when + " has its filters in a row" + bad);
        }

        private IEnumerator PickUp()
        {
            yield return Click(Tab(RoadSort.Tram));
            foreach (int i in new int[] { 4, 11, 0 })
            {
                UIButton icon = (UIButton)Icons(List)[i];
                yield return Click(icon);
                NetTool tool = ToolsModifierControl.GetTool<NetTool>();
                Check(tool.m_prefab == (NetInfo)icon.objectUserData && ToolsModifierControl.toolController.CurrentTool == tool, "a click picks up " + ((NetInfo)icon.objectUserData).name);
                Check(icon.state == UIButton.ButtonState.Focused, "and shows it as chosen");
            }
            int options = 0;
            foreach (RoadsOptionPanel p in Stage.View.GetComponentsInChildren<RoadsOptionPanel>()) if (p.component.isVisible) options++;
            Check(options == 1, "the buttons for straight and curved roads are there once: " + options);
            yield return Click(Tab(RoadSort.Intersections));
            UIComponent crossing = Icons(List)[2];
            yield return Click(crossing);
            BuildingTool building = ToolsModifierControl.GetTool<BuildingTool>();
            Check(building.m_prefab == (BuildingInfo)crossing.objectUserData && ToolsModifierControl.toolController.CurrentTool == building, "a click picks up an intersection");
            options = 0;
            foreach (RoadsOptionPanel p in Stage.View.GetComponentsInChildren<RoadsOptionPanel>()) if (p.component.isVisible) options++;
            Check(options == 0, "and it has no buttons for curves");
        }

        private IEnumerator Filters()
        {
            yield return Click(Tab(RoadSort.Small));
            int all = Icons(List).Count;
            UIComponent oneWay = Area.components[Area.selectedIndex].Find<UIPanel>("FilterPanel").components[0];
            foreach (UIComponent c in oneWay.parent.components) if (c.isVisible && c.tooltip.ToLowerInvariant().Contains("one")) oneWay = c;
            yield return Click(oneWay);
            // The game fades the others out first.
            yield return Wait(0.6f);
            int some = Icons(List).Count;
            Check(some > 0 && some < all, "a filter shows " + some + " of " + all + " roads");
            CheckPage("filtered");
            yield return Shoot("2 filtered");
            yield return Click(oneWay);
            yield return Wait(0.6f);
            Check(Icons(List).Count == all, "and all of them again");
        }

        private IEnumerator TurnOffAndOn()
        {
            for (int open = 1; open >= 0; open--)
            {
                string when = open == 1 ? " with the page open" : " with the page closed";
                if (open == 0) { yield return Click(UIView.Find("TSCloseButton")); Check(MainTabs.selectedIndex == -1 && !UIView.Find("CS1_BuildAssist_Open").isVisible, "the page and the buttons close"); }
                else yield return Click(Tab(RoadSort.Tram));
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.RoadTabs = false; });
                if (open == 0) yield return OpenPage(0);
                Check(Page.GetComponent<RoadsGroupPanel>().GetType() == typeof(RoadsGroupPanel) && Page.isVisible && Tabs.childCount == 10, "the game's tabs are back" + when);
                CheckPage("the game's tabs" + when);
                CheckFilters("the game's tab" + when);
                Check(((Component)MonoTutorialTag.Find("RoadsSmallGroup")).transform.IsChildOf(Page.transform), "and the game's adviser finds them" + when);
                if (open == 1) yield return Shoot("3 the game's tabs");
                yield return Click(Tabs.components[2]);
                CheckPage("another of the game's tabs" + when);
                if (open == 0) yield return Click(UIView.Find("TSCloseButton"));
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.RoadTabs = true; });
                if (open == 0) yield return OpenPage(0);
                Check(Page.GetComponent<SortedRoads>() != null && Page.isVisible && Tabs.childCount == 15, "our tabs are back" + when);
                CheckPage("our tabs" + when);
                CheckFilters("our tab" + when);
            }
        }

        // Snapping

        private static int SnapNow { get { return (int)ToolsModifierControl.GetTool<NetTool>().m_snap; } }

        /// <summary>The game's own panel for snapping finds the tool when it wakes up.</summary>
        private static void Snapping() { SnapSettingsPanel.snapToAll = true; }

        private IEnumerator SnapEachKind()
        {
            yield return PickOne(Kind.Road);
            Check(SnapNow == 15, "a road starts with all snapping: " + SnapNow);
            yield return PickOne(Kind.Path);
            Check(SnapNow == 5, "a path snaps to angles and the grid: " + SnapNow);
            yield return PickOne(Kind.Fence);
            Check(SnapNow == 1, "a fence snaps to angles: " + SnapNow);
            yield return PickOne(Kind.Other);
            Check(SnapNow == 15, "a pipe or a power line starts with all snapping: " + SnapNow);
            yield return PickOne(Kind.Path);
            SnapSettingsPanel.snapToLength = true;
            SnapSettingsPanel.snapToAngles = false;
            yield return Frames(3);
            Check(Now.SnapPath == 6 && SnapNow == 6, "the game's own buttons change what is remembered: " + Now.SnapPath);
            yield return PickOne(Kind.Road);
            Check(SnapNow == 15 && Now.SnapRoad == 15, "but not for roads");
            yield return PickOne(Kind.Path);
            Check(SnapNow == 6, "and paths still have it");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.SetSnap(Kind.Path, 9); });
            Check(SnapNow == 9 && !SnapSettingsPanel.snapToGrid && SnapSettingsPanel.snapToHelperLine, "a choice in the window works at once");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnSnapping = false; });
            Check(SnapNow == 15, "turned off, the game's snapping is back");
            SnapSettingsPanel.snapToGrid = false;
            yield return PickOne(Kind.Road);
            Check(SnapNow == 11 && Now.SnapPath == 9 && Now.SnapRoad == 15, "and the mod leaves it alone");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnSnapping = true; });
            Check(SnapNow == 15, "turned on again it is as remembered");
            CS1BuildAssist.Settings file = null;
            yield return Wait(1.3f);
            file = CS1BuildAssist.Settings.Load(Controller.FilePath, delegate(string problem) { Check(false, problem); });
            Check(file.SnapPath == 9 && file.OwnSnapping, "what is remembered is saved");
        }

        /// <summary>Finds a thing of a kind in the toolbar and clicks on it.</summary>
        private IEnumerator PickOne(Kind kind)
        {
            for (int m = 0; m < MainTabs.childCount; m++)
            {
                if (!HasIcons(m)) continue;
                UIComponent page = MainTabs.tabPages.components[m];
                UITabContainer area = page.Find<UITabContainer>("GTSContainer");
                for (int t = 0; t < area.childCount; t++)
                    foreach (UIComponent c in area.components[t].Find<UIScrollablePanel>("ScrollablePanel").components)
                    {
                        NetInfo n = c.objectUserData as NetInfo;
                        if (n == null || Roads.KindOf(n) != kind || !c.isEnabled) continue;
                        yield return OpenPage(m);
                        yield return Click(Tabs.components[t]);
                        List.ScrollIntoView(c);
                        yield return Click(c);
                        yield return Frames(1);
                        Check(ToolsModifierControl.GetTool<NetTool>().m_prefab == n, kind + ": " + n.name + " is picked up");
                        yield break;
                    }
            }
            throw new Exception("There is nothing of the kind " + kind + ".");
        }
    }
}
