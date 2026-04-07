using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public class ParticleSystem
    {
        public struct Particle
        {
            public Vector2 Position, Velocity;
            public float Life, MaxLife;
            public Color Color;
            public float Size;
        }

        public Particle[] Particles = new Particle[GameConfig.Particles.MaxParticles];
        public int Count = 0;

        public void Spawn(Vector2 pos, Vector2 vel, float life, Color color, float size)
        {
            if (Count >= Particles.Length) return;
            Particles[Count++] = new Particle
            {
                Position = pos, Velocity = vel,
                Life = life, MaxLife = life,
                Color = color, Size = size
            };
        }

        public void Update(float dt, float windSpeed)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                Particles[i].Life -= dt;
                if (Particles[i].Life <= 0f)
                {
                    Particles[i] = Particles[--Count];
                    continue;
                }
                Particles[i].Velocity.X += windSpeed * GameConfig.Particles.WindMultiplier * dt;
                Particles[i].Velocity.Y += GameConfig.Particles.ParticleGravity * dt;
                Particles[i].Position += Particles[i].Velocity * dt;
            }
        }

        public void Draw(SpriteBatch sb, Texture2D pixel)
        {
            for (int i = 0; i < Count; i++)
            {
                float alpha = Particles[i].Life / Particles[i].MaxLife;
                Color c = Particles[i].Color * alpha;
                int sz = (int)System.Math.Ceiling(Particles[i].Size);
                sb.Draw(pixel, new Rectangle((int)Particles[i].Position.X, (int)Particles[i].Position.Y, sz, sz), c);
            }
        }

        public void Clear()
        {
            Count = 0;
        }
    }
}
