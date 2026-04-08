using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Project_XNA
{
    public class InventoryUI
    {
        public Item HeldItem = Item.Empty;
        public int ScrollOffset = 0;

        private const int SlotSize = 48;
        private const int SlotPad = 4;
        private const int GridCols = 10;
        private const int GridRows = 5;
        private const int CraftPanelW = 220;

        public InventoryUI()
        {
        }

        private void GetGridLayout(int vpW, int vpH, out int gridW, out int gridH, out int gridX, out int gridY)
        {
            gridW = GridCols * (SlotSize + SlotPad) - SlotPad;
            gridH = GridRows * (SlotSize + SlotPad) - SlotPad;
            gridX = (vpW + CraftPanelW) / 2 - gridW / 2;
            gridY = (vpH - gridH) / 2;
        }

        private void GetHotbarLayout(Inventory inv, int vpW, int vpH, out int hotbarStartX, out int hotbarY, out int hotbarWidth)
        {
            hotbarWidth = inv.HotbarSize * (SlotSize + SlotPad) - SlotPad;
            hotbarStartX = (vpW - hotbarWidth) / 2;
            hotbarY = vpH - SlotSize - 10;
        }

        /// <summary>
        /// Updates inventory interaction logic. Returns true if the inventory should be closed.
        /// </summary>
        public bool UpdateInventory(KeyboardState kb, KeyboardState prevKb, MouseState mouse, MouseState prevMouse, Inventory inv, int vpW, int vpH, int station = 0)
        {
            // Close inventory
            if ((kb.IsKeyDown(Keys.Escape) && !prevKb.IsKeyDown(Keys.Escape)) ||
                (kb.IsKeyDown(Keys.I) && !prevKb.IsKeyDown(Keys.I)))
            {
                // Return held item to inventory
                if (!HeldItem.IsEmpty)
                {
                    inv.AddItem(HeldItem.ID, HeldItem.StackCount);
                    HeldItem = Item.Empty;
                }
                return true;
            }

            int gridW, gridH, gridX, gridY;
            GetGridLayout(vpW, vpH, out gridW, out gridH, out gridX, out gridY);

            // Determine which slot the mouse is over
            int hoveredSlot = -1;
            for (int i = 0; i < inv.Slots.Length && i < GridCols * GridRows; i++)
            {
                int col = i % GridCols;
                int row = i / GridCols;
                int sx = gridX + col * (SlotSize + SlotPad);
                int sy = gridY + row * (SlotSize + SlotPad);
                Rectangle slotRect = new Rectangle(sx, sy, SlotSize, SlotSize);
                if (slotRect.Contains(mouse.X, mouse.Y))
                {
                    hoveredSlot = i;
                    break;
                }
            }

            // Trash slot
            int trashX = gridX + gridW - SlotSize;
            int trashY = gridY + gridH + 10;
            Rectangle trashRect = new Rectangle(trashX, trashY, SlotSize, SlotSize);
            bool overTrash = trashRect.Contains(mouse.X, mouse.Y);

            // Left-click interactions
            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
            {
                if (overTrash && !HeldItem.IsEmpty)
                {
                    HeldItem = Item.Empty; // Destroy held item
                }
                else if (hoveredSlot >= 0)
                {
                    if (HeldItem.IsEmpty)
                    {
                        // Pick up item from slot
                        if (!inv.Slots[hoveredSlot].IsEmpty)
                        {
                            HeldItem = inv.Slots[hoveredSlot];
                            inv.Slots[hoveredSlot] = Item.Empty;
                        }
                    }
                    else
                    {
                        if (inv.Slots[hoveredSlot].IsEmpty)
                        {
                            // Place held item
                            inv.Slots[hoveredSlot] = HeldItem;
                            HeldItem = Item.Empty;
                        }
                        else if (inv.Slots[hoveredSlot].ID == HeldItem.ID)
                        {
                            // Merge stacks
                            int space = inv.Slots[hoveredSlot].MaxStack - inv.Slots[hoveredSlot].StackCount;
                            int toAdd = HeldItem.StackCount < space ? HeldItem.StackCount : space;
                            inv.Slots[hoveredSlot].StackCount += toAdd;
                            HeldItem.StackCount -= toAdd;
                            if (HeldItem.StackCount <= 0) HeldItem = Item.Empty;
                        }
                        else
                        {
                            // Swap
                            Item temp = inv.Slots[hoveredSlot];
                            inv.Slots[hoveredSlot] = HeldItem;
                            HeldItem = temp;
                        }
                    }
                }
            }

            // Right-click interactions
            if (mouse.RightButton == ButtonState.Pressed && prevMouse.RightButton == ButtonState.Released)
            {
                if (hoveredSlot >= 0)
                {
                    if (!HeldItem.IsEmpty)
                    {
                        // Place one item from held stack
                        if (inv.Slots[hoveredSlot].IsEmpty)
                        {
                            inv.Slots[hoveredSlot] = Item.Create(HeldItem.ID, 1);
                            HeldItem.StackCount--;
                            if (HeldItem.StackCount <= 0) HeldItem = Item.Empty;
                        }
                        else if (inv.Slots[hoveredSlot].ID == HeldItem.ID && inv.Slots[hoveredSlot].StackCount < inv.Slots[hoveredSlot].MaxStack)
                        {
                            inv.Slots[hoveredSlot].StackCount++;
                            HeldItem.StackCount--;
                            if (HeldItem.StackCount <= 0) HeldItem = Item.Empty;
                        }
                    }
                    else if (!inv.Slots[hoveredSlot].IsEmpty)
                    {
                        // Pick up half
                        int total = inv.Slots[hoveredSlot].StackCount;
                        int half = (total + 1) / 2; // ceiling
                        HeldItem = Item.Create(inv.Slots[hoveredSlot].ID, half);
                        inv.Slots[hoveredSlot].StackCount -= half;
                        if (inv.Slots[hoveredSlot].StackCount <= 0)
                            inv.Slots[hoveredSlot] = Item.Empty;
                    }
                }
            }

            // Crafting panel -- click to craft
            List<Recipe> available = CraftingSystem.GetAvailableRecipes(inv, station);
            int craftX = gridX - CraftPanelW - 16;
            int craftY = gridY;
            int recipeH = 36;
            int maxVisible = gridH / recipeH;

            if (mouse.LeftButton == ButtonState.Pressed && prevMouse.LeftButton == ButtonState.Released)
            {
                for (int i = 0; i < available.Count && i < maxVisible; i++)
                {
                    int ri = i + ScrollOffset;
                    if (ri >= available.Count) break;
                    Rectangle recipeRect = new Rectangle(craftX, craftY + i * recipeH, CraftPanelW, recipeH - 2);
                    if (recipeRect.Contains(mouse.X, mouse.Y))
                    {
                        CraftingSystem.Craft(inv, available[ri]);
                        break;
                    }
                }
            }

            // Scroll crafting list
            int scrollDelta = mouse.ScrollWheelValue - prevMouse.ScrollWheelValue;
            if (scrollDelta != 0 && mouse.X >= craftX && mouse.X <= craftX + CraftPanelW)
            {
                ScrollOffset -= scrollDelta / 120;
                if (ScrollOffset < 0) ScrollOffset = 0;
                int maxScroll = available.Count > maxVisible ? available.Count - maxVisible : 0;
                if (ScrollOffset > maxScroll) ScrollOffset = maxScroll;
            }

            return false;
        }

        /// <summary>
        /// Draws the full inventory screen with crafting panel.
        /// Call between SpriteBatch.Begin/End externally, or this manages its own batch.
        /// Note: caller should draw the game world first, then call this. This draws the overlay, grid, crafting, and held item.
        /// </summary>
        public void DrawInventory(SpriteBatch sb, Texture2D pixel, MouseState mouse, Inventory inv, int vpW, int vpH, int station = 0)
        {
            // Dark overlay
            sb.Draw(pixel, new Rectangle(0, 0, vpW, vpH), new Color(0, 0, 0, 150));

            int gridW, gridH, gridX, gridY;
            GetGridLayout(vpW, vpH, out gridW, out gridH, out gridX, out gridY);

            // Panel background
            sb.Draw(pixel, new Rectangle(gridX - 8, gridY - 30, gridW + 16, gridH + 80), new Color(20, 20, 30, 200));
            PixelFont.DrawText(sb, pixel, "INVENTORY", gridX, gridY - 24, 2, Color.White, Color.Black);

            // Draw 50 slots
            for (int i = 0; i < inv.Slots.Length && i < GridCols * GridRows; i++)
            {
                int col = i % GridCols;
                int row = i / GridCols;
                int sx = gridX + col * (SlotSize + SlotPad);
                int sy = gridY + row * (SlotSize + SlotPad);

                bool isHotbar = (row == 0);
                bool isHovered = new Rectangle(sx, sy, SlotSize, SlotSize).Contains(mouse.X, mouse.Y);

                // Slot background
                Color slotBg = isHovered ? new Color(80, 80, 100, 200) : new Color(50, 50, 50, 180);
                sb.Draw(pixel, new Rectangle(sx, sy, SlotSize, SlotSize), slotBg);

                // Border
                Color borderColor = isHotbar ? new Color(200, 180, 100) : new Color(120, 120, 120, 200);
                if (isHovered) borderColor = Color.White;
                sb.Draw(pixel, new Rectangle(sx, sy, SlotSize, 2), borderColor);
                sb.Draw(pixel, new Rectangle(sx, sy + SlotSize - 2, SlotSize, 2), borderColor);
                sb.Draw(pixel, new Rectangle(sx, sy, 2, SlotSize), borderColor);
                sb.Draw(pixel, new Rectangle(sx + SlotSize - 2, sy, 2, SlotSize), borderColor);

                // Item icon
                Item slotItem = inv.Slots[i];
                if (!slotItem.IsEmpty)
                {
                    Color itemColor = BlockProperties.GetBlockColor(slotItem.ID);
                    sb.Draw(pixel, new Rectangle(sx + 8, sy + 8, SlotSize - 16, SlotSize - 16), itemColor);

                    // Stack count
                    if (slotItem.StackCount > 1)
                    {
                        string countText = slotItem.StackCount.ToString();
                        int countW = PixelFont.MeasureText(countText, 1);
                        PixelFont.DrawText(sb, pixel, countText, sx + SlotSize - countW - 3, sy + SlotSize - PixelFont.CharH - 3, 1, Color.White, Color.Black);
                    }

                    // Tooltip on hover (if not holding an item)
                    if (isHovered && HeldItem.IsEmpty)
                    {
                        string name = Item.GetName(slotItem.ID);
                        int nameW = PixelFont.MeasureText(name, 1);
                        int tipX = mouse.X + 12;
                        int tipY = mouse.Y - 16;
                        sb.Draw(pixel, new Rectangle(tipX - 2, tipY - 2, nameW + 4, PixelFont.CharH + 4), new Color(0, 0, 0, 200));
                        PixelFont.DrawText(sb, pixel, name, tipX, tipY, 1, Color.White);
                    }
                }
            }

            // Trash slot
            int trashX = gridX + gridW - SlotSize;
            int trashY = gridY + gridH + 10;
            bool overTrash = new Rectangle(trashX, trashY, SlotSize, SlotSize).Contains(mouse.X, mouse.Y);
            Color trashBg = overTrash ? new Color(120, 40, 40, 200) : new Color(60, 20, 20, 180);
            sb.Draw(pixel, new Rectangle(trashX, trashY, SlotSize, SlotSize), trashBg);
            Color trashBorder = overTrash ? Color.Red : new Color(180, 60, 60);
            sb.Draw(pixel, new Rectangle(trashX, trashY, SlotSize, 2), trashBorder);
            sb.Draw(pixel, new Rectangle(trashX, trashY + SlotSize - 2, SlotSize, 2), trashBorder);
            sb.Draw(pixel, new Rectangle(trashX, trashY, 2, SlotSize), trashBorder);
            sb.Draw(pixel, new Rectangle(trashX + SlotSize - 2, trashY, 2, SlotSize), trashBorder);
            PixelFont.DrawText(sb, pixel, "TRASH", trashX + 4, trashY + SlotSize + 2, 1, new Color(180, 60, 60));

            // --- CRAFTING PANEL ---
            int craftX = gridX - CraftPanelW - 16;
            int craftY = gridY;
            sb.Draw(pixel, new Rectangle(craftX - 8, craftY - 30, CraftPanelW + 16, gridH + 80), new Color(20, 20, 30, 200));
            PixelFont.DrawText(sb, pixel, "CRAFTING", craftX, craftY - 24, 2, Color.White, Color.Black);

            List<Recipe> available = CraftingSystem.GetAvailableRecipes(inv, station);
            int recipeH = 36;
            int maxVisible = gridH / recipeH;

            for (int i = 0; i < maxVisible; i++)
            {
                int ri = i + ScrollOffset;
                if (ri >= available.Count) break;
                Recipe recipe = available[ri];

                int ry = craftY + i * recipeH;
                bool recipeHovered = new Rectangle(craftX, ry, CraftPanelW, recipeH - 2).Contains(mouse.X, mouse.Y);

                // Recipe row background
                Color recipeBg = recipeHovered ? new Color(60, 60, 80, 200) : new Color(40, 40, 50, 150);
                sb.Draw(pixel, new Rectangle(craftX, ry, CraftPanelW, recipeH - 2), recipeBg);

                // Input items
                int ix = craftX + 4;
                for (int j = 0; j < recipe.InputIDs.Length; j++)
                {
                    Color inputColor = BlockProperties.GetBlockColor(recipe.InputIDs[j]);
                    sb.Draw(pixel, new Rectangle(ix, ry + 4, 20, 20), inputColor);
                    PixelFont.DrawText(sb, pixel, recipe.InputCounts[j].ToString(), ix + 22, ry + 10, 1, Color.White);
                    ix += 48;
                }

                // Arrow
                PixelFont.DrawText(sb, pixel, ">>", ix, ry + 10, 1, Color.Gray);
                ix += 18;

                // Output
                Color outputColor = BlockProperties.GetBlockColor(recipe.OutputID);
                sb.Draw(pixel, new Rectangle(ix, ry + 4, 20, 20), outputColor);
                PixelFont.DrawText(sb, pixel, recipe.OutputCount.ToString(), ix + 22, ry + 10, 1, Color.LimeGreen);
            }

            if (available.Count == 0)
            {
                PixelFont.DrawText(sb, pixel, "NO RECIPES", craftX + 10, craftY + 10, 1, Color.Gray);
            }

            // Held item follows cursor
            if (!HeldItem.IsEmpty)
            {
                Color heldColor = BlockProperties.GetBlockColor(HeldItem.ID);
                sb.Draw(pixel, new Rectangle(mouse.X - 12, mouse.Y - 12, 24, 24), heldColor);
                if (HeldItem.StackCount > 1)
                {
                    string countText = HeldItem.StackCount.ToString();
                    PixelFont.DrawText(sb, pixel, countText, mouse.X + 8, mouse.Y + 8, 1, Color.White, Color.Black);
                }
            }
        }

        /// <summary>
        /// Draws the HUD: health hearts, hotbar, and time display.
        /// Should be called within a SpriteBatch.Begin/End block (screen space, no camera).
        /// </summary>
        public void DrawHUD(SpriteBatch sb, Texture2D pixel, Inventory inv, int playerHealth, int playerMaxHealth, float timeOfDay, int vpW, int vpH)
        {
            // Health bar (top-left)
            int heartSize = 24;
            int heartPad = 4;
            int heartY = 10;
            int heartStartX = 10;
            sb.Draw(pixel, new Rectangle(heartStartX - 4, heartY - 4, 10 * (heartSize + heartPad) + 4, heartSize + 8), new Color(0, 0, 0, 120));
            for (int h = 0; h < 10; h++)
            {
                int hx = heartStartX + h * (heartSize + heartPad);
                int heartHP = playerHealth - h * 20;
                Color heartColor;
                if (heartHP >= 20) heartColor = Color.Red;
                else if (heartHP > 0) heartColor = new Color(180, 50, 50);
                else heartColor = new Color(40, 0, 0, 180);
                sb.Draw(pixel, new Rectangle(hx, heartY, heartSize, heartSize), heartColor);
            }

            // Hotbar (bottom-center)
            int hotbarStartX, hotbarY, hotbarWidth;
            GetHotbarLayout(inv, vpW, vpH, out hotbarStartX, out hotbarY, out hotbarWidth);
            int slotSize = SlotSize;
            int slotPadding = SlotPad;

            for (int i = 0; i < inv.HotbarSize; i++)
            {
                int slotX = hotbarStartX + i * (slotSize + slotPadding);
                Rectangle slotRect = new Rectangle(slotX, hotbarY, slotSize, slotSize);

                // Slot background
                Color slotBg = (i == inv.SelectedSlot) ? new Color(255, 255, 255, 180) : new Color(50, 50, 50, 180);
                sb.Draw(pixel, slotRect, slotBg);

                // Slot border
                Color borderColor = (i == inv.SelectedSlot) ? Color.Yellow : new Color(120, 120, 120, 200);
                sb.Draw(pixel, new Rectangle(slotX, hotbarY, slotSize, 2), borderColor);
                sb.Draw(pixel, new Rectangle(slotX, hotbarY + slotSize - 2, slotSize, 2), borderColor);
                sb.Draw(pixel, new Rectangle(slotX, hotbarY, 2, slotSize), borderColor);
                sb.Draw(pixel, new Rectangle(slotX + slotSize - 2, hotbarY, 2, slotSize), borderColor);

                // Draw item icon
                Item slotItem = inv.Slots[i];
                if (!slotItem.IsEmpty)
                {
                    Color itemColor = BlockProperties.GetBlockColor(slotItem.ID);
                    Rectangle iconRect = new Rectangle(slotX + 8, hotbarY + 8, slotSize - 16, slotSize - 16);
                    sb.Draw(pixel, iconRect, itemColor);

                    // Draw stack count
                    if (slotItem.StackCount > 1)
                    {
                        string countText = slotItem.StackCount.ToString();
                        int countW = PixelFont.MeasureText(countText, 1);
                        int drawX = slotX + slotSize - countW - 3;
                        int drawY = hotbarY + slotSize - PixelFont.CharH - 3;
                        PixelFont.DrawText(sb, pixel, countText, drawX, drawY, 1, Color.White, Color.Black);
                    }
                }
            }

            // --- TIME DISPLAY (top-right) ---
            {
                int hours = (int)timeOfDay;
                int minutes = (int)((timeOfDay - hours) * 60f);
                string timeText = hours.ToString("D2") + ":" + minutes.ToString("D2");
                int timeScale = 2;
                int totalW = PixelFont.MeasureText(timeText, timeScale);
                int timeDrawX = vpW - totalW - 10;
                int timeDrawY = 10;

                // Semi-transparent background
                sb.Draw(pixel, new Rectangle(timeDrawX - 4, timeDrawY - 4, totalW + 8, PixelFont.CharH * timeScale + 8), new Color(0, 0, 0, 120));
                PixelFont.DrawText(sb, pixel, timeText, timeDrawX, timeDrawY, timeScale, Color.White, Color.Black);
            }
        }

        /// <summary>
        /// Returns true if the mouse is currently over the hotbar or health bar area.
        /// </summary>
        public bool IsMouseOverHUD(MouseState mouse, Inventory inv, int vpW, int vpH)
        {
            // Check hotbar area
            int hotbarStartX, hotbarY, hotbarWidth;
            GetHotbarLayout(inv, vpW, vpH, out hotbarStartX, out hotbarY, out hotbarWidth);
            Rectangle hotbarRect = new Rectangle(hotbarStartX, hotbarY, hotbarWidth, SlotSize);
            if (hotbarRect.Contains(mouse.X, mouse.Y)) return true;

            // Check health bar area
            Rectangle healthRect = new Rectangle(6, 6, 10 * 28 + 4, 32);
            if (healthRect.Contains(mouse.X, mouse.Y)) return true;

            return false;
        }

        /// <summary>
        /// Returns the hotbar slot index if the mouse click is on a hotbar slot, -1 otherwise.
        /// </summary>
        public int GetClickedHotbarSlot(MouseState mouse, Inventory inv, int vpW, int vpH)
        {
            int hotbarStartX, hotbarY, hotbarWidth;
            GetHotbarLayout(inv, vpW, vpH, out hotbarStartX, out hotbarY, out hotbarWidth);

            for (int i = 0; i < inv.HotbarSize; i++)
            {
                int slotX = hotbarStartX + i * (SlotSize + SlotPad);
                Rectangle slotRect = new Rectangle(slotX, hotbarY, SlotSize, SlotSize);
                if (slotRect.Contains(mouse.X, mouse.Y))
                    return i;
            }

            return -1;
        }
    }
}
