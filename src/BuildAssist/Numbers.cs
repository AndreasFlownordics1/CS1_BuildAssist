using System;
using System.Globalization;

namespace CS1BuildAssist
{
    /// <summary>What a number measures. Rise and Slope show their sign, the others only when they are below 0.</summary>
    public enum Unit { Length, Cells, Height, Rise, Slope, Angle, Compass }

    /// <summary>
    /// Writes measures for the player. A number is first rounded to what can be seen, so a label knows without any text whether it has to
    /// be written again.
    /// </summary>
    public static class Numbers
    {
        /// <summary>One square of the zoning grid, in metres.</summary>
        public const float Cell = 8f;
        private const float Foot = 0.3048f;
        private static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <param name="value">In metres, percent or degrees.</param>
        /// <returns>The number in tenths, the way it is shown.</returns>
        public static int Round(Unit unit, float value, bool feet)
        {
            switch (unit)
            {
                case Unit.Cells: return Tenths(value / Cell);
                case Unit.Slope: case Unit.Angle: return Tenths(value);
                case Unit.Compass: return Whole(value) % 3600;
                // A foot is short enough, and so is a metre on a long road.
                default: return feet ? Whole(value / Foot) : Math.Abs(value) < 99.95f ? Tenths(value) : Whole(value);
            }
        }

        private static int Tenths(float value) { return (int)Math.Round(value * 10.0); }
        private static int Whole(float value) { return (int)Math.Round((double)value) * 10; }

        public static string Write(Unit unit, int tenths, bool feet)
        {
            string number = (Math.Abs(tenths) / 10m).ToString("0.#", CultureInfo.InvariantCulture);
            // The real minus is as wide as the plus.
            if (tenths < 0) number = "\u2212" + number;
            else if (tenths > 0 && (unit == Unit.Rise || unit == Unit.Slope)) number = "+" + number;
            switch (unit)
            {
                case Unit.Cells: return number + (tenths == 10 ? " cell" : " cells");
                case Unit.Slope: return number + "%";
                case Unit.Angle: return number + "\u00b0";
                case Unit.Compass: return number + "\u00b0 " + Points[(int)Math.Round(tenths / 450.0) % 8];
                default: return number + (feet ? " ft" : " m");
            }
        }
    }
}
