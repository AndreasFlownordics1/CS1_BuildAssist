using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.PlatformServices;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using CS1BuildAssist;
using UnityEngine;

namespace Bench
{
    /// <summary>
    /// The real mod of another player on the larger toolbar. It makes its page long after this mod has started, puts its icons in their
    /// places itself, and only learns how large the toolbar is when that changes while its page is open.
    /// </summary>
    public abstract class GuestTest : BenchTest
    {
        /// <summary>The other mod's page among the pages in the toolbar.</summary>
        private int _own = -1;

        /// <summary>Its number in the Workshop.</summary>
        protected abstract ulong Number { get; }
        /// <summary>The name of its button in the main toolbar.</summary>
        protected abstract string Button { get; }
        /// <summary>What it does when the game says that a city is loaded.</summary>
        protected abstract void Begin();
        /// <summary>The area behind the icons.</summary>
        protected abstract UIComponent Around { get; }
        protected abstract UIScrollablePanel Guest { get; }
        /// <summary>False when it has no scrollbar for more rows.</summary>
        protected abstract bool HasScrollbar { get; }
        /// <summary>Chooses one of the kinds of things that the other mod can show, from 0. The first shows what is there from the start.</summary>
        protected abstract void Choose(int kind);
        protected abstract int Kinds { get; }
        /// <summary>A kind with nothing in it.</summary>
        protected abstract int None { get; }

        protected override IEnumerator Play()
        {
            FilterRows.AfterFill();
            // What the player chose the last time.
            new CS1BuildAssist.Settings { Rows = 3, Columns = 12, Size = 90, Background = 0 }.Save(Controller.FilePath);
            yield return StartMod();
            Install();
            Begin();
            yield return Frames(3);
            for (int i = 0; i < MainTabs.childCount; i++) if (MainTabs.components[i].name == Button) _own = i;
            if (_own < 0) throw new Exception("The other mod did not start.");
            yield return OpenPage(_own);
            CheckGuest("opened for the first time");
            yield return Shoot("1 opened for the first time");
            CheckCost("with the other mod's page open");
            yield return Sizes();
            yield return Choices();
            yield return Nothing();
            yield return Fold();
            yield return Scroll();
            yield return Resize();
            yield return Off();
            yield return Stop();
        }

        /// <summary>The other mod finds its own texts and pictures by asking the game where it is.</summary>
        private void Install()
        {
            string folder = Path.GetFullPath(Path.Combine(Setup[1], "../../workshop/content/255710/" + Number));
            PluginManager.PluginInfo mod = new PluginManager.PluginInfo(folder, false, new PublishedFileId(Number));
            foreach (string file in Directory.GetFiles(folder, "*.dll")) mod.AddAssembly(Assembly.Load(Path.GetFileNameWithoutExtension(file)));
            ((Dictionary<string, PluginManager.PluginInfo>)typeof(PluginManager).GetField("m_Plugins", Hidden).GetValue(PluginManager.instance))[folder] = mod;
        }

        /// <summary>One of the game's own pages is open instead.</summary>
        private IEnumerator Close() { return OpenPage(0); }

        private IEnumerator Sizes()
        {
            int[][] some = { new int[] { 2, 12, 90 }, new int[] { 4, 9, 100 }, new int[] { 1, 12, 100 }, new int[] { 3, 7, 100 }, new int[] { 4, 16, 60 }, new int[] { 2, 10, 75 }, new int[] { 3, 12, 90 } };
            for (int closed = 0; closed <= 1; closed++)
            {
                foreach (int[] one in some)
                {
                    if (closed == 1) yield return Close();
                    yield return Change(delegate(CS1BuildAssist.Settings s) { s.Rows = one[0]; s.Columns = one[1]; s.Size = one[2]; });
                    if (closed == 1) yield return OpenPage(_own);
                    string name = one[0] + " rows of " + one[1] + " at " + one[2] + "%";
                    CheckGuest(name + (closed == 1 ? ", chosen while the page was closed" : ""));
                    if (closed == 0 && one[1] < 10) yield return Shoot("2 " + one[0] + " by " + one[1] + " at " + one[2]);
                }
            }
        }

        /// <summary>The other mod can have something else above the icons for each kind of thing.</summary>
        private IEnumerator Choices()
        {
            foreach (int columns in new int[] { 7, 8, 9, 12 })
            {
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.Columns = columns; s.Size = 100; });
                string bad = "";
                for (int i = Kinds - 1; i >= 0; i--)
                {
                    Choose(i);
                    yield return Frames(2);
                    if (Covered() != "") bad += ", for number " + i + Covered();
                }
                Check(bad == "", "our buttons are clear of everything on the other mod's page with " + columns + " columns" + bad);
            }
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Columns = 12; s.Size = 90; });
            CheckGuest("everything has been shown");
        }

        /// <summary>The toolbar gets another size while the other mod has nothing to show, such as after a search.</summary>
        private IEnumerator Nothing()
        {
            for (int closed = 0; closed <= 1; closed++)
            {
                Choose(None);
                yield return Frames(2);
                if (Shown(Guest).Count > 0) throw new Exception("The list should be empty.");
                if (closed == 1) yield return Close();
                yield return Shortcut(KeyCode.T);
                if (closed == 1) yield return OpenPage(_own);
                yield return Shortcut(KeyCode.T);
                Choose(0);
                yield return Frames(2);
                CheckGuest("folded with nothing to show" + (closed == 1 ? " and the page closed" : ""));
            }
        }

        private IEnumerator Fold()
        {
            UIComponent third = Shown(Guest)[2];
            yield return Click(third);
            for (int closed = 0; closed <= 1; closed++)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (closed == 1) yield return Close();
                    yield return Shortcut(KeyCode.T);
                    if (closed == 1) yield return OpenPage(_own);
                    CheckGuest((i == 0 ? "folded" : "unfolded") + (closed == 1 ? " while the page was closed" : " with an icon chosen"));
                    if (i == 0) yield return Shoot("3 folded" + (closed == 1 ? " while closed" : ""));
                }
            }
        }

        private IEnumerator Scroll()
        {
            string first = Shown(Guest)[0].name;
            yield return Point(Shown(Guest)[0]);
            yield return Wheel(-1);
            CheckGuest("scrolled one row");
            Check(Shown(Guest)[0].name != first, "the wheel scrolls");
            yield return Wheel(1);
            Check(Shown(Guest)[0].name == first, "and back again");
        }

        private IEnumerator Resize()
        {
            int wide = Stage.Camera.pixelWidth, tall = Stage.Camera.pixelHeight;
            Aim(Stage.Camera, 1024, 768);
            yield return Frames(4);
            CheckGuest("a small screen");
            yield return Shoot("4 small screen");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Size = 120; });
            CheckGuest("a small screen with no room beside the toolbar");
            yield return Change(delegate(CS1BuildAssist.Settings s) { s.Size = 90; });
            yield return Close();
            Aim(Stage.Camera, wide, tall);
            yield return Frames(4);
            yield return OpenPage(_own);
            CheckGuest("the first screen again, while the page was closed");
        }

        /// <summary>The other mod also has to find its way back to the game's own toolbar.</summary>
        private IEnumerator Off()
        {
            for (int closed = 0; closed <= 1; closed++)
            {
                string how = closed == 1 ? " while the page was closed" : "";
                if (closed == 1) yield return Close();
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnToolbar = false; });
                if (closed == 1) yield return OpenPage(_own);
                CheckGuest("turned off" + how);
                yield return Shoot("5 turned off" + how);
                yield return Close();
                yield return OpenPage(_own);
                CheckGuest("turned off" + how + ", opened again");
                if (closed == 1) yield return Close();
                yield return Change(delegate(CS1BuildAssist.Settings s) { s.OwnToolbar = true; });
                if (closed == 1) yield return OpenPage(_own);
                CheckGuest("turned on again" + how);
            }
            for (int i = 0; i < MainTabs.childCount; i++)
            {
                if (i == _own || !HasIcons(i)) continue;
                yield return OpenPage(i);
                CheckPage(MainTabs.components[i].name + " beside the other mod");
            }
        }

        private IEnumerator Stop()
        {
            yield return StopMod();
            yield return OpenPage(_own);
            CheckGuest("the mod is stopped while the page was closed");
            yield return Shoot("6 stopped");
            string left = "";
            foreach (Transform t in Stage.View.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("CS1") && t.name != "RoadsOptionPanel(CS1BuildAssist.SortedRoadsPage)") left += " " + t.name;
            Check(left == "", "nothing of the mod is left behind" + left);
            yield return StartMod();
            CheckGuest("started when the page was open");
            yield return StopMod();
            CheckGuest("stopped when the page was open");
        }

        /// <summary>Without the ones that wait for more things to show.</summary>
        private static List<UIComponent> Shown(UIScrollablePanel list)
        {
            List<UIComponent> icons = Icons(list);
            icons.RemoveAll(delegate(UIComponent c) { return !c.enabled; });
            return icons;
        }

        /// <summary>Judges the page as a player would: as many icons as there is room for, whole, in even rows, and nothing in the way.</summary>
        private void CheckGuest(string when)
        {
            bool on = Mod != null && Now.OwnToolbar;
            int rows = on && !Mod.Folded ? Now.Rows : 1;
            float size = on ? Now.Size / 100f : 1f;
            UIComponent around = Around;
            UIScrollablePanel list = Guest;
            Rect area = Place(around), seen = Place(list), bar = Place(UIView.Find("TSBar")), close = Place(UIView.Find("TSCloseButton"));
            float scale = area.height / around.height, right = area.xMin;
            int columns = Mathf.Clamp(Mathf.FloorToInt((close.xMin - area.xMin) / scale / 109f - 97f / 109f), 7, on ? Now.Columns : 7);
            string bad = "";
            if (scale > size + 0.001f || (scale < size - 0.001f && area.xMax < close.xMin - 1f)) bad += ", the size is " + scale;
            if (Mathf.Abs(area.yMax - bar.yMin) > 2.5f || Mathf.Abs(area.height - (5 + 104 * rows) * scale) > 1f) bad += ", the area is " + area;
            if (area.xMax > close.xMin + 0.1f || area.yMin < 0) bad += ", it is in the way of the close button: " + area.xMax + " and " + close.xMin;

            int whole = 0, cut = 0;
            List<float> tops = new List<float>(), sides = new List<float>();
            foreach (UIComponent c in Shown(list))
            {
                Rect r = Place(c);
                if (Mathf.Abs(r.width - 109 * scale) > 0.5f || Mathf.Abs(r.height - 100 * scale) > 0.5f) bad += ", an icon is " + r.width + " by " + r.height;
                if (Inside(r, seen) && Inside(r, area)) whole++; else cut++;
                right = Mathf.Max(right, r.xMax);
                if (!tops.Exists(delegate(float t) { return Mathf.Abs(t - r.yMin) < 0.5f; })) tops.Add(r.yMin);
                if (!sides.Exists(delegate(float t) { return Mathf.Abs(t - r.xMin) < 0.5f; })) sides.Add(r.xMin);
            }
            if (sides.Count != columns) bad += ", " + sides.Count + " in a row instead of " + columns;
            if (tops.Count != rows) bad += ", " + tops.Count + " rows instead of " + rows;
            if (whole != rows * columns || cut > 0) bad += ", " + whole + " whole icons instead of " + rows * columns + " and " + cut + " cut";

            // The game's arrows for one row, and the other mod's own scrollbar for more.
            int bars = 0, arrows = 0;
            float level = float.NaN;
            foreach (UIScrollbar b in All<UIScrollbar>(list.parent))
            {
                Rect r = Place(b);
                if (b.parent != list.parent) continue;
                bars++;
                if (r.xMin < right - 0.5f || !Inside(r, area)) bad += ", the scrollbar is at " + r + " in " + area;
            }
            if (bars != (rows > 1 && HasScrollbar ? 1 : 0)) bad += ", " + bars + " scrollbars";
            foreach (UIComponent c in list.parent.components)
            {
                UIButton b = c as UIButton;
                if (b == null || !b.isVisible || !(b.normalFgSprite + b.normalBgSprite).StartsWith("Arrow")) continue;
                arrows++;
                Rect r = Place(b);
                if (r.xMin < right - 0.5f && r.xMax > Place(Shown(list)[0]).xMin + 0.5f || r.xMin < area.xMin || r.xMax > area.xMax) bad += ", an arrow is at " + r;
                if (Mathf.Abs(level - r.yMin) > 0.5f) bad += ", one arrow is higher than the other";
                level = r.yMin;
            }
            if (arrows != (rows > 1 ? 0 : 2)) bad += ", " + arrows + " arrows";

            // A row across the page ends where the toolbar ends.
            foreach (UIComponent c in list.parent.GetComponentsInChildren<UIComponent>())
            {
                Rect r = Place(c);
                if (c.isVisible && c.width > 800 && Mathf.Abs(r.xMin - area.xMin) < 1f && Mathf.Abs(r.xMax - area.xMax) > 1f) bad += ", a row ends at " + r.xMax + " and the area at " + area.xMax;
            }

            string behind = around is UIPanel ? ((UIPanel)around).backgroundSprite : ((UITabContainer)around).backgroundSprite;
            if (behind != (on && Now.Background < 100 ? "" : "SubcategoriesPanel")) bad += ", the background is " + behind;

            // Our buttons stand in the end of the toolbar, or after what the other mod has there, which is made for the game's width.
            UIComponent open = UIView.Find("CS1_BuildAssist_Open");
            float last = area.xMin + (Mathf.Max(around.width, 859 + 3 * 32 + 5) - 5) * scale;
            bool shown = open != null && open.isVisible;
            if (shown != (on && last <= close.xMin)) bad += ", our buttons are " + (shown ? "there" : "not there") + " and would end at " + last + ", and the close button is at " + close.xMin;
            else if (shown && Mathf.Abs(Place(open).xMax - last) > 0.5f) bad += ", our buttons end at " + Place(open).xMax + " instead of " + last;
            Check(bad == "", when + bad + Covered());
        }

        /// <summary>What the player can click on the other mod's page must not lie under our buttons.</summary>
        private string Covered()
        {
            string bad = "";
            foreach (string name in new string[] { "CS1_BuildAssist_Ruler", "CS1_BuildAssist_Fold", "CS1_BuildAssist_Open" })
            {
                UIComponent ours = UIView.Find(name);
                if (ours == null || !ours.isVisible) continue;
                foreach (UIComponent c in Page.GetComponentsInChildren<UIComponent>())
                    if (c.isVisible && (c is UIButton || c is UICheckBox || c is UIDropDown || c is UITextField) && Place(c).Overlaps(Place(ours))) bad += ", " + name.Substring(16) + " lies on " + c.GetType().Name + " at " + Place(c);
            }
            return bad;
        }

        private static bool Inside(Rect r, Rect all) { return r.xMin > all.xMin - 0.5f && r.xMax < all.xMax + 0.5f && r.yMin > all.yMin - 0.5f && r.yMax < all.yMax + 0.5f; }
    }
}
