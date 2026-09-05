using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// The world's slow heartbeat. A bounded number of random tiles around the player are "ticked" every frame
    /// (Minecraft-style random ticks): dirt greens over, meadows drift between grass and bloom, canopies drop
    /// acorns and leaves, vines creep down from ledges, fungus colonises dark tunnels. It also owns the transient
    /// effects those processes need (decaying chopped canopies, falling acorns, cave drips and dust).
    /// Everything is bounded by the tick window or the visible rectangle, never by world size, and the per-frame
    /// paths allocate nothing.
    /// </summary>
    public class EcologySystem
    {
        // =========================================================
        //  TYPES
        // =========================================================

        private struct DecayingLeaf
        {
            public Point P;
            public float Timer;
        }

        private struct FallingAcorn
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
        }

        private struct Drip
        {
            public Vector2 Pos;
            public float VelY;
            public float FloorY;
            public int SourceX;
        }

        // =========================================================
        //  STATE
        // =========================================================

        private readonly World world;
        private readonly LightingEngine lighting;
        private readonly TreeSystem trees;
        private readonly ParticleSystem particles;
        private readonly WorldGenerator worldGen;
        private readonly Random rng;

        private readonly DecayingLeaf[] decaying = new DecayingLeaf[GameConfig.Ecology.MaxDecayingLeaves];
        private int decayingCount;

        private readonly FallingAcorn[] acorns = new FallingAcorn[GameConfig.Ecology.MaxFallingAcorns];
        private int acornCount;

        private readonly Drip[] drips = new Drip[GameConfig.CaveAmbient.MaxDrips];
        private int dripCount;

        private int lightBudget;

        /// <summary>Chopped-canopy leaves still waiting to fall.</summary>
        public int DecayingLeafCount { get { return decayingCount; } }
        /// <summary>Acorns currently in the air.</summary>
        public int FallingAcornCount { get { return acornCount; } }
        /// <summary>Water drips currently falling.</summary>
        public int DripCount { get { return dripCount; } }
        /// <summary>LightingEngine.UpdateLighting calls made during the last Update (debug overlay).</summary>
        public int LightUpdatesLastFrame { get; private set; }

        // Colours
        private static readonly Color DustColor = new Color(150, 140, 120);
        private static readonly Color WaterColor = new Color(140, 180, 235);
        private static readonly Color WaterHighlight = new Color(200, 220, 255);
        private static readonly Color AcornBody = new Color(120, 80, 35);
        private static readonly Color AcornCap = new Color(80, 55, 25);
        private static readonly Color AcornShine = new Color(170, 120, 60);

        public EcologySystem(World world, LightingEngine lighting, TreeSystem trees, ParticleSystem particles, WorldGenerator worldGen, int seed)
        {
            this.world = world;
            this.lighting = lighting;
            this.trees = trees;
            this.particles = particles;
            this.worldGen = worldGen;
            rng = new Random(seed ^ 0x5EED);
        }

        /// <summary>Clears all transient effects (call when a world is started or loaded).</summary>
        public void Reset()
        {
            decayingCount = 0;
            acornCount = 0;
            dripCount = 0;
            lightBudget = 0;
            LightUpdatesLastFrame = 0;
        }

        // =========================================================
        //  ONE-OFF: LEGACY SAVES
        // =========================================================

        /// <summary>
        /// Legacy saves: turns every Dirt tile that sits on the surface line with a non-solid tile above into Grass.
        /// One pass over the columns (O(width)); Dirt -> Grass is opaque -> opaque so no caches or light change.
        /// </summary>
        public static void GreenExposedSurface(World world)
        {
            if (world.SurfaceHeight == null) return;
            for (int x = 0; x < world.Width; x++)
            {
                int y = world.SurfaceHeight[x];
                if (y < 0 || y >= world.Height) continue;
                if (world.Tiles[x, y] == BlockID.Dirt && !BlockProperties.IsBlockSolid(world.GetTile(x, y - 1)))
                    world.Tiles[x, y] = BlockID.Grass;
            }
        }

        // =========================================================
        //  UPDATE
        // =========================================================

        /// <summary>
        /// Runs the random ticks around the player and steps the transient effects.
        /// sunlightLevel is the current effective sunlight (4..15); daytime-only rules gate on it.
        /// </summary>
        public void Update(float dt, int playerTileX, int playerTileY, List<ItemEntity> items, float windSpeed, int sunlightLevel)
        {
            lightBudget = GameConfig.Ecology.MaxLightUpdatesPerFrame;
            LightUpdatesLastFrame = 0;

            DrainChoppedLeaves(items, windSpeed);
            UpdateDecayingLeaves(dt, items, windSpeed);
            UpdateFallingAcorns(dt, items);

            // --- RANDOM TICKS ---
            int rx = GameConfig.Ecology.TickRadiusX;
            int ry = GameConfig.Ecology.TickRadiusY;
            for (int i = 0; i < GameConfig.Ecology.TicksPerFrame; i++)
            {
                int x = playerTileX + rng.Next(-rx, rx + 1);
                int y = playerTileY + rng.Next(-ry, ry + 1);
                if (x < 1 || x >= world.Width - 1 || y < 1 || y >= world.Height - 1) continue;
                TickTile(x, y, items, windSpeed, sunlightLevel);
            }
        }

        // =========================================================
        //  TICK RULES
        // =========================================================

        private void TickTile(int x, int y, List<ItemEntity> items, float wind, int sunlight)
        {
            int tile = world.Tiles[x, y];
            switch (tile)
            {
                case BlockID.Dirt:
                    TickDirt(x, y);
                    TickSubstrate(x, y);
                    break;
                case BlockID.Grass:
                    TickGrass(x, y);
                    TickSubstrate(x, y);
                    break;
                case BlockID.Stone:
                    TickSubstrate(x, y);
                    break;
                case BlockID.TallGrass:
                    TickTallGrass(x, y);
                    break;
                case BlockID.Flower:
                    TickFlower(x, y);
                    break;
                case BlockID.Leaves:
                    TickLeaves(x, y, items, wind, sunlight);
                    break;
                case BlockID.Vine:
                    TickVine(x, y);
                    break;
                case BlockID.Mushroom:
                    // Floor dug away: the fungus goes with it (it is a light source, so this needs budget).
                    if (!BlockProperties.IsBlockSolid(world.Tiles[x, y + 1]) && lightBudget > 0)
                    {
                        world.SetTile(x, y, BlockID.Air);
                        SpendLight(x, y);
                    }
                    break;
                case BlockID.Bush:
                    {
                        int below = world.Tiles[x, y + 1];
                        if (below != BlockID.Grass && below != BlockID.Dirt && rng.Next(2) == 0)
                            world.SetTile(x, y, BlockID.Air);
                    }
                    break;
                case BlockID.Pebble:
                case BlockID.Reed:
                    if (!BlockProperties.IsBlockSolid(world.Tiles[x, y + 1]))
                        world.SetTile(x, y, BlockID.Air);
                    break;
            }
        }

        // --- DIRT: greens over in daylight, faster next to existing grass ---
        private void TickDirt(int x, int y)
        {
            int above = world.Tiles[x, y - 1];
            if (BlockProperties.IsBlockOpaque(above)) return;
            if (y > world.GetSurfaceHeight(x) + GameConfig.Ecology.GrassMaxDepthBelowSurface) return; // deep torch-lit floors stay bare
            if (world.Light[x, y - 1] < GameConfig.Ecology.GrassMinLight) return;             // pauses at night

            bool nearGrass = false;
            for (int dy = -1; dy <= 1 && !nearGrass; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (world.GetTile(x + dx, y + dy) == BlockID.Grass) { nearGrass = true; break; }
                }

            int chance = nearGrass ? GameConfig.Ecology.GrassSpreadChance : GameConfig.Ecology.GrassLoneSpreadChance;
            if (rng.Next(chance) == 0)
                world.SetTile(x, y, BlockID.Grass); // opaque -> opaque: no light change
        }

        // --- GRASS: dies when covered, seeds tall grass in strong light ---
        private void TickGrass(int x, int y)
        {
            int above = world.Tiles[x, y - 1];
            if (BlockProperties.IsBlockOpaque(above))
            {
                if (rng.Next(GameConfig.Ecology.GrassDieChance) == 0)
                    world.SetTile(x, y, BlockID.Dirt);
                return;
            }
            if (above != BlockID.Air) return;
            if (world.Light[x, y - 1] < GameConfig.Ecology.TallGrassMinLight) return;

            int count = 0;
            for (int dx = -3; dx <= 3; dx++)
            {
                int t = world.GetTile(x + dx, y - 1);
                if (t == BlockID.TallGrass || t == BlockID.Flower) count++;
            }
            if (count >= GameConfig.Ecology.TallGrassMaxPerRow7) return;

            int chance = count > 0 ? GameConfig.Ecology.TallGrassSproutChance : GameConfig.Ecology.TallGrassLoneSproutChance;
            if (Roll(chance, GrowthMult(x)))
                world.SetTile(x, y - 1, BlockID.TallGrass);
        }

        // --- TALL GRASS: dies off bare ground, blooms in full sun ---
        private void TickTallGrass(int x, int y)
        {
            if (world.Tiles[x, y + 1] != BlockID.Grass)
            {
                if (rng.Next(2) == 0) world.SetTile(x, y, BlockID.Air);
                return;
            }
            if (world.Light[x, y] >= GameConfig.Ecology.FlowerMinLight && Roll(GameConfig.Ecology.FlowerBloomChance, GrowthMult(x)))
                world.SetTile(x, y, BlockID.Flower);
        }

        // --- FLOWER: dies off bare ground, eventually wilts back to grass ---
        private void TickFlower(int x, int y)
        {
            if (world.Tiles[x, y + 1] != BlockID.Grass)
            {
                if (rng.Next(2) == 0) world.SetTile(x, y, BlockID.Air);
                return;
            }
            if (rng.Next(GameConfig.Ecology.FlowerWiltChance) == 0)
                world.SetTile(x, y, BlockID.TallGrass);
        }

        // --- LEAVES: orphan decay, acorn drop, leaf fall, vines underneath ---
        private void TickLeaves(int x, int y, List<ItemEntity> items, float wind, int sunlight)
        {
            if (world.PlayerPlacedBlocks.Contains(new Point(x, y))) return; // player builds are not a canopy

            // Every canopy tile is within 3 of its trunk; nothing there means the tree is gone.
            bool trunkNear = false;
            for (int dy = -3; dy <= 3 && !trunkNear; dy++)
                for (int dx = -3; dx <= 3; dx++)
                    if (world.GetTile(x + dx, y + dy) == BlockID.Wood) { trunkNear = true; break; }

            if (!trunkNear)
            {
                if (rng.Next(GameConfig.Ecology.LeafDecayChance) == 0)
                    RemoveLeaf(x, y, items, wind, 3);
                return;
            }

            if (world.Tiles[x, y + 1] != BlockID.Air) return;

            // Underside of a living canopy
            if (sunlight >= GameConfig.Ecology.GrassMinLight && acornCount < acorns.Length && rng.Next(GameConfig.Ecology.AcornFallChance) == 0)
                SpawnFallingAcorn(x, y, wind);

            int fallChance = Math.Abs(wind) > GameConfig.Ecology.GustWindThreshold ? GameConfig.Ecology.LeafFallGustChance : GameConfig.Ecology.LeafFallChance;
            if (rng.Next(fallChance) == 0)
                SpawnLeafParticle(x, y, wind, wind * 30f, 12f, 3f, 0.35f, 0.5f);

            TrySpawnVine(x, y, true);
        }

        // --- VINE: falls away without an anchor, otherwise creeps downward ---
        private void TickVine(int x, int y)
        {
            int above = world.Tiles[x, y - 1];
            bool anchored = above == BlockID.Vine || (above != BlockID.Air && !BlockProperties.IsDecor(above));
            if (!anchored)
            {
                if (rng.Next(2) == 0) world.SetTile(x, y, BlockID.Air);
                return;
            }
            if (world.Tiles[x, y + 1] != BlockID.Air) return;

            int length = 1;
            int yy = y - 1;
            while (length < GameConfig.Ecology.VineMaxLength && world.GetTile(x, yy) == BlockID.Vine) { length++; yy--; }
            if (length >= GameConfig.Ecology.VineMaxLength) return;

            if (rng.Next(GameConfig.Ecology.VineGrowChance) == 0)
                world.SetTile(x, y + 1, BlockID.Vine);
        }

        // --- SHARED: things that hang from or grow on solid ground (dirt, grass, stone, leaves) ---
        private void TickSubstrate(int x, int y)
        {
            TrySpawnVine(x, y, false);
            TrySpawnMushroom(x, y);
        }

        /// <summary>
        /// Under a living canopy vines hang regardless of light (sun passes through leaves). Off dirt, grass or
        /// stone they only start below the surface line (cave roofs, notch lips) and in dim-but-not-dark light,
        /// so surface ledges never sprout them at night.
        /// </summary>
        private void TrySpawnVine(int x, int y, bool fromCanopy)
        {
            if (world.Tiles[x, y + 1] != BlockID.Air) return;
            if (TileVariant.Hash(x, y) % 3 != 0) return; // fixed density gate: the same lips always sprout
            if (!fromCanopy)
            {
                if (!world.IsBelowSurface(x, y + 1)) return;
                byte l = world.Light[x, y + 1];
                if (l < GameConfig.Ecology.VineMinLight || l > GameConfig.Ecology.VineMaxLight) return;
            }
            if (rng.Next(GameConfig.Ecology.VineSpawnChance) == 0)
                world.SetTile(x, y + 1, BlockID.Vine);
        }

        private void TrySpawnMushroom(int x, int y)
        {
            if (lightBudget <= 0) return;                                   // it is a light source: needs a relight
            if (world.Tiles[x, y - 1] != BlockID.Air) return;
            if (y <= world.GetSurfaceHeight(x) + 1) return;                  // strictly underground
            if (world.Light[x, y - 1] > GameConfig.Ecology.MushroomMaxLight) return;
            if (rng.Next(GameConfig.Ecology.MushroomSpawnChance) != 0) return;

            // Density cap: no other fungus in a box around the spot (each one costs a relight and a glow draw)
            int sx = GameConfig.Ecology.MushroomSpacing;
            int sy = GameConfig.Ecology.MushroomSpacingY;
            for (int dy = -sy; dy <= sy; dy++)
                for (int dx = -sx; dx <= sx; dx++)
                    if (world.GetTile(x + dx, y - 1 + dy) == BlockID.Mushroom) return;

            world.SetTile(x, y - 1, BlockID.Mushroom);
            SpendLight(x, y - 1);
        }

        // --- helpers ---

        /// <summary>1 in (chance * mult) with the divisor never below 1.</summary>
        private bool Roll(int chance, float mult)
        {
            int c = (int)(chance * mult);
            if (c < 1) c = 1;
            return rng.Next(c) == 0;
        }

        /// <summary>Biome growth multiplier on chance divisors: meadows grow faster, highlands slower.</summary>
        private float GrowthMult(int x)
        {
            if (worldGen == null) return 1f;
            float wMeadow, wForest, wHigh;
            worldGen.GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);
            return 1f + (GameConfig.Ecology.MeadowGrowthMult - 1f) * wMeadow + (GameConfig.Ecology.HighlandGrowthMult - 1f) * wHigh;
        }

        private void SpendLight(int x, int y)
        {
            lighting.UpdateLighting(x, y);
            lightBudget--;
            LightUpdatesLastFrame++;
        }

        // =========================================================
        //  CHOPPED CANOPIES
        // =========================================================

        private void DrainChoppedLeaves(List<ItemEntity> items, float wind)
        {
            List<Point> src = trees.LastChoppedLeaves;
            if (src.Count == 0) return;

            for (int i = 0; i < src.Count; i++)
            {
                if (decayingCount < decaying.Length)
                {
                    decaying[decayingCount].P = src[i];
                    decaying[decayingCount].Timer = GameConfig.Ecology.LeafDecayMinDelay + (float)rng.NextDouble() * GameConfig.Ecology.LeafDecayDelayRange;
                    decayingCount++;
                }
                else if (world.GetTile(src[i].X, src[i].Y) == BlockID.Leaves)
                {
                    RemoveLeaf(src[i].X, src[i].Y, items, wind, 1); // list full: drop it now
                }
            }
            src.Clear();
        }

        private void UpdateDecayingLeaves(float dt, List<ItemEntity> items, float wind)
        {
            for (int i = decayingCount - 1; i >= 0; i--)
            {
                decaying[i].Timer -= dt;
                if (decaying[i].Timer > 0f) continue;

                Point p = decaying[i].P;
                if (world.GetTile(p.X, p.Y) == BlockID.Leaves)
                    RemoveLeaf(p.X, p.Y, items, wind, 3);
                decaying[i] = decaying[--decayingCount];
            }
            // Leaves are non-opaque, so removing them never changes the light array: no relight is needed.
        }

        /// <summary>Removes a leaf tile with a puff of leaf particles and the usual acorn drop chance.</summary>
        private void RemoveLeaf(int x, int y, List<ItemEntity> items, float wind, int particleCount)
        {
            world.SetTile(x, y, BlockID.Air);
            world.PlayerPlacedBlocks.Remove(new Point(x, y));

            for (int i = 0; i < particleCount; i++)
                SpawnLeafParticle(x, y, wind, wind * 20f + ((float)rng.NextDouble() * 16f - 8f), 15f + (float)rng.NextDouble() * 10f,
                    1.5f + (float)rng.NextDouble(), 0.4f, 0.4f);

            if (rng.Next(GameConfig.Trees.AcornDropChance) == 0)
            {
                int ts = world.TileSize;
                items.Add(new ItemEntity(BlockID.Acorn, new Vector2(x * ts + ts / 2f, y * ts + ts / 2f)));
            }
        }

        private void SpawnLeafParticle(int x, int y, float wind, float velX, float velY, float life, float gravityScale, float windScale)
        {
            int ts = world.TileSize;
            Vector2 pos = new Vector2(x * ts + 2f + (float)rng.NextDouble() * 12f, y * ts + 2f + (float)rng.NextDouble() * 12f);
            Color c = ParticleSystem.Vary(TileVariant.Lit(TileVariant.LeafTint(x, y), 0.85f), rng, 12);
            particles.Spawn(pos, new Vector2(velX, velY), life, c, 2f, gravityScale, windScale, true);
        }

        // =========================================================
        //  FALLING ACORNS
        // =========================================================

        private void SpawnFallingAcorn(int x, int y, float wind)
        {
            int ts = world.TileSize;
            acorns[acornCount].Pos = new Vector2(x * ts + 6f, y * ts + ts);
            acorns[acornCount].Vel = new Vector2(wind * 8f, 0f);
            acorns[acornCount].Age = 0f;
            acornCount++;
        }

        private void UpdateFallingAcorns(float dt, List<ItemEntity> items)
        {
            int ts = world.TileSize;
            for (int i = acornCount - 1; i >= 0; i--)
            {
                acorns[i].Age += dt;
                acorns[i].Vel.Y += GameConfig.Ecology.AcornGravity * dt;
                if (acorns[i].Vel.Y > GameConfig.Ecology.AcornMaxFallSpeed) acorns[i].Vel.Y = GameConfig.Ecology.AcornMaxFallSpeed;
                acorns[i].Pos += acorns[i].Vel * dt;

                int tx = (int)Math.Floor((acorns[i].Pos.X + 2f) / ts);
                int ty = (int)Math.Floor((acorns[i].Pos.Y + 4f) / ts);

                bool done = acorns[i].Age > GameConfig.Ecology.AcornMaxAirTime || ty >= world.Height - 1 || tx < 1 || tx >= world.Width - 1;
                if (!done && BlockProperties.IsBlockSolid(world.Tiles[tx, ty]))
                {
                    LandAcorn(tx, ty - 1, items);
                    done = true;
                }
                if (done) acorns[i] = acorns[--acornCount];
            }
        }

        /// <summary>An acorn hit the ground at (tx, ty): sprout, become a pickup, or vanish in a puff of dust.</summary>
        private void LandAcorn(int tx, int ty, List<ItemEntity> items)
        {
            int ts = world.TileSize;
            Vector2 centre = new Vector2(tx * ts + ts / 2f, ty * ts + ts / 2f);

            int here = world.GetTile(tx, ty);
            int below = world.GetTile(tx, ty + 1);
            bool canSprout = (below == BlockID.Grass || below == BlockID.Dirt) && here != BlockID.Acorn &&
                             (here == BlockID.Air || BlockProperties.IsDecor(here));

            if (canSprout)
            {
                for (int yy = ty - 1; yy >= ty - 7 && canSprout; yy--)
                    if (world.GetTile(tx, yy) != BlockID.Air) canSprout = false;
            }
            if (canSprout)
            {
                // Keep forests from turning into a wall: no trunk within 4 columns
                for (int dx = -4; dx <= 4 && canSprout; dx++)
                    for (int yy = ty - 8; yy <= ty; yy++)
                        if (world.GetTile(tx + dx, yy) == BlockID.Wood) { canSprout = false; break; }
            }

            if (canSprout && rng.Next(GameConfig.Ecology.AcornSproutChance) == 0)
            {
                world.SetTile(tx, ty, BlockID.Acorn);
                trees.SaplingTimers[new Point(tx, ty)] = 0f;
                particles.SpawnBurst(new Vector2(centre.X, ty * ts + ts - 1), 3f, 3, -10f, 10f, -20f, -8f, 0.3f, 0.5f, 1f, 1f,
                    BlockProperties.GetBlockColor(BlockID.Dirt), 15, 1f, 0f, false);
            }
            else if (rng.Next(GameConfig.Ecology.AcornItemChance) == 0)
            {
                items.Add(new ItemEntity(BlockID.Acorn, centre));
            }
            else
            {
                particles.SpawnBurst(new Vector2(centre.X, ty * ts + ts - 1), 3f, 2, -8f, 8f, -14f, -6f, 0.25f, 0.4f, 1f, 1f,
                    AcornBody, 20, 1f, 0f, false);
            }
        }

        // =========================================================
        //  CAVE AMBIENCE (drips, dust)
        // =========================================================

        /// <summary>
        /// Samples random tiles inside the visible rectangle for dust motes in dim air and drips from fixed wet
        /// ceiling spots, and steps the live drips. Bounds are exclusive (as from Camera2D.GetVisibleTileBounds).
        /// </summary>
        public void UpdateAmbient(int startX, int startY, int endX, int endY, float dt)
        {
            UpdateDrips(dt);

            int w = endX - startX;
            int h = endY - startY;
            if (w < 1 || h < 1) return;
            int ts = world.TileSize;

            for (int s = 0; s < GameConfig.CaveAmbient.SamplesPerFrame; s++)
            {
                int x = startX + rng.Next(w);
                int y = startY + rng.Next(h);
                if (x < 1 || x >= world.Width - 1 || y < 1 || y >= world.Height - 1) continue;

                int tile = world.Tiles[x, y];
                int surface = world.GetSurfaceHeight(x);

                if (tile == BlockID.Air)
                {
                    // --- DUST: slow motes drifting through dim torch light ---
                    if (y <= surface + GameConfig.CaveAmbient.DustMinDepth) continue;
                    byte l = world.Light[x, y];
                    if (l < GameConfig.CaveAmbient.DustMinLight || l > GameConfig.CaveAmbient.DustMaxLight) continue;
                    if (rng.Next(GameConfig.CaveAmbient.DustChance) != 0) continue;

                    Vector2 pos = new Vector2(x * ts + (float)rng.NextDouble() * 15f, y * ts + (float)rng.NextDouble() * 15f);
                    Vector2 vel = new Vector2((float)rng.NextDouble() * 8f - 4f, (float)rng.NextDouble() * 4f - 2f);
                    float life = MathHelper.Lerp(GameConfig.CaveAmbient.DustMinLife, GameConfig.CaveAmbient.DustMaxLife, (float)rng.NextDouble());
                    particles.Spawn(pos, vel, life, DustColor * GameConfig.CaveAmbient.DustAlpha, GameConfig.CaveAmbient.DustSize, 0f, 0.15f, false);
                }
                else if (dripCount < drips.Length && BlockProperties.IsBlockSolid(tile))
                {
                    // --- DRIPS: the same wet ceiling tiles drip again and again ---
                    if (y <= surface + GameConfig.CaveAmbient.DripMinDepth) continue;
                    int hsh = TileVariant.Hash(x, y);
                    if (hsh % GameConfig.CaveAmbient.DripWetSpotMod != 0) continue;
                    if (world.Tiles[x, y + 1] != BlockID.Air) continue;
                    if (world.Light[x, y + 1] < 2) continue;
                    if (rng.Next(GameConfig.CaveAmbient.DripChance) != 0) continue;
                    if (HasDripFrom(x)) continue;

                    int floorY = -1;
                    for (int yy = y + 1; yy <= y + GameConfig.CaveAmbient.DripMaxFall && yy < world.Height; yy++)
                        if (BlockProperties.IsBlockSolid(world.Tiles[x, yy])) { floorY = yy; break; }
                    if (floorY < 0) continue;

                    drips[dripCount].Pos = new Vector2(x * ts + 7 + hsh % 3, y * ts + ts);
                    drips[dripCount].VelY = GameConfig.CaveAmbient.DripStartSpeed;
                    drips[dripCount].FloorY = floorY * ts;
                    drips[dripCount].SourceX = x;
                    dripCount++;
                }
            }
        }

        private bool HasDripFrom(int x)
        {
            for (int i = 0; i < dripCount; i++)
                if (drips[i].SourceX == x) return true;
            return false;
        }

        private void UpdateDrips(float dt)
        {
            for (int i = dripCount - 1; i >= 0; i--)
            {
                drips[i].VelY += GameConfig.CaveAmbient.DripGravity * dt;
                if (drips[i].VelY > GameConfig.CaveAmbient.DripMaxSpeed) drips[i].VelY = GameConfig.CaveAmbient.DripMaxSpeed;
                drips[i].Pos.Y += drips[i].VelY * dt;
                if (drips[i].Pos.Y < drips[i].FloorY) continue;

                // Splash: two droplets up and a flat spread along the floor
                Vector2 hit = new Vector2(drips[i].Pos.X + 1f, drips[i].FloorY - 1f);
                Color splash = WaterColor * 0.8f;
                particles.Spawn(hit, new Vector2(-18f, -22f), 0.25f, splash, 1f, 1f, 0f, false);
                particles.Spawn(hit, new Vector2(18f, -22f), 0.25f, splash, 1f, 1f, 0f, false);
                particles.Spawn(new Vector2(hit.X - 2f, hit.Y), new Vector2(-10f, 0f), 0.12f, splash, 1f, 0f, 0f, false);
                particles.Spawn(new Vector2(hit.X + 1f, hit.Y), new Vector2(10f, 0f), 0.12f, splash, 1f, 0f, 0f, false);

                drips[i] = drips[--dripCount];
            }
        }

        // =========================================================
        //  DRAW
        // =========================================================

        /// <summary>Falling acorns and drips (camera space, after particles). Tinted by the light where they are.</summary>
        public void DrawEffects(SpriteBatch sb, Texture2D pixel)
        {
            int ts = world.TileSize;

            for (int i = 0; i < acornCount; i++)
            {
                int px = (int)acorns[i].Pos.X;
                int py = (int)acorns[i].Pos.Y;
                float b = LightAt(px / ts, py / ts);
                sb.Draw(pixel, new Rectangle(px, py, 4, 4), TileVariant.Lit(AcornBody, b));
                sb.Draw(pixel, new Rectangle(px, py - 1, 4, 1), TileVariant.Lit(AcornCap, b));
                sb.Draw(pixel, new Rectangle(px + 1, py + 1, 1, 1), TileVariant.Lit(AcornShine, b));
            }

            for (int i = 0; i < dripCount; i++)
            {
                int px = (int)drips[i].Pos.X;
                int py = (int)drips[i].Pos.Y;
                float b = LightAt(px / ts, py / ts);
                sb.Draw(pixel, new Rectangle(px, py, 2, 3), TileVariant.Lit(WaterColor, b) * 0.86f);
                sb.Draw(pixel, new Rectangle(px, py, 1, 1), TileVariant.Lit(WaterHighlight, b));
            }
        }

        private float LightAt(int tx, int ty)
        {
            float b = world.GetLight(tx, ty) / 15f;
            return b < 0.25f ? 0.25f : b;
        }
    }
}
