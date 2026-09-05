using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class TreeSystem
    {
        private World world;
        private LightingEngine lighting;
        public Dictionary<Point, float> SaplingTimers = new Dictionary<Point, float>();
        public static readonly float SaplingGrowthTime = GameConfig.Trees.SaplingGrowthTime;

        /// <summary>Tiles removed by the most recent ChopTree call (for visual effects).</summary>
        public List<Point> LastChoppedWood = new List<Point>();
        public List<Point> LastChoppedLeaves = new List<Point>();

        public TreeSystem(World world, LightingEngine lighting)
        {
            this.world = world;
            this.lighting = lighting;
        }

        public void UpdateSaplings(float dt, List<ItemEntity> itemEntities)
        {
            List<Point> grownSaplings = new List<Point>();

            foreach (var kvp in SaplingTimers)
            {
                float newTime = kvp.Value + dt;
                if (newTime >= SaplingGrowthTime)
                {
                    grownSaplings.Add(kvp.Key);
                }
            }

            // Update timers (can't modify during foreach)
            List<Point> keys = new List<Point>(SaplingTimers.Keys);
            foreach (Point key in keys)
            {
                SaplingTimers[key] = SaplingTimers[key] + dt;
            }

            // Grow completed saplings
            foreach (Point p in grownSaplings)
            {
                SaplingTimers.Remove(p);
                if (world.GetTile(p.X, p.Y) == BlockID.Acorn)
                    GrowTree(p.X, p.Y, itemEntities);
            }
        }

        public void ChopTree(int startX, int startY, List<ItemEntity> itemEntities,
            Dictionary<Point, int> blockDamage, Dictionary<Point, float> blockDamageTimers)
        {
            List<Point> woodBlocks = LastChoppedWood;
            List<Point> leafBlocks = LastChoppedLeaves;
            woodBlocks.Clear();
            leafBlocks.Clear();

            // Trace trunk upward
            int y = startY;
            while (world.GetTile(startX, y) == BlockID.Wood)
            {
                woodBlocks.Add(new Point(startX, y));
                y--;
            }
            // Trace trunk downward
            y = startY + 1;
            while (world.GetTile(startX, y) == BlockID.Wood)
            {
                woodBlocks.Add(new Point(startX, y));
                y++;
            }

            // BFS from top wood blocks to find connected leaves
            if (woodBlocks.Count > 0)
            {
                int topY = int.MaxValue;
                foreach (Point w in woodBlocks)
                    if (w.Y < topY) topY = w.Y;

                Queue<Point> queue = new Queue<Point>();
                HashSet<Point> visited = new HashSet<Point>();
                int[] dx = { -1, 1, 0, 0 };
                int[] dy = { 0, 0, -1, 1 };

                foreach (Point w in woodBlocks)
                {
                    if (w.Y <= topY + 2)
                    {
                        for (int d = 0; d < 4; d++)
                        {
                            Point nb = new Point(w.X + dx[d], w.Y + dy[d]);
                            if (world.GetTile(nb.X, nb.Y) == BlockID.Leaves && !visited.Contains(nb))
                            {
                                queue.Enqueue(nb);
                                visited.Add(nb);
                            }
                        }
                    }
                }

                HashSet<Point> woodSet = new HashSet<Point>(woodBlocks);
                while (queue.Count > 0)
                {
                    Point cur = queue.Dequeue();
                    if (Math.Abs(cur.X - startX) > 3 || Math.Abs(cur.Y - topY) > 5) continue;

                    bool foreignTrunk = false;
                    for (int d = 0; d < 4; d++)
                    {
                        Point adj = new Point(cur.X + dx[d], cur.Y + dy[d]);
                        if (world.GetTile(adj.X, adj.Y) == BlockID.Wood && !woodSet.Contains(adj))
                        { foreignTrunk = true; break; }
                    }
                    if (foreignTrunk) continue;

                    leafBlocks.Add(cur);

                    for (int d = 0; d < 4; d++)
                    {
                        Point nb = new Point(cur.X + dx[d], cur.Y + dy[d]);
                        if (!visited.Contains(nb) && world.GetTile(nb.X, nb.Y) == BlockID.Leaves)
                        {
                            visited.Add(nb);
                            queue.Enqueue(nb);
                        }
                    }
                }
            }

            // Destroy wood, drop Wood items
            foreach (Point w in woodBlocks)
            {
                world.SetTile(w.X, w.Y, BlockID.Air);
                world.PlayerPlacedBlocks.Remove(w);
                Vector2 dropPos = new Vector2(w.X * world.TileSize + world.TileSize / 2f, w.Y * world.TileSize + world.TileSize / 2f);
                itemEntities.Add(new ItemEntity(BlockID.Wood, dropPos));
                blockDamage.Remove(w);
                blockDamageTimers.Remove(w);
            }

            // Destroy leaves, 10% chance to drop Acorn
            Random rng = new Random(startX * 1000 + startY);
            foreach (Point l in leafBlocks)
            {
                world.SetTile(l.X, l.Y, BlockID.Air);
                world.PlayerPlacedBlocks.Remove(l);
                blockDamage.Remove(l);
                blockDamageTimers.Remove(l);

                if (rng.Next(GameConfig.Trees.AcornDropChance) == 0)
                {
                    Vector2 dropPos = new Vector2(l.X * world.TileSize + world.TileSize / 2f, l.Y * world.TileSize + world.TileSize / 2f);
                    itemEntities.Add(new ItemEntity(BlockID.Acorn, dropPos));
                }
            }
        }

        public void GrowTree(int baseX, int baseY, List<ItemEntity> itemEntities)
        {
            if (world.GetTile(baseX, baseY) == BlockID.Acorn)
            {
                world.SetTile(baseX, baseY, BlockID.Air);
                world.PlayerPlacedBlocks.Remove(new Point(baseX, baseY));
            }

            Random rng = new Random(baseX * 73856093 + baseY * 19349663);
            int trunkHeight = GameConfig.Trees.MinTrunkHeight + rng.Next(GameConfig.Trees.TrunkHeightVariation);
            int shapeType = rng.Next(3);

            for (int ty = baseY; ty >= baseY - trunkHeight + 1; ty--)
            {
                if (world.GetTile(baseX, ty) == BlockID.Air)
                    world.SetTile(baseX, ty, BlockID.Wood);
            }

            int trunkTopY = baseY - trunkHeight + 1;
            PlaceCanopy(baseX, trunkTopY, shapeType);
            lighting.UpdateLighting(baseX, trunkTopY);
        }

        private void PlaceCanopy(int baseX, int trunkTopY, int shapeType)
        {
            if (shapeType == 0)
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
            else if (shapeType == 1)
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
            else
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
