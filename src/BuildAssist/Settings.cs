using System;
using System.IO;
using System.Xml.Serialization;

namespace CS1BuildAssist
{
    /// <summary>Everything the player can choose. A new object has the recommended choices.</summary>
    public class Settings
    {
        public const int CurrentVersion = 1;
        public const string DefaultOpenKey = "Ctrl+Shift+B", DefaultFoldKey = "T", DefaultStepKey = "Ctrl", DefaultRulerKey = "N", DefaultIconsKey = "Ctrl+Shift+N", OtherIconsKey = "Alt+N";
        public const int SmallestText = 80, LargestText = 160, TextStep = 10;
        /// <summary>In degrees. The first one is off.</summary>
        public static readonly int[] AngleSteps = { 0, 1, 5, 15, 45 };

        public int Version = CurrentVersion;

        /// <summary>False leaves the size and look of the toolbar to the game.</summary>
        public bool OwnToolbar = true;
        public int Rows = 2;
        /// <summary>Fewer are shown when the screen has no room for them. 10 fit on an ordinary 16:9 screen in full HD.</summary>
        public int Columns = 12;
        /// <summary>In percent of the game's own size.</summary>
        public int Size = 100;
        /// <summary>How solid the background behind the icons is, in percent.</summary>
        public int Background = 100;
        /// <summary>Shows the large tooltips above the toolbar instead of on top of the icons.</summary>
        public bool ClearTooltips = true;

        /// <summary>False leaves the tabs in the road menu to the game.</summary>
        public bool RoadTabs = true;

        /// <summary>False leaves snapping to the game, which has one choice for everything and forgets it.</summary>
        public bool OwnSnapping = true;
        public int SnapRoad = Snaps.Normal(Kind.Road);
        public int SnapPath = Snaps.Normal(Kind.Path);
        public int SnapFence = Snaps.Normal(Kind.Fence);
        public int SnapOther = Snaps.Normal(Kind.Other);
        /// <summary>What the player builds turns only in steps of this many degrees while a key is held. 0 is off.</summary>
        public int AngleStep = 5;

        /// <summary>False shows no numbers while the player builds.</summary>
        public bool Measure = true;
        public bool Angles = true;
        /// <summary>Lengths are also shown in squares of the zoning grid.</summary>
        public bool Squares = true;
        /// <summary>Shows every number all the time. Otherwise some of them wait until Shift is held.</summary>
        public bool AllNumbers = false;
        public bool Feet = false;
        /// <summary>In percent.</summary>
        public int TextSize = 100;
        public bool Ruler = true;

        /// <summary>What is shown on the map: one of the answers in Show.</summary>
        public int Contours = Show.Auto, Zones = Show.Auto, Districts = Show.Auto;
        /// <summary>False hides them, also when the game would show them.</summary>
        public bool RoadNames = true, DistrictNames = true, DistrictIcons = true, Borders = true, Buildings = true, ZoneGrid = true, ZoneColors = true;
        /// <summary>The colors around what the player builds or removes.</summary>
        public bool ToolColors = true;
        /// <summary>The game's own text at the mouse, with the price and what is wrong.</summary>
        public bool ToolText = true;
        /// <summary>The game's own number for a length or an angle.</summary>
        public bool ToolLengths = true;
        /// <summary>False keeps the info views closed that some tools open by themselves.</summary>
        public bool InfoViews = true;
        public bool DarkInfoViews = false;
        /// <summary>The bird with messages from the city, and the sound when one arrives.</summary>
        public bool Chirper = true;

        /// <summary>False hides all icons above the city.</summary>
        public bool ProblemIcons = true;
        /// <summary>The kinds of problems that have no icon, with a bit for each.</summary>
        public long HiddenProblems, HiddenProblems2;
        /// <summary>False still shows a hidden kind when it has become serious.</summary>
        public bool HideSerious = true;

        public string OpenKey = DefaultOpenKey;
        public string FoldKey = DefaultFoldKey;
        public string StepKey = DefaultStepKey;
        public string RulerKey = DefaultRulerKey;
        public string IconsKey = DefaultIconsKey;
        public bool HasPosition;
        public float WindowX, WindowY;

        public Layout Layout { get { return new Layout(Rows, Columns, Size / 100f); } }

        public int Snap(Kind kind)
        {
            switch (kind)
            {
                case Kind.Road: return SnapRoad;
                case Kind.Path: return SnapPath;
                case Kind.Fence: return SnapFence;
                default: return SnapOther;
            }
        }

        public void SetSnap(Kind kind, int flags)
        {
            flags &= Snaps.All;
            switch (kind)
            {
                case Kind.Road: SnapRoad = flags; break;
                case Kind.Path: SnapPath = flags; break;
                case Kind.Fence: SnapFence = flags; break;
                default: SnapOther = flags; break;
            }
        }

        public bool Hides(int problem) { return Problems.Has(HiddenProblems, HiddenProblems2, problem); }

        public void Hide(int problem, bool hidden)
        {
            long first = problem < Problems.First ? 1L << problem : 0, second = problem < Problems.First ? 0 : 1L << (problem - Problems.First);
            HiddenProblems = hidden ? HiddenProblems | first : HiddenProblems & ~first;
            HiddenProblems2 = hidden ? HiddenProblems2 | second : HiddenProblems2 & ~second;
        }

        /// <summary>Back to the recommended choices. Shortcuts and the place of the window stay.</summary>
        public void Reset()
        {
            Settings fresh = new Settings();
            OwnToolbar = fresh.OwnToolbar; Rows = fresh.Rows; Columns = fresh.Columns; Size = fresh.Size; Background = fresh.Background;
            ClearTooltips = fresh.ClearTooltips; RoadTabs = fresh.RoadTabs; OwnSnapping = fresh.OwnSnapping; AngleStep = fresh.AngleStep;
            Measure = fresh.Measure; Angles = fresh.Angles; Squares = fresh.Squares; AllNumbers = fresh.AllNumbers; Feet = fresh.Feet; TextSize = fresh.TextSize; Ruler = fresh.Ruler;
            Contours = fresh.Contours; Zones = fresh.Zones; Districts = fresh.Districts;
            RoadNames = fresh.RoadNames; DistrictNames = fresh.DistrictNames; DistrictIcons = fresh.DistrictIcons; Borders = fresh.Borders; Buildings = fresh.Buildings; ZoneGrid = fresh.ZoneGrid; ZoneColors = fresh.ZoneColors;
            ToolColors = fresh.ToolColors; ToolText = fresh.ToolText; ToolLengths = fresh.ToolLengths; InfoViews = fresh.InfoViews; DarkInfoViews = fresh.DarkInfoViews; Chirper = fresh.Chirper;
            ProblemIcons = fresh.ProblemIcons; HiddenProblems = fresh.HiddenProblems; HiddenProblems2 = fresh.HiddenProblems2; HideSerious = fresh.HideSerious;
            for (int i = 0; i < Snaps.Kinds; i++) SetSnap((Kind)i, fresh.Snap((Kind)i));
        }

        public bool IsRecommended
        {
            get
            {
                Settings fresh = new Settings();
                bool same = OwnToolbar == fresh.OwnToolbar && Rows == fresh.Rows && Columns == fresh.Columns && Size == fresh.Size && Background == fresh.Background;
                same &= ClearTooltips == fresh.ClearTooltips && RoadTabs == fresh.RoadTabs && OwnSnapping == fresh.OwnSnapping && AngleStep == fresh.AngleStep;
                same &= Measure == fresh.Measure && Angles == fresh.Angles && Squares == fresh.Squares && AllNumbers == fresh.AllNumbers && Feet == fresh.Feet && TextSize == fresh.TextSize && Ruler == fresh.Ruler;
                same &= Contours == fresh.Contours && Zones == fresh.Zones && Districts == fresh.Districts;
                same &= RoadNames == fresh.RoadNames && DistrictNames == fresh.DistrictNames && DistrictIcons == fresh.DistrictIcons && Borders == fresh.Borders && Buildings == fresh.Buildings && ZoneGrid == fresh.ZoneGrid && ZoneColors == fresh.ZoneColors;
                same &= ToolColors == fresh.ToolColors && ToolText == fresh.ToolText && ToolLengths == fresh.ToolLengths && InfoViews == fresh.InfoViews && DarkInfoViews == fresh.DarkInfoViews && Chirper == fresh.Chirper;
                same &= ProblemIcons == fresh.ProblemIcons && HiddenProblems == fresh.HiddenProblems && HiddenProblems2 == fresh.HiddenProblems2 && HideSerious == fresh.HideSerious;
                for (int i = 0; i < Snaps.Kinds; i++) same &= Snap((Kind)i) == fresh.Snap((Kind)i);
                return same;
            }
        }

        /// <summary>Puts every choice back in range. A hand-edited or damaged file must not break the toolbar.</summary>
        public void Repair()
        {
            Rows = Within(Rows, 1, Layout.MostRows);
            Columns = Within(Columns, Layout.GameColumns, Layout.MostColumns);
            Size = Step(Within(Size, Layout.SmallestSize, Layout.LargestSize), Layout.SizeStep);
            Background = Step(Within(Background, 0, 100), 10);
            for (int i = 0; i < Snaps.Kinds; i++) SetSnap((Kind)i, Snap((Kind)i));
            if (Array.IndexOf(AngleSteps, AngleStep) < 0) AngleStep = new Settings().AngleStep;
            TextSize = Step(Within(TextSize, SmallestText, LargestText), TextStep);
            if (Contours < Show.Auto || Contours > Show.Never) Contours = Show.Auto;
            if (Zones < Show.Auto || Zones > Show.Never) Zones = Show.Auto;
            if (Districts < Show.Auto || Districts > Show.Never) Districts = Show.Auto;
            HiddenProblems &= Problems.AllFirst;
            HiddenProblems2 &= Problems.AllSecond;
            if (string.IsNullOrEmpty(OpenKey)) OpenKey = DefaultOpenKey;
            if (string.IsNullOrEmpty(FoldKey)) FoldKey = DefaultFoldKey;
            if (string.IsNullOrEmpty(StepKey)) StepKey = DefaultStepKey;
            // M and Alt+M were choices until 1.1.1. They belong to moving things in CS1_Select.
            if (string.IsNullOrEmpty(RulerKey) || RulerKey == "M" || RulerKey == "Alt+M") RulerKey = DefaultRulerKey;
            // This one can also be chosen for the window, and one key cannot do both.
            if (string.IsNullOrEmpty(IconsKey) || IconsKey == OpenKey) IconsKey = OpenKey == DefaultIconsKey ? OtherIconsKey : DefaultIconsKey;
            if (!Finite(WindowX) || !Finite(WindowY)) { HasPosition = false; WindowX = WindowY = 0; }
            Version = CurrentVersion;
        }

        private static int Within(int v, int least, int most) { return Math.Max(least, Math.Min(most, v)); }
        private static int Step(int v, int step) { return (int)Math.Round(v / (double)step) * step; }
        private static bool Finite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        /// <summary>Reads the file. A damaged file is kept as .bad and the recommended choices are used.</summary>
        public static Settings Load(string path, Action<string> log)
        {
            // A crash between the two steps in Save leaves only the finished new file.
            if (!File.Exists(path) && File.Exists(path + ".new")) File.Move(path + ".new", path);
            if (!File.Exists(path)) return new Settings();
            try
            {
                using (StreamReader r = new StreamReader(path))
                {
                    Settings s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(r);
                    s.Repair();
                    return s;
                }
            }
            catch (Exception e)
            {
                log("Settings could not be read, using the recommended ones. " + e);
                try { File.Copy(path, path + ".bad", true); } catch (IOException x) { log(x.ToString()); }
                return new Settings();
            }
        }

        /// <summary>Writes a new file first and then swaps it in, so a crash cannot leave half a file.</summary>
        public void Save(string path)
        {
            string temp = path + ".new";
            using (StreamWriter w = new StreamWriter(temp)) new XmlSerializer(typeof(Settings)).Serialize(w, this);
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }
    }
}
