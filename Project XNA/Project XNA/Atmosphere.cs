using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class Atmosphere
    {
        public struct Cloud
        {
            public float X, Y, Width, Height, Opacity, SpeedMult;
        }

        public float WindSpeed = GameConfig.Atmosphere.DefaultWindSpeed;
        public float WindTarget = GameConfig.Atmosphere.DefaultWindSpeed;
        public float WindChangeTimer = 0f;
        public float GlobalTime = 0f;

        public Cloud[] Clouds;
        public static readonly int MaxClouds = GameConfig.Atmosphere.MaxClouds;

        public float[] MountainHeights1;
        public float[] MountainHeights2;

        public void InitClouds(int worldSeed, float worldPixelW)
        {
            Clouds = new Cloud[MaxClouds];
            Random rng = new Random(worldSeed + 999);
            for (int i = 0; i < MaxClouds; i++)
            {
                Clouds[i] = new Cloud
                {
                    X = (float)(rng.NextDouble() * worldPixelW),
                    Y = 20f + (float)(rng.NextDouble() * 180f),
                    Width = 80f + (float)(rng.NextDouble() * 120f),
                    Height = 30f + (float)(rng.NextDouble() * 30f),
                    Opacity = 0.3f + (float)(rng.NextDouble() * 0.4f),
                    SpeedMult = 0.8f + (float)(rng.NextDouble() * 0.4f)
                };
            }
        }

        public void InitMountains(int worldSeed, int worldWidth)
        {
            int mtPoints = worldWidth / 2;
            MountainHeights1 = new float[mtPoints];
            MountainHeights2 = new float[mtPoints];
            NoiseGenerator mtNoise = new NoiseGenerator(worldSeed + 500);
            for (int i = 0; i < mtPoints; i++)
            {
                MountainHeights1[i] = 80f + mtNoise.Get1DNoise(i, 0.002f, 4, 0.5f, 2.0f) * 120f;
                MountainHeights2[i] = 40f + mtNoise.Get1DNoise(i + 10000, 0.003f, 3, 0.5f, 2.0f) * 100f;
            }
        }

        public void InitMenuMountains()
        {
            NoiseGenerator mtNoise = new NoiseGenerator(12345);
            int mtPoints = 2100;
            MountainHeights1 = new float[mtPoints];
            MountainHeights2 = new float[mtPoints];
            for (int i = 0; i < mtPoints; i++)
            {
                MountainHeights1[i] = 80f + mtNoise.Get1DNoise(i, 0.002f, 4, 0.5f, 2.0f) * 120f;
                MountainHeights2[i] = 40f + mtNoise.Get1DNoise(i + 10000, 0.003f, 3, 0.5f, 2.0f) * 100f;
            }
        }

        public void Update(float dt)
        {
            GlobalTime += dt;

            WindChangeTimer -= dt;
            if (WindChangeTimer <= 0f)
            {
                WindChangeTimer = GameConfig.Atmosphere.MinWindChangeTime + (float)(new Random((int)(GlobalTime * 1000))).NextDouble() * GameConfig.Atmosphere.WindChangeTimeRange;
                WindTarget = (float)(new Random((int)(GlobalTime * 1000) + 1)).NextDouble() * 2f - 1f;
            }
            WindSpeed = MathHelper.Lerp(WindSpeed, WindTarget, dt * GameConfig.Atmosphere.WindLerpRate);
        }

        public void UpdateClouds(float dt, int worldWidth, int tileSize)
        {
            if (Clouds == null) return;
            float wrapW = worldWidth * tileSize + 400f;
            for (int i = 0; i < MaxClouds; i++)
            {
                Clouds[i].X += WindSpeed * 20f * Clouds[i].SpeedMult * dt;
                if (Clouds[i].X > worldWidth * tileSize + 200f) Clouds[i].X -= wrapW;
                if (Clouds[i].X < -200f) Clouds[i].X += wrapW;
            }
        }
    }
}
