using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class World
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int TileSize { get; private set; }
        public int[,] Tiles;
        public byte[,] Light;
        public HashSet<Point> PlayerPlacedBlocks = new HashSet<Point>();

        /// <summary>First solid tile row per column (the natural ground line). Rebuilt by RebuildCaches, kept current by SetTile.</summary>
        public int[] SurfaceHeight;

        /// <summary>Every tile that emits light (torches, glowing fungus...). Kept current by SetTile; lets lighting skip whole-world scans.</summary>
        public HashSet<Point> LightSources = new HashSet<Point>();

        public World(int tileSize)
        {
            TileSize = tileSize;
        }

        public void Initialize(int width, int height)
        {
            Width = width;
            Height = height;
            Tiles = new int[width, height];
            Light = new byte[width, height];
            SurfaceHeight = new int[width];
            PlayerPlacedBlocks.Clear();
            LightSources.Clear();
        }

        // --- TILE ACCESS ---

        public int GetTile(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return 0;
            return Tiles[x, y];
        }

        /// <summary>Sets a tile and keeps the surface-height cache and light-source registry in sync.</summary>
        public void SetTile(int x, int y, int value)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            int old = Tiles[x, y];
            if (old == value) return;
            Tiles[x, y] = value;

            if (BlockProperties.GetLightEmission(old) > 0) LightSources.Remove(new Point(x, y));
            if (BlockProperties.GetLightEmission(value) > 0) LightSources.Add(new Point(x, y));

            if (SurfaceHeight != null)
            {
                bool oldSolid = BlockProperties.IsBlockSolid(old);
                bool newSolid = BlockProperties.IsBlockSolid(value);
                if (oldSolid != newSolid && y <= SurfaceHeight[x])
                    RefreshSurfaceColumn(x);
            }
        }

        public byte GetLight(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return 15;
            return Light[x, y];
        }

        public void SetLight(int x, int y, byte value)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            Light[x, y] = value;
        }

        // --- CACHES ---

        /// <summary>
        /// Recomputes the per-column surface heights and the light-source registry from the tile array.
        /// Call once after world generation or after loading a save (tiles written directly, bypassing SetTile).
        /// </summary>
        public void RebuildCaches()
        {
            if (SurfaceHeight == null || SurfaceHeight.Length != Width) SurfaceHeight = new int[Width];
            for (int x = 0; x < Width; x++)
                RefreshSurfaceColumn(x);

            LightSources.Clear();
            for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (BlockProperties.GetLightEmission(Tiles[x, y]) > 0)
                        LightSources.Add(new Point(x, y));
        }

        /// <summary>Rescans one column for its first solid tile (trees and decor are not solid, so they are skipped).</summary>
        public void RefreshSurfaceColumn(int x)
        {
            if (x < 0 || x >= Width || SurfaceHeight == null) return;
            int y = 0;
            while (y < Height - 1 && !BlockProperties.IsBlockSolid(Tiles[x, y])) y++;
            SurfaceHeight[x] = y;
        }

        /// <summary>Surface row for a column, clamped to the world so callers never need bounds checks.</summary>
        public int GetSurfaceHeight(int x)
        {
            if (SurfaceHeight == null || Width == 0) return Height / 2;
            if (x < 0) x = 0; else if (x >= Width) x = Width - 1;
            return SurfaceHeight[x];
        }

        /// <summary>True when the tile row lies below the natural ground line of its column (inside the earth).</summary>
        public bool IsBelowSurface(int x, int y)
        {
            return y > GetSurfaceHeight(x);
        }

        // --- BLOCK QUERIES ---

        public bool IsBlockSolid(int blockId)
        {
            return BlockProperties.IsBlockSolid(blockId);
        }

        public bool IsBlockOpaque(int blockId)
        {
            return BlockProperties.IsBlockOpaque(blockId);
        }

        /// <summary>
        /// Checks if a tile is solid, including player-placed flora blocks.
        /// </summary>
        public bool IsTileSolidAt(int x, int y)
        {
            int tile = GetTile(x, y);
            if (IsBlockSolid(tile)) return true;
            // Player-placed flora blocks (like wood) become solid
            if (tile != 0 && PlayerPlacedBlocks.Contains(new Point(x, y))) return true;
            return false;
        }

        /// <summary>
        /// Returns the BlockID of a nearby crafting station, or BlockID.Air if none found.
        /// </summary>
        public int GetNearbyStation(Rectangle playerBounds, int range)
        {
            int cx = playerBounds.Center.X / TileSize;
            int cy = playerBounds.Center.Y / TileSize;
            for (int x = cx - range; x <= cx + range; x++)
                for (int y = cy - range; y <= cy + range; y++)
                    if (GetTile(x, y) == BlockID.Workbench)
                        return BlockID.Workbench;
            return BlockID.Air;
        }

        /// <summary>
        /// Checks if a rectangle overlaps with any solid block in the world.
        /// </summary>
        public bool CheckCollision(Rectangle rect)
        {
            int leftTile = (int)Math.Floor((float)rect.Left / TileSize);
            int rightTile = (int)Math.Floor((float)(rect.Right - 1) / TileSize);
            int topTile = (int)Math.Floor((float)rect.Top / TileSize);
            int bottomTile = (int)Math.Floor((float)(rect.Bottom - 1) / TileSize);

            for (int y = topTile; y <= bottomTile; y++)
            {
                for (int x = leftTile; x <= rightTile; x++)
                {
                    if (IsTileSolidAt(x, y))
                        return true;
                }
            }
            return false;
        }
    }
}
