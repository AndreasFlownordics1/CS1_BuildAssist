using System;

namespace CS1BuildAssist
{
    /// <summary>The size of the toolbar's icon area. Lengths are in the game's own units, 1/1080 of the screen height.</summary>
    public struct Layout
    {
        /// <summary>One icon in the game is 109 by 100. The rows are 4 apart, and with one row the area is exactly as tall as the game's.</summary>
        public const float ItemWidth = 109, ItemHeight = 100, Gap = 4, RowStep = ItemHeight + Gap, Above = 5;
        /// <summary>Room beside the icons, for the arrows with one row and the scrollbar with more.</summary>
        public const float Left = 50, Right = 46;
        public const float GameTabWidth = 58;
        public const int GameColumns = 7, MostRows = 4, MostColumns = 16;
        public const int SmallestSize = 60, LargestSize = 120, SizeStep = 5;

        public int Rows, Columns;
        /// <summary>1 for the game's own size.</summary>
        public float Scale;

        public Layout(int rows, int columns, float scale) { Rows = rows; Columns = columns; Scale = scale; }

        public static readonly Layout Game = new Layout(1, GameColumns, 1f);

        public bool Wraps { get { return Rows > 1; } }
        /// <summary>The game starts a new row when an icon reaches the edge, so more rows need one unit more.</summary>
        public float IconsWidth { get { return ItemWidth * Columns + (Wraps ? 1 : 0); } }
        public float Width { get { return Left + IconsWidth + Right; } }
        public float Height { get { return Above + RowStep * Rows; } }

        /// <summary>How many columns fit between the left edge of the toolbar and the right edge of the screen.</summary>
        public static int ColumnsThatFit(float room, float scale)
        {
            int fit = (int)Math.Floor((room / scale - Left - Right - 1) / ItemWidth);
            return Math.Max(GameColumns, Math.Min(MostColumns, fit));
        }

        /// <summary>The same layout, but never wider than there is room for.</summary>
        public Layout Within(float room)
        {
            float scale = Math.Min(Scale, room / new Layout(Rows, GameColumns, 1f).Width);
            return new Layout(Rows, Math.Min(Columns, ColumnsThatFit(room, scale)), scale);
        }

        /// <summary>The width of a tab, so that all of them fit. The game's own is the widest.</summary>
        public static float TabWidth(float room, int tabs, float between)
        {
            return tabs <= 0 ? GameTabWidth : Math.Max(20f, Math.Min(GameTabWidth, (float)Math.Floor(room / tabs - between)));
        }
    }
}
