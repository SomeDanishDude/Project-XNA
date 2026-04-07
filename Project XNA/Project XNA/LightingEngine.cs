using System;
using System.Collections.Generic;

namespace Project_XNA
{
    public class LightingEngine
    {
        private World world;
        public int CurrentSunlightLevel = GameConfig.Lighting.MaxLightLevel;

        public LightingEngine(World world)
        {
            this.world = world;
        }

        public void SetSunlightLevel(int level)
        {
            if (level != CurrentSunlightLevel)
            {
                CurrentSunlightLevel = level;
                RecomputeGlobalLighting();
            }
        }

        public void RecomputeGlobalLighting()
        {
            // Phase 1: Clear all light to 0
            Array.Clear(world.Light, 0, world.Light.Length);

            // Phase 2: Sunlight columns — walk each column top-to-bottom
            for (int x = 0; x < world.Width; x++)
            {
                for (int y = 0; y < world.Height; y++)
                {
                    if (!world.IsBlockOpaque(world.Tiles[x, y]))
                        world.Light[x, y] = (byte)CurrentSunlightLevel;
                    else
                        break;
                }
            }

            // Phase 3: Seed torches
            for (int x = 0; x < world.Width; x++)
                for (int y = 0; y < world.Height; y++)
                    if (world.Tiles[x, y] == BlockID.Torch)
                        world.Light[x, y] = (byte)GameConfig.Lighting.MaxLightLevel;

            // Phase 4: BFS spread over entire world
            SpreadLightRegion(0, 0, world.Width, world.Height);
        }

        public void SpreadLightRegion(int minX, int minY, int maxX, int maxY)
        {
            Queue<int> queueX = new Queue<int>();
            Queue<int> queueY = new Queue<int>();
            Queue<byte> queueL = new Queue<byte>();

            int[] sdx = new int[] { -1, 1, 0, 0 };
            int[] sdy = new int[] { 0, 0, -1, 1 };

            // Optimized seeding: only seed tiles on light/dark boundaries
            for (int x = minX; x < maxX; x++)
            {
                for (int y = minY; y < maxY; y++)
                {
                    byte l = world.GetLight(x, y);
                    if (l <= 1) continue;

                    bool needsSpread = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + sdx[d];
                        int ny = y + sdy[d];
                        if (nx < minX || nx >= maxX || ny < minY || ny >= maxY) continue;
                        if (world.GetLight(nx, ny) < l - 1)
                        {
                            needsSpread = true;
                            break;
                        }
                    }
                    if (needsSpread)
                    {
                        queueX.Enqueue(x);
                        queueY.Enqueue(y);
                        queueL.Enqueue(l);
                    }
                }
            }

            // BFS spread
            int[] dx = new int[] { -1, 1, 0, 0 };
            int[] dy = new int[] { 0, 0, -1, 1 };

            while (queueX.Count > 0)
            {
                int x = queueX.Dequeue();
                int y = queueY.Dequeue();
                byte level = queueL.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dx[d];
                    int ny = y + dy[d];

                    int neighborTile = world.GetTile(nx, ny);
                    int reduction = world.IsBlockOpaque(neighborTile) ? GameConfig.Lighting.OpaqueReduction : GameConfig.Lighting.TransparentReduction;
                    int newLevel = level - reduction;

                    if (newLevel > 0 && newLevel > world.GetLight(nx, ny))
                    {
                        world.SetLight(nx, ny, (byte)newLevel);
                        queueX.Enqueue(nx);
                        queueY.Enqueue(ny);
                        queueL.Enqueue((byte)newLevel);
                    }
                }
            }
        }

        public void UpdateLighting(int centerX, int centerY)
        {
            int radius = GameConfig.Lighting.LightUpdateRadius;

            // Phase 1: Clear light in the affected radius
            for (int x = centerX - radius; x <= centerX + radius; x++)
                for (int y = centerY - radius; y <= centerY + radius; y++)
                    world.SetLight(x, y, 0);

            // Phase 2: Re-apply sunlight columns
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                int startY = centerY - radius;
                byte aboveLight = world.GetLight(x, startY - 1);
                int aboveTile = world.GetTile(x, startY - 1);
                bool sunlightActive = !world.IsBlockOpaque(aboveTile) && aboveLight >= (byte)CurrentSunlightLevel;

                for (int y = startY; y <= centerY + radius; y++)
                {
                    int tile = world.GetTile(x, y);
                    if (sunlightActive && !world.IsBlockOpaque(tile))
                        world.SetLight(x, y, (byte)CurrentSunlightLevel);
                    else if (world.IsBlockOpaque(tile))
                        sunlightActive = false;
                }
            }

            // Phase 3: Re-seed torches
            for (int x = centerX - radius; x <= centerX + radius; x++)
                for (int y = centerY - radius; y <= centerY + radius; y++)
                    if (world.GetTile(x, y) == BlockID.Torch)
                        world.SetLight(x, y, 15);

            // Phase 4: BFS spread
            SpreadLightRegion(centerX - radius - 1, centerY - radius - 1, centerX + radius + 2, centerY + radius + 2);
        }
    }
}
