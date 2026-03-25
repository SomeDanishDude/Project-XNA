using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public class PlayerRenderer
    {
        public Color SkinColor, HairColor, ShirtColor, PantsColor, ShoeColor, EyeColor;
        public float WalkAnimTimer = 0f;
        public float IdleAnimTimer = 0f;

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

        public void UpdateAnimation(float dt, float speed, bool grounded)
        {
            if (speed > 0.1f)
                WalkAnimTimer += dt * speed * 5f;
            else
                WalkAnimTimer = 0f;
            IdleAnimTimer += dt * 0.8f;
        }

        public void Draw(SpriteBatch sb, Texture2D pixel, Player player)
        {
            int px = player.Bounds.X;
            int py = player.Bounds.Y;

            float speed = Math.Abs(player.Velocity.X);
            bool walking = speed > 0.1f;
            float limbSwing = walking ? (float)Math.Sin(WalkAnimTimer) : 0f;
            int bodyBob = 0;

            // Leg offsets (walk cycle or jump/fall pose)
            int leftLegOff = 0, rightLegOff = 0;
            if (!player.IsGrounded && Math.Abs(player.Velocity.Y) > 1f)
            {
                if (player.Velocity.Y < -1f) { leftLegOff = -1; rightLegOff = -1; }
                else if (player.Velocity.Y > 1f) { leftLegOff = 1; rightLegOff = -1; }
            }
            else if (walking)
            {
                leftLegOff = (int)(limbSwing * 2);
                rightLegOff = (int)(-limbSwing * 2);
            }

            // Arm offsets (swing opposite to legs)
            int leftArmOff = walking ? (int)(-limbSwing * 1.5f) : 0;
            int rightArmOff = walking ? (int)(limbSwing * 1.5f) : 0;

            // Hair
            sb.Draw(pixel, new Rectangle(px + 1, py + bodyBob, 10, 3), HairColor);
            // Head
            sb.Draw(pixel, new Rectangle(px + 2, py + 3 + bodyBob, 8, 6), SkinColor);
            // Eyes
            int eyeX = player.FacingRight ? px + 7 : px + 3;
            sb.Draw(pixel, new Rectangle(eyeX, py + 5 + bodyBob, 2, 2), EyeColor);
            // Body (shirt)
            sb.Draw(pixel, new Rectangle(px + 2, py + 9 + bodyBob, 8, 7), ShirtColor);
            // Left arm
            sb.Draw(pixel, new Rectangle(px, py + 9 + bodyBob + leftArmOff, 2, 7), SkinColor);
            // Right arm
            sb.Draw(pixel, new Rectangle(px + 10, py + 9 + bodyBob + rightArmOff, 2, 7), SkinColor);
            // Left leg
            sb.Draw(pixel, new Rectangle(px + 2, py + 16 + bodyBob + leftLegOff, 4, 4), PantsColor);
            // Right leg
            sb.Draw(pixel, new Rectangle(px + 6, py + 16 + bodyBob + rightLegOff, 4, 4), PantsColor);
            // Left shoe
            sb.Draw(pixel, new Rectangle(px + 2, py + 20 + bodyBob + leftLegOff, 4, 4), ShoeColor);
            // Right shoe
            sb.Draw(pixel, new Rectangle(px + 6, py + 20 + bodyBob + rightLegOff, 4, 4), ShoeColor);
        }
    }
}
