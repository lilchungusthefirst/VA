using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace VALockedCabin
{
    /// <summary>
    /// Original 5 x 7 bitmap alphabet drawn as solid square quads: no font asset,
    /// signed-distance field, filtering or smooth glyph edges. Works on overlay
    /// and world-space Canvases. A pixelSize of 2 produces 10 x 14 glyphs.
    /// </summary>
    [AddComponentMenu("VA/Locked Cabin/Pixel Text")]
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class CabinPixelText : MaskableGraphic
    {
        [SerializeField, TextArea] private string content = "";
        [SerializeField, Min(1)] private int glyphPixelSize = 1;
        [SerializeField] private TextAnchor textAlignment = TextAnchor.MiddleCenter;
        [SerializeField] private bool wordWrap;
        [SerializeField, Min(0)] private int lineGap = 3;
        [SerializeField] private bool drawShadow = true;
        [SerializeField] private Color shadowInk = new Color32(0, 0, 0, 230);

        public string text { get => content; set { value = value ?? ""; if (content == value) return; content = value; SetVerticesDirty(); } }
        public int pixelSize { get => glyphPixelSize; set { value = Mathf.Max(1, value); if (glyphPixelSize == value) return; glyphPixelSize = value; SetVerticesDirty(); } }
        public TextAnchor alignment { get => textAlignment; set { textAlignment = value; SetVerticesDirty(); } }
        public bool wrap { get => wordWrap; set { wordWrap = value; SetVerticesDirty(); } }
        public int lineSpacing { get => lineGap; set { lineGap = Mathf.Max(0, value); SetVerticesDirty(); } }
        public bool shadow { get => drawShadow; set { drawShadow = value; SetVerticesDirty(); } }
        public Color shadowColor { get => shadowInk; set { shadowInk = value; SetVerticesDirty(); } }

        // Five columns, seven rows. Bit 4 is the leftmost pixel; shapes are authored here.
        private static readonly Dictionary<char, byte[]> Alphabet = new Dictionary<char, byte[]>
        {
            {'A', new byte[]{14,17,17,31,17,17,17}}, {'B', new byte[]{30,17,17,30,17,17,30}},
            {'C', new byte[]{14,17,16,16,16,17,14}}, {'D', new byte[]{30,17,17,17,17,17,30}},
            {'E', new byte[]{31,16,16,30,16,16,31}}, {'F', new byte[]{31,16,16,30,16,16,16}},
            {'G', new byte[]{14,17,16,23,17,17,15}}, {'H', new byte[]{17,17,17,31,17,17,17}},
            {'I', new byte[]{31,4,4,4,4,4,31}}, {'J', new byte[]{7,2,2,2,18,18,12}},
            {'K', new byte[]{17,18,20,24,20,18,17}}, {'L', new byte[]{16,16,16,16,16,16,31}},
            {'M', new byte[]{17,27,21,21,17,17,17}}, {'N', new byte[]{17,25,25,21,19,19,17}},
            {'O', new byte[]{14,17,17,17,17,17,14}}, {'P', new byte[]{30,17,17,30,16,16,16}},
            {'Q', new byte[]{14,17,17,17,21,18,13}}, {'R', new byte[]{30,17,17,30,20,18,17}},
            {'S', new byte[]{15,16,16,14,1,1,30}}, {'T', new byte[]{31,4,4,4,4,4,4}},
            {'U', new byte[]{17,17,17,17,17,17,14}}, {'V', new byte[]{17,17,17,17,17,10,4}},
            {'W', new byte[]{17,17,17,21,21,27,17}}, {'X', new byte[]{17,17,10,4,10,17,17}},
            {'Y', new byte[]{17,17,10,4,4,4,4}}, {'Z', new byte[]{31,1,2,4,8,16,31}},
            {'0', new byte[]{14,17,17,17,17,17,14}}, {'1', new byte[]{4,12,4,4,4,4,14}},
            {'2', new byte[]{14,17,1,2,4,8,31}}, {'3', new byte[]{30,1,1,14,1,1,30}},
            {'4', new byte[]{2,6,10,18,31,2,2}}, {'5', new byte[]{31,16,16,30,1,1,30}},
            {'6', new byte[]{14,16,16,30,17,17,14}}, {'7', new byte[]{31,1,2,4,8,8,8}},
            {'8', new byte[]{14,17,17,14,17,17,14}}, {'9', new byte[]{14,17,17,15,1,1,14}},
            {' ', new byte[]{0,0,0,0,0,0,0}}, {'+', new byte[]{0,4,4,31,4,4,0}},
            {'-', new byte[]{0,0,0,31,0,0,0}}, {'/', new byte[]{1,2,2,4,8,8,16}},
            {'\\', new byte[]{16,8,8,4,2,2,1}}, {'[', new byte[]{14,8,8,8,8,8,14}},
            {']', new byte[]{14,2,2,2,2,2,14}}, {'(', new byte[]{2,4,8,8,8,4,2}},
            {')', new byte[]{8,4,2,2,2,4,8}}, {'.', new byte[]{0,0,0,0,0,6,6}},
            {',', new byte[]{0,0,0,0,6,6,4}}, {':', new byte[]{0,6,6,0,6,6,0}},
            {';', new byte[]{0,6,6,0,6,6,4}}, {'!', new byte[]{4,4,4,4,4,0,4}},
            {'?', new byte[]{14,17,1,2,4,0,4}}, {'|', new byte[]{4,4,4,4,4,4,4}},
            {'\'', new byte[]{4,4,8,0,0,0,0}}, {'"', new byte[]{10,10,10,0,0,0,0}},
            {'=', new byte[]{0,31,0,31,0,0,0}}, {'_', new byte[]{0,0,0,0,0,0,31}},
            {'<', new byte[]{2,4,8,16,8,4,2}}, {'>', new byte[]{8,4,2,1,2,4,8}},
            {'%', new byte[]{25,25,2,4,8,19,19}}, {'#', new byte[]{10,31,10,10,31,10,0}},
            {'*', new byte[]{0,21,14,31,14,21,0}}
        };

        /// <summary>Read one authored glyph pixel for point-sampled world-page textures.</summary>
        public static bool GlyphPixel(char character, int column, int row)
        {
            if (column < 0 || column > 4 || row < 0 || row > 6) return false;
            character = char.ToUpperInvariant(character);
            if (!Alphabet.TryGetValue(character, out byte[] glyph)) glyph = Alphabet['?'];
            return (glyph[row] & (1 << (4 - column))) != 0;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (string.IsNullOrEmpty(content)) return;
            Rect rect = rectTransform.rect;
            int unit = Mathf.Max(1, glyphPixelSize);
            int maxColumns = Mathf.Max(1, Mathf.FloorToInt((rect.width + unit) / (6 * unit)));
            List<string> lines = Lines(content, wordWrap ? maxColumns : int.MaxValue);
            int height = lines.Count * 7 * unit + Mathf.Max(0, lines.Count - 1) * lineGap * unit;
            int align = (int)textAlignment;
            int horizontal = align % 3;
            int vertical = align / 3;
            float top = vertical == 0 ? rect.yMax : vertical == 1 ? rect.center.y + height * .5f : rect.yMin + height;
            top = Mathf.Round(top);
            if (drawShadow) Draw(mesh, lines, rect, unit, horizontal, top, new Vector2(unit, -unit), shadowInk);
            Draw(mesh, lines, rect, unit, horizontal, top, Vector2.zero, color);
        }

        private void Draw(VertexHelper mesh, List<string> lines, Rect rect, int unit, int horizontal, float top, Vector2 offset, Color ink)
        {
            Color32 tint = ink;
            for (int row = 0; row < lines.Count; row++)
            {
                string line = lines[row];
                float width = Mathf.Max(0, line.Length * 6 - 1) * unit;
                float start = horizontal == 0 ? rect.xMin : horizontal == 1 ? rect.center.x - width * .5f : rect.xMax - width;
                start = Mathf.Round(start);
                float lineTop = top - row * (7 + lineGap) * unit;
                for (int letter = 0; letter < line.Length; letter++)
                {
                    if (!Alphabet.TryGetValue(line[letter], out byte[] glyph)) glyph = Alphabet['?'];
                    for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                    {
                        if ((glyph[y] & (1 << (4 - x))) == 0) continue;
                        float left = start + letter * 6 * unit + x * unit + offset.x;
                        float bottom = lineTop - (y + 1) * unit + offset.y;
                        // Keep world-space pages and small UI fields inside their assigned rectangle.
                        float x0 = Mathf.Max(rect.xMin, left), x1 = Mathf.Min(rect.xMax, left + unit);
                        float y0 = Mathf.Max(rect.yMin, bottom), y1 = Mathf.Min(rect.yMax, bottom + unit);
                        if (x1 <= x0 || y1 <= y0) continue;
                        if (mesh.currentVertCount > 64000) return;
                        int index = mesh.currentVertCount;
                        mesh.AddVert(new Vector3(x0, y0), tint, Vector2.zero);
                        mesh.AddVert(new Vector3(x0, y1), tint, Vector2.zero);
                        mesh.AddVert(new Vector3(x1, y1), tint, Vector2.zero);
                        mesh.AddVert(new Vector3(x1, y0), tint, Vector2.zero);
                        mesh.AddTriangle(index, index + 1, index + 2);
                        mesh.AddTriangle(index + 2, index + 3, index);
                    }
                }
            }
        }

        private static List<string> Lines(string value, int width)
        {
            string normalized = value.ToUpperInvariant().Replace("\r", "").Replace('\t', ' ').Replace('\u2013', '-').Replace('\u2014', '-').Replace('\u2019', '\'');
            var result = new List<string>();
            foreach (string paragraph in normalized.Split('\n'))
            {
                string remaining = paragraph;
                while (remaining.Length > width)
                {
                    int space = remaining.LastIndexOf(' ', width - 1, width);
                    int cut = space > 0 ? space : width;
                    result.Add(remaining.Substring(0, cut));
                    remaining = remaining.Substring(cut).TrimStart(' ');
                }
                result.Add(remaining);
            }
            return result;
        }
    }
}
