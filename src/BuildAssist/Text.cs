namespace CS1BuildAssist
{
    /// <summary>All text the player can read, in one place so it can be translated later.</summary>
    public static class Text
    {
        public const string Name = "CS1_BuildAssist";
        public const string Title = "Build Assist";
        public const string Description = "A larger toolbar, better tabs for roads, snapping that remembers what you build, lengths, slopes and angles while you build, a ruler, and switches for what you see on the map. Settings: Ctrl+Shift+B in a city.";

        // On the toolbar
        public const string Fold = "One row";
        public const string Unfold = "All rows";
        public const string Settings = "Build Assist settings";
        public const string PedestrianTab = "Pedestrian streets";
        public const string BikeTab = "Roads with bike lanes";
        public const string BusTab = "Roads with bus lanes";
        public const string TramTab = "Roads with tram tracks";
        public const string TrolleybusTab = "Roads with trolleybus wires";
        public const string MonorailTab = "Roads with monorail";
        public const string IndustryTab = "Industry and airport roads";

        // On the map
        public const string Slope = "Slope";
        public const string Rise = "Rise";
        public const string Radius = "Radius";
        public const string Direction = "Direction";
        public const string Height = "Height";
        public const string AboveSea = "Above sea";
        public const string StraightLine = "Straight line";
        public const string ClickToMeasure = "Click to measure";

        // The window
        public static readonly string[] Pages = { "Toolbar", "Snapping", "Measuring", "View", "Problems" };
        public const string CloseHelp = "Closes the window. Esc does the same.";
        public const string Toolbar = "Toolbar";
        public const string LargerToolbar = "Larger toolbar";
        public const string ToolbarHelp = "Turn off to get the game's own toolbar back. {0} still opens this window.";
        public const string ToolbarNoKeyHelp = "Turn off to get the game's own toolbar back. First choose a shortcut for this window in the game's options.";
        public const string Rows = "Rows";
        public const string RowsHelp = "How many rows of icons you see at once. The arrow on the toolbar folds it to one row and back.";
        public const string Columns = "Columns";
        public const string ColumnsHelp = "How many icons there are in a row. There is room for {0} on your screen at this size.";
        public const string Size = "Size";
        public const string SizeHelp = "The size of the whole toolbar. 100% is the game's own.";
        public const string Background = "Background";
        public const string BackgroundHelp = "How solid the background is. Lower it to see more of the city behind the icons.";
        public const string Tooltips = "Tooltips above the toolbar";
        public const string TooltipsHelp = "The large tooltips stay above the toolbar, so they never cover the icons.";
        public const string RoadTabs = "Road tabs";
        public const string RoadTabsLine = "Sorted by width and by what the roads carry";
        public const string RoadTabsHelp = "Highways, trams, bikes and other special roads get tabs of their own. Turn off for the game's tabs.";
        public const string Snapping = "Snapping";
        public const string RememberSnapping = "Remember snapping";
        public const string SnappingHelp = "Remembers snapping for each kind of thing you build. The game's snapping buttons change it too.";
        public static readonly string[] Snaps = { "Angle", "Length", "Grid", "Guides" };
        public static readonly string[] SnapsHelp =
        {
            "{0}: snap to even angles.",
            "{0}: snap to lengths of whole cells.",
            "{0}: snap to the zoning grid along roads.",
            "{0}: snap to the guide lines from roads nearby."
        };
        public static readonly string[] Kinds = { "Roads and tracks", "Paths", "Fences", "Everything else" };
        public const string AngleSteps = "Angle steps";
        public const string NoSteps = "Off";
        public const string StepsLine = "Hold {0} while you build to turn in whole steps";
        public const string StepsHelp = "For roads, tracks, paths and all else you draw, and for the ruler. Pick another key in the game's options.";
        public const string Measures = "Numbers while you build";
        public const string MeasuresLine = "Length, slope, height and angles as you draw";
        public const string MeasuresHelp = "For roads, tracks, paths, pipes and all else you draw from one place to another.";
        public const string Ruler = "Ruler";
        public const string RulerLine = "Press {0}, or click the ruler on the toolbar";
        public const string RulerKeyLine = "Press {0} to measure anything on the map";
        public const string RulerButtonLine = "Click the ruler on the toolbar";
        public const string RulerNoKeyLine = "Choose a shortcut for it in the game's options";
        public const string RulerHelp = "Click places on the map to see how far, how steep and at what angle. A right click takes the last one away.";
        public const string Units = "Units";
        public static readonly string[] UnitNames = { "Meters", "Feet" };
        public const string UnitsHelp = "For all lengths and heights.";
        public const string More = "More numbers";
        public static readonly string[] MoreNames = { "With Shift", "Always" };
        public const string MoreHelp = "The angle on the other side of a road too, the rise, the direction and the height above the sea.";
        public const string Angles = "Angles";
        public const string AnglesHelp = "Angles to the roads you connect to, and between lines. Turn off for the game's own number.";
        public const string Cells = "Lengths in cells too";
        public const string CellsHelp = "Counts the cells of the zoning grid as well. One is 8 meters, or 26 feet.";
        public const string TextSize = "Text size";
        public const string TextSizeHelp = "The size of the numbers on the map, as in the example beside this window.";

        public const string View = "View";
        public static readonly string[] ShowNames = { "Auto", "Always", "Never" };
        public const string Contours = "Contour lines";
        public const string ContoursHelp = "Lines for the height of the land. Auto shows them with the tools that need them.";
        public const string Zones = "Zones";
        public const string ZonesHelp = "The colored squares along the roads. Auto shows them while you zone or build roads.";
        public const string Districts = "District areas";
        public const string DistrictsHelp = "The areas of districts and parks. Auto shows them while you paint them.";
        public const string RoadNames = "Road names";
        public const string RoadNamesHelp = "The names on the roads. The game's own option for them must be on too.";
        public const string DistrictNames = "District names";
        public const string DistrictNamesHelp = "The names of districts and parks above the city.";
        public const string DistrictIcons = "District icons";
        public const string DistrictIconsHelp = "The small pictures beside the names of districts and parks.";
        public const string Borders = "City borders";
        public const string BordersHelp = "The lines around the land you own.";
        public const string Buildings = "Buildings";
        public const string BuildingsHelp = "Turn off to see the ground and the roads under the buildings. They are still there.";
        public const string ZoneGrid = "Zone grid";
        public const string ZoneGridHelp = "The lines between the squares, when zones are shown.";
        public const string ZoneColors = "Zone colors";
        public const string ZoneColorsHelp = "The colors in the squares, when zones are shown.";
        public const string ToolColors = "Tool colors";
        public const string ToolColorsHelp = "The blue, orange and red around what you build. Off also hides what the bulldozer points at.";
        public const string ToolText = "Price and errors";
        public const string ToolTextHelp = "The game's text at the mouse: the price, and why something cannot be built.";
        public const string ToolLengths = "Game's angle";
        public const string ToolLengthsHelp = "The game's own number for the angle of a road. The numbers on the page Measuring stay.";
        public const string InfoViews = "Auto info views";
        public const string InfoViewsHelp = "Some tools turn the city grey. Off keeps its colors, and you still see pipes, lines and tunnels.";
        public const string DarkInfoViews = "Dark info views";
        public const string DarkInfoViewsHelp = "Buildings are dark grey in the info views, so the colors stand out more.";
        public const string Chirper = "Chirper";
        public const string ChirperHelp = "The bird with messages from the city. Off hides it and its sound, also when a new message arrives.";

        public const string ProblemIcons = "Problem icons";
        public const string ProblemIconsHelp = "The icons above buildings. The buildings keep their problems. {0} turns them on and off.";
        public const string ProblemIconsNoKeyHelp = "The icons above buildings. The buildings keep their problems, and their windows still tell.";
        public const string HideProblemHelp = "{0}. Click to hide this icon.";
        public const string ShowProblemHelp = "{0}. Hidden. Click to show this icon.";
        public const string HiddenProblemHelp = "{0} (hidden)";
        public const string LongLine = "Transport line too long";
        public const string UnknownProblem = "A problem without a name";
        public const string Serious = "Serious ones";
        public static readonly string[] SeriousNames = { "Hide too", "Still show" };
        public const string SeriousHelp = "What happens to a hidden kind when a building is about to be abandoned, or already is.";
        public const string ShowAll = "Show all";
        public const string ShowAllHelp = "Shows every icon again.";
        public const string HideAll = "Hide all";
        public const string HideAllHelp = "Hides every icon. Then click the ones you want to see.";
        public const string NoPictures = "The game's icons were not found.";

        public const string Example = "Example";
        public const string Help = "Changes work at once. Point at anything for help.";
        public const string Reset = "Reset to recommended";
        public const string ResetHelp = "Puts everything in this window back to where it started.";
        public const string AlreadyRecommended = "Everything is at the recommended settings.";

        // Problems
        public const string OldMod = "Turn off {0} in the Content Manager to use that part of Build Assist.";
        public const string OldMods = "Turn these off to use all of Build Assist: {0}.";
        /// <summary>With four names or more there is no room for more words.</summary>
        public const string ManyOldMods = "Turn off: {0}.";
        public const string AndMore = "{0} and {1} more";
        public const string Broken = "{0} stopped after an error. The rest still works, and the reason is in output_log.txt.";

        // The game's options
        public const string OptionsKeys = "Shortcuts";
        public const string OptionsOpen = "Open the settings in a city";
        public const string OptionsFold = "Fold the toolbar to one row and back";
        public const string OptionsRuler = "Open and close the ruler";
        public const string OptionsIcons = "Hide and show the problem icons";
        public const string OptionsSteps = "Hold to turn in whole steps";
        public const string OptionsReset = "Start over";
        public const string OptionsResetAll = "Reset to the recommended settings";
    }
}
