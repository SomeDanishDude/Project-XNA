using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Procedural rect art for every plant, clutter and cave-detail tile. Stateless: every method draws one
    /// tile's worth of rectangles in world pixels using the 1x1 white pixel texture. Conventions shared by
    /// all methods:
    ///   brightness  0..1, already includes the tile's light (every colour is multiplied by it)
    ///   wind        per-column wind value (negative = blowing left)
    ///   bend        extra tip offset in px from the player brushing through (0 when unused)
    ///   globalTime  seconds, drives sway
    /// Shapes are derived from TileVariant.Hash so a given tile always looks the same.
    /// </summary>
    public static class FloraRenderer
    {
        // =========================================================
        //  PALETTES
        // =========================================================

        private static readonly Color DefaultGrass = new Color(66, 166, 60);

        private static readonly Color[] FlowerPalette = new Color[]
        {
            new Color(220, 50, 50),    // poppy red
            new Color(250, 220, 60),   // buttercup
            new Color(170, 90, 240),   // violet
            new Color(245, 245, 235),  // daisy white
            new Color(250, 140, 180),  // pink
            new Color(250, 150, 50),   // marigold
            new Color(90, 120, 240),   // cornflower
            new Color(200, 170, 255),  // lilac
        };

        private static readonly Color StemGreen = new Color(60, 140, 40);
        private static readonly Color LeafGreen = new Color(70, 150, 45);
        private static readonly Color DaisyCentre = new Color(250, 230, 80);
        private static readonly Color SeedHead = new Color(200, 190, 120);
        private static readonly Color BerryRed = new Color(200, 40, 50);

        private static readonly Color WoodBark = new Color(100, 65, 30);
        private static readonly Color WoodDark = new Color(72, 46, 20);
        private static readonly Color WoodLight = new Color(122, 82, 40);

        private static readonly Color MossGreen = new Color(52, 104, 46);
        private static readonly Color MossDark = new Color(46, 96, 42);
        private static readonly Color MossLight = new Color(72, 128, 58);

        private static readonly Color FungusCap = new Color(70, 150, 200);
        private static readonly Color FungusCapTop = new Color(110, 190, 235);
        private static readonly Color FungusStem = new Color(225, 215, 195);
        private static readonly Color FungusSpot = new Color(235, 245, 250);
        private static readonly Color FungusGlow = new Color(90, 170, 230);

        private static readonly Color BackwallDirt = new Color(72, 48, 28);
        private static readonly Color BackwallStone = new Color(46, 46, 52);

        // =========================================================
        //  HELPERS
        // =========================================================

        /// <summary>Colour from bytes multiplied by brightness (clamped), opaque.</summary>
        private static Color Lit(int r, int g, int b, float brightness)
        {
            if (brightness > 1f) brightness = 1f; else if (brightness < 0f) brightness = 0f;
            return new Color((byte)Math.Min(255f, r * brightness), (byte)Math.Min(255f, g * brightness), (byte)Math.Min(255f, b * brightness));
        }

        private static Color Lit(Color c, float brightness)
        {
            return Lit(c.R, c.G, c.B, brightness);
        }

        /// <summary>Scales a colour's RGB by a factor that may exceed 1 (channels clamp at 255).</summary>
        private static Color Scale(Color c, float f, float brightness)
        {
            return Lit((int)(c.R * f), (int)(c.G * f), (int)(c.B * f), brightness);
        }

        private static void Rect(SpriteBatch sb, Texture2D pixel, int x, int y, int w, int h, Color c)
        {
            sb.Draw(pixel, new Rectangle(x, y, w, h), c);
        }

        private static float Phase(int hash)
        {
            return (hash & 0xFF) / 255f * MathHelper.TwoPi;
        }

        private static int ClampInt(float v, int lo, int hi)
        {
            int i = (int)v;
            if (i < lo) return lo;
            if (i > hi) return hi;
            return i;
        }

        // =========================================================
        //  GRASS
        // =========================================================

        /// <summary>Biome-blended base green for a column (gen may be null: returns a neutral meadow green).</summary>
        public static Color GrassGreen(WorldGenerator gen, int x)
        {
            if (gen == null) return DefaultGrass;
            return gen.GetBiomeGrassColor(x);
        }

        /// <summary>Living top of a Grass block: a 3 px strip with a ragged underside and two tufts poking above the ground line.</summary>
        public static void DrawGrassTop(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, Color baseGreen)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);

            float t = ((h >> 16) & 0xFF) / 255f;
            Color strip = Lit(
                (int)MathHelper.Lerp(baseGreen.R * 0.92f, baseGreen.R * 1.12f, t),
                (int)MathHelper.Lerp(baseGreen.G * 0.92f, baseGreen.G * 1.10f, t),
                (int)MathHelper.Lerp(baseGreen.B * 0.92f, baseGreen.B * 1.12f, t), brightness);
            Color dark = Scale(baseGreen, 0.72f, brightness);

            Rect(sb, pixel, x0, y0, tileSize, 3, strip);
            // Ragged underside: a darker line broken by two roots reaching into the soil
            Rect(sb, pixel, x0, y0 + 3, tileSize, 1, dark);
            Rect(sb, pixel, x0 + 2 + ((h >> 20) % 5), y0 + 4, 1, 1, dark);
            Rect(sb, pixel, x0 + 9 + ((h >> 23) % 5), y0 + 4, 1, 1, dark);
            // Tufts above the ground line
            Rect(sb, pixel, x0 + 3 + ((h >> 4) % 5), y0 - 2, 1, 2, strip);
            Rect(sb, pixel, x0 + 9 + ((h >> 7) % 5), y0 - 1, 1, 1, strip);
        }

        /// <summary>3-6 blades of varied height and colour; bottom halves anchored, tips sway with wind and player bend; some carry a seed head.</summary>
        public static void DrawTallGrass(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, float wind, float bend, float globalTime, Color baseGreen)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            float sway = (float)Math.Sin(globalTime * 2.5f + Phase(h)) * wind * 1.2f + wind * 2.2f;
            if (sway > 7f) sway = 7f; else if (sway < -7f) sway = -7f;
            int baseShift = (int)(bend * 0.25f);

            int count = 3 + ((h >> 9) & 3);
            int tallestTipX = 0, tallestTop = int.MaxValue;

            for (int bi = 0; bi < count; bi++)
            {
                int bHash = TileVariant.Hash(x + bi * 31, y);
                int bHeight = 6 + (bHash & 7);
                int bx = x0 + 1 + (bi * 12) / (count - 1) + ((bHash >> 3) & 1);
                int by = y0 + (tileSize - bHeight);

                float v = 0.80f + ((bHash >> 5) & 0x1F) / 31f * 0.35f;
                Color blade = Scale(baseGreen, v, brightness);

                int baseH = bHeight / 2;
                int tipH = bHeight - baseH;
                int tipX = bx + (int)Math.Round(sway * (0.7f + bi * 0.15f) + bend);

                Rect(sb, pixel, bx + baseShift, by + tipH, 2, baseH, blade);
                Rect(sb, pixel, tipX, by, 2, tipH, blade);

                if (by < tallestTop) { tallestTop = by; tallestTipX = tipX; }
            }

            if ((h & 3) == 0)
                Rect(sb, pixel, tallestTipX, tallestTop - 1, 2, 2, Lit(SeedHead, brightness));
        }

        // =========================================================
        //  FLOWERS
        // =========================================================

        /// <summary>Eight colours, three head shapes, an optional second bloom, a leaf, and a head that nods in the wind.</summary>
        public static void DrawFlower(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, float wind, float bend, float globalTime)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            Color head = Lit(FlowerPalette[h & 7], brightness);
            Color stem = Lit(StemGreen, brightness);
            Color leaf = Lit(LeafGreen, brightness);
            int shape = (h >> 3) % 3;

            int hs = ClampInt((float)Math.Sin(globalTime * 2.5f + Phase(h)) * wind * 1.5f + wind * 1.0f + bend, -4, 4);
            int stemTop = (shape == 2) ? y0 + 4 : y0 + 6;

            // Stem: anchored lower half, upper half follows the head
            int stemH = (y0 + 16) - stemTop;
            int lowerH = stemH / 2;
            Rect(sb, pixel, x0 + 7, y0 + 16 - lowerH, 2, lowerH, stem);
            Rect(sb, pixel, x0 + 7 + hs / 2, stemTop, 2, stemH - lowerH, stem);

            // Leaf on the lower stem
            if (((h >> 6) & 1) == 0) Rect(sb, pixel, x0 + 9, y0 + 10, 3, 2, leaf);
            else Rect(sb, pixel, x0 + 4, y0 + 11, 3, 2, leaf);

            // Head
            if (shape == 0)
            {
                Rect(sb, pixel, x0 + 5 + hs, y0 + 3, 6, 4, head);
                Rect(sb, pixel, x0 + 6 + hs, y0 + 3, 2, 1, Scale(head, 1.35f, 1f));
            }
            else if (shape == 1)
            {
                Rect(sb, pixel, x0 + 5 + hs, y0 + 4, 6, 2, head);
                Rect(sb, pixel, x0 + 7 + hs, y0 + 2, 2, 6, head);
                Rect(sb, pixel, x0 + 7 + hs, y0 + 4, 2, 2, Lit(DaisyCentre, brightness));
            }
            else
            {
                Rect(sb, pixel, x0 + 6 + hs, y0 + 2, 4, 5, head);
                Rect(sb, pixel, x0 + 7 + hs, y0 + 2, 2, 2, Scale(head, 0.7f, 1f));
            }

            // Companion bloom
            if (h % 3 == 0)
            {
                Color head2 = Lit(FlowerPalette[(h + 1) & 7], brightness);
                int hs2 = (hs * 7) / 10;
                Rect(sb, pixel, x0 + 12, y0 + 10, 2, 6, stem);
                Rect(sb, pixel, x0 + 11 + hs2, y0 + 7, 4, 3, head2);
            }
        }

        // =========================================================
        //  SAPLING
        // =========================================================

        /// <summary>A planted acorn growing into a shoot: stem height, leaf nubs and a mini canopy follow growth01 (0..1).</summary>
        public static void DrawSapling(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, float wind, float growth01)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            if (growth01 < 0f) growth01 = 0f; else if (growth01 > 1f) growth01 = 1f;

            int height = 5 + (int)(6f * growth01);
            int top = y0 + tileSize - height;
            int lean = ClampInt((float)Math.Round(wind * 2.5f), -2, 2);
            Color stem = Lit(70, 110, 40, brightness);
            Color nub = Lit(60, 150, 50, brightness);

            // Stem: anchored lower part, leaning upper part
            int lowerH = height * 3 / 5;
            Rect(sb, pixel, x0 + 6, y0 + tileSize - lowerH, 4, lowerH, stem);
            Rect(sb, pixel, x0 + 6 + lean, top, 4, height - lowerH, stem);

            // The acorn husk is still visible at the base early on
            if (growth01 < 0.5f)
            {
                Rect(sb, pixel, x0 + 5, y0 + 13, 6, 3, Lit(120, 80, 35, brightness));
                Rect(sb, pixel, x0 + 5, y0 + 12, 6, 1, Lit(80, 55, 25, brightness));
            }

            if (growth01 > 0.3f)
            {
                Rect(sb, pixel, x0 + 3 + lean, top + 2, 3, 2, nub);
                Rect(sb, pixel, x0 + 10 + lean, top + 4, 3, 2, nub);
            }
            if (growth01 > 0.8f)
                Rect(sb, pixel, x0 + 5 + lean, top - 2, 6, 3, Lit(TileVariant.LeafTint(x, y), brightness));
        }

        // =========================================================
        //  CLUTTER
        // =========================================================

        /// <summary>Three stacked leaf blobs in the canopy tint of the area, swaying as one, with 0-2 berries.</summary>
        public static void DrawBush(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, float wind, float globalTime)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            Color tint = TileVariant.LeafTint(x, y);
            int off = (int)Math.Round(Math.Sin(globalTime * 1.5f + Phase(h)) * wind * 3f);

            Rect(sb, pixel, x0 + 1 + off / 2, y0 + 6, 14, 10, Scale(tint, 0.9f, brightness));
            Rect(sb, pixel, x0 + 3 + off, y0 + 2, 10, 6, Lit(tint, brightness));
            Rect(sb, pixel, x0 + 6 + off, y0 + 0, 6, 3, Scale(tint, 1.1f, brightness));
            Rect(sb, pixel, x0 + 4 + off, y0 + 3, 3, 1, Scale(tint, 1.25f, brightness)); // highlight
            Rect(sb, pixel, x0 + 7, y0 + 14, 2, 2, Lit(WoodDark, brightness));            // stub of stem

            int berries = h % 3;
            Color berry = Lit(BerryRed, brightness);
            for (int i = 0; i < berries; i++)
                Rect(sb, pixel, x0 + 3 + ((h >> (4 + i * 3)) % 10), y0 + 5 + ((h >> (5 + i * 3)) % 7), 2, 2, berry);
        }

        /// <summary>Two or three small stones resting on the ground line.</summary>
        public static void DrawPebble(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            Rect(sb, pixel, x0 + 3, y0 + 15, 10, 1, Lit(70, 70, 75, brightness));       // ground shadow
            Rect(sb, pixel, x0 + 3, y0 + 12, 5, 4, Lit(105, 105, 110, brightness));
            Rect(sb, pixel, x0 + 9, y0 + 13, 4, 3, Lit(88, 88, 94, brightness));
            Rect(sb, pixel, x0 + 4, y0 + 12, 1, 1, Lit(140, 140, 146, brightness));
            if ((h & 1) == 0) Rect(sb, pixel, x0 + 1, y0 + 14, 3, 2, Lit(96, 96, 102, brightness));
        }

        /// <summary>Three thin reeds rising above the tile with cattail heads, tips swaying in the wind.</summary>
        public static void DrawReed(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness, float wind, float globalTime)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            float sway = (float)Math.Sin(globalTime * 2.0f + Phase(h)) * wind * 2f + wind * 1.5f;
            int tip = ClampInt(sway * 1.2f, -5, 5);
            Color c1 = Lit(110, 150, 60, brightness);
            Color c2 = Lit(95, 135, 55, brightness);
            Color headColor = Lit(100, 65, 35, brightness);

            // (x offset, height, colour index, has head)
            DrawReedStem(sb, pixel, x0 + 5, y0, 18, tip, c1, headColor, true);
            DrawReedStem(sb, pixel, x0 + 8, y0, 22 + (h & 1), tip, c2, headColor, true);
            DrawReedStem(sb, pixel, x0 + 11, y0, 16, tip, c1, headColor, false);
        }

        private static void DrawReedStem(SpriteBatch sb, Texture2D pixel, int sx, int y0, int height, int tip, Color c, Color headColor, bool head)
        {
            int top = y0 + 16 - height;
            int lowerH = height / 2;
            Rect(sb, pixel, sx, y0 + 16 - lowerH, 1, lowerH, c);
            Rect(sb, pixel, sx + tip, top, 1, height - lowerH, c);
            if (head) Rect(sb, pixel, sx + tip - 1, top, 3, 4, headColor);
        }

        /// <summary>One vine segment: a 2 px stem with leaf nubs; the free-hanging tip segment sways.</summary>
        public static void DrawVine(SpriteBatch sb, Texture2D pixel, World world, int x, int y, int tileSize, float brightness, float wind, float globalTime)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            float shade = TileVariant.Shade(x, y);
            Color stem = Lit((int)(40 * shade), (int)(110 * shade), (int)(40 * shade), brightness);
            Color nub = Lit(50, 130, 45, brightness);
            bool isTip = world.GetTile(x, y + 1) != BlockID.Vine;
            int sway = isTip ? (int)Math.Round(Math.Sin(globalTime * 1.8f + Phase(h)) * wind * 3f) : 0;

            Rect(sb, pixel, x0 + 7, y0, 2, 8, stem);
            Rect(sb, pixel, x0 + 7 + sway, y0 + 8, 2, 8, stem);
            int upperNubY = y0 + 3 + (h % 5);
            Rect(sb, pixel, x0 + 9, upperNubY, 3, 2, nub);
            Rect(sb, pixel, x0 + 4 + sway, y0 + 9 + ((h >> 3) % 5), 3, 2, nub);
            if (isTip) Rect(sb, pixel, x0 + 7 + sway, y0 + 16, 2, 2, nub); // curling tip
        }

        /// <summary>Bioluminescent cave fungus: pale stem, blue-teal cap with spots, sometimes a twin.</summary>
        public static void DrawMushroom(SpriteBatch sb, Texture2D pixel, int x, int y, int tileSize, float brightness)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            // Fungus is self-lit: never darker than its own glow
            float b = brightness < 0.5f ? 0.5f : brightness;

            Rect(sb, pixel, x0 + 7, y0 + 11, 2, 5, Lit(FungusStem, b));
            Rect(sb, pixel, x0 + 4, y0 + 8, 8, 3, Lit(FungusCap, b));
            Rect(sb, pixel, x0 + 6, y0 + 7, 4, 1, Lit(FungusCapTop, b));
            Rect(sb, pixel, x0 + 5, y0 + 9, 1, 1, Lit(FungusSpot, b));
            Rect(sb, pixel, x0 + 9, y0 + 8, 1, 1, Lit(FungusSpot, b));
            if (h % 3 == 0)
            {
                Rect(sb, pixel, x0 + 12, y0 + 13, 1, 3, Lit(FungusStem, b));
                Rect(sb, pixel, x0 + 10, y0 + 11, 5, 2, Lit(FungusCap, b));
            }
        }

        /// <summary>Draws any IsDecor block (TallGrass, Flower, Acorn, Bush, Pebble, Reed, Vine, Mushroom).</summary>
        public static void DrawDecor(SpriteBatch sb, Texture2D pixel, int blockId, int x, int y, int tileSize, float brightness,
            float wind, float bend, float globalTime, World world, float saplingGrowth01, Color baseGreen)
        {
            switch (blockId)
            {
                case BlockID.TallGrass: DrawTallGrass(sb, pixel, x, y, tileSize, brightness, wind, bend, globalTime, baseGreen); break;
                case BlockID.Flower: DrawFlower(sb, pixel, x, y, tileSize, brightness, wind, bend, globalTime); break;
                case BlockID.Acorn: DrawSapling(sb, pixel, x, y, tileSize, brightness, wind, saplingGrowth01); break;
                case BlockID.Bush: DrawBush(sb, pixel, x, y, tileSize, brightness, wind, globalTime); break;
                case BlockID.Pebble: DrawPebble(sb, pixel, x, y, tileSize, brightness); break;
                case BlockID.Reed: DrawReed(sb, pixel, x, y, tileSize, brightness, wind, globalTime); break;
                case BlockID.Vine: DrawVine(sb, pixel, world, x, y, tileSize, brightness, wind, globalTime); break;
                case BlockID.Mushroom: DrawMushroom(sb, pixel, x, y, tileSize, brightness); break;
            }
        }

        // =========================================================
        //  TREES
        // =========================================================

        /// <summary>Bark lines, knots, root flares on the lowest trunk tile and branch stubs with leaf tufts. Draw after the trunk body.</summary>
        public static void DrawTrunkDetails(SpriteBatch sb, Texture2D pixel, World world, int x, int y, int tileSize, float brightness)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            Color dark = Lit(WoodDark, brightness);
            Color light = Lit(WoodLight, brightness);
            Color bark = Lit(WoodBark, brightness);

            // Bark grain
            Rect(sb, pixel, x0 + 2 + (h % 3), y0, 1, tileSize, dark);
            Rect(sb, pixel, x0 + 11 + ((h >> 2) % 3), y0, 1, tileSize, light);
            if (h % 5 == 0) Rect(sb, pixel, x0 + 5 + ((h >> 4) % 6), y0 + 3 + ((h >> 7) % 9), 2, 2, dark);

            // Root flares on the tile that stands on the ground
            if (BlockProperties.IsBlockSolid(world.GetTile(x, y + 1)))
            {
                Rect(sb, pixel, x0 - 2, y0 + 12, 3, 4, bark);
                Rect(sb, pixel, x0 + 15, y0 + 12, 3, 4, bark);
                Rect(sb, pixel, x0 - 3, y0 + 14, 1, 2, dark);
                Rect(sb, pixel, x0 + 18, y0 + 14, 1, 2, dark);
            }

            // Branch stubs into open air
            if ((h & 3) == 0)
            {
                bool left = ((h >> 5) & 1) == 0;
                int side = left ? x - 1 : x + 1;
                if (world.GetTile(side, y) == BlockID.Air)
                {
                    int sx = left ? x0 - 4 : x0 + 16;
                    Rect(sb, pixel, sx, y0 + 5, 4, 2, bark);
                    if ((h & 7) == 0)
                    {
                        int tx = left ? x0 - 6 : x0 + 19;
                        Rect(sb, pixel, tx, y0 + 3, 3, 3, Lit(TileVariant.LeafTint(x, y), brightness));
                    }
                }
            }
        }

        // =========================================================
        //  CAVES
        // =========================================================

        /// <summary>
        /// Moss on dark underground Stone/Dirt: strips on faces that touch open air, plus hanging fronds under ledges.
        /// All gating (depth, light, density) happens inside, so call it for any Stone or Dirt tile.
        /// </summary>
        public static void DrawMoss(SpriteBatch sb, Texture2D pixel, World world, int x, int y, int tileSize, float brightness)
        {
            int h = TileVariant.Hash(x, y);
            if (h % 3 != 0) return;
            int tile = world.GetTile(x, y);
            if (tile != BlockID.Stone && tile != BlockID.Dirt) return;
            if (!world.IsBelowSurface(x, y)) return;
            if (world.GetLight(x, y) > 9) return;

            int x0 = x * tileSize, y0 = y * tileSize;
            float v = 0.85f + ((h >> 8) & 0xF) / 15f * 0.3f;
            Color moss = Scale(MossGreen, v, brightness);
            Color tuft = Scale(MossLight, v, brightness);

            if (!BlockProperties.IsBlockOpaque(world.GetTile(x, y - 1)))
            {
                Rect(sb, pixel, x0, y0, tileSize, 2, moss);
                Rect(sb, pixel, x0 + 3 + ((h >> 12) % 9), y0 + 2, 2, 2, tuft);
            }
            if (!BlockProperties.IsBlockOpaque(world.GetTile(x - 1, y)))
            {
                Rect(sb, pixel, x0, y0, 2, tileSize, moss);
                Rect(sb, pixel, x0 + 2, y0 + 3 + ((h >> 16) % 9), 2, 2, tuft);
            }
            if (!BlockProperties.IsBlockOpaque(world.GetTile(x + 1, y)))
            {
                Rect(sb, pixel, x0 + 14, y0, 2, tileSize, moss);
                Rect(sb, pixel, x0 + 12, y0 + 3 + ((h >> 20) % 9), 2, 2, tuft);
            }
            if (h % 5 == 0 && !BlockProperties.IsBlockOpaque(world.GetTile(x, y + 1)))
            {
                Color frond = Scale(MossDark, v, brightness);
                Rect(sb, pixel, x0 + 3, y0 + 14, 1, 5, frond);
                Rect(sb, pixel, x0 + 8, y0 + 14, 1, 6, frond);
                Rect(sb, pixel, x0 + 12, y0 + 14, 1, 4, frond);
            }
        }

        /// <summary>Emissive pass for a Mushroom tile: bright cap plus a soft halo. Call INSIDE an additive SpriteBatch.</summary>
        public static void DrawMushroomGlow(SpriteBatch sb, Texture2D pixel, Texture2D circle, int x, int y, int tileSize)
        {
            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            Rect(sb, pixel, x0 + 4, y0 + 8, 8, 3, FungusGlow * 0.45f);
            Rect(sb, pixel, x0 + 6, y0 + 7, 4, 1, FungusGlow * 0.6f);
            if (h % 3 == 0) Rect(sb, pixel, x0 + 10, y0 + 11, 5, 2, FungusGlow * 0.35f);
            DrawUtil.DrawCircle(sb, circle, x0 + 8, y0 + 9, 14f, FungusGlow * 0.18f);
            DrawUtil.DrawCircle(sb, circle, x0 + 8, y0 + 9, 6f, FungusGlow * 0.15f);
        }

        /// <summary>
        /// Earthen/rock wall behind a non-opaque tile that lies below the natural surface. Not multiplied by light:
        /// the renderer's darkness overlay does that. Bevels make the wall read as recessed behind solid neighbours.
        /// </summary>
        public static void DrawBackwall(SpriteBatch sb, Texture2D pixel, World world, int x, int y, int tileSize, bool drawBevels)
        {
            DrawBackwall(sb, pixel, world, x, y, tileSize, drawBevels, 1f);
        }

        /// <summary>Backwall lit by the tile's own light (0..1); the renderer no longer films it afterwards.</summary>
        public static void DrawBackwall(SpriteBatch sb, Texture2D pixel, World world, int x, int y, int tileSize, bool drawBevels, float brightness)
        {
            if (brightness <= 0.001f) return;   // pitch black: nothing to see, nothing to draw
            int depth = y - world.GetSurfaceHeight(x);
            if (depth <= 0) return;

            int x0 = x * tileSize, y0 = y * tileSize;
            int h = TileVariant.Hash(x, y);
            int tl = world.GetTile(x - 1, y), tr = world.GetTile(x + 1, y);
            int tu = world.GetTile(x, y - 1), td = world.GetTile(x, y + 1);
            // Depth gives the nominal soil/rock transition; a rocky neighbour overrides it so highland
            // columns with a thin (or absent) dirt layer get a stone wall behind their stone.
            float t = MathHelper.Clamp((depth - (GameConfig.WorldGen.DirtLayerDepth - 2)) / 4f, 0f, 1f);
            if (IsRock(tl) || IsRock(tr) || IsRock(tu) || IsRock(td)) t = 1f;
            Color wall = Color.Lerp(BackwallDirt, BackwallStone, t);
            float shade = 0.9f + (h & 0xFF) / 255f * 0.1f;
            Rect(sb, pixel, x0, y0, tileSize, tileSize, Lit(wall, 0.6f * shade * brightness));

            if (!drawBevels) return;
            if (h % 7 == 0)
                Rect(sb, pixel, x0 + ((h >> 8) % 13), y0 + ((h >> 12) % 13), 2, 2, Lit(wall, 0.48f * shade * brightness));
            if (BlockProperties.IsBlockOpaque(tl)) Rect(sb, pixel, x0, y0, 3, tileSize, Color.Black * 0.27f);
            if (BlockProperties.IsBlockOpaque(tr)) Rect(sb, pixel, x0 + 13, y0, 3, tileSize, Color.Black * 0.20f);
            if (BlockProperties.IsBlockOpaque(tu)) Rect(sb, pixel, x0, y0, tileSize, 3, Color.Black * 0.35f);
            if (BlockProperties.IsBlockOpaque(td)) Rect(sb, pixel, x0, y0 + 14, tileSize, 2, Color.Black * 0.16f);
        }

        private static bool IsRock(int tile)
        {
            return tile == BlockID.Stone || tile == BlockID.Copper || tile == BlockID.Iron;
        }
    }
}
