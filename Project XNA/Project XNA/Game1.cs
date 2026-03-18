using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.GamerServices;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;

namespace Project_XNA
{
    public class Game1 : Microsoft.Xna.Framework.Game
    {
        GraphicsDeviceManager graphics;
        SpriteBatch spriteBatch;

        // --- THE ENGINE ASSETS ---
        // We will use a single generated pixel to draw everything for now
        Texture2D blankTexture;
        Texture2D dirtTexture;

        // --- CAMERA ---
        Camera2D camera;

        // --- INTERACTION ---
        int targetTileX;
        int targetTileY;
        bool targetInRange;
        bool smartCursorEnabled = false;
        KeyboardState prevKeyboard;

        // --- MINING MECHANICS ---
        float miningCooldown = 0f;
        float pickaxeCooldownMax = 0.25f; // swings 4 times a second
        int pickaxeDamage = 25;
        
        // Air(0), Dirt(1), Stone(2), Copper(3), Iron(4), Torch(5)
        int[] blockMaxHealth = new int[] { 0, 50, 150, 200, 300, 5 };
        Dictionary<Point, int> blockDamage = new Dictionary<Point, int>();
        Dictionary<Point, float> blockDamageTimers = new Dictionary<Point, float>();
        float blockHealDelay = 2.0f; // Seconds before a block starts healing
        Texture2D[] crackTextures = new Texture2D[3];

        // --- THE WORLD (Grid System) ---
        Dictionary<Point, Chunk> chunks = new Dictionary<Point, Chunk>();
        int tileSize = 16;
        int worldSeed;
        NoiseGenerator noiseGen;

        // --- THE PLAYER ---
        Vector2 playerPosition;
        Vector2 playerVelocity;
        Rectangle playerBounds;
        float moveSpeed = 2f;
        float jumpForce = -5f;
        float gravity = 0.25f;
        bool isGrounded = false;

        // --- INVENTORY ---
        Inventory inventory;
        List<ItemEntity> itemEntities = new List<ItemEntity>();
        int prevScrollValue;
        MouseState prevMouse;

        // --- DAY/NIGHT CYCLE ---
        float timeOfDay = 7.5f;              // 0-24 game hours, start at 7:30 AM
        const float fullCycleSeconds = 1440f; // 24 real minutes (15 min day + 9 min night)
        int currentSunlightLevel = 15;        // varies 4 (night) to 15 (day)
        int prevSunlightLevel = 15;           // track changes for lighting recompute
        Texture2D circleTexture;              // procedural circle for sun/moon

#if DEBUG
        // --- DEBUG CONTROLS ---
        bool debugFastTime = false;
        bool debugOverlayVisible = false;
        const float debugTimeMultiplier = 12f; // 12x speed = ~2 min full cycle
#endif

        // 5x7 pixel font patterns for digits 0-9 (no SpriteFont needed)
        static readonly bool[][] digitPatterns = new bool[][] {
            new bool[] { // 0
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,true,true,
                true,false,true,false,true,
                true,true,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 1
                false,false,true,false,false,
                false,true,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,true,true,true,false },
            new bool[] { // 2
                false,true,true,true,false,
                true,false,false,false,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,true,false,false,false,
                true,true,true,true,true },
            new bool[] { // 3
                false,true,true,true,false,
                true,false,false,false,true,
                false,false,false,false,true,
                false,false,true,true,false,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 4
                false,false,false,true,false,
                false,false,true,true,false,
                false,true,false,true,false,
                true,false,false,true,false,
                true,true,true,true,true,
                false,false,false,true,false,
                false,false,false,true,false },
            new bool[] { // 5
                true,true,true,true,true,
                true,false,false,false,false,
                true,true,true,true,false,
                false,false,false,false,true,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 6
                false,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 7
                true,true,true,true,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false },
            new bool[] { // 8
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 9
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,true,
                false,false,false,false,true,
                false,false,false,false,true,
                false,true,true,true,false }
        };

        // 5x7 pixel font patterns for A-Z
        static readonly Dictionary<char, bool[]> letterPatterns = new Dictionary<char, bool[]>()
        {
            {'A', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'B', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false }},
            {'C', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'D', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false }},
            {'E', new bool[] {
                true,true,true,true,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
            {'F', new bool[] {
                true,true,true,true,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false }},
            {'G', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                true,false,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'H', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'I', new bool[] {
                false,true,true,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,true,true,true,false }},
            {'J', new bool[] {
                false,false,true,true,true,
                false,false,false,true,false,
                false,false,false,true,false,
                false,false,false,true,false,
                false,false,false,true,false,
                true,false,false,true,false,
                false,true,true,false,false }},
            {'K', new bool[] {
                true,false,false,false,true,
                true,false,false,true,false,
                true,false,true,false,false,
                true,true,false,false,false,
                true,false,true,false,false,
                true,false,false,true,false,
                true,false,false,false,true }},
            {'L', new bool[] {
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
            {'M', new bool[] {
                true,false,false,false,true,
                true,true,false,true,true,
                true,false,true,false,true,
                true,false,true,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'N', new bool[] {
                true,false,false,false,true,
                true,true,false,false,true,
                true,false,true,false,true,
                true,false,false,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'O', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'P', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false }},
            {'Q', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,true,false,true,
                true,false,false,true,false,
                false,true,true,false,true }},
            {'R', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,true,false,false,
                true,false,false,true,false,
                true,false,false,false,true }},
            {'S', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                false,true,true,true,false,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'T', new bool[] {
                true,true,true,true,true,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false }},
            {'U', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'V', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,true,false,true,false,
                false,false,true,false,false }},
            {'W', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,true,false,true,
                true,false,true,false,true,
                true,true,false,true,true,
                true,false,false,false,true }},
            {'X', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,false,true,false,false,
                false,true,false,true,false,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'Y', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false }},
            {'Z', new bool[] {
                true,true,true,true,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,true,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
        };

        public Game1()
        {
            graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";

            // Default to a wider, modern 720p resolution
            graphics.PreferredBackBufferWidth = 1280;
            graphics.PreferredBackBufferHeight = 720;

            // Allow the user to drag the edges of the window to resize it dynamically
            Window.AllowUserResizing = true;
            Window.ClientSizeChanged += new EventHandler<EventArgs>(Window_ClientSizeChanged);

            // Show the mouse cursor
            this.IsMouseVisible = true;
        }

        void Window_ClientSizeChanged(object sender, EventArgs e)
        {
            // When the user drags the window, update the rendering buffer to match the new size.
            // This ensures the game view expands to show more blocks, rather than just stretching the pixels!
            if (Window.ClientBounds.Width > 0 && Window.ClientBounds.Height > 0)
            {
                graphics.PreferredBackBufferWidth = Window.ClientBounds.Width;
                graphics.PreferredBackBufferHeight = Window.ClientBounds.Height;
                graphics.ApplyChanges();
            }
        }

        public int GetTile(int x, int y)
        {
            int cx = (int)Math.Floor((float)x / Chunk.Size);
            int cy = (int)Math.Floor((float)y / Chunk.Size);
            Point chunkPos = new Point(cx, cy);

            Chunk chunk;
            if (chunks.TryGetValue(chunkPos, out chunk))
            {
                int localX = x - cx * Chunk.Size;
                int localY = y - cy * Chunk.Size;
                return chunk.Tiles[localX, localY];
            }
            return 0; // Air if unloaded
        }

        public byte GetLight(int x, int y)
        {
            int cx = (int)Math.Floor((float)x / Chunk.Size);
            int cy = (int)Math.Floor((float)y / Chunk.Size);
            Point chunkPos = new Point(cx, cy);

            Chunk chunk;
            if (chunks.TryGetValue(chunkPos, out chunk))
            {
                int localX = x - cx * Chunk.Size;
                int localY = y - cy * Chunk.Size;
                return chunk.Light[localX, localY];
            }
            return 15; // Unloaded chunks default to fully lit
        }

        public void SetLight(int x, int y, byte value)
        {
            int cx = (int)Math.Floor((float)x / Chunk.Size);
            int cy = (int)Math.Floor((float)y / Chunk.Size);
            Point chunkPos = new Point(cx, cy);

            Chunk chunk;
            if (chunks.TryGetValue(chunkPos, out chunk))
            {
                int localX = x - cx * Chunk.Size;
                int localY = y - cy * Chunk.Size;
                chunk.Light[localX, localY] = value;
            }
            // No-op if chunk not loaded
        }

        public void SetTile(int x, int y, int value)
        {
            int cx = (int)Math.Floor((float)x / Chunk.Size);
            int cy = (int)Math.Floor((float)y / Chunk.Size);
            Point chunkPos = new Point(cx, cy);
            Chunk chunk;

            if (!chunks.TryGetValue(chunkPos, out chunk))
            {
                chunk = new Chunk(chunkPos);
                chunks[chunkPos] = chunk;
            }

            int localX = x - cx * Chunk.Size;
            int localY = y - cy * Chunk.Size;
            chunk.Tiles[localX, localY] = value;
        }

        protected override void Initialize()
        {
            camera = new Camera2D();
            camera.Zoom = 1f; // Default 1x — true 16px tiles for maximum detail
            inventory = new Inventory(50, 10); // 50 total slots, 10 hotbar slots

            // Generate a random seed based on time
            worldSeed = Math.Abs(DateTime.Now.Millisecond.GetHashCode());
            noiseGen = new NoiseGenerator(worldSeed);

            // Force generate a column of chunks at X=0 to figure out where the surface is
            for (int cy = -3; cy <= 7; cy++)
            {
                GenerateChunk(new Point(0, cy));
            }

            // 2. INITIALIZE THE PLAYER
            int spawnX = 0;
            int spawnY = 0;
            for (int y = 0; y < 200; y++) // Scan down blocks until we hit solid
            {
                if (GetTile(spawnX, y) != 0) 
                { 
                    spawnY = y; 
                    break; 
                }
            }
            
            playerPosition = new Vector2(spawnX * tileSize, (spawnY - 4) * tileSize);
            playerBounds = new Rectangle((int)playerPosition.X, (int)playerPosition.Y, 12, 24); // Player is 12x24 pixels (0.75x1.5 tiles)

            // Compute lighting globally for initial chunks
            RecomputeGlobalLighting();

            base.Initialize();
        }

        protected override void LoadContent()
        {
            spriteBatch = new SpriteBatch(GraphicsDevice);

            // Generate a 1x1 white pixel texture. We can stretch and color this to draw anything!
            blankTexture = new Texture2D(GraphicsDevice, 1, 1);
            blankTexture.SetData(new[] { Color.White });

            // Generate a dirt block texture with a border so blocks don't blend into a single flat color
            dirtTexture = new Texture2D(GraphicsDevice, tileSize, tileSize);
            Color[] dirtData = new Color[tileSize * tileSize];
            Color innerColor = new Color(139, 69, 19);  // SaddleBrown
            Color borderColor = new Color(100, 50, 14); // Darker Brown
            
            for (int i = 0; i < dirtData.Length; i++)
            {
                int x = i % tileSize;
                int y = i / tileSize;
                
                // Draw a faint border to create a grid effect
                if (x == tileSize - 1 || y == tileSize - 1 || x == 0 || y == 0)
                    dirtData[i] = borderColor;
                else
                    dirtData[i] = innerColor;
            }
            dirtTexture.SetData(dirtData);

            // Generate crack textures (procedural damage overlays)
            Random rand = new Random();
            for (int s = 0; s < 3; s++)
            {
                crackTextures[s] = new Texture2D(GraphicsDevice, tileSize, tileSize);
                Color[] crackData = new Color[tileSize * tileSize];
                
                // s=0 : slight damage (15% pixels cracked)
                // s=1 : medium damage (30% pixels cracked)
                // s=2 : heavy damage (45% pixels cracked)
                float crackChance = 0.15f + (s * 0.15f);
                
                for (int i = 0; i < crackData.Length; i++)
                {
                    if (rand.NextDouble() < crackChance)
                        crackData[i] = new Color(0, 0, 0, 180); // Semi-transparent black speck
                    else
                        crackData[i] = Color.Transparent; // Invisible
                }
                crackTextures[s].SetData(crackData);
            }

            // Generate circle texture for sun/moon (64x64 filled circle)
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
                circleData[i] = dist <= circleRadius ? Color.White : Color.Transparent;
            }
            circleTexture.SetData(circleData);

        }

        protected override void UnloadContent()
        {
            blankTexture.Dispose(); // Clean up memory when game closes
            dirtTexture.Dispose();
            for (int i = 0; i < 3; i++)
                if (crackTextures[i] != null) crackTextures[i].Dispose();
            if (circleTexture != null) circleTexture.Dispose();
        }

        protected override void Update(GameTime gameTime)
        {
            // Allow exit with Escape key
            if (Keyboard.GetState().IsKeyDown(Keys.Escape))
                this.Exit();

            KeyboardState keyboard = Keyboard.GetState();

            // --- DAY/NIGHT CYCLE UPDATE ---
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            float timeMultiplier = 1f;
#if DEBUG
            if (debugFastTime) timeMultiplier = debugTimeMultiplier;
#endif
            timeOfDay += (24f / fullCycleSeconds) * dt * timeMultiplier;
            if (timeOfDay >= 24f) timeOfDay -= 24f;

            // Compute sunlight level based on time of day
            if (timeOfDay >= 7.5f && timeOfDay < 17.5f)
            {
                currentSunlightLevel = 15; // full day
            }
            else if (timeOfDay >= 19.5f || timeOfDay < 4.5f)
            {
                currentSunlightLevel = 4; // full night (moonlight)
            }
            else if (timeOfDay >= 4.5f && timeOfDay < 7.5f)
            {
                // Dawn transition: 4.5 -> 7.5 maps sunlight 4 -> 15
                float t = (timeOfDay - 4.5f) / 3f;
                currentSunlightLevel = 4 + (int)(t * 11f);
            }
            else // 17.5 to 19.5 — dusk
            {
                // Dusk transition: 17.5 -> 19.5 maps sunlight 15 -> 4
                float t = (timeOfDay - 17.5f) / 2f;
                currentSunlightLevel = 15 - (int)(t * 11f);
            }

            // Only recompute global lighting when sunlight level actually changes
            if (currentSunlightLevel != prevSunlightLevel)
            {
                prevSunlightLevel = currentSunlightLevel;
                RecomputeGlobalLighting();
            }

#if DEBUG
            // --- DEBUG KEY HANDLING ---
            if (keyboard.IsKeyDown(Keys.F1) && !prevKeyboard.IsKeyDown(Keys.F1))
                debugFastTime = !debugFastTime;
            if (keyboard.IsKeyDown(Keys.F2) && !prevKeyboard.IsKeyDown(Keys.F2))
            {
                timeOfDay += 1f; // skip forward 1 hour
                if (timeOfDay >= 24f) timeOfDay -= 24f;
            }
            if (keyboard.IsKeyDown(Keys.F3) && !prevKeyboard.IsKeyDown(Keys.F3))
                debugOverlayVisible = !debugOverlayVisible;
#endif

            // --- 1. HORIZONTAL MOVEMENT ---
            playerVelocity.X = 0f;
            if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A))
                playerVelocity.X -= moveSpeed;
            if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D))
                playerVelocity.X += moveSpeed;

            // Apply horizontal velocity
            playerPosition.X += playerVelocity.X;
            playerBounds.X = (int)playerPosition.X;

            // Check Horizontal Collisions
            if (CheckCollision(playerBounds))
            {
                // If we hit a wall, push the player back out
                if (playerVelocity.X > 0)
                {
                    int rightTile = (int)Math.Floor((float)playerBounds.Right / tileSize);
                    playerPosition.X = rightTile * tileSize - playerBounds.Width;
                }
                else if (playerVelocity.X < 0)
                {
                    int leftTile = (int)Math.Floor((float)playerBounds.Left / tileSize);
                    playerPosition.X = leftTile * tileSize + tileSize;
                }

                playerVelocity.X = 0;
            }
            playerBounds.X = (int)playerPosition.X; // Update bounding box again


            // --- 2. VERTICAL MOVEMENT (Gravity & Jumping) ---
            playerVelocity.Y += gravity; // Always pull player down

            // Jump only if touching the ground
            if ((keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Space)) && isGrounded)
            {
                playerVelocity.Y = jumpForce;
                isGrounded = false;
            }

            // Apply vertical velocity
            playerPosition.Y += playerVelocity.Y;
            playerBounds.Y = (int)playerPosition.Y;
            isGrounded = false; // Assume we are falling until we hit the floor

            // Check Vertical Collisions
            if (CheckCollision(playerBounds))
            {
                if (playerVelocity.Y > 0) // Falling down and hit the floor
                {
                    int bottomTile = (int)Math.Floor((float)playerBounds.Bottom / tileSize);
                    playerPosition.Y = bottomTile * tileSize - playerBounds.Height;
                    isGrounded = true; // We hit the ground, so we can jump again!
                }
                else if (playerVelocity.Y < 0) // Jumping up and hit the ceiling
                {
                    int topTile = (int)Math.Floor((float)playerBounds.Top / tileSize);
                    playerPosition.Y = topTile * tileSize + tileSize;
                }

                playerVelocity.Y = 0;
            }
            playerBounds.Y = (int)playerPosition.Y; // Final update to bounding box

            // --- 3. CAMERA & MOUSE INTERACTION ---
            // Center camera on the integer bounds of the player to stop float jitter
            camera.Position = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);

            MouseState mouse = Mouse.GetState();

            // Smart cursor toggle
            if (keyboard.IsKeyDown(Keys.LeftControl) && prevKeyboard.IsKeyUp(Keys.LeftControl))
                smartCursorEnabled = !smartCursorEnabled;

            // Convert screen coordinates to world coordinates
            Vector2 mouseWorldPos = camera.ScreenToWorld(new Vector2(mouse.X, mouse.Y), GraphicsDevice.Viewport);
            targetTileX = (int)Math.Floor(mouseWorldPos.X / tileSize);
            targetTileY = (int)Math.Floor(mouseWorldPos.Y / tileSize);

            Vector2 playerCenter = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);

            if (smartCursorEnabled)
            {
                int pX = (int)Math.Floor(playerCenter.X / tileSize);
                int pTopY = (int)Math.Floor((float)playerBounds.Top / tileSize);
                int pBottomY = (int)Math.Floor((float)(playerBounds.Bottom - 1) / tileSize);
                int pLeftX = (int)Math.Floor((float)playerBounds.Left / tileSize);
                int pRightX = (int)Math.Floor((float)(playerBounds.Right - 1) / tileSize);

                float dX = mouseWorldPos.X - playerCenter.X;
                float dY = mouseWorldPos.Y - playerCenter.Y;

                int bestX = -1;
                int bestY = -1;
                float bestScore = float.MaxValue;

                // Scan local area around player
                for (int ox = -6; ox <= 6; ox++)
                {
                    for (int oy = -6; oy <= 6; oy++)
                    {
                        int cx = pX + ox;
                        int cy = pTopY + oy;

                        if (GetTile(cx, cy) != 0) // Only target solid blocks
                        {
                            float blockWorldX = cx * tileSize + tileSize / 2f;
                            float blockWorldY = cy * tileSize + tileSize / 2f;
                            float distToPlayer = Vector2.Distance(playerCenter, new Vector2(blockWorldX, blockWorldY));

                            // Must be within max mining range (5.5 tiles)
                            if (distToPlayer <= 5.5f * tileSize)
                            {
                                // Base score: distance to mouse pointer
                                float score = Vector2.Distance(mouseWorldPos, new Vector2(blockWorldX, blockWorldY));

                                if (Math.Abs(dX) > Math.Abs(dY)) // Tunneling Horizontally
                                {
                                    if (Math.Sign(cx - pX) == Math.Sign(dX) && cx != pX)
                                    {
                                        // Is it in the exact Y bounds the player occupies?
                                        if (cy >= pTopY && cy <= pBottomY)
                                        {
                                            score -= 1000f; // Massive priority for the 2-block high tunnel
                                            score += Math.Abs(cx - pX) * 10f; // Closer to player first
                                            if (cy == pTopY) score -= 5f; // Top block of the 2 first!
                                        }
                                    }
                                }
                                else // Shafting Vertically
                                {
                                    if (Math.Sign(cy - pTopY) == Math.Sign(dY) && cy != pTopY)
                                    {
                                        // Is it in the exact X bounds the player occupies?
                                        if (cx >= pLeftX && cx <= pRightX)
                                        {
                                            score -= 1000f;
                                            score += Math.Abs(cy - pTopY) * 10f; // Closer to player vertically first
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

            // Check range (Distance from player center to target tile center)
            Vector2 targetCenter = new Vector2(targetTileX * tileSize + tileSize / 2f, targetTileY * tileSize + tileSize / 2f);
            float dist = Vector2.Distance(playerCenter, targetCenter);
            targetInRange = dist <= (5.5f * tileSize);

            // Handle mining cooldown
            if (miningCooldown > 0)
            {
                miningCooldown -= (float)gameTime.ElapsedGameTime.TotalSeconds;
            }

            // Interaction
            if (targetInRange)
            {
                if (mouse.LeftButton == ButtonState.Pressed)
                {
                    int blockId = GetTile(targetTileX, targetTileY);
                    if (blockId != 0 && miningCooldown <= 0)
                    {
                        // Apply damage
                        Point targetPoint = new Point(targetTileX, targetTileY);
                        if (!blockDamage.ContainsKey(targetPoint))
                            blockDamage[targetPoint] = 0;

                        blockDamage[targetPoint] += pickaxeDamage;
                        blockDamageTimers[targetPoint] = blockHealDelay; // Reset heal timer
                        miningCooldown = pickaxeCooldownMax; // Reset swing cooldown

                        // Destroy block if health depleted
                        if (blockDamage[targetPoint] >= blockMaxHealth[blockId])
                        {
                            SetTile(targetTileX, targetTileY, 0); // Destroyed
                            blockDamage.Remove(targetPoint); // Clean up memory
                            blockDamageTimers.Remove(targetPoint);

                            // Spawn item drop!
                            Vector2 dropPos = new Vector2(targetTileX * tileSize + tileSize / 2f, targetTileY * tileSize + tileSize / 2f);
                            itemEntities.Add(new ItemEntity(blockId, dropPos));

                            // Recalculate lighting (mining may expose area to sunlight)
                            UpdateLighting(targetTileX, targetTileY);
                        }
                    }
                }
                else if (mouse.RightButton == ButtonState.Pressed)
                {
                    // Place block from selected hotbar slot (must be adjacent to a solid block)
                    bool hasAdjacentBlock = IsBlockSolid(GetTile(targetTileX - 1, targetTileY))
                                         || IsBlockSolid(GetTile(targetTileX + 1, targetTileY))
                                         || IsBlockSolid(GetTile(targetTileX, targetTileY - 1))
                                         || IsBlockSolid(GetTile(targetTileX, targetTileY + 1));

                    if (!IsBlockSolid(GetTile(targetTileX, targetTileY)) && hasAdjacentBlock && miningCooldown <= 0)
                    {
                        Rectangle blockRect = new Rectangle(targetTileX * tileSize, targetTileY * tileSize, tileSize, tileSize);
                        if (!blockRect.Intersects(playerBounds))
                        {
                            Item selected = inventory.GetSelectedItem();
                            if (!selected.IsEmpty)
                            {
                                int placedId = inventory.ConsumeSelected();
                                SetTile(targetTileX, targetTileY, placedId);
                                miningCooldown = pickaxeCooldownMax;

                                // Recalculate lighting (placing may block sunlight or add torch)
                                UpdateLighting(targetTileX, targetTileY);
                            }
                        }
                    }
                }
            }
            else
            {
                // If they let go of left click or moved out of range, allow the next swing to happen instantly upon clicking again
                if (mouse.LeftButton == ButtonState.Released && mouse.RightButton == ButtonState.Released)
                {
                     miningCooldown = 0;
                }
            }

            // --- 4. INFINITE WORLD CHUNK GENERATION ---
            int camChunkX = (int)Math.Floor(camera.Position.X / tileSize / Chunk.Size);
            int camChunkY = (int)Math.Floor(camera.Position.Y / tileSize / Chunk.Size);
            bool chunksChanged = false;

            // Generate chunks strictly in a 3x3 radius around camera to create an infinite world seamlessly
            for (int cx = camChunkX - 3; cx <= camChunkX + 3; cx++)
            {
                for (int cy = camChunkY - 3; cy <= camChunkY + 3; cy++)
                {
                    Point p = new Point(cx, cy);
                    if (!chunks.ContainsKey(p))
                    {
                        GenerateChunk(p);
                        chunksChanged = true;
                    }
                }
            }

            // Unload chunks too far from the camera to free memory
            int unloadRadius = 5;
            List<Point> chunksToRemove = new List<Point>();
            foreach (Point cp in chunks.Keys)
            {
                if (Math.Abs(cp.X - camChunkX) > unloadRadius || Math.Abs(cp.Y - camChunkY) > unloadRadius)
                    chunksToRemove.Add(cp);
            }
            if (chunksToRemove.Count > 0)
                chunksChanged = true;
            for (int i = 0; i < chunksToRemove.Count; i++)
                chunks.Remove(chunksToRemove[i]);

            // Recompute lighting globally when chunks change — single pass, no boundary seams
            if (chunksChanged)
                RecomputeGlobalLighting();

            // --- BLOCK DAMAGE DECAY ---
            // Blocks heal after not being hit for a while
            List<Point> healed = new List<Point>();
            foreach (Point key in blockDamageTimers.Keys)
                healed.Add(key); // Snapshot keys to avoid modifying during iteration
            for (int i = 0; i < healed.Count; i++)
            {
                Point key = healed[i];
                float timer = blockDamageTimers[key] - (float)gameTime.ElapsedGameTime.TotalSeconds;
                if (timer <= 0)
                {
                    blockDamage.Remove(key);
                    blockDamageTimers.Remove(key);
                }
                else
                {
                    blockDamageTimers[key] = timer;
                }
            }

            // --- 5. HOTBAR SELECTION ---
            // Number keys 1-9 and 0
            Keys[] numKeys = new Keys[] { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9, Keys.D0 };
            for (int i = 0; i < numKeys.Length; i++)
            {
                if (keyboard.IsKeyDown(numKeys[i]) && prevKeyboard.IsKeyUp(numKeys[i]))
                    inventory.SelectedSlot = i;
            }

            // Scroll wheel — CTRL+Scroll = zoom, plain scroll = hotbar
            int scrollDelta = mouse.ScrollWheelValue - prevScrollValue;
            if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
            {
                if (scrollDelta > 0)
                    camera.Zoom = MathHelper.Clamp(camera.Zoom + 0.25f, 0.5f, 4f);
                else if (scrollDelta < 0)
                    camera.Zoom = MathHelper.Clamp(camera.Zoom - 0.25f, 0.5f, 4f);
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

            // T key: convert 1 dirt in selected slot into 1 torch
            if (keyboard.IsKeyDown(Keys.T) && prevKeyboard.IsKeyUp(Keys.T))
            {
                Item sel = inventory.Slots[inventory.SelectedSlot];
                if (sel.ID == 1 && sel.StackCount > 0) // Must be holding dirt
                {
                    inventory.Slots[inventory.SelectedSlot].StackCount--;
                    if (inventory.Slots[inventory.SelectedSlot].StackCount <= 0)
                        inventory.Slots[inventory.SelectedSlot] = Item.Empty;
                    inventory.AddItem(5, 1); // Add 1 torch
                }
            }

            // --- 6. UPDATE ITEM ENTITIES ---
            for (int i = itemEntities.Count - 1; i >= 0; i--)
            {
                itemEntities[i].Update(dt, playerBounds);

                // World collision for item entities (so they don't fall through blocks)
                ItemEntity ie = itemEntities[i];
                int tileAtFeetX = (int)Math.Floor(ie.Position.X / tileSize);
                int tileAtFeetY = (int)Math.Floor((ie.Position.Y + 4) / tileSize);

                if (IsBlockSolid(GetTile(tileAtFeetX, tileAtFeetY)))
                {
                    ie.Position.Y = tileAtFeetY * tileSize - 4;
                    ie.Velocity.Y = 0;
                    ie.Velocity.X *= 0.8f; // Extra ground friction
                }

                // Also check horizontal collisions
                int tileAtSideX = (int)Math.Floor((ie.Position.X + Math.Sign(ie.Velocity.X) * 4) / tileSize);
                int tileAtSideY = (int)Math.Floor(ie.Position.Y / tileSize);
                if (IsBlockSolid(GetTile(tileAtSideX, tileAtSideY)))
                {
                    ie.Velocity.X = -ie.Velocity.X * 0.5f; // Bounce off walls
                }

                if (ie.Collected)
                {
                    inventory.AddItem(ie.ItemID, 1);
                    itemEntities.RemoveAt(i);
                }
                else if (ie.Despawned)
                {
                    itemEntities.RemoveAt(i);
                }
            }

            prevKeyboard = keyboard;
            prevMouse = mouse;

            base.Update(gameTime);
        }

        private void GenerateChunk(Point chunkPos)
        {
            Chunk chunk = new Chunk(chunkPos);
            chunks[chunkPos] = chunk;

            for (int lx = 0; lx < Chunk.Size; lx++)
            {
                int worldX = chunkPos.X * Chunk.Size + lx;
                
                // Macro noise: Very slow frequency (0.005) crossing multiple chunks, determining large hills/valleys
                float macroNoise = noiseGen.Get1DNoise(worldX, 0.005f, 2, 0.5f, 2.0f);
                
                // Micro noise: Faster frequency (0.03) determining tiny, randomly placed 1-3 block bumps and steps
                float microNoise = noiseGen.Get1DNoise(worldX, 0.04f, 2, 0.5f, 2.0f);
                
                // Combine them for a base surface level
                int surfaceY = 100 + (int)(macroNoise * 40) + (int)(microNoise * 5);

                for (int ly = 0; ly < Chunk.Size; ly++)
                {
                    int worldY = chunkPos.Y * Chunk.Size + ly;
                    
                    if (worldY < surfaceY)
                    {
                        // Air
                    }
                    else if (worldY >= surfaceY && worldY < surfaceY + 15)
                    {
                        chunk.Tiles[lx, ly] = 1; // Dirt
                    }
                    else
                    {
                        int blockType = 2; // Stone
                        if (noiseGen.Get2DNoise(worldX, worldY, 0.15f, 2, 0.5f, 2.0f) > 0.65f)
                            blockType = 3; // Copper
                        if (worldY > surfaceY + 40 && noiseGen.Get2DNoise(worldX + 1000, worldY + 1000, 0.2f, 2, 0.5f, 2.0f) > 0.70f)
                            blockType = 4; // Iron
                        chunk.Tiles[lx, ly] = blockType;
                    }
                }
            }

            // Lighting is computed globally via RecomputeGlobalLighting() after all chunks load
        }

        // Global lighting recomputation — eliminates chunk boundary artifacts
        // by processing ALL loaded chunks in one unified pass
        private void RecomputeGlobalLighting()
        {
            // Phase 1: Clear ALL light in ALL loaded chunks to 0
            foreach (Chunk c in chunks.Values)
            {
                for (int lx = 0; lx < Chunk.Size; lx++)
                    for (int ly = 0; ly < Chunk.Size; ly++)
                        c.Light[lx, ly] = 0;
            }

            // Phase 2: Global sunlight columns — process entire vertical columns across chunk boundaries
            // Group loaded chunks by their X chunk coordinate, sorted by Y ascending (sky to underground)
            Dictionary<int, List<int>> columnChunks = new Dictionary<int, List<int>>();
            foreach (Point pos in chunks.Keys)
            {
                if (!columnChunks.ContainsKey(pos.X))
                    columnChunks[pos.X] = new List<int>();
                columnChunks[pos.X].Add(pos.Y);
            }
            foreach (var kvp in columnChunks)
                kvp.Value.Sort(); // Sort Y ascending (top to bottom)

            // For each chunk-column, propagate sunlight top-to-bottom across all chunks seamlessly
            foreach (var kvp in columnChunks)
            {
                int chunkX = kvp.Key;
                List<int> sortedYs = kvp.Value;

                for (int lx = 0; lx < Chunk.Size; lx++)
                {
                    bool sunlightActive = true;

                    for (int ci = 0; ci < sortedYs.Count; ci++)
                    {
                        int chunkY = sortedYs[ci];
                        Chunk chunk = chunks[new Point(chunkX, chunkY)];

                        // If there's a gap between this chunk and the previous one,
                        // sunlight continues through unloaded space (treated as air)
                        if (ci > 0 && sortedYs[ci] != sortedYs[ci - 1] + 1)
                            sunlightActive = true; // Gap = unloaded sky, reset to sunlit

                        for (int ly = 0; ly < Chunk.Size; ly++)
                        {
                            int tile = chunk.Tiles[lx, ly];
                            if (sunlightActive && !IsBlockSolid(tile))
                            {
                                chunk.Light[lx, ly] = (byte)currentSunlightLevel;
                            }
                            else if (IsBlockSolid(tile))
                            {
                                sunlightActive = false;
                            }
                        }
                    }
                }
            }

            // Phase 3: Seed torches with light level 15
            foreach (Chunk c in chunks.Values)
            {
                for (int lx = 0; lx < Chunk.Size; lx++)
                    for (int ly = 0; ly < Chunk.Size; ly++)
                        if (c.Tiles[lx, ly] == 5)
                            c.Light[lx, ly] = 15;
            }

            // Phase 4: Single global BFS over ALL loaded chunks — no chunk boundary seams
            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;
            foreach (Point pos in chunks.Keys)
            {
                int wx = pos.X * Chunk.Size;
                int wy = pos.Y * Chunk.Size;
                if (wx < minX) minX = wx;
                if (wy < minY) minY = wy;
                if (wx + Chunk.Size > maxX) maxX = wx + Chunk.Size;
                if (wy + Chunk.Size > maxY) maxY = wy + Chunk.Size;
            }
            SpreadLightRegion(minX, minY, maxX, maxY);
        }

        // BFS flood-fill light spreading over a world-coordinate region
        private void SpreadLightRegion(int minX, int minY, int maxX, int maxY)
        {
            Queue<int> queueX = new Queue<int>();
            Queue<int> queueY = new Queue<int>();
            Queue<byte> queueL = new Queue<byte>();

            // Seed: find all tiles in region that already have light > 0
            for (int x = minX; x < maxX; x++)
            {
                for (int y = minY; y < maxY; y++)
                {
                    byte light = GetLight(x, y);
                    if (light > 1) // Only seed if light can actually spread (>1 because -1 = 0)
                    {
                        queueX.Enqueue(x);
                        queueY.Enqueue(y);
                        queueL.Enqueue(light);
                    }
                }
            }

            // BFS spread
            int[] dx = new int[] { -1, 1, 0, 0 };
            int[] dy = new int[] { 0, 0, -1, 1 };

            while (queueX.Count > 0)
            {
                int x = queueX.Dequeue();
                int y = queueY.Dequeue();
                byte level = queueL.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + dx[d];
                    int ny = y + dy[d];

                    int neighborTile = GetTile(nx, ny);

                    // Light dims -1 through air, -4 through solids (visible ~3-4 blocks deep)
                    int reduction = IsBlockSolid(neighborTile) ? 2 : 1;
                    int newLevel = level - reduction;

                    if (newLevel > 0 && newLevel > GetLight(nx, ny))
                    {
                        SetLight(nx, ny, (byte)newLevel);
                        queueX.Enqueue(nx);
                        queueY.Enqueue(ny);
                        queueL.Enqueue((byte)newLevel);
                    }
                }
            }
        }

        // Incremental lighting update when a block is placed or destroyed
        private void UpdateLighting(int centerX, int centerY)
        {
            int radius = 16;

            // Phase 1: Clear light in the affected radius
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                for (int y = centerY - radius; y <= centerY + radius; y++)
                {
                    SetLight(x, y, 0);
                }
            }

            // Phase 2: Re-apply sunlight columns (air only, stops at first solid)
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                int startY = centerY - radius;

                // Sunlight only continues if the tile above the cleared zone is air with full brightness
                byte aboveLight = GetLight(x, startY - 1);
                int aboveTile = GetTile(x, startY - 1);
                bool sunlightActive = !IsBlockSolid(aboveTile) && aboveLight >= (byte)currentSunlightLevel;

                for (int y = startY; y <= centerY + radius; y++)
                {
                    int tile = GetTile(x, y);

                    if (sunlightActive && !IsBlockSolid(tile))
                    {
                        SetLight(x, y, (byte)currentSunlightLevel);
                    }
                    else
                    {
                        sunlightActive = false;
                    }
                }
            }

            // Phase 3: Re-seed torches in the zone
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                for (int y = centerY - radius; y <= centerY + radius; y++)
                {
                    if (GetTile(x, y) == 5)
                        SetLight(x, y, 15);
                }
            }

            // Phase 4: BFS spread from all light sources + perimeter bleed-in
            SpreadLightRegion(centerX - radius - 1, centerY - radius - 1, centerX + radius + 2, centerY + radius + 2);
        }

        // Returns the tint color used to render a given block type
        private Color GetBlockColor(int blockId)
        {
            switch (blockId)
            {
                case 1: return new Color(139, 90, 43);    // Dirt brown
                case 2: return Color.Gray;                 // Stone
                case 3: return Color.DarkOrange;           // Copper
                case 4: return new Color(200, 200, 210);   // Iron
                case 5: return new Color(255, 200, 50);    // Torch
                default: return Color.White;
            }
        }

        // Air and torches are non-solid (player can walk through them)
        private bool IsBlockSolid(int blockId)
        {
            return blockId != 0 && blockId != 5;
        }

        // Checks if a given rectangle overlaps with any solid block in the world
        private bool CheckCollision(Rectangle rect)
        {
            // Floor division correctly maps negative world coordinates (-15/32 = -1 instead of 0)
            int leftTile = (int)Math.Floor((float)rect.Left / tileSize);
            int rightTile = (int)Math.Floor((float)(rect.Right - 1) / tileSize);
            int topTile = (int)Math.Floor((float)rect.Top / tileSize);
            int bottomTile = (int)Math.Floor((float)(rect.Bottom - 1) / tileSize);

            for (int y = topTile; y <= bottomTile; y++)
            {
                for (int x = leftTile; x <= rightTile; x++)
                {
                    if (IsBlockSolid(GetTile(x, y)))
                        return true;
                }
            }
            return false;
        }

        protected override void Draw(GameTime gameTime)
        {
            // --- DYNAMIC SKY COLOR ---
            Color skyColor;
            Color nightColor = new Color(10, 10, 40);
            Color dawnColor = new Color(255, 180, 80);
            Color duskColor = new Color(255, 120, 80);

            if (timeOfDay >= 7.5f && timeOfDay < 17.5f)
            {
                skyColor = Color.LightSkyBlue; // full day
            }
            else if (timeOfDay >= 19.5f || timeOfDay < 4.5f)
            {
                skyColor = nightColor; // full night
            }
            else if (timeOfDay >= 4.5f && timeOfDay < 7.5f)
            {
                // Dawn: night -> gold -> sky blue
                float t = (timeOfDay - 4.5f) / 3f;
                if (t < 0.5f)
                    skyColor = Color.Lerp(nightColor, dawnColor, t * 2f);
                else
                    skyColor = Color.Lerp(dawnColor, Color.LightSkyBlue, (t - 0.5f) * 2f);
            }
            else // 17.5 to 19.5 — dusk
            {
                float t = (timeOfDay - 17.5f) / 2f;
                if (t < 0.5f)
                    skyColor = Color.Lerp(Color.LightSkyBlue, duskColor, t * 2f);
                else
                    skyColor = Color.Lerp(duskColor, nightColor, (t - 0.5f) * 2f);
            }
            GraphicsDevice.Clear(skyColor);

            // --- DRAW SUN / MOON / STARS (screen space, behind world) ---
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            int vpW = GraphicsDevice.Viewport.Width;
            int vpH = GraphicsDevice.Viewport.Height;
            int celestialSize = 48;

            // Sun: visible 4:30 to 19:30
            if (timeOfDay >= 4.5f && timeOfDay < 19.5f)
            {
                float sunT = (timeOfDay - 4.5f) / 15f; // 0 at dawn, 1 at dusk
                float sunAngle = MathHelper.Pi * sunT;
                int sunX = (int)(vpW * 0.1f + vpW * 0.8f * sunT);
                int sunY = (int)(vpH * 0.5f - (float)Math.Sin(sunAngle) * vpH * 0.4f);

                // Sun glow (larger, semi-transparent)
                spriteBatch.Draw(circleTexture,
                    new Rectangle(sunX - celestialSize, sunY - celestialSize, celestialSize * 2, celestialSize * 2),
                    new Color(255, 255, 100, 60));
                // Sun body
                spriteBatch.Draw(circleTexture,
                    new Rectangle(sunX - celestialSize / 2, sunY - celestialSize / 2, celestialSize, celestialSize),
                    new Color(255, 240, 100));
            }

            // Moon: visible 19:30 to 4:30 (wraps midnight)
            float moonTime = timeOfDay < 12f ? timeOfDay + 24f : timeOfDay;
            if (moonTime >= 19.5f && moonTime < 28.5f)
            {
                float moonT = (moonTime - 19.5f) / 9f; // 0 to 1 over the night
                float moonAngle = MathHelper.Pi * moonT;
                int moonX = (int)(vpW * 0.1f + vpW * 0.8f * moonT);
                int moonY = (int)(vpH * 0.5f - (float)Math.Sin(moonAngle) * vpH * 0.35f);

                spriteBatch.Draw(circleTexture,
                    new Rectangle(moonX - celestialSize / 2, moonY - celestialSize / 2, celestialSize, celestialSize),
                    new Color(220, 220, 240));
            }

            // Stars: visible when sunlight < 12 (night and transitions)
            if (currentSunlightLevel < 12)
            {
                float starAlpha = 1f - (currentSunlightLevel - 4f) / 8f;
                starAlpha = MathHelper.Clamp(starAlpha, 0f, 1f);
                Random starRand = new Random(42); // fixed seed = same positions every frame
                for (int s = 0; s < 80; s++)
                {
                    int sx = starRand.Next(vpW);
                    int sy = starRand.Next((int)(vpH * 0.6f));
                    int starSize = starRand.Next(1, 3);
                    spriteBatch.Draw(blankTexture, new Rectangle(sx, sy, starSize, starSize),
                        new Color(255, 255, 255, (byte)(starAlpha * 255)));
                }
            }
            spriteBatch.End();

            // Apply camera transform to the spriteBatch
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, camera.GetViewMatrix(GraphicsDevice.Viewport));

            // 1. DRAW THE WORLD
            // Optimization: Only draw tiles that are visibly on screen
            // Account for zoom when calculating visible tile range
            float halfViewW = (GraphicsDevice.Viewport.Width / 2f) / camera.Zoom;
            float halfViewH = (GraphicsDevice.Viewport.Height / 2f) / camera.Zoom;
            int startX = (int)Math.Floor((camera.Position.X - halfViewW) / tileSize) - 1;
            int endX = (int)Math.Floor((camera.Position.X + halfViewW) / tileSize) + 2;
            int startY = (int)Math.Floor((camera.Position.Y - halfViewH) / tileSize) - 1;
            int endY = (int)Math.Floor((camera.Position.Y + halfViewH) / tileSize) + 2;

            for (int x = startX; x < endX; x++)
            {
                for (int y = startY; y < endY; y++)
                {
                    int blockId = GetTile(x, y);
                    byte light = GetLight(x, y);
                    float brightness = light / 15f;
                    Rectangle tileRect = new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize);

                    if (blockId == 5) // Torch: draw as small bright rectangle
                    {
                        Rectangle torchRect = new Rectangle(x * tileSize + 6, y * tileSize + 3, 4, 10);
                        spriteBatch.Draw(blankTexture, torchRect, new Color(255, 200, 50));
                    }
                    else if (blockId != 0) // Solid block
                    {
                        Color blockColor = GetBlockColor(blockId);
                        // Apply lighting: multiply color by brightness
                        Color litColor = new Color(
                            (byte)(blockColor.R * brightness),
                            (byte)(blockColor.G * brightness),
                            (byte)(blockColor.B * brightness));
                        spriteBatch.Draw(dirtTexture, tileRect, litColor);

                        // Grass on top of surface dirt (also dimmed)
                        if (blockId == 1)
                        {
                            bool exposedToAir = (y == 0) || !IsBlockSolid(GetTile(x, y - 1));
                            if (exposedToAir)
                            {
                                Color grassColor = new Color(
                                    (byte)(Color.LimeGreen.R * brightness),
                                    (byte)(Color.LimeGreen.G * brightness),
                                    (byte)(Color.LimeGreen.B * brightness));
                                Rectangle grassRect = new Rectangle(x * tileSize, y * tileSize, tileSize, 3);
                                spriteBatch.Draw(blankTexture, grassRect, grassColor);
                            }
                        }

                        // Draw Damage Cracks (not affected by lighting)
                        Point p = new Point(x, y);
                        int damage;
                        if (blockDamage.TryGetValue(p, out damage))
                        {
                            float damagePercent = (float)damage / blockMaxHealth[blockId];
                            int crackIndex = -1;

                            if (damagePercent >= 0.75f) crackIndex = 2; // Heavy
                            else if (damagePercent >= 0.50f) crackIndex = 1; // Medium
                            else if (damagePercent >= 0.25f) crackIndex = 0; // Light

                            if (crackIndex >= 0)
                            {
                                spriteBatch.Draw(crackTextures[crackIndex], tileRect, Color.White);
                            }
                        }
                    }

                    // Darkness overlay on ALL tiles (including air) so caves are dark
                    if (light < 15)
                    {
                        float darkness = 1f - brightness;
                        spriteBatch.Draw(blankTexture, tileRect, new Color(0, 0, 0, darkness));
                    }
                }
            }

            // 2. DRAW THE PLAYER
            // Draw our player rectangle in Red
            spriteBatch.Draw(blankTexture, playerBounds, Color.Red);

            // 2.5 DRAW ITEM ENTITIES
            for (int i = 0; i < itemEntities.Count; i++)
            {
                ItemEntity ie = itemEntities[i];
                Color itemColor = GetBlockColor(ie.ItemID);
                Rectangle itemRect = new Rectangle((int)ie.Position.X - 4, (int)ie.Position.Y - 4, 8, 8);
                spriteBatch.Draw(blankTexture, itemRect, itemColor);
            }

            // 3. DRAW MOUSE SELECTION HIGHLIGHT
            Rectangle highlightRect = new Rectangle(targetTileX * tileSize, targetTileY * tileSize, tileSize, tileSize);

            // Red if out of range, white if in range.
            // Yellow if smart cursor is active.
            Color highlightColor = targetInRange ? Color.White * 0.4f : Color.Red * 0.4f;
            if (smartCursorEnabled && targetInRange)
                highlightColor = Color.Yellow * 0.4f;

            spriteBatch.Draw(blankTexture, highlightRect, highlightColor);

            spriteBatch.End();

            // --- HUD LAYER (Screen Space, no camera transform) ---
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            int slotSize = 48;
            int slotPadding = 4;
            int hotbarWidth = inventory.HotbarSize * (slotSize + slotPadding) - slotPadding;
            int hotbarStartX = (GraphicsDevice.Viewport.Width - hotbarWidth) / 2;
            int hotbarY = GraphicsDevice.Viewport.Height - slotSize - 10;

            for (int i = 0; i < inventory.HotbarSize; i++)
            {
                int slotX = hotbarStartX + i * (slotSize + slotPadding);
                Rectangle slotRect = new Rectangle(slotX, hotbarY, slotSize, slotSize);

                // Slot background
                Color slotBg = (i == inventory.SelectedSlot) ? new Color(255, 255, 255, 180) : new Color(50, 50, 50, 180);
                spriteBatch.Draw(blankTexture, slotRect, slotBg);

                // Slot border
                Color borderColor = (i == inventory.SelectedSlot) ? Color.Yellow : new Color(120, 120, 120, 200);
                spriteBatch.Draw(blankTexture, new Rectangle(slotX, hotbarY, slotSize, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(slotX, hotbarY + slotSize - 2, slotSize, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(slotX, hotbarY, 2, slotSize), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(slotX + slotSize - 2, hotbarY, 2, slotSize), borderColor);

                // Draw item icon
                Item slotItem = inventory.Slots[i];
                if (!slotItem.IsEmpty)
                {
                    Color itemColor = GetBlockColor(slotItem.ID);
                    Rectangle iconRect = new Rectangle(slotX + 8, hotbarY + 8, slotSize - 16, slotSize - 16);
                    spriteBatch.Draw(dirtTexture, iconRect, itemColor);

                    // Draw stack count using pixel digits (no font needed)
                    if (slotItem.StackCount > 1)
                    {
                        string countText = slotItem.StackCount.ToString();
                        int digitW = 5;
                        int digitH = 7;
                        int scale = 1;
                        int totalW = countText.Length * (digitW + 1) * scale - scale;
                        int drawX = slotX + slotSize - totalW - 3;
                        int drawY = hotbarY + slotSize - digitH * scale - 3;

                        for (int c = 0; c < countText.Length; c++)
                        {
                            int digit = countText[c] - '0';
                            bool[] pattern = digitPatterns[digit];
                            int ox = drawX + c * (digitW + 1) * scale;
                            for (int py = 0; py < digitH; py++)
                            {
                                for (int px = 0; px < digitW; px++)
                                {
                                    if (pattern[py * digitW + px])
                                    {
                                        // Shadow
                                        spriteBatch.Draw(blankTexture, new Rectangle(ox + px * scale + 1, drawY + py * scale + 1, scale, scale), Color.Black);
                                        // Pixel
                                        spriteBatch.Draw(blankTexture, new Rectangle(ox + px * scale, drawY + py * scale, scale, scale), Color.White);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // --- TIME DISPLAY (top-right) ---
            {
                int hours = (int)timeOfDay;
                int minutes = (int)((timeOfDay - hours) * 60f);
                string timeText = hours.ToString("D2") + ":" + minutes.ToString("D2");
                int digitW = 5, digitH = 7, scale = 2;
                int totalW = timeText.Length * (digitW + 1) * scale;
                int timeDrawX = GraphicsDevice.Viewport.Width - totalW - 10;
                int timeDrawY = 10;

                // Semi-transparent background
                spriteBatch.Draw(blankTexture, new Rectangle(timeDrawX - 4, timeDrawY - 4, totalW + 8, digitH * scale + 8), new Color(0, 0, 0, 120));

                for (int c = 0; c < timeText.Length; c++)
                {
                    char ch = timeText[c];
                    int ox = timeDrawX + c * (digitW + 1) * scale;
                    if (ch == ':')
                    {
                        // Draw colon as two dots
                        spriteBatch.Draw(blankTexture, new Rectangle(ox + scale, timeDrawY + 2 * scale, scale, scale), Color.White);
                        spriteBatch.Draw(blankTexture, new Rectangle(ox + scale, timeDrawY + 4 * scale, scale, scale), Color.White);
                        continue;
                    }
                    int digit = ch - '0';
                    if (digit < 0 || digit > 9) continue;
                    bool[] pattern = digitPatterns[digit];
                    for (int py = 0; py < digitH; py++)
                    {
                        for (int px = 0; px < digitW; px++)
                        {
                            if (pattern[py * digitW + px])
                            {
                                spriteBatch.Draw(blankTexture, new Rectangle(ox + px * scale + 1, timeDrawY + py * scale + 1, scale, scale), Color.Black);
                                spriteBatch.Draw(blankTexture, new Rectangle(ox + px * scale, timeDrawY + py * scale, scale, scale), Color.White);
                            }
                        }
                    }
                }
            }

#if DEBUG
            // --- DEBUG OVERLAY ---
            if (debugOverlayVisible)
            {
                int dScale = 1;
                int dDigitW = 5, dDigitH = 7;
                int lineH = (dDigitH + 2) * dScale;
                int overlayX = 10;
                int overlayY = 10;

                // Debug info lines
                string[] debugLines = new string[]
                {
                    "F1 FAST TIME " + (debugFastTime ? "ON" : "OFF"),
                    "F2 SKIP 1HR",
                    "F3 TOGGLE OVERLAY",
                    "TIME " + ((int)timeOfDay).ToString("D2") + ":" + ((int)((timeOfDay - (int)timeOfDay) * 60f)).ToString("D2"),
                    "SUN LVL " + currentSunlightLevel.ToString(),
                    "POS " + ((int)playerPosition.X).ToString() + " " + ((int)playerPosition.Y).ToString(),
                    "CHUNKS " + chunks.Count.ToString(),
                    "FPS " + ((int)(1.0 / gameTime.ElapsedGameTime.TotalSeconds)).ToString(),
                };

                // Background
                int maxLineW = 0;
                foreach (string line in debugLines)
                    if (line.Length > maxLineW) maxLineW = line.Length;
                int bgW = maxLineW * (dDigitW + 1) * dScale + 16;
                int bgH = debugLines.Length * lineH + 12;
                spriteBatch.Draw(blankTexture, new Rectangle(overlayX - 4, overlayY - 4, bgW, bgH), new Color(0, 0, 0, 180));

                // Draw each line using pixel digits
                for (int lineIdx = 0; lineIdx < debugLines.Length; lineIdx++)
                {
                    string line = debugLines[lineIdx];
                    int lx = overlayX;
                    int ly = overlayY + lineIdx * lineH;

                    for (int c = 0; c < line.Length; c++)
                    {
                        char ch = line[c];
                        int ox = lx + c * (dDigitW + 1) * dScale;

                        bool[] pattern = null;
                        if (ch >= '0' && ch <= '9')
                            pattern = digitPatterns[ch - '0'];
                        else if (ch >= 'A' && ch <= 'Z')
                            letterPatterns.TryGetValue(ch, out pattern);
                        else if (ch >= 'a' && ch <= 'z')
                            letterPatterns.TryGetValue((char)(ch - 32), out pattern); // uppercase lookup

                        if (pattern != null)
                        {
                            for (int py = 0; py < dDigitH; py++)
                                for (int px = 0; px < dDigitW; px++)
                                    if (pattern[py * dDigitW + px])
                                        spriteBatch.Draw(blankTexture, new Rectangle(ox + px * dScale, ly + py * dScale, dScale, dScale), Color.LimeGreen);
                        }
                        else if (ch == ':')
                        {
                            spriteBatch.Draw(blankTexture, new Rectangle(ox + dScale, ly + 2 * dScale, dScale, dScale), Color.LimeGreen);
                            spriteBatch.Draw(blankTexture, new Rectangle(ox + dScale, ly + 4 * dScale, dScale, dScale), Color.LimeGreen);
                        }
                        // spaces and other chars are just skipped (blank)
                    }
                }
            }
#endif

            spriteBatch.End();

            base.Draw(gameTime);
        }
    }
}