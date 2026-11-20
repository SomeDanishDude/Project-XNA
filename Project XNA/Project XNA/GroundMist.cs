using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Dawn valley mist and after-rain ground fog. Intensity rises through early morning and lifts as
    /// the sun climbs, or lingers for a while after a shower; the fog pools deepest in columns that sit
    /// below their local ridge line, so valleys fill and hilltops poke out. Drawn as soft overlapping
    /// camera-space rectangles hugging the surface plus slowly sliding horizontal wisps.
    ///
    /// Call order per frame: Update (after weather.Update) -> Draw inside the camera-space batch after
    /// the player / ambient particles and before torch particles and rain.
    /// </summary>
    public class GroundMist
    {
        // =========================================================
        // PUBLIC STATE
        // =========================================================

        /// <summary>Current fog amount 0..1 (smoothly follows the dawn / after-rain target).</summary>
        public float Intensity = 0f;
        /// <summary>Fog rectangles submitted by the last Draw (debug overlay).</summary>
        public int LastRectCount { get { return lastRectCount; } }

        // =========================================================
        // PRIVATE STATE
        // =========================================================

        private float forcedIntensity = -1f;     // >= 0 overrides the automatic curve (debug)
        private int[] ridge = new int[256];      // local ridge line per visible column; grows only when the view widens
        private int[] surfWin = new int[320];    // surface heights for startX-radius .. endX-1+radius (one read per column)
        private int[] minDeque = new int[320];   // monotonic deque of surfWin indices for the sliding minimum
        private float[] falloffLut = new float[64];   // pow(falloff, AlphaFalloffPower) by (int)(falloff * 63)
        private int lastRectCount;

        // =========================================================
        // CONSTRUCTION / RESET
        // =========================================================

        public GroundMist()
        {
            for (int i = 0; i < falloffLut.Length; i++)
                falloffLut[i] = (float)Math.Pow(i / (float)(falloffLut.Length - 1), GameConfig.Mist.AlphaFalloffPower);
            Reset();
        }

        /// <summary>Clears the fog instantly (world start / load) and returns to automatic control.</summary>
        public void Reset()
        {
            Intensity = 0f;
            forcedIntensity = -1f;
            lastRectCount = 0;
        }

        /// <summary>Debug: pin Intensity to a value (0..1); pass -1 to return to automatic.</summary>
        public void DebugForce(float intensity)
        {
            forcedIntensity = intensity < 0f ? -1f : MathHelper.Clamp(intensity, 0f, 1f);
        }

        // =========================================================
        // UPDATE
        // =========================================================

        /// <summary>Recomputes the mist target from time of day, recent rain and current light, and eases Intensity toward it.</summary>
        public void Update(float dt, DayNightCycle dn, WeatherSystem weather, int sunlightLevel)
        {
            float target;
            if (forcedIntensity >= 0f)
            {
                target = forcedIntensity;
            }
            else
            {
                // --- DAWN CURVE (in-game hours, smoothstep up then down) ---
                float dawn = 0f;
                if (dn != null)
                {
                    float h = dn.TimeOfDay;
                    if (h > GameConfig.Mist.DawnStartHour && h < GameConfig.Mist.DawnPeakHour)
                        dawn = SmoothStep((h - GameConfig.Mist.DawnStartHour) / (GameConfig.Mist.DawnPeakHour - GameConfig.Mist.DawnStartHour));
                    else if (h >= GameConfig.Mist.DawnPeakHour && h < GameConfig.Mist.DawnEndHour)
                        dawn = 1f - SmoothStep((h - GameConfig.Mist.DawnPeakHour) / (GameConfig.Mist.DawnEndHour - GameConfig.Mist.DawnPeakHour));
                }

                // --- AFTER-RAIN FOG (lingers while RecentRainTimer counts down, thins while it still rains) ---
                float afterRain = 0f;
                float rainThinning = 1f;
                if (weather != null)
                {
                    afterRain = Math.Min(1f, weather.RecentRainTimer / GameConfig.Weather.RecentRainSeconds) * GameConfig.Mist.AfterRainFactor;
                    rainThinning = 1f - GameConfig.Mist.RainThinning * weather.Intensity;
                }

                target = Math.Max(dawn, afterRain) * rainThinning;

                // No night fog. The caller passes the post-penalty level (LightingEngine.CurrentSunlightLevel); add the
                // weather penalty back so an overcast / after-rain dawn is not mistaken for night and the fog suppressed
                // exactly when the after-rain timer would show it.
                int rawSunlight = sunlightLevel + (weather != null ? weather.SunlightPenalty : 0);
                if (rawSunlight <= GameConfig.Mist.NoMistSunlight) target = 0f;
            }

            float follow = Math.Min(1f, GameConfig.Mist.IntensityFollowRate * dt);
            Intensity += (target - Intensity) * follow;
            if (Intensity < 0.001f && target <= 0f) Intensity = 0f;
        }

        // =========================================================
        // DRAW
        // =========================================================

        /// <summary>Camera-space fog rectangles pooled in valleys along the surface for visible columns startX..endX-1.</summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, World world, int startX, int endX, Atmosphere atmo, float globalTime, Color horizonColor)
        {
            Draw(sb, pixel, world, startX, endX, int.MinValue, int.MaxValue, atmo, globalTime, horizonColor);
        }

        /// <summary>
        /// Same as Draw but skips columns whose surface band lies outside the visible rows startY..endY-1
        /// (saves the submissions when the camera is deep underground).
        /// </summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, World world, int startX, int endX, int startY, int endY,
            Atmosphere atmo, float globalTime, Color horizonColor)
        {
            lastRectCount = 0;
            if (Intensity < 0.01f || world == null) return;

            int cols = endX - startX;
            if (cols <= 0) return;

            int ts = world.TileSize;
            int radius = GameConfig.Mist.RidgeRadius;
            int window = 2 * radius + 1;
            int n = cols + 2 * radius;

            // buffers only grow when the visible width grows (zoom-out); no per-frame allocation otherwise
            if (ridge.Length < cols) ridge = new int[cols + 64];
            if (surfWin.Length < n) { surfWin = new int[n + 64]; minDeque = new int[n + 64]; }

            // --- SURFACE WINDOW: one GetSurfaceHeight per column of startX-radius .. endX-1+radius ---
            for (int j = 0; j < n; j++)
                surfWin[j] = world.GetSurfaceHeight(startX - radius + j);

            // --- LOCAL RIDGE LINE: sliding minimum (highest surface = smallest row) over +/- radius, O(n) via a monotonic deque ---
            int head = 0, tail = 0;
            for (int j = 0; j < n; j++)
            {
                int s = surfWin[j];
                while (tail > head && surfWin[minDeque[tail - 1]] >= s) tail--;
                minDeque[tail++] = j;
                if (minDeque[head] <= j - window) head++;
                if (j >= window - 1) ridge[j - window + 1] = surfWin[minDeque[head]];
            }

            Color mistColor = Color.Lerp(horizonColor, GameConfig.Mist.Tint, GameConfig.Mist.TintLerp);
            float baseAlpha = GameConfig.Mist.MaxAlpha * Intensity;
            float wispAlpha = GameConfig.Mist.WispAlpha * Intensity;
            Color wispColor = mistColor * wispAlpha;
            float windSpeed = atmo != null ? atmo.WindSpeed : 0f;
            int wispOffset = (int)((globalTime * windSpeed * GameConfig.Mist.WispWindSpeed) % GameConfig.Mist.WispWrap);
            int maxLayers = (int)Math.Ceiling(GameConfig.Mist.MaxThicknessTiles);
            int rects = 0;

            // --- FOG LAYERS PER COLUMN ---
            for (int i = 0; i < cols; i++)
            {
                int x = startX + i;
                int surf = surfWin[i + radius];

                // row culling (surface band = a few rows above the ground line)
                if (surf < startY || surf - maxLayers - 1 >= endY) continue;

                int depth = surf - ridge[i];   // how far this column sits below its local ridge
                float thick = MathHelper.Clamp(GameConfig.Mist.MinThicknessTiles + depth * GameConfig.Mist.ThicknessPerDepth,
                    GameConfig.Mist.MinThicknessTiles, GameConfig.Mist.MaxThicknessTiles) * Intensity;
                if (thick < 0.05f) continue;

                float wind = atmo != null ? atmo.GetWindAt(x * ts) : 0f;
                float lean = wind * GameConfig.Mist.WindLean;
                int layers = (int)Math.Ceiling(thick);
                int groundY = (surf - 1) * ts;   // top of the first air tile above the ground

                for (int k = 0; k < layers; k++)
                {
                    float falloff = 1f - k / thick;
                    if (falloff <= 0f) break;
                    float alpha = baseAlpha * falloffLut[(int)(falloff * (falloffLut.Length - 1))];
                    if (alpha < 0.01f) break;

                    float wobble = (float)Math.Sin(globalTime * GameConfig.Mist.WobbleSpeed
                        + x * GameConfig.Mist.WobbleColumnPhase + k * GameConfig.Mist.WobbleLayerPhase) * GameConfig.Mist.WobbleAmplitude + lean;

                    sb.Draw(pixel, new Rectangle(
                        (int)(x * ts + GameConfig.Mist.RectOffsetX + wobble),
                        groundY - k * ts + GameConfig.Mist.RectOffsetY,
                        GameConfig.Mist.RectWidth, ts), mistColor * alpha);
                    rects++;
                }

                // --- WISPS: slowly sliding horizontal streaks every few columns ---
                if ((x % GameConfig.Mist.WispEveryColumns) == 0)
                {
                    for (int k = 1; k <= 2; k++)
                    {
                        sb.Draw(pixel, new Rectangle(
                            x * ts + wispOffset,
                            groundY - k * GameConfig.Mist.WispSpacingY,
                            GameConfig.Mist.WispWidth, GameConfig.Mist.WispHeight), wispColor);
                        rects++;
                    }
                }

                if (rects >= GameConfig.Mist.MaxRectsPerFrame) break;
            }

            lastRectCount = rects;
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private static float SmoothStep(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
