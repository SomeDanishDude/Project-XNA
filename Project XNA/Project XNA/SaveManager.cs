using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>What a load attempt found.</summary>
    public enum SaveLoadStatus
    {
        /// <summary>The save was read.</summary>
        Ok,
        /// <summary>The save was damaged or gone, and the backup (the save before it) was read instead.</summary>
        OkFromBackup,
        /// <summary>There is no save.</summary>
        Missing,
        /// <summary>Neither the save nor its backup holds a complete world.</summary>
        Damaged,
        /// <summary>The save was written by a newer build of the game. It is left untouched.</summary>
        NewerVersion,
        /// <summary>The file could not be opened (in use, no permission). It may be perfectly fine.</summary>
        Unreadable
    }

    /// <summary>
    /// Reads and writes the single world save, "Saves/world.sav" next to the exe.
    ///
    /// A save never lands on the real file directly. It is written to "world.sav.tmp", flushed to the disk and then
    /// swapped in, and the save it replaces is kept as "world.sav.bak". A crash or a power cut in the middle of a save
    /// therefore leaves the previous save intact, and a damaged save falls back to the backup on load.
    ///
    /// File layout (GZip around a little-endian binary stream):
    ///   version 1: header, tiles as one Int32 each (row by row), placed blocks, player, inventory, time, saplings, items
    ///   version 2: the tiles become (run length, tile ID) pairs in the array's memory order (column by column),
    ///              the day count follows the time of day, and an end marker closes the stream
    /// Version 1 files are still read.
    /// </summary>
    public static class SaveManager
    {
        private const int SaveVersion = 2;
        private const int OldestReadableVersion = 1;
        private const int EndMarker = 0x2E444E45;   // the bytes "END."

        // Sanity limits for values read from disk, so a damaged file cannot ask for gigabytes of memory.
        // The largest world the game creates is 8400 x 2400.
        private const int MaxWorldSide = 32768;
        private const long MaxWorldTiles = 64L * 1024 * 1024;
        private const int MaxInventorySlots = 4096;
        private const int MaxListEntries = 1 << 20;

        private static readonly string SaveDir = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "Saves");
        private static readonly string SavePath = Path.Combine(SaveDir, "world.sav");
        private static readonly string BackupPath = Path.Combine(SaveDir, "world.sav.bak");
        private static readonly string TempPath = Path.Combine(SaveDir, "world.sav.tmp");
        private static readonly string DamagedPath = Path.Combine(SaveDir, "world.damaged.sav");

        // One thread in the save folder at a time: the autosave worker and a final save share the temp file.
        private static readonly object diskLock = new object();
        private static int lastPayloadSize;

        public static bool SaveExists()
        {
            return File.Exists(SavePath) || File.Exists(BackupPath);
        }

        public static void DeleteSave()
        {
            lock (diskLock)
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
            }
        }

        // =========================================================
        //  SAVE
        // =========================================================

        /// <summary>Serializes and writes in one blocking call (Save and Quit, closing the window).</summary>
        public static void Save(World world, int worldSeed, Player player, Inventory inventory,
            DayNightCycle dayNight, TreeSystem trees, List<ItemEntity> itemEntities)
        {
            WriteToDisk(Serialize(world, worldSeed, player, inventory, dayNight, trees, itemEntities));
        }

        /// <summary>
        /// Turns the whole game state into the uncompressed save stream. Call it on the game thread: it only reads the
        /// state, and the buffer it returns is independent of it, so WriteToDisk can run on another thread afterwards.
        /// </summary>
        public static byte[] Serialize(World world, int worldSeed, Player player, Inventory inventory,
            DayNightCycle dayNight, TreeSystem trees, List<ItemEntity> itemEntities)
        {
            using (MemoryStream ms = new MemoryStream(lastPayloadSize + 4096))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                // Header (the same four fields in every version)
                w.Write(SaveVersion);
                w.Write(worldSeed);
                w.Write(world.Width);
                w.Write(world.Height);

                // Tiles
                WriteTilesRle(w, world.Tiles, world.Width, world.Height);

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
                w.Write(dayNight.DayCount);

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

                w.Write(EndMarker);
                w.Flush();

                lastPayloadSize = (int)ms.Length;
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Compresses a buffer made by Serialize into the temp file, flushes it to the disk and swaps it in for the
        /// save, keeping the replaced save as the backup. Safe to call from any thread. Throws when the disk refuses;
        /// the previous save is then still in place.
        /// </summary>
        public static void WriteToDisk(byte[] payload)
        {
            if (payload == null || payload.Length == 0)
                throw new ArgumentException("Not a buffer made by Serialize.", "payload");

            lock (diskLock)
            {
                Directory.CreateDirectory(SaveDir);

                using (FileStream fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    using (GZipStream gz = new GZipStream(fs, CompressionMode.Compress, true))
                        gz.Write(payload, 0, payload.Length);
                    // Onto the disk before the swap: otherwise a power cut could leave an empty file under the real name.
                    fs.Flush(true);
                }

                if (!File.Exists(SavePath))
                {
                    File.Move(TempPath, SavePath);
                    return;
                }

                try
                {
                    // One step on NTFS: the temp file takes the save's name and the old save becomes the backup.
                    File.Replace(TempPath, SavePath, BackupPath);
                }
                catch (PlatformNotSupportedException) { SwapInByRenaming(); }
                catch (IOException) { SwapInByRenaming(); }
            }
        }

        /// <summary>For file systems without File.Replace (FAT, some network shares): two renames instead of one swap.</summary>
        private static void SwapInByRenaming()
        {
            if (File.Exists(SavePath)) MoveReplacing(SavePath, BackupPath);
            File.Move(TempPath, SavePath);
        }

        private static void MoveReplacing(string from, string to)
        {
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        /// <summary>
        /// Writes the tile grid as (run length, tile ID) pairs. Sky, dirt and stone form long vertical runs, so a world
        /// of millions of tiles shrinks to a few megabytes before GZip even sees it. That keeps the game-thread part of
        /// an autosave to a frame or two, even for the largest world.
        /// </summary>
        private static void WriteTilesRle(BinaryWriter w, int[,] tiles, int width, int height)
        {
            if (tiles.GetLength(0) != width || tiles.GetLength(1) != height)
                throw new InvalidOperationException("The tile grid does not match the world size.");

            // One column at a time: Buffer.BlockCopy lifts a whole column out of the 2D array at memory-copy speed
            // (int[x, y] keeps a column contiguous), and the run scan then works on a plain 1D array. The runs of a
            // column are collected in an int buffer and written with one call, which is twice as fast as two
            // BinaryWriter calls per run. The raw copy is little-endian on x86, like BinaryWriter.
            int[] column = new int[height];
            int[] runs = new int[2 * height];   // worst case: every tile of the column closes a run
            byte[] runBytes = new byte[runs.Length * sizeof(int)];
            int columnBytes = height * sizeof(int);
            int runId = 0;
            int runLength = 0;                  // the open run carries over from one column to the next

            for (int x = 0; x < width; x++)
            {
                Buffer.BlockCopy(tiles, x * columnBytes, column, 0, columnBytes);

                int n = 0;
                for (int y = 0; y < height; y++)
                {
                    int id = column[y];
                    if (id == runId && runLength > 0)
                    {
                        runLength++;
                        continue;
                    }
                    if (runLength > 0)
                    {
                        runs[n++] = runLength;
                        runs[n++] = runId;
                    }
                    runId = id;
                    runLength = 1;
                }

                if (n > 0)
                {
                    Buffer.BlockCopy(runs, 0, runBytes, 0, n * sizeof(int));
                    w.Write(runBytes, 0, n * sizeof(int));
                }
            }

            if (runLength > 0)
            {
                w.Write(runLength);
                w.Write(runId);
            }
        }

        // =========================================================
        //  LOAD
        // =========================================================

        /// <summary>
        /// Loads the save, or its backup when the save is damaged or missing. Returns null with the reason in
        /// <paramref name="status"/> when nothing could be loaded.
        /// </summary>
        public static SaveData Load(out SaveLoadStatus status)
        {
            lock (diskLock)
            {
                bool mainExists = File.Exists(SavePath);
                bool backupExists = File.Exists(BackupPath);
                if (!mainExists && !backupExists)
                {
                    status = SaveLoadStatus.Missing;
                    return null;
                }

                SaveData data = null;
                if (mainExists)
                {
                    SaveLoadStatus mainStatus = ReadFile(SavePath, out data);
                    // A newer or locked save is not a damaged one. Stop here instead of loading the older backup,
                    // which the next save would then write over the file that could not be read.
                    if (mainStatus != SaveLoadStatus.Damaged)
                    {
                        status = mainStatus;
                        return data;
                    }
                }

                SaveLoadStatus backupStatus = SaveLoadStatus.Missing;
                if (backupExists)
                    backupStatus = ReadFile(BackupPath, out data);

                if (backupStatus == SaveLoadStatus.Ok)
                {
                    // Take the damaged file out of the slot, or the next save would rotate it over the good backup.
                    if (mainExists)
                    {
                        try { MoveReplacing(SavePath, DamagedPath); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    status = SaveLoadStatus.OkFromBackup;
                    return data;
                }

                status = mainExists ? SaveLoadStatus.Damaged : backupStatus;
                return null;
            }
        }

        private static SaveLoadStatus ReadFile(string path, out SaveData data)
        {
            data = null;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (BufferedStream buffered = new BufferedStream(gz, 1 << 16))
                using (BinaryReader r = new BinaryReader(buffered))
                {
                    int version = r.ReadInt32();
                    if (version > SaveVersion) return SaveLoadStatus.NewerVersion;
                    if (version < OldestReadableVersion) return SaveLoadStatus.Damaged;

                    SaveData read = ReadBody(r, version);

                    // Reading up to the very end makes GZip compare its checksum of the whole stream.
                    if (buffered.ReadByte() != -1)
                        throw new InvalidDataException("The save file continues past its end.");

                    data = read;
                    return SaveLoadStatus.Ok;
                }
            }
            catch (EndOfStreamException) { return SaveLoadStatus.Damaged; }        // cut short
            catch (InvalidDataException) { return SaveLoadStatus.Damaged; }        // not GZip, bad checksum, impossible values
            catch (IOException) { return SaveLoadStatus.Unreadable; }              // in use by another program
            catch (UnauthorizedAccessException) { return SaveLoadStatus.Unreadable; }
        }

        private static SaveData ReadBody(BinaryReader r, int version)
        {
            SaveData data = new SaveData();

            // World metadata
            data.WorldSeed = r.ReadInt32();
            data.WorldWidth = r.ReadInt32();
            data.WorldHeight = r.ReadInt32();
            if (data.WorldWidth < 1 || data.WorldHeight < 1
                || data.WorldWidth > MaxWorldSide || data.WorldHeight > MaxWorldSide
                || (long)data.WorldWidth * data.WorldHeight > MaxWorldTiles)
                throw new InvalidDataException("The save file holds an impossible world size.");

            // Tiles
            if (version >= 2)
                data.Tiles = ReadTilesRle(r, data.WorldWidth, data.WorldHeight);
            else
                data.Tiles = ReadTilesFlat(r, data.WorldWidth, data.WorldHeight);

            // Player-placed blocks
            int placedCount = ReadCount(r, (long)data.WorldWidth * data.WorldHeight);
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
            int slotCount = ReadCount(r, MaxInventorySlots);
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
            data.DayCount = version >= 2 ? r.ReadInt32() : 0;

            // Sapling timers
            int saplingCount = ReadCount(r, MaxListEntries);
            data.SaplingTimers = new Dictionary<Point, float>();
            for (int i = 0; i < saplingCount; i++)
            {
                int sx = r.ReadInt32();
                int sy = r.ReadInt32();
                float timer = r.ReadSingle();
                data.SaplingTimers[new Point(sx, sy)] = timer;
            }

            // Item entities
            int entityCount = ReadCount(r, MaxListEntries);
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

            if (version >= 2 && r.ReadInt32() != EndMarker)
                throw new InvalidDataException("The save file does not close with its end marker.");

            return data;
        }

        private static int ReadCount(BinaryReader r, long max)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > max)
                throw new InvalidDataException("The save file holds an impossible count.");
            return count;
        }

        /// <summary>Version 1: one Int32 per tile, row by row.</summary>
        private static int[,] ReadTilesFlat(BinaryReader r, int width, int height)
        {
            int[,] tiles = new int[width, height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    tiles[x, y] = r.ReadInt32();
            return tiles;
        }

        /// <summary>Version 2: (run length, tile ID) pairs, column by column. Mirrors WriteTilesRle.</summary>
        private static int[,] ReadTilesRle(BinaryReader r, int width, int height)
        {
            int[,] tiles = new int[width, height];
            int[] column = new int[height];
            int columnBytes = height * sizeof(int);
            int x = 0;
            int y = 0;
            long remaining = (long)width * height;

            while (remaining > 0)
            {
                int runLength = r.ReadInt32();
                int id = r.ReadInt32();
                if (runLength <= 0 || runLength > remaining)
                    throw new InvalidDataException("The save file holds an impossible tile run.");
                remaining -= runLength;

                while (runLength > 0)
                {
                    int n = Math.Min(runLength, height - y);
                    for (int i = 0; i < n; i++)
                        column[y + i] = id;
                    y += n;
                    runLength -= n;

                    if (y == height)
                    {
                        Buffer.BlockCopy(column, 0, tiles, x * columnBytes, columnBytes);
                        x++;
                        y = 0;
                    }
                }
            }

            return tiles;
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
        public int DayCount;
        public Dictionary<Point, float> SaplingTimers;
        public List<ItemEntityData> ItemEntities;
    }

    public struct ItemEntityData
    {
        public int ItemID;
        public float PosX, PosY, VelX, VelY, Lifetime;
    }
}
