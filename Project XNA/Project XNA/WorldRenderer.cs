using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Draws one frame of the world: sky layers (screen space), then tiles / flora / creatures / player /
    /// effects (camera space), then an additive glow pass. The living-world systems are plugged in through
    /// the public fields below (set once by MasterControl); every one of them is optional (null = skipped).
    /// </summary>
    public class WorldRenderer
    {
        private World world;
        private Random rng;

        // --- PLUGGED-IN SYSTEMS (all optional) ---
        public SkyRenderer Sky;
        public WeatherSystem Weather;
        public GroundMist Mist;
        public AmbientParticleSystem Ambient;
        public CreatureSystem Creatures;
        public PlayerFeel Feel;
        public TorchGlow Torches;
        public EcologySystem Ecology;
        public TreeSystem Trees;
        public WorldGenerator WorldGen;
        public LightingEngine Lighting;

        /// <summary>False while the game is paused / in menus so drawing never spawns particles.</summary>
        public bool SpawnEffects = true;

        // --- PER-FRAME REUSABLE BUFFERS ---
        private float[] windCol = new float[256];
        private float[] shadeCol = new float[256];
        private List<Point> glowingMushrooms = new List<Point>(32);

        public WorldRenderer(World world)
        {
            this.world = world;
            rng = new Random(42);
        }

        // =========================================================
        //  MAIN DRAW
        // =========================================================
        public void DrawWorld(
            SpriteBatch sb, Texture2D blankTexture, Texture2D[] tileTextures,
            Texture2D grassTopTexture, Texture2D circleTexture, Texture2D[] crackTextures,
            GraphicsDevice gd, Camera2D camera, Player player, PlayerRenderer playerRenderer,
            DayNightCycle dayNight, Atmosphere atmo, ParticleSystem particles,
            MiningSystem mining, Inventory inventory, List<ItemEntity> itemEntities,
            EnemySystem enemies,
            int targetTileX, int targetTileY, bool targetInRange, bool smartCursorEnabled,
            bool debugShowHitbox, bool debugParticlesVisible, GameTime gameTime)
        {
            int tileSize = world.TileSize;
            float timeOfDay = dayNight.TimeOfDay;
            int sunlight = Lighting != null ? Lighting.CurrentSunlightLevel : dayNight.GetSunlightLevel();
            float globalTime = atmo.GlobalTime;
            int vpW = gd.Viewport.Width;
            int vpH = gd.Viewport.Height;

            float weatherIntensity = Weather != null ? Weather.Intensity : 0f;
            float cloudCover = Weather != null ? Weather.CloudCover : 0.3f;
            float skyDim = Weather != null ? Weather.SkyDim : 1f;
            float mistIntensity = Mist != null ? Mist.Intensity : 0f;

            // --- HORIZON: screen Y of the average ground line around the camera (anchors the distance layers) ---
            float horizonScreenY = ComputeHorizonScreenY(camera, vpW, vpH, tileSize);

            // =========================================================
            //  SCREEN SPACE: SKY
            // =========================================================
            if (Sky != null)
            {
                Sky.DrawBackdrop(sb, gd, blankTexture, circleTexture, vpW, vpH, camera.Position.X, horizonScreenY,
                    dayNight, atmo, weatherIntensity, cloudCover, skyDim, mistIntensity, globalTime, sunlight);
            }
            else
            {
                gd.Clear(dayNight.GetSkyColor());
            }

            // Weather sky effects (lightning, rainbow) and distant flocks sit between the clouds and the near treeline
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            if (Weather != null)
            {
                Vector2 sunPos = Sky != null ? Sky.SunScreenPos : new Vector2(vpW * 0.5f, vpH * 0.3f);
                float sunElev = Sky != null ? Sky.SunElevation : 0.5f;
                bool sunVisible = Sky != null ? Sky.SunVisible : true;
                Weather.DrawSky(sb, blankTexture, circleTexture, vpW, vpH, sunPos, sunElev, sunVisible);
            }
            if (Creatures != null)
                Creatures.DrawSky(sb, blankTexture, vpW, vpH, sunlight / 15f, camera.Position.X, atmo.WindSpeed);
            sb.End();

            if (Sky != null)
            {
                Sky.DrawForeground(sb, blankTexture, circleTexture, vpW, vpH, camera.Position.X, horizonScreenY,
                    dayNight, atmo, skyDim, mistIntensity, globalTime, sunlight);
            }

            // =========================================================
            //  CAMERA SPACE: WORLD
            // =========================================================
            Matrix view = camera.GetViewMatrix(gd.Viewport);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, view);

            int startX, startY, endX, endY;
            camera.GetVisibleTileBounds(gd.Viewport, tileSize, world.Width, world.Height, out startX, out startY, out endX, out endY);
            int cols = Math.Max(1, endX - startX);
            if (windCol.Length < cols) { windCol = new float[cols + 64]; shadeCol = new float[cols + 64]; }

            // Per-column wind (gust fronts) and cloud shadow, computed once per frame
            for (int i = 0; i < cols; i++)
                windCol[i] = atmo.GetWindAt((startX + i) * tileSize + tileSize / 2);
            if (Sky != null)
                Sky.FillCloudShade(shadeCol, startX, endX, tileSize, camera, vpW, vpH, atmo, sunlight);
            else
                Array.Clear(shadeCol, 0, cols);

            if (Torches != null)
                Torches.Prepare(world, startX, startY, endX, endY, globalTime);

            glowingMushrooms.Clear();

            // --- PASS 0: BACKWALL (earth behind tunnels and caves) ---
            // Below 0.75x zoom every 1-3 px detail is sub-pixel, so bevels, specks, moss, bark and tufts are skipped.
            bool detail = camera.Zoom >= 0.75f;
            bool anyDamage = mining.BlockDamage.Count > 0;
            for (int x = startX; x < endX; x++)
            {
                int surface = world.GetSurfaceHeight(x);
                for (int y = Math.Max(startY, surface + 1); y < endY; y++)
                {
                    if (BlockProperties.IsBlockOpaque(world.Tiles[x, y])) continue;
                    float wallLight = world.Light[x, y] / 15f;
                    if (Torches != null) wallLight *= 1f + Torches.GetFlicker(x, y);
                    if (wallLight > 1f) wallLight = 1f;
                    FloraRenderer.DrawBackwall(sb, blankTexture, world, x, y, tileSize, detail, wallLight);
                }
            }

            // --- PASS 1: BACKGROUND FLORA (trunks, leaves, decor) ---
            for (int x = startX; x < endX; x++)
            {
                int col = x - startX;
                float wind = windCol[col];
                float shade = shadeCol[col];
                int surface = world.GetSurfaceHeight(x);

                for (int y = startY; y < endY; y++)
                {
                    int blockId = world.Tiles[x, y];
                    if (blockId == BlockID.Air) continue;
                    bool isDecor = BlockProperties.IsDecor(blockId);
                    if (blockId != BlockID.Wood && blockId != BlockID.Leaves && !isDecor) continue;

                    byte light = world.Light[x, y];
                    float brightness = light / 15f;
                    if (!isDecor) brightness *= 0.78f;                       // trunks/leaves sit behind the player
                    if (y >= surface - 8 && y <= surface + 3) brightness *= 1f - 0.28f * shade;   // cloud shadow on the surface band
                    if (Torches != null) brightness *= 1f + Torches.GetFlicker(x, y);
                    if (brightness > 1f) brightness = 1f;

                    if (blockId == BlockID.Wood)
                    {
                        float b = brightness * TileVariant.Shade(x, y);
                        Rectangle tileRect = new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize);
                        Texture2D woodTex = (tileTextures != null && blockId < tileTextures.Length) ? tileTextures[blockId] : null;
                        if (woodTex != null)
                            sb.Draw(woodTex, tileRect, new Color(b, b, b));
                        else
                            sb.Draw(blankTexture, tileRect, TileVariant.Lit(BlockProperties.GetBlockColor(BlockID.Wood), b));
                        if (detail) FloraRenderer.DrawTrunkDetails(sb, blankTexture, world, x, y, tileSize, b);
                    }
                    else if (blockId == BlockID.Leaves)
                    {
                        float leafPhase = (x * 31 + y * 17) * 0.1f;
                        int leafSway = (int)MathHelper.Clamp((float)Math.Sin(globalTime * 1.5f + leafPhase) * wind * 0.8f + wind * 1.2f, -3f, 3f);
                        Rectangle tileRect = new Rectangle(x * tileSize + leafSway, y * tileSize, tileSize, tileSize);
                        Color tint = TileVariant.LeafTint(x, y);
                        Texture2D leavesTex = (tileTextures != null && blockId < tileTextures.Length) ? tileTextures[blockId] : null;
                        if (leavesTex != null)
                        {
                            // leaves.png is already green: scale it toward the canopy tint instead of multiplying twice
                            float rt = 0.55f + 0.45f * tint.R / 255f;
                            float gt = 0.75f + 0.25f * tint.G / 255f;
                            float bt = 0.55f + 0.45f * tint.B / 255f;
                            sb.Draw(leavesTex, tileRect, new Color(rt * brightness, gt * brightness, bt * brightness));
                        }
                        else
                            sb.Draw(blankTexture, tileRect, TileVariant.Lit(tint, brightness));
                    }
                    else // decor: tall grass, flowers, saplings, bushes, pebbles, reeds, vines, mushrooms
                    {
                        float bend = Feel != null ? Feel.GetGrassBend(x, y) : 0f;
                        float growth = 1f;
                        if (blockId == BlockID.Acorn && Trees != null)
                        {
                            float t;
                            if (Trees.SaplingTimers.TryGetValue(new Point(x, y), out t))
                                growth = MathHelper.Clamp(t / TreeSystem.SaplingGrowthTime, 0f, 1f);
                        }
                        Color baseGreen = FloraRenderer.GrassGreen(WorldGen, x);
                        FloraRenderer.DrawDecor(sb, blankTexture, blockId, x, y, tileSize, brightness, wind, bend, globalTime, world, growth, baseGreen);
                        if (blockId == BlockID.Mushroom && glowingMushrooms.Count < 32)
                            glowingMushrooms.Add(new Point(x, y));
                    }

                    if (anyDamage) DrawCracks(sb, crackTextures, mining, x, y, blockId, tileSize);
                }
            }

            // --- PASS 2: SOLID TILES AND TORCHES ---
            Point hitTile = Feel != null && Feel.HitTimer > 0f ? Feel.HitTile : new Point(-1, -1);
            Point placeTile = Feel != null && Feel.PlaceTimer > 0f ? Feel.PlaceTile : new Point(-1, -1);

            for (int x = startX; x < endX; x++)
            {
                int col = x - startX;
                float shade = shadeCol[col];
                float wind = windCol[col];
                int surface = world.GetSurfaceHeight(x);

                for (int y = startY; y < endY; y++)
                {
                    int blockId = world.Tiles[x, y];
                    byte light = world.Light[x, y];
                    float brightness = light / 15f;
                    float warmth = 0f;
                    if (Torches != null)
                    {
                        brightness *= 1f + Torches.GetFlicker(x, y);
                        warmth = Torches.GetWarmth(x, y);
                    }
                    if (y >= surface - 8 && y <= surface + 3) brightness *= 1f - 0.28f * shade;
                    if (brightness > 1f) brightness = 1f;
                    if (brightness < 0f) brightness = 0f;

                    Rectangle tileRect = new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize);
                    bool isDecor = BlockProperties.IsDecor(blockId);

                    if (blockId == BlockID.Torch)
                    {
                        DrawTorch(sb, blankTexture, tileTextures, particles, x, y, tileSize, globalTime, wind);
                    }
                    else if (blockId != BlockID.Air && blockId != BlockID.Wood && blockId != BlockID.Leaves && !isDecor)
                    {
                        // Hit punch: the struck block jolts 1 px away from the player
                        if (x == hitTile.X && y == hitTile.Y)
                            tileRect = new Rectangle(tileRect.X + Feel.HitDir.X, tileRect.Y + Feel.HitDir.Y, tileSize, tileSize);
                        // Place pop-in: a freshly placed block scales up from 50%
                        if (x == placeTile.X && y == placeTile.Y)
                        {
                            int inset = (int)(4f * Feel.PlaceTimer / GameConfig.Feel.PlacePopTime);
                            tileRect = new Rectangle(tileRect.X + inset, tileRect.Y + inset, tileSize - 2 * inset, tileSize - 2 * inset);
                        }

                        // The old per-tile black film (Black * 0.6 * (1 - brightness)) is folded into the tint:
                        // same pixels, half the sprites, no texture switch per tile.
                        float film = 1f - 0.6f * (1f - brightness);
                        float b = brightness * film * TileVariant.Shade(x, y);
                        Color lit = new Color(b, b * (1f - 0.12f * warmth), b * (1f - 0.35f * warmth));
                        bool isGrassTop = blockId == BlockID.Grass;

                        Texture2D spriteTex = null;
                        if (isGrassTop && grassTopTexture != null) spriteTex = grassTopTexture;
                        else if (isGrassTop && tileTextures != null) spriteTex = tileTextures[BlockID.Dirt];
                        else if (tileTextures != null && blockId < tileTextures.Length) spriteTex = tileTextures[blockId];

                        if (spriteTex != null)
                        {
                            sb.Draw(spriteTex, tileRect, lit);
                        }
                        else
                        {
                            Color blockColor = isGrassTop ? BlockProperties.GetBlockColor(BlockID.Dirt) : BlockProperties.GetBlockColor(blockId);
                            sb.Draw(blankTexture, tileRect, new Color(
                                (byte)(blockColor.R * lit.R / 255f), (byte)(blockColor.G * lit.G / 255f), (byte)(blockColor.B * lit.B / 255f)));
                        }

                        // Grass strip + tufts on grass-topped ground (a plain strip when zoomed far out)
                        if (isGrassTop)
                        {
                            Color grassGreen = FloraRenderer.GrassGreen(WorldGen, x);
                            if (detail)
                                FloraRenderer.DrawGrassTop(sb, blankTexture, x, y, tileSize, b, grassGreen);
                            else
                                sb.Draw(blankTexture, new Rectangle(tileRect.X, tileRect.Y, tileRect.Width, 3), TileVariant.Lit(grassGreen, b));
                        }

                        if (detail)
                        {
                            DrawTileSpecks(sb, blankTexture, blockId, x, y, tileSize, b);

                            // Moss on damp dark faces underground
                            if ((blockId == BlockID.Stone || blockId == BlockID.Dirt) && y > surface && light <= 9)
                                FloraRenderer.DrawMoss(sb, blankTexture, world, x, y, tileSize, b);
                        }

                        // Hit flash
                        if (x == hitTile.X && y == hitTile.Y)
                            sb.Draw(blankTexture, tileRect, Color.White * (0.45f * Feel.HitTimer / GameConfig.Feel.HitFlashTime));

                        if (anyDamage) DrawCracks(sb, crackTextures, mining, x, y, blockId, tileSize);
                    }
                    // No darkness film: open-sky air shows the sky layers, backwall and solids carry their own light.
                }
            }

            // Draw the player (flicker during invincibility frames)
            bool drawPlayer = true;
            if (player.InvincibilityTimer > 0f)
            {
                int flick = (int)(player.InvincibilityTimer * 20f);
                if ((flick & 1) == 0) drawPlayer = false;
            }
            if (drawPlayer)
                playerRenderer.Draw(sb, blankTexture, player);
            // --- ENTITIES ---
            playerRenderer.DrawShadow(sb, circleTexture, player, world, timeOfDay);
            if (Creatures != null) Creatures.DrawWorld(sb, blankTexture);
            playerRenderer.Draw(sb, blankTexture, player, Feel, atmo.WindSpeed, globalTime);
#if DEBUG
            if (debugShowHitbox)
                sb.Draw(blankTexture, player.Bounds, Color.Red * 0.4f);
#endif
            ItemEntityRenderer.Draw(sb, blankTexture, circleTexture, itemEntities, world, globalTime,
                camera.Position, camera.GetHalfViewSize(gd.Viewport));

            // Draw enemies (after player for foreground)
            if (enemies != null)
            {
                enemies.Draw(sb, blankTexture, world);
#if DEBUG
                if (debugShowHitbox)
                {
                    foreach (Enemy e in enemies.Enemies)
                        sb.Draw(blankTexture, e.Bounds, Color.Yellow * 0.4f);
                }
#endif
            }

            // Draw item entities
            for (int i = 0; i < itemEntities.Count; i++)
            // --- EFFECTS ---
            if (debugParticlesVisible)
            {
                if (Ambient != null) Ambient.Draw(sb, blankTexture, world);
            }
            if (Mist != null) Mist.Draw(sb, blankTexture, world, startX, endX, atmo, globalTime, dayNight.GetHorizonColor());
            if (debugParticlesVisible)
                particles.Draw(sb, blankTexture);
            if (Ecology != null) Ecology.DrawEffects(sb, blankTexture);
            if (Weather != null) Weather.DrawWorld(sb, blankTexture, world);

            // --- CURSOR --- (no red square floating in empty sky: out-of-range is only shown on actual blocks)
            if (targetInRange || world.GetTile(targetTileX, targetTileY) != BlockID.Air)
            {
                Rectangle highlightRect = new Rectangle(targetTileX * tileSize, targetTileY * tileSize, tileSize, tileSize);
                Color highlightColor = targetInRange ? Color.White * 0.4f : Color.Red * 0.4f;
                if (smartCursorEnabled && targetInRange)
                    highlightColor = Color.Yellow * 0.4f;
                sb.Draw(blankTexture, highlightRect, highlightColor);
            }

            sb.End();

            // =========================================================
            //  CAMERA SPACE: ADDITIVE GLOW (torch halos, fireflies, fungus)
            // =========================================================
            bool needGlow = (Torches != null && Torches.VisibleTorchCount > 0)
                         || (Creatures != null && Creatures.HasGlow)
                         || glowingMushrooms.Count > 0;
            if (needGlow)
            {
                sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, null, null, null, view);
                if (Torches != null) Torches.DrawHalos(sb, circleTexture, globalTime);
                if (Creatures != null) Creatures.DrawGlow(sb, circleTexture);
                for (int i = 0; i < glowingMushrooms.Count; i++)
                    FloraRenderer.DrawMushroomGlow(sb, blankTexture, circleTexture, glowingMushrooms[i].X, glowingMushrooms[i].Y, tileSize);
                sb.End();
            }
        }

        // =========================================================
        //  HELPERS
        // =========================================================

        /// <summary>Average ground line across the view, projected to screen space and clamped so distance layers stay visible.</summary>
        private float ComputeHorizonScreenY(Camera2D camera, int vpW, int vpH, int tileSize)
        {
            float halfW = (vpW / 2f) / camera.Zoom;
            float sum = 0f;
            int samples = 9;
            for (int i = 0; i < samples; i++)
            {
                float wx = camera.Position.X - halfW + (2f * halfW) * i / (samples - 1);
                int tx = (int)(wx / tileSize);
                sum += world.GetSurfaceHeight(tx) * tileSize;
            }
            float horizonWorldY = sum / samples;
            float screenY = (horizonWorldY - camera.Position.Y) * camera.Zoom + vpH * 0.5f;
            return MathHelper.Clamp(screenY, vpH * 0.35f, vpH * 0.95f);
        }

        private void DrawTorch(SpriteBatch sb, Texture2D blankTexture, Texture2D[] tileTextures, ParticleSystem particles,
            int x, int y, int tileSize, float globalTime, float wind)
        {
            int flickHash = (int)(globalTime * 10f) ^ (x * 7 + y * 13);
            int jitterX = (flickHash & 1) == 0 ? 0 : ((flickHash & 2) == 0 ? -1 : 1);
            int jitterY = (flickHash >> 2 & 1) == 0 ? 0 : -1;
            int lean = (int)MathHelper.Clamp(wind * 1.5f, -2f, 2f);
            byte flickR = (byte)Math.Min(255, 230 + (flickHash & 0x1F));
            byte flickG = (byte)Math.Min(255, 160 + ((flickHash >> 3) & 0x3F));

            Texture2D torchTex = (tileTextures != null && BlockID.Torch < tileTextures.Length) ? tileTextures[BlockID.Torch] : null;
            if (torchTex != null)
            {
                sb.Draw(torchTex, new Rectangle(x * tileSize + jitterX, y * tileSize + jitterY, tileSize, tileSize), Color.White);
            }
            else
            {
                // Stick
                sb.Draw(blankTexture, new Rectangle(x * tileSize + 7, y * tileSize + 6, 2, 8), new Color(110, 75, 40));
                // Flame body and tip lean with the wind
                sb.Draw(blankTexture, new Rectangle(x * tileSize + 6 + jitterX + lean / 2, y * tileSize + 3 + jitterY, 4, 4), new Color(flickR, flickG, 30));
                sb.Draw(blankTexture, new Rectangle(x * tileSize + 5 + jitterX + lean, y * tileSize + 1 + jitterY, 6, 3), new Color(255, flickG, 0) * 0.85f);
                sb.Draw(blankTexture, new Rectangle(x * tileSize + 7 + jitterX + lean, y * tileSize + 2 + jitterY, 2, 2), new Color(255, 255, 200));
            }

            // Spark emission (only while the game is running)
            if (SpawnEffects)
            {
                int sparkTick = (int)(globalTime * 8f);
                if (((sparkTick + x * 73 + y * 137) % 12) == 0)
                {
                    particles.Spawn(
                        new Vector2(x * tileSize + 7 + jitterX, y * tileSize + 1),
                        new Vector2((float)(rng.NextDouble() - 0.5) * 12f, -15f - (float)rng.NextDouble() * 10f),
                        0.5f + (float)rng.NextDouble() * 0.5f,
                        new Color(255, 180 + rng.Next(75), 30 + rng.Next(40)),
                        1f + (float)rng.NextDouble());
                }
                // Faint smoke wisp
                if (((sparkTick + x * 31 + y * 57) % 40) == 0)
                {
                    particles.Spawn(
                        new Vector2(x * tileSize + 7 + jitterX, y * tileSize),
                        new Vector2((float)(rng.NextDouble() - 0.5) * 6f, -12f),
                        1.2f + (float)rng.NextDouble() * 0.8f,
                        new Color(90, 90, 90) * 0.35f,
                        2f, 0f, 1f, false);
                }
            }
        }

        /// <summary>Hash-placed specks and clods so identical tiles stop reading as wallpaper.</summary>
        private void DrawTileSpecks(SpriteBatch sb, Texture2D blankTexture, int blockId, int x, int y, int tileSize, float b)
        {
            int h = TileVariant.Hash(x, y);
            int x0 = x * tileSize, y0 = y * tileSize;
            if (blockId == BlockID.Stone)
            {
                if (h % 6 == 0) sb.Draw(blankTexture, new Rectangle(x0 + (h >> 8) % 13, y0 + (h >> 12) % 13, 2, 2), TileVariant.Lit(new Color(70, 70, 75), b));
                if (h % 11 == 0) sb.Draw(blankTexture, new Rectangle(x0 + (h >> 5) % 12, y0 + (h >> 9) % 14, 3, 1), TileVariant.Lit(new Color(150, 150, 155), b));
            }
            else if (blockId == BlockID.Dirt || blockId == BlockID.Grass)
            {
                if (h % 5 == 0) sb.Draw(blankTexture, new Rectangle(x0 + (h >> 8) % 13, y0 + 4 + (h >> 12) % 10, 2, 2), TileVariant.Lit(new Color(110, 70, 32), b));
            }
            else if (blockId == BlockID.Copper)
            {
                if (h % 3 == 0) sb.Draw(blankTexture, new Rectangle(x0 + (h >> 8) % 13, y0 + (h >> 12) % 13, 2, 2), TileVariant.Lit(Color.DarkOrange, b));
            }
            else if (blockId == BlockID.Iron)
            {
                if (h % 3 == 0) sb.Draw(blankTexture, new Rectangle(x0 + (h >> 8) % 13, y0 + (h >> 12) % 13, 2, 2), TileVariant.Lit(new Color(220, 220, 230), b));
            }
        }

        private void DrawCracks(SpriteBatch sb, Texture2D[] crackTextures, MiningSystem mining, int x, int y, int blockId, int tileSize)
        {
            int damage;
            if (!mining.BlockDamage.TryGetValue(new Point(x, y), out damage)) return;
            int maxHp = BlockProperties.GetMaxHealth(blockId);
            if (maxHp <= 0) return;
            float damagePercent = (float)damage / maxHp;
            int crackIndex = -1;
            if (damagePercent >= 0.75f) crackIndex = 2;
            else if (damagePercent >= 0.50f) crackIndex = 1;
            else if (damagePercent >= 0.25f) crackIndex = 0;
            if (crackIndex >= 0)
                sb.Draw(crackTextures[crackIndex], new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize), Color.White);
        }

        // =========================================================
        //  DEBUG OVERLAY
        // =========================================================
        public void DrawDebugOverlay(
            SpriteBatch sb, Texture2D blankTexture, GameTime gameTime,
            Player player, DayNightCycle dayNight, Atmosphere atmo,
            ParticleSystem particles, World world, TreeSystem trees,
            bool debugFastTime, bool debugShowHitbox, bool debugParticlesVisible,
            float debugWindOverride)
        {
#if DEBUG
            int dScale = 1;
            int lineH = (PixelFont.CharH + 2) * dScale;
            int overlayX = 10;
            int overlayY = 10;

            string weatherLine = Weather != null ? "F10 WEATHER " + Weather.State.ToString().ToUpper() + " " + Weather.Intensity.ToString("F2") + " DROPS " + Weather.DropCount.ToString() : "WEATHER OFF";
            string creatureLine = Creatures != null ? "CREATURES " + Creatures.ActiveCount.ToString() : "CREATURES OFF";
            string ambientLine = Ambient != null ? "AMBIENT " + Ambient.Count.ToString() : "AMBIENT OFF";
            string ecoLine = Ecology != null ? "ECO DECAY " + Ecology.DecayingLeafCount.ToString() + " ACORNS " + Ecology.FallingAcornCount.ToString() + " DRIPS " + Ecology.DripCount.ToString() : "ECO OFF";
            string mistLine = Mist != null ? "F11 MIST " + Mist.Intensity.ToString("F2") : "MIST OFF";

            string[] debugLines = new string[]
            {
                "F1 FAST TIME " + (debugFastTime ? "ON" : "OFF"),
                "F2 SKIP 1HR",
                "F3 TOGGLE OVERLAY",
                "F4 SPAWN TREE",
                "F6 CYCLE COLORS",
                "F7 HITBOX " + (debugShowHitbox ? "ON" : "OFF"),
                "F8 PARTICLES " + (debugParticlesVisible ? "ON" : "OFF"),
                "F9 WIND " + (float.IsNaN(debugWindOverride) ? "AUTO" : debugWindOverride.ToString("F1")),
                weatherLine,
                mistLine,
                creatureLine,
                ambientLine,
                ecoLine,
                "SAPLINGS " + trees.SaplingTimers.Count.ToString(),
                "TIME " + ((int)dayNight.TimeOfDay).ToString("D2") + ":" + ((int)((dayNight.TimeOfDay - (int)dayNight.TimeOfDay) * 60f)).ToString("D2") + " DAY " + dayNight.DayCount.ToString(),
                "SUN LVL " + (Lighting != null ? Lighting.CurrentSunlightLevel : dayNight.GetSunlightLevel()).ToString(),
                "WIND " + atmo.WindSpeed.ToString("F2") + " GUSTS " + atmo.GustCount.ToString(),
                "PARTICLES " + particles.Count.ToString(),
                "POS " + ((int)player.Position.X).ToString() + " " + ((int)player.Position.Y).ToString(),
                "WORLD " + world.Width.ToString() + "X" + world.Height.ToString(),
                "FPS " + ((int)(1.0 / gameTime.ElapsedGameTime.TotalSeconds)).ToString(),
            };

            int maxLineW = 0;
            foreach (string line in debugLines)
                if (line.Length > maxLineW) maxLineW = line.Length;
            int bgW = maxLineW * (PixelFont.CharW + 1) * dScale + 16;
            int bgH = debugLines.Length * lineH + 12;
            sb.Draw(blankTexture, new Rectangle(overlayX - 4, overlayY - 4, bgW, bgH), new Color(0, 0, 0, 180));

            for (int lineIdx = 0; lineIdx < debugLines.Length; lineIdx++)
            {
                int ly = overlayY + lineIdx * lineH;
                PixelFont.DrawText(sb, blankTexture, debugLines[lineIdx], overlayX, ly, dScale, Color.LimeGreen);
            }
#endif
        }
    }
}
