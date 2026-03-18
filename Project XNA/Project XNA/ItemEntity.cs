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

        public void Update(float deltaTime, Rectangle playerBounds)
        {
            Lifetime += deltaTime;

            // Gravity
            Velocity.Y += 0.125f;
            if (Velocity.Y > 4f) Velocity.Y = 4f;

            Position += Velocity;

            // Simple ground collision (stop falling through blocks handled externally)
            // Friction
            Velocity.X *= 0.95f;

            // After 0.5 seconds, start magnetizing towards the player
            if (Lifetime > 0.5f)
            {
                Vector2 playerCenter = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);
                float dist = Vector2.Distance(Position, playerCenter);

                if (dist < 48f) // 3 tiles magnetize range
                {
                    Vector2 dir = playerCenter - Position;
                    if (dir.LengthSquared() > 0)
                    {
                        dir.Normalize();
                        Position += dir * 2.5f;
                    }
                }

                // Collect if very close
                if (dist < 12f)
                {
                    Collected = true;
                }
            }

            // Auto-despawn after 5 minutes (does NOT count as collected)
            if (Lifetime > 300f)
                Despawned = true;
        }
    }
}
