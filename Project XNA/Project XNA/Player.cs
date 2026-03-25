using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Project_XNA
{
    public class Player
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Rectangle Bounds;
        public bool IsGrounded = false;
        public bool FacingRight = true;

        public float MaxMoveSpeed = 2f;
        public float JumpForce = -5f;
        public float Gravity = 0.25f;
        public float AccelRate = 8f;
        public float DecelRate = 12f;

        public int Health = 200;
        public int MaxHealth = 200;

        public Player()
        {
            Bounds = new Rectangle(0, 0, 12, 24);
        }

        public void Spawn(int tileX, int tileY, int tileSize)
        {
            Position = new Vector2(tileX * tileSize, (tileY - 4) * tileSize);
            Bounds.X = (int)Position.X;
            Bounds.Y = (int)Position.Y;
            Health = MaxHealth;
        }

        public void Update(KeyboardState keyboard, float dt, World world)
        {
            // --- HORIZONTAL MOVEMENT (with acceleration) ---
            float targetVelX = 0f;
            if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A))
                targetVelX -= MaxMoveSpeed;
            if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D))
                targetVelX += MaxMoveSpeed;

            if (targetVelX != 0)
                Velocity.X = MathHelper.Lerp(Velocity.X, targetVelX, AccelRate * dt);
            else
            {
                Velocity.X = MathHelper.Lerp(Velocity.X, 0, DecelRate * dt);
                if (Math.Abs(Velocity.X) < 0.05f) Velocity.X = 0;
            }

            // Update facing direction
            if (Velocity.X > 0.1f) FacingRight = true;
            else if (Velocity.X < -0.1f) FacingRight = false;

            // Apply horizontal velocity
            Position.X += Velocity.X;
            Bounds.X = (int)Position.X;

            // Check Horizontal Collisions
            if (world.CheckCollision(Bounds))
            {
                if (Velocity.X > 0)
                {
                    int rightTile = (int)Math.Floor((float)Bounds.Right / world.TileSize);
                    Position.X = rightTile * world.TileSize - Bounds.Width;
                }
                else if (Velocity.X < 0)
                {
                    int leftTile = (int)Math.Floor((float)Bounds.Left / world.TileSize);
                    Position.X = leftTile * world.TileSize + world.TileSize;
                }
                Velocity.X = 0;
            }
            Bounds.X = (int)Position.X;

            // --- VERTICAL MOVEMENT (Gravity & Jumping) ---
            Velocity.Y += Gravity;

            if ((keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Space)) && IsGrounded)
            {
                Velocity.Y = JumpForce;
                IsGrounded = false;
            }

            Position.Y += Velocity.Y;
            Bounds.Y = (int)Position.Y;
            IsGrounded = false;

            if (world.CheckCollision(Bounds))
            {
                if (Velocity.Y > 0)
                {
                    int bottomTile = (int)Math.Floor((float)Bounds.Bottom / world.TileSize);
                    Position.Y = bottomTile * world.TileSize - Bounds.Height;
                    IsGrounded = true;
                }
                else if (Velocity.Y < 0)
                {
                    int topTile = (int)Math.Floor((float)Bounds.Top / world.TileSize);
                    Position.Y = topTile * world.TileSize + world.TileSize;
                }
                Velocity.Y = 0;
            }
            Bounds.Y = (int)Position.Y;

            // World boundary clamping
            Position.X = MathHelper.Clamp(Position.X, world.TileSize, (world.Width - 2) * world.TileSize - Bounds.Width);
            Position.Y = MathHelper.Clamp(Position.Y, 0, (world.Height - 2) * world.TileSize - Bounds.Height);
            Bounds.X = (int)Position.X;
            Bounds.Y = (int)Position.Y;
        }
    }
}
