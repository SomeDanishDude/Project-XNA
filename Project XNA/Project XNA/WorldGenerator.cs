using System;

namespace Project_XNA
{
    public class WorldGenerator
    {
        private NoiseGenerator noiseGen;
        public int WorldSeed { get; private set; }

        public void Generate(World world, int seed)
        {
            WorldSeed = seed;
            noiseGen = new NoiseGenerator(seed);

            // --- TERRAIN ---
            for (int x = 0; x < world.Width; x++)
            {
                int surfaceY = GetSurfaceY(x, world.Height);

                for (int y = 0; y < world.Height; y++)
                {
                    if (y < surfaceY)
                    {
                        // Air
                    }
                    else if (y < surfaceY + GameConfig.WorldGen.DirtLayerDepth)
                    {
                        world.Tiles[x, y] = BlockID.Dirt;
                    }
                    else
                    {
                        int blockType = BlockID.Stone;
                        if (noiseGen.Get2DNoise(x, y, 0.15f, 2, 0.5f, 2.0f) > GameConfig.WorldGen.CopperThreshold)
                            blockType = BlockID.Copper;
                        if (y > surfaceY + GameConfig.WorldGen.IronMinDepth && noiseGen.Get2DNoise(x + 1000, y + 1000, 0.2f, 2, 0.5f, 2.0f) > GameConfig.WorldGen.IronThreshold)
                            blockType = BlockID.Iron;
                        world.Tiles[x, y] = blockType;
                    }
                }
            }

            // --- WORLD BORDERS (bedrock) ---
            for (int y = 0; y < world.Height; y++)
            {
                world.Tiles[0, y] = BlockID.Stone;
                world.Tiles[world.Width - 1, y] = BlockID.Stone;
            }
            for (int x = 0; x < world.Width; x++)
            {
                world.Tiles[x, world.Height - 1] = BlockID.Stone;
            }

            // --- FLORA ---
            GenerateFlora(world);
        }

        public int GetSurfaceY(int worldX, int worldHeight)
        {
            float macroNoise = noiseGen.Get1DNoise(worldX, 0.005f, 2, 0.5f, 2.0f);
            float microNoise = noiseGen.Get1DNoise(worldX, 0.04f, 2, 0.5f, 2.0f);
            return (int)(worldHeight * GameConfig.WorldGen.SurfaceHeightBase) + (int)(macroNoise * GameConfig.WorldGen.MacroAmplitude) + (int)(microNoise * GameConfig.WorldGen.MicroAmplitude);
        }

        /// <summary>
        /// Find the spawn Y for the player at a given X coordinate.
        /// </summary>
        public int FindSpawnY(World world, int spawnX)
        {
            for (int y = 0; y < world.Height; y++)
            {
                if (world.GetTile(spawnX, y) != BlockID.Air)
                    return y;
            }
            return world.Height / 2;
        }

        private void GenerateFlora(World world)
        {
            // --- TREE GENERATION ---
            for (int worldX = 1; worldX < world.Width - 1; worldX++)
            {
                float treeNoise = noiseGen.Get1DNoise(worldX + 5000, 0.3f, 1, 0.5f, 2.0f);
                if (treeNoise < GameConfig.WorldGen.TreeDensityThreshold) continue;

                bool tooClose = false;
                for (int checkX = worldX - GameConfig.WorldGen.TreeMinSpacing; checkX < worldX; checkX++)
                {
                    float otherNoise = noiseGen.Get1DNoise(checkX + 5000, 0.3f, 1, 0.5f, 2.0f);
                    if (otherNoise >= GameConfig.WorldGen.TreeDensityThreshold) { tooClose = true; break; }
                }
                if (tooClose) continue;

                int surfaceY = GetSurfaceY(worldX, world.Height);
                int treeHash = Math.Abs((worldX * 73856093 + WorldSeed) % 1000);
                int trunkHeight = GameConfig.Trees.MinTrunkHeight + (treeHash % GameConfig.Trees.TrunkHeightVariation);
                int shapeType = treeHash % 3;
                int trunkTopY = surfaceY - trunkHeight;

                for (int ty = surfaceY - 1; ty >= trunkTopY; ty--)
                    if (world.GetTile(worldX, ty) == BlockID.Air) world.SetTile(worldX, ty, BlockID.Wood);

                PlaceCanopy(world, worldX, trunkTopY, shapeType);
            }

            // --- SURFACE DECORATIONS ---
            for (int worldX = 1; worldX < world.Width - 1; worldX++)
            {
                int surfaceY = GetSurfaceY(worldX, world.Height);
                int decoY = surfaceY - 1;
                if (decoY < 0 || decoY >= world.Height) continue;
                if (world.Tiles[worldX, decoY] != BlockID.Air) continue;

                float decoNoise = noiseGen.Get1DNoise(worldX + 10000, 0.5f, 1, 0.5f, 2.0f);
                if (decoNoise > 0.2f && decoNoise < 0.65f)
                    world.Tiles[worldX, decoY] = BlockID.TallGrass;
                else if (decoNoise >= 0.65f && decoNoise < 0.75f)
                    world.Tiles[worldX, decoY] = BlockID.Flower;
            }
        }

        private void PlaceCanopy(World world, int baseX, int trunkTopY, int shapeType)
        {
            if (shapeType == 0) // Standard
            {
                int canopyTop = trunkTopY - 2;
                for (int cy = canopyTop; cy <= trunkTopY; cy++)
                {
                    int rowWidth = (cy == canopyTop) ? 1 : 2;
                    for (int cx = baseX - rowWidth; cx <= baseX + rowWidth; cx++)
                    {
                        if (cx == baseX && cy >= trunkTopY) continue;
                        if (world.GetTile(cx, cy) == BlockID.Air) world.SetTile(cx, cy, BlockID.Leaves);
                    }
                }
            }
            else if (shapeType == 1) // Tall/narrow
            {
                int canopyTop = trunkTopY - 3;
                for (int cy = canopyTop; cy <= trunkTopY; cy++)
                {
                    int rowWidth = (cy == canopyTop) ? 0 : 1;
                    for (int cx = baseX - rowWidth; cx <= baseX + rowWidth; cx++)
                    {
                        if (cx == baseX && cy >= trunkTopY) continue;
                        if (world.GetTile(cx, cy) == BlockID.Air) world.SetTile(cx, cy, BlockID.Leaves);
                    }
                }
            }
            else // Wide/flat
            {
                int canopyTop = trunkTopY - 1;
                for (int cy = canopyTop; cy <= trunkTopY; cy++)
                {
                    int rowWidth = (cy == canopyTop) ? 2 : 3;
                    for (int cx = baseX - rowWidth; cx <= baseX + rowWidth; cx++)
                    {
                        if (cx == baseX && cy >= trunkTopY) continue;
                        if (world.GetTile(cx, cy) == BlockID.Air) world.SetTile(cx, cy, BlockID.Leaves);
                    }
                }
            }
        }
    }
}
