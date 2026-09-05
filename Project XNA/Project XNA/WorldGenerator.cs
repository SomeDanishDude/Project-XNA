using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Procedural terrain: biome bands (meadow / forest / highland), rolling surface with a living grass
    /// top, worm tunnels, chambers and hillside notches, ores, trees and ground clutter.
    /// Tiles are written straight into world.Tiles; the caller runs world.RebuildCaches() afterwards.
    /// </summary>
    public class WorldGenerator
    {
        private NoiseGenerator noiseGen;
        public int WorldSeed { get; private set; }

        /// <summary>Raw biome noise per column (-1 meadow .. 0 forest .. +1 highland). Filled by ComputeBiomeMap.</summary>
        public float[] BiomeBlend;

        // Scratch buffers used only during Generate (allocated per world, never per frame).
        private int[] surfaceCache;
        private float[] chamberColumn;

        // =========================================================
        //  NOISE / BIOMES
        // =========================================================

        /// <summary>Seeds the noise generator without generating terrain (used after loading a save).</summary>
        public void InitNoise(int seed)
        {
            WorldSeed = seed;
            noiseGen = new NoiseGenerator(seed);
        }

        /// <summary>Biome noise for a column: -1 = meadow, 0 = forest, +1 = highland. Bands are 600-1500 tiles wide.</summary>
        public float GetBiome(int x)
        {
            if (noiseGen == null) return 0f;
            return noiseGen.Get1DNoise(x + 20000, GameConfig.Biomes.BandScale, 2, 0.5f, 2f);
        }

        /// <summary>Fills BiomeBlend for every column of the world (one two-octave noise per column).</summary>
        public void ComputeBiomeMap(World world)
        {
            if (BiomeBlend == null || BiomeBlend.Length != world.Width)
                BiomeBlend = new float[world.Width];
            for (int x = 0; x < world.Width; x++)
                BiomeBlend[x] = GetBiome(x);
        }

        /// <summary>
        /// Continuous biome weights for a column (they always sum to 1, so everything that lerps on them is seamless).
        /// Uses the cached map when present, the noise otherwise.
        /// </summary>
        public void GetBiomeWeights(int x, out float wMeadow, out float wForest, out float wHigh)
        {
            float b;
            if (BiomeBlend != null && BiomeBlend.Length > 0)
            {
                if (x < 0) x = 0; else if (x >= BiomeBlend.Length) x = BiomeBlend.Length - 1;
                b = BiomeBlend[x];
            }
            else b = GetBiome(x);

            float edge = GameConfig.Biomes.BandEdge;
            float width = GameConfig.Biomes.BandWidth;
            wMeadow = MathHelper.Clamp((-b - edge) / width, 0f, 1f);
            wHigh = MathHelper.Clamp((b - edge) / width, 0f, 1f);
            wForest = 1f - wMeadow - wHigh;
        }

        /// <summary>Base grass green for a column, blended between the three biome palettes.</summary>
        public Color GetBiomeGrassColor(int x)
        {
            float wMeadow, wForest, wHigh;
            GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);
            Color m = GameConfig.Biomes.MeadowGrass;
            Color f = GameConfig.Biomes.ForestGrass;
            Color h = GameConfig.Biomes.HighlandGrass;
            return new Color(
                (byte)(m.R * wMeadow + f.R * wForest + h.R * wHigh),
                (byte)(m.G * wMeadow + f.G * wForest + h.G * wHigh),
                (byte)(m.B * wMeadow + f.B * wForest + h.B * wHigh));
        }

        // =========================================================
        //  GENERATION
        // =========================================================

        public void Generate(World world, int seed)
        {
            InitNoise(seed);
            ComputeBiomeMap(world);

            int width = world.Width;
            int height = world.Height;
            if (surfaceCache == null || surfaceCache.Length != width) surfaceCache = new int[width];
            if (chamberColumn == null || chamberColumn.Length != height) chamberColumn = new float[height];
            for (int x = 0; x < width; x++)
                surfaceCache[x] = GetSurfaceY(x, height);

            // --- TERRAIN, CAVES AND ORES ---
            for (int x = 0; x < width; x++)
            {
                int surfaceY = surfaceCache[x];
                float wMeadow, wForest, wHigh;
                GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);

                // Highlands thin the soil; rocky outcrops bare the stone completely.
                int dirtDepth = (int)(GameConfig.WorldGen.DirtLayerDepth - GameConfig.Biomes.HighlandDirtReduction * wHigh);
                if (wHigh > 0.5f && noiseGen.Get1DNoise(x + 30000, 0.06f, 1, 0.5f, 2f) > GameConfig.Biomes.HighlandOutcropThreshold)
                    dirtDepth = 0;

                // Hillside notches need the local slope (never carved at depth 0 so the grass lip survives).
                int xl = x - 3 < 0 ? 0 : x - 3;
                int xr = x + 3 >= width ? width - 1 : x + 3;
                bool sloped = Math.Abs(surfaceCache[xr] - surfaceCache[xl]) >= GameConfig.Caves.OverhangSlope;

                // Chamber noise is evaluated on even columns only and reused by the odd neighbour (half the cost).
                bool evalChambers = (x & 1) == 0;

                int caveTop = surfaceY + GameConfig.Caves.MinDepth;
                int caveBottom = Math.Min(height - 1, surfaceY + GameConfig.Caves.MaxDepth);

                for (int y = 0; y < height; y++)
                {
                    if (y < surfaceY) continue; // sky

                    int depth = y - surfaceY;
                    int tile;

                    // -- carve first: carved tiles never pay for ore noise --
                    bool carved = false;
                    if (y >= caveTop && y < caveBottom)
                    {
                        // Chamber noise is refreshed for every row of the band (not just un-wormed rows) so the odd
                        // neighbour never reuses a value from two or more columns back.
                        if (evalChambers)
                            chamberColumn[y] = noiseGen.Get2DNoise(x + 9000, y + 9000, GameConfig.Caves.ChamberScale, 2, 0.5f, 2f);

                        float c = noiseGen.Get2DNoise(x + 3000, y + 3000, GameConfig.Caves.WormScale, 2, 0.5f, 2f);
                        float widen = MathHelper.Clamp((y - caveTop) / GameConfig.Caves.WormWidenDepth, 0f, GameConfig.Caves.WormWidenMax);
                        if (Math.Abs(c) < GameConfig.Caves.WormWidth + widen) carved = true;
                        else if (chamberColumn[y] > GameConfig.Caves.ChamberThreshold) carved = true;
                    }
                    else if (depth >= 1 && depth <= GameConfig.Caves.OverhangMaxDepth && sloped)
                    {
                        if (noiseGen.Get2DNoise(x + 7000, y, GameConfig.Caves.OverhangScale, 2, 0.5f, 2f) > GameConfig.Caves.OverhangThreshold)
                            carved = true;
                    }

                    if (carved)
                    {
                        world.Tiles[x, y] = BlockID.Air;
                        continue;
                    }

                    // -- soil --
                    if (depth < dirtDepth)
                    {
                        tile = (depth == 0) ? BlockID.Grass : BlockID.Dirt;
                        world.Tiles[x, y] = tile;
                        continue;
                    }

                    // -- stone and ores --
                    tile = BlockID.Stone;
                    if (noiseGen.Get2DNoise(x, y, 0.15f, 2, 0.5f, 2.0f) > GameConfig.WorldGen.CopperThreshold)
                        tile = BlockID.Copper;
                    if (depth > GameConfig.WorldGen.IronMinDepth &&
                        noiseGen.Get2DNoise(x + 1000, y + 1000, 0.2f, 2, 0.5f, 2.0f) > GameConfig.WorldGen.IronThreshold)
                        tile = BlockID.Iron;
                    world.Tiles[x, y] = tile;
                }
            }

            // --- WORLD BORDERS (bedrock) ---
            for (int y = 0; y < height; y++)
            {
                world.Tiles[0, y] = BlockID.Stone;
                world.Tiles[width - 1, y] = BlockID.Stone;
            }
            for (int x = 0; x < width; x++)
                world.Tiles[x, height - 1] = BlockID.Stone;

            // --- FLORA ---
            GenerateFlora(world);
        }

        /// <summary>Surface row for a column. Meadows are flatter, highlands taller and more jagged.</summary>
        public int GetSurfaceY(int worldX, int worldHeight)
        {
            float wMeadow, wForest, wHigh;
            GetBiomeWeights(worldX, out wMeadow, out wForest, out wHigh);
            float macroAmp = GameConfig.WorldGen.MacroAmplitude * (1f - 0.5f * wMeadow + 0.9f * wHigh);
            float microAmp = GameConfig.WorldGen.MicroAmplitude * (1f - 0.6f * wMeadow + 1.2f * wHigh);

            float macroNoise = noiseGen.Get1DNoise(worldX, 0.005f, 2, 0.5f, 2.0f);
            float microNoise = noiseGen.Get1DNoise(worldX, 0.04f, 2, 0.5f, 2.0f);
            return (int)(worldHeight * GameConfig.WorldGen.SurfaceHeightBase) + (int)(macroNoise * macroAmp) + (int)(microNoise * microAmp);
        }

        /// <summary>
        /// First solid row in a column (trees and decor are skipped so the player never spawns in a canopy).
        /// </summary>
        public int FindSpawnY(World world, int spawnX)
        {
            for (int y = 0; y < world.Height; y++)
            {
                if (BlockProperties.IsBlockSolid(world.GetTile(spawnX, y)))
                    return y;
            }
            return world.Height / 2;
        }

        /// <summary>
        /// Fills a dirt pad (grass on top) under and around the spawn point so cave carving can never leave the
        /// player standing on a one-tile shell or falling into a chamber. Uses SetTile so caches stay valid.
        /// </summary>
        public void EnsureSpawnPlatform(World world, int spawnX, int spawnY)
        {
            int half = GameConfig.Caves.SpawnPadHalfWidth;
            for (int x = spawnX - half; x <= spawnX + half; x++)
            {
                if (x <= 0 || x >= world.Width - 1) continue;
                for (int y = spawnY; y <= spawnY + GameConfig.Caves.SpawnPadDepth; y++)
                {
                    if (y < 0 || y >= world.Height - 1) continue;
                    int t = world.GetTile(x, y);
                    if (t == BlockID.Air || BlockProperties.IsDecor(t))
                    {
                        int above = world.GetTile(x, y - 1);
                        bool exposed = !BlockProperties.IsBlockSolid(above);
                        world.SetTile(x, y, exposed ? BlockID.Grass : BlockID.Dirt);
                    }
                }
            }
        }

        // =========================================================
        //  FLORA
        // =========================================================

        private void GenerateFlora(World world)
        {
            int width = world.Width;
            int height = world.Height;

            // --- TREES ---
            // Pass 1: which columns want a tree (biome-dependent density threshold).
            bool[] wantsTree = new bool[width];
            for (int x = 1; x < width - 1; x++)
            {
                float wMeadow, wForest, wHigh;
                GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);
                float threshold = GameConfig.WorldGen.TreeDensityThreshold + 0.25f * wMeadow - 0.10f * wForest + 0.30f * wHigh;
                float treeNoise = noiseGen.Get1DNoise(x + 5000, 0.3f, 1, 0.5f, 2.0f);
                wantsTree[x] = treeNoise >= threshold;
            }

            // Pass 2: place them with biome spacing; forests get taller, narrower trees.
            int lastTreeX = -1000;
            for (int x = 1; x < width - 1; x++)
            {
                if (!wantsTree[x]) continue;

                float wMeadow, wForest, wHigh;
                GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);
                bool denseForest = wForest > 0.6f;
                int spacing = GameConfig.WorldGen.TreeMinSpacing - (denseForest ? 1 : 0);
                if (x - lastTreeX < spacing) continue;

                int surfaceY = surfaceCache[x];
                if (surfaceY <= 0 || surfaceY >= height) continue;
                if (world.Tiles[x, surfaceY] != BlockID.Grass) continue; // no trees on bare rock or over notches

                int treeHash = Math.Abs(unchecked(x * 73856093 + WorldSeed) % 1000);
                int trunkHeight = GameConfig.Trees.MinTrunkHeight + (treeHash % GameConfig.Trees.TrunkHeightVariation) + (denseForest ? 2 : 0);
                int shapeType = treeHash % 3;
                if (denseForest && (treeHash & 4) != 0) shapeType = 1;
                int trunkTopY = surfaceY - trunkHeight;
                if (trunkTopY < 4) continue;

                for (int ty = surfaceY - 1; ty >= trunkTopY; ty--)
                    if (world.Tiles[x, ty] == BlockID.Air) world.Tiles[x, ty] = BlockID.Wood;

                PlaceCanopy(world, x, trunkTopY, shapeType);
                lastTreeX = x;
            }

            // --- SURFACE DECORATIONS ---
            for (int x = 1; x < width - 1; x++)
            {
                int surfaceY = surfaceCache[x];
                int decoY = surfaceY - 1;
                if (decoY < 0 || decoY >= height) continue;
                if (world.Tiles[x, decoY] != BlockID.Air) continue;
                int ground = world.Tiles[x, surfaceY];
                if (!BlockProperties.IsBlockSolid(ground)) continue;
                bool onGrass = ground == BlockID.Grass;

                float wMeadow, wForest, wHigh;
                GetBiomeWeights(x, out wMeadow, out wForest, out wHigh);
                float decoNoise = noiseGen.Get1DNoise(x + 10000, 0.5f, 1, 0.5f, 2.0f);

                // Reeds cluster in hollows: the column sits below both flanks.
                int reach = GameConfig.Decor.ReedHollowReach;
                int xl = x - reach < 0 ? 0 : x - reach;
                int xr = x + reach >= width ? width - 1 : x + reach;
                bool hollow = surfaceY >= Math.Max(surfaceCache[xl], surfaceCache[xr]) + GameConfig.Decor.ReedHollowDepth;
                if (hollow && onGrass && decoNoise > GameConfig.Decor.ReedNoiseMin)
                {
                    world.Tiles[x, decoY] = BlockID.Reed;
                    continue;
                }

                // Pebbles: anywhere, and much more common on highland rock.
                float pebbleLo = GameConfig.Decor.PebbleLo - GameConfig.Decor.PebbleHighlandWiden * wHigh;
                if (decoNoise >= pebbleLo && decoNoise < GameConfig.Decor.PebbleHi)
                {
                    world.Tiles[x, decoY] = BlockID.Pebble;
                    continue;
                }

                // Bushes: grassy meadows and forests only.
                if (onGrass && decoNoise >= GameConfig.Decor.BushLo && decoNoise < GameConfig.Decor.BushHi && wMeadow + wForest > 0.5f)
                {
                    world.Tiles[x, decoY] = BlockID.Bush;
                    continue;
                }

                if (!onGrass) continue;

                // Flowers: wide band in meadows, closes in highlands.
                float flowerLo = 0.65f - 0.10f * wMeadow;
                float flowerHi = 0.75f + 0.10f * wMeadow - 0.10f * wHigh;
                if (decoNoise >= flowerLo && decoNoise < flowerHi)
                {
                    world.Tiles[x, decoY] = BlockID.Flower;
                    continue;
                }

                // Tall grass: broad in meadows, sparse on highlands.
                float grassLo = 0.20f - 0.15f * wMeadow + 0.30f * wHigh;
                float grassHi = 0.65f + 0.10f * wMeadow;
                if (decoNoise > grassLo && decoNoise < grassHi)
                    world.Tiles[x, decoY] = BlockID.TallGrass;
            }
        }

        private void PlaceCanopy(World world, int baseX, int trunkTopY, int shapeType)
        {
            int canopyTop;
            if (shapeType == 0) canopyTop = trunkTopY - 2;       // standard
            else if (shapeType == 1) canopyTop = trunkTopY - 3;  // tall / narrow
            else canopyTop = trunkTopY - 1;                      // wide / flat

            for (int cy = canopyTop; cy <= trunkTopY; cy++)
            {
                int rowWidth;
                if (shapeType == 0) rowWidth = (cy == canopyTop) ? 1 : 2;
                else if (shapeType == 1) rowWidth = (cy == canopyTop) ? 0 : 1;
                else rowWidth = (cy == canopyTop) ? 2 : 3;

                for (int cx = baseX - rowWidth; cx <= baseX + rowWidth; cx++)
                {
                    if (cx == baseX && cy >= trunkTopY) continue;
                    if (cx <= 0 || cx >= world.Width - 1 || cy < 0 || cy >= world.Height) continue;
                    if (world.Tiles[cx, cy] == BlockID.Air) world.Tiles[cx, cy] = BlockID.Leaves;
                }
            }
        }
    }
}
