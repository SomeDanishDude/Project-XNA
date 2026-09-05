using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>Small SpriteBatch drawing helpers shared by the visual systems (all based on the 1x1 white pixel texture).</summary>
    public static class DrawUtil
    {
        /// <summary>Draws a line of the given thickness from a to b using the rotated 1x1 pixel texture.</summary>
        public static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 d = b - a;
            float len = d.Length();
            if (len < 0.001f) return;
            float angle = (float)Math.Atan2(d.Y, d.X);
            sb.Draw(pixel, a, null, color, angle, new Vector2(0f, 0.5f), new Vector2(len, thickness), SpriteEffects.None, 0f);
        }

        /// <summary>Draws a filled circle of radius r centred on (cx, cy) using the 64x64 circle texture.</summary>
        public static void DrawCircle(SpriteBatch sb, Texture2D circle, float cx, float cy, float r, Color color)
        {
            int d = (int)(r * 2f);
            if (d < 1) d = 1;
            sb.Draw(circle, new Rectangle((int)(cx - r), (int)(cy - r), d, d), color);
        }

        /// <summary>Draws an axis-aligned ellipse (rx by ry radii) centred on (cx, cy) using the circle texture.</summary>
        public static void DrawEllipse(SpriteBatch sb, Texture2D circle, float cx, float cy, float rx, float ry, Color color)
        {
            int w = (int)(rx * 2f); if (w < 1) w = 1;
            int h = (int)(ry * 2f); if (h < 1) h = 1;
            sb.Draw(circle, new Rectangle((int)(cx - rx), (int)(cy - ry), w, h), color);
        }

        /// <summary>Draws a 1px rectangle outline.</summary>
        public static void DrawRectOutline(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color)
        {
            sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, 1), color);
            sb.Draw(pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), color);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, 1, r.Height), color);
            sb.Draw(pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), color);
        }
    }
}
