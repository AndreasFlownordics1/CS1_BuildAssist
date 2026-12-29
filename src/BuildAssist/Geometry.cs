using System;

namespace CS1BuildAssist
{
    /// <summary>
    /// The sums behind the measures. Everything is flat, as the game's own lengths and angles are: x goes east and z goes north, and the
    /// height is left out.
    /// </summary>
    public static class Geometry
    {
        private const double Degree = Math.PI / 180;

        /// <summary>Degrees from one direction to another, above -180 and up to 180. Clockwise is above 0.</summary>
        public static float Turn(float ax, float az, float bx, float bz)
        {
            double side = (double)bx * az - (double)bz * ax;
            // Straight back is 180, and never -180.
            if (side == 0) side = 0;
            return (float)(Math.Atan2(side, (double)ax * bx + (double)az * bz) / Degree);
        }

        /// <summary>Degrees between two directions, from 0 to 180.</summary>
        public static float Angle(float ax, float az, float bx, float bz) { return Math.Abs(Turn(ax, az, bx, bz)); }

        /// <summary>Degrees clockwise from north, from 0 to 360.</summary>
        public static float Compass(float x, float z)
        {
            float a = Turn(0f, 1f, x, z);
            return a < 0f ? a + 360f : a;
        }

        /// <summary>Turns a direction clockwise.</summary>
        public static void Rotate(ref float x, ref float z, float degrees)
        {
            double sin = Math.Sin(degrees * Degree), cos = Math.Cos(degrees * Degree), was = x;
            x = (float)(was * cos + z * sin);
            z = (float)(z * cos - was * sin);
        }

        /// <summary>The nearest whole number of steps.</summary>
        public static float Nearest(float value, float step) { return (float)Math.Round(value / step) * step; }

        /// <summary>In percent. 0 when there is no length to climb over.</summary>
        public static float Slope(float length, float rise) { return length < 0.01f ? 0f : rise / length * 100f; }

        /// <summary>
        /// The circle that touches both legs of a bend, as far from the corner as the shorter leg is long. That is the circle the curve
        /// follows when the legs are equal, and its tight end when they are not.
        /// </summary>
        /// <param name="turn">How many degrees the road turns. 0 is straight on.</param>
        public static float Radius(float legA, float legB, float turn) { return (float)(Math.Min(legA, legB) / Math.Tan(turn * Degree / 2)); }

        /// <summary>The length of the curve that starts in a, ends in d and is pulled towards b and c.</summary>
        public static float CurveLength(float ax, float az, float bx, float bz, float cx, float cz, float dx, float dz)
        {
            const int pieces = 32;
            double sum = 0, x = ax, z = az;
            for (int i = 1; i <= pieces; i++)
            {
                double t = i / (double)pieces, u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                double nx = a * ax + b * bx + c * cx + d * dx, nz = a * az + b * bz + c * cz + d * dz;
                sum += Math.Sqrt((nx - x) * (nx - x) + (nz - z) * (nz - z));
                x = nx;
                z = nz;
            }
            return (float)sum;
        }
    }
}
