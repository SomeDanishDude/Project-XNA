using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class Chunk
    {
        public const int Size = 32;
        public int[,] Tiles { get; private set; }
        public byte[,] Light { get; private set; }
        public Point Position { get; private set; }

        public Chunk(Point position)
        {
            Position = position;
            Tiles = new int[Size, Size];
            Light = new byte[Size, Size]; // 0 = full darkness, 15 = full brightness
        }
    }
}
