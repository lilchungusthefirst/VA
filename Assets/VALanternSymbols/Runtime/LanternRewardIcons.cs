using UnityEngine;

namespace VALanternSymbols
{
    /// <summary>Original transparent 32px game icons, shared by exported assets and runtime fallback.</summary>
    public static class LanternRewardIcons
    {
        private static Sprite fuse, wire;
        public static Sprite GetFuse() => fuse != null ? fuse : fuse = MakeSprite(0);
        public static Sprite GetWireSpool() => wire != null ? wire : wire = MakeSprite(1);
        private static Sprite MakeSprite(int index)
        {
            var texture = CreateTexture(index);
            texture.hideFlags = HideFlags.HideAndDontSave;
            var sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * .5f, 32);
            sprite.name = index == 0 ? "Generator Fuse Icon" : "Wire Spool Icon";
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
        public static Texture2D CreateTexture(int rewardIndex)
        {
            var pixels = new Color32[32 * 32];
            if (rewardIndex == 0) DrawFuse(pixels); else DrawSpool(pixels);
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = rewardIndex == 0 ? "Generator Fuse Icon" : "Wire Spool Icon",
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0
            };
            texture.SetPixels32(pixels); texture.Apply(false, false); return texture;
        }
        private static void DrawFuse(Color32[] pixels)
        {
            Color32 outline = new Color32(34, 30, 26, 255), ivory = new Color32(219, 218, 190, 255);
            Color32 white = new Color32(250, 245, 209, 255), ceramicShade = new Color32(141, 155, 144, 255);
            Color32 bronze = new Color32(160, 112, 48, 255), bright = new Color32(239, 192, 92, 255);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float a = ((x - 15.5f) + (y - 15.5f)) * .7071068f;
                float r = ((y - 15.5f) - (x - 15.5f)) * .7071068f;
                float end = Mathf.Max(0, Mathf.Abs(a) - 9);
                if (Mathf.Abs(r) > 5 || end * end / 9 + r * r / 25 > 1 && Mathf.Abs(a) > 9) continue;
                Color32 color = outline;
                if (Mathf.Abs(r) < 4 && Mathf.Abs(a) < 10.6f)
                {
                    if (Mathf.Abs(a) > 6.5f) color = r > 1 ? bright : r < -1.5f ? new Color32(94, 62, 32, 255) : bronze;
                    else color = r > 1.5f ? white : r < -1.7f ? ceramicShade : ivory;
                    if (Mathf.Abs(a) < .7f && r > -1.8f && r < 1.8f) color = new Color32(125, 62, 38, 255);
                }
                pixels[y * 32 + x] = color;
            }
        }
        private static void DrawSpool(Color32[] pixels)
        {
            Color32 outline = new Color32(17, 25, 30, 255), flange = new Color32(38, 66, 82, 255);
            Color32 edge = new Color32(79, 112, 121, 255), copper = new Color32(164, 88, 43, 255);
            Ellipse(pixels, 9, 18, 6, 11, outline); Ellipse(pixels, 9, 18, 5, 10, flange);
            Ellipse(pixels, 8, 20, 3, 7, edge);
            for (int x = 9; x <= 23; x++) for (int y = 6; y <= 26; y++)
            {
                float centre = 18 - (x - 9) * .22f;
                float d = Mathf.Abs(y - centre);
                if (d > 8) continue;
                Color32 color = d > 7 ? outline : x % 3 == 0 ? new Color32(90, 48, 31, 255) : copper;
                if (y > centre + 3 && d < 7 && x % 3 != 0) color = new Color32(228, 151, 73, 255);
                if (y < centre - 3 && d < 7 && x % 3 != 0) color = new Color32(113, 62, 37, 255);
                pixels[y * 32 + x] = color;
            }
            Ellipse(pixels, 23, 15, 6, 11, outline); Ellipse(pixels, 23, 15, 5, 10, flange);
            for (int y = 12; y <= 22; y++) Set(pixels, 21, y, edge);
            Ellipse(pixels, 23, 15, 2, 4, new Color32(166, 114, 59, 255));
            Ellipse(pixels, 23, 15, 1, 3, outline);
            Set(pixels, 24, 3, copper); Set(pixels, 25, 3, copper); Set(pixels, 26, 4, copper); Set(pixels, 27, 5, copper);
        }
        private static void Ellipse(Color32[] pixels, int cx, int cy, int rx, int ry, Color32 color)
        {
            for (int y = cy - ry; y <= cy + ry; y++) for (int x = cx - rx; x <= cx + rx; x++)
                if ((x - cx) * (x - cx) / (float)(rx * rx) + (y - cy) * (y - cy) / (float)(ry * ry) <= 1) Set(pixels, x, y, color);
        }
        private static void Set(Color32[] pixels, int x, int y, Color32 color) { if (x >= 0 && x < 32 && y >= 0 && y < 32) pixels[y * 32 + x] = color; }
    }
}
