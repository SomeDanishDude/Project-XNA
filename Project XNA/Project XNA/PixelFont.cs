using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public static class PixelFont
    {
        public const int CharW = 5;
        public const int CharH = 7;

        public static readonly bool[][] DigitPatterns = new bool[][] {
            new bool[] { // 0
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,true,true,
                true,false,true,false,true,
                true,true,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 1
                false,false,true,false,false,
                false,true,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,true,true,true,false },
            new bool[] { // 2
                false,true,true,true,false,
                true,false,false,false,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,true,false,false,false,
                true,true,true,true,true },
            new bool[] { // 3
                false,true,true,true,false,
                true,false,false,false,true,
                false,false,false,false,true,
                false,false,true,true,false,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 4
                false,false,false,true,false,
                false,false,true,true,false,
                false,true,false,true,false,
                true,false,false,true,false,
                true,true,true,true,true,
                false,false,false,true,false,
                false,false,false,true,false },
            new bool[] { // 5
                true,true,true,true,true,
                true,false,false,false,false,
                true,true,true,true,false,
                false,false,false,false,true,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 6
                false,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 7
                true,true,true,true,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false },
            new bool[] { // 8
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false },
            new bool[] { // 9
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,true,
                false,false,false,false,true,
                false,false,false,false,true,
                false,true,true,true,false }
        };

        public static readonly Dictionary<char, bool[]> LetterPatterns = new Dictionary<char, bool[]>()
        {
            {'A', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'B', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false }},
            {'C', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'D', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false }},
            {'E', new bool[] {
                true,true,true,true,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
            {'F', new bool[] {
                true,true,true,true,true,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false }},
            {'G', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                true,false,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'H', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'I', new bool[] {
                false,true,true,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,true,true,true,false }},
            {'J', new bool[] {
                false,false,true,true,true,
                false,false,false,true,false,
                false,false,false,true,false,
                false,false,false,true,false,
                false,false,false,true,false,
                true,false,false,true,false,
                false,true,true,false,false }},
            {'K', new bool[] {
                true,false,false,false,true,
                true,false,false,true,false,
                true,false,true,false,false,
                true,true,false,false,false,
                true,false,true,false,false,
                true,false,false,true,false,
                true,false,false,false,true }},
            {'L', new bool[] {
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
            {'M', new bool[] {
                true,false,false,false,true,
                true,true,false,true,true,
                true,false,true,false,true,
                true,false,true,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'N', new bool[] {
                true,false,false,false,true,
                true,true,false,false,true,
                true,false,true,false,true,
                true,false,false,true,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'O', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'P', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,false,false,false,
                true,false,false,false,false,
                true,false,false,false,false }},
            {'Q', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,true,false,true,
                true,false,false,true,false,
                false,true,true,false,true }},
            {'R', new bool[] {
                true,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,true,
                true,true,true,true,false,
                true,false,true,false,false,
                true,false,false,true,false,
                true,false,false,false,true }},
            {'S', new bool[] {
                false,true,true,true,false,
                true,false,false,false,true,
                true,false,false,false,false,
                false,true,true,true,false,
                false,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'T', new bool[] {
                true,true,true,true,true,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false }},
            {'U', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,true,true,false }},
            {'V', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,true,false,true,false,
                false,false,true,false,false }},
            {'W', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,false,false,true,
                true,false,true,false,true,
                true,false,true,false,true,
                true,true,false,true,true,
                true,false,false,false,true }},
            {'X', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,false,true,false,false,
                false,true,false,true,false,
                true,false,false,false,true,
                true,false,false,false,true }},
            {'Y', new bool[] {
                true,false,false,false,true,
                true,false,false,false,true,
                false,true,false,true,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false,
                false,false,true,false,false }},
            {'Z', new bool[] {
                true,true,true,true,true,
                false,false,false,false,true,
                false,false,false,true,false,
                false,false,true,false,false,
                false,true,false,false,false,
                true,false,false,false,false,
                true,true,true,true,true }},
        };

        /// <summary>
        /// Draw a text string using the pixel font. Supports 0-9, A-Z, colon, period, dash, space.
        /// </summary>
        public static void DrawText(SpriteBatch sb, Texture2D pixel, string text, int x, int y, int scale, Color color)
        {
            DrawText(sb, pixel, text, x, y, scale, color, Color.Transparent);
        }

        public static void DrawText(SpriteBatch sb, Texture2D pixel, string text, int x, int y, int scale, Color color, Color shadow)
        {
            bool hasShadow = shadow.A > 0;
            string upper = text.ToUpper();

            for (int c = 0; c < upper.Length; c++)
            {
                char ch = upper[c];
                int ox = x + c * (CharW + 1) * scale;

                bool[] pattern = null;
                if (ch >= '0' && ch <= '9')
                    pattern = DigitPatterns[ch - '0'];
                else if (ch >= 'A' && ch <= 'Z')
                    LetterPatterns.TryGetValue(ch, out pattern);
                else if (ch == ':')
                {
                    if (hasShadow)
                    {
                        sb.Draw(pixel, new Rectangle(ox + scale + 1, y + 2 * scale + 1, scale, scale), shadow);
                        sb.Draw(pixel, new Rectangle(ox + scale + 1, y + 4 * scale + 1, scale, scale), shadow);
                    }
                    sb.Draw(pixel, new Rectangle(ox + scale, y + 2 * scale, scale, scale), color);
                    sb.Draw(pixel, new Rectangle(ox + scale, y + 4 * scale, scale, scale), color);
                    continue;
                }
                else if (ch == '.' || ch == ',')
                {
                    if (hasShadow)
                        sb.Draw(pixel, new Rectangle(ox + scale + 1, y + 6 * scale + 1, scale, scale), shadow);
                    sb.Draw(pixel, new Rectangle(ox + scale, y + 6 * scale, scale, scale), color);
                    continue;
                }
                else if (ch == '-')
                {
                    for (int px = 1; px < 4; px++)
                    {
                        if (hasShadow)
                            sb.Draw(pixel, new Rectangle(ox + px * scale + 1, y + 3 * scale + 1, scale, scale), shadow);
                        sb.Draw(pixel, new Rectangle(ox + px * scale, y + 3 * scale, scale, scale), color);
                    }
                    continue;
                }
                else if (ch == '>')
                {
                    // Arrow character for crafting
                    bool[] arrow = new bool[] {
                        true,false,false,false,false,
                        false,true,false,false,false,
                        false,false,true,false,false,
                        false,false,false,true,false,
                        false,false,true,false,false,
                        false,true,false,false,false,
                        true,false,false,false,false };
                    pattern = arrow;
                }
                else
                {
                    continue; // Space or unknown — just skip (gap)
                }

                if (pattern != null)
                {
                    for (int py = 0; py < CharH; py++)
                    {
                        for (int px = 0; px < CharW; px++)
                        {
                            if (pattern[py * CharW + px])
                            {
                                if (hasShadow)
                                    sb.Draw(pixel, new Rectangle(ox + px * scale + 1, y + py * scale + 1, scale, scale), shadow);
                                sb.Draw(pixel, new Rectangle(ox + px * scale, y + py * scale, scale, scale), color);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Returns the pixel width of a string at the given scale.
        /// </summary>
        public static int MeasureText(string text, int scale)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return text.Length * (CharW + 1) * scale - scale;
        }
    }
}
