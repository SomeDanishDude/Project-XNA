using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public enum EnemyType
    {
        Slime = 0
    }

    public class Enemy
    {
        public EnemyType Type;
        public Vector2 Position;
        public Vector2 Velocity;
        public Rectangle Bounds;
        public int Health;
        public int MaxHealth;
        public int ContactDamage;
        public bool FacingRight;
        public bool IsGrounded;
        public bool IsDead;
        public float HopCooldown;
        public float HurtFlashTimer;
        public float DeathTimer;

        public Enemy(EnemyType type, Vector2 position)
        {
            Type = type;
            Position = position;

            switch (type)
            {
                case EnemyType.Slime:
                default:
                    Bounds = new Rectangle((int)position.X, (int)position.Y,
                        GameConfig.Enemies.SlimeWidth, GameConfig.Enemies.SlimeHeight);
                    MaxHealth = GameConfig.Enemies.SlimeMaxHealth;
                    Health = MaxHealth;
                    ContactDamage = GameConfig.Enemies.SlimeContactDamage;
                    HopCooldown = (float)(new Random((int)(position.X + position.Y)).NextDouble()
                        * GameConfig.Enemies.SlimeHopCooldownMax);
                    break;
            }
        }
    }

    /// <summary>
    /// Manages enemy entities: AI, physics, contact damage, and rendering.
    /// </summary>
    public class EnemySystem
    {
        public List<Enemy> Enemies = new List<Enemy>();
        public float SpawnTimer;
        private Random rng = new Random();

        public void Clear()
        {
            Enemies.Clear();
            SpawnTimer = 0f;
        }

        /// <summary>
        /// Updates all enemies: AI, physics, contact damage to player, hurt flash decay, and death cleanup.
        /// </summary>
        public void Update(float dt, World world, Player player, ParticleSystem particles)
        {
            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                Enemy e = Enemies[i];

                if (e.IsDead)
                {
                    e.DeathTimer -= dt;
                    if (e.DeathTimer <= 0f)
                        Enemies.RemoveAt(i);
                    continue;
                }

                if (e.HurtFlashTimer > 0f)
                    e.HurtFlashTimer -= dt;

                UpdateSlimeAI(e, dt, world, player);
                ApplyEnemyPhysics(e, world);
                ApplyContactDamage(e, player);
            }
        }

        private void UpdateSlimeAI(Enemy e, float dt, World world, Player player)
        {
            Vector2 playerCenter = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);
            Vector2 enemyCenter = new Vector2(e.Bounds.Center.X, e.Bounds.Center.Y);
            float dx = playerCenter.X - enemyCenter.X;
            float distSq = (dx * dx) + (playerCenter.Y - enemyCenter.Y) * (playerCenter.Y - enemyCenter.Y);

            float aggroRangeSq = GameConfig.Enemies.SlimeAggroRange * GameConfig.Enemies.SlimeAggroRange;
            bool aggro = distSq < aggroRangeSq;

            e.HopCooldown -= dt;

            if (e.IsGrounded && e.HopCooldown <= 0f)
            {
                if (aggro)
                {
                    e.FacingRight = dx > 0f;
                    e.Velocity.X = (e.FacingRight ? 1f : -1f) * GameConfig.Enemies.SlimeHopSpeedX;
                    e.Velocity.Y = GameConfig.Enemies.SlimeHopSpeedY;
                    e.HopCooldown = GameConfig.Enemies.SlimeHopCooldownMin;
                }
                else
                {
                    if (rng.NextDouble() < 0.5)
                    {
                        e.FacingRight = rng.NextDouble() < 0.5;
                        e.Velocity.X = (e.FacingRight ? 1f : -1f) * GameConfig.Enemies.SlimeHopSpeedX * 0.5f;
                        e.Velocity.Y = GameConfig.Enemies.SlimeHopSpeedY * 0.7f;
                    }
                    e.HopCooldown = GameConfig.Enemies.SlimeHopCooldownMin
                        + (float)rng.NextDouble() * (GameConfig.Enemies.SlimeHopCooldownMax - GameConfig.Enemies.SlimeHopCooldownMin);
                }
            }
        }

        private void ApplyEnemyPhysics(Enemy e, World world)
        {
            // Gravity
            e.Velocity.Y += GameConfig.Enemies.Gravity;
            if (e.Velocity.Y > GameConfig.Enemies.MaxFallSpeed)
                e.Velocity.Y = GameConfig.Enemies.MaxFallSpeed;

            // Horizontal movement + collision
            e.Position.X += e.Velocity.X;
            e.Bounds.X = (int)e.Position.X;
            if (world.CheckCollision(e.Bounds))
            {
                if (e.Velocity.X > 0)
                {
                    int rightTile = (int)Math.Floor((float)e.Bounds.Right / world.TileSize);
                    e.Position.X = rightTile * world.TileSize - e.Bounds.Width;
                }
                else if (e.Velocity.X < 0)
                {
                    int leftTile = (int)Math.Floor((float)e.Bounds.Left / world.TileSize);
                    e.Position.X = leftTile * world.TileSize + world.TileSize;
                }
                e.Velocity.X = 0;
            }
            e.Bounds.X = (int)e.Position.X;

            // Vertical movement + collision
            e.Position.Y += e.Velocity.Y;
            e.Bounds.Y = (int)e.Position.Y;
            e.IsGrounded = false;
            if (world.CheckCollision(e.Bounds))
            {
                if (e.Velocity.Y > 0)
                {
                    int bottomTile = (int)Math.Floor((float)e.Bounds.Bottom / world.TileSize);
                    e.Position.Y = bottomTile * world.TileSize - e.Bounds.Height;
                    e.IsGrounded = true;
                }
                else if (e.Velocity.Y < 0)
                {
                    int topTile = (int)Math.Floor((float)e.Bounds.Top / world.TileSize);
                    e.Position.Y = topTile * world.TileSize + world.TileSize;
                }
                e.Velocity.Y = 0;
            }
            e.Bounds.Y = (int)e.Position.Y;

            // World bounds
            e.Position.X = MathHelper.Clamp(e.Position.X, world.TileSize,
                (world.Width - 2) * world.TileSize - e.Bounds.Width);
            e.Position.Y = MathHelper.Clamp(e.Position.Y, 0,
                (world.Height - 2) * world.TileSize - e.Bounds.Height);
            e.Bounds.X = (int)e.Position.X;
            e.Bounds.Y = (int)e.Position.Y;
        }

        private void ApplyContactDamage(Enemy e, Player player)
        {
            if (player.InvincibilityTimer > 0f) return;
            if (!e.Bounds.Intersects(player.Bounds)) return;

            player.Health -= e.ContactDamage;
            if (player.Health < 0) player.Health = 0;
            player.InvincibilityTimer = GameConfig.PlayerConfig.InvincibilityDuration;

            // Knockback away from enemy
            float kbDir = (player.Bounds.Center.X >= e.Bounds.Center.X) ? 1f : -1f;
            player.Velocity.X = kbDir * GameConfig.PlayerConfig.KnockbackX;
            player.Velocity.Y = GameConfig.PlayerConfig.KnockbackY;
        }

        /// <summary>
        /// Damages the closest enemy within attack range from a melee swing originating at attackOrigin.
        /// Returns true if an enemy was hit.
        /// </summary>
        public bool TryMeleeAttack(Vector2 attackOrigin, bool facingRight, int damage,
            float range, ParticleSystem particles)
        {
            Enemy bestTarget = null;
            float bestDistSq = range * range;

            foreach (Enemy e in Enemies)
            {
                if (e.IsDead) continue;
                Vector2 ec = new Vector2(e.Bounds.Center.X, e.Bounds.Center.Y);
                float dx = ec.X - attackOrigin.X;
                float dy = ec.Y - attackOrigin.Y;
                // Front-facing arc check
                if ((facingRight && dx < -8f) || (!facingRight && dx > 8f)) continue;
                float distSq = dx * dx + dy * dy;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestTarget = e;
                }
            }

            if (bestTarget == null) return false;

            bestTarget.Health -= damage;
            bestTarget.HurtFlashTimer = GameConfig.Enemies.HurtFlashDuration;
            // Knockback the slime
            float kbDir = (bestTarget.Bounds.Center.X >= attackOrigin.X) ? 1f : -1f;
            bestTarget.Velocity.X = kbDir * 1.5f;
            bestTarget.Velocity.Y = -2f;

            // Particle burst on hit
            for (int i = 0; i < 6; i++)
            {
                particles.Spawn(
                    new Vector2(bestTarget.Bounds.Center.X, bestTarget.Bounds.Center.Y),
                    new Vector2((float)(rng.NextDouble() - 0.5) * 60f, -20f - (float)rng.NextDouble() * 30f),
                    0.4f + (float)rng.NextDouble() * 0.3f,
                    new Color(120, 200, 120),
                    1.5f);
            }

            if (bestTarget.Health <= 0)
            {
                bestTarget.IsDead = true;
                bestTarget.DeathTimer = GameConfig.Enemies.DeathFadeDuration;
                // Death burst
                for (int i = 0; i < 18; i++)
                {
                    particles.Spawn(
                        new Vector2(bestTarget.Bounds.Center.X, bestTarget.Bounds.Center.Y),
                        new Vector2((float)(rng.NextDouble() - 0.5) * 80f, -30f - (float)rng.NextDouble() * 40f),
                        0.6f + (float)rng.NextDouble() * 0.4f,
                        new Color(80, 180, 100),
                        2f);
                }
            }

            return true;
        }

        /// <summary>
        /// Spawns enemies at night on grass surface, off-screen of camera, capped to MaxConcurrent.
        /// </summary>
        public void TrySpawn(float dt, World world, Player player, Camera2D camera,
            int viewportWidth, int viewportHeight, DayNightCycle dayNight)
        {
            // Only spawn when dark
            if (dayNight.GetSunlightLevel() > 8) return;
            if (Enemies.Count >= GameConfig.Enemies.MaxConcurrent) return;

            SpawnTimer -= dt;
            if (SpawnTimer > 0f) return;
            SpawnTimer = GameConfig.Enemies.SpawnInterval;

            int tileSize = world.TileSize;
            float halfViewW = (viewportWidth / 2f) / camera.Zoom;
            float spawnMinX = camera.Position.X - halfViewW - GameConfig.Enemies.SpawnEdgeMargin;
            float spawnMaxX = camera.Position.X + halfViewW + GameConfig.Enemies.SpawnEdgeMargin;
            float spawnExclusionMin = camera.Position.X - halfViewW;
            float spawnExclusionMax = camera.Position.X + halfViewW;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                float worldX = spawnMinX + (float)rng.NextDouble() * (spawnMaxX - spawnMinX);
                // Skip if inside camera view
                if (worldX > spawnExclusionMin && worldX < spawnExclusionMax) continue;

                int tileX = (int)(worldX / tileSize);
                if (tileX < 2 || tileX >= world.Width - 2) continue;

                // Find surface tile
                int surfaceY = -1;
                for (int y = 0; y < world.Height - 2; y++)
                {
                    if (world.IsTileSolidAt(tileX, y))
                    {
                        surfaceY = y;
                        break;
                    }
                }
                if (surfaceY < 1) continue;

                // Require dirt/grass surface (not stone, not torch-lit area).
                // Natural ground is topped with Grass; bare Dirt only shows where the player has dug.
                int surfaceTile = world.GetTile(tileX, surfaceY);
                if (surfaceTile != BlockID.Dirt && surfaceTile != BlockID.Grass) continue;

                // Need 2 tiles of empty space above
                if (world.IsTileSolidAt(tileX, surfaceY - 1)) continue;
                if (world.IsTileSolidAt(tileX, surfaceY - 2)) continue;

                // Avoid lit areas (torches nearby)
                if (world.GetLight(tileX, surfaceY - 1) > 8) continue;

                Vector2 spawnPos = new Vector2(
                    tileX * tileSize + (tileSize - GameConfig.Enemies.SlimeWidth) / 2f,
                    (surfaceY - 1) * tileSize + (tileSize - GameConfig.Enemies.SlimeHeight));
                Enemies.Add(new Enemy(EnemyType.Slime, spawnPos));
                return;
            }
        }

        public void Draw(SpriteBatch sb, Texture2D pixel, World world)
        {
            foreach (Enemy e in Enemies)
            {
                byte light = world.GetLight(e.Bounds.Center.X / world.TileSize,
                    e.Bounds.Center.Y / world.TileSize);
                float brightness = light / 15f;

                Color bodyColor;
                if (e.IsDead)
                {
                    float fadeAlpha = e.DeathTimer / GameConfig.Enemies.DeathFadeDuration;
                    bodyColor = new Color(
                        (byte)(80 * brightness),
                        (byte)(180 * brightness),
                        (byte)(100 * brightness),
                        (byte)(255 * fadeAlpha));
                }
                else if (e.HurtFlashTimer > 0f)
                {
                    bodyColor = Color.White;
                }
                else
                {
                    bodyColor = new Color(
                        (byte)(80 * brightness),
                        (byte)(180 * brightness),
                        (byte)(100 * brightness),
                        (byte)200);
                }

                // Body (slightly squashed when grounded)
                int squash = (e.IsGrounded && !e.IsDead) ? 2 : 0;
                Rectangle body = new Rectangle(
                    e.Bounds.X, e.Bounds.Y + squash,
                    e.Bounds.Width, e.Bounds.Height - squash);
                sb.Draw(pixel, body, bodyColor);

                if (!e.IsDead)
                {
                    // Eyes
                    Color eyeColor = new Color((byte)(20 * brightness), (byte)(20 * brightness), (byte)(20 * brightness));
                    int eyeY = body.Y + 6;
                    int eyeOffsetX = e.FacingRight ? 2 : -2;
                    sb.Draw(pixel, new Rectangle(body.X + 4 + eyeOffsetX, eyeY, 2, 2), eyeColor);
                    sb.Draw(pixel, new Rectangle(body.X + body.Width - 6 + eyeOffsetX, eyeY, 2, 2), eyeColor);

                    // Health bar (only if hurt)
                    if (e.Health < e.MaxHealth)
                    {
                        int barW = e.Bounds.Width;
                        int barX = e.Bounds.X;
                        int barY = e.Bounds.Y - 5;
                        sb.Draw(pixel, new Rectangle(barX, barY, barW, 2), new Color(40, 40, 40));
                        int healthW = (int)(barW * ((float)e.Health / e.MaxHealth));
                        sb.Draw(pixel, new Rectangle(barX, barY, healthW, 2), new Color(220, 60, 60));
                    }
                }
            }
        }

        /// <summary>
        /// Returns the closest enemy whose bounds contains the given world point, within range.
        /// </summary>
        public Enemy GetEnemyAtPoint(Vector2 worldPoint, float maxDistance)
        {
            Enemy best = null;
            float bestDistSq = maxDistance * maxDistance;
            foreach (Enemy e in Enemies)
            {
                if (e.IsDead) continue;
                if (e.Bounds.Contains((int)worldPoint.X, (int)worldPoint.Y))
                    return e;
                Vector2 c = new Vector2(e.Bounds.Center.X, e.Bounds.Center.Y);
                float dx = c.X - worldPoint.X;
                float dy = c.Y - worldPoint.Y;
                float d = dx * dx + dy * dy;
                if (d < bestDistSq)
                {
                    bestDistSq = d;
                    best = e;
                }
            }
            return best;
        }
    }
}
