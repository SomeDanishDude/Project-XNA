using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Draws dropped items as outlined, bobbing, spinning, shadowed 8x8 icons with a periodic twinkle.
    /// Camera-space, after the player and before particles. Torch items carry a small glow.
    /// Cost: <= 3 tile lookups and ~5 draws per item, no allocations.
    /// </summary>
    public static class ItemEntityRenderer
    {
        /// <summary>Outlined, bobbing, spinning, shadowed item drops with a twinkle. Camera-space, after the player. No culling.</summary>
        public static void Draw(SpriteBatch sb, Texture2D pixel, Texture2D circle, List<ItemEntity> items, World world, float globalTime)
        {
            Draw(sb, pixel, circle, items, world, globalTime, Vector2.Zero, new Vector2(float.MaxValue, float.MaxValue));
        }

        /// <summary>
        /// Culling overload: camCentre = camera.Position (world px), halfView = (viewport / 2) / zoom.
        /// Items farther than halfView + 16 px from the centre on either axis are skipped before any lookups or draws.
        /// </summary>
        public static void Draw(SpriteBatch sb, Texture2D pixel, Texture2D circle, List<ItemEntity> items, World world, float globalTime,
                                Vector2 camCentre, Vector2 halfView)
        {
            if (items == null) return;
            int ts = world != null ? world.TileSize : GameConfig.Display.TileSize;
            Vector2 centreOrigin = new Vector2(0.5f, 0.5f);
            float cullX = halfView.X + 16f;
            float cullY = halfView.Y + 16f;

            for (int i = 0; i < items.Count; i++)
            {
                ItemEntity ie = items[i];
                if (Math.Abs(ie.Position.X - camCentre.X) > cullX || Math.Abs(ie.Position.Y - camCentre.Y) > cullY) continue;
                float phase = ie.Phase;
                bool resting = ie.Velocity.Y == 0f && Math.Abs(ie.Velocity.X) < 0.05f;

                Color c = BlockProperties.GetBlockColor(ie.ItemID);
                Color dark = new Color((byte)(c.R * 0.55f), (byte)(c.G * 0.55f), (byte)(c.B * 0.55f));

                // --- BOB (resting only: a 3 px hover, ~2 s period, desynced per item) ---
                int bob = resting ? (int)Math.Round(Math.Sin(globalTime * GameConfig.Feel.ItemBobRate + phase) * GameConfig.Feel.ItemBobPx) : 0;

                int ix = (int)ie.Position.X;
                int iy = (int)ie.Position.Y;
                Vector2 centre = new Vector2(ie.Position.X, ie.Position.Y + bob);

                // --- SHADOW (scan a few rows down for the floor) ---
                if (world != null && circle != null)
                {
                    int col = (int)Math.Floor(ie.Position.X / ts);
                    int r0 = (int)Math.Floor((ie.Position.Y + 4f) / ts);
                    for (int row = r0; row < r0 + GameConfig.Feel.ItemShadowScanRows; row++)
                    {
                        if (!world.IsTileSolidAt(col, row)) continue;
                        int groundY = row * ts;
                        float h = groundY - (ie.Position.Y + 4f);
                        if (h < 0f) h = 0f;
                        float a = GameConfig.Feel.ItemShadowAlpha * (1f - h / 48f);
                        if (a > 0.02f)
                            sb.Draw(circle, new Rectangle(ix - 3, groundY - 1, 6, 2), Color.Black * a);
                        break;
                    }
                }

                // --- TORCH GLOW (behind the icon) ---
                bool torch = ie.ItemID == BlockID.Torch;
                if (torch && circle != null)
                    sb.Draw(circle, new Rectangle(ix - 8, iy - 8 + bob, 16, 16), new Color(255, 200, 80) * 0.15f);

                // --- BODY: dark outline 8x8, colour 6x6, rotated by Spin (a 1x1 texture scaled+rotated is still a rect) ---
                sb.Draw(pixel, centre, null, dark, ie.Spin, centreOrigin, new Vector2(8f, 8f), SpriteEffects.None, 0f);
                sb.Draw(pixel, centre, null, c, ie.Spin, centreOrigin, new Vector2(6f, 6f), SpriteEffects.None, 0f);
                // Highlight: 2x1 at the inner top-left corner, rotating with the body (origin in texture px, pre-scale).
                sb.Draw(pixel, centre, null, Color.White * 0.45f, ie.Spin, new Vector2(1.5f, 3f), new Vector2(2f, 1f), SpriteEffects.None, 0f);

                if (torch)
                    sb.Draw(pixel, centre, null, new Color(255, 230, 120), ie.Spin, new Vector2(0.5f, 1.5f), new Vector2(2f, 2f), SpriteEffects.None, 0f);

                // --- TWINKLE: a small plus sign that comes and goes ("shiny, pick me up") ---
                if (((int)((globalTime + phase) * 2f) % 4) == 0)
                {
                    float ta = 0.5f + 0.5f * (float)Math.Sin(globalTime * 8f + phase);
                    Color tw = Color.White * ta;
                    int ph = (int)(phase * 40f);   // 0..251, stable per item
                    int tx = ix - 5 + ((ph * 5) & 7);
                    int ty = iy - 5 + bob + ((ph * 3) & 7);
                    sb.Draw(pixel, new Rectangle(tx - 1, ty, 3, 1), tw);
                    sb.Draw(pixel, new Rectangle(tx, ty - 1, 1, 3), tw);
                }
            }
        }
    }
}
