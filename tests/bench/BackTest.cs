using System.Collections;
using System.Diagnostics;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;

namespace Bench
{
    /// <summary>Turns the mod off after it has been used, and compares every part of the toolbar with how the game made it.</summary>
    public class BackTest : ToolbarTest
    {
        protected override IEnumerator Play()
        {
            FilterRows.AfterFill();
            yield return Tour();
            Snapshot before = new Snapshot(Stage.View);
            before.Save("snapshot.txt");

            yield return StartMod();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = 3; s.Columns = 9; s.Size = 85; s.Background = 40; });
            yield return Tour();
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = 1; });
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            yield return Search();
            yield return Refresh();

            yield return OpenPage(0);
            // The other pages have not been open since this change when everything is turned off.
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = 1; s.Columns = 8; });
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnToolbar = s.RoadTabs = false; });
            yield return Compare(before, "with every part turned off the game's toolbar is its own");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Reset(); });
            CheckPage("turned on again");
            yield return StopMod();
            yield return Compare(before, "nothing is changed when the mod stops");
            string left = "";
            foreach (Transform t in Stage.View.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("CS1") && t.name != "RoadsOptionPanel(CS1BuildAssist.SortedRoadsPage)") left += " " + t.name;
            Check(left == "", "nothing of the mod is left behind" + left);
            yield return SearchWithout();

            // Another city in the same game.
            yield return StartMod();
            CheckPage("started again");
        }

        private IEnumerator Compare(Snapshot before, string what)
        {
            // The game puts many things in order only when they are shown.
            yield return Tour();
            string other = before.Differences(new Snapshot(Stage.View));
            Check(other == "", what + other);
        }

        /// <summary>The game does this at every milestone and when the language changes.</summary>
        private IEnumerator Refresh()
        {
            yield return PointAway();
            yield return Wait(0.5f);
            Snapshot before = new Snapshot(Page);
            GameMainToolbar toolbar = FindObjectOfType<GameMainToolbar>();
            for (int i = 0; i < 2; i++)
            {
                Stopwatch clock = Stopwatch.StartNew();
                toolbar.RefreshPanel();
                yield return Frames(3);
                if (i > 0) Note("The game fills its toolbar again in " + clock.ElapsedMilliseconds + " ms.");
            }
            string left = before.Differences(new Snapshot(Page));
            Check(left == "", "nothing changes when the game fills its toolbar again" + left);
            for (int i = MainTabs.childCount - 1; i >= 0; i--)
            {
                if (!HasIcons(i)) continue;
                yield return OpenPage(i);
                CheckPage(MainTabs.components[i].name + " filled again");
            }
        }

        /// <summary>The game made the page with results while the mod was on.</summary>
        private IEnumerator SearchWithout()
        {
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
            Page.Find<UITextField>("SearchTextField").text = "road";
            yield return Frames(3);
            UIPanel found = Page.Find<UIPanel>("SearchResultsPanel");
            UIScrollablePanel list = found.GetComponentInChildren<UIScrollablePanel>(), other = List;
            Check(Near(Place(found), Place(MainTabs.tabPages)) && found.backgroundSprite == Area.backgroundSprite, "without the mod a search is in the game's own place: " + Place(found));
            // The tabs are out of sight during a search, so only the places inside the pages are the same.
            bool same = ((Vector2)list.relativePosition - (Vector2)other.relativePosition).magnitude + (list.size - other.size).magnitude < 0.1f;
            Check(same && !list.wrapLayout && list.autoLayoutStart == other.autoLayoutStart && list.horizontalScrollbar.isVisible && list.verticalScrollbar == null, "and has one row with the game's arrows: " + Place(list));
            yield return Shoot("9 search without the mod");
            yield return Click(Page.Find<UIButton>("SearchButton"));
            yield return Wait(0.6f);
        }
    }
}
