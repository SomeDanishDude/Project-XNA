using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class DayNightCycle
    {
        public float TimeOfDay = GameConfig.DayNight.DayStart;
        public float FullCycleSeconds = GameConfig.DayNight.FullCycleSeconds;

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

        public void Update(float dt, float multiplier)
        {
            TimeOfDay += (24f / FullCycleSeconds) * dt * multiplier;
            if (TimeOfDay >= 24f) TimeOfDay -= 24f;
        }

        public Color GetSkyColor()
        {
            Color nightColor = new Color(10, 10, 40);
            Color dawnColor = new Color(255, 180, 80);
            Color duskColor = new Color(255, 120, 80);

            if (TimeOfDay >= GameConfig.DayNight.DayStart && TimeOfDay < GameConfig.DayNight.DayEnd)
                return Color.LightSkyBlue;
            else if (TimeOfDay >= GameConfig.DayNight.NightStart || TimeOfDay < GameConfig.DayNight.DawnStart)
                return nightColor;
            else if (TimeOfDay >= GameConfig.DayNight.DawnStart && TimeOfDay < GameConfig.DayNight.DayStart)
            {
                float t = (TimeOfDay - GameConfig.DayNight.DawnStart) / (GameConfig.DayNight.DayStart - GameConfig.DayNight.DawnStart);
                if (t < 0.5f)
                    return Color.Lerp(nightColor, dawnColor, t * 2f);
                else
                    return Color.Lerp(dawnColor, Color.LightSkyBlue, (t - 0.5f) * 2f);
            }
            else
            {
                float t = (TimeOfDay - GameConfig.DayNight.DayEnd) / (GameConfig.DayNight.NightStart - GameConfig.DayNight.DayEnd);
                if (t < 0.5f)
                    return Color.Lerp(Color.LightSkyBlue, duskColor, t * 2f);
                else
                    return Color.Lerp(duskColor, nightColor, (t - 0.5f) * 2f);
            }
        }
    }
}
