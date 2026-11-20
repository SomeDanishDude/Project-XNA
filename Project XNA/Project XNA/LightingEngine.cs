using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class LightingEngine
    {
        private World world;
        public int CurrentSunlightLevel = GameConfig.Lighting.MaxLightLevel;

        // Reused BFS queues (avoid reallocating on every recompute)
        private Queue<int> queueX = new Queue<int>();
        private Queue<int> queueY = new Queue<int>();
        private Queue<byte> queueL = new Queue<byte>();

        private static readonly int[] dx4 = new int[] { -1, 1, 0, 0 };
        private static readonly int[] dy4 = new int[] { 0, 0, -1, 1 };

        // First opaque row per column from the last full relight (the bottom of the sunlit shaft)
        private int[] firstOpaque;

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

        /// <summary>
        /// Full relight of the world. Cost is bounded by the sunlit band plus a box around each light
        /// source instead of the whole tile array, so it stays cheap on 8400x2400 worlds.
        /// </summary>
        public void RecomputeGlobalLighting()
        {
            // Phase 1: Clear all light to 0
            Array.Clear(world.Light, 0, world.Light.Length);

            // Phase 2: Sunlight columns - walk each column top-to-bottom until the first opaque tile
            if (firstOpaque == null || firstOpaque.Length != world.Width) firstOpaque = new int[world.Width];
            byte sun = (byte)CurrentSunlightLevel;
            for (int x = 0; x < world.Width; x++)
            {
                int y = 0;
                while (y < world.Height && !world.IsBlockOpaque(world.Tiles[x, y]))
                {
                    world.Light[x, y] = sun;
                    y++;
                }
                firstOpaque[x] = y;
            }

            // Phase 3: Seed light-emitting tiles (torches, glowing fungus...)
            foreach (Point p in world.LightSources)
            {
                byte e = BlockProperties.GetLightEmission(world.Tiles[p.X, p.Y]);
                if (e > world.Light[p.X, p.Y]) world.Light[p.X, p.Y] = e;
            }

            // Phase 4: Seed the BFS only from sunlit cells that border a non-sunlit cell (the bottom of each
            // shaft and the steps where a neighbouring column is shallower) plus boxes around light sources.
            // Cost is O(width + terrain relief) instead of O(width x deepest shaft).
            if (sun > 1)
            {
                for (int x = 0; x < world.Width; x++)
                {
                    int fo = firstOpaque[x];
                    if (fo == 0) continue;
                    int left = x > 0 ? firstOpaque[x - 1] : fo;
                    int right = x < world.Width - 1 ? firstOpaque[x + 1] : fo;
                    int from = Math.Min(fo - 1, Math.Min(left, right));
                    if (from < 0) from = 0;
                    for (int y = from; y < fo; y++)
                    {
                        queueX.Enqueue(x);
                        queueY.Enqueue(y);
                        queueL.Enqueue(world.Light[x, y]);
                    }
                }
            }
            int radius = GameConfig.Lighting.MaxLightLevel + 1;
            foreach (Point p in world.LightSources)
                SeedRegion(p.X - radius, p.Y - radius, p.X + radius + 1, p.Y + radius + 1);
            RunSpread();
        }

        /// <summary>Seeds the boundary tiles of a region and spreads light from them (legacy entry point).</summary>
        public void SpreadLightRegion(int minX, int minY, int maxX, int maxY)
        {
            SeedRegion(minX, minY, maxX, maxY);
            RunSpread();
        }

        /// <summary>Enqueues every lit tile in the region that has a darker neighbour (a light/dark boundary).</summary>
        private void SeedRegion(int minX, int minY, int maxX, int maxY)
        {
            if (minX < 0) minX = 0;
            if (minY < 0) minY = 0;
            if (maxX > world.Width) maxX = world.Width;
            if (maxY > world.Height) maxY = world.Height;

            for (int x = minX; x < maxX; x++)
            {
                for (int y = minY; y < maxY; y++)
                {
                    byte l = world.Light[x, y];
                    if (l <= 1) continue;

                    bool needsSpread = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + dx4[d];
                        int ny = y + dy4[d];
                        if (nx < 0 || nx >= world.Width || ny < 0 || ny >= world.Height) continue;
                        if (world.Light[nx, ny] < l - 1)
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
        }

        /// <summary>Breadth-first light propagation from everything currently queued.</summary>
        private void RunSpread()
        {
            while (queueX.Count > 0)
            {
                int x = queueX.Dequeue();
                int y = queueY.Dequeue();
                byte level = queueL.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dx4[d];
                    int ny = y + dy4[d];
                    if (nx < 0 || nx >= world.Width || ny < 0 || ny >= world.Height) continue;

                    int neighborTile = world.Tiles[nx, ny];
                    int reduction = world.IsBlockOpaque(neighborTile) ? GameConfig.Lighting.OpaqueReduction : GameConfig.Lighting.TransparentReduction;
                    int newLevel = level - reduction;

                    if (newLevel > 0 && newLevel > world.Light[nx, ny])
                    {
                        world.Light[nx, ny] = (byte)newLevel;
                        queueX.Enqueue(nx);
                        queueY.Enqueue(ny);
                        queueL.Enqueue((byte)newLevel);
                    }
                }
            }
        }

        /// <summary>Local relight around a changed tile (radius GameConfig.Lighting.LightUpdateRadius).</summary>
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

            // Phase 3: Re-seed light emitters in the radius
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                for (int y = centerY - radius; y <= centerY + radius; y++)
                {
                    byte e = BlockProperties.GetLightEmission(world.GetTile(x, y));
                    if (e > 0 && e > world.GetLight(x, y))
                        world.SetLight(x, y, e);
                }
            }

            // Phase 4: BFS spread
            SpreadLightRegion(centerX - radius - 1, centerY - radius - 1, centerX + radius + 2, centerY + radius + 2);
        }
    }
}
