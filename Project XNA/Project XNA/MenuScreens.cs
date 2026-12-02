using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Project_XNA
{
    public enum MenuAction
    {
        None,
        CreateWorld,
        Continue,
        Settings,
        Exit,
        Resume,
        SaveAndQuit,
        Back
    }

    public class MenuScreens
    {
        public float MenuPanOffset;
        public int HoveredButton = -1;
        public int SelectedWorldSize = 0;

        /// <summary>One line shown on the main menu and the pause menu when a save or load went wrong; null hides it.</summary>
        public string Notice;

        // Create-world screen: a saved world is only replaced after a second, explicit click
        private bool confirmReplace;
        private float confirmReplaceDelay;

        private DayNightCycle dayNightCycle;
        private Atmosphere atmosphere;
        private SkyRenderer sky;
        private Texture2D circleTexture;

        public MenuScreens(DayNightCycle dayNightCycle, Atmosphere atmosphere, SkyRenderer sky)
        {
            this.dayNightCycle = dayNightCycle;
            this.atmosphere = atmosphere;
            this.sky = sky;
        }

        /// <summary>
        /// Stores the 64x64 filled circle texture the sky uses for sun, moon, clouds and tree crowns. Call once after
        /// LoadContent; the 4-argument Draw* overloads use it (they fall back to the blank pixel when it was never set).
        /// </summary>
        public void SetCircleTexture(Texture2D circle)
        {
            circleTexture = circle;
        }

        // ===== SHARED BACKDROP =====

        /// <summary>Advances the title-screen scenery: slow pan, clock, wind and cloud drift.</summary>
        private void UpdateBackdrop(float dt)
        {
            MenuPanOffset += dt * 20f;
            dayNightCycle.Update(dt, 1f);
            atmosphere.Update(dt);
            atmosphere.UpdateClouds(dt);
        }

        /// <summary>
        /// Full living sky behind the menus (same renderer as the game): clear weather, light cloud cover,
        /// the horizon fixed at MenuHorizonFrac of the screen and the camera panning slowly with MenuPanOffset.
        /// </summary>
        private void DrawBackdrop(SpriteBatch spriteBatch, Texture2D blankTexture, Texture2D circleTexture, int vpW, int vpH)
        {
            float horizonY = vpH * GameConfig.Sky.MenuHorizonFrac;
            int sunlight = dayNightCycle.GetSunlightLevel();
            float globalTime = atmosphere.GlobalTime;
            sky.DrawBackdrop(spriteBatch, spriteBatch.GraphicsDevice, blankTexture, circleTexture, vpW, vpH,
                MenuPanOffset, horizonY, dayNightCycle, atmosphere,
                0f, 0.3f, 1f, 0f, globalTime, sunlight);
            sky.DrawForeground(spriteBatch, blankTexture, circleTexture, vpW, vpH,
                MenuPanOffset, horizonY, dayNightCycle, atmosphere, 1f, 0f, globalTime, sunlight);
        }

        // ===== MAIN MENU =====

        private string[] GetMainMenuButtons()
        {
            if (SaveManager.SaveExists())
                return new string[] { "CONTINUE", "CREATE WORLD", "SETTINGS", "EXIT" };
            else
                return new string[] { "CREATE WORLD", "SETTINGS", "EXIT" };
        }

        public MenuAction UpdateMainMenu(float dt, int vpW, int vpH, MouseState mouse, MouseState prevMouse)
        {
            UpdateBackdrop(dt);

            string[] buttons = GetMainMenuButtons();
            bool hasSave = SaveManager.SaveExists();

            // Button layout
            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.5f);

            HoveredButton = -1;
            for (int i = 0; i < buttons.Length; i++)
            {
                Rectangle btnRect = new Rectangle(btnX, btnStartY + i * btnGap, btnW, btnH);
                if (btnRect.Contains(mouse.X, mouse.Y))
                    HoveredButton = i;
            }

            // Click detection
            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released && HoveredButton >= 0)
            {
                string clicked = buttons[HoveredButton];
                if (clicked == "CONTINUE") return MenuAction.Continue;
                if (clicked == "CREATE WORLD") return MenuAction.CreateWorld;
                if (clicked == "SETTINGS") return MenuAction.Settings;
                if (clicked == "EXIT") return MenuAction.Exit;
            }

            return MenuAction.None;
        }

        /// <summary>Contract overload: uses the circle texture given to SetCircleTexture.</summary>
        public void DrawMainMenu(SpriteBatch spriteBatch, Texture2D blankTexture, int vpW, int vpH)
        {
            DrawMainMenu(spriteBatch, blankTexture, circleTexture ?? blankTexture, vpW, vpH);
        }

        public void DrawMainMenu(SpriteBatch spriteBatch, Texture2D blankTexture, Texture2D circleTexture, int vpW, int vpH)
        {
            // Sky, mountains, clouds and treeline (clears the device, own batches)
            DrawBackdrop(spriteBatch, blankTexture, circleTexture, vpW, vpH);

            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            // Title
            string title = "2D SURVIVAL";
            int titleScale = 4;
            int titleW = PixelFont.MeasureText(title, titleScale);
            int titleX = (vpW - titleW) / 2;
            int titleY = (int)(vpH * 0.2f);
            PixelFont.DrawText(spriteBatch, blankTexture, title, titleX, titleY, titleScale, Color.White, Color.Black);

            // Buttons
            string[] btnLabels = GetMainMenuButtons();
            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.5f);

            for (int i = 0; i < btnLabels.Length; i++)
            {
                int by = btnStartY + i * btnGap;
                bool hovered = (HoveredButton == i);
                Color bgColor = hovered ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
                Color borderColor = hovered ? Color.Yellow : new Color(120, 120, 120, 200);

                // Background
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, btnH), bgColor);
                // Border
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by + btnH - 2, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, 2, btnH), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX + btnW - 2, by, 2, btnH), borderColor);

                // Label
                int textScale = 2;
                int textW = PixelFont.MeasureText(btnLabels[i], textScale);
                int textX = btnX + (btnW - textW) / 2;
                int textY = by + (btnH - PixelFont.CharH * textScale) / 2;
                PixelFont.DrawText(spriteBatch, blankTexture, btnLabels[i], textX, textY, textScale, Color.White, Color.Black);
            }

            DrawNoticeLine(spriteBatch, blankTexture, Notice, vpW, (int)(vpH * 0.38f));

            spriteBatch.End();
        }

        /// <summary>A centred warning line on a dark strip. Drops to the small font when the window is too narrow.</summary>
        private void DrawNoticeLine(SpriteBatch sb, Texture2D tex, string text, int vpW, int y)
        {
            if (string.IsNullOrEmpty(text)) return;

            int scale = PixelFont.MeasureText(text, 2) <= vpW - 40 ? 2 : 1;
            int textW = PixelFont.MeasureText(text, scale);
            int x = (vpW - textW) / 2;
            sb.Draw(tex, new Rectangle(x - 8, y - 6, textW + 16, PixelFont.CharH * scale + 12), new Color(0, 0, 0, 170));
            PixelFont.DrawText(sb, tex, text, x, y, scale, new Color(255, 190, 90), Color.Black);
        }

        // ===== WORLD CREATION =====

        public MenuAction UpdateWorldCreation(float dt, int vpW, int vpH, MouseState mouse, MouseState prevMouse, KeyboardState keyboard, KeyboardState prevKeyboard)
        {
            UpdateBackdrop(dt);
            if (confirmReplaceDelay > 0f) confirmReplaceDelay -= dt;

            if (keyboard.IsKeyDown(Keys.Escape) && !prevKeyboard.IsKeyDown(Keys.Escape))
            {
                confirmReplace = false;
                return MenuAction.Back;
            }

            int btnW = 240, btnH = 44, btnGap = 55;
            int btnX = (vpW - btnW) / 2;
            int sizeStartY = (int)(vpH * 0.35f);

            HoveredButton = -1;
            // 3 size buttons + create + back = 5 buttons
            for (int i = 0; i < 5; i++)
            {
                int by = (i < 3) ? sizeStartY + i * btnGap : sizeStartY + 3 * btnGap + 20 + (i - 3) * btnGap;
                Rectangle btnRect = new Rectangle(btnX, by, btnW, btnH);
                if (btnRect.Contains(mouse.X, mouse.Y))
                    HoveredButton = i;
            }

            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
            {
                if (HoveredButton >= 0 && HoveredButton < 3)
                    SelectedWorldSize = HoveredButton;
                else if (HoveredButton == 3)
                {
                    // The game has one save slot, so a new world replaces the saved one at its first save.
                    // The first click only arms the button; the short delay keeps a double-click from confirming.
                    bool mustConfirm = SaveManager.SaveExists();
                    if (mustConfirm && !confirmReplace)
                    {
                        confirmReplace = true;
                        confirmReplaceDelay = GameConfig.Saving.ReplaceConfirmDelaySeconds;
                    }
                    else if (!mustConfirm || confirmReplaceDelay <= 0f)
                    {
                        confirmReplace = false;
                        return MenuAction.CreateWorld;
                    }
                }
                else if (HoveredButton == 4)
                {
                    confirmReplace = false;
                    return MenuAction.Back;
                }
            }

            return MenuAction.None;
        }

        /// <summary>Contract overload: uses the circle texture given to SetCircleTexture.</summary>
        public void DrawWorldCreation(SpriteBatch spriteBatch, Texture2D blankTexture, int vpW, int vpH)
        {
            DrawWorldCreation(spriteBatch, blankTexture, circleTexture ?? blankTexture, vpW, vpH);
        }

        public void DrawWorldCreation(SpriteBatch spriteBatch, Texture2D blankTexture, Texture2D circleTexture, int vpW, int vpH)
        {
            // Same living backdrop as the main menu
            DrawBackdrop(spriteBatch, blankTexture, circleTexture, vpW, vpH);

            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            // Title
            string title = "CREATE WORLD";
            int titleW = PixelFont.MeasureText(title, 3);
            PixelFont.DrawText(spriteBatch, blankTexture, title, (vpW - titleW) / 2, (int)(vpH * 0.15f), 3, Color.White, Color.Black);

            // Warning while a saved world would be replaced
            if (confirmReplace)
                DrawNoticeLine(spriteBatch, blankTexture, "CLICK REPLACE WORLD TO CONFIRM. THE SAVED WORLD WILL BE LOST", vpW, (int)(vpH * 0.15f) + 44);
            else if (SaveManager.SaveExists())
                DrawNoticeLine(spriteBatch, blankTexture, "A SAVED WORLD ALREADY EXISTS. A NEW WORLD WILL REPLACE IT", vpW, (int)(vpH * 0.15f) + 44);

            // Size buttons
            string[] sizeLabels = new string[] { "SMALL 4200X1200", "MEDIUM 6400X1800", "LARGE 8400X2400" };
            int btnW = 240, btnH = 44, btnGap = 55;
            int btnX = (vpW - btnW) / 2;
            int sizeStartY = (int)(vpH * 0.35f);

            for (int i = 0; i < 3; i++)
            {
                int by = sizeStartY + i * btnGap;
                bool selected = (SelectedWorldSize == i);
                bool hovered = (HoveredButton == i);
                Color bgColor = hovered ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
                Color borderColor = selected ? Color.Yellow : (hovered ? new Color(180, 180, 180) : new Color(120, 120, 120, 200));

                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, btnH), bgColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by + btnH - 2, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, 2, btnH), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX + btnW - 2, by, 2, btnH), borderColor);

                int textW = PixelFont.MeasureText(sizeLabels[i], 1);
                PixelFont.DrawText(spriteBatch, blankTexture, sizeLabels[i], btnX + (btnW - textW) / 2, by + (btnH - PixelFont.CharH) / 2, 1, Color.White, Color.Black);
            }

            // Create + Back buttons
            string[] actionLabels = new string[] { confirmReplace ? "REPLACE WORLD" : "CREATE", "BACK" };
            for (int i = 0; i < 2; i++)
            {
                int by = sizeStartY + 3 * btnGap + 20 + i * btnGap;
                bool hovered = (HoveredButton == i + 3);
                Color bgColor = hovered ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
                Color borderColor = hovered ? Color.Yellow : new Color(120, 120, 120, 200);
                if (i == 0 && confirmReplace)
                {
                    // The armed button looks different from the plain CREATE it replaced
                    bgColor = hovered ? new Color(130, 60, 30, 230) : new Color(95, 45, 25, 220);
                    borderColor = new Color(255, 190, 90);
                }

                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, btnH), bgColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by + btnH - 2, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, 2, btnH), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX + btnW - 2, by, 2, btnH), borderColor);

                int textScale = 2;
                int textW = PixelFont.MeasureText(actionLabels[i], textScale);
                PixelFont.DrawText(spriteBatch, blankTexture, actionLabels[i], btnX + (btnW - textW) / 2, by + (btnH - PixelFont.CharH * textScale) / 2, textScale, Color.White, Color.Black);
            }

            spriteBatch.End();
        }

        // ===== PAUSE MENU =====

        public MenuAction UpdatePaused(int vpW, int vpH, MouseState mouse, MouseState prevMouse, KeyboardState keyboard, KeyboardState prevKeyboard)
        {
            if (keyboard.IsKeyDown(Keys.Escape) && !prevKeyboard.IsKeyDown(Keys.Escape))
            {
                return MenuAction.Resume;
            }

            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.45f);

            HoveredButton = -1;
            for (int i = 0; i < 3; i++)
            {
                Rectangle btnRect = new Rectangle(btnX, btnStartY + i * btnGap, btnW, btnH);
                if (btnRect.Contains(mouse.X, mouse.Y))
                    HoveredButton = i;
            }

            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
            {
                if (HoveredButton == 0) return MenuAction.Resume;
                else if (HoveredButton == 1) return MenuAction.Settings;
                else if (HoveredButton == 2) return MenuAction.SaveAndQuit;
            }

            return MenuAction.None;
        }

        public void DrawPaused(SpriteBatch spriteBatch, Texture2D blankTexture, int vpW, int vpH)
        {
            // Note: The caller should draw the frozen game world before calling this method

            // Dark overlay
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            spriteBatch.Draw(blankTexture, new Rectangle(0, 0, vpW, vpH), new Color(0, 0, 0, 180));

            // Title
            string title = "PAUSED";
            int titleW = PixelFont.MeasureText(title, 3);
            PixelFont.DrawText(spriteBatch, blankTexture, title, (vpW - titleW) / 2, (int)(vpH * 0.25f), 3, Color.White, Color.Black);

            // Buttons
            string[] btnLabels = new string[] { "RESUME", "SETTINGS", "SAVE AND QUIT" };
            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.45f);

            for (int i = 0; i < 3; i++)
            {
                int by = btnStartY + i * btnGap;
                bool hovered = (HoveredButton == i);
                Color bgColor = hovered ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
                Color borderColor = hovered ? Color.Yellow : new Color(120, 120, 120, 200);

                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, btnH), bgColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by + btnH - 2, btnW, 2), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX, by, 2, btnH), borderColor);
                spriteBatch.Draw(blankTexture, new Rectangle(btnX + btnW - 2, by, 2, btnH), borderColor);

                int textScale = 2;
                int textW = PixelFont.MeasureText(btnLabels[i], textScale);
                PixelFont.DrawText(spriteBatch, blankTexture, btnLabels[i], btnX + (btnW - textW) / 2, by + (btnH - PixelFont.CharH * textScale) / 2, textScale, Color.White, Color.Black);
            }

            DrawNoticeLine(spriteBatch, blankTexture, Notice, vpW, (int)(vpH * 0.36f));

            spriteBatch.End();
        }

        /// <summary>
        /// Gets the world dimensions for the currently selected world size.
        /// </summary>
        public void GetSelectedWorldDimensions(out int width, out int height)
        {
            int[] widths = new int[] { 4200, 6400, 8400 };
            int[] heights = new int[] { 1200, 1800, 2400 };
            width = widths[SelectedWorldSize];
            height = heights[SelectedWorldSize];
        }

        // ===== SETTINGS =====

        public MenuAction UpdateSettings(int vpW, int vpH, MouseState mouse, MouseState prevMouse,
            KeyboardState keyboard, KeyboardState prevKeyboard,
            ref float cameraZoom, ref bool particlesVisible)
        {
            if (keyboard.IsKeyDown(Keys.Escape) && !prevKeyboard.IsKeyDown(Keys.Escape))
                return MenuAction.Back;

            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.35f);

            HoveredButton = -1;
            // 4 hit targets: Zoom Left, Zoom Right, Particles Toggle, Back
            Rectangle zoomLeftRect = new Rectangle(btnX, btnStartY, btnW / 2 - 4, btnH);
            Rectangle zoomRightRect = new Rectangle(btnX + btnW / 2 + 4, btnStartY, btnW / 2 - 4, btnH);
            Rectangle particleRect = new Rectangle(btnX, btnStartY + btnGap, btnW, btnH);
            Rectangle backRect = new Rectangle(btnX, btnStartY + btnGap * 3, btnW, btnH);

            if (zoomLeftRect.Contains(mouse.X, mouse.Y)) HoveredButton = 0;
            else if (zoomRightRect.Contains(mouse.X, mouse.Y)) HoveredButton = 1;
            else if (particleRect.Contains(mouse.X, mouse.Y)) HoveredButton = 2;
            else if (backRect.Contains(mouse.X, mouse.Y)) HoveredButton = 3;

            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
            {
                if (HoveredButton == 0)
                    cameraZoom = MathHelper.Clamp(cameraZoom - GameConfig.Camera.ZoomStep, GameConfig.Camera.MinZoom, GameConfig.Camera.MaxZoom);
                else if (HoveredButton == 1)
                    cameraZoom = MathHelper.Clamp(cameraZoom + GameConfig.Camera.ZoomStep, GameConfig.Camera.MinZoom, GameConfig.Camera.MaxZoom);
                else if (HoveredButton == 2)
                    particlesVisible = !particlesVisible;
                else if (HoveredButton == 3)
                    return MenuAction.Back;
            }

            return MenuAction.None;
        }

        public void DrawSettings(SpriteBatch spriteBatch, Texture2D blankTexture, int vpW, int vpH,
            float cameraZoom, bool particlesVisible)
        {
            // Dark overlay
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
            spriteBatch.Draw(blankTexture, new Rectangle(0, 0, vpW, vpH), new Color(0, 0, 0, 180));

            // Title
            string title = "SETTINGS";
            int titleW = PixelFont.MeasureText(title, 3);
            PixelFont.DrawText(spriteBatch, blankTexture, title, (vpW - titleW) / 2, (int)(vpH * 0.18f), 3, Color.White, Color.Black);

            int btnW = 240, btnH = 44, btnGap = 60;
            int btnX = (vpW - btnW) / 2;
            int btnStartY = (int)(vpH * 0.35f);

            // --- ZOOM ROW ---
            // Zoom label
            string zoomLabel = "ZOOM";
            int labelW = PixelFont.MeasureText(zoomLabel, 2);
            PixelFont.DrawText(spriteBatch, blankTexture, zoomLabel, (vpW - labelW) / 2, btnStartY - 24, 2, Color.Gray, Color.Black);

            // Left button (<)
            int halfW = btnW / 2 - 4;
            bool hoverLeft = (HoveredButton == 0);
            Color bgLeft = hoverLeft ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
            Color borderLeft = hoverLeft ? Color.Yellow : new Color(120, 120, 120, 200);
            DrawButton(spriteBatch, blankTexture, btnX, btnStartY, halfW, btnH, "<", 2, bgLeft, borderLeft);

            // Zoom value display
            string zoomText = cameraZoom.ToString("0.00") + "X";
            int valW = PixelFont.MeasureText(zoomText, 2);
            // Don't draw in button area, use a gap
            // Right button (>)
            bool hoverRight = (HoveredButton == 1);
            Color bgRight = hoverRight ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
            Color borderRight = hoverRight ? Color.Yellow : new Color(120, 120, 120, 200);
            DrawButton(spriteBatch, blankTexture, btnX + btnW / 2 + 4, btnStartY, halfW, btnH, ">", 2, bgRight, borderRight);

            // Zoom value centered between buttons
            PixelFont.DrawText(spriteBatch, blankTexture, zoomText, (vpW - valW) / 2, btnStartY + (btnH - PixelFont.CharH * 2) / 2, 2, Color.White, Color.Black);

            // --- PARTICLES ROW ---
            int partY = btnStartY + btnGap;
            string partText = "PARTICLES: " + (particlesVisible ? "ON" : "OFF");
            bool hoverPart = (HoveredButton == 2);
            Color bgPart = hoverPart ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
            Color borderPart = hoverPart ? Color.Yellow : new Color(120, 120, 120, 200);
            DrawButton(spriteBatch, blankTexture, btnX, partY, btnW, btnH, partText, 2, bgPart, borderPart);

            // --- BACK BUTTON ---
            int backY = btnStartY + btnGap * 3;
            bool hoverBack = (HoveredButton == 3);
            Color bgBack = hoverBack ? new Color(60, 60, 100, 220) : new Color(30, 30, 60, 200);
            Color borderBack = hoverBack ? Color.Yellow : new Color(120, 120, 120, 200);
            DrawButton(spriteBatch, blankTexture, btnX, backY, btnW, btnH, "BACK", 2, bgBack, borderBack);

            spriteBatch.End();
        }

        private void DrawButton(SpriteBatch sb, Texture2D tex, int x, int y, int w, int h,
            string label, int textScale, Color bgColor, Color borderColor)
        {
            sb.Draw(tex, new Rectangle(x, y, w, h), bgColor);
            sb.Draw(tex, new Rectangle(x, y, w, 2), borderColor);
            sb.Draw(tex, new Rectangle(x, y + h - 2, w, 2), borderColor);
            sb.Draw(tex, new Rectangle(x, y, 2, h), borderColor);
            sb.Draw(tex, new Rectangle(x + w - 2, y, 2, h), borderColor);

            int textW = PixelFont.MeasureText(label, textScale);
            int textX = x + (w - textW) / 2;
            int textY = y + (h - PixelFont.CharH * textScale) / 2;
            PixelFont.DrawText(sb, tex, label, textX, textY, textScale, Color.White, Color.Black);
        }
    }
}
