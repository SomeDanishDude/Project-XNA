using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public class WorldRenderer
    {
        private World world;
        private Random rng;

        public WorldRenderer(World world)
        {
            this.world = world;
            rng = new Random(42);
        }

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
            int currentSunlightLevel = dayNight.GetSunlightLevel();
            float globalTime = atmo.GlobalTime;
            float windSpeed = atmo.WindSpeed;

            // --- DYNAMIC SKY COLOR ---
            Color skyColor = dayNight.GetSkyColor();
            gd.Clear(skyColor);

            // --- DRAW SUN / MOON / STARS (screen space, behind world) ---
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            int vpW = gd.Viewport.Width;
            int vpH = gd.Viewport.Height;
            int celestialSize = 48;

            // Sun: visible 4:30 to 19:30
            if (timeOfDay >= 4.5f && timeOfDay < 19.5f)
            {
                float sunT = (timeOfDay - 4.5f) / 15f;
                float sunAngle = MathHelper.Pi * sunT;
                int sunX = (int)(vpW * 0.1f + vpW * 0.8f * sunT);
                int sunY = (int)(vpH * 0.5f - (float)Math.Sin(sunAngle) * vpH * 0.4f);

                // Sun glow (larger, semi-transparent)
                sb.Draw(circleTexture,
                    new Rectangle(sunX - celestialSize, sunY - celestialSize, celestialSize * 2, celestialSize * 2),
                    new Color(255, 255, 100, 60));
                // Sun body
                sb.Draw(circleTexture,
                    new Rectangle(sunX - celestialSize / 2, sunY - celestialSize / 2, celestialSize, celestialSize),
                    new Color(255, 240, 100));
            }

            // Moon: visible 19:30 to 4:30 (wraps midnight)
            float moonTime = timeOfDay < 12f ? timeOfDay + 24f : timeOfDay;
            if (moonTime >= 19.5f && moonTime < 28.5f)
            {
                float moonT = (moonTime - 19.5f) / 9f;
                float moonAngle = MathHelper.Pi * moonT;
                int moonX = (int)(vpW * 0.1f + vpW * 0.8f * moonT);
                int moonY = (int)(vpH * 0.5f - (float)Math.Sin(moonAngle) * vpH * 0.35f);

                sb.Draw(circleTexture,
                    new Rectangle(moonX - celestialSize / 2, moonY - celestialSize / 2, celestialSize, celestialSize),
                    new Color(220, 220, 240));
            }

            // Stars: visible when sunlight < 12 (night and transitions)
            if (currentSunlightLevel < 12)
            {
                float starAlpha = 1f - (currentSunlightLevel - 4f) / 8f;
                starAlpha = MathHelper.Clamp(starAlpha, 0f, 1f);
                rng = new Random(42);
                for (int s = 0; s < 80; s++)
                {
                    int sx = rng.Next(vpW);
                    int sy = rng.Next((int)(vpH * 0.6f));
                    int starSize = rng.Next(1, 3);
                    sb.Draw(blankTexture, new Rectangle(sx, sy, starSize, starSize),
                        new Color(255, 255, 255, (byte)(starAlpha * 255)));
                }
            }
            sb.End();

            // --- PARALLAX MOUNTAINS & CLOUDS (screen space, behind world) ---
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            float skyBrightness = currentSunlightLevel / 15f;

            // Back mountain layer (0.2x parallax)
            if (atmo.MountainHeights1 != null)
            {
                Color mtColor1 = new Color(
                    (byte)(40 * skyBrightness), (byte)(50 * skyBrightness), (byte)(70 * skyBrightness));
                float mtOffset1 = camera.Position.X * 0.2f;
                for (int mx = 0; mx < vpW; mx += 4)
                {
                    int idx = (int)((mx + mtOffset1) / 8f) % atmo.MountainHeights1.Length;
                    if (idx < 0) idx += atmo.MountainHeights1.Length;
                    int mh = (int)atmo.MountainHeights1[idx];
                    sb.Draw(blankTexture, new Rectangle(mx, vpH - mh, 4, mh), mtColor1);
                }
            }

            // Front mountain layer (0.4x parallax)
            if (atmo.MountainHeights2 != null)
            {
                Color mtColor2 = new Color(
                    (byte)(60 * skyBrightness), (byte)(80 * skyBrightness), (byte)(60 * skyBrightness));
                float mtOffset2 = camera.Position.X * 0.4f;
                for (int mx = 0; mx < vpW; mx += 4)
                {
                    int idx = (int)((mx + mtOffset2) / 8f) % atmo.MountainHeights2.Length;
                    if (idx < 0) idx += atmo.MountainHeights2.Length;
                    int mh = (int)atmo.MountainHeights2[idx];
                    sb.Draw(blankTexture, new Rectangle(mx, vpH - mh, 4, mh), mtColor2);
                }
            }

            // Clouds (0.5x parallax, fade at night)
            float cloudAlpha = currentSunlightLevel >= 12 ? 1f :
                currentSunlightLevel >= 4 ? 0.15f + (currentSunlightLevel - 4f) / 8f * 0.85f : 0.15f;
            for (int ci = 0; ci < Atmosphere.MaxClouds; ci++)
            {
                float cx = atmo.Clouds[ci].X - camera.Position.X * 0.5f;
                // Wrap to screen range
                float screenW = vpW + atmo.Clouds[ci].Width * 2;
                cx = ((cx % screenW) + screenW) % screenW - atmo.Clouds[ci].Width;
                float cAlpha = atmo.Clouds[ci].Opacity * cloudAlpha;
                Color cc = Color.White * cAlpha;
                // Main body
                sb.Draw(blankTexture,
                    new Rectangle((int)cx, (int)atmo.Clouds[ci].Y, (int)atmo.Clouds[ci].Width, (int)atmo.Clouds[ci].Height), cc);
                // Softer top (narrower, lighter)
                sb.Draw(blankTexture,
                    new Rectangle((int)(cx + atmo.Clouds[ci].Width * 0.15f), (int)(atmo.Clouds[ci].Y - atmo.Clouds[ci].Height * 0.3f),
                    (int)(atmo.Clouds[ci].Width * 0.7f), (int)(atmo.Clouds[ci].Height * 0.5f)), cc * 0.6f);
                // Softer bottom bump
                sb.Draw(blankTexture,
                    new Rectangle((int)(cx + atmo.Clouds[ci].Width * 0.25f), (int)(atmo.Clouds[ci].Y + atmo.Clouds[ci].Height * 0.8f),
                    (int)(atmo.Clouds[ci].Width * 0.5f), (int)(atmo.Clouds[ci].Height * 0.4f)), cc * 0.5f);
            }
            sb.End();

            // Apply camera transform to the spriteBatch
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, camera.GetViewMatrix(gd.Viewport));

            // Optimization: Only draw tiles that are visibly on screen
            float halfViewW = (gd.Viewport.Width / 2f) / camera.Zoom;
            float halfViewH = (gd.Viewport.Height / 2f) / camera.Zoom;
            int startX = Math.Max(0, (int)Math.Floor((camera.Position.X - halfViewW) / tileSize) - 1);
            int endX = Math.Min(world.Width, (int)Math.Floor((camera.Position.X + halfViewW) / tileSize) + 2);
            int startY = Math.Max(0, (int)Math.Floor((camera.Position.Y - halfViewH) / tileSize) - 1);
            int endY = Math.Min(world.Height, (int)Math.Floor((camera.Position.Y + halfViewH) / tileSize) + 2);

            // --- PASS 1: BACKGROUND FLORA (drawn behind player, darkened tint) ---
            for (int x = startX; x < endX; x++)
            {
                for (int y = startY; y < endY; y++)
                {
                    int blockId = world.GetTile(x, y);
                    if (blockId != BlockID.Wood && blockId != BlockID.Leaves && blockId != BlockID.Acorn && blockId != BlockID.TallGrass && blockId != BlockID.Flower) continue;

                    byte light = world.GetLight(x, y);
                    float brightness = (light / 15f) * 0.7f; // 0.7 tint = background look

                    if (blockId == BlockID.Wood) // Wood trunk
                    {
                        Rectangle tileRect = new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize);
                        Texture2D woodTex = (tileTextures != null && blockId < tileTextures.Length) ? tileTextures[blockId] : null;
                        if (woodTex != null)
                            sb.Draw(woodTex, tileRect, new Color(brightness, brightness, brightness));
                        else
                        {
                            Color woodColor = BlockProperties.GetBlockColor(BlockID.Wood);
                            sb.Draw(blankTexture, tileRect, new Color(
                                (byte)(woodColor.R * brightness), (byte)(woodColor.G * brightness), (byte)(woodColor.B * brightness)));
                        }
                    }
                    else if (blockId == BlockID.Leaves) // Leaves (animated sway)
                    {
                        float leafPhase = (x * 31 + y * 17) * 0.1f;
                        int leafSway = (int)((float)Math.Sin(globalTime * 1.5f + leafPhase) * windSpeed * 1.0f);
                        Rectangle tileRect = new Rectangle(x * tileSize + leafSway, y * tileSize, tileSize, tileSize);
                        Texture2D leavesTex = (tileTextures != null && blockId < tileTextures.Length) ? tileTextures[blockId] : null;
                        if (leavesTex != null)
                            sb.Draw(leavesTex, tileRect, new Color(brightness, brightness, brightness));
                        else
                        {
                            Color leafColor = BlockProperties.GetBlockColor(BlockID.Leaves);
                            sb.Draw(blankTexture, tileRect, new Color(
                                (byte)(leafColor.R * brightness), (byte)(leafColor.G * brightness), (byte)(leafColor.B * brightness)));
                        }
                    }
                    else if (blockId == BlockID.Acorn) // Sapling
                    {
                        Color sapColor = new Color((byte)(50 * brightness), (byte)(160 * brightness), (byte)(50 * brightness));
                        sb.Draw(blankTexture, new Rectangle(x * tileSize + 6, y * tileSize + 5, 4, 11), sapColor);
                    }
                    else if (blockId == BlockID.TallGrass) // Tall Grass (animated sway)
                    {
                        int grassHash = x * 73856093 ^ y * 19349663;
                        float grassPhase = (grassHash & 0xFF) / 255f * MathHelper.TwoPi;
                        float sway = (float)Math.Sin(globalTime * 2.5f + grassPhase) * windSpeed * 2f;

                        // 5 blades with varied positions, heights, colors
                        int[] bladeX = { 1, 4, 7, 10, 13 };
                        for (int bi = 0; bi < 5; bi++)
                        {
                            int bHash = grassHash + bi * 7919;
                            int bHeight = 6 + (bHash & 7);
                            int bx = x * tileSize + bladeX[bi] + ((bHash >> 3) & 1);
                            int by = y * tileSize + (tileSize - bHeight);

                            // Per-blade color variation
                            byte gR = (byte)(60 + ((bHash >> 5) & 0x1F));
                            byte gG = (byte)(140 + ((bHash >> 8) & 0x3F));
                            byte gB = (byte)(40 + ((bHash >> 11) & 0x1F));
                            Color bladeColor = new Color((byte)(gR * brightness), (byte)(gG * brightness), (byte)(gB * brightness));

                            // Bottom half: anchored (no sway)
                            int baseH = bHeight / 2;
                            sb.Draw(blankTexture, new Rectangle(bx, by + (bHeight - baseH), 2, baseH), bladeColor);

                            // Top half: tip sways with wind
                            float tipSway = sway * (0.7f + bi * 0.15f);
                            int tipH = bHeight - baseH;
                            sb.Draw(blankTexture, new Rectangle(bx + (int)tipSway, by, 2, tipH), bladeColor);
                        }
                    }
                    else if (blockId == BlockID.Flower) // Flower
                    {
                        Color stemColor = new Color((byte)(60 * brightness), (byte)(140 * brightness), (byte)(40 * brightness));
                        sb.Draw(blankTexture, new Rectangle(x * tileSize + 7, y * tileSize + 6, 2, 10), stemColor);
                        int colorVar = Math.Abs((x * 31 + y * 17) % 4);
                        Color head;
                        switch (colorVar)
                        {
                            case 0: head = Color.Red; break;
                            case 1: head = Color.Yellow; break;
                            case 2: head = new Color(200, 100, 255); break;
                            default: head = Color.White; break;
                        }
                        head = new Color((byte)(head.R * brightness), (byte)(head.G * brightness), (byte)(head.B * brightness));
                        sb.Draw(blankTexture, new Rectangle(x * tileSize + 5, y * tileSize + 3, 6, 4), head);
                    }

                    // Damage cracks on flora blocks
                    Point fp = new Point(x, y);
                    int fdamage;
                    if (mining.BlockDamage.TryGetValue(fp, out fdamage))
                    {
                        int maxHp = BlockProperties.GetMaxHealth(blockId);
                        float damagePercent = (float)fdamage / maxHp;
                        int crackIndex = -1;
                        if (damagePercent >= 0.75f) crackIndex = 2;
                        else if (damagePercent >= 0.50f) crackIndex = 1;
                        else if (damagePercent >= 0.25f) crackIndex = 0;
                        if (crackIndex >= 0)
                            sb.Draw(crackTextures[crackIndex], new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize), Color.White);
                    }
                }
            }

            // --- PASS 2: FOREGROUND BLOCKS (terrain, ores, torches) ---
            for (int x = startX; x < endX; x++)
            {
                for (int y = startY; y < endY; y++)
                {
                    int blockId = world.GetTile(x, y);
                    byte light = world.GetLight(x, y);
                    float brightness = light / 15f;
                    Rectangle tileRect = new Rectangle(x * tileSize, y * tileSize, tileSize, tileSize);

                    if (blockId == BlockID.Torch) // Torch (animated flicker)
                    {
                        int flickHash = (int)(globalTime * 10f) ^ (x * 7 + y * 13);
                        int jitterX = (flickHash & 1) == 0 ? 0 : ((flickHash & 2) == 0 ? -1 : 1);
                        int jitterY = (flickHash >> 2 & 1) == 0 ? 0 : -1;
                        byte flickR = (byte)Math.Min(255, 230 + (flickHash & 0x1F));
                        byte flickG = (byte)Math.Min(255, 160 + ((flickHash >> 3) & 0x3F));

                        Texture2D torchTex = (tileTextures != null && blockId < tileTextures.Length) ? tileTextures[blockId] : null;
                        if (torchTex != null)
                            sb.Draw(torchTex, new Rectangle(tileRect.X + jitterX, tileRect.Y + jitterY, tileSize, tileSize), Color.White);
                        else
                        {
                            // Torch body
                            sb.Draw(blankTexture,
                                new Rectangle(x * tileSize + 6 + jitterX, y * tileSize + 3 + jitterY, 4, 10),
                                new Color(flickR, flickG, 30));
                            // Flame tip (brighter, larger jitter)
                            sb.Draw(blankTexture,
                                new Rectangle(x * tileSize + 5 + jitterX, y * tileSize + 1 + jitterY, 6, 4),
                                new Color(255, flickG, 0, 180));
                        }

                        // Spark emission
                        int sparkTick = (int)(globalTime * 8f);
                        if (((sparkTick + x * 73 + y * 137) % 12) == 0)
                        {
                            particles.Spawn(
                                new Vector2(x * tileSize + 7 + jitterX, y * tileSize + 1),
                                new Vector2((float)(rng.NextDouble() - 0.5) * 12f, -15f - (float)rng.NextDouble() * 10f),
                                0.5f + (float)rng.NextDouble() * 0.5f,
                                new Color(255, 180 + rng.Next(75), 30 + rng.Next(40)),
                                1f + (float)rng.NextDouble()
                            );
                        }
                    }
                    else if (blockId != BlockID.Air && blockId != BlockID.Wood && blockId != BlockID.Leaves && blockId != BlockID.Acorn && blockId != BlockID.TallGrass && blockId != BlockID.Flower) // Solid terrain block
                    {
                        // Check for grass-topped dirt
                        bool isGrassTop = false;
                        if (blockId == BlockID.Dirt)
                        {
                            int aboveTile = world.GetTile(x, y - 1);
                            isGrassTop = (y == 0) || (!BlockProperties.IsBlockSolid(aboveTile) && aboveTile != BlockID.Wood && aboveTile != BlockID.Leaves);
                        }

                        // Try sprite texture first
                        Texture2D spriteTex = null;
                        if (isGrassTop && grassTopTexture != null)
                            spriteTex = grassTopTexture;
                        else if (tileTextures != null && blockId < tileTextures.Length)
                            spriteTex = tileTextures[blockId];

                        if (spriteTex != null)
                        {
                            // Draw sprite with lighting tint
                            Color litColor = new Color(brightness, brightness, brightness);
                            sb.Draw(spriteTex, tileRect, litColor);
                        }
                        else
                        {
                            // Procedural fallback
                            Color blockColor = BlockProperties.GetBlockColor(blockId);
                            Color litColor = new Color(
                                (byte)(blockColor.R * brightness),
                                (byte)(blockColor.G * brightness),
                                (byte)(blockColor.B * brightness));
                            sb.Draw(blankTexture, tileRect, litColor);

                            // Grass overlay on dirt (procedural fallback)
                            if (isGrassTop)
                            {
                                Color grassColor = new Color(
                                    (byte)(Color.LimeGreen.R * brightness),
                                    (byte)(Color.LimeGreen.G * brightness),
                                    (byte)(Color.LimeGreen.B * brightness));
                                Rectangle grassRect = new Rectangle(x * tileSize, y * tileSize, tileSize, 3);
                                sb.Draw(blankTexture, grassRect, grassColor);
                            }
                        }

                        // Draw Damage Cracks (always on top of either sprite or procedural)
                        Point p = new Point(x, y);
                        int damage;
                        if (mining.BlockDamage.TryGetValue(p, out damage))
                        {
                            int maxHp = BlockProperties.GetMaxHealth(blockId);
                            float damagePercent = (float)damage / maxHp;
                            int crackIndex = -1;
                            if (damagePercent >= 0.75f) crackIndex = 2;
                            else if (damagePercent >= 0.50f) crackIndex = 1;
                            else if (damagePercent >= 0.25f) crackIndex = 0;
                            if (crackIndex >= 0)
                                sb.Draw(crackTextures[crackIndex], tileRect, Color.White);
                        }
                    }

                    // Darkness overlay on ALL tiles (including air) so caves are dark
                    if (light < 15)
                    {
                        float darkness = 1f - brightness;
                        sb.Draw(blankTexture, tileRect, new Color(0, 0, 0, darkness));
                    }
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
#if DEBUG
            if (debugShowHitbox)
                sb.Draw(blankTexture, player.Bounds, Color.Red * 0.4f);
#endif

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
            {
                ItemEntity ie = itemEntities[i];
                Color itemColor = BlockProperties.GetBlockColor(ie.ItemID);
                Rectangle itemRect = new Rectangle((int)ie.Position.X - 4, (int)ie.Position.Y - 4, 8, 8);
                sb.Draw(blankTexture, itemRect, itemColor);
            }

            // Draw particles (world space)
#if DEBUG
            if (debugParticlesVisible)
#endif
            {
                particles.Draw(sb, blankTexture);
            }

            // Draw mouse selection highlight
            Rectangle highlightRect = new Rectangle(targetTileX * tileSize, targetTileY * tileSize, tileSize, tileSize);
            Color highlightColor = targetInRange ? Color.White * 0.4f : Color.Red * 0.4f;
            if (smartCursorEnabled && targetInRange)
                highlightColor = Color.Yellow * 0.4f;
            sb.Draw(blankTexture, highlightRect, highlightColor);

            sb.End();
        }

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
                "SAPLINGS " + trees.SaplingTimers.Count.ToString(),
                "TIME " + ((int)dayNight.TimeOfDay).ToString("D2") + ":" + ((int)((dayNight.TimeOfDay - (int)dayNight.TimeOfDay) * 60f)).ToString("D2"),
                "SUN LVL " + dayNight.GetSunlightLevel().ToString(),
                "WIND " + atmo.WindSpeed.ToString("F2"),
                "PARTICLES " + particles.Count.ToString(),
                "POS " + ((int)player.Position.X).ToString() + " " + ((int)player.Position.Y).ToString(),
                "WORLD " + world.Width.ToString() + "X" + world.Height.ToString(),
                "FPS " + ((int)(1.0 / gameTime.ElapsedGameTime.TotalSeconds)).ToString(),
            };

            // Background
            int maxLineW = 0;
            foreach (string line in debugLines)
                if (line.Length > maxLineW) maxLineW = line.Length;
            int bgW = maxLineW * (PixelFont.CharW + 1) * dScale + 16;
            int bgH = debugLines.Length * lineH + 12;
            sb.Draw(blankTexture, new Rectangle(overlayX - 4, overlayY - 4, bgW, bgH), new Color(0, 0, 0, 180));

            // Draw each line using PixelFont
            for (int lineIdx = 0; lineIdx < debugLines.Length; lineIdx++)
            {
                int ly = overlayY + lineIdx * lineH;
                PixelFont.DrawText(sb, blankTexture, debugLines[lineIdx], overlayX, ly, dScale, Color.LimeGreen);
            }
#endif
        }
    }
}
