using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Fixed-pool particle system. Velocities are in pixels per second, lifetimes in seconds.
    /// Particles can optionally ignore gravity/wind (motes, sparkles) or collide with solid tiles (debris).
    /// </summary>
    public class ParticleSystem
    {
        public struct Particle
        {
            public Vector2 Position, Velocity;
            public float Life, MaxLife;
            public Color Color;
            public float Size;
            public float GravityScale;   // multiplier on GameConfig.Particles.ParticleGravity (1 = default, 0 = floats)
            public float WindScale;      // multiplier on the wind push (1 = default, 0 = ignores wind)
            public bool Collides;        // bounce off / settle on solid tiles
            public bool Resting;         // settled on the ground; only fades
        }

        public Particle[] Particles = new Particle[GameConfig.Particles.MaxParticles];
        public int Count = 0;

        private Random rng = new Random(1337);

        // --- SPAWNING ---

        /// <summary>Spawns a default particle (gravity 1, wind 1, no collision).</summary>
        public void Spawn(Vector2 pos, Vector2 vel, float life, Color color, float size)
        {
            Spawn(pos, vel, life, color, size, 1f, 1f, false);
        }

        /// <summary>Spawns a particle with explicit gravity/wind multipliers and optional tile collision.</summary>
        public void Spawn(Vector2 pos, Vector2 vel, float life, Color color, float size,
            float gravityScale, float windScale, bool collides)
        {
            if (Count >= Particles.Length) return;
            Particles[Count++] = new Particle
            {
                Position = pos, Velocity = vel,
                Life = life, MaxLife = life,
                Color = color, Size = size,
                GravityScale = gravityScale, WindScale = windScale,
                Collides = collides, Resting = false
            };
        }

        /// <summary>
        /// Spawns count particles scattered within +/- spreadPx of center with randomized
        /// velocity, life, size and a per-channel color variation of +/- colorVary.
        /// </summary>
        public void SpawnBurst(Vector2 center, float spreadPx, int count,
            float velXMin, float velXMax, float velYMin, float velYMax,
            float lifeMin, float lifeMax, float sizeMin, float sizeMax,
            Color color, int colorVary, float gravityScale, float windScale, bool collides)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = new Vector2(
                    center.X + ((float)rng.NextDouble() * 2f - 1f) * spreadPx,
                    center.Y + ((float)rng.NextDouble() * 2f - 1f) * spreadPx);
                Vector2 vel = new Vector2(
                    MathHelper.Lerp(velXMin, velXMax, (float)rng.NextDouble()),
                    MathHelper.Lerp(velYMin, velYMax, (float)rng.NextDouble()));
                float life = MathHelper.Lerp(lifeMin, lifeMax, (float)rng.NextDouble());
                float size = MathHelper.Lerp(sizeMin, sizeMax, (float)rng.NextDouble());
                Spawn(pos, vel, life, Vary(color, rng, colorVary), size, gravityScale, windScale, collides);
            }
        }

        /// <summary>Returns the color with each channel randomly offset by up to +/- amount.</summary>
        public static Color Vary(Color c, Random r, int amount)
        {
            if (amount <= 0) return c;
            int rr = c.R + r.Next(-amount, amount + 1);
            int gg = c.G + r.Next(-amount, amount + 1);
            int bb = c.B + r.Next(-amount, amount + 1);
            return new Color((byte)MathHelper.Clamp(rr, 0, 255), (byte)MathHelper.Clamp(gg, 0, 255), (byte)MathHelper.Clamp(bb, 0, 255), c.A);
        }

        // --- SIMULATION ---

        /// <summary>Updates without tile collision (kept for compatibility).</summary>
        public void Update(float dt, float windSpeed)
        {
            Update(dt, windSpeed, null);
        }

        /// <summary>Updates all particles; colliding particles bounce on and settle onto solid tiles of the world.</summary>
        public void Update(float dt, float windSpeed, World world)
        {
            float gravity = GameConfig.Particles.ParticleGravity;
            float windPush = windSpeed * GameConfig.Particles.WindMultiplier;

            for (int i = Count - 1; i >= 0; i--)
            {
                Particles[i].Life -= dt;
                if (Particles[i].Life <= 0f)
                {
                    Particles[i] = Particles[--Count];
                    continue;
                }
                if (Particles[i].Resting) continue;

                Particles[i].Velocity.X += windPush * Particles[i].WindScale * dt;
                Particles[i].Velocity.Y += gravity * Particles[i].GravityScale * dt;

                if (Particles[i].Collides && world != null)
                {
                    int tileSize = world.TileSize;
                    Vector2 cur = Particles[i].Position;
                    Vector2 next = cur + Particles[i].Velocity * dt;

                    // Vertical: floor / ceiling
                    int tx = (int)Math.Floor(cur.X / tileSize);
                    int ty = (int)Math.Floor(next.Y / tileSize);
                    if (world.IsTileSolidAt(tx, ty))
                    {
                        next.Y = cur.Y;
                        Particles[i].Velocity.Y = -Particles[i].Velocity.Y * 0.35f;
                        Particles[i].Velocity.X *= 0.6f;
                        if (Math.Abs(Particles[i].Velocity.Y) < 8f)
                        {
                            Particles[i].Velocity = Vector2.Zero;
                            Particles[i].Resting = true;
                        }
                    }
                    // Horizontal: walls
                    tx = (int)Math.Floor(next.X / tileSize);
                    ty = (int)Math.Floor(next.Y / tileSize);
                    if (world.IsTileSolidAt(tx, ty))
                    {
                        next.X = cur.X;
                        Particles[i].Velocity.X = -Particles[i].Velocity.X * 0.5f;
                    }
                    Particles[i].Position = next;
                }
                else
                {
                    Particles[i].Position += Particles[i].Velocity * dt;
                }
            }
        }

        // --- DRAWING ---

        public void Draw(SpriteBatch sb, Texture2D pixel)
        {
            for (int i = 0; i < Count; i++)
            {
                float alpha = Particles[i].Life / Particles[i].MaxLife;
                if (alpha > 1f) alpha = 1f;
                Color c = Particles[i].Color * alpha;
                int sz = (int)Math.Ceiling(Particles[i].Size);
                if (sz < 1) sz = 1;
                sb.Draw(pixel, new Rectangle((int)Particles[i].Position.X, (int)Particles[i].Position.Y, sz, sz), c);
            }
        }

        public void Clear()
        {
            Count = 0;
        }
    }
}
