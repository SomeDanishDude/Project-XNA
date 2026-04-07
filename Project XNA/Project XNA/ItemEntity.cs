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
        }

        public ItemEntity(int itemID, Vector2 position, Vector2 velocity, float lifetime)
        {
            ItemID = itemID;
            Position = position;
            Velocity = velocity;
            Lifetime = lifetime;
            Collected = false;
            Despawned = false;
        }

        public void Update(float deltaTime, Rectangle playerBounds)
        {
            Lifetime += deltaTime;

            // Gravity
            Velocity.Y += GameConfig.Items.ItemGravity;
            if (Velocity.Y > GameConfig.Items.ItemMaxFallSpeed) Velocity.Y = GameConfig.Items.ItemMaxFallSpeed;

            Position += Velocity;

            // Friction
            Velocity.X *= GameConfig.Items.ItemFriction;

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
                        Position += dir * GameConfig.Items.MagnetizeSpeed;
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
