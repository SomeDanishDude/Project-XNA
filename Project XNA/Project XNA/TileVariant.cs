using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Stateless per-tile variation helpers. Everything is derived from the tile position, so the same
    /// tile always looks the same, nothing is stored, and saves are unaffected.
    /// </summary>
    public static class TileVariant
    {
        private static readonly NoiseGenerator leafNoise = new NoiseGenerator(1234);

        /// <summary>Well-mixed non-negative hash of a tile position.</summary>
        public static int Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 73856093 ^ y * 19349663;
                h ^= h >> 13;
                h *= (int)0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        /// <summary>Subtle brightness multiplier (0.88 .. 1.0) that breaks up identical repeated tiles.</summary>
        public static float Shade(int x, int y)
        {
            return 0.88f + (Hash(x, y) & 0xFF) / 255f * 0.12f;
        }

        /// <summary>
        /// Per-canopy leaf colour: smooth low-frequency noise picks dark / base / yellow-green / autumn so
        /// each tree reads as an individual while a single canopy stays one colour.
        /// </summary>
        public static Color LeafTint(int x, int y)
        {
            float n = leafNoise.Get2DNoise(x, y, 0.09f, 1, 0.5f, 2f);
            Color dark = new Color(22, 95, 38);
            Color baseGreen = new Color(34, 132, 44);
            Color yellowGreen = new Color(96, 160, 42);
            Color autumn = new Color(196, 124, 34);

            Color c;
            if (n < -0.35f) c = Color.Lerp(dark, baseGreen, MathHelper.Clamp((n + 0.45f) / 0.1f, 0f, 1f));
            else if (n < 0.30f) c = Color.Lerp(baseGreen, yellowGreen, MathHelper.Clamp((n - 0.20f) / 0.1f, 0f, 1f));
            else if (n < 0.75f) c = Color.Lerp(yellowGreen, autumn, MathHelper.Clamp((n - 0.65f) / 0.1f, 0f, 1f));
            else c = autumn;

            float shade = 0.94f + (Hash(x, y) & 0x3F) / 63f * 0.06f;
            return new Color((byte)(c.R * shade), (byte)(c.G * shade), (byte)(c.B * shade));
        }

        /// <summary>Multiplies a colour by a brightness factor (0..1) keeping alpha.</summary>
        public static Color Lit(Color c, float brightness)
        {
            if (brightness > 1f) brightness = 1f;
            if (brightness < 0f) brightness = 0f;
            return new Color((byte)(c.R * brightness), (byte)(c.G * brightness), (byte)(c.B * brightness), c.A);
        }
    }
}
