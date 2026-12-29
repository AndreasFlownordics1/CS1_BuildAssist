using System;

namespace CS1BuildAssist
{
    /// <summary>What decides where a road belongs in the toolbar.</summary>
    public class RoadFacts
    {
        public string Name = "";
        /// <summary>The tab the game itself would use.</summary>
        public string Category = "";
        public int Priority;
        /// <summary>RoadSort.Game, which is also its expansions, RoadSort.CreatorPack or RoadSort.Workshop.</summary>
        public int Source;
        public float HalfWidth;
        /// <summary>Lanes for cars and buses in each direction. Bikes and trams do not count.</summary>
        public int Forward, Backward;
        public bool Highway, Unpaved, Industry, Pedestrian, Bike, Bus, Tram, Trolleybus, Monorail;

        public int Lanes { get { return Forward + Backward; } }
        public bool OneWay { get { return Forward == 0 || Backward == 0; } }
        public bool Uneven { get { return !OneWay && Forward != Backward; } }
        /// <summary>Width in squares of the zoning grid, 8 meters each.</summary>
        public int Cells { get { return Math.Max(1, (int)(HalfWidth / 4f + 0.5f)); } }
        public bool Transit { get { return Bus || Tram || Trolleybus || Monorail; } }
        /// <summary>True when only the width decides the tab.</summary>
        public bool Plain { get { return !(Highway || Industry || Pedestrian || Bike || Transit); } }

        /// <summary>Counts one lane. All numbers are the game's own flags.</summary>
        public void AddLane(int type, int vehicles, int categories, int direction)
        {
            const int ordinary = 1, transport = 32, car = 1, bicycle = 32, tram = 64, monorail = 2048, trolleybus = 65536, passengerCar = 2, bus = 8, forward = 1, backward = 2;
            if ((type & (ordinary | transport)) == 0) return;
            Bike |= (vehicles & bicycle) != 0;
            Tram |= (vehicles & tram) != 0;
            Monorail |= (vehicles & monorail) != 0;
            Trolleybus |= (vehicles & trolleybus) != 0;
            if ((vehicles & car) == 0) return;
            if ((direction & forward) != 0) Forward++;
            if ((direction & backward) != 0) Backward++;
            Bus |= (type & transport) != 0 || ((categories & bus) != 0 && (categories & passengerCar) == 0);
        }
    }

    /// <summary>The tabs in the road menu and the order of the roads in them.</summary>
    /// <remarks>The idea to sort roads by what they carry comes from Better Road Toolbar by WildQuoll.</remarks>
    public static class RoadSort
    {
        /// <summary>Where a road comes from.</summary>
        public const int Game = 0, CreatorPack = 1, Workshop = 2;

        // The game's own names, where it has one. The player's shortcuts, the game's filters and its adviser look for them.
        public const string Small = "RoadsSmall", Medium = "RoadsMedium", Large = "RoadsLarge", Highway = "RoadsHighway";
        public const string Pedestrian = "BeautificationPedestrianZoneEssentials", Bike = "RoadsBike", Bus = "RoadsBus", Tram = "RoadsTram";
        public const string Trolleybus = "RoadsTrolleybus", Monorail = "RoadsMonorail", Industry = "RoadsIndustry";
        public const string Intersections = "RoadsIntersection", Maintenance = "RoadsMaintenance", Tolls = "RoadsRoadTolls", Races = "RoadsRacesAndParades";

        /// <summary>Tabs that sort roads, in order.</summary>
        public static readonly string[] Sorted = { Small, Medium, Large, Highway, Pedestrian, Bike, Bus, Tram, Trolleybus, Monorail, Industry };
        /// <summary>Tabs that are as in the game, in order. Any others come after these.</summary>
        public static readonly string[] Kept = { Intersections, Maintenance, Tolls, Races };

        /// <summary>True for a tab that keeps what the game has in it. Everything else is sorted.</summary>
        public static bool Keeps(string category) { return Array.IndexOf(Kept, category) >= 0; }

        /// <summary>Buildings in the road menu are ready-made intersections, unless the game has a tab of its own for them.</summary>
        public static string TabOfBuilding(string category) { return Keeps(category) ? category : Intersections; }

        public static bool Belongs(RoadFacts r, string tab)
        {
            if (Keeps(r.Category)) return r.Category == tab;
            // Some pedestrian streets have buses or trams, but all of them are in one place.
            if (r.Pedestrian) return tab == Pedestrian;
            switch (tab)
            {
                case Small: return r.Plain && r.Cells <= 2;
                case Medium: return r.Plain && (r.Cells == 3 || r.Cells == 4) && r.Lanes <= 4;
                case Large: return r.Plain && (r.Cells > 4 || (r.Cells > 2 && r.Lanes > 4));
                case Highway: return r.Highway;
                case Bike: return r.Bike;
                case Bus: return r.Bus;
                case Tram: return r.Tram;
                case Trolleybus: return r.Trolleybus;
                case Monorail: return r.Monorail;
                case Industry: return r.Industry;
                default: return false;
            }
        }

        /// <summary>The usual roads first, so the first one in a tab is a good one to start with.</summary>
        public static int Compare(RoadFacts a, RoadFacts b)
        {
            int c = a.Source.CompareTo(b.Source);
            if (c == 0) c = a.Highway.CompareTo(b.Highway);
            if (c == 0) c = a.Pedestrian.CompareTo(b.Pedestrian);
            if (c == 0 && a.Pedestrian)
            {
                // There are many of these, and most differ only in decoration. The game's own order keeps each design together.
                c = a.Transit.CompareTo(b.Transit);
                if (c == 0) c = a.Cells.CompareTo(b.Cells);
            }
            // The game's own order of the highways is good.
            else if (c == 0 && !a.Highway)
            {
                c = a.Unpaved.CompareTo(b.Unpaved);
                if (c == 0) c = a.Cells.CompareTo(b.Cells);
                if (c == 0) c = a.OneWay.CompareTo(b.OneWay);
                if (c == 0) c = a.Uneven.CompareTo(b.Uneven);
                // The game's numbers put its ordinary roads first. The numbers of roads from the Workshop say nothing.
                if (c == 0 && a.Source == Workshop) c = a.Lanes.CompareTo(b.Lanes);
            }
            if (c == 0) c = a.Priority.CompareTo(b.Priority);
            return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
        }

        /// <summary>Where a tab goes in the strip.</summary>
        public static int Place(string tab)
        {
            int i = Array.IndexOf(Sorted, tab);
            if (i >= 0) return i;
            i = Array.IndexOf(Kept, tab);
            return Sorted.Length + (i >= 0 ? i : Kept.Length);
        }
    }
}
