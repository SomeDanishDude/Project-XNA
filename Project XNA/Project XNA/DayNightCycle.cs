using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// In-game clock. Owns the time of day, the sunlight level curve and the two-colour sky palette
    /// (zenith + horizon) that every sky/atmosphere layer reads so they all agree on the mood.
    /// </summary>
    public class DayNightCycle
    {
        public float TimeOfDay = GameConfig.DayNight.DayStart;
        public float FullCycleSeconds = GameConfig.DayNight.FullCycleSeconds;
        /// <summary>Number of completed day cycles since the world started (saved with the world; drives the moon phase).</summary>
        public int DayCount = 0;

        // --- SKY PALETTE KEYS ---
        // Each phase has a top-of-screen (zenith) and a horizon colour. Dawn/dusk keys are the mid-phase peak.
        private static readonly Color DayZenith = new Color(64, 128, 222);
        private static readonly Color DayHorizon = new Color(168, 206, 238);
        private static readonly Color NightZenith = new Color(6, 8, 28);
        private static readonly Color NightHorizon = new Color(22, 28, 64);
        private static readonly Color DawnZenith = new Color(72, 70, 140);
        private static readonly Color DawnHorizon = new Color(255, 168, 96);
        private static readonly Color DuskZenith = new Color(60, 44, 112);
        private static readonly Color DuskHorizon = new Color(255, 118, 72);

        // --- UPDATE ---

        public void Update(float dt, float multiplier)
        {
            TimeOfDay += (24f / FullCycleSeconds) * dt * multiplier;
            if (TimeOfDay >= 24f) { TimeOfDay -= 24f; DayCount++; }
        }

        // --- SUNLIGHT ---

        public int GetSunlightLevel()
        {
            if (TimeOfDay >= GameConfig.DayNight.DayStart && TimeOfDay < GameConfig.DayNight.DayEnd)
                return GameConfig.DayNight.DaySunlight;
            else if (TimeOfDay >= GameConfig.DayNight.NightStart || TimeOfDay < GameConfig.DayNight.DawnStart)
                return GameConfig.DayNight.NightSunlight;
            else if (TimeOfDay >= GameConfig.DayNight.DawnStart && TimeOfDay < GameConfig.DayNight.DayStart)
            {
                float t = (TimeOfDay - GameConfig.DayNight.DawnStart) / (GameConfig.DayNight.DayStart - GameConfig.DayNight.DawnStart);
                return GameConfig.DayNight.NightSunlight + (int)(t * (GameConfig.DayNight.DaySunlight - GameConfig.DayNight.NightSunlight));
            }
            else
            {
                float t = (TimeOfDay - GameConfig.DayNight.DayEnd) / (GameConfig.DayNight.NightStart - GameConfig.DayNight.DayEnd);
                return GameConfig.DayNight.DaySunlight - (int)(t * (GameConfig.DayNight.DaySunlight - GameConfig.DayNight.NightSunlight));
            }
        }

        /// <summary>Sunlight level without integer truncation (4.0 .. 15.0) for smooth sky fades.</summary>
        public float GetSunlightLevelFloat()
        {
            float night = GameConfig.DayNight.NightSunlight;
            float day = GameConfig.DayNight.DaySunlight;
            if (TimeOfDay >= GameConfig.DayNight.DayStart && TimeOfDay < GameConfig.DayNight.DayEnd)
                return day;
            else if (TimeOfDay >= GameConfig.DayNight.NightStart || TimeOfDay < GameConfig.DayNight.DawnStart)
                return night;
            else if (TimeOfDay >= GameConfig.DayNight.DawnStart && TimeOfDay < GameConfig.DayNight.DayStart)
            {
                float t = (TimeOfDay - GameConfig.DayNight.DawnStart) / (GameConfig.DayNight.DayStart - GameConfig.DayNight.DawnStart);
                return night + t * (day - night);
            }
            else
            {
                float t = (TimeOfDay - GameConfig.DayNight.DayEnd) / (GameConfig.DayNight.NightStart - GameConfig.DayNight.DayEnd);
                return day - t * (day - night);
            }
        }

        // --- SKY PALETTE ---

        /// <summary>Sky colour at the top of the screen (cool, dark at night, deep blue at noon).</summary>
        public Color GetZenithColor()
        {
            return BlendPhases(NightZenith, DawnZenith, DayZenith, DuskZenith);
        }

        /// <summary>Sky colour at the horizon (warm and bright; orange at dawn and dusk).</summary>
        public Color GetHorizonColor()
        {
            return BlendPhases(NightHorizon, DawnHorizon, DayHorizon, DuskHorizon);
        }

        /// <summary>Legacy single sky colour; now an alias for the horizon colour.</summary>
        public Color GetSkyColor()
        {
            return GetHorizonColor();
        }

        /// <summary>
        /// Four-phase palette blend shared by zenith and horizon: night -> dawn peak -> day -> dusk peak -> night,
        /// using the same time windows as the sunlight curve so colour and light always move together.
        /// </summary>
        private Color BlendPhases(Color night, Color dawn, Color day, Color dusk)
        {
            if (TimeOfDay >= GameConfig.DayNight.DayStart && TimeOfDay < GameConfig.DayNight.DayEnd)
                return day;
            else if (TimeOfDay >= GameConfig.DayNight.NightStart || TimeOfDay < GameConfig.DayNight.DawnStart)
                return night;
            else if (TimeOfDay >= GameConfig.DayNight.DawnStart && TimeOfDay < GameConfig.DayNight.DayStart)
            {
                float t = (TimeOfDay - GameConfig.DayNight.DawnStart) / (GameConfig.DayNight.DayStart - GameConfig.DayNight.DawnStart);
                if (t < 0.5f)
                    return Color.Lerp(night, dawn, t * 2f);
                else
                    return Color.Lerp(dawn, day, (t - 0.5f) * 2f);
            }
            else
            {
                float t = (TimeOfDay - GameConfig.DayNight.DayEnd) / (GameConfig.DayNight.NightStart - GameConfig.DayNight.DayEnd);
                if (t < 0.5f)
                    return Color.Lerp(day, dusk, t * 2f);
                else
                    return Color.Lerp(dusk, night, (t - 0.5f) * 2f);
            }
        }
    }
}
