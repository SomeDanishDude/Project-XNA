using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Rect compositions for every creature, drawn with the 1x1 pixel texture (glow discs use the
    /// circle texture). Sprites are authored facing right at integer offsets and mirrored via R() when
    /// a creature faces left. brightness is the tile light (0..1), alpha the creature's fade.
    /// Sizes are deliberately tiny (5-10 px) so they read at zoom 2 without dominating the tiles.
    /// </summary>
    public static class CreatureRenderer
    {
        // --- PALETTES ---
        public const int ButterflyPaletteCount = 5;
        private static readonly Color[] butterflyWing = new Color[]
        {
            new Color(240, 240, 240),   // white
            new Color(250, 220, 80),    // yellow
            new Color(240, 140, 40),    // monarch orange
            new Color(150, 190, 255),   // pale blue
            new Color(250, 160, 200)    // pink
        };
        private static readonly Color butterflyBody = new Color(40, 30, 30);

        private static readonly Color fireflyCore = new Color(255, 240, 140);
        private static readonly Color fireflyDark = new Color(70, 70, 50);
        private static readonly Color fireflyGlowInner = new Color(200, 255, 120);
        private static readonly Color fireflyGlowOuter = new Color(150, 255, 80);

        public const int BirdPaletteCount = 4;
        private static readonly Color[] birdBody = new Color[] { new Color(130, 95, 60), new Color(70, 110, 200), new Color(200, 50, 50), new Color(35, 35, 40) };
        private static readonly Color[] birdChest = new Color[] { new Color(200, 180, 150), new Color(230, 150, 90), new Color(220, 80, 80), new Color(35, 35, 40) };
        private static readonly Color[] birdWing = new Color[] { new Color(90, 65, 40), new Color(50, 80, 160), new Color(150, 30, 30), new Color(20, 20, 25) };
        private static readonly Color[] birdBeak = new Color[] { new Color(240, 180, 60), new Color(240, 180, 60), new Color(240, 180, 60), new Color(250, 200, 40) };
        private static readonly Color eyeDark = new Color(20, 20, 20);

        private static readonly Color hopperBody = new Color(90, 170, 50);
        private static readonly Color hopperHead = new Color(70, 140, 40);
        private static readonly Color hopperLeg = new Color(60, 120, 40);

        private static readonly Color wormHead = new Color(170, 100, 100);
        private static readonly Color wormBody = new Color(210, 140, 140);

        private static readonly Color[] rabbitFur = new Color[] { new Color(150, 120, 90), new Color(160, 160, 165), new Color(235, 235, 230) };
        private static readonly Color[] rabbitFurDark = new Color[] { new Color(110, 85, 60), new Color(110, 110, 115), new Color(190, 190, 185) };
        private static readonly Color rabbitEarInner = new Color(230, 150, 160);
        private static readonly Color rabbitTail = new Color(245, 245, 240);

        private static readonly Color batBody = new Color(40, 35, 45);
        private static readonly Color batWing = new Color(58, 52, 64);
        private static readonly Color batEye = new Color(220, 40, 40);

        public static readonly Color SkyBirdColor = new Color(25, 25, 30);
        private static readonly int[] wingCycle = new int[] { -1, 0, 1, 0 };

        // --- HELPERS ---

        /// <summary>Multiplies rgb by brightness (clamped 0..1) and premultiplies alpha.</summary>
        public static Color Tint(Color c, float brightness, float alpha)
        {
            if (brightness > 1f) brightness = 1f;
            else if (brightness < 0f) brightness = 0f;
            return new Color((byte)(c.R * brightness), (byte)(c.G * brightness), (byte)(c.B * brightness)) * alpha;
        }

        /// <summary>One rect of a composition; mirrors the x offset inside a spriteW-wide box when facing left.</summary>
        private static void R(SpriteBatch sb, Texture2D pixel, int bx, int by, int ox, int oy, int w, int h,
            bool facingRight, int spriteW, Color color)
        {
            if (!facingRight) ox = spriteW - ox - w;
            sb.Draw(pixel, new Rectangle(bx + ox, by + oy, w, h), color);
        }

        private static int Floor(float v)
        {
            return (int)Math.Floor(v);
        }

        // =========================================================
        //  BUTTERFLY (5x3, symmetric)
        // =========================================================

        public static void DrawButterfly(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            int bx = Floor(c.Position.X);
            int by = Floor(c.Position.Y);
            Color wing = Tint(butterflyWing[c.Variant], brightness, alpha);
            Color spot = Tint(butterflyWing[c.Variant], brightness * 0.6f, alpha);
            Color body = Tint(butterflyBody, brightness, alpha);

            if (c.AnimFrame == 0)
            {
                // Open
                sb.Draw(pixel, new Rectangle(bx, by, 2, 2), wing);
                sb.Draw(pixel, new Rectangle(bx + 3, by, 2, 2), wing);
                sb.Draw(pixel, new Rectangle(bx, by, 1, 1), spot);
                sb.Draw(pixel, new Rectangle(bx + 4, by, 1, 1), spot);
            }
            else
            {
                // Closed
                sb.Draw(pixel, new Rectangle(bx + 1, by, 1, 2), wing);
                sb.Draw(pixel, new Rectangle(bx + 3, by, 1, 2), wing);
            }
            sb.Draw(pixel, new Rectangle(bx + 2, by, 1, 3), body);
        }

        // =========================================================
        //  FIREFLY (core 2x2 at full brightness; glow drawn additively)
        // =========================================================

        public static void DrawFirefly(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            int cx = Floor(c.Position.X);
            int cy = Floor(c.Position.Y);
            if (c.BlinkIntensity >= 0.05f)
                sb.Draw(pixel, new Rectangle(cx - 1, cy - 1, 2, 2), fireflyCore * (c.BlinkIntensity * alpha));
            else
                sb.Draw(pixel, new Rectangle(cx, cy, 1, 1), Tint(fireflyDark, brightness, alpha));
        }

        /// <summary>Two concentric hard-edged discs; additive blending turns them into a soft glow.</summary>
        public static void DrawFireflyGlow(SpriteBatch sb, Texture2D circle, Creature c, float alpha)
        {
            int cx = Floor(c.Position.X);
            int cy = Floor(c.Position.Y);
            float k = c.BlinkIntensity * alpha;
            sb.Draw(circle, new Rectangle(cx - 5, cy - 5, 10, 10), fireflyGlowInner * (0.35f * k));
            sb.Draw(circle, new Rectangle(cx - 9, cy - 9, 18, 18), fireflyGlowOuter * (0.12f * k));
        }

        // =========================================================
        //  BIRD (10x5 body space)
        // =========================================================

        public static void DrawBird(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            const int W = 10;
            bool right = c.FacingRight;
            bool perched = c.State == CreatureSystem.BirdPerched;
            int bx = Floor(c.Position.X);
            int by = Floor(c.Position.Y);
            if (perched && c.AnimTimer > 0f) by -= 2;                                         // hop
            int peck = (perched && c.OnGround && c.Counter > 0 && c.IdleTimer < 0.15f) ? 1 : 0;  // head bob

            Color body = Tint(birdBody[c.Variant], brightness, alpha);
            Color chest = Tint(birdChest[c.Variant], brightness, alpha);
            Color wing = Tint(birdWing[c.Variant], brightness, alpha);
            Color beak = Tint(birdBeak[c.Variant], brightness < 0.4f ? 0.4f : brightness, alpha);
            Color eye = Tint(eyeDark, brightness, alpha);

            R(sb, pixel, bx, by, -1, 1, 2, 1, right, W, wing);          // tail
            R(sb, pixel, bx, by, 1, 1, 5, 3, right, W, body);           // body
            R(sb, pixel, bx, by, 2, 2, 3, 2, right, W, chest);          // chest
            R(sb, pixel, bx, by, 5, peck, 3, 3, right, W, body);        // head
            R(sb, pixel, bx, by, 8, 1 + peck, 2, 1, right, W, beak);    // beak
            R(sb, pixel, bx, by, 6, 1 + peck, 1, 1, right, W, eye);     // eye

            // Wing
            if (perched)
            {
                R(sb, pixel, bx, by, 2, 0, 3, 2, right, W, wing);
                return;
            }
            bool glide = c.State == CreatureSystem.BirdFlying && (c.AnimTimer % 1.0f) >= 0.6f;
            if (glide)
            {
                R(sb, pixel, bx, by, 0, 1, 7, 1, right, W, wing);
                return;
            }
            switch ((int)(c.AnimTimer * 8f) % 4)
            {
                case 0: R(sb, pixel, bx, by, 2, -2, 3, 2, right, W, wing); break;   // up
                case 2: R(sb, pixel, bx, by, 2, 2, 3, 2, right, W, wing); break;    // down
                default: R(sb, pixel, bx, by, 1, 0, 4, 1, right, W, wing); break;   // mid
            }
        }

        // =========================================================
        //  GRASSHOPPER (6 px wide, legs trail 1 px behind in the air)
        // =========================================================

        public static void DrawGrasshopper(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            const int W = 6;
            bool right = c.FacingRight;
            int bx = Floor(c.Position.X);
            int by = Floor(c.Position.Y);
            Color body = Tint(hopperBody, brightness, alpha);
            Color head = Tint(hopperHead, brightness, alpha);
            Color leg = Tint(hopperLeg, brightness, alpha);

            R(sb, pixel, bx, by, 1, 1, 3, 2, right, W, body);
            R(sb, pixel, bx, by, 4, 1, 1, 1, right, W, head);
            R(sb, pixel, bx, by, 5, 0, 1, 1, right, W, leg);            // antenna
            if (c.Grounded)
                R(sb, pixel, bx, by, 0, 0, 1, 2, right, W, leg);        // folded hind leg
            else
            {
                R(sb, pixel, bx, by, 0, 2, 1, 1, right, W, leg);        // extended legs
                R(sb, pixel, bx, by, -1, 3, 1, 1, right, W, leg);
            }
        }

        // =========================================================
        //  WORM (three 2x2 segments, wriggling)
        // =========================================================

        public static void DrawWorm(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            int hx = Floor(c.Position.X);
            int hy = Floor(c.Position.Y);
            Color head = Tint(wormHead, brightness, alpha);
            Color body = Tint(wormBody, brightness, alpha);
            float t = c.Age * 10f;
            int segments = c.Counter;

            if (segments >= 1) sb.Draw(pixel, new Rectangle(hx, hy, 2, 2), head);
            if (segments >= 2) sb.Draw(pixel, new Rectangle(hx - 2 * c.Dir, hy + (int)Math.Round(Math.Sin(t)), 2, 2), body);
            if (segments >= 3) sb.Draw(pixel, new Rectangle(hx - 4 * c.Dir, hy + (int)Math.Round(Math.Sin(t + 1.5f)), 2, 2), body);
        }

        // =========================================================
        //  RABBIT (10x8 body box, ears extend above)
        // =========================================================

        public static void DrawRabbit(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            const int W = 10;
            bool right = c.FacingRight;
            int bx = Floor(c.Position.X);
            int by = Floor(c.Position.Y);
            bool moving = c.State == CreatureSystem.RabbitHop || c.State == CreatureSystem.RabbitFlee || c.State == CreatureSystem.RabbitLeave;
            bool earsBack = moving && !c.Grounded;
            int nibble = (c.State == CreatureSystem.RabbitIdle && c.AnimTimer > 0f) ? 1 : 0;
            int twitch = c.AnimTimer2 > 0f ? (((int)(c.Age * 20f) & 1) == 0 ? 1 : -1) : 0;

            Color fur = Tint(rabbitFur[c.Variant], brightness, alpha);
            Color furDark = Tint(rabbitFurDark[c.Variant], brightness, alpha);
            Color inner = Tint(rabbitEarInner, brightness, alpha);
            Color tail = Tint(rabbitTail, brightness, alpha);
            Color eye = Tint(eyeDark, brightness, alpha);

            R(sb, pixel, bx, by, -1, 3, 2, 2, right, W, tail);          // tail
            R(sb, pixel, bx, by, 0, 2, 8, 5, right, W, fur);            // body
            R(sb, pixel, bx, by, 6, nibble, 4, 4, right, W, fur);       // head
            if (earsBack)
                R(sb, pixel, bx, by, 5, -2, 3, 2, right, W, fur);       // ears laid back
            else
            {
                R(sb, pixel, bx, by, 7 + twitch, -3, 2, 4, right, W, fur);
                R(sb, pixel, bx, by, 8 + twitch, -2, 1, 2, right, W, inner);
            }
            R(sb, pixel, bx, by, 8, 1 + nibble, 1, 1, right, W, eye);   // eye
            if (c.Grounded)
            {
                R(sb, pixel, bx, by, 1, 7, 3, 1, right, W, furDark);    // back feet
                R(sb, pixel, bx, by, 5, 7, 3, 1, right, W, furDark);    // front feet
            }
            else
            {
                R(sb, pixel, bx, by, 0, 6, 3, 1, right, W, furDark);    // tucked
                R(sb, pixel, bx, by, 6, 6, 3, 1, right, W, furDark);
            }
        }

        // =========================================================
        //  BAT (Position = body centre; eyes untinted so they show in the dark)
        // =========================================================

        public static void DrawBat(SpriteBatch sb, Texture2D pixel, Creature c, float brightness, float alpha)
        {
            Color body = Tint(batBody, brightness, alpha);
            Color wing = Tint(batWing, brightness, alpha);
            Color eye = batEye * alpha;

            if (c.State == CreatureSystem.BatHanging)
            {
                // 7x4, hanging: body top flush with the ceiling
                int ox = Floor(c.Position.X) - 3;
                int oy = Floor(c.Position.Y) - 2;
                sb.Draw(pixel, new Rectangle(ox + 2, oy, 3, 4), body);
                sb.Draw(pixel, new Rectangle(ox + 1, oy, 1, 4), wing);
                sb.Draw(pixel, new Rectangle(ox + 5, oy, 1, 4), wing);
                sb.Draw(pixel, new Rectangle(ox + 2, oy + 3, 1, 1), eye);
                sb.Draw(pixel, new Rectangle(ox + 4, oy + 3, 1, 1), eye);
                return;
            }

            // 9x5, flying: wings at 10 Hz over 3 frames (up, mid, down, mid)
            int fx = Floor(c.Position.X) - 4;
            int fy = Floor(c.Position.Y) - 3;
            sb.Draw(pixel, new Rectangle(fx + 3, fy + 2, 3, 3), body);
            switch ((int)(c.AnimTimer * 10f) % 4)
            {
                case 0:
                    sb.Draw(pixel, new Rectangle(fx, fy, 3, 2), wing);
                    sb.Draw(pixel, new Rectangle(fx + 6, fy, 3, 2), wing);
                    break;
                case 2:
                    sb.Draw(pixel, new Rectangle(fx, fy + 3, 3, 2), wing);
                    sb.Draw(pixel, new Rectangle(fx + 6, fy + 3, 3, 2), wing);
                    break;
                default:
                    sb.Draw(pixel, new Rectangle(fx, fy + 2, 3, 1), wing);
                    sb.Draw(pixel, new Rectangle(fx + 6, fy + 2, 3, 1), wing);
                    break;
            }
            sb.Draw(pixel, new Rectangle(fx + 3, fy + 3, 1, 1), eye);
            sb.Draw(pixel, new Rectangle(fx + 5, fy + 3, 1, 1), eye);
        }

        // =========================================================
        //  DISTANT SKY FLOCK (screen space V of flapping 'M' silhouettes)
        // =========================================================

        public static void DrawSkyFlock(SpriteBatch sb, Texture2D pixel, float x, float y, int dir, int count,
            float[] phase, float time, int vpW, Color color)
        {
            int half = count / 2;
            for (int k = 0; k <= half; k++)
            {
                int bx = (int)(x - dir * k * 8);
                if (bx < -4 || bx > vpW + 4) continue;
                if (k == 0)
                    DrawSkyBird(sb, pixel, bx, (int)y, phase[0], time, color);
                else
                {
                    DrawSkyBird(sb, pixel, bx, (int)y + k * 4, phase[2 * k - 1], time, color);
                    DrawSkyBird(sb, pixel, bx, (int)y - k * 4, phase[2 * k], time, color);
                }
            }
        }

        private static void DrawSkyBird(SpriteBatch sb, Texture2D pixel, int bx, int by, float phase, float time, Color color)
        {
            int wy = wingCycle[((int)(time * 6f + phase)) & 3];
            sb.Draw(pixel, new Rectangle(bx, by, 1, 1), color);
            sb.Draw(pixel, new Rectangle(bx - 2, by + wy, 2, 1), color);
            sb.Draw(pixel, new Rectangle(bx + 1, by + wy, 2, 1), color);
        }
    }
}
