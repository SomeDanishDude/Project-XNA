using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class DayNightCycle
    {
        public float TimeOfDay = 7.5f;
        public const float FullCycleSeconds = 1440f;

        public int GetSunlightLevel()
        {
            if (TimeOfDay >= 7.5f && TimeOfDay < 17.5f)
                return 15;
            else if (TimeOfDay >= 19.5f || TimeOfDay < 4.5f)
                return 4;
            else if (TimeOfDay >= 4.5f && TimeOfDay < 7.5f)
            {
                float t = (TimeOfDay - 4.5f) / 3f;
                return 4 + (int)(t * 11f);
            }
            else
            {
                float t = (TimeOfDay - 17.5f) / 2f;
                return 15 - (int)(t * 11f);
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

            if (TimeOfDay >= 7.5f && TimeOfDay < 17.5f)
                return Color.LightSkyBlue;
            else if (TimeOfDay >= 19.5f || TimeOfDay < 4.5f)
                return nightColor;
            else if (TimeOfDay >= 4.5f && TimeOfDay < 7.5f)
            {
                float t = (TimeOfDay - 4.5f) / 3f;
                if (t < 0.5f)
                    return Color.Lerp(nightColor, dawnColor, t * 2f);
                else
                    return Color.Lerp(dawnColor, Color.LightSkyBlue, (t - 0.5f) * 2f);
            }
            else
            {
                float t = (TimeOfDay - 17.5f) / 2f;
                if (t < 0.5f)
                    return Color.Lerp(Color.LightSkyBlue, duskColor, t * 2f);
                else
                    return Color.Lerp(duskColor, nightColor, (t - 0.5f) * 2f);
            }
        }
    }
}
