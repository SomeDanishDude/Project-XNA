using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Project_XNA
{
    public class MasterControl : Microsoft.Xna.Framework.Game
    {
        GraphicsDeviceManager graphics;
        SpriteBatch spriteBatch;

        // --- TEXTURES ---
        Texture2D blankTexture;
        Texture2D dirtTexture;
        Texture2D circleTexture;
        Texture2D[] tileTextures;
        Texture2D[] crackTextures = new Texture2D[3];
        Texture2D grassTopTexture;

        // --- SUBSYSTEMS ---
        Camera2D camera;
        World world;
        WorldGenerator worldGen;
        LightingEngine lighting;
        Player player;
        PlayerRenderer playerRenderer;
        DayNightCycle dayNight;
        Atmosphere atmosphere;
        ParticleSystem particles;
        TreeSystem trees;
        MiningSystem mining;
        MenuScreens menus;
        InventoryUI inventoryUI;
        WorldRenderer worldRenderer;
        Inventory inventory;
        EnemySystem enemies;
        AutosaveSystem autosave;
        List<ItemEntity> itemEntities = new List<ItemEntity>();

        // --- LIVING WORLD SYSTEMS ---
        SkyRenderer sky;
        WeatherSystem weather;
        GroundMist mist;
        AmbientParticleSystem ambient;
        CreatureSystem creatures;
        EcologySystem ecology;
        PlayerFeel feel;
        CameraController cameraController;
        TorchGlow torchGlow;

        // --- STATE ---
        GameState currentState = GameState.MainMenu;
        GameState previousState = GameState.MainMenu;
        bool worldInitialized = false;
        int currentWorldSeed;
        bool particlesVisible = true;
        KeyboardState prevKeyboard;
        MouseState prevMouse;
        int prevScrollValue;

        // --- INTERACTION ---
        int targetTileX, targetTileY;
        bool targetInRange;
        bool smartCursorEnabled = false;

        private static readonly Keys[] numKeys = new Keys[] {
            Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5,
            Keys.D6, Keys.D7, Keys.D8, Keys.D9, Keys.D0
        };

#if DEBUG
        bool debugFastTime = false;
        bool debugOverlayVisible = false;
        bool debugShowHitbox = false;
        bool debugParticlesVisible = true;
        float debugWindOverride = float.NaN;
        bool debugMistForced = false;
        const float debugTimeMultiplier = 12f;
#endif

        public MasterControl()
        {
            graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";

            graphics.PreferredBackBufferWidth = GameConfig.Display.DefaultWindowWidth;
            graphics.PreferredBackBufferHeight = GameConfig.Display.DefaultWindowHeight;

            Window.AllowUserResizing = true;
            Window.ClientSizeChanged += new EventHandler<EventArgs>(Window_ClientSizeChanged);
            this.IsMouseVisible = true;
        }

        void Window_ClientSizeChanged(object sender, EventArgs e)
        {
            if (Window.ClientBounds.Width > 0 && Window.ClientBounds.Height > 0)
            {
                graphics.PreferredBackBufferWidth = Window.ClientBounds.Width;
                graphics.PreferredBackBufferHeight = Window.ClientBounds.Height;
                graphics.ApplyChanges();
            }
        }

        protected override void Initialize()
        {
            camera = new Camera2D();
            camera.Zoom = GameConfig.Camera.DefaultZoom;
            inventory = new Inventory(GameConfig.Inventory.TotalSlots, GameConfig.Inventory.HotbarSize);

            world = new World(GameConfig.Display.TileSize);
            dayNight = new DayNightCycle();
            atmosphere = new Atmosphere();
            particles = new ParticleSystem();
            mining = new MiningSystem();
            player = new Player();
            playerRenderer = new PlayerRenderer();
            inventoryUI = new InventoryUI();
            enemies = new EnemySystem();
            autosave = new AutosaveSystem();

            // Living-world systems that do not depend on a specific world
            sky = new SkyRenderer(12345);
            weather = new WeatherSystem(Environment.TickCount);
            mist = new GroundMist();
            ambient = new AmbientParticleSystem(777);
            feel = new PlayerFeel(4242);
            cameraController = new CameraController();
            torchGlow = new TorchGlow();

            atmosphere.InitMenuMountains();
            atmosphere.InitClouds(12345, 4200 * GameConfig.Display.TileSize);
            menus = new MenuScreens(dayNight, atmosphere, sky);

            base.Initialize();
        }

        /// <summary>Creates the per-world systems and plugs everything into the renderer.</summary>
        private void WireWorldSystems()
        {
            creatures = new CreatureSystem(world, currentWorldSeed);
            ecology = new EcologySystem(world, lighting, trees, particles, worldGen, currentWorldSeed);
            sky.Reseed(currentWorldSeed);

            weather.Reset();
            mist.Reset();
            ambient.Clear();
            feel.Reset();
            autosave.Reset();
            cameraController.Reset(new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y));
            camera.Position = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);

            worldRenderer.Sky = sky;
            worldRenderer.Weather = weather;
            worldRenderer.Mist = mist;
            worldRenderer.Ambient = ambient;
            worldRenderer.Creatures = creatures;
            worldRenderer.Feel = feel;
            worldRenderer.Torches = torchGlow;
            worldRenderer.Ecology = ecology;
            worldRenderer.Trees = trees;
            worldRenderer.WorldGen = worldGen;
            worldRenderer.Lighting = lighting;
        }

        private void StartNewWorld(int width, int height)
        {
            // Fold the 64-bit clock into a 30-bit seed (DateTime.Now.Millisecond alone only has 1000 values).
            // 30 bits keep it non-negative with headroom for the "seed + N" offsets other systems derive from it.
            long ticks = DateTime.Now.Ticks;
            currentWorldSeed = unchecked((int)(ticks ^ (ticks >> 32))) & 0x3FFFFFFF;

            world.Initialize(width, height);
            worldGen = new WorldGenerator();
            worldGen.Generate(world, currentWorldSeed);

            int spawnX = width / 2;
            int spawnY = worldGen.FindSpawnY(world, spawnX);
            worldGen.EnsureSpawnPlatform(world, spawnX, spawnY);
            world.RebuildCaches();

            player.Spawn(spawnX, spawnY, world.TileSize);
            playerRenderer.InitAppearance(currentWorldSeed);

            lighting = new LightingEngine(world);
            lighting.RecomputeGlobalLighting();

            trees = new TreeSystem(world, lighting);
            worldRenderer = new WorldRenderer(world);

            atmosphere.InitClouds(currentWorldSeed, width * world.TileSize);
            atmosphere.InitMountains(currentWorldSeed, width);

            mining.Clear();
            particles.Clear();
            itemEntities.Clear();
            enemies.Clear();
            inventoryUI = new InventoryUI();
            inventory = new Inventory(GameConfig.Inventory.TotalSlots, GameConfig.Inventory.HotbarSize);
            player.Health = player.MaxHealth;
            dayNight.DayCount = 0;   // the menu backdrop runs the same clock, so it may have counted days already

            WireWorldSystems();
            worldInitialized = true;
        }

        /// <summary>
        /// Loads the saved world. Anything other than Ok or OkFromBackup means nothing was loaded and the game state
        /// is untouched; the status says why (missing, damaged, from a newer build, or the file could not be opened).
        /// </summary>
        private SaveLoadStatus LoadWorld()
        {
            SaveLoadStatus status;
            SaveData data;
            try { data = SaveManager.Load(out status); }
            catch (Exception e)
            {
                System.Diagnostics.Trace.WriteLine("Load failed: " + e);
                return SaveLoadStatus.Unreadable;
            }
            if (data == null) return status;

            currentWorldSeed = data.WorldSeed;

            world.Initialize(data.WorldWidth, data.WorldHeight);
            Array.Copy(data.Tiles, world.Tiles, data.Tiles.Length);
            world.PlayerPlacedBlocks = data.PlayerPlacedBlocks;
            world.PlayerPlacedBlocks.RemoveWhere(delegate(Point p) { return p.X < 0 || p.X >= world.Width || p.Y < 0 || p.Y >= world.Height; });
            world.RebuildCaches();

            worldGen = new WorldGenerator();
            worldGen.InitNoise(currentWorldSeed);
            worldGen.ComputeBiomeMap(world);

            // Saves made before the Grass block existed have bare dirt surfaces: green them once.
            EcologySystem.GreenExposedSurface(world);

            player.Position = new Microsoft.Xna.Framework.Vector2(data.PlayerX, data.PlayerY);
            player.Bounds.X = (int)data.PlayerX;
            player.Bounds.Y = (int)data.PlayerY;
            player.Health = data.PlayerHealth;
            player.Velocity = Microsoft.Xna.Framework.Vector2.Zero;
            playerRenderer.InitAppearance(currentWorldSeed);

            inventory = new Inventory(data.InventorySlots.Length, GameConfig.Inventory.HotbarSize);
            for (int i = 0; i < data.InventorySlots.Length; i++)
                inventory.Slots[i] = data.InventorySlots[i];
            inventory.SelectedSlot = data.SelectedSlot;

            dayNight.TimeOfDay = data.TimeOfDay;
            dayNight.DayCount = data.DayCount;

            lighting = new LightingEngine(world);
            lighting.RecomputeGlobalLighting();

            trees = new TreeSystem(world, lighting);
            foreach (var kvp in data.SaplingTimers)
                trees.SaplingTimers[kvp.Key] = kvp.Value;

            worldRenderer = new WorldRenderer(world);

            atmosphere.InitClouds(currentWorldSeed, data.WorldWidth * world.TileSize);
            atmosphere.InitMountains(currentWorldSeed, data.WorldWidth);

            mining.Clear();
            particles.Clear();
            itemEntities.Clear();
            enemies.Clear();
            inventoryUI = new InventoryUI();

            // Restore spawn point at world center surface
            int spawnX = data.WorldWidth / 2;
            int spawnY = worldGen.FindSpawnY(world, spawnX);
            player.SpawnTileX = spawnX;
            player.SpawnTileY = spawnY;

            foreach (ItemEntityData ied in data.ItemEntities)
            {
                itemEntities.Add(new ItemEntity(ied.ItemID,
                    new Microsoft.Xna.Framework.Vector2(ied.PosX, ied.PosY),
                    new Microsoft.Xna.Framework.Vector2(ied.VelX, ied.VelY),
                    ied.Lifetime));
            }

            WireWorldSystems();
            worldInitialized = true;
            return status;
        }

        /// <summary>
        /// Blocking save of the running world (Save and Quit, closing the window). Throws when the disk refuses;
        /// the previous save is then still in place.
        /// </summary>
        private void SaveWorldNow()
        {
            // Return held item to inventory before saving
            if (!inventoryUI.HeldItem.IsEmpty)
            {
                inventory.AddItem(inventoryUI.HeldItem.ID, inventoryUI.HeldItem.StackCount);
                inventoryUI.HeldItem = Item.Empty;
            }
            autosave.SaveNow(world, currentWorldSeed, player, inventory, dayNight, trees, itemEntities);
        }

        /// <summary>Closing the window or Alt+F4 saves the running world first, the same as Save and Quit.</summary>
        protected override void OnExiting(object sender, EventArgs args)
        {
            if (worldInitialized)
            {
                try { SaveWorldNow(); }
                catch (Exception e)
                {
                    // Nothing can be shown any more. The previous save and its backup are still on disk.
                    System.Diagnostics.Trace.WriteLine("Save on exit failed: " + e);
                }
            }
            base.OnExiting(sender, args);
        }

        protected override void LoadContent()
        {
            spriteBatch = new SpriteBatch(GraphicsDevice);

            blankTexture = new Texture2D(GraphicsDevice, 1, 1);
            blankTexture.SetData(new[] { Color.White });

            int tileSize = 16;
            dirtTexture = new Texture2D(GraphicsDevice, tileSize, tileSize);
            Color[] dirtData = new Color[tileSize * tileSize];
            Color innerColor = new Color(139, 69, 19);
            Color borderColor = new Color(100, 50, 14);
            for (int i = 0; i < dirtData.Length; i++)
            {
                int x = i % tileSize;
                int y = i / tileSize;
                if (x == tileSize - 1 || y == tileSize - 1 || x == 0 || y == 0)
                    dirtData[i] = borderColor;
                else
                    dirtData[i] = innerColor;
            }
            dirtTexture.SetData(dirtData);

            Random rand = new Random();
            for (int s = 0; s < 3; s++)
            {
                crackTextures[s] = new Texture2D(GraphicsDevice, tileSize, tileSize);
                Color[] crackData = new Color[tileSize * tileSize];
                float crackChance = 0.15f + (s * 0.15f);
                for (int i = 0; i < crackData.Length; i++)
                {
                    if (rand.NextDouble() < crackChance)
                        crackData[i] = new Color(0, 0, 0, 180);
                    else
                        crackData[i] = Color.Transparent;
                }
                crackTextures[s].SetData(crackData);
            }

            // Soft-edged circle: solid core with an anti-aliased rim so halos, shadows and glows blend cleanly
            int circleSize = 64;
            circleTexture = new Texture2D(GraphicsDevice, circleSize, circleSize);
            Color[] circleData = new Color[circleSize * circleSize];
            float circleRadius = circleSize / 2f;
            for (int i = 0; i < circleData.Length; i++)
            {
                int cx = i % circleSize;
                int cy = i / circleSize;
                float dist = (float)Math.Sqrt((cx - circleRadius + 0.5f) * (cx - circleRadius + 0.5f)
                                            + (cy - circleRadius + 0.5f) * (cy - circleRadius + 0.5f));
                float a = MathHelper.Clamp(circleRadius - dist, 0f, 1f);
                circleData[i] = Color.White * a;
            }
            circleTexture.SetData(circleData);

            tileTextures = new Texture2D[BlockID.Count];
            tileTextures[BlockID.Dirt] = TryLoadTexture("Tiles/dirt");
            tileTextures[BlockID.Stone] = TryLoadTexture("Tiles/stone");
            tileTextures[BlockID.Copper] = TryLoadTexture("Tiles/copper_ore");
            tileTextures[BlockID.Iron] = TryLoadTexture("Tiles/iron_ore");
            tileTextures[BlockID.Torch] = TryLoadTexture("Tiles/torch");
            tileTextures[BlockID.Wood] = TryLoadTexture("Tiles/wood");
            tileTextures[BlockID.Leaves] = TryLoadTexture("Tiles/leaves");
            grassTopTexture = TryLoadTexture("Tiles/grass_top");
        }

        private Texture2D TryLoadTexture(string assetName)
        {
            try { return Content.Load<Texture2D>(assetName); }
            catch { return null; }
        }

        protected override void UnloadContent()
        {
            if (blankTexture != null) blankTexture.Dispose();
            if (dirtTexture != null) dirtTexture.Dispose();
            for (int i = 0; i < 3; i++)
                if (crackTextures[i] != null) crackTextures[i].Dispose();
            if (circleTexture != null) circleTexture.Dispose();
            if (grassTopTexture != null) grassTopTexture.Dispose();
            if (tileTextures != null)
                for (int i = 0; i < tileTextures.Length; i++)
                    if (tileTextures[i] != null) tileTextures[i].Dispose();
        }

        // =========================================================
        //  UPDATE
        // =========================================================
        protected override void Update(GameTime gameTime)
        {
            KeyboardState keyboard = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();

            switch (currentState)
            {
                case GameState.MainMenu:
                    UpdateMainMenu(gameTime, keyboard, mouse);
                    break;
                case GameState.WorldCreation:
                    UpdateWorldCreation(gameTime, keyboard, mouse);
                    break;
                case GameState.Playing:
                    UpdatePlaying(gameTime, keyboard, mouse);
                    break;
                case GameState.Inventory:
                    UpdateInventoryState(gameTime, keyboard, mouse);
                    break;
                case GameState.Paused:
                    UpdatePaused(gameTime, keyboard, mouse);
                    break;
                case GameState.Settings:
                    UpdateSettings(keyboard, mouse);
                    break;
            }

            prevKeyboard = keyboard;
            prevMouse = mouse;
            base.Update(gameTime);
        }

        private void UpdateMainMenu(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            MenuAction action = menus.UpdateMainMenu(dt, vpW, vpH, mouse, prevMouse);
            if (action != MenuAction.None) menus.Notice = null;

            if (action == MenuAction.Continue)
            {
                SaveLoadStatus status = LoadWorld();
                if (status == SaveLoadStatus.Ok || status == SaveLoadStatus.OkFromBackup)
                {
                    currentState = GameState.Playing;
                    if (status == SaveLoadStatus.OkFromBackup)
                        autosave.ShowNotice("SAVE WAS DAMAGED - BACKUP LOADED", true);
                }
                // Otherwise stay on the menu and say why
                else if (status == SaveLoadStatus.NewerVersion)
                    menus.Notice = "THIS SAVE WAS MADE BY A NEWER VERSION OF THE GAME";
                else if (status == SaveLoadStatus.Unreadable)
                    menus.Notice = "THE SAVE FILE COULD NOT BE OPENED. TRY AGAIN";
                else if (status == SaveLoadStatus.Damaged)
                    menus.Notice = "THE SAVE FILE IS DAMAGED AND COULD NOT BE LOADED";
            }
            else if (action == MenuAction.CreateWorld) currentState = GameState.WorldCreation;
            else if (action == MenuAction.Settings)
            {
                previousState = GameState.MainMenu;
                currentState = GameState.Settings;
            }
            else if (action == MenuAction.Exit) this.Exit();
        }

        private void UpdateWorldCreation(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            MenuAction action = menus.UpdateWorldCreation(dt, vpW, vpH, mouse, prevMouse, keyboard, prevKeyboard);
            if (action == MenuAction.CreateWorld)
            {
                int w, h;
                menus.GetSelectedWorldDimensions(out w, out h);
                StartNewWorld(w, h);
                currentState = GameState.Playing;
            }
            else if (action == MenuAction.Back)
                currentState = GameState.MainMenu;
        }

        private void UpdatePaused(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            MenuAction action = menus.UpdatePaused(vpW, vpH, mouse, prevMouse, keyboard, prevKeyboard);
            if (action == MenuAction.Resume)
            {
                menus.Notice = null;
                currentState = GameState.Playing;
            }
            else if (action == MenuAction.Settings)
            {
                previousState = GameState.Paused;
                currentState = GameState.Settings;
            }
            else if (action == MenuAction.SaveAndQuit)
            {
                try
                {
                    SaveWorldNow();
                    menus.Notice = null;
                    worldInitialized = false;
                    currentState = GameState.MainMenu;
                }
                catch (Exception e)
                {
                    // Stay in the pause menu: going back to the title now would throw the session away without a word.
                    System.Diagnostics.Trace.WriteLine("Save failed: " + e);
                    menus.Notice = "SAVE FAILED. THE WORLD WAS NOT SAVED";
                }
            }
        }

        private void UpdateSettings(KeyboardState keyboard, MouseState mouse)
        {
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            float zoom = camera.Zoom;

            MenuAction action = menus.UpdateSettings(vpW, vpH, mouse, prevMouse,
                keyboard, prevKeyboard, ref zoom, ref particlesVisible);
            camera.Zoom = zoom;

            if (action == MenuAction.Back)
                currentState = previousState;
        }

        private void UpdateInventoryState(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            int station = world.GetNearbyStation(player.Bounds, (int)GameConfig.Interaction.InteractionRange);
            bool shouldClose = inventoryUI.UpdateInventory(keyboard, prevKeyboard, mouse, prevMouse, inventory, vpW, vpH, station);
            if (shouldClose)
                currentState = GameState.Playing;
        }

        private void UpdatePlaying(GameTime gameTime, KeyboardState keyboard, MouseState mouse)
        {
            if (!worldInitialized) { currentState = GameState.MainMenu; return; }

            // --- STATE TRANSITIONS ---
            if (keyboard.IsKeyDown(Keys.Escape) && !prevKeyboard.IsKeyDown(Keys.Escape))
            {
                menus.Notice = null;
                currentState = GameState.Paused;
                return;
            }
            if (keyboard.IsKeyDown(Keys.I) && !prevKeyboard.IsKeyDown(Keys.I))
            {
                currentState = GameState.Inventory;
                return;
            }

            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            int tileSize = world.TileSize;
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            // --- AUTOSAVE ---
            autosave.Update(dt, world, currentWorldSeed, player, inventory, dayNight, trees, itemEntities);

            // --- DAY/NIGHT CYCLE & WEATHER ---
            float timeMultiplier = 1f;
#if DEBUG
            if (debugFastTime) timeMultiplier = debugTimeMultiplier;
#endif
            dayNight.Update(dt, timeMultiplier);
            weather.Update(dt, dayNight, atmosphere);
            lighting.SetSunlightLevel(weather.GetEffectiveSunlight(dayNight.GetSunlightLevel()));
            int sunlight = lighting.CurrentSunlightLevel;

#if DEBUG
            // --- DEBUG KEYS ---
            if (keyboard.IsKeyDown(Keys.F1) && !prevKeyboard.IsKeyDown(Keys.F1))
                debugFastTime = !debugFastTime;
            if (keyboard.IsKeyDown(Keys.F2) && !prevKeyboard.IsKeyDown(Keys.F2))
            {
                dayNight.TimeOfDay += 1f;
                if (dayNight.TimeOfDay >= 24f) { dayNight.TimeOfDay -= 24f; dayNight.DayCount++; }
            }
            if (keyboard.IsKeyDown(Keys.F3) && !prevKeyboard.IsKeyDown(Keys.F3))
                debugOverlayVisible = !debugOverlayVisible;
            if (keyboard.IsKeyDown(Keys.F4) && !prevKeyboard.IsKeyDown(Keys.F4))
            {
                if (targetInRange && world.GetTile(targetTileX, targetTileY) == BlockID.Air)
                    trees.GrowTree(targetTileX, targetTileY, itemEntities);
            }
            if (keyboard.IsKeyDown(Keys.F6) && !prevKeyboard.IsKeyDown(Keys.F6))
                playerRenderer.RandomizeColors();
            if (keyboard.IsKeyDown(Keys.F7) && !prevKeyboard.IsKeyDown(Keys.F7))
                debugShowHitbox = !debugShowHitbox;
            if (keyboard.IsKeyDown(Keys.F8) && !prevKeyboard.IsKeyDown(Keys.F8))
                debugParticlesVisible = !debugParticlesVisible;
            if (keyboard.IsKeyDown(Keys.F9) && !prevKeyboard.IsKeyDown(Keys.F9))
            {
                if (float.IsNaN(debugWindOverride)) debugWindOverride = 1f;
                else if (debugWindOverride >= 1f) debugWindOverride = -1f;
                else debugWindOverride = float.NaN;
            }
            if (keyboard.IsKeyDown(Keys.F10) && !prevKeyboard.IsKeyDown(Keys.F10))
                weather.CycleState();
            if (keyboard.IsKeyDown(Keys.F11) && !prevKeyboard.IsKeyDown(Keys.F11))
            {
                debugMistForced = !debugMistForced;
                mist.DebugForce(debugMistForced ? 1f : -1f);
            }
#endif

            // --- PLAYER MOVEMENT & FEEL ---
            player.Update(keyboard, dt, world);
            playerRenderer.UpdateAnimation(dt, Math.Abs(player.Velocity.X), player.IsGrounded);
            feel.Update(player, playerRenderer, world, particles, cameraController, dt);

            // --- PLAYER COMBAT TIMERS / REGEN ---
            if (player.InvincibilityTimer > 0f) player.InvincibilityTimer -= dt;
            if (player.MeleeCooldown > 0f) player.MeleeCooldown -= dt;
            if (player.IsAlive && player.Health < player.MaxHealth)
            {
                player.HealthRegenTimer += dt;
                if (player.HealthRegenTimer >= GameConfig.PlayerConfig.HealthRegenInterval)
                {
                    player.HealthRegenTimer = 0f;
                    player.Health = Math.Min(player.MaxHealth,
                        player.Health + GameConfig.PlayerConfig.HealthRegenAmount);
                }
            }
            else
            {
                player.HealthRegenTimer = 0f;
            }

            // --- DEATH / RESPAWN ---
            if (!player.IsAlive)
            {
                Random deathRng = new Random();
                for (int i = 0; i < 24; i++)
                {
                    float angle = (float)(deathRng.NextDouble() * Math.PI * 2);
                    float speed = 30f + (float)deathRng.NextDouble() * 60f;
                    particles.Spawn(
                        new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y),
                        new Vector2((float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed - 30f),
                        0.7f, new Color(180, 30, 30), 2f);
                }
                player.Respawn(world.TileSize);
                enemies.Clear();
                // The spawn point can be a long way off: cut to it instead of letting the smooth follow sweep across the world.
                cameraController.Reset(new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y));
            }

            // --- CAMERA (smooth follow, look-ahead, dip, shake) ---
            cameraController.Update(camera, player, mouse, GraphicsDevice.Viewport, world, dt);

            // Smart cursor toggle
            if (keyboard.IsKeyDown(Keys.LeftControl) && prevKeyboard.IsKeyUp(Keys.LeftControl))
                smartCursorEnabled = !smartCursorEnabled;

            // Mouse to world coordinates
            Vector2 mouseWorldPos = camera.ScreenToWorld(new Vector2(mouse.X, mouse.Y), GraphicsDevice.Viewport);
            targetTileX = (int)Math.Floor(mouseWorldPos.X / tileSize);
            targetTileY = (int)Math.Floor(mouseWorldPos.Y / tileSize);

            Vector2 playerCenter = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);

            // --- SMART CURSOR ---
            if (smartCursorEnabled)
            {
                int pX = (int)Math.Floor(playerCenter.X / tileSize);
                int pTopY = (int)Math.Floor((float)player.Bounds.Top / tileSize);
                int pBottomY = (int)Math.Floor((float)(player.Bounds.Bottom - 1) / tileSize);
                int pLeftX = (int)Math.Floor((float)player.Bounds.Left / tileSize);
                int pRightX = (int)Math.Floor((float)(player.Bounds.Right - 1) / tileSize);

                float dX = mouseWorldPos.X - playerCenter.X;
                float dY = mouseWorldPos.Y - playerCenter.Y;

                int bestX = -1, bestY = -1;
                float bestScore = float.MaxValue;

                for (int ox = -GameConfig.Interaction.SmartCursorSearchRadius; ox <= GameConfig.Interaction.SmartCursorSearchRadius; ox++)
                {
                    for (int oy = -GameConfig.Interaction.SmartCursorSearchRadius; oy <= GameConfig.Interaction.SmartCursorSearchRadius; oy++)
                    {
                        int cx = pX + ox;
                        int cy = pTopY + oy;

                        if (world.GetTile(cx, cy) != 0)
                        {
                            float blockWorldX = cx * tileSize + tileSize / 2f;
                            float blockWorldY = cy * tileSize + tileSize / 2f;
                            float distToPlayer = Vector2.Distance(playerCenter, new Vector2(blockWorldX, blockWorldY));

                            if (distToPlayer <= GameConfig.Interaction.InteractionRange * tileSize)
                            {
                                float score = Vector2.Distance(mouseWorldPos, new Vector2(blockWorldX, blockWorldY));

                                if (Math.Abs(dX) > Math.Abs(dY))
                                {
                                    if (Math.Sign(cx - pX) == Math.Sign(dX) && cx != pX)
                                    {
                                        if (cy >= pTopY && cy <= pBottomY)
                                        {
                                            score -= 1000f;
                                            score += Math.Abs(cx - pX) * 10f;
                                            if (cy == pTopY) score -= 5f;
                                        }
                                    }
                                }
                                else
                                {
                                    if (Math.Sign(cy - pTopY) == Math.Sign(dY) && cy != pTopY)
                                    {
                                        if (cx >= pLeftX && cx <= pRightX)
                                        {
                                            score -= 1000f;
                                            score += Math.Abs(cy - pTopY) * 10f;
                                        }
                                    }
                                }

                                if (score < bestScore)
                                {
                                    bestScore = score;
                                    bestX = cx;
                                    bestY = cy;
                                }
                            }
                        }
                    }
                }

                if (bestX != -1)
                {
                    targetTileX = bestX;
                    targetTileY = bestY;
                }
            }

            // --- RANGE CHECK ---
            Vector2 targetCenter = new Vector2(targetTileX * tileSize + tileSize / 2f, targetTileY * tileSize + tileSize / 2f);
            float distToTarget = Vector2.Distance(playerCenter, targetCenter);
            targetInRange = distToTarget <= (GameConfig.Interaction.InteractionRange * tileSize);

            // --- MINING COOLDOWN ---
            if (mining.MiningCooldown > 0)
                mining.MiningCooldown -= dt;

            // --- INTERACTION ---
            bool mouseOverHud = inventoryUI.IsMouseOverHUD(mouse, inventory, vpW, vpH);

            // --- MELEE COMBAT (left-click on enemy takes priority over mining) ---
            bool meleeHit = false;
            if (mouse.LeftButton == ButtonState.Pressed
                && !mouseOverHud
                && player.MeleeCooldown <= 0f)
            {
                Enemy hovered = enemies.GetEnemyAtPoint(mouseWorldPos, GameConfig.PlayerConfig.MeleeRange);
                if (hovered != null)
                {
                    Vector2 attackOrigin = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);
                    float distSq = (hovered.Bounds.Center.X - attackOrigin.X) * (hovered.Bounds.Center.X - attackOrigin.X)
                                 + (hovered.Bounds.Center.Y - attackOrigin.Y) * (hovered.Bounds.Center.Y - attackOrigin.Y);
                    float meleeRangeSq = GameConfig.PlayerConfig.MeleeRange * GameConfig.PlayerConfig.MeleeRange;
                    if (distSq <= meleeRangeSq)
                    {
                        if (enemies.TryMeleeAttack(attackOrigin, player.FacingRight,
                            GameConfig.PlayerConfig.MeleeDamage, GameConfig.PlayerConfig.MeleeRange, particles))
                        {
                            player.MeleeCooldown = GameConfig.PlayerConfig.MeleeCooldown;
                            meleeHit = true;
                        }
                    }
                }
            }

            bool mouseHeldOnBlock = false;
            if (!meleeHit && targetInRange && !mouseOverHud)
            {
                if (mouse.LeftButton == ButtonState.Pressed)
                {
                    int blockId = world.GetTile(targetTileX, targetTileY);
                    mouseHeldOnBlock = blockId != BlockID.Air;
                    if (blockId != BlockID.Air && mining.MiningCooldown <= 0)
                    {
                        bool destroyed = mining.DamageTile(targetTileX, targetTileY, blockId);
                        mining.MiningCooldown = mining.PickaxeCooldownMax;
                        feel.OnBlockHit(targetTileX, targetTileY, blockId, playerCenter, particles, world);

                        if (destroyed)
                        {
                            if (blockId == BlockID.Wood) // Chop entire tree
                            {
                                trees.ChopTree(targetTileX, targetTileY, itemEntities,
                                    mining.BlockDamage, mining.BlockDamageTimers);
                                feel.OnTreeChopped(targetTileX, targetTileY, trees.LastChoppedWood, particles, cameraController, world);
                            }
                            else
                            {
                                world.SetTile(targetTileX, targetTileY, BlockID.Air);
                                world.PlayerPlacedBlocks.Remove(new Point(targetTileX, targetTileY));

                                // Data-driven drops (grass drops dirt, pebbles drop stone, decor drops nothing)
                                Vector2 dropPos = new Vector2(targetTileX * tileSize + tileSize / 2f, targetTileY * tileSize + tileSize / 2f);
                                BlockData bd = BlockRegistry.Get(blockId);
                                if (bd.DropsItem)
                                {
                                    for (int k = 0; k < bd.DropCount; k++)
                                        itemEntities.Add(new ItemEntity(bd.DropItemID, dropPos));
                                }
                                else if (blockId == BlockID.Leaves)
                                {
                                    Random rng = new Random(targetTileX * 1000 + targetTileY);
                                    if (rng.Next(GameConfig.Trees.AcornDropChance) == 0)
                                        itemEntities.Add(new ItemEntity(BlockID.Acorn, dropPos));
                                }

                                feel.OnBlockBroken(targetTileX, targetTileY, blockId, particles, world, cameraController);
                            }

                            creatures.OnBlockBroken(targetTileX, targetTileY, blockId);
                            mining.RemoveDamage(targetTileX, targetTileY);
                            lighting.UpdateLighting(targetTileX, targetTileY);
                        }
                    }
                }
                else if (mouse.RightButton == ButtonState.Pressed)
                {
                    bool hasAdjacentBlock = world.IsTileSolidAt(targetTileX - 1, targetTileY)
                                         || world.IsTileSolidAt(targetTileX + 1, targetTileY)
                                         || world.IsTileSolidAt(targetTileX, targetTileY - 1)
                                         || world.IsTileSolidAt(targetTileX, targetTileY + 1);

                    int existingTile = world.GetTile(targetTileX, targetTileY);
                    bool inWorld = targetTileX >= 0 && targetTileX < world.Width && targetTileY >= 0 && targetTileY < world.Height;
                    bool canPlace = inWorld && (existingTile == BlockID.Air || BlockProperties.IsDecor(existingTile));
                    if (canPlace && hasAdjacentBlock && mining.MiningCooldown <= 0)
                    {
                        Rectangle blockRect = new Rectangle(targetTileX * tileSize, targetTileY * tileSize, tileSize, tileSize);
                        if (!blockRect.Intersects(player.Bounds))
                        {
                            Item selected = inventory.GetSelectedItem();
                            if (!selected.IsEmpty)
                            {
                                int placedId = selected.ID;

                                bool canPlaceItem = true;
                                if (placedId == BlockID.Acorn)
                                {
                                    int below = world.GetTile(targetTileX, targetTileY + 1);
                                    bool onDirt = (below == BlockID.Dirt || below == BlockID.Grass);
                                    bool hasSpace = true;
                                    for (int checkY = targetTileY - 1; checkY >= targetTileY - 7; checkY--)
                                    {
                                        if (world.GetTile(targetTileX, checkY) != BlockID.Air) { hasSpace = false; break; }
                                    }
                                    canPlaceItem = onDirt && hasSpace;
                                }

                                if (canPlaceItem)
                                {
                                    inventory.ConsumeSelected();
                                    world.SetTile(targetTileX, targetTileY, placedId);
                                    world.PlayerPlacedBlocks.Add(new Point(targetTileX, targetTileY));
                                    mining.MiningCooldown = mining.PickaxeCooldownMax;

                                    if (placedId == BlockID.Acorn)
                                        trees.SaplingTimers[new Point(targetTileX, targetTileY)] = 0f;

                                    feel.OnBlockPlaced(targetTileX, targetTileY, placedId, particles);
                                    lighting.UpdateLighting(targetTileX, targetTileY);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                if (mouse.LeftButton == ButtonState.Released && mouse.RightButton == ButtonState.Released)
                    mining.MiningCooldown = 0;
            }

            feel.SetAim(mouseWorldPos, mouseHeldOnBlock, mining.MiningCooldown, mining.PickaxeCooldownMax, player);

            // --- BLOCK DAMAGE DECAY ---
            mining.DecayDamage(dt);

            // --- SAPLING GROWTH & ECOLOGY ---
            trees.UpdateSaplings(dt, itemEntities);
            ecology.Update(dt, player.Bounds.Center.X / tileSize, player.Bounds.Center.Y / tileSize, itemEntities, atmosphere.WindSpeed, sunlight);

            // --- HOTBAR ---
            for (int i = 0; i < numKeys.Length; i++)
            {
                if (keyboard.IsKeyDown(numKeys[i]) && prevKeyboard.IsKeyUp(numKeys[i]))
                    inventory.SelectedSlot = i;
            }

            int scrollDelta = mouse.ScrollWheelValue - prevScrollValue;
            if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
            {
                if (scrollDelta > 0) camera.Zoom = MathHelper.Clamp(camera.Zoom + GameConfig.Camera.ZoomStep, GameConfig.Camera.MinZoom, GameConfig.Camera.MaxZoom);
                else if (scrollDelta < 0) camera.Zoom = MathHelper.Clamp(camera.Zoom - GameConfig.Camera.ZoomStep, GameConfig.Camera.MinZoom, GameConfig.Camera.MaxZoom);
            }
            else
            {
                if (scrollDelta > 0)
                {
                    inventory.SelectedSlot--;
                    if (inventory.SelectedSlot < 0) inventory.SelectedSlot = inventory.HotbarSize - 1;
                }
                else if (scrollDelta < 0)
                {
                    inventory.SelectedSlot++;
                    if (inventory.SelectedSlot >= inventory.HotbarSize) inventory.SelectedSlot = 0;
                }
            }
            prevScrollValue = mouse.ScrollWheelValue;

            // Hotbar click
            int clickedSlot = inventoryUI.GetClickedHotbarSlot(mouse, inventory, vpW, vpH);
            if (clickedSlot >= 0 && mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
                inventory.SelectedSlot = clickedSlot;

            // --- ITEM ENTITIES ---
            for (int i = itemEntities.Count - 1; i >= 0; i--)
            {
                itemEntities[i].Update(dt, player.Bounds, world);

                ItemEntity ie = itemEntities[i];
                if (ie.Collected)
                {
                    inventory.AddItem(ie.ItemID, 1);
                    feel.OnItemCollected(ie.Position, ie.ItemID, particles);
                    itemEntities.RemoveAt(i);
                }
                else if (ie.Despawned)
                {
                    itemEntities.RemoveAt(i);
                }
            }

            // --- ENEMIES ---
            enemies.Update(dt, world, player, particles);
            enemies.TrySpawn(dt, world, player, camera, vpW, vpH, dayNight);

            // --- ATMOSPHERE, WEATHER, AMBIENT LIFE ---
            Vector2 halfView = camera.GetHalfViewSize(GraphicsDevice.Viewport);
            int visStartX, visStartY, visEndX, visEndY;
            camera.GetVisibleTileBounds(GraphicsDevice.Viewport, tileSize, world.Width, world.Height,
                out visStartX, out visStartY, out visEndX, out visEndY);

            atmosphere.Update(dt, camera.Position.X, halfView.X);
            atmosphere.UpdateClouds(dt, world.Width, world.TileSize);
#if DEBUG
            if (!float.IsNaN(debugWindOverride))
                atmosphere.WindSpeed = debugWindOverride;
#endif
            weather.UpdateRain(dt, world, camera.Position, halfView.X, halfView.Y, atmosphere);
            mist.Update(dt, dayNight, weather, sunlight);
            ambient.Update(dt, world, atmosphere, sunlight, weather.Intensity, visStartX, visStartY, visEndX, visEndY);
            ecology.UpdateAmbient(visStartX, visStartY, visEndX, visEndY, dt);
            particles.Update(dt, atmosphere.WindSpeed, world);
            creatures.Update(dt, camera, GraphicsDevice.Viewport, player, sunlight, atmosphere.WindSpeed, dayNight.TimeOfDay, particles);
        }

        // =========================================================
        //  DRAW
        // =========================================================
        protected override void Draw(GameTime gameTime)
        {
            switch (currentState)
            {
                case GameState.MainMenu:
                    DrawMainMenu(gameTime);
                    break;
                case GameState.WorldCreation:
                    DrawWorldCreation(gameTime);
                    break;
                case GameState.Playing:
                    DrawPlayingFull(gameTime);
                    break;
                case GameState.Inventory:
                    DrawInventoryState(gameTime);
                    break;
                case GameState.Paused:
                    DrawPausedState(gameTime);
                    break;
                case GameState.Settings:
                    DrawSettingsState(gameTime);
                    break;
            }
            base.Draw(gameTime);
        }

        private void DrawMainMenu(GameTime gameTime)
        {
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            menus.DrawMainMenu(spriteBatch, blankTexture, circleTexture, vpW, vpH);
        }

        private void DrawWorldCreation(GameTime gameTime)
        {
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            menus.DrawWorldCreation(spriteBatch, blankTexture, circleTexture, vpW, vpH);
        }

        private void DrawPlayingFull(GameTime gameTime)
        {
            if (!worldInitialized) return;

            bool showHitbox = false;
            bool showParticles = particlesVisible;
#if DEBUG
            showHitbox = debugShowHitbox;
            showParticles = debugParticlesVisible && particlesVisible;
#endif
            worldRenderer.SpawnEffects = currentState == GameState.Playing;

            worldRenderer.DrawWorld(spriteBatch, blankTexture, tileTextures,
                grassTopTexture, circleTexture, crackTextures,
                GraphicsDevice, camera, player, playerRenderer,
                dayNight, atmosphere, particles, mining, inventory, itemEntities,
                enemies,
                targetTileX, targetTileY, targetInRange, smartCursorEnabled,
                showHitbox, showParticles, gameTime);

            // HUD layer (screen space)
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            weather.DrawScreenOverlay(spriteBatch, blankTexture, vpW, vpH);
            inventoryUI.DrawHUD(spriteBatch, blankTexture, inventory, player.Health, player.MaxHealth, dayNight.TimeOfDay, vpW, vpH);
            autosave.DrawNotice(spriteBatch, blankTexture, vpW);

#if DEBUG
            if (debugOverlayVisible)
            {
                worldRenderer.DrawDebugOverlay(spriteBatch, blankTexture, gameTime,
                    player, dayNight, atmosphere, particles, world, trees,
                    debugFastTime, debugShowHitbox, debugParticlesVisible, debugWindOverride);
            }
#endif
            spriteBatch.End();
        }

        private void DrawInventoryState(GameTime gameTime)
        {
            // Draw frozen game behind
            DrawPlayingFull(gameTime);

            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            MouseState mouse = Mouse.GetState();

            // DrawInventory handles its own dark overlay
            int station = world.GetNearbyStation(player.Bounds, (int)GameConfig.Interaction.InteractionRange);
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            inventoryUI.DrawInventory(spriteBatch, blankTexture, mouse, inventory, vpW, vpH, station);
            spriteBatch.End();
        }

        private void DrawPausedState(GameTime gameTime)
        {
            // Draw frozen game behind
            DrawPlayingFull(gameTime);

            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            // DrawPaused handles its own dark overlay + buttons
            menus.DrawPaused(spriteBatch, blankTexture, vpW, vpH);
        }

        private void DrawSettingsState(GameTime gameTime)
        {
            // Draw the previous screen behind the settings overlay
            if (previousState == GameState.Paused || previousState == GameState.Playing)
                DrawPlayingFull(gameTime);
            else
                DrawMainMenu(gameTime);

            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;

            menus.DrawSettings(spriteBatch, blankTexture, vpW, vpH,
                camera.Zoom, particlesVisible);
        }
    }
}
