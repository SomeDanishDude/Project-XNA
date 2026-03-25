using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static class BlockProperties
    {
        // Air(0), Dirt(1), Stone(2), Copper(3), Iron(4), Torch(5), Wood(6), Leaves(7), Sapling(8), TallGrass(9), Flower(10), Platform(11), Workbench(12), DirtWall(13)
        public static readonly int[] MaxHealth = new int[] { 0, 50, 150, 200, 300, 5, 40, 5, 1, 1, 1, 20, 80, 30 };

        public static Color GetBlockColor(int blockId)
        {
            switch (blockId)
            {
                case 1: return new Color(139, 90, 43);    // Dirt brown
                case 2: return Color.Gray;                 // Stone
                case 3: return Color.DarkOrange;           // Copper
                case 4: return new Color(200, 200, 210);   // Iron
                case 5: return new Color(255, 200, 50);    // Torch
                case 6: return new Color(100, 65, 30);     // Wood (dark brown)
                case 7: return new Color(30, 130, 40);     // Leaves (forest green)
                case 8: return new Color(50, 160, 50);     // Sapling (bright green)
                case 9: return new Color(80, 180, 60);     // Tall Grass
                case 10: return new Color(255, 100, 100);  // Flower (base pink)
                case 11: return new Color(140, 100, 50);   // Platform
                case 12: return new Color(120, 80, 40);    // Workbench
                case 13: return new Color(100, 65, 35);    // Dirt Wall
                default: return Color.White;
            }
        }

        // Air, torches, saplings, tall grass, flowers, wood, and leaves are non-solid (pass-through)
        public static bool IsBlockSolid(int blockId)
        {
            return blockId != 0 && blockId != 5 && blockId != 6 && blockId != 7 && blockId != 8 && blockId != 9 && blockId != 10;
        }

        // For lighting: solid blocks + leaves block light
        public static bool IsBlockOpaque(int blockId)
        {
            if (blockId == 0 || blockId == 5 || blockId == 8 || blockId == 9 || blockId == 10) return false;
            return true;
        }
    }
}
