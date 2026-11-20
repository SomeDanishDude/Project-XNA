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

        public float MaxMoveSpeed = GameConfig.PlayerConfig.MaxMoveSpeed;
        public float JumpForce = GameConfig.PlayerConfig.JumpForce;
        public float Gravity = GameConfig.PlayerConfig.Gravity;
        public float AccelRate = GameConfig.PlayerConfig.AccelRate;
        public float DecelRate = GameConfig.PlayerConfig.DecelRate;

        public int Health = GameConfig.PlayerConfig.DefaultHealth;
        public int MaxHealth = GameConfig.PlayerConfig.DefaultHealth;
        public float InvincibilityTimer = 0f;
        public float MeleeCooldown = 0f;
        public float HealthRegenTimer = 0f;
        public int SpawnTileX;
        public int SpawnTileY;

        public Player()
        {
            Bounds = new Rectangle(0, 0, GameConfig.PlayerConfig.BoundsWidth, GameConfig.PlayerConfig.BoundsHeight);
        }

        public void Spawn(int tileX, int tileY, int tileSize)
        {
            SpawnTileX = tileX;
            SpawnTileY = tileY;
            Position = new Vector2(tileX * tileSize, (tileY - GameConfig.PlayerConfig.SpawnYOffset) * tileSize);
            Bounds.X = (int)Position.X;
            Bounds.Y = (int)Position.Y;
            Velocity = Vector2.Zero;
            Health = MaxHealth;
            InvincibilityTimer = 0f;
        }

        public void Respawn(int tileSize)
        {
            Spawn(SpawnTileX, SpawnTileY, tileSize);
        }

        public bool IsAlive { get { return Health > 0; } }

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
                if (Math.Abs(Velocity.X) < GameConfig.PlayerConfig.VelocityDeadzone) Velocity.X = 0;
            }

            // Update facing direction
            if (Velocity.X > GameConfig.PlayerConfig.DirectionThreshold) FacingRight = true;
            else if (Velocity.X < -GameConfig.PlayerConfig.DirectionThreshold) FacingRight = false;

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
            else if (Velocity.Y >= 0 && Velocity.Y <= Gravity * 4f)
            {
                // Standing probe: after landing, gravity adds a fraction of a pixel per frame that the
                // integer bounds truncate away, so the box only re-touches the floor every third frame.
                // A 1 px probe below the feet keeps IsGrounded stable and the feet pinned to the tile top.
                Bounds.Y = (int)Position.Y;
                if (world.CheckCollision(new Rectangle(Bounds.X, Bounds.Bottom, Bounds.Width, 1)))
                {
                    int floorTile = (int)Math.Floor((float)Bounds.Bottom / world.TileSize);
                    Position.Y = floorTile * world.TileSize - Bounds.Height;
                    Velocity.Y = 0;
                    IsGrounded = true;
                }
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
