using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CS1BuildAssist;

/// <summary>Checks the parts that need no game. Takes roads.txt, the real roads from the game's files, as its argument.</summary>
static class Tests
{
    static int checks, failed;

    static void Check(bool ok, string what)
    {
        checks++;
        if (ok) return;
        failed++;
        Console.WriteLine("FAILED  " + what);
    }

    static void Same(object a, object b, string what) { Check(Equals(a, b), what + ": " + a + " instead of " + b); }

    static int Main(string[] a)
    {
        Sizes();
        SnapChoices();
        Files();
        Kinds();
        Copied();
        Lanes();
        RealRoads(a[0]);
        Angles();
        Curves();
        Writing();
        Console.WriteLine(failed == 0 ? checks + " checks passed" : failed + " of " + checks + " checks failed");
        return failed == 0 ? 0 : 1;
    }

    static void Sizes()
    {
        Same(Layout.Game.Width, 859f, "width of the game's toolbar");
        Same(Layout.Game.Height, 109f, "height of the game's toolbar");
        Layout two = new Layout(2, 10, 1f);
        Same(two.Width, 1187f, "width of 2 by 10");
        Same(two.Height, 213f, "height of 2 by 10");
        // The game starts a new row at an icon that reaches the edge.
        for (int columns = Layout.GameColumns; columns <= Layout.MostColumns; columns++)
        {
            float wide = new Layout(2, columns, 1f).IconsWidth;
            Check(Layout.ItemWidth * columns < wide && Layout.ItemWidth * (columns + 1) >= wide, columns + " icons in a row");
        }
        // From the close button in the game's own interface, at 1920 by 1080 and at 3840 by 1933.
        Same(Layout.ColumnsThatFit(1274.5f, 1f), 10, "columns in full HD");
        Same(Layout.ColumnsThatFit(1423f, 1f), 12, "columns on a wider screen");
        Same(Layout.ColumnsThatFit(1274.5f, 0.6f), Layout.MostColumns, "columns when everything is small");
        Same(Layout.ColumnsThatFit(100f, 1f), Layout.GameColumns, "columns on a tiny screen");
        foreach (float room in new float[] { 700f, 957f, 1274.5f, 1423f, 2400f })
            for (int size = Layout.SmallestSize; size <= Layout.LargestSize; size += Layout.SizeStep)
                for (int columns = Layout.GameColumns; columns <= Layout.MostColumns; columns++)
                    for (int rows = 1; rows <= Layout.MostRows; rows++)
                    {
                        Layout l = new Layout(rows, columns, size / 100f).Within(room);
                        if (l.Width * l.Scale > room + 0.01f || l.Rows != rows || l.Columns > columns || l.Columns < Layout.GameColumns) { Check(false, "room " + room + ", size " + size + ", columns " + columns + ", rows " + rows); return; }
                    }
        checks++;
        Same(Layout.TabWidth(1077f, 15, 2f), 58f, "15 tabs in a wide toolbar");
        Same(Layout.TabWidth(749f, 15, 2f), 47f, "15 tabs in the game's width");
        for (int tabs = 1; tabs < 33; tabs++) Check((Layout.TabWidth(749f, tabs, 2f) + 2f) * tabs <= 749.01f, tabs + " tabs do not fit");
        Same(Layout.TabWidth(749f, 0, 2f), 58f, "no tabs");
    }

    static void Near(double a, double b, double within, string what) { Check(Math.Abs(a - b) <= within, what + ": " + a.ToString("R", CultureInfo.InvariantCulture) + " instead of " + b); }

    static void Angles()
    {
        Near(Geometry.Turn(0, 1, 1, 0), 90, 1e-5, "from north to east");
        Near(Geometry.Turn(0, 1, -1, 0), -90, 1e-5, "from north to west");
        Near(Geometry.Angle(0, 1, 0, -1), 180, 1e-5, "there and back");
        Near(Geometry.Angle(0.6f, 0.8f, 0.6f, 0.8f), 0, 1e-5, "the same way");
        Near(Geometry.Compass(0, 5), 0, 1e-5, "north");
        Near(Geometry.Compass(3, 0), 90, 1e-5, "east");
        Near(Geometry.Compass(0, -2), 180, 1e-5, "south");
        Near(Geometry.Compass(-7, 0), 270, 1e-5, "west");
        // Turning and measuring are each other's opposite, all the way round.
        for (int start = 0; start < 360; start += 17)
            for (int turn = -180; turn <= 180; turn += 5)
            {
                float x = 0, z = 1, tx, tz;
                Geometry.Rotate(ref x, ref z, start);
                Near(Geometry.Compass(x, z), start, 1e-3, "turned from north");
                tx = x; tz = z;
                Geometry.Rotate(ref tx, ref tz, turn);
                Near(Math.Abs(Geometry.Turn(x, z, tx, tz)), Math.Abs(turn), 1e-3, "turned from " + start + " by " + turn);
                if (Math.Abs(turn) < 180) Near(Geometry.Turn(x, z, tx, tz), turn, 1e-3, "and to the right side");
                Near(Math.Sqrt(tx * tx + tz * tz), 1, 1e-6, "the length stays");
            }
        Near(Geometry.Nearest(87.4f, 5), 85, 1e-5, "to steps of 5");
        Near(Geometry.Nearest(-88f, 5), -90, 1e-5, "to steps of 5 on the left");
        Near(Geometry.Nearest(7.6f, 15), 15, 1e-5, "to steps of 15");
        Near(Geometry.Slope(100, -5), -5, 1e-5, "slope");
        Same(Geometry.Slope(0, 5), 0f, "slope of nothing");
    }

    /// <summary>A quarter of a circle, and the curves the game makes of legs with the same length.</summary>
    static void Curves()
    {
        const double k = 0.5522848;
        Near(Geometry.CurveLength(0, 0, 0, (float)(100 * k), (float)(100 - 100 * k), 100, 100, 100), Math.PI * 50, 0.1, "a quarter of a circle");
        Near(Geometry.CurveLength(0, 0, 10, 0, 20, 0, 30, 0), 30, 1e-3, "a straight line");
        foreach (int turn in new int[] { 20, 45, 60, 90, 120 })
        {
            float radius = Geometry.Radius(80, 80, turn), x = 0, z = 1;
            // From the end of one leg, the middle of the circle is as far away as from the end of the other.
            Geometry.Rotate(ref x, ref z, turn);
            double ex = x * 80, ez = 80 + z * 80;
            Near(Math.Sqrt((ex - radius) * (ex - radius) + ez * ez), radius, 1e-3, "the circle for a turn of " + turn);
        }
        Near(Geometry.Radius(80, 80, 90), 80, 1e-4, "a right angle has the radius of its legs");
        Near(Geometry.Radius(200, 80, 90), 80, 1e-4, "the shorter leg decides");
    }

    static string Written(Unit unit, float value, bool feet) { return Numbers.Write(unit, Numbers.Round(unit, value, feet), feet); }

    static void Writing()
    {
        Same(Written(Unit.Length, 96, false), "96 m", "a whole length");
        Same(Written(Unit.Length, 12.44f, false), "12.4 m", "a short length");
        Same(Written(Unit.Length, 99.96f, false), "100 m", "just below 100");
        Same(Written(Unit.Length, 312.6f, false), "313 m", "a long length");
        Same(Written(Unit.Length, 96, true), "315 ft", "feet");
        Same(Written(Unit.Cells, 96, false), "12 cells", "cells");
        Same(Written(Unit.Cells, 100, false), "12.5 cells", "half a cell");
        Same(Written(Unit.Cells, 8.1f, false), "1 cell", "one cell");
        Same(Written(Unit.Height, 12, false), "12 m", "a bridge");
        Same(Written(Unit.Height, -12, false), "\u221212 m", "a tunnel");
        Same(Written(Unit.Rise, 3.25f, false), "+3.2 m", "up");
        Same(Written(Unit.Rise, -0.04f, false), "0 m", "no minus in front of nothing");
        Same(Written(Unit.Rise, -150.4f, true), "\u2212493 ft", "down in feet");
        Same(Written(Unit.Slope, 4.21f, false), "+4.2%", "a slope up");
        Same(Written(Unit.Slope, -10, false), "\u221210%", "a slope down");
        Same(Written(Unit.Angle, 89.96f, false), "90\u00b0", "a right angle");
        Same(Written(Unit.Angle, 87.54f, false), "87.5\u00b0", "an angle");
        Same(Written(Unit.Compass, 128.4f, false), "128\u00b0 SE", "a direction");
        Same(Written(Unit.Compass, 359.7f, false), "0\u00b0 N", "all the way round");
        Same(Written(Unit.Compass, 337.4f, false), "337\u00b0 NW", "the last eighth");
        Same(Written(Unit.Compass, 337.6f, false), "338\u00b0 N", "back at north");
        // What is shown changes only with the number behind it.
        Same(Numbers.Round(Unit.Length, 250.4f, false), Numbers.Round(Unit.Length, 249.6f, false), "the same whole metre");
        CultureInfo was = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("da-DK");
        Same(Written(Unit.Angle, 87.5f, false), "87.5\u00b0", "the same in every country");
        System.Threading.Thread.CurrentThread.CurrentCulture = was;
    }

    static void SnapChoices()
    {
        Settings s = new Settings();
        Same(s.Snap(Kind.Road), 15, "snapping for roads");
        Same(s.Snap(Kind.Path), 5, "snapping for paths");
        Same(s.Snap(Kind.Fence), 1, "snapping for fences");
        Same(s.Snap(Kind.Other), 15, "snapping for the rest");
        for (int k = 0; k < Snaps.Kinds; k++)
        {
            s = new Settings();
            s.SetSnap((Kind)k, 10);
            for (int other = 0; other < Snaps.Kinds; other++) Same(s.Snap((Kind)other), other == k ? 10 : Snaps.Normal((Kind)other), "snapping of " + (Kind)other + " after " + (Kind)k);
            s.SetSnap((Kind)k, 255);
            Same(s.Snap((Kind)k), Snaps.All, "unknown snapping is dropped");
        }
        int all = 0;
        foreach (int f in Snaps.Flags) all |= f;
        Same(all, Snaps.All, "all kinds of snapping can be chosen");
    }

    static void Files()
    {
        string folder = Path.Combine(Path.GetTempPath(), "CS1_BuildAssist_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string file = Path.Combine(folder, "settings.xml");
            List<string> log = new List<string>();
            Action<string> write = delegate(string m) { log.Add(m); };
            Check(Settings.Load(file, write).IsRecommended, "no file gives the recommended settings");
            Settings s = new Settings();
            s.OwnToolbar = false; s.Rows = 3; s.Columns = 9; s.Size = 85; s.Background = 40; s.ClearTooltips = false; s.RoadTabs = false; s.OwnSnapping = false;
            s.SetSnap(Kind.Fence, 0); s.OpenKey = "F9"; s.FoldKey = "H"; s.HasPosition = true; s.WindowX = 12.5f; s.WindowY = 700f;
            s.Save(file);
            s.Save(file);
            Settings t = Settings.Load(file, write);
            Check(!t.OwnToolbar && t.Rows == 3 && t.Columns == 9 && t.Size == 85 && t.Background == 40 && !t.ClearTooltips && !t.RoadTabs && !t.OwnSnapping, "choices are read back");
            Check(t.SnapFence == 0 && t.OpenKey == "F9" && t.FoldKey == "H" && t.HasPosition && t.WindowX == 12.5f && t.WindowY == 700f, "snapping, shortcuts and place are read back");
            Same(log.Count, 0, "messages while reading");
            Check(!t.IsRecommended, "changed settings are not the recommended ones");
            foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields())
            {
                if (f.IsStatic || f.IsLiteral || f.Name.EndsWith("Key") || f.Name == "Version" || f.Name == "HasPosition" || f.Name.StartsWith("Window")) continue;
                Settings one = new Settings();
                object v = f.GetValue(one);
                f.SetValue(one, v is bool ? !(bool)v : v is long ? 4L : (object)(f.Name == "AngleStep" ? 15 : f.Name.StartsWith("Snap") ? (int)v ^ 1 : f.Name == "Columns" || f.Name == "Rows" ? 4 + (int)v % 5 : f.Name == "Size" || f.Name == "TextSize" ? 90 : f.Name == "Background" ? 50 : 2));
                Check(!one.IsRecommended, f.Name + " is a part of what is recommended");
                one.Repair();
                one.Save(file + "2");
                Settings back = Settings.Load(file + "2", write);
                Check(Equals(f.GetValue(back), f.GetValue(one)) && !back.IsRecommended, f.Name + " is read back");
                back.Reset();
                Check(back.IsRecommended, f.Name + " is reset");
            }
            t.Reset();
            Check(t.IsRecommended && t.OpenKey == "F9" && t.FoldKey == "H" && t.HasPosition, "reset keeps the shortcuts and the place");

            // A crash while saving can leave only the new file.
            File.Move(file, file + ".new");
            Same(Settings.Load(file, write).Rows, 3, "a finished new file is used");

            File.WriteAllText(file, File.ReadAllText(file).Replace("<Rows>3<", "<Rows>99<").Replace("<Columns>9<", "<Columns>-4<").Replace("<Size>85<", "<Size>93<").Replace("<Background>40<", "<Background>1000<").Replace("<SnapRoad>15<", "<SnapRoad>-1<").Replace("<OpenKey>F9<", "<OpenKey><").Replace("<WindowX>12.5<", "<WindowX>NaN<"));
            t = Settings.Load(file, write);
            Check(t.Rows == Layout.MostRows && t.Columns == Layout.GameColumns && t.Size == 95 && t.Background == 100 && t.SnapRoad == Snaps.All, "numbers out of range are repaired");
            Check(t.OpenKey == Settings.DefaultOpenKey && !t.HasPosition && t.WindowX == 0f, "a missing shortcut and an impossible place are repaired");
            Same(log.Count, 0, "messages while repairing");

            File.WriteAllText(file, "<Settings><Rows>2");
            Check(Settings.Load(file, write).IsRecommended && File.Exists(file + ".bad") && log.Count == 1, "a damaged file is kept and replaced");
            Settings fresh = new Settings();
            fresh.Repair();
            Check(fresh.IsRecommended, "the recommended settings need no repair");
        }
        finally { Directory.Delete(folder, true); }
    }

    static void Kinds()
    {
        Settings s = new Settings();
        string wrong = "";
        for (int i = 0; i < Problems.Count; i++)
        {
            s.Hide(i, true);
            for (int k = 0; k < Problems.Count; k++) if (s.Hides(k) != (k <= i)) wrong += " " + i + "/" + k;
        }
        Check(wrong == "", "each kind of problem has its own place" + wrong);
        Check(s.HiddenProblems == Problems.AllFirst && s.HiddenProblems2 == Problems.AllSecond && Problems.AllFirst == 0x3FFFFFFFFFFFFFFF, "all kinds, and not the two marks for serious ones");
        for (int i = 0; i < Problems.Count; i += 2) s.Hide(i, false);
        for (int k = 0; k < Problems.Count; k++) if (s.Hides(k) != (k % 2 == 1)) wrong += " " + k;
        Check(wrong == "", "and shown again" + wrong);
        s.HiddenProblems = s.HiddenProblems2 = -1; s.Contours = 3; s.Zones = -1;
        s.Repair();
        Check(s.HiddenProblems == Problems.AllFirst && s.HiddenProblems2 == Problems.AllSecond && s.Contours == Show.Auto && s.Zones == Show.Auto, "impossible choices are repaired");
        foreach (string old in new[] { "M", "Alt+M", "" }) { s.RulerKey = old; s.Repair(); Check(s.RulerKey == "N", "M belongs to CS1_Select: " + old); }
        foreach (string key in new[] { "N", "J", "Alt+J", "None" }) { s.RulerKey = key; s.Repair(); Check(s.RulerKey == key, "the key for the ruler stays: " + key); }
        s.OpenKey = "Ctrl+Shift+N";
        s.Repair();
        Check(s.IconsKey == Settings.OtherIconsKey && s.OpenKey == "Ctrl+Shift+N", "one key cannot do two things");
        s.OpenKey = s.IconsKey = "None";
        s.Repair();
        Check(s.IconsKey == Settings.DefaultIconsKey, "a missing key: " + s.IconsKey);
    }

    static void Copied()
    {
        string file = Path.GetTempFileName();
        try
        {
            // Id, in use, on. As on a computer where the mod is used, and with some of the others.
            string[] all = { "0 1 0", "1 1 0", "2 1 1", "3 1 1", "4 1 0", "5 1 0", "6 0 0", "7 0 0", "8 1 0", "9 1 1", "10 0 1", "11 1 0", "12 1 1", "13 1 0", "14 1 1", "15 1 1" };
            string xml = "<ModConfig><Toggles>";
            foreach (string t in all) { string[] p = t.Split(' '); xml += "<Toggle><Id>" + p[0] + "</Id><Enabled>" + (p[1] == "1" ? "true" : "false") + "</Enabled><On>" + (p[2] == "1" ? "true" : "false") + "</On></Toggle>"; }
            File.WriteAllText(file, xml + "</Toggles></ModConfig>");
            Settings s = new Settings();
            Check(ToggleItFile.Copy(file, s), "the file from Toggle It! is found");
            Check(!s.InfoViews && !s.ProblemIcons && s.RoadNames && s.Buildings && !s.Borders && s.Contours == Show.Never, "the first six choices are copied");
            Check(s.Zones == Show.Auto && s.ZoneGrid && !s.ZoneColors && s.Districts == Show.Always && s.DistrictNames && !s.DistrictIcons, "what is not in use there is left to the game");
            Check(s.ToolColors && !s.ToolText && s.ToolLengths && s.DarkInfoViews, "the last four too");
            Check(!ToggleItFile.Copy(file + ".none", s), "no file, nothing to copy");
        }
        finally { File.Delete(file); }
    }

    static RoadFacts Road(float halfWidth, string lanes)
    {
        RoadFacts r = new RoadFacts();
        r.HalfWidth = halfWidth;
        foreach (string lane in lanes.Split(';'))
        {
            string[] p = lane.Split(',');
            r.AddLane(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
        }
        return r;
    }

    static void Lanes()
    {
        RoadFacts r = Road(8f, "2,0,-1,3;4,1,-1,1;1,1,-1,1;1,1,-1,2");
        Check(r.Lanes == 2 && !r.OneWay && !r.Uneven && r.Plain && r.Cells == 2, "an ordinary road with parking");
        Check(Road(8f, "1,1,-1,1;1,1,-1,1").OneWay, "a one-way road");
        r = Road(12f, "1,1,-1,1;1,1,-1,1;1,1,-1,2");
        Check(r.Uneven && r.Lanes == 3 && r.Cells == 3, "a road with two lanes one way and one the other");
        Check(Road(8f, "1,32,-1,1;1,1,-1,1;1,1,-1,2").Bike, "a bike lane");
        Check(Road(8f, "32,1,-1,1;1,1,-1,2").Bus && Road(8f, "1,1,8,1").Bus && !Road(8f, "1,1,-1,1").Bus, "a bus lane");
        Check(Road(8f, "1,65,-1,1").Tram && Road(8f, "1,65537,24,1").Trolleybus && Road(8f, "1,2048,-1,1").Monorail, "tram, trolleybus and monorail");
    }

    static void RealRoads(string file)
    {
        List<RoadFacts> roads = new List<RoadFacts>();
        Dictionary<string, int> buildings = new Dictionary<string, int>();
        foreach (string line in File.ReadAllLines(file))
        {
            string[] p = line.Split('\t');
            if (p[0] == "BuildingInfo")
            {
                string tab = RoadSort.TabOfBuilding(p[2]);
                int n;
                buildings.TryGetValue(tab, out n);
                buildings[tab] = n + 1;
                continue;
            }
            const int industry = 0x100, airport = 0x800;
            RoadFacts r = Road(float.Parse(p[5], CultureInfo.InvariantCulture), p[11]);
            r.Name = p[1]; r.Category = p[2]; r.Priority = int.Parse(p[3]); r.Source = int.Parse(p[4]);
            r.Highway = p[6] == "1" && p[7] == "0";
            r.Unpaved = p[8] == "0";
            r.Industry = (int.Parse(p[9]) & (industry | airport)) != 0;
            r.Pedestrian = r.Category == RoadSort.Pedestrian || p[10] == "PedestrianZoneRoadAI";
            roads.Add(r);
        }
        Check(roads.Count > 150, "the game has more roads than " + roads.Count);
        // Roads from the Workshop come last, those with few lanes first.
        RoadFacts narrow = Road(8f, "1,1,-1,1;1,1,-1,2"), wide = Road(8f, "1,1,-1,1;1,1,-1,1;1,1,-1,2;1,1,-1,2");
        narrow.Source = wide.Source = RoadSort.Workshop;
        narrow.Name = "B"; wide.Name = "A"; narrow.Priority = 9;
        Check(RoadSort.Compare(narrow, wide) < 0 && RoadSort.Compare(roads[0], narrow) < 0, "the order of roads from the Workshop");
        List<string> tabs = new List<string>(RoadSort.Sorted);
        tabs.AddRange(RoadSort.Kept);
        Dictionary<string, List<RoadFacts>> found = new Dictionary<string, List<RoadFacts>>();
        foreach (string tab in tabs)
        {
            string t = tab;
            List<RoadFacts> here = roads.FindAll(delegate(RoadFacts r) { return RoadSort.Belongs(r, t); });
            here.Sort(RoadSort.Compare);
            found[tab] = here;
            int things;
            buildings.TryGetValue(tab, out things);
            Console.WriteLine(tab.PadRight(38) + here.Count.ToString().PadLeft(4) + " roads " + (things > 0 ? things + " buildings " : "") + "  " + string.Join(", ", here.ConvertAll<string>(delegate(RoadFacts r) { return r.Name; }).ToArray()));
            Check(here.Count + things > 0, tab + " is empty");
            // Two rows of ten. Only the pedestrian streets and the two creator packs of intersections are more than that.
            Check(here.Count + things <= 20 || tab == RoadSort.Pedestrian || tab == RoadSort.Intersections, tab + " needs " + (here.Count + things) + " places");
        }
        foreach (RoadFacts r in roads)
        {
            List<string> on = tabs.FindAll(delegate(string t) { return RoadSort.Belongs(r, t); });
            Check(on.Count > 0, r.Name + " is on no tab");
            Check(on.Count == 1 || !(r.Plain || r.Pedestrian || RoadSort.Keeps(r.Category)), r.Name + " is on " + string.Join(", ", on.ToArray()));
        }
        // The same order no matter which two are compared first.
        foreach (RoadFacts x in roads)
            foreach (RoadFacts y in roads)
            {
                if (Math.Sign(RoadSort.Compare(x, y)) != -Math.Sign(RoadSort.Compare(y, x)) || (RoadSort.Compare(x, y) == 0) != ReferenceEquals(x, y)) { Check(false, x.Name + " against " + y.Name); return; }
                if (RoadSort.Compare(x, y) < 0) foreach (RoadFacts z in roads) if (RoadSort.Compare(y, z) < 0 && RoadSort.Compare(x, z) >= 0) { Check(false, x.Name + ", " + y.Name + ", " + z.Name); return; }
            }
        checks++;
        string[,] first = { { RoadSort.Small, "Basic Road" }, { RoadSort.Medium, "Medium Road" }, { RoadSort.Large, "Large Road" }, { RoadSort.Bike, "Basic Road Bicycle" }, { RoadSort.Tram, "Basic Road Tram" }, { RoadSort.Industry, "Industry Road Small 01" } };
        for (int i = 0; i < first.GetLength(0); i++) Same(found[first[i, 0]][0].Name, first[i, 1], "the first road in " + first[i, 0]);
        List<RoadFacts> walk = found[RoadSort.Pedestrian];
        for (int i = 0; i < walk.Count; i++) Check(walk[i].Transit == i >= 24 && (i >= 24 || walk[i].Cells == (i < 12 ? 2 : 4)), "place " + i + " among pedestrian streets is " + walk[i].Name);
        Check(RoadSort.Place(RoadSort.Small) == 0 && RoadSort.Place("Something new") > RoadSort.Place(RoadSort.Races), "the order of the tabs");
    }
}
