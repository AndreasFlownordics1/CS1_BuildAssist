using System;
using System.IO;
using System.Xml;

namespace CS1BuildAssist
{
    /// <summary>The kinds of problems a building can have, as the game counts them. The player can hide the icon of each.</summary>
    public static class Problems
    {
        /// <summary>The game keeps them in two numbers with a bit for each kind.</summary>
        public const int First = 62, Second = 15, Count = First + Second;
        public const long AllFirst = (1L << First) - 1, AllSecond = (1L << Second) - 1;

        public static bool Has(long first, long second, int kind) { return kind < First ? (first >> kind & 1) != 0 : (second >> (kind - First) & 1) != 0; }
    }

    /// <summary>Three answers to whether something is shown on the map.</summary>
    public static class Show
    {
        /// <summary>The game shows it with the tools that need it.</summary>
        public const int Auto = 0;
        public const int Always = 1, Never = 2;
    }

    /// <summary>Takes over what the player has chosen in Toggle It!, so the city looks the same when that mod is turned off.</summary>
    public static class ToggleItFile
    {
        /// <summary>In the game's own folder.</summary>
        public const string Name = "ToggleItConfig.xml";

        /// <summary>False when there is no file.</summary>
        public static bool Copy(string path, Settings s)
        {
            if (!File.Exists(path)) return false;
            XmlDocument file = new XmlDocument();
            file.Load(path);
            foreach (XmlNode t in file.GetElementsByTagName("Toggle"))
            {
                int id;
                if (!int.TryParse(Value(t, "Id"), out id)) continue;
                // A switch that is not in use there leaves everything to the game.
                bool used = Is(t, "Enabled"), on = Is(t, "On"), shown = !used || on;
                int choice = !used ? Show.Auto : on ? Show.Always : Show.Never;
                switch (id)
                {
                    case 0: s.InfoViews = shown; break;
                    case 1: s.ProblemIcons = shown; break;
                    case 2: s.RoadNames = shown; break;
                    case 3: s.Buildings = shown; break;
                    case 4: s.Borders = shown; break;
                    case 5: s.Contours = choice; break;
                    case 6: s.Zones = choice; break;
                    case 7: s.ZoneGrid = shown; break;
                    case 8: s.ZoneColors = shown; break;
                    case 9: s.Districts = choice; break;
                    case 10: s.DistrictNames = shown; break;
                    case 11: s.DistrictIcons = shown; break;
                    case 12: s.ToolColors = shown; break;
                    case 13: s.ToolText = shown; break;
                    case 14: s.ToolLengths = shown; break;
                    case 15: s.DarkInfoViews = used && on; break;
                }
            }
            return true;
        }

        private static string Value(XmlNode t, string name) { XmlNode n = t.SelectSingleNode(name); return n == null ? "" : n.InnerText.Trim(); }
        private static bool Is(XmlNode t, string name) { return string.Equals(Value(t, name), "true", StringComparison.OrdinalIgnoreCase); }
    }
}
