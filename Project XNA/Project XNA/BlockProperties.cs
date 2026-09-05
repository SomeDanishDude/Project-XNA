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
            return BlockRegistry.IsSolid(blockId);
        }

        public static bool IsBlockOpaque(int blockId)
        {
            return BlockRegistry.IsOpaque(blockId);
        }

        /// <summary>Non-solid decoration (grass, flowers, pebbles...) that placing a block may overwrite.</summary>
        public static bool IsDecor(int blockId)
        {
            return BlockRegistry.IsDecor(blockId);
        }

        /// <summary>Light level (0-15) the block seeds into the lighting engine; 0 for non-emitters.</summary>
        public static byte GetLightEmission(int blockId)
        {
            return BlockRegistry.GetLightEmission(blockId);
        }
    }
}
