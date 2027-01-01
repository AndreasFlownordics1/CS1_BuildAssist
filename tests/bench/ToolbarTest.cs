using System.Collections;
using System.Collections.Generic;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;

namespace Bench
{
    /// <summary>Builds with the larger toolbar the way a player would.</summary>
    public class ToolbarTest : BenchTest
    {
        private int _fullest;

        protected override IEnumerator Play()
        {
            FilterRows.AfterFill();
            yield return OpenPage(0);
            yield return StartMod();
            CheckPage("the page that was open");
            yield return Pages();
            CheckCost("with a page open");
            yield return Sizes();
            yield return Closed();
            yield return Fold();
            yield return Scroll();
            yield return Tooltips();
            yield return Search();
            yield return Resize();
        }

        private IEnumerator Pages()
        {
            int most = 0;
            for (int i = 0; i < MainTabs.childCount; i++)
            {
                if (!HasIcons(i)) continue;
                yield return OpenPage(i);
                CheckPage(MainTabs.components[i].name);
                if (List.childCount <= most) continue;
                most = List.childCount;
                _fullest = i;
            }
            yield return OpenPage(_fullest);
            Note("The fullest page is " + MainTabs.components[_fullest].name + " with " + most + " icons.");
            yield return Shoot("1 fullest page");
        }

        private IEnumerator Sizes()
        {
            // The last icon is chosen, so it has to be scrolled into view each time.
            yield return Wheel(-50);
            List<UIComponent> icons = Icons(List);
            ((UIButton)icons[icons.Count - 1]).SimulateClick();
            int[][] some = { new int[] { 1, 12, 100 }, new int[] { 2, 7, 100 }, new int[] { 3, 9, 100 }, new int[] { 4, 16, 60 }, new int[] { 4, 12, 120 }, new int[] { 2, 16, 75 }, new int[] { 1, 7, 100 }, new int[] { 3, 16, 85 } };
            foreach (int[] one in some)
            {
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = one[0]; s.Columns = one[1]; s.Size = one[2]; });
                string name = one[0] + " rows of " + one[1] + " at " + one[2] + "%";
                CheckPage(name);
                Check(SeesChosen(), name + " shows what is chosen");
                if (one[0] > 2) yield return Shoot("2 " + one[0] + " by " + one[1] + " at " + one[2]);
            }
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); s.Background = 40; });
            UIComponent ground = UIView.Find("CS1_BuildAssist_Background");
            Check(ground.isVisible && Mathf.Abs(ground.opacity - 0.4f) < 0.01f && Near(Place(ground), Place(Area)) && Area.backgroundSprite == "", "a lighter background: " + Place(ground) + " and " + Place(Area) + ", " + ground.opacity);
            CheckPage("a lighter background");
            yield return Shoot("3 background 40");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Background = 0; });
            Check(!ground.isVisible && Area.backgroundSprite == "", "no background");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Background = 100; });
            Check(!ground.isVisible && Area.backgroundSprite == "SubcategoriesPanel", "the game's own background");
        }

        /// <summary>The toolbar gets another size while a page is closed. The page has to be right in the first frame the player sees it.</summary>
        private IEnumerator Closed()
        {
            int open = _fullest;
            int[][] some = { new int[] { 4, 8, 80 }, new int[] { 1, 9, 100 }, new int[] { 3, 10, 80 }, new int[] { 3, 7, 100 }, new int[] { 1, 7, 100 }, new int[] { 2, 12, 90 } };
            foreach (int[] one in some)
            {
                // It was left with its last icons in view.
                yield return OpenPage(_fullest);
                yield return Point(List);
                yield return Wheel(-50);
                yield return OpenPage(open);
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = one[0]; s.Columns = one[1]; s.Size = one[2]; });
                for (int i = 0; i < MainTabs.childCount; i++)
                {
                    if (i == open || !HasIcons(i)) continue;
                    MainTabs.selectedIndex = i;
                    yield return null;
                    CheckPage(MainTabs.components[i].name + " was closed when the toolbar got " + one[0] + " rows of " + one[1] + " at " + one[2] + "%");
                    Check(List.scrollPosition == Vector2.zero, "and it starts from the top: " + List.scrollPosition);
                }
                open = open == 0 ? _fullest : 0;
            }
            yield return OpenPage(_fullest);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
        }

        private IEnumerator Fold()
        {
            UIButton fold = UIView.Find<UIButton>("CS1_BuildAssist_Fold");
            yield return Shortcut(KeyCode.T);
            CheckPage("folded with the key");
            Check(Mod.Folded && Now.Rows == 2 && SeesChosen(), "the key folds the toolbar and keeps what is chosen in view");
            yield return Shoot("4 folded");
            yield return Click(fold);
            CheckPage("unfolded with the button");
            Check(!Mod.Folded && SeesChosen(), "the button unfolds it");
            // Two quick clicks are one double click to the game.
            yield return Click(fold);
            yield return Click(fold);
            Check(!Mod.Folded, "two quick clicks fold and unfold");
            yield return Shortcut(KeyCode.LeftShift, KeyCode.T);
            Check(!Mod.Folded, "Shift+T is not the shortcut");
        }

        private IEnumerator Scroll()
        {
            UIScrollablePanel list = List;
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Columns = 7; });
            list.scrollPosition = Vector2.zero;
            yield return Frames(2);
            CheckPage("scrolled to the top");
            yield return Point(Icons(list)[0]);
            yield return Wheel(-1);
            float one = list.scrollPosition.y;
            Check(one == Layout.RowStep, "the wheel scrolls one row: " + one);
            CheckPage("scrolled one row");
            yield return Wheel(-50);
            float most = list.scrollPosition.y;
            CheckPage("scrolled to the end");
            Check(most > one && most % Layout.RowStep == 0, "the end is a whole row: " + most);
            yield return Shoot("5 the end of the list");
            yield return Wheel(1);
            Check(list.scrollPosition.y == most - Layout.RowStep, "and back again: " + list.scrollPosition.y);
            UIScrollbar bar = list.parent.Find<UIScrollbar>("CS1_BuildAssist_Scrollbar");
            yield return Click(bar.trackObject, 0.5f, 0.02f);
            yield return Point(bar.thumbObject, 0.5f, 0.3f);
            yield return Press(true);
            yield return Point(bar.trackObject, 0.5f, 0.99f);
            yield return Press(false);
            Check(list.scrollPosition.y == most, "the scrollbar can be dragged to the end: " + list.scrollPosition.y);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = 1; });
            yield return Point(List);
            yield return Wheel(50);
            Check(list.scrollPosition.y == 0 && list.scrollPosition.x == 0, "one row scrolls sideways to its start: " + list.scrollPosition);
            yield return Wheel(-1);
            Check(list.scrollPosition.y == 0 && list.scrollPosition.x > 0, "and on: " + list.scrollPosition);
            CheckPage("one row after the wheel");
            yield return Wheel(50);
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
        }

        private IEnumerator Tooltips()
        {
            List.scrollPosition = Vector2.zero;
            for (int on = 1; on >= 0; on--)
            {
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.ClearTooltips = on == 1; });
                yield return PointAway();
                UIComponent icon = Icons(List)[3];
                yield return Point(icon);
                yield return Wait(1f);
                // The mouse always moves a little, and that is when the game places the tooltip.
                yield return Point(icon, 0.55f, 0.5f);
                yield return Wait(0.3f);
                UIComponent box = icon.tooltipBox;
                Check(box != null && box.isVisible, "the tooltip is shown");
                if (box == null) yield break;
                Rect r = Place(box), tabs = Place(Tabs);
                Check(on == 0 || (r.yMax <= tabs.yMin && r.yMin >= 0), "the tooltip is above the toolbar: " + r + " and the tabs " + tabs);
                Check(on == 1 || r.yMax > tabs.yMin, "without that choice it is where the game puts it: " + r);
                yield return Shoot("6 tooltip " + (on == 1 ? "above" : "of the game"));
            }
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.ClearTooltips = true; });
            yield return PointAway();
        }

        protected IEnumerator Search()
        {
            yield return OpenPage(0);
            AssetSearchBar bar = Page.GetComponentInChildren<AssetSearchBar>();
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
            Page.Find<UITextField>("SearchTextField").text = "tram";
            yield return Frames(3);
            UIPanel found = Page.Find<UIPanel>("SearchResultsPanel");
            UIScrollablePanel list = found.GetComponentInChildren<UIScrollablePanel>();
            List<string> names = new List<string>();
            foreach (UIComponent c in Icons(list)) names.Add(((PrefabInfo)((UIComponent)c.objectUserData).objectUserData).name);
            List<string> twice = new List<string>();
            foreach (string n in names) if (names.IndexOf(n) != names.LastIndexOf(n)) twice.Add(n);
            Check(names.Count > 5 && twice.Count == 0, "a search finds each road once: " + names.Count + " roads, twice: " + string.Join(", ", twice.ToArray()));
            CheckFound(found, list, "a search");
            yield return Shoot("7 search");
            yield return Shortcut(KeyCode.T);
            CheckFound(found, list, "a search in one row");
            yield return Shortcut(KeyCode.T);
            CheckFound(found, list, "a search in two rows again");
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
            CheckPage("after the search");
            yield return Click(Tab(RoadSort.Pedestrian));
            CheckPage("another tab after the search");
            Check(bar != null, "the search is the game's own");
        }

        private void CheckFound(UIPanel found, UIScrollablePanel list, string when)
        {
            UIComponent ground = MainTabs.tabPages;
            Rect area = Place(ground), panel = Place(found), seen = Seen(list);
            string bad = Near(area, panel) ? "" : ", it is at " + panel + " and not " + area;
            int cut = 0;
            foreach (UIComponent i in Icons(list))
            {
                Rect r = Place(i);
                bool whole = r.xMin > seen.xMin - 0.5f && r.xMax < seen.xMax + 0.5f && r.yMin > seen.yMin - 0.5f && r.yMax < seen.yMax + 0.5f;
                if (!whole && r.xMax > seen.xMin + 0.5f && r.xMin < seen.xMax - 0.5f && r.yMax > seen.yMin + 0.5f && r.yMin < seen.yMax - 0.5f) cut++;
            }
            if (cut > 0) bad += ", " + cut + " icons are cut";
            if (list.wrapLayout == Mod.Folded) bad += ", the rows are wrong";
            Check(bad == "", when + bad);
        }

        private IEnumerator Resize()
        {
            int wide = Stage.Camera.pixelWidth, tall = Stage.Camera.pixelHeight;
            foreach (int other in new int[] { 1024 * 65536 + 768, 2560 * 65536 + 1080, 1280 * 65536 + 720 })
            {
                Aim(Stage.Camera, other >> 16, other & 65535);
                yield return Frames(4);
                CheckPage("a screen of " + (other >> 16) + " by " + (other & 65535));
                yield return Shoot("8 screen " + (other >> 16));
            }
            Aim(Stage.Camera, wide, tall);
            yield return Frames(4);
            CheckPage("back to the first screen");
        }
    }
}
