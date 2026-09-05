using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static class BlockID
    {
        public const int Air = 0;
        public const int Dirt = 1;
        public const int Stone = 2;
        public const int Copper = 3;
        public const int Iron = 4;
        public const int Torch = 5;
        public const int Wood = 6;
        public const int Leaves = 7;
        public const int Acorn = 8;
        public const int TallGrass = 9;
        public const int Flower = 10;
        public const int Platform = 11;
        public const int Workbench = 12;
        public const int DirtWall = 13;
        public const int Grass = 14;      // dirt with a living grass top (spreads over exposed dirt)
        public const int Bush = 15;       // surface decor
        public const int Pebble = 16;     // surface decor, drops stone
        public const int Reed = 17;       // surface decor in hollows
        public const int Vine = 18;       // hangs from canopies / ledges, grows over time
        public const int Mushroom = 19;   // underground decor, faint glow

        /// <summary>Number of block IDs (size texture arrays with this).</summary>
        public const int Count = 20;
    }

    public struct BlockData
    {
        public string Name;
        public Color Color;
        public int MaxHealth;
        public bool IsSolid;
        public bool IsOpaque;
        public int MaxStack;
        public bool DropsItem;
        public int DropItemID;
        public int DropCount;
        public bool IsDecor;          // non-solid decoration that can be overwritten by placing a block
        public byte LightEmission;    // 0 = none; light level this block seeds into the lighting engine
    }

    public static class BlockRegistry
    {
        private static readonly Dictionary<int, BlockData> blocks = new Dictionary<int, BlockData>();

        // Flat lookup tables for the hot paths (lighting, collision, rendering) - no dictionary access per tile.
        private static readonly bool[] solidById = new bool[BlockID.Count];
        private static readonly bool[] opaqueById = new bool[BlockID.Count];
        private static readonly bool[] decorById = new bool[BlockID.Count];
        private static readonly byte[] emissionById = new byte[BlockID.Count];

        static BlockRegistry()
        {
            Register(BlockID.Air, new BlockData {
                Name = "Air", Color = Color.Transparent, MaxHealth = 0,
                IsSolid = false, IsOpaque = false, MaxStack = 0,
                DropsItem = false, DropItemID = 0, DropCount = 0
            });
            Register(BlockID.Dirt, new BlockData {
                Name = "Dirt", Color = new Color(139, 90, 43), MaxHealth = 50,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Dirt, DropCount = 1
            });
            Register(BlockID.Stone, new BlockData {
                Name = "Stone", Color = Color.Gray, MaxHealth = 150,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Stone, DropCount = 1
            });
            Register(BlockID.Copper, new BlockData {
                Name = "Copper", Color = Color.DarkOrange, MaxHealth = 200,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Copper, DropCount = 1
            });
            Register(BlockID.Iron, new BlockData {
                Name = "Iron", Color = new Color(200, 200, 210), MaxHealth = 300,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Iron, DropCount = 1
            });
            Register(BlockID.Torch, new BlockData {
                Name = "Torch", Color = new Color(255, 200, 50), MaxHealth = 5,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Torch, DropCount = 1,
                LightEmission = 15
            });
            Register(BlockID.Wood, new BlockData {
                Name = "Wood", Color = new Color(100, 65, 30), MaxHealth = 40,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Wood, DropCount = 1
            });
            Register(BlockID.Leaves, new BlockData {
                Name = "Leaves", Color = new Color(30, 130, 40), MaxHealth = 5,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0
            });
            Register(BlockID.Acorn, new BlockData {
                Name = "Acorn", Color = new Color(50, 160, 50), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Acorn, DropCount = 1,
                IsDecor = true
            });
            Register(BlockID.TallGrass, new BlockData {
                Name = "Tall Grass", Color = new Color(80, 180, 60), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0,
                IsDecor = true
            });
            Register(BlockID.Flower, new BlockData {
                Name = "Flower", Color = new Color(255, 100, 100), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0,
                IsDecor = true
            });
            Register(BlockID.Platform, new BlockData {
                Name = "Platform", Color = new Color(140, 100, 50), MaxHealth = 20,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Platform, DropCount = 1
            });
            Register(BlockID.Workbench, new BlockData {
                Name = "Workbench", Color = new Color(120, 80, 40), MaxHealth = 80,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Workbench, DropCount = 1
            });
            Register(BlockID.DirtWall, new BlockData {
                Name = "Dirt Wall", Color = new Color(100, 65, 35), MaxHealth = 30,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.DirtWall, DropCount = 1
            });
            Register(BlockID.Grass, new BlockData {
                Name = "Grass", Color = new Color(86, 160, 58), MaxHealth = 50,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Dirt, DropCount = 1
            });
            Register(BlockID.Bush, new BlockData {
                Name = "Bush", Color = new Color(50, 120, 45), MaxHealth = 5,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0,
                IsDecor = true
            });
            Register(BlockID.Pebble, new BlockData {
                Name = "Pebble", Color = new Color(110, 110, 115), MaxHealth = 10,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Stone, DropCount = 1,
                IsDecor = true
            });
            Register(BlockID.Reed, new BlockData {
                Name = "Reed", Color = new Color(120, 150, 70), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0,
                IsDecor = true
            });
            Register(BlockID.Vine, new BlockData {
                Name = "Vine", Color = new Color(40, 120, 40), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = false, DropItemID = 0, DropCount = 0,
                IsDecor = true
            });
            Register(BlockID.Mushroom, new BlockData {
                Name = "Mushroom", Color = new Color(90, 170, 230), MaxHealth = 1,
                IsSolid = false, IsOpaque = false, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = BlockID.Mushroom, DropCount = 1,
                IsDecor = true, LightEmission = 7
            });
        }

        private static void Register(int id, BlockData data)
        {
            blocks[id] = data;
            if (id >= 0 && id < BlockID.Count)
            {
                solidById[id] = data.IsSolid;
                opaqueById[id] = data.IsOpaque;
                decorById[id] = data.IsDecor;
                emissionById[id] = data.LightEmission;
            }
        }

        public static bool IsSolid(int id)
        {
            if (id >= 0 && id < BlockID.Count) return solidById[id];
            return id != BlockID.Air;
        }

        public static bool IsOpaque(int id)
        {
            if (id >= 0 && id < BlockID.Count) return opaqueById[id];
            return id != BlockID.Air;
        }

        public static bool IsDecor(int id)
        {
            if (id >= 0 && id < BlockID.Count) return decorById[id];
            return false;
        }

        public static byte GetLightEmission(int id)
        {
            if (id >= 0 && id < BlockID.Count) return emissionById[id];
            return 0;
        }

        public static BlockData Get(int id)
        {
            BlockData data;
            if (blocks.TryGetValue(id, out data))
                return data;
            return new BlockData {
                Name = "Unknown", Color = Color.White, MaxHealth = GameConfig.Mining.DefaultBlockHealth,
                IsSolid = true, IsOpaque = true, MaxStack = GameConfig.Items.DefaultMaxStack,
                DropsItem = true, DropItemID = id, DropCount = 1
            };
        }

        public static bool Exists(int id)
        {
            return blocks.ContainsKey(id);
        }
    }
}
