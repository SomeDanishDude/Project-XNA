using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Draws the 12x24 procedural player. Body life (breath, blink, bob, lean, stretch, flail, squash,
    /// hair in the wind, eyes on the cursor, mining arm swing) is expressed as a handful of integer pixel
    /// offsets applied to the same rects, so the pixel art stays crisp.
    ///
    /// Reference layout: hair (px+1,py+0,10x3), head (px+2,py+3,8x6), eye 2x2 at (px+7 | px+3, py+5),
    /// shirt (px+2,py+9,8x7), arms (px+0 | px+10, py+9, 2x7), legs (px+2 | px+6, py+16, 4x4), shoes (py+20).
    /// </summary>
    public class PlayerRenderer
    {
        public Color SkinColor, HairColor, ShirtColor, PantsColor, ShoeColor, EyeColor;
        public float WalkAnimTimer = 0f;
        public float IdleAnimTimer = 0f;

        // --- APPEARANCE ---

        public void InitAppearance(int worldSeed)
        {
            Random rng = new Random(worldSeed + 777);
            SkinColor = new Color(rng.Next(180, 240), rng.Next(140, 200), rng.Next(100, 160));
            HairColor = new Color(rng.Next(40, 200), rng.Next(20, 150), rng.Next(10, 100));
            ShirtColor = new Color(rng.Next(50, 255), rng.Next(50, 255), rng.Next(50, 255));
            PantsColor = new Color(rng.Next(30, 150), rng.Next(30, 150), rng.Next(80, 200));
            ShoeColor = new Color(rng.Next(50, 130), rng.Next(30, 80), rng.Next(10, 50));
            EyeColor = new Color(rng.Next(50, 200), rng.Next(50, 200), rng.Next(150, 255));
        }

        public void RandomizeColors()
        {
            Random rng = new Random();
            SkinColor = new Color(rng.Next(180, 240), rng.Next(140, 200), rng.Next(100, 160));
            HairColor = new Color(rng.Next(40, 200), rng.Next(20, 150), rng.Next(10, 100));
            ShirtColor = new Color(rng.Next(50, 255), rng.Next(50, 255), rng.Next(50, 255));
            PantsColor = new Color(rng.Next(30, 150), rng.Next(30, 150), rng.Next(80, 200));
            ShoeColor = new Color(rng.Next(50, 130), rng.Next(30, 80), rng.Next(10, 50));
        }

        // --- ANIMATION CLOCKS ---

        public void UpdateAnimation(float dt, float speed, bool grounded)
        {
            if (speed > 0.1f)
                WalkAnimTimer += dt * speed * 5f;
            else
                WalkAnimTimer = 0f;
            IdleAnimTimer += dt * 0.8f;
        }

        // --- DRAW ---

        /// <summary>Compatibility overload: no feel layer, no wind, no time (plain walk cycle).</summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, Player player)
        {
            Draw(sb, pixel, player, null, 0f, 0f);
        }

        /// <summary>
        /// Full body-life draw. feel may be null (falls back to the plain walk cycle).
        /// Draw inside the camera-space batch, after DrawShadow.
        /// </summary>
        public void Draw(SpriteBatch sb, Texture2D pixel, Player player, PlayerFeel feel, float windSpeed, float globalTime)
        {
            int px = player.Bounds.X;
            int py = player.Bounds.Y;
            float vx = player.Velocity.X;
            float vy = player.Velocity.Y;
            float speed = Math.Abs(vx);
            bool walking = speed > 0.1f;
            // Player.IsGrounded flickers while standing; PlayerFeel probes the floor and exposes a stable flag.
            bool grounded = feel != null ? feel.Grounded : player.IsGrounded;
            bool facingRight = player.FacingRight;
            int facingSign = facingRight ? 1 : -1;
            float limbSwing = walking ? (float)Math.Sin(WalkAnimTimer) : 0f;

            // --- POSE OFFSETS (all integer px) ---
            int uy = 0;              // upper body (hair/head/eye/shirt/arms) vertical offset
            int hx = 0, hy = 0;      // extra head offset
            int eyeDy = 0;           // eye row offset inside the head (-1..+1)
            int shirtTop = py + 9, shirtH = 7;
            int armY = py + 9, armH = 7;
            int armSpread = 0;       // arms pushed outward (landing squash)
            int leftArmJit = 0, rightArmJit = 0;
            bool squashing = feel != null && feel.SquashTimer > 0f;
            bool aiming = feel != null && feel.AimActive;

            if (squashing)
            {
                // Landing squash: head and torso compress onto planted feet, arms splay out.
                int sq = feel.SquashPx;
                hy = sq;
                shirtTop = py + 9 + sq; shirtH = 7 - sq;
                armY = py + 9 + sq; armH = 7 - sq;
                armSpread = 1;
            }
            else if (!grounded && vy < -1.5f)
            {
                // Jump stretch: torso pulls up one pixel, arms follow.
                hy = -1;
                shirtTop = py + 8; shirtH = 8;
                armY = py + 8;
            }
            else if (!grounded && vy > 2f)
            {
                // Fall flail: arms raised and jittering, eyes on the ground below.
                armY = py + 7; armH = 7;
                int j = Math.Sin(globalTime * 20f) > 0 ? -1 : 0;
                leftArmJit = j;
                rightArmJit = j == 0 ? -1 : 0;
                eyeDy = 1;
            }
            else if (grounded && walking)
            {
                // Walk bob (two bounces per stride, on the leg extremes) and a lean into the run.
                uy = Math.Abs(limbSwing) > 0.75f ? -1 : 0;
                if (speed > 1.0f) hx = facingSign;
            }
            else if (grounded && feel != null)
            {
                // Idle breath: torso rises ~40% of a 3.1 s cycle.
                float breath = (float)Math.Sin(feel.IdleSeconds * GameConfig.Feel.BreathRate);
                uy = breath > 0.25f ? -1 : 0;
            }

            if (uy != 0)
            {
                // Torso stretches to keep meeting the legs; arms ride with it.
                shirtTop = py + 9 + uy; shirtH = 7 - uy;
                armY += uy;
            }

            // Eyes track the cursor while idle; head/eyes lock onto the target while mining.
            if (feel != null)
            {
                if (aiming)
                {
                    if (feel.AimDir.Y > 0.4f) eyeDy = 1; else if (feel.AimDir.Y < -0.4f) eyeDy = -1;
                    int aimSign = feel.AimDir.X >= 0f ? 1 : -1;
                    hx = aimSign;
                    if (feel.SwingT < 0.15f) hx -= aimSign;   // 1 px torso recoil right after impact
                }
                else if (grounded && !walking && !squashing && feel.HasMouse)
                {
                    float dy = feel.MouseWorld.Y - player.Bounds.Center.Y;
                    if (dy > GameConfig.Feel.EyeTrackDeadzonePx) eyeDy = 1;
                    else if (dy < -GameConfig.Feel.EyeTrackDeadzonePx) eyeDy = -1;
                }
            }

            // Walk-cycle limb offsets (unchanged base animation).
            int leftLegOff = 0, rightLegOff = 0;
            if (!grounded && Math.Abs(vy) > 1f)
            {
                if (vy < -1f) { leftLegOff = -1; rightLegOff = -1; }
                else if (vy > 1f) { leftLegOff = 1; rightLegOff = -1; }
            }
            else if (walking)
            {
                leftLegOff = (int)(limbSwing * 2);
                rightLegOff = (int)(-limbSwing * 2);
            }
            int leftArmOff = walking ? (int)(-limbSwing * 1.5f) : 0;
            int rightArmOff = walking ? (int)(limbSwing * 1.5f) : 0;

            Color shirt = ShirtColor;
            if (feel != null && feel.PickupFlash > 0f) shirt = Color.Lerp(ShirtColor, Color.White, 0.4f);

            int headX = px + hx;
            int headY = py + uy + hy;

            // --- HAIR + TUFT ---
            sb.Draw(pixel, new Rectangle(headX + 1, headY, 10, 3), HairColor);
            if (speed > GameConfig.Feel.HairRunSpeed)
            {
                // Running: a tuft trails behind, flickering with the stride.
                if (Math.Sin(WalkAnimTimer * 2f) > 0)
                    sb.Draw(pixel, new Rectangle(facingRight ? headX - 1 : headX + 11, headY + 1, 2, 1), HairColor);
            }
            else if (Math.Abs(windSpeed) > GameConfig.Feel.HairWindMin && Math.Sin(globalTime * 9f + 1.3f) > -0.2f)
            {
                sb.Draw(pixel, new Rectangle(windSpeed > 0f ? headX + 11 : headX - 1, headY + 1, 2, 1), HairColor);
            }

            // --- HEAD + EYE ---
            sb.Draw(pixel, new Rectangle(headX + 2, headY + 3, 8, 6), SkinColor);
            int eyeX = facingRight ? headX + 7 : headX + 3;
            if (feel != null && feel.Blinking)
                sb.Draw(pixel, new Rectangle(eyeX, headY + 6, 2, 1), EyeColor);   // closed lid: bottom row only
            else
                sb.Draw(pixel, new Rectangle(eyeX, headY + 5 + eyeDy, 2, 2), EyeColor);

            // --- TORSO ---
            sb.Draw(pixel, new Rectangle(px + 2, shirtTop, 8, shirtH), shirt);

            // --- ARMS ---
            bool leftArmAims = aiming && !facingRight;
            bool rightArmAims = aiming && facingRight;
            if (!leftArmAims)
                sb.Draw(pixel, new Rectangle(px - armSpread, armY + leftArmOff + leftArmJit, 2, armH), SkinColor);
            if (!rightArmAims)
                sb.Draw(pixel, new Rectangle(px + 10 + armSpread, armY + rightArmOff + rightArmJit, 2, armH), SkinColor);
            if (aiming)
                DrawAimingArm(sb, pixel, feel, facingRight, px, armY + 1);

            // --- LEGS + SHOES (never move except the swing: the feet stay planted) ---
            sb.Draw(pixel, new Rectangle(px + 2, py + 16 + leftLegOff, 4, 4), PantsColor);
            sb.Draw(pixel, new Rectangle(px + 6, py + 16 + rightLegOff, 4, 4), PantsColor);
            sb.Draw(pixel, new Rectangle(px + 2, py + 20 + leftLegOff, 4, 4), ShoeColor);
            sb.Draw(pixel, new Rectangle(px + 6, py + 20 + rightLegOff, 4, 4), ShoeColor);
        }

        /// <summary>
        /// Mining arm: a 2x8 rect hinged at the shoulder, pointed at the cursor, that winds up over the first
        /// 60% of the cooldown and strikes through the aim line in the last 40% (landing exactly when the next hit fires).
        /// </summary>
        private void DrawAimingArm(SpriteBatch sb, Texture2D pixel, PlayerFeel feel, bool facingRight, int px, int shoulderY)
        {
            Vector2 shoulder = new Vector2(facingRight ? px + 11 : px + 1, shoulderY);
            float aimAngle = (float)Math.Atan2(feel.AimDir.Y, feel.AimDir.X);

            float t = MathHelper.Clamp(feel.SwingT, 0f, 1f);
            float off;
            if (t < 0.6f) off = MathHelper.Lerp(0.45f, -1.15f, t / 0.6f);            // recoil + wind-up
            else { float e = (t - 0.6f) / 0.4f; off = MathHelper.Lerp(-1.15f, 0.45f, e * e); }   // strike (ease-in)

            // Local arm points down (+Y); rot = aimAngle - PiOver2 makes it point along the aim.
            float rot = aimAngle - MathHelper.PiOver2 + off * (facingRight ? 1f : -1f);
            sb.Draw(pixel, shoulder, null, SkinColor, rot, new Vector2(0.5f, 0f), new Vector2(2f, 8f), SpriteEffects.None, 0f);

            // Fist at the tip.
            Vector2 tip = shoulder + new Vector2((float)Math.Cos(rot + MathHelper.PiOver2), (float)Math.Sin(rot + MathHelper.PiOver2)) * 8f;
            sb.Draw(pixel, new Rectangle((int)Math.Round(tip.X) - 1, (int)Math.Round(tip.Y) - 1, 3, 3), SkinColor);
        }

        /// <summary>
        /// Ground ellipse under the player: shrinks and fades as he rises (sells jump height), leans away from the sun.
        /// Draw inside the camera-space batch, before the player.
        /// </summary>
        public void DrawShadow(SpriteBatch sb, Texture2D circle, Player player, World world, float timeOfDay)
        {
            if (circle == null || world == null) return;
            Rectangle b = player.Bounds;
            int ts = world.TileSize;
            int col = b.Center.X / ts;
            int r0 = b.Bottom / ts;

            int groundY = -1;
            for (int row = r0; row < r0 + 4; row++)
            {
                if (world.IsTileSolidAt(col, row)) { groundY = row * ts; break; }
            }
            if (groundY < 0) return;

            float h = groundY - b.Bottom;
            if (h < 0f) h = 0f;
            int w = Math.Max(4, 12 - (int)(h / 16f * 4f));
            // Fades to nothing at the 4-row scan limit so it never pops off; still visible at a normal jump apex (50 px).
            float alpha = 0.30f * (1f - h / 64f);
            if (alpha <= 0.02f) return;

            int sunOff = 0;
            if (timeOfDay >= GameConfig.DayNight.DayStart && timeOfDay < GameConfig.DayNight.DayEnd)
                sunOff = (int)MathHelper.Clamp((12f - timeOfDay) / 6f * 3f, -3f, 3f);

            sb.Draw(circle, new Rectangle(b.Center.X - w / 2 + sunOff, groundY - 1, w, 3), Color.Black * alpha);
        }
    }
}
