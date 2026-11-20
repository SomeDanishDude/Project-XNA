using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Shared atmospheric state: the global wind (slowly wandering target), a wind FIELD made of travelling gust
    /// fronts on top of it, the cloud layers (far / near / overcast reserve) and the parallax mountain profiles.
    /// SkyRenderer draws all of it; foliage, particles and rain read GetWindAt.
    /// </summary>
    public class Atmosphere
    {
        // --- DATA TYPES ---

        /// <summary>One soft disc of a cloud, relative to the cloud's top-left (Dx, Dy) with radius R.</summary>
        public struct Blob
        {
            public float Dx, Dy, R;
        }

        public struct Cloud
        {
            public float X, Y, Width, Height, Opacity, SpeedMult;
            /// <summary>0 = far (slow, faint), 1 = near, 2 = reserve (near layer, only shown when overcast).</summary>
            public int Layer;
            /// <summary>Discs that make up the puffy body, sorted highest (smallest Dy) first.</summary>
            public Blob[] Blobs;
        }

        /// <summary>A gust front travelling downwind: a bump of extra wind Width px wide centred on X.</summary>
        public struct Gust
        {
            public float X, Speed, Width, Strength, Life;
            /// <summary>Lifetime after which the gust is culled; the bump fades out over the last GustTailFade seconds.</summary>
            public float MaxLife;
        }

        // --- WIND ---
        public float WindSpeed = GameConfig.Atmosphere.DefaultWindSpeed;
        public float WindTarget = GameConfig.Atmosphere.DefaultWindSpeed;
        public float WindChangeTimer = 0f;
        public float GlobalTime = 0f;
        /// <summary>Multiplier on how often gust fronts spawn (weather lowers it during storms = more gusts).</summary>
        public float GustFrequencyMult = 1f;
        /// <summary>Extra strength added to every new gust (weather raises it in storms).</summary>
        public float GustStrengthBonus = 0f;
        /// <summary>Accumulated drift of the overcast deck in px (advanced by wind every Update).</summary>
        public float DeckDrift = 0f;

        private Random rng = new Random(1337);
        private Gust[] gusts = new Gust[GameConfig.Sky.MaxGusts];
        private float gustTimer = 4f;

        /// <summary>Number of live gust fronts (0 .. GameConfig.Sky.MaxGusts).</summary>
        public int GustCount { get; private set; }

        // --- CLOUDS ---
        public Cloud[] Clouds;
        /// <summary>Total cloud count across all layers (far + near + reserve).</summary>
        public static readonly int MaxClouds =
            GameConfig.Sky.FarCloudCount + GameConfig.Sky.NearCloudCount + GameConfig.Sky.ReserveCloudCount;
        private float cloudWrapW = 4000f;

        // --- MOUNTAINS ---
        public float[] MountainHeights1;
        public float[] MountainHeights2;

        // =========================================================
        //  INIT
        // =========================================================

        /// <summary>Builds the cloud layers. Layer order in the array: far, near, reserve.</summary>
        public void InitClouds(int worldSeed, float worldPixelW)
        {
            Clouds = new Cloud[MaxClouds];
            cloudWrapW = worldPixelW + 400f;
            Random crng = new Random(worldSeed + 999);
            int i = 0;
            for (int k = 0; k < GameConfig.Sky.FarCloudCount; k++, i++)
                Clouds[i] = MakeCloud(crng, 0, worldPixelW, 15f, 75f, 60f, 80f, 18f, 12f);
            for (int k = 0; k < GameConfig.Sky.NearCloudCount; k++, i++)
                Clouds[i] = MakeCloud(crng, 1, worldPixelW, 20f, 180f, 80f, 120f, 30f, 30f);
            for (int k = 0; k < GameConfig.Sky.ReserveCloudCount; k++, i++)
                Clouds[i] = MakeCloud(crng, 2, worldPixelW, 10f, 200f, 100f, 140f, 30f, 30f);
        }

        private static Cloud MakeCloud(Random r, int layer, float worldPixelW,
            float yMin, float yRange, float wMin, float wRange, float hMin, float hRange)
        {
            Cloud c = new Cloud();
            c.Layer = layer;
            c.X = (float)(r.NextDouble() * worldPixelW);
            c.Y = yMin + (float)(r.NextDouble() * yRange);
            c.Width = wMin + (float)(r.NextDouble() * wRange);
            c.Height = hMin + (float)(r.NextDouble() * hRange);
            c.Opacity = 0.3f + (float)(r.NextDouble() * 0.4f);
            c.SpeedMult = 0.8f + (float)(r.NextDouble() * 0.4f);

            // 5-8 overlapping discs; sorted so Blobs[0], Blobs[1] are the two highest (they get sun highlights)
            int n = 5 + r.Next(4);
            c.Blobs = new Blob[n];
            for (int b = 0; b < n; b++)
            {
                Blob blob = new Blob();
                blob.Dx = (float)(r.NextDouble() * c.Width);
                blob.Dy = -c.Height * 0.5f + (float)(r.NextDouble() * c.Height * 0.8f);
                blob.R = c.Height * (0.45f + 0.45f * (float)r.NextDouble());
                c.Blobs[b] = blob;
            }
            for (int a = 1; a < n; a++)
            {
                Blob key = c.Blobs[a];
                int j = a - 1;
                while (j >= 0 && c.Blobs[j].Dy > key.Dy) { c.Blobs[j + 1] = c.Blobs[j]; j--; }
                c.Blobs[j + 1] = key;
            }
            return c;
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

        /// <summary>Menu backdrop: fixed-seed mountains, plus clouds if no world has initialised them yet.</summary>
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
            if (Clouds == null)
                InitClouds(12345, mtPoints * 8f);
        }

        // =========================================================
        //  WIND FIELD
        // =========================================================

        /// <summary>
        /// Wind at a world X position (px), positive blowing right: the global wind, a low ripple that travels
        /// downwind, plus the bump of every gust front passing over that point. Clamped to +/- WindClamp.
        /// </summary>
        public float GetWindAt(float worldX)
        {
            float dir = WindSpeed >= 0f ? 1f : -1f;
            float w = WindSpeed + GameConfig.Sky.WindRippleAmp *
                (float)Math.Sin(worldX * GameConfig.Sky.WindRippleFreq - GlobalTime * GameConfig.Sky.WindRippleSpeed * dir);
            int n = GustCount;
            for (int i = 0; i < n; i++)
            {
                float d = Math.Abs(worldX - gusts[i].X) / gusts[i].Width;
                if (d < 1f)
                {
                    float b = 1f - d * d;
                    float fade = MathHelper.Clamp((gusts[i].MaxLife - gusts[i].Life) / GameConfig.Sky.GustTailFade, 0f, 1f);
                    w += gusts[i].Strength * b * b * fade * (gusts[i].Speed >= 0f ? 1f : -1f);
                }
            }
            return MathHelper.Clamp(w, -GameConfig.Sky.WindClamp, GameConfig.Sky.WindClamp);
        }

        /// <summary>Legacy update (menus): wanders the global wind, ages existing gusts, spawns none.</summary>
        public void Update(float dt)
        {
            UpdateWind(dt);
            AdvanceGusts(dt, 0f, float.PositiveInfinity);
        }

        /// <summary>Full update: global wind plus gust fronts spawned just outside the visible area and culled past it.</summary>
        public void Update(float dt, float camX, float halfViewW)
        {
            UpdateWind(dt);
            AdvanceGusts(dt, camX, halfViewW);

            gustTimer -= dt;
            if (gustTimer <= 0f)
            {
                float windAbs = Math.Abs(WindSpeed);
                gustTimer = MathHelper.Lerp(GameConfig.Sky.GustIntervalCalm, GameConfig.Sky.GustIntervalWindy, Math.Min(windAbs, 1f))
                    * (0.7f + 0.6f * (float)rng.NextDouble()) * GustFrequencyMult;
                if (GustCount < gusts.Length && windAbs > GameConfig.Sky.GustMinWind)
                    SpawnGust(camX, halfViewW);
            }
        }

        /// <summary>Spawns a gust front just off the upwind edge of the view (also used by the debug key).</summary>
        public void SpawnGust(float camX, float halfViewW)
        {
            if (GustCount >= gusts.Length) return;
            float windAbs = Math.Abs(WindSpeed);
            float dir = WindSpeed >= 0f ? 1f : -1f;
            Gust g = new Gust();
            g.Width = GameConfig.Sky.GustMinWidth + GameConfig.Sky.GustWidthRange * (float)rng.NextDouble();
            g.X = camX - dir * (halfViewW + g.Width);
            g.Speed = dir * (GameConfig.Sky.GustBaseSpeed + GameConfig.Sky.GustWindSpeed * windAbs);
            g.Strength = GameConfig.Sky.GustBaseStrength + GameConfig.Sky.GustWindStrength * windAbs + GustStrengthBonus;
            g.Life = 0f;
            // long enough to cross the whole view (spawn point to the far cull line) plus the tail fade
            float travel = 2f * halfViewW + 2.5f * g.Width;
            float crossTime = float.IsInfinity(travel) ? GameConfig.Sky.GustMaxLife : travel / Math.Abs(g.Speed);
            g.MaxLife = Math.Max(GameConfig.Sky.GustMaxLife, crossTime + GameConfig.Sky.GustTailFade);
            gusts[GustCount] = g;
            GustCount++;
        }

        private void UpdateWind(float dt)
        {
            GlobalTime += dt;

            WindChangeTimer -= dt;
            if (WindChangeTimer <= 0f)
            {
                WindChangeTimer = GameConfig.Atmosphere.MinWindChangeTime + (float)rng.NextDouble() * GameConfig.Atmosphere.WindChangeTimeRange;
                WindTarget = (float)rng.NextDouble() * 2f - 1f;
            }
            WindSpeed = MathHelper.Lerp(WindSpeed, WindTarget, dt * GameConfig.Atmosphere.WindLerpRate);
            DeckDrift += WindSpeed * GameConfig.Sky.DeckDriftSpeed * dt;
        }

        private void AdvanceGusts(float dt, float camX, float halfViewW)
        {
            for (int i = GustCount - 1; i >= 0; i--)
            {
                gusts[i].X += gusts[i].Speed * dt;
                gusts[i].Life += dt;
                float dir = gusts[i].Speed >= 0f ? 1f : -1f;
                bool passed = dir * (gusts[i].X - camX) > halfViewW + gusts[i].Width * 1.5f;
                if (passed || gusts[i].Life > gusts[i].MaxLife)
                {
                    GustCount--;
                    gusts[i] = gusts[GustCount];
                }
            }
        }

        // =========================================================
        //  CLOUDS
        // =========================================================

        public void UpdateClouds(float dt, int worldWidth, int tileSize)
        {
            cloudWrapW = worldWidth * tileSize + 400f;
            UpdateClouds(dt);
        }

        /// <summary>Drifts every cloud with the wind (never fully still, always downwind); far clouds move at half speed.</summary>
        public void UpdateClouds(float dt)
        {
            if (Clouds == null) return;
            float dir = WindSpeed >= 0f ? 1f : -1f;
            float drift = (WindSpeed * GameConfig.Sky.CloudWindDrift + GameConfig.Sky.CloudBaseDrift * dir) * dt;
            float maxX = cloudWrapW - 200f;
            for (int i = 0; i < Clouds.Length; i++)
            {
                float v = drift * Clouds[i].SpeedMult;
                if (Clouds[i].Layer == 0) v *= 0.5f;
                Clouds[i].X += v;
                if (Clouds[i].X > maxX) Clouds[i].X -= cloudWrapW;
                if (Clouds[i].X < -200f) Clouds[i].X += cloudWrapW;
            }
        }
    }
}
