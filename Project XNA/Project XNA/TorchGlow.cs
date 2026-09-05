using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Torch light life, purely in the renderer: the LightingEngine BFS and world.Light are untouched.
    /// Once per frame Prepare scans the visible area (+ margin) for torches and stamps each one into two small
    /// reusable grids: a signed flicker (multiplicative brightness delta, about -0.10..+0.10) and a warmth
    /// weight (0..1 amber tint). The tile passes read them with two array lookups; DrawHalos adds breathing
    /// additive glows. Buffers grow only when the view grows; no per-frame allocation.
    /// </summary>
    public class TorchGlow
    {
        // --- VISIBLE TORCHES ---
        private readonly Point[] torches = new Point[GameConfig.Feel.TorchMaxVisible];
        private readonly float[] torchFlicker = new float[GameConfig.Feel.TorchMaxVisible];
        private int torchCount;

        // --- GRIDS (cover [startX - margin, endX + margin) x [startY - margin, endY + margin)) ---
        private float[] flickerBuf = new float[0];
        private float[] warmBuf = new float[0];
        private int gridX, gridY, gridW, gridH;   // world-tile origin and size of the grids

        public TorchGlow()
        {
            torchCount = 0;
            gridW = 0; gridH = 0;
        }

        public int VisibleTorchCount { get { return torchCount; } }

        // --- PRE-PASS ---

        /// <summary>
        /// Collects visible torches (+6 tile margin, cap 48) and fills reusable flicker/warmth buffers.
        /// Once per frame before the tile passes. startX/endX/startY/endY are the exclusive-upper visible tile bounds.
        /// </summary>
        public void Prepare(World world, int startX, int startY, int endX, int endY, float globalTime)
        {
            int margin = GameConfig.Feel.TorchMargin;
            gridX = startX - margin;
            gridY = startY - margin;
            gridW = (endX - startX) + margin * 2;
            gridH = (endY - startY) + margin * 2;
            if (gridW < 0) gridW = 0;
            if (gridH < 0) gridH = 0;

            int cells = gridW * gridH;
            if (flickerBuf.Length < cells)
            {
                flickerBuf = new float[cells];
                warmBuf = new float[cells];
            }
            else
            {
                Array.Clear(flickerBuf, 0, cells);
                Array.Clear(warmBuf, 0, cells);
            }

            // Collect torches inside the grid (clamped to the world).
            torchCount = 0;
            if (world == null) return;
            int sx = Math.Max(0, gridX), ex = Math.Min(world.Width, gridX + gridW);
            int sy = Math.Max(0, gridY), ey = Math.Min(world.Height, gridY + gridH);
            int cap = torches.Length;
            for (int x = sx; x < ex && torchCount < cap; x++)
            {
                for (int y = sy; y < ey; y++)
                {
                    if (world.Tiles[x, y] != BlockID.Torch) continue;
                    torches[torchCount++] = new Point(x, y);
                    if (torchCount >= cap) break;
                }
            }

            // Stamp each torch: a 13x13 Chebyshev falloff of per-torch smooth flicker + warmth.
            int radius = GameConfig.Feel.TorchFlickerRadius;
            float invR = 1f / (radius + 1);
            float warmPer = GameConfig.Feel.TorchWarmthPerTile;
            for (int i = 0; i < torchCount; i++)
            {
                int tx = torches[i].X, ty = torches[i].Y;
                // Phase from the tile position so a torch keeps its rhythm as it scrolls in and out of view.
                float ph = (TileVariant.Hash(tx, ty) & 0xFFF) / 4096f * MathHelper.TwoPi;
                float f = GameConfig.Feel.TorchFlickerAmpSlow * (float)Math.Sin(globalTime * 7.3f + ph)
                        + GameConfig.Feel.TorchFlickerAmpFast * (float)Math.Sin(globalTime * 13.7f + ph * 2.3f);
                torchFlicker[i] = f;

                for (int dy = -radius; dy <= radius; dy++)
                {
                    int gy = ty + dy - gridY;
                    if (gy < 0 || gy >= gridH) continue;
                    int rowBase = gy * gridW;
                    int ady = dy < 0 ? -dy : dy;
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int gx = tx + dx - gridX;
                        if (gx < 0 || gx >= gridW) continue;
                        int adx = dx < 0 ? -dx : dx;
                        int d = adx > ady ? adx : ady;
                        float fall = 1f - d * invR;
                        int idx = rowBase + gx;
                        flickerBuf[idx] += f * fall;
                        warmBuf[idx] += fall * warmPer;
                    }
                }
            }
        }

        // --- PER-TILE READS ---

        /// <summary>Multiplicative brightness delta, about -0.10..+0.10, 0 far from torches.</summary>
        public float GetFlicker(int x, int y)
        {
            int gx = x - gridX, gy = y - gridY;
            if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) return 0f;
            return flickerBuf[gy * gridW + gx];
        }

        /// <summary>0..1 amber tint weight near torches.</summary>
        public float GetWarmth(int x, int y)
        {
            int gx = x - gridX, gy = y - gridY;
            if (gx < 0 || gy < 0 || gx >= gridW || gy >= gridH) return 0f;
            float w = warmBuf[gy * gridW + gx];
            return w > 1f ? 1f : w;
        }

        // --- HALOS ---

        /// <summary>
        /// Breathing additive halos around each visible torch; called INSIDE an already-begun ADDITIVE camera-space batch.
        /// The shared circle texture is hard-edged, so each halo is a stack of concentric discs whose alphas sum to
        /// TorchHaloAlpha at the centre (a stepped falloff instead of a crisp ring), plus a small warm core.
        /// Draws: (TorchHaloRings + 1) per torch, at most 5 x 48 = 240.
        /// </summary>
        public void DrawHalos(SpriteBatch sb, Texture2D circle, float globalTime)
        {
            if (circle == null) return;
            int ts = GameConfig.Display.TileSize;
            Color outer = new Color(255, 150, 60);
            Color inner = new Color(255, 200, 100);
            int rings = GameConfig.Feel.TorchHaloRings;
            if (rings < 1) rings = 1;
            float invRings = 1f / rings;
            for (int i = 0; i < torchCount; i++)
            {
                float f = torchFlicker[i];
                int cx = torches[i].X * ts + 8;
                int cy = torches[i].Y * ts + 6;

                float rBase = GameConfig.Feel.TorchHaloRadius + f * GameConfig.Feel.TorchHaloBreath;
                float aTotal = GameConfig.Feel.TorchHaloAlpha + f * GameConfig.Feel.TorchHaloAlphaBreath;
                if (aTotal < 0f) aTotal = 0f;
                Color ring = outer * (aTotal * invRings);
                for (int k = 0; k < rings; k++)
                {
                    int r = (int)(rBase * (1f - GameConfig.Feel.TorchHaloRingStep * k));
                    if (r < 2) continue;
                    sb.Draw(circle, new Rectangle(cx - r, cy - r, r * 2, r * 2), ring);
                }

                // Warm core, kept faint so its rim stays under the per-tile warmth tint.
                int ri = (int)(GameConfig.Feel.TorchInnerHaloRadius + f * 10f);
                if (ri >= 2)
                    sb.Draw(circle, new Rectangle(cx - ri, cy - ri, ri * 2, ri * 2), inner * GameConfig.Feel.TorchInnerHaloAlpha);
            }
        }
    }
}
