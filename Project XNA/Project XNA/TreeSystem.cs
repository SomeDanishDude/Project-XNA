using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Saplings, tree growth and felling. Chopping removes the trunk at once and hands the canopy to
    /// EcologySystem (via LastChoppedLeaves), which lets it fall apart leaf by leaf.
    /// </summary>
    public class TreeSystem
    {
        private World world;
        private LightingEngine lighting;
        public Dictionary<Point, float> SaplingTimers = new Dictionary<Point, float>();
        public static readonly float SaplingGrowthTime = GameConfig.Trees.SaplingGrowthTime;

        /// <summary>Trunk tiles removed by the most recent ChopTree call (for visual effects).</summary>
        public List<Point> LastChoppedWood = new List<Point>();
        /// <summary>
        /// Canopy tiles of the most recent ChopTree call. They are still Leaves in the world: EcologySystem
        /// drains this list and decays them over a few seconds (leaf particles, acorn drops).
        /// </summary>
        public List<Point> LastChoppedLeaves = new List<Point>();

        // Reused per frame so sapling bookkeeping never allocates.
        private List<Point> saplingKeys = new List<Point>();
        private List<Point> grownSaplings = new List<Point>();

        public TreeSystem(World world, LightingEngine lighting)
        {
            this.world = world;
            this.lighting = lighting;
        }

        // --- SAPLINGS ---

        public void UpdateSaplings(float dt, List<ItemEntity> itemEntities)
        {
            if (SaplingTimers.Count == 0) return;

            saplingKeys.Clear();
            grownSaplings.Clear();
            foreach (Point key in SaplingTimers.Keys)
                saplingKeys.Add(key);

            for (int i = 0; i < saplingKeys.Count; i++)
            {
                Point key = saplingKeys[i];
                float t = SaplingTimers[key] + dt;
                SaplingTimers[key] = t;
                if (t >= SaplingGrowthTime) grownSaplings.Add(key);
            }

            for (int i = 0; i < grownSaplings.Count; i++)
            {
                Point p = grownSaplings[i];
                SaplingTimers.Remove(p);
                if (world.GetTile(p.X, p.Y) == BlockID.Acorn)
                    GrowTree(p.X, p.Y, itemEntities);
            }
        }

        /// <summary>Growth progress (0..1) of the sapling at a tile; 1 when it has no timer (e.g. a freshly placed acorn).</summary>
        public float GetSaplingGrowth01(int x, int y)
        {
            float t;
            if (SaplingTimers.TryGetValue(new Point(x, y), out t))
                return MathHelper.Clamp(t / SaplingGrowthTime, 0f, 1f);
            return 1f;
        }

        // --- CHOPPING ---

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

            // Destroy wood at once, drop Wood items
            foreach (Point w in woodBlocks)
            {
                world.SetTile(w.X, w.Y, BlockID.Air);
                world.PlayerPlacedBlocks.Remove(w);
                Vector2 dropPos = new Vector2(w.X * world.TileSize + world.TileSize / 2f, w.Y * world.TileSize + world.TileSize / 2f);
                itemEntities.Add(new ItemEntity(BlockID.Wood, dropPos));
                blockDamage.Remove(w);
                blockDamageTimers.Remove(w);
            }

            // Leaves stay in the world. EcologySystem drains LastChoppedLeaves and lets the crown rain down
            // over ~5 s with leaf particles and the acorn drop chance (GameConfig.Trees.AcornDropChance).
            foreach (Point l in leafBlocks)
            {
                blockDamage.Remove(l);
                blockDamageTimers.Remove(l);
            }
        }

        // --- GROWING ---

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
                    if (world.GetTile(cx, cy) == BlockID.Air) world.SetTile(cx, cy, BlockID.Leaves);
                }
            }
        }
    }
}
