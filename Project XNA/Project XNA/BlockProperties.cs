using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static class BlockProperties
    {
        public static int GetMaxHealth(int blockId)
        {
            return BlockRegistry.Get(blockId).MaxHealth;
        }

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
