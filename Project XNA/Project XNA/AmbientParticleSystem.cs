using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Ambient surface particles that nobody caused: leaves peeling off canopies, pollen glittering in midday
    /// sun and dandelion fluff pulled from tall grass by gusts. Kept separate from the torch-spark
    /// ParticleSystem so rain and sparks can never starve it.
    ///
    /// Spawning is by random tile sampling inside the visible rect (a fixed handful of probes per frame), so the
    /// cost is independent of world size. Fixed struct pool, swap-remove, no per-frame allocations.
    /// World-space: Update takes the visible tile rect, Draw runs inside the camera-matrix SpriteBatch.
    /// </summary>
    public class AmbientParticleSystem
    {
        // --- TYPES ---

        public const byte TypeLeaf = 0;
        public const byte TypePollen = 1;
        public const byte TypeSeed = 2;
        private const int TypeCount = 3;

        public struct AmbientParticle
        {
            public Vector2 Pos, Vel;     // world px, px/s
            public float Life, MaxLife;  // seconds remaining / initial
            public float Phase;          // per-particle sine offset (flutter, bob, tumble)
            public float Spin;           // leaf tumble frequency
            public byte Type;
            public Color Color;          // base colour before light tint / alpha
            public bool Landed;          // resting on a solid tile, only fading now
        }

        // --- STATE ---

        private readonly AmbientParticle[] particles = new AmbientParticle[GameConfig.Ambient.PoolSize];
        private int count;
        private readonly int[] typeCounts = new int[TypeCount];
        private readonly Random rng;
        private float pollenAccumulator;

        /// <summary>Live particles of all types.</summary>
        public int Count { get { return count; } }

        /// <summary>Live particles of one type (TypeLeaf / TypePollen / TypeSeed), handy for the debug overlay.</summary>
        public int CountOf(byte type)
        {
            return type < TypeCount ? typeCounts[type] : 0;
        }

        public AmbientParticleSystem(int seed)
        {
            rng = new Random(seed);
        }

        /// <summary>Drops every particle; call when a world is created or loaded.</summary>
        public void Clear()
        {
            count = 0;
            for (int i = 0; i < TypeCount; i++) typeCounts[i] = 0;
            pollenAccumulator = 0f;
        }

        // =========================================================
        //  UPDATE
        // =========================================================

        /// <summary>
        /// Samples tiles inside the visible tile rect (startX..endX-1, startY..endY-1) to spawn leaves under canopies,
        /// pollen in sunlit air, seeds from tall grass in gusts; advances all particles. wind via atmo.GetWindAt(worldX).
        /// </summary>
        public void Update(float dt, World world, Atmosphere atmo, int sunlightLevel, float weatherIntensity,
            int startX, int startY, int endX, int endY)
        {
            if (world == null || world.Tiles == null || world.Width <= 0) return;
            if (dt > GameConfig.Ambient.MaxStep) dt = GameConfig.Ambient.MaxStep;
            if (dt <= 0f) return;

            int tileSize = world.TileSize;

            // Sampling rect: view grown by a margin, clamped to the world.
            int sx = Math.Max(0, startX - GameConfig.Ambient.SampleMarginTiles);
            int sy = Math.Max(0, startY - GameConfig.Ambient.SampleMarginTiles);
            int ex = Math.Min(world.Width, endX + GameConfig.Ambient.SampleMarginTiles);
            int ey = Math.Min(world.Height, endY + GameConfig.Ambient.SampleMarginTiles);

            if (ex > sx && ey > sy)
            {
                SampleSpawns(world, atmo, tileSize, sx, sy, ex, ey);
                SpawnPollen(dt, world, atmo, sunlightLevel, weatherIntensity, tileSize,
                    Math.Max(0, startX), Math.Max(0, startY), Math.Min(world.Width, endX), Math.Min(world.Height, endY));
            }

            // Cull rect: anything drifting this far off-screen is recycled.
            float cullLeft = (startX - GameConfig.Ambient.CullMarginTiles) * tileSize;
            float cullTop = (startY - GameConfig.Ambient.CullMarginTiles) * tileSize;
            float cullRight = (endX + GameConfig.Ambient.CullMarginTiles) * tileSize;
            float cullBottom = (endY + GameConfig.Ambient.CullMarginTiles) * tileSize;
            float worldBottom = world.Height * tileSize;

            // --- SIMULATION ---
            for (int i = count - 1; i >= 0; i--)
            {
                particles[i].Life -= dt;
                Vector2 pos = particles[i].Pos;
                if (particles[i].Life <= 0f || pos.Y > worldBottom ||
                    pos.X < cullLeft || pos.X > cullRight || pos.Y < cullTop || pos.Y > cullBottom)
                {
                    Remove(i);
                    continue;
                }
                if (particles[i].Landed) continue;

                float wind = atmo != null ? atmo.GetWindAt(pos.X) : 0f;

                switch (particles[i].Type)
                {
                    case TypeLeaf: UpdateLeaf(i, dt, wind, world, tileSize); break;
                    case TypePollen: UpdatePollen(i, dt, wind, world, tileSize); break;
                    default: UpdateSeed(i, dt, wind, world, tileSize); break;
                }
            }
        }

        // --- LEAF MOTION ---

        private void UpdateLeaf(int i, float dt, float wind, World world, int tileSize)
        {
            float life = particles[i].Life;
            float phase = particles[i].Phase;
            Vector2 vel = particles[i].Vel;

            // Side-to-side flutter on top of a slow drift toward the wind speed; falls faster up to a terminal speed.
            float flutter = (float)Math.Sin(life * GameConfig.Ambient.LeafFlutterFreq + phase) * GameConfig.Ambient.LeafFlutterAmp;
            vel.X = MathHelper.Lerp(vel.X, wind * GameConfig.Ambient.LeafWindFollow, dt);
            vel.Y = Math.Min(vel.Y + GameConfig.Ambient.LeafFallAccel * dt, GameConfig.Ambient.LeafMaxFallSpeed);

            Vector2 cur = particles[i].Pos;
            Vector2 next = cur;
            next.X += (vel.X + flutter) * dt;
            next.Y += vel.Y * dt;

            if (TryLand(i, cur, next, world, tileSize, GameConfig.Ambient.LeafLandedFade)) return;

            particles[i].Vel = vel;
            particles[i].Pos = next;
        }

        // --- POLLEN MOTION ---

        private void UpdatePollen(int i, float dt, float wind, World world, int tileSize)
        {
            Vector2 vel = particles[i].Vel;

            // Brownian jitter, gentle pull toward the wind, clamped so motes hang rather than fly.
            float accel = GameConfig.Ambient.PollenBrownianAccel * dt;
            vel.X += (Rand() - 0.5f) * accel;
            vel.Y += (Rand() - 0.5f) * accel;
            vel.X = MathHelper.Lerp(vel.X, wind * GameConfig.Ambient.PollenWindFollow, dt * 0.5f);

            float speedSq = vel.LengthSquared();
            float maxSpeed = GameConfig.Ambient.PollenMaxSpeed;
            if (speedSq > maxSpeed * maxSpeed)
                vel *= maxSpeed / (float)Math.Sqrt(speedSq);

            Vector2 next = particles[i].Pos + vel * dt;
            int tx = (int)Math.Floor(next.X / tileSize);
            int ty = (int)Math.Floor(next.Y / tileSize);
            if (world.IsTileSolidAt(tx, ty))
            {
                // Bounce softly off surfaces instead of vanishing into them.
                vel = -vel * 0.5f;
                particles[i].Vel = vel;
                return;
            }

            particles[i].Vel = vel;
            particles[i].Pos = next;
        }

        // --- SEED MOTION ---

        private void UpdateSeed(int i, float dt, float wind, World world, int tileSize)
        {
            float life = particles[i].Life;
            float phase = particles[i].Phase;
            Vector2 vel = particles[i].Vel;

            // Rides the gust, bobs up and down, and slowly relaxes toward a lazy descent.
            vel.X = MathHelper.Lerp(vel.X, wind * GameConfig.Ambient.SeedWindFollow, dt * 1.5f);
            vel.Y += (float)Math.Sin(life * GameConfig.Ambient.SeedBobFreq + phase) * GameConfig.Ambient.SeedBobAmp * dt;
            vel.Y = MathHelper.Lerp(vel.Y, GameConfig.Ambient.SeedSettleSpeed, dt * 0.6f);

            float wobble = (float)Math.Sin(life * 2f + phase) * 6f;

            Vector2 cur = particles[i].Pos;
            Vector2 next = cur;
            next.X += (vel.X + wobble) * dt;
            next.Y += vel.Y * dt;

            if (TryLand(i, cur, next, world, tileSize, GameConfig.Ambient.SeedLandedFade)) return;

            particles[i].Vel = vel;
            particles[i].Pos = next;
        }

        /// <summary>
        /// If the step would enter a solid tile, parks the particle: on top of the tile when it came from above
        /// (so it visibly rests on the ground), otherwise where it is. Returns true when it landed.
        /// </summary>
        private bool TryLand(int i, Vector2 cur, Vector2 next, World world, int tileSize, float landedFade)
        {
            int tx = (int)Math.Floor(next.X / tileSize);
            int ty = (int)Math.Floor(next.Y / tileSize);
            if (!world.IsTileSolidAt(tx, ty)) return false;

            int curTy = (int)Math.Floor(cur.Y / tileSize);
            if (curTy < ty && !world.IsTileSolidAt(tx, curTy))
            {
                // Came down onto this tile: rest flat on its top edge.
                particles[i].Pos = new Vector2(next.X, ty * tileSize - 2f);
            }
            // else: hit a wall sideways; stay where we were.

            particles[i].Vel = Vector2.Zero;
            particles[i].Landed = true;
            if (particles[i].Life > landedFade) particles[i].Life = landedFade;
            return true;
        }

        // =========================================================
        //  SPAWNING
        // =========================================================

        /// <summary>A few random tile probes: canopy bottoms shed leaves, tall grass releases seeds in strong wind.</summary>
        private void SampleSpawns(World world, Atmosphere atmo, int tileSize, int sx, int sy, int ex, int ey)
        {
            bool wantLeaves = typeCounts[TypeLeaf] < GameConfig.Ambient.MaxLeaves;
            bool wantSeeds = typeCounts[TypeSeed] < GameConfig.Ambient.MaxSeeds;
            if (!wantLeaves && !wantSeeds) return;

            for (int s = 0; s < GameConfig.Ambient.SamplesPerFrame; s++)
            {
                int x = rng.Next(sx, ex);
                int y = rng.Next(sy, ey);
                int tile = world.Tiles[x, y];

                if (tile == BlockID.Leaves)
                {
                    if (!wantLeaves || count >= particles.Length) continue;
                    if (world.GetTile(x, y + 1) != BlockID.Air) continue;

                    float wind = atmo != null ? atmo.GetWindAt(x * tileSize) : 0f;
                    float windMag = Math.Abs(wind);
                    float chance = GameConfig.Ambient.LeafSpawnChance * (1f + windMag);
                    if (windMag > GameConfig.Ambient.LeafGustWind) chance *= GameConfig.Ambient.LeafGustMult;
                    if (Rand() >= chance) continue;

                    SpawnLeaf(x, y, wind, tileSize);
                    wantLeaves = typeCounts[TypeLeaf] < GameConfig.Ambient.MaxLeaves;
                }
                else if (tile == BlockID.TallGrass)
                {
                    if (!wantSeeds || count >= particles.Length) continue;

                    float wind = atmo != null ? atmo.GetWindAt(x * tileSize) : 0f;
                    if (Math.Abs(wind) < GameConfig.Ambient.SeedWindThreshold) continue;
                    if (Rand() >= GameConfig.Ambient.SeedSpawnChance) continue;

                    SpawnSeed(x, y, wind, tileSize);
                    wantSeeds = typeCounts[TypeSeed] < GameConfig.Ambient.MaxSeeds;
                }
            }
        }

        /// <summary>A leaf peels off the underside of a canopy tile, coloured like that canopy.</summary>
        private void SpawnLeaf(int x, int y, float wind, int tileSize)
        {
            // Colour comes from the canopy itself so autumn trees drop orange leaves and dark trees drop dark ones.
            Color c = ParticleSystem.Vary(TileVariant.LeafTint(x, y), rng, GameConfig.Ambient.LeafColorVary);
            if (Rand() < GameConfig.Ambient.LeafDryChance)
                c = Color.Lerp(c, new Color(150, 108, 46), 0.45f);

            Vector2 pos = new Vector2(
                x * tileSize + 2f + Rand() * (tileSize - 4),
                (y + 1) * tileSize - 1f + Rand() * 2f);
            Vector2 vel = new Vector2(
                wind * GameConfig.Ambient.LeafWindFollow,
                GameConfig.Ambient.LeafFallSpeedMin + Rand() * GameConfig.Ambient.LeafFallSpeedRange);
            float life = GameConfig.Ambient.LeafLifeMin + Rand() * GameConfig.Ambient.LeafLifeRange;
            float spin = GameConfig.Ambient.LeafTumbleFreqMin + Rand() * GameConfig.Ambient.LeafTumbleFreqRange;

            Add(TypeLeaf, pos, vel, life, c, spin);
        }

        /// <summary>Dandelion fluff lifted from the top of a tall-grass tile.</summary>
        private void SpawnSeed(int x, int y, float wind, int tileSize)
        {
            Vector2 pos = new Vector2(
                x * tileSize + 3f + Rand() * (tileSize - 6),
                y * tileSize + 2f + Rand() * 4f);
            Vector2 vel = new Vector2(
                wind * GameConfig.Ambient.SeedWindFollow,
                GameConfig.Ambient.SeedLaunchSpeed + (Rand() - 0.5f) * 4f);
            float life = GameConfig.Ambient.SeedLifeMin + Rand() * GameConfig.Ambient.SeedLifeRange;

            Add(TypeSeed, pos, vel, life, new Color(240, 240, 240), 0f);
        }

        /// <summary>Steady trickle of motes in bright open air above ground, only in sunny calm weather.</summary>
        private void SpawnPollen(float dt, World world, Atmosphere atmo, int sunlightLevel, float weatherIntensity,
            int tileSize, int vx0, int vy0, int vx1, int vy1)
        {
            if (sunlightLevel < GameConfig.Ambient.PollenMinSunlight || weatherIntensity >= GameConfig.Ambient.PollenMaxWeather)
            {
                pollenAccumulator = 0f;
                return;
            }
            if (vx1 <= vx0 || vy1 <= vy0) return;

            pollenAccumulator += GameConfig.Ambient.PollenPerSecond * dt;
            while (pollenAccumulator >= 1f)
            {
                pollenAccumulator -= 1f;
                if (typeCounts[TypePollen] >= GameConfig.Ambient.MaxPollen || count >= particles.Length) continue;

                for (int attempt = 0; attempt < GameConfig.Ambient.PollenPlacementTries; attempt++)
                {
                    int x = rng.Next(vx0, vx1);
                    int y = rng.Next(vy0, vy1);
                    if (world.Tiles[x, y] != BlockID.Air) continue;
                    if (world.Light[x, y] < GameConfig.Ambient.PollenMinTileLight) continue;
                    int surfaceRow = world.GetSurfaceHeight(x);
                    if (y >= surfaceRow) continue;                                            // above ground only
                    if (y < surfaceRow - GameConfig.Ambient.PollenMaxHeightTiles) continue;  // ...but near it, not up in the sky

                    float wind = atmo != null ? atmo.GetWindAt(x * tileSize) : 0f;
                    Vector2 pos = new Vector2(x * tileSize + Rand() * tileSize, y * tileSize + Rand() * tileSize);
                    Vector2 vel = new Vector2(
                        wind * GameConfig.Ambient.PollenWindFollow + (Rand() - 0.5f) * 12f,
                        (Rand() - 0.5f) * 8f);
                    float life = GameConfig.Ambient.PollenLifeMin + Rand() * GameConfig.Ambient.PollenLifeRange;

                    Add(TypePollen, pos, vel, life, new Color(255, 248, 190), 0f);
                    break;
                }
            }
        }

        // --- POOL ---

        private void Add(byte type, Vector2 pos, Vector2 vel, float life, Color color, float spin)
        {
            if (count >= particles.Length) return;
            particles[count].Type = type;
            particles[count].Pos = pos;
            particles[count].Vel = vel;
            particles[count].Life = life;
            particles[count].MaxLife = life;
            particles[count].Phase = Rand() * MathHelper.TwoPi;
            particles[count].Spin = spin;
            particles[count].Color = color;
            particles[count].Landed = false;
            count++;
            typeCounts[type]++;
        }

        private void Remove(int i)
        {
            typeCounts[particles[i].Type]--;
            count--;
            if (i != count) particles[i] = particles[count];
        }

        private float Rand()
        {
            return (float)rng.NextDouble();
        }

        // =========================================================
        //  DRAW
        // =========================================================

        /// <summary>
        /// Camera-space draw; leaves/seeds self-tint by world.GetLight at their tile, pollen additionally uses its
        /// sine alpha envelope. Call after the player and item entities, before the torch particles.
        /// Budget: 1-2 rects per leaf, 2 per pollen mote, 2 per seed (about 250 worst case).
        /// </summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, World world)
        {
            if (world == null) return;
            int tileSize = world.TileSize;

            for (int i = 0; i < count; i++)
            {
                Vector2 pos = particles[i].Pos;
                int px = (int)Math.Floor(pos.X);
                int py = (int)Math.Floor(pos.Y);
                int tx = (int)Math.Floor(pos.X / tileSize);
                int ty = (int)Math.Floor(pos.Y / tileSize);
                float light = world.GetLight(tx, ty) / 15f;

                switch (particles[i].Type)
                {
                    case TypeLeaf: DrawLeaf(sb, pixel, i, px, py, light); break;
                    case TypePollen: DrawPollen(sb, pixel, i, px, py, light); break;
                    default: DrawSeed(sb, pixel, i, px, py, light); break;
                }
            }
        }

        private void DrawLeaf(SpriteBatch sb, Texture2D pixel, int i, int px, int py, float light)
        {
            float life = particles[i].Life;
            float alpha;
            int w, h;

            if (particles[i].Landed)
            {
                alpha = life / GameConfig.Ambient.LeafLandedFade;
                w = 3; h = 2;   // lies flat
            }
            else
            {
                alpha = life < GameConfig.Ambient.LeafFadeOut ? life / GameConfig.Ambient.LeafFadeOut : 1f;
                // Fake tumble: alternate between a wide and a tall silhouette.
                bool wide = Math.Sin(life * particles[i].Spin + particles[i].Phase) > 0.0;
                w = wide ? 3 : 2;
                h = wide ? 2 : 3;
            }
            if (alpha > 1f) alpha = 1f;

            Color c = TileVariant.Lit(particles[i].Color, light) * alpha;
            sb.Draw(pixel, new Rectangle(px, py, w, h), c);

            // One darker pixel on a corner gives the blob a leaf-like notch instead of a plain square.
            Color edge = TileVariant.Lit(particles[i].Color, light * 0.7f) * alpha;
            sb.Draw(pixel, new Rectangle(px + w - 1, py + h - 1, 1, 1), edge);
        }

        private void DrawPollen(SpriteBatch sb, Texture2D pixel, int i, int px, int py, float light)
        {
            float age = particles[i].MaxLife - particles[i].Life;
            float env = (float)Math.Sin(MathHelper.Pi * age / particles[i].MaxLife);
            if (env <= 0f) return;
            float a = env * light;

            // Soft 3x3 halo behind a bright 1x1 core.
            sb.Draw(pixel, new Rectangle(px - 1, py - 1, 3, 3), particles[i].Color * (a * GameConfig.Ambient.PollenHaloAlpha));
            sb.Draw(pixel, new Rectangle(px, py, 1, 1), particles[i].Color * a);
        }

        private void DrawSeed(SpriteBatch sb, Texture2D pixel, int i, int px, int py, float light)
        {
            float life = particles[i].Life;
            float alpha = particles[i].Landed
                ? life / GameConfig.Ambient.SeedLandedFade
                : (life < 1f ? life : 1f);
            if (alpha > 1f) alpha = 1f;

            // Dandelion fluff: white 2x2 tuft with a grey 1x1 stem hanging below-left.
            Color tuft = TileVariant.Lit(particles[i].Color, light) * alpha;
            Color stem = TileVariant.Lit(new Color(200, 200, 200), light) * alpha;
            sb.Draw(pixel, new Rectangle(px, py, 2, 2), tuft);
            sb.Draw(pixel, new Rectangle(px - 1, py + 2, 1, 1), stem);
        }
    }
}
