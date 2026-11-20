using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public enum WeatherState { Clear, Overcast, Rain, Storm }

    /// <summary>
    /// Weather episodes that change the mood of the whole world over minutes:
    /// Clear -> Overcast -> Rain -> Storm and back, with smooth Intensity / CloudCover scalars
    /// that the sky, clouds and lighting read, wind-blown rain streaks that splash on the ground
    /// and are sheltered by canopies, lightning bolts with a screen flash, and a rainbow after
    /// a shower. The sunlight penalty changes only on state entry so the world light array is
    /// never recomputed per frame.
    ///
    /// Call order per frame: Update -> (integrator applies GetEffectiveSunlight) -> UpdateRain ->
    /// DrawSky (screen space, after clouds) -> DrawWorld (camera space, after mist / particles) ->
    /// DrawScreenOverlay (HUD batch, before the HUD).
    /// </summary>
    public class WeatherSystem
    {
        // =========================================================
        // TYPES
        // =========================================================

        private struct RainDrop
        {
            public Vector2 Pos;      // world px (head of the streak)
            public Vector2 Vel;      // world px / s
            public float Len;        // streak length in world px
            public int LastTileY;    // tile row last evaluated for canopy shelter
        }

        private struct Splash
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
        }

        private struct BoltSegment
        {
            public Vector2 A;
            public Vector2 B;
            public bool IsBranch;
        }

        // =========================================================
        // PUBLIC STATE
        // =========================================================

        public WeatherState State = WeatherState.Clear;
        /// <summary>Smooth 0..1 "how bad is the weather" scalar (0 clear, 0.35 overcast, 0.7 rain, 1 storm).</summary>
        public float Intensity = 0f;
        /// <summary>Smooth 0..1 cloud coverage (Clear ~0.3).</summary>
        public float CloudCover = GameConfig.Weather.ClearCloudCover;
        /// <summary>Whole-sky brightness multiplier for the screen-space layers.</summary>
        public float SkyDim { get { return 1f - GameConfig.Weather.SkyDimPerIntensity * Intensity; } }
        /// <summary>Sunlight levels removed by the weather (0..3). Changes ONLY on state entry.</summary>
        public int SunlightPenalty = 0;
        /// <summary>Seconds since rain ended, counting down from RecentRainSeconds (0 = no recent rain).</summary>
        public float RecentRainTimer = 0f;
        public bool IsRaining { get { return State == WeatherState.Rain || State == WeatherState.Storm; } }
        public int DropCount { get { return dropCount; } }
        public int SplashCount { get { return splashCount; } }
        /// <summary>Seconds left in the current state (debug overlay).</summary>
        public float StateTimeLeft { get { return stateTimer; } }
        public float FlashAlpha { get { return flashAlpha; } }
        public bool BoltActive { get { return boltLife > 0f; } }
        /// <summary>Seconds left in the post-shower rainbow window (debug overlay; 0 = none).</summary>
        public float RainbowTimer { get { return rainbowTimer; } }
        /// <summary>Set false to hide splashes (the "fewer moving bits" settings toggle); streaks are unaffected.</summary>
        public bool SplashesEnabled = true;

        // =========================================================
        // PRIVATE STATE
        // =========================================================

        private Random rng;

        // state machine
        private float stateTimer;
        private bool taperingAfterRain;      // Overcast entered from rain: short, then always Clear
        private float intensityTarget;
        private float cloudTarget;
        private float rainbowTimer;          // armed on Clear entry after a shower; independent of the mist's RecentRainTimer

        // wind coupling
        private bool windCouplingPending;    // entry effects that need the Atmosphere reference
        private float desiredWindStrength;   // minimum |WindTarget| enforced while raining
        private bool gustMultOverridden;

        // rain
        private RainDrop[] drops = new RainDrop[GameConfig.Weather.MaxDrops];
        private int dropCount;
        private float spawnAccumulator;
        /// <summary>1 at zoom >= 1, 1/zoom below it: keeps streaks at least one screen pixel wide when zoomed out.</summary>
        private float worldScale = 1f;

        // splashes
        private Splash[] splashes = new Splash[GameConfig.Weather.MaxSplashes];
        private int splashCount;

        // lightning
        private float lightningTimer;
        private float flashAlpha;
        private float flickerDelay;           // > 0 while a second flicker is scheduled
        private float boltLife;
        private BoltSegment[] boltSegs = new BoltSegment[GameConfig.Weather.BoltMaxSegments + 2 * GameConfig.Weather.BranchSegments + 2];
        private int boltSegCount;
        private int boltVpW = 1280, boltVpH = 720;   // viewport the bolt was built for
        private int lastVpW = 1280, lastVpH = 720;   // last viewport seen by DrawSky

        // rainbow (outer to inner)
        private static readonly Color[] rainbowBands = new Color[]
        {
            new Color(255, 60, 60), new Color(255, 150, 40), new Color(250, 230, 60),
            new Color(60, 200, 80), new Color(60, 120, 255), new Color(140, 60, 220)
        };

        // =========================================================
        // CONSTRUCTION / RESET
        // =========================================================

        public WeatherSystem(int seed)
        {
            rng = new Random(seed ^ 0x57EA7);
            Reset();
        }

        /// <summary>Back to Clear with a fresh (short) timer; clears drops, splashes and lightning. Use on world start/load.</summary>
        public void Reset()
        {
            State = WeatherState.Clear;
            stateTimer = RandomRange(GameConfig.Weather.StartMinDuration, GameConfig.Weather.StartMaxDuration);
            taperingAfterRain = false;
            Intensity = GameConfig.Weather.ClearIntensity;
            CloudCover = GameConfig.Weather.ClearCloudCover;
            intensityTarget = GameConfig.Weather.ClearIntensity;
            cloudTarget = GameConfig.Weather.ClearCloudCover;
            SunlightPenalty = GameConfig.Weather.ClearSunlightPenalty;
            RecentRainTimer = 0f;
            rainbowTimer = 0f;
            desiredWindStrength = 0f;
            windCouplingPending = true;       // lets Update restore GustFrequencyMult if it was overridden
            dropCount = 0;
            splashCount = 0;
            spawnAccumulator = 0f;
            lightningTimer = 0f;
            flashAlpha = 0f;
            flickerDelay = 0f;
            boltLife = 0f;
            boltSegCount = 0;
        }

        /// <summary>Debug: advance to the next state immediately (Clear -> Overcast -> Rain -> Storm -> Clear).</summary>
        public void CycleState()
        {
            switch (State)
            {
                case WeatherState.Clear: EnterState(WeatherState.Overcast); break;
                case WeatherState.Overcast: taperingAfterRain = false; EnterState(WeatherState.Rain); break;
                case WeatherState.Rain: EnterState(WeatherState.Storm); break;
                default: EnterState(WeatherState.Clear); break;
            }
        }

        // =========================================================
        // STATE MACHINE
        // =========================================================

        /// <summary>State machine, target lerps, wind coupling, lightning scheduling. Call once per frame after dayNight.Update.</summary>
        public void Update(float dt, DayNightCycle dn, Atmosphere atmo)
        {
            // --- TIMERS / TRANSITIONS ---
            stateTimer -= dt;
            if (stateTimer <= 0f)
                EnterState(PickNextState());

            if (RecentRainTimer > 0f)
            {
                RecentRainTimer -= dt;
                if (RecentRainTimer < 0f) RecentRainTimer = 0f;
            }
            if (rainbowTimer > 0f)
            {
                rainbowTimer -= dt;
                if (rainbowTimer < 0f) rainbowTimer = 0f;
            }

            // --- SMOOTH SCALARS (linear approach so a full ramp takes a predictable ~12 s) ---
            Intensity = MoveToward(Intensity, intensityTarget, GameConfig.Weather.IntensityRampPerSecond * dt);
            CloudCover = MoveToward(CloudCover, cloudTarget, GameConfig.Weather.CloudCoverRampPerSecond * dt);

            // --- WIND COUPLING ---
            if (atmo != null)
            {
                if (windCouplingPending)
                {
                    windCouplingPending = false;
                    ApplyWindEntry(atmo);
                }
                if (IsRaining && desiredWindStrength > 0f)
                {
                    // Atmosphere keeps re-rolling its own WindTarget; enforce a strength floor but keep its direction
                    // so the rain still slants both ways across a long shower.
                    if (Math.Abs(atmo.WindTarget) < desiredWindStrength)
                    {
                        float sign = atmo.WindTarget != 0f ? Math.Sign(atmo.WindTarget)
                                   : (atmo.WindSpeed != 0f ? Math.Sign(atmo.WindSpeed) : 1f);
                        atmo.WindTarget = sign * desiredWindStrength;
                    }
                }
                if (State != WeatherState.Storm && gustMultOverridden)
                {
                    atmo.GustFrequencyMult = 1f;
                    gustMultOverridden = false;
                }
            }

            // --- LIGHTNING ---
            UpdateLightning(dt);
        }

        /// <summary>Effective sunlight after the weather penalty (never below GameConfig.DayNight.NightSunlight).</summary>
        public int GetEffectiveSunlight(int baseSunlight)
        {
            return Math.Max(GameConfig.DayNight.NightSunlight, baseSunlight - SunlightPenalty);
        }

        private WeatherState PickNextState()
        {
            switch (State)
            {
                case WeatherState.Clear:
                    return WeatherState.Overcast;
                case WeatherState.Overcast:
                    if (taperingAfterRain) return WeatherState.Clear;
                    return rng.NextDouble() < GameConfig.Weather.OvercastToRainChance ? WeatherState.Rain : WeatherState.Clear;
                case WeatherState.Rain:
                    return rng.NextDouble() < GameConfig.Weather.RainToStormChance ? WeatherState.Storm : WeatherState.Overcast;
                default: // Storm
                    return WeatherState.Rain;
            }
        }

        /// <summary>Applies every on-entry effect: timer, targets, sunlight penalty, rain memory, lightning schedule.</summary>
        private void EnterState(WeatherState next)
        {
            WeatherState prev = State;
            bool wasRaining = prev == WeatherState.Rain || prev == WeatherState.Storm;
            State = next;
            bool nowRaining = IsRaining;

            if (wasRaining && !nowRaining)
                RecentRainTimer = GameConfig.Weather.RecentRainSeconds;

            // The rainbow gets its own window that starts when the sky actually clears (the mandatory
            // Overcast taper would otherwise eat most of RecentRainTimer before the sun can come out).
            if (next == WeatherState.Clear && (wasRaining || RecentRainTimer > 0f))
                rainbowTimer = GameConfig.Weather.RainbowSeconds;
            else if (nowRaining)
                rainbowTimer = 0f;

            switch (next)
            {
                case WeatherState.Clear:
                    stateTimer = RandomRange(GameConfig.Weather.ClearMinDuration, GameConfig.Weather.ClearMaxDuration);
                    intensityTarget = GameConfig.Weather.ClearIntensity;
                    cloudTarget = GameConfig.Weather.ClearCloudCover;
                    SunlightPenalty = GameConfig.Weather.ClearSunlightPenalty;
                    taperingAfterRain = false;
                    desiredWindStrength = 0f;
                    break;

                case WeatherState.Overcast:
                    taperingAfterRain = wasRaining;
                    stateTimer = taperingAfterRain
                        ? RandomRange(GameConfig.Weather.TaperMinDuration, GameConfig.Weather.TaperMaxDuration)
                        : RandomRange(GameConfig.Weather.OvercastMinDuration, GameConfig.Weather.OvercastMaxDuration);
                    intensityTarget = GameConfig.Weather.OvercastIntensity;
                    cloudTarget = GameConfig.Weather.OvercastCloudCover;
                    SunlightPenalty = GameConfig.Weather.OvercastSunlightPenalty;
                    desiredWindStrength = 0f;
                    break;

                case WeatherState.Rain:
                    stateTimer = RandomRange(GameConfig.Weather.RainMinDuration, GameConfig.Weather.RainMaxDuration);
                    intensityTarget = GameConfig.Weather.RainIntensity;
                    cloudTarget = GameConfig.Weather.RainCloudCover;
                    SunlightPenalty = GameConfig.Weather.RainSunlightPenalty;
                    taperingAfterRain = false;
                    desiredWindStrength = RandomRange(GameConfig.Weather.RainWindMin, GameConfig.Weather.RainWindMin + GameConfig.Weather.RainWindRange);
                    break;

                default: // Storm
                    stateTimer = RandomRange(GameConfig.Weather.StormMinDuration, GameConfig.Weather.StormMaxDuration);
                    intensityTarget = GameConfig.Weather.StormIntensity;
                    cloudTarget = GameConfig.Weather.StormCloudCover;
                    SunlightPenalty = GameConfig.Weather.StormSunlightPenalty;
                    taperingAfterRain = false;
                    desiredWindStrength = RandomRange(GameConfig.Weather.StormWindMin, GameConfig.Weather.StormWindMin + GameConfig.Weather.StormWindRange);
                    lightningTimer = RandomRange(GameConfig.Weather.FirstLightningDelayMin, GameConfig.Weather.FirstLightningDelayMax);
                    break;
            }

            // Wind changes need the Atmosphere reference, which only Update has (CycleState has none).
            windCouplingPending = true;
        }

        /// <summary>One-shot wind effects on state entry: a fresh gust target in the current direction, storm gust rate.</summary>
        private void ApplyWindEntry(Atmosphere atmo)
        {
            if (IsRaining)
            {
                float sign = atmo.WindSpeed != 0f ? Math.Sign(atmo.WindSpeed) : (rng.NextDouble() < 0.5 ? -1f : 1f);
                atmo.WindTarget = sign * desiredWindStrength;
            }
            if (State == WeatherState.Storm)
            {
                atmo.GustFrequencyMult = GameConfig.Weather.StormGustFrequencyMult;
                gustMultOverridden = true;
            }
            else if (gustMultOverridden)
            {
                atmo.GustFrequencyMult = 1f;
                gustMultOverridden = false;
            }
        }

        // =========================================================
        // LIGHTNING
        // =========================================================

        private void UpdateLightning(float dt)
        {
            // scheduling (storms only)
            if (State == WeatherState.Storm)
            {
                lightningTimer -= dt;
                if (lightningTimer <= 0f)
                {
                    FireLightning();
                    lightningTimer = RandomRange(GameConfig.Weather.LightningMinInterval, GameConfig.Weather.LightningMaxInterval);
                }
            }

            // flash decay + second flicker
            if (flashAlpha > 0f)
            {
                flashAlpha -= GameConfig.Weather.FlashDecayPerSecond * dt;
                if (flashAlpha < 0f) flashAlpha = 0f;
            }
            if (flickerDelay > 0f)
            {
                flickerDelay -= dt;
                if (flickerDelay <= 0f)
                {
                    flickerDelay = 0f;
                    if (flashAlpha < GameConfig.Weather.SecondFlickerAlpha) flashAlpha = GameConfig.Weather.SecondFlickerAlpha;
                    if (boltLife < GameConfig.Weather.BoltFlickerLife) boltLife = GameConfig.Weather.BoltFlickerLife;
                }
            }
            if (boltLife > 0f)
            {
                boltLife -= dt;
                if (boltLife < 0f) boltLife = 0f;
            }
        }

        /// <summary>Builds a jagged bolt in the last known viewport's pixel space and starts the flash.</summary>
        private void FireLightning()
        {
            flashAlpha = GameConfig.Weather.FlashAlpha;
            flickerDelay = GameConfig.Weather.SecondFlickerDelay;
            boltLife = GameConfig.Weather.BoltLife;
            boltVpW = lastVpW;
            boltVpH = lastVpH;
            boltSegCount = 0;

            int segments = rng.Next(GameConfig.Weather.BoltMinSegments, GameConfig.Weather.BoltMaxSegments + 1);
            float stepY = boltVpH * GameConfig.Weather.BoltHeightFraction / segments;
            Vector2 p = new Vector2(boltVpW * (GameConfig.Weather.BoltStartXMin + GameConfig.Weather.BoltStartXRange * (float)rng.NextDouble()), -10f);

            for (int i = 0; i < segments; i++)
            {
                Vector2 q = new Vector2(p.X + ((float)rng.NextDouble() - 0.5f) * GameConfig.Weather.BoltJitterX, p.Y + stepY);
                AddBoltSegment(p, q, false);

                // side branches part-way down
                if ((i == 4 || i == 7) && rng.NextDouble() < GameConfig.Weather.BranchChance)
                {
                    float dir = rng.NextDouble() < 0.5 ? -1f : 1f;
                    Vector2 b = q;
                    for (int j = 0; j < GameConfig.Weather.BranchSegments; j++)
                    {
                        Vector2 c = new Vector2(
                            b.X + dir * (GameConfig.Weather.BranchStepXMin + GameConfig.Weather.BranchStepXRange * (float)rng.NextDouble()),
                            b.Y + GameConfig.Weather.BranchStepY);
                        AddBoltSegment(b, c, true);
                        b = c;
                    }
                }
                p = q;
            }
        }

        private void AddBoltSegment(Vector2 a, Vector2 b, bool branch)
        {
            if (boltSegCount >= boltSegs.Length) return;
            boltSegs[boltSegCount].A = a;
            boltSegs[boltSegCount].B = b;
            boltSegs[boltSegCount].IsBranch = branch;
            boltSegCount++;
        }

        // =========================================================
        // RAIN SIMULATION
        // =========================================================

        /// <summary>
        /// Rain drops + splashes living only around the camera. camPos is world px (camera centre),
        /// half sizes in world px. Drops never spawn or survive below the surface line.
        /// </summary>
        public void UpdateRain(float dt, World world, Vector2 camPos, float halfViewW, float halfViewH, Atmosphere atmo)
        {
            if (world == null) return;
            int ts = world.TileSize;
            if (dt > GameConfig.Weather.RainMaxFrameDt) dt = GameConfig.Weather.RainMaxFrameDt;

            // zoom estimate from the last viewport width: at zoom < 1 streaks are drawn wider/longer in world px
            float zoomEst = halfViewW > 0f ? lastVpW / (2f * halfViewW) : 1f;
            worldScale = zoomEst < 1f && zoomEst > 0.01f ? 1f / zoomEst : 1f;

            // --- SPAWNING ---
            float rate = 0f;
            if (Intensity >= GameConfig.Weather.SpawnIntensityThreshold)
            {
                rate = GameConfig.Weather.SpawnPerSecondPerIntensity * Intensity;
                if (State == WeatherState.Storm) rate += GameConfig.Weather.StormExtraSpawnPerSecond;
                float widthScale = (2f * halfViewW + GameConfig.Weather.SpawnMarginX) / GameConfig.Weather.SpawnReferenceWidth;
                rate *= MathHelper.Clamp(widthScale, GameConfig.Weather.SpawnWidthScaleMin, GameConfig.Weather.SpawnWidthScaleMax);
            }

            if (rate > 0f)
            {
                spawnAccumulator += rate * dt;
                if (spawnAccumulator > GameConfig.Weather.MaxSpawnsPerFrame) spawnAccumulator = GameConfig.Weather.MaxSpawnsPerFrame;
                float spawnY = camPos.Y - halfViewH - GameConfig.Weather.SpawnAboveView;
                float len = State == WeatherState.Storm
                    ? GameConfig.Weather.StormDropLength
                    : GameConfig.Weather.DropLengthBase + GameConfig.Weather.DropLengthPerIntensity * Intensity;

                while (spawnAccumulator >= 1f && dropCount < drops.Length)
                {
                    spawnAccumulator -= 1f;
                    float x = camPos.X + ((float)rng.NextDouble() - 0.5f) * (2f * halfViewW + GameConfig.Weather.SpawnMarginX);
                    int tx = (int)Math.Floor(x / ts);
                    int ty = (int)Math.Floor(spawnY / ts);
                    // never inside the earth (caves, mines) and never inside a block
                    if (ty >= world.GetSurfaceHeight(tx)) continue;
                    if (world.GetTile(tx, ty) != BlockID.Air) continue;

                    float wind = atmo != null ? atmo.GetWindAt(x) : 0f;
                    drops[dropCount].Pos = new Vector2(x, spawnY);
                    drops[dropCount].Vel = new Vector2(wind * GameConfig.Weather.DropWindFactor,
                        GameConfig.Weather.DropFallSpeedMin + GameConfig.Weather.DropFallSpeedRange * (float)rng.NextDouble());
                    drops[dropCount].Len = len;
                    drops[dropCount].LastTileY = ty;
                    dropCount++;
                }
            }
            else
            {
                spawnAccumulator = 0f;
            }

            // --- DROP MOVEMENT / COLLISION ---
            float cullX = halfViewW + GameConfig.Weather.CullMarginX;
            float cullBottom = camPos.Y + halfViewH + GameConfig.Weather.CullMarginY;
            float windFollow = Math.Min(1f, GameConfig.Weather.DropWindFollowRate * dt);

            for (int i = dropCount - 1; i >= 0; i--)
            {
                if (atmo != null)
                {
                    float wind = atmo.GetWindAt(drops[i].Pos.X) * GameConfig.Weather.DropWindFactor;
                    drops[i].Vel.X += (wind - drops[i].Vel.X) * windFollow;
                }

                // Sub-step so a drop never moves more than DropMaxStepPx between tile checks: at 420-500 px/s a
                // single hitch frame would otherwise carry it straight through a 1-tile platform or roof.
                float maxStep = GameConfig.Weather.DropMaxStepPx / Math.Max(1f, drops[i].Vel.Y);
                float remaining = dt;
                bool dead = false;
                while (remaining > 0f && !dead)
                {
                    float step = remaining < maxStep ? remaining : maxStep;
                    remaining -= step;
                    dead = AdvanceDrop(i, step, world, ts, camPos, cullX, cullBottom);
                }
                if (dead) RemoveDrop(i);
            }

            // --- SPLASHES ---
            for (int i = splashCount - 1; i >= 0; i--)
            {
                splashes[i].Life -= dt;
                if (splashes[i].Life <= 0f)
                {
                    splashCount--;
                    splashes[i] = splashes[splashCount];
                    continue;
                }
                splashes[i].Vel.Y += GameConfig.Weather.SplashGravity * dt;
                splashes[i].Pos.X += splashes[i].Vel.X * dt;
                splashes[i].Pos.Y += splashes[i].Vel.Y * dt;
            }
        }

        /// <summary>Moves drop i by one sub-step and resolves culling / ground hit / underground / canopy. Returns true if the drop is finished.</summary>
        private bool AdvanceDrop(int i, float step, World world, int ts, Vector2 camPos, float cullX, float cullBottom)
        {
            drops[i].Pos.X += drops[i].Vel.X * step;
            drops[i].Pos.Y += drops[i].Vel.Y * step;

            Vector2 pos = drops[i].Pos;
            if (pos.Y > cullBottom || Math.Abs(pos.X - camPos.X) > cullX)
                return true;

            int tx = (int)Math.Floor(pos.X / ts);
            int ty = (int)Math.Floor(pos.Y / ts);
            int id = world.GetTile(tx, ty);

            if (BlockProperties.IsBlockSolid(id))
            {
                SpawnSplash(new Vector2(pos.X, ty * ts));
                return true;
            }
            if (ty >= world.GetSurfaceHeight(tx))
                return true;   // drifted under an overhang / into a cave mouth: vanish quietly

            if (ty != drops[i].LastTileY)
            {
                drops[i].LastTileY = ty;
                if (id == BlockID.Leaves && rng.NextDouble() < GameConfig.Weather.LeafShelterChance)
                    return true;
            }
            return false;
        }

        private void RemoveDrop(int i)
        {
            dropCount--;
            drops[i] = drops[dropCount];
        }

        private void SpawnSplash(Vector2 at)
        {
            if (!SplashesEnabled) return;
            for (int k = 0; k < GameConfig.Weather.SplashesPerHit && splashCount < splashes.Length; k++)
            {
                splashes[splashCount].Pos = at;
                splashes[splashCount].Vel = new Vector2(
                    ((float)rng.NextDouble() - 0.5f) * GameConfig.Weather.SplashVelX,
                    -(GameConfig.Weather.SplashVelYMin + GameConfig.Weather.SplashVelYRange * (float)rng.NextDouble()));
                splashes[splashCount].Life = GameConfig.Weather.SplashLife;
                splashCount++;
            }
        }

        // =========================================================
        // DRAWING
        // =========================================================

        /// <summary>
        /// Lightning bolt + rainbow, screen space; call INSIDE an already-begun AlphaBlend screen-space batch,
        /// after the clouds so the terrain later hides the lower part of the rainbow.
        /// </summary>
        public void DrawSky(SpriteBatch sb, Texture2D pixel, Texture2D circle, int vpW, int vpH, Vector2 sunScreenPos, float sunElevation, bool sunVisible)
        {
            lastVpW = vpW;
            lastVpH = vpH;

            DrawRainbow(sb, pixel, vpW, vpH, sunScreenPos, sunElevation, sunVisible);
            DrawBolt(sb, pixel, circle, vpW, vpH);
        }

        private void DrawBolt(SpriteBatch sb, Texture2D pixel, Texture2D circle, int vpW, int vpH)
        {
            if (boltLife <= 0f || boltSegCount == 0) return;

            float boltAlpha = MathHelper.Clamp(boltLife / GameConfig.Weather.BoltLife, 0f, 1f);
            float sx = boltVpW > 0 ? vpW / (float)boltVpW : 1f;
            float sy = boltVpH > 0 ? vpH / (float)boltVpH : 1f;

            // cloud-lit glow where the bolt leaves the cloud deck
            if (circle != null)
            {
                Vector2 origin = new Vector2(boltSegs[0].A.X * sx, boltSegs[0].A.Y * sy);
                DrawUtil.DrawCircle(sb, circle, origin.X, origin.Y, GameConfig.Weather.BoltOriginGlowRadius,
                    GameConfig.Weather.BoltGlowColor * (GameConfig.Weather.BoltOriginGlowAlpha * boltAlpha));
            }

            Color glow = GameConfig.Weather.BoltGlowColor * (GameConfig.Weather.BoltGlowAlpha * boltAlpha);
            Color core = Color.White * boltAlpha;

            // wide soft pass first so the cores sit on top
            for (int i = 0; i < boltSegCount; i++)
            {
                Vector2 a = new Vector2(boltSegs[i].A.X * sx, boltSegs[i].A.Y * sy);
                Vector2 b = new Vector2(boltSegs[i].B.X * sx, boltSegs[i].B.Y * sy);
                float w = boltSegs[i].IsBranch ? GameConfig.Weather.BranchGlowWidth : GameConfig.Weather.BoltGlowWidth;
                DrawUtil.DrawLine(sb, pixel, a, b, w, glow);
            }
            for (int i = 0; i < boltSegCount; i++)
            {
                Vector2 a = new Vector2(boltSegs[i].A.X * sx, boltSegs[i].A.Y * sy);
                Vector2 b = new Vector2(boltSegs[i].B.X * sx, boltSegs[i].B.Y * sy);
                float w = boltSegs[i].IsBranch ? GameConfig.Weather.BranchCoreWidth : GameConfig.Weather.BoltCoreWidth;
                DrawUtil.DrawLine(sb, pixel, a, b, w, core);
            }
        }

        private void DrawRainbow(SpriteBatch sb, Texture2D pixel, int vpW, int vpH, Vector2 sunScreenPos, float sunElevation, bool sunVisible)
        {
            if (!GameConfig.Weather.RainbowEnabled) return;
            if (State != WeatherState.Clear || !sunVisible || rainbowTimer <= 0f) return;
            if (sunElevation <= GameConfig.Weather.RainbowMinSunElevation || sunElevation >= GameConfig.Weather.RainbowMaxSunElevation) return;
            if (Intensity >= GameConfig.Weather.RainbowMaxIntensity) return;

            float strength = Math.Min(1f, rainbowTimer / GameConfig.Weather.RainbowFadeSeconds);
            strength *= MathHelper.Clamp((GameConfig.Weather.RainbowCloudCoverStart - CloudCover) / GameConfig.Weather.RainbowCloudCoverRange, 0f, 1f);
            strength *= 1f - Intensity / GameConfig.Weather.RainbowMaxIntensity;
            if (strength <= 0.01f) return;

            // anti-solar arc: opposite side of the screen from the sun, centred just below the horizon line
            float cx = vpW - sunScreenPos.X;
            float cy = vpH * GameConfig.Weather.RainbowCenterYFraction;
            float outerR = vpH * GameConfig.Weather.RainbowRadiusFraction;
            float bandW = GameConfig.Weather.RainbowBandWidth;
            float step = GameConfig.Weather.RainbowAngleStep;
            float a0 = GameConfig.Weather.RainbowAngleMargin;
            float a1 = MathHelper.Pi - GameConfig.Weather.RainbowAngleMargin;

            for (int b = 0; b < rainbowBands.Length; b++)
            {
                float r = outerR - b * bandW;
                Color c = rainbowBands[b] * (GameConfig.Weather.RainbowAlpha * strength);
                Vector2 prev = new Vector2(cx + (float)Math.Cos(a0) * r, cy - (float)Math.Sin(a0) * r);
                for (float a = a0 + step; a <= a1 + 0.0001f; a += step)
                {
                    Vector2 cur = new Vector2(cx + (float)Math.Cos(a) * r, cy - (float)Math.Sin(a) * r);
                    DrawUtil.DrawLine(sb, pixel, prev, cur, bandW + 0.5f, c);
                    prev = cur;
                }
            }
        }

        /// <summary>Rain streaks + splashes, world space; call INSIDE the camera-space AlphaBlend batch.</summary>
        public void DrawWorld(SpriteBatch sb, Texture2D pixel, World world)
        {
            if (dropCount == 0 && splashCount == 0) return;
            if (world == null) return;
            int ts = world.TileSize;
            float thickness = worldScale;
            int splashSize = worldScale > 1.5f ? 2 : 1;

            // Blend the streak colour by Intensity rather than State so the Rain <-> Storm switch (and the
            // few seconds of drops that outlive the Rain state) ramp as smoothly as the sky does.
            float stormT = MathHelper.Clamp(
                (Intensity - GameConfig.Weather.RainIntensity) / (GameConfig.Weather.StormIntensity - GameConfig.Weather.RainIntensity), 0f, 1f);
            Color baseColor = Color.Lerp(
                GameConfig.Weather.RainColor * GameConfig.Weather.RainAlpha,
                GameConfig.Weather.StormRainColor * GameConfig.Weather.StormRainAlpha, stormT);

            // --- STREAKS (tail trails behind the falling head) ---
            for (int i = 0; i < dropCount; i++)
            {
                Vector2 pos = drops[i].Pos;
                Vector2 vel = drops[i].Vel;
                float speed = vel.Length();
                if (speed < 0.001f) continue;
                Vector2 tail = pos - vel * (drops[i].Len * worldScale / speed);

                int tx = (int)Math.Floor(pos.X / ts);
                int ty = (int)Math.Floor(pos.Y / ts);
                float lightFactor = Math.Max(GameConfig.Weather.RainMinLightFactor, world.GetLight(tx, ty) / 15f);

                DrawUtil.DrawLine(sb, pixel, tail, pos, thickness, baseColor * lightFactor);
            }

            // --- SPLASHES ---
            for (int i = 0; i < splashCount; i++)
            {
                float a = splashes[i].Life / GameConfig.Weather.SplashLife;
                sb.Draw(pixel, new Rectangle((int)splashes[i].Pos.X, (int)splashes[i].Pos.Y, splashSize, splashSize),
                    GameConfig.Weather.SplashColor * a);
            }
        }

        /// <summary>Lightning flash; call inside the HUD (screen-space) batch, before the HUD itself.</summary>
        public void DrawScreenOverlay(SpriteBatch sb, Texture2D pixel, int vpW, int vpH)
        {
            lastVpW = vpW;
            lastVpH = vpH;
            if (flashAlpha <= 0.003f) return;
            sb.Draw(pixel, new Rectangle(0, 0, vpW, vpH), GameConfig.Weather.FlashColor * flashAlpha);
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private float RandomRange(float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static float MoveToward(float value, float target, float maxDelta)
        {
            if (value < target) { value += maxDelta; if (value > target) value = target; }
            else if (value > target) { value -= maxDelta; if (value < target) value = target; }
            return value;
        }
    }
}
