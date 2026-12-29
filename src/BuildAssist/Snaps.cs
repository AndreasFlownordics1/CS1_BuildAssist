namespace CS1BuildAssist
{
    /// <summary>The kinds of things that are drawn along a line. Each kind has its own snapping.</summary>
    public enum Kind { Road, Path, Fence, Other }

    /// <summary>What snapping each kind uses. The numbers are the game's own flags.</summary>
    /// <remarks>The idea to keep snapping for each kind comes from Sane Snapping Settings by WildQuoll. The code is our own.</remarks>
    public static class Snaps
    {
        public const int Angle = 1, Length = 2, Grid = 4, Guides = 8, All = 15;
        /// <summary>In the order of the game's own snapping panel.</summary>
        public static readonly int[] Flags = { Angle, Length, Grid, Guides };
        public const int Kinds = 4;

        /// <summary>Roads and pipes as in the game. Paths and fences without the kinds of help that pull them away from where they are drawn.</summary>
        public static int Normal(Kind kind)
        {
            switch (kind)
            {
                case Kind.Path: return Angle | Grid;
                case Kind.Fence: return Angle;
                default: return All;
            }
        }
    }
}
