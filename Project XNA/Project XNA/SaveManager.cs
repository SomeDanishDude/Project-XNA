using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static class SaveManager
    {
        private const int SaveVersion = 1;
        private static readonly string SaveDir = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "Saves");
        private static readonly string SavePath = Path.Combine(SaveDir, "world.sav");

        public static bool SaveExists()
        {
            return File.Exists(SavePath);
        }

        public static void DeleteSave()
        {
            if (File.Exists(SavePath))
                File.Delete(SavePath);
        }

        public static void Save(World world, int worldSeed, Player player, Inventory inventory,
            DayNightCycle dayNight, TreeSystem trees, List<ItemEntity> itemEntities)
        {
            if (!Directory.Exists(SaveDir))
                Directory.CreateDirectory(SaveDir);

            using (FileStream fs = new FileStream(SavePath, FileMode.Create))
            using (GZipStream gz = new GZipStream(fs, CompressionMode.Compress))
            using (BinaryWriter w = new BinaryWriter(gz))
            {
                // Header
                w.Write(SaveVersion);

                // World metadata
                w.Write(worldSeed);
                w.Write(world.Width);
                w.Write(world.Height);

                // Tiles
                for (int y = 0; y < world.Height; y++)
                    for (int x = 0; x < world.Width; x++)
                        w.Write(world.Tiles[x, y]);

                // Player-placed blocks
                w.Write(world.PlayerPlacedBlocks.Count);
                foreach (Point p in world.PlayerPlacedBlocks)
                {
                    w.Write(p.X);
                    w.Write(p.Y);
                }

                // Player
                w.Write(player.Position.X);
                w.Write(player.Position.Y);
                w.Write(player.Health);

                // Inventory
                w.Write(inventory.Slots.Length);
                for (int i = 0; i < inventory.Slots.Length; i++)
                {
                    w.Write(inventory.Slots[i].ID);
                    w.Write(inventory.Slots[i].StackCount);
                    w.Write(inventory.Slots[i].MaxStack);
                }
                w.Write(inventory.SelectedSlot);

                // Day/night
                w.Write(dayNight.TimeOfDay);

                // Sapling timers
                w.Write(trees.SaplingTimers.Count);
                foreach (var kvp in trees.SaplingTimers)
                {
                    w.Write(kvp.Key.X);
                    w.Write(kvp.Key.Y);
                    w.Write(kvp.Value);
                }

                // Item entities
                w.Write(itemEntities.Count);
                foreach (ItemEntity ie in itemEntities)
                {
                    w.Write(ie.ItemID);
                    w.Write(ie.Position.X);
                    w.Write(ie.Position.Y);
                    w.Write(ie.Velocity.X);
                    w.Write(ie.Velocity.Y);
                    w.Write(ie.Lifetime);
                }
            }
        }

        public static SaveData Load()
        {
            if (!File.Exists(SavePath))
                return null;

            SaveData data = new SaveData();

            using (FileStream fs = new FileStream(SavePath, FileMode.Open))
            using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
            using (BinaryReader r = new BinaryReader(gz))
            {
                int version = r.ReadInt32();
                if (version != SaveVersion)
                    return null;

                // World metadata
                data.WorldSeed = r.ReadInt32();
                data.WorldWidth = r.ReadInt32();
                data.WorldHeight = r.ReadInt32();

                // Tiles
                data.Tiles = new int[data.WorldWidth, data.WorldHeight];
                for (int y = 0; y < data.WorldHeight; y++)
                    for (int x = 0; x < data.WorldWidth; x++)
                        data.Tiles[x, y] = r.ReadInt32();

                // Player-placed blocks
                int placedCount = r.ReadInt32();
                data.PlayerPlacedBlocks = new HashSet<Point>();
                for (int i = 0; i < placedCount; i++)
                {
                    int px = r.ReadInt32();
                    int py = r.ReadInt32();
                    data.PlayerPlacedBlocks.Add(new Point(px, py));
                }

                // Player
                data.PlayerX = r.ReadSingle();
                data.PlayerY = r.ReadSingle();
                data.PlayerHealth = r.ReadInt32();

                // Inventory
                int slotCount = r.ReadInt32();
                data.InventorySlots = new Item[slotCount];
                for (int i = 0; i < slotCount; i++)
                {
                    int id = r.ReadInt32();
                    int stack = r.ReadInt32();
                    int maxStack = r.ReadInt32();
                    if (id == 0)
                        data.InventorySlots[i] = Item.Empty;
                    else
                        data.InventorySlots[i] = new Item { ID = id, StackCount = stack, MaxStack = maxStack };
                }
                data.SelectedSlot = r.ReadInt32();

                // Day/night
                data.TimeOfDay = r.ReadSingle();

                // Sapling timers
                int saplingCount = r.ReadInt32();
                data.SaplingTimers = new Dictionary<Point, float>();
                for (int i = 0; i < saplingCount; i++)
                {
                    int sx = r.ReadInt32();
                    int sy = r.ReadInt32();
                    float timer = r.ReadSingle();
                    data.SaplingTimers[new Point(sx, sy)] = timer;
                }

                // Item entities
                int entityCount = r.ReadInt32();
                data.ItemEntities = new List<ItemEntityData>();
                for (int i = 0; i < entityCount; i++)
                {
                    data.ItemEntities.Add(new ItemEntityData
                    {
                        ItemID = r.ReadInt32(),
                        PosX = r.ReadSingle(),
                        PosY = r.ReadSingle(),
                        VelX = r.ReadSingle(),
                        VelY = r.ReadSingle(),
                        Lifetime = r.ReadSingle()
                    });
                }
            }

            return data;
        }
    }

    public class SaveData
    {
        public int WorldSeed;
        public int WorldWidth, WorldHeight;
        public int[,] Tiles;
        public HashSet<Point> PlayerPlacedBlocks;
        public float PlayerX, PlayerY;
        public int PlayerHealth;
        public Item[] InventorySlots;
        public int SelectedSlot;
        public float TimeOfDay;
        public Dictionary<Point, float> SaplingTimers;
        public List<ItemEntityData> ItemEntities;
    }

    public struct ItemEntityData
    {
        public int ItemID;
        public float PosX, PosY, VelX, VelY, Lifetime;
    }
}
