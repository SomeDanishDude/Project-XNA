using System;

namespace Project_XNA
{
    public class NoiseGenerator
    {
        private int seed;

        public NoiseGenerator(int seed)
        {
            this.seed = seed;
        }

        public float Get1DNoise(float x, float scale, int octaves, float persistence, float lacunarity)
        {
            float total = 0;
            float frequency = scale;
            float amplitude = 1;
            float maxValue = 0;  

            for(int i = 0; i < octaves; i++)
            {
                total += InterpolatedNoise(x * frequency) * amplitude;
                maxValue += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return total / maxValue;
        }

        public float Get2DNoise(float x, float y, float scale, int octaves, float persistence, float lacunarity)
        {
            float total = 0;
            float frequency = scale;
            float amplitude = 1;
            float maxValue = 0;

            for(int i = 0; i < octaves; i++)
            {
                total += InterpolatedNoise2D(x * frequency, y * frequency) * amplitude;
                maxValue += amplitude;
                amplitude *= persistence;
                frequency *= lacunarity;
            }

            return total / maxValue;
        }

        private float Noise(int x)
        {
            int n = x * 57 + seed;
            n = (n << 13) ^ n;
            return (float)(1.0 - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824.0);
        }

        private float Noise2D(int x, int y)
        {
            int n = x + y * 57 + seed;
            n = (n << 13) ^ n;
            return (float)(1.0 - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824.0);
        }

        private float InterpolatedNoise(float x)
        {
            int integer_X = (int)Math.Floor(x);
            float fractional_X = x - integer_X;

            float v1 = Noise(integer_X);
            float v2 = Noise(integer_X + 1);

            return CosineInterpolate(v1, v2, fractional_X);
        }

        private float InterpolatedNoise2D(float x, float y)
        {
            int integer_X = (int)Math.Floor(x);
            float fractional_X = x - integer_X;
            int integer_Y = (int)Math.Floor(y);
            float fractional_Y = y - integer_Y;

            float v1 = Noise2D(integer_X, integer_Y);
            float v2 = Noise2D(integer_X + 1, integer_Y);
            float v3 = Noise2D(integer_X, integer_Y + 1);
            float v4 = Noise2D(integer_X + 1, integer_Y + 1);

            float i1 = CosineInterpolate(v1, v2, fractional_X);
            float i2 = CosineInterpolate(v3, v4, fractional_X);

            return CosineInterpolate(i1, i2, fractional_Y);
        }

        private float CosineInterpolate(float a, float b, float x)
        {
            float ft = x * (float)Math.PI;
            float f = (float)(1 - Math.Cos(ft)) * 0.5f;
            return a * (1 - f) + b * f;
        }
    }
}
