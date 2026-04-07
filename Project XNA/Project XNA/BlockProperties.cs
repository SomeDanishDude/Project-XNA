using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static class BlockProperties
    {
        public static int GetMaxHealth(int blockId)
        {
            return BlockRegistry.Get(blockId).MaxHealth;
        }

        // Keep the array for backwards compatibility with MiningSystem
        public static readonly int[] MaxHealth = new int[] { 0, 50, 150, 200, 300, 5, 40, 5, 1, 1, 1, 20, 80, 30 };

        public static Color GetBlockColor(int blockId)
        {
            return BlockRegistry.Get(blockId).Color;
        }

        public static bool IsBlockSolid(int blockId)
        {
            return BlockRegistry.Get(blockId).IsSolid;
        }

        public static bool IsBlockOpaque(int blockId)
        {
            return BlockRegistry.Get(blockId).IsOpaque;
        }
    }
}
