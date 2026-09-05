using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Distant V-formation flocks: a screen-space background layer drawn after the clouds. No world
    /// data at all. Flock X is stored in "parallax space": screenX = X - camX * SkyParallax, so both
    /// Update (motion, edge removal) and DrawSky (placement) only need the camera X.
    /// </summary>
    public partial class CreatureSystem
    {
        private struct SkyFlock
        {
            public bool Active;
            public float X, Y;      // X in parallax space, Y in screen px
            public int Dir;         // +1 right, -1 left
            public int Count;       // 5-9 birds
            public float Speed;     // px/s
        }

        private SkyFlock[] skyFlocks;
        private float[][] skyPhase;
        private float skyTime;          // animation clock
        private float skySpawnTimer;    // next regular flock
        private bool duskFlocksDone;    // this evening's migration already launched
        private float duskSecondTimer;  // countdown to the second migration flock
        private int duskDir;

        private void InitSky()
        {
            skyFlocks = new SkyFlock[GameConfig.Fauna.SkyMaxFlocks];
            skyPhase = new float[GameConfig.Fauna.SkyMaxFlocks][];
            for (int i = 0; i < skyPhase.Length; i++) skyPhase[i] = new float[GameConfig.Fauna.SkyFlockMax + 1];
            ClearSky();
        }

        private void ClearSky()
        {
            for (int i = 0; i < skyFlocks.Length; i++) skyFlocks[i].Active = false;
            skySpawnTimer = Rand(20f, 60f);   // first flock fairly soon after a world starts
            duskFlocksDone = false;
            duskSecondTimer = 0f;
        }

        // --- SIMULATION ---

        private void UpdateSky(float dt, int vpW, int vpH, int sunlightLevel, float windSpeed, float timeOfDay)
        {
            skyTime += dt;

            // Regular daytime schedule
            if (sunlightLevel >= GameConfig.Fauna.SkyMinSunlight)
            {
                skySpawnTimer -= dt;
                if (skySpawnTimer <= 0f)
                {
                    skySpawnTimer = Rand(GameConfig.Fauna.SkyIntervalMin, GameConfig.Fauna.SkyIntervalMax);
                    SpawnSkyFlock(vpW, vpH, RandSign());
                }
            }

            // Dusk migration: two flocks 20 s apart, same heading
            if (timeOfDay >= GameConfig.Fauna.SkyDuskStart && timeOfDay < GameConfig.Fauna.SkyDuskEnd)
            {
                if (!duskFlocksDone)
                {
                    duskFlocksDone = true;
                    duskDir = RandSign();
                    SpawnSkyFlock(vpW, vpH, duskDir);
                    duskSecondTimer = GameConfig.Fauna.SkyDuskGap;
                }
            }
            else if (timeOfDay < GameConfig.Fauna.SkyDuskStart - 1f || timeOfDay > GameConfig.Fauna.SkyDuskEnd + 1f)
                duskFlocksDone = false;
            if (duskSecondTimer > 0f)
            {
                duskSecondTimer -= dt;
                if (duskSecondTimer <= 0f) SpawnSkyFlock(vpW, vpH, duskDir);
            }

            // Motion and removal past the far edge
            float margin = GameConfig.Fauna.SkyEdgeMargin;
            for (int i = 0; i < skyFlocks.Length; i++)
            {
                if (!skyFlocks[i].Active) continue;
                skyFlocks[i].X += skyFlocks[i].Dir * (skyFlocks[i].Speed + windSpeed * GameConfig.Fauna.SkyWindPush) * dt;
                float screenX = skyFlocks[i].X - camX * GameConfig.Fauna.SkyParallax;
                float span = (skyFlocks[i].Count / 2) * 8f;
                if (skyFlocks[i].Dir > 0 && screenX - span > vpW + margin) skyFlocks[i].Active = false;
                else if (skyFlocks[i].Dir < 0 && screenX + span < -margin) skyFlocks[i].Active = false;
            }
        }

        private void SpawnSkyFlock(int vpW, int vpH, int dir)
        {
            int slot = -1;
            for (int i = 0; i < skyFlocks.Length; i++)
                if (!skyFlocks[i].Active) { slot = i; break; }
            if (slot < 0) return;

            float screenX = dir > 0 ? -GameConfig.Fauna.SkyEdgeMargin : vpW + GameConfig.Fauna.SkyEdgeMargin;
            skyFlocks[slot].Active = true;
            skyFlocks[slot].Dir = dir;
            skyFlocks[slot].X = screenX + camX * GameConfig.Fauna.SkyParallax;
            skyFlocks[slot].Y = Rand(vpH * GameConfig.Fauna.SkyBandTop, vpH * GameConfig.Fauna.SkyBandBottom);
            skyFlocks[slot].Count = rng.Next(GameConfig.Fauna.SkyFlockMin, GameConfig.Fauna.SkyFlockMax + 1);
            skyFlocks[slot].Speed = Rand(GameConfig.Fauna.SkySpeedMin, GameConfig.Fauna.SkySpeedMax);
            float[] phase = skyPhase[slot];
            for (int k = 0; k < phase.Length; k++) phase[k] = Rand() * 4f;
        }

        // --- DRAWING ---

        /// <summary>
        /// Distant V formations in screen space; call inside the caller's screen-space batch right after
        /// the clouds. skyBrightness = sunlight / 15. windSpeed is accepted for symmetry with the other
        /// layers; the flocks' wind drift is integrated in Update.
        /// </summary>
        public void DrawSky(SpriteBatch sb, Texture2D pixel, int vpW, int vpH, float skyBrightness, float camX, float windSpeed)
        {
            Color col = CreatureRenderer.Tint(CreatureRenderer.SkyBirdColor, 0.55f + 0.45f * skyBrightness, 0.85f);
            for (int i = 0; i < skyFlocks.Length; i++)
            {
                if (!skyFlocks[i].Active) continue;
                float screenX = skyFlocks[i].X - camX * GameConfig.Fauna.SkyParallax;
                CreatureRenderer.DrawSkyFlock(sb, pixel, screenX, skyFlocks[i].Y, skyFlocks[i].Dir, skyFlocks[i].Count,
                    skyPhase[i], skyTime, vpW, col);
            }
        }
    }
}
