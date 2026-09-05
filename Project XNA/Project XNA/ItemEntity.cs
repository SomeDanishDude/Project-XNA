using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public class ItemEntity
    {
        public int ItemID;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Lifetime;
        public bool Collected;
        public bool Despawned;
        /// <summary>Visual rotation in radians: tumbles while airborne, snaps upright at rest. Transient (not saved).</summary>
        public float Spin;
        /// <summary>Stable per-item phase (0..2pi) from the spawn position, so bob/twinkle never jump when the list is compacted. Transient.</summary>
        public float Phase;

        public ItemEntity(int itemID, Vector2 position)
        {
            ItemID = itemID;
            Position = position;
            // Random-ish upward pop using position as seed
            float angle = (position.X * 7 + position.Y * 13) % 3f - 1.5f;
            Velocity = new Vector2(angle * 0.5f, -2f);
            Lifetime = 0f;
            Collected = false;
            Despawned = false;
            Phase = PhaseFrom(position);
        }

        public ItemEntity(int itemID, Vector2 position, Vector2 velocity, float lifetime)
        {
            ItemID = itemID;
            Position = position;
            Velocity = velocity;
            Lifetime = lifetime;
            Collected = false;
            Despawned = false;
            Phase = PhaseFrom(position);
        }

        private static float PhaseFrom(Vector2 position)
        {
            return (TileVariant.Hash((int)position.X, (int)position.Y) & 0xFF) / 255f * MathHelper.TwoPi;
        }

        public void Update(float deltaTime, Rectangle playerBounds, World world)
        {
            Lifetime += deltaTime;

            // Gravity
            Velocity.Y += GameConfig.Items.ItemGravity;
            if (Velocity.Y > GameConfig.Items.ItemMaxFallSpeed) Velocity.Y = GameConfig.Items.ItemMaxFallSpeed;

            Position += Velocity;

            // Friction
            Velocity.X *= GameConfig.Items.ItemFriction;

            // Tile collision
            int tileSize = world.TileSize;
            int tileAtFeetX = (int)Math.Floor(Position.X / tileSize);
            int tileAtFeetY = (int)Math.Floor((Position.Y + 4) / tileSize);
            if (BlockProperties.IsBlockSolid(world.GetTile(tileAtFeetX, tileAtFeetY)))
            {
                Position.Y = tileAtFeetY * tileSize - 4;
                Velocity.Y = 0;
                Velocity.X *= 0.8f;
            }

            int tileAtSideX = (int)Math.Floor((Position.X + Math.Sign(Velocity.X) * 4) / tileSize);
            int tileAtSideY = (int)Math.Floor(Position.Y / tileSize);
            if (BlockProperties.IsBlockSolid(world.GetTile(tileAtSideX, tileAtSideY)))
                Velocity.X = -Velocity.X * 0.5f;

            // --- SPIN (visual only) ---
            if (Velocity.Y != 0f)
            {
                // Airborne: tumble in the direction of travel.
                Spin += Velocity.X * GameConfig.Feel.ItemSpinRate + GameConfig.Feel.ItemSpinBias * Math.Sign(Velocity.X);
            }
            else
            {
                // Resting: settle onto the nearest upright quarter-turn.
                float upright = (float)Math.Round(Spin / MathHelper.PiOver2) * MathHelper.PiOver2;
                Spin = MathHelper.Lerp(Spin, upright, GameConfig.Feel.ItemSpinSettle);
                if (Math.Abs(Spin - upright) < 0.01f) Spin = upright;
            }

            // After pickup delay, start magnetizing towards the player
            if (Lifetime > GameConfig.Items.PickupDelay)
            {
                Vector2 playerCenter = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);
                float dist = Vector2.Distance(Position, playerCenter);

                if (dist < GameConfig.Items.MagnetizeRange)
                {
                    Vector2 dir = playerCenter - Position;
                    if (dir.LengthSquared() > 0)
                    {
                        dir.Normalize();
                        // Eased pull: a slow drift at the edge of the range that whips into the player up close.
                        float closeness = 1f - dist / GameConfig.Items.MagnetizeRange;
                        float speed = GameConfig.Items.MagnetizeSpeed *
                            (GameConfig.Feel.ItemMagnetEaseMin + GameConfig.Feel.ItemMagnetEaseGain * closeness);
                        if (speed > dist) speed = dist;
                        Position += dir * speed;
                    }
                }

                // Collect if very close
                if (dist < GameConfig.Items.CollectRange)
                {
                    Collected = true;
                }
            }

            // Auto-despawn
            if (Lifetime > GameConfig.Items.DespawnTime)
                Despawned = true;
        }
    }
}
