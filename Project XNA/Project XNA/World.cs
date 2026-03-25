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
            PlayerPlacedBlocks.Clear();
        }

        public int GetTile(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return 0;
            return Tiles[x, y];
        }

        public void SetTile(int x, int y, int value)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            Tiles[x, y] = value;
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
