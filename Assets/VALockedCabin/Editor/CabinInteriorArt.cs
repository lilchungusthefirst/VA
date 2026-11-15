#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace VALockedCabin.Editor
{
    /// <summary>
    /// Original, deterministic pixel surfaces for the cabin's low-poly props.
    /// Generates only missing assets; existing materials/textures remain untouched.
    /// Mesh authors control per-face UV scale and material assignment.
    /// </summary>
    public static class CabinInteriorArt
    {
        public const string DefaultFolder = "Assets/VALockedCabin/InteriorAssets";
        public static string AssetFolder { get; private set; } = DefaultFolder;

        public static void Initialize(string folder = DefaultFolder)
        {
            folder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder.Replace('\\', '/').TrimEnd('/');
            if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("Interior artwork must be stored under Assets.", nameof(folder));
            string[] pieces = folder.Split('/');
            string current = pieces[0];
            for (int i = 1; i < pieces.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(pieces[i]) || pieces[i] == "." || pieces[i] == ".." || pieces[i].Contains(":"))
                    throw new ArgumentException("Use a normal Assets folder path without parent traversal.", nameof(folder));
                string next = current + "/" + pieces[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, pieces[i]);
                current = next;
            }
            AssetFolder = folder;
        }

        public static UnityEngine.Material Material(string key)
        {
            string canonical = Canonical(key);
            Initialize(AssetFolder);
            string path = AssetFolder + "/Cabin_" + canonical + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
            if (existing != null) return existing;
            string texturePath = AssetFolder + "/Cabin_" + canonical + "_Pixels.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                PixelSurface art = Generate(canonical);
                texture = new Texture2D(art.size, art.size, TextureFormat.RGBA32, false, false);
                texture.name = "Cabin " + canonical + " pixel surface";
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = canonical == "map" || canonical == "poster" || canonical.StartsWith("book", StringComparison.Ordinal)
                    ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                texture.anisoLevel = 0;
                texture.SetPixels32(art.pixels);
                texture.Apply(false, false);
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("Install URP or make the Standard shader available before building cabin art.");
            var material = new UnityEngine.Material(shader) { name = "Cabin " + canonical };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0);
            if (material.HasProperty("_SpecColor")) material.SetColor("_SpecColor", Color.black);
            if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            if (canonical == "ember")
            {
                if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", texture);
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.white * 1.4f);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssetIfDirty(texture);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static string Canonical(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Choose a cabin material key.", nameof(key));
            string value = key.Trim().ToLowerInvariant().Replace("_", "").Replace("-", "").Replace(" ", "");
            switch (value)
            {
                case "planks": case "pine": return "pineplanks";
                case "blanketgreen": return "greenblanket";
                case "blanketred": return "redblanket";
                case "cloth": return "creamcloth";
                case "wood": case "pineplanks": case "wallplaster": case "rugwool":
                case "greenblanket": case "redblanket": case "iron": case "leather":
                case "creamcloth": case "ceramic": case "map": case "poster":
                case "bookspine": case "bookred": case "bookgreen": case "ember": case "frostedglass": return value;
                default: throw new ArgumentException("Unknown cabin material: " + key, nameof(key));
            }
        }

        private static PixelSurface Generate(string key)
        {
            switch (key)
            {
                case "wood": return Timber(false);
                case "pineplanks": return Timber(true);
                case "wallplaster": return Plaster();
                case "rugwool": return Rug();
                case "greenblanket": return Blanket(false);
                case "redblanket": return Blanket(true);
                case "iron": return Iron();
                case "leather": return Leather();
                case "creamcloth": return Cloth();
                case "ceramic": return Ceramic();
                case "map": return Map();
                case "poster": return Poster();
                case "bookred": return Book(1);
                case "bookgreen": return Book(2);
                case "ember": return Embers();
                case "frostedglass": return FrostedGlass();
                default: return Book(0);
            }
        }

        private static Color32 C(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        private static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint v = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(seed * 1274126177);
                v = (v ^ (v >> 13)) * 1274126177u;
                return (int)((v ^ (v >> 16)) & 0x7fffffff);
            }
        }

        private static PixelSurface Timber(bool planks)
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x3b2b20), C(0x503726), C(0x64452f), C(0x795438), C(0x926b46), C(0xaa8155) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int along = planks ? x : y, across = planks ? y : x;
                int wave = (int)Math.Round(Math.Sin(along * .19 + across / 11f) * 1.5);
                int fibre = (across + wave + 64) % 13;
                int shade = 2 + Hash(along / 7, across / 4, 11) % 2;
                if (fibre == 0 || fibre == 1) shade = 1;
                else if (fibre == 5) shade = 4;
                if (planks && (y % 16 == 0 || y % 16 == 15)) shade = 0;
                p.Set(x, y, colors[shade]);
            }
            if (planks)
            {
                for (int row = 0; row < 4; row++)
                {
                    int join = row % 2 == 0 ? 17 : 47;
                    p.Line(join, row * 16 + 1, join, row * 16 + 14, colors[0]);
                    p.Line(0, row * 16 + 2, 63, row * 16 + 2, colors[4]);
                    p.Rect(join + 3, row * 16 + 4, 2, 2, colors[0]);
                    p.Rect(join - 4, row * 16 + 11, 2, 2, colors[0]);
                }
                Knot(p, 33, 39, true, colors);
                Knot(p, 8, 8, true, colors);
            }
            else
            {
                Knot(p, 20, 25, false, colors);
                Knot(p, 48, 53, false, colors);
                p.Line(3, 2, 4, 42, colors[0]);
                p.Line(4, 42, 2, 52, colors[1]);
            }
            return p;
        }

        private static void Knot(PixelSurface p, int cx, int cy, bool horizontal, Color32[] palette)
        {
            for (int y = -8; y <= 8; y++)
            for (int x = -8; x <= 8; x++)
            {
                float dx = x / (horizontal ? 8f : 4f), dy = y / (horizontal ? 4f : 8f);
                float r = dx * dx + dy * dy;
                if (r < .1f) p.Set(cx + x, cy + y, palette[0]);
                else if ((r > .20f && r < .34f) || (r > .65f && r < .82f)) p.Set(cx + x, cy + y, palette[1]);
                else if (r >= .82f && r < 1f) p.Set(cx + x, cy + y, palette[4]);
            }
        }

        private static PixelSurface Plaster()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x95998a), C(0xa9ae9d), C(0xbdc2af), C(0xcbd0bc), C(0xd6d9c7) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int block = Hash(x / 7, y / 6, 42) % 7;
                int tone = block == 0 ? 1 : block < 3 ? 2 : 3;
                if (Hash(x, y, 23) % 83 == 0) tone--;
                if (Hash(x / 2, y / 2, 4) % 37 == 0) tone = 4;
                p.Set(x, y, colors[tone]);
            }
            p.Line(8, 64, 9, 51, colors[1]); p.Line(9, 51, 13, 45, colors[1]);
            p.Line(13, 45, 11, 36, colors[1]); p.Line(13, 45, 20, 42, colors[1]);
            p.Rect(46, 7, 8, 3, colors[1]); p.Rect(49, 5, 7, 3, colors[1]);
            p.Line(43, 10, 56, 10, colors[2]);
            return p;
        }

        private static PixelSurface Rug()
        {
            var p = new PixelSurface(128);
            Color32 red = C(0x783e38), redLight = C(0x874941), navy = C(0x303b45), cream = C(0xc4b68e), gold = C(0xa4874c);
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++) p.Set(x, y, ((x / 2 + y) % 3 == 0) ? redLight : red);
            p.Frame(5, 5, 118, 118, 4, cream);
            p.Frame(10, 10, 108, 108, 4, navy);
            p.Frame(16, 16, 96, 96, 2, gold);
            for (int n = 24; n < 112; n += 16)
            {
                p.Diamond(n, 12, 4, cream); p.Diamond(n, 115, 4, cream);
                p.Diamond(12, n, 4, cream); p.Diamond(115, n, 4, cream);
            }
            p.Diamond(64, 64, 34, navy); p.Diamond(64, 64, 29, gold);
            p.Diamond(64, 64, 24, cream); p.Diamond(64, 64, 18, red);
            p.Diamond(64, 64, 11, navy); p.Diamond(64, 64, 5, cream);
            foreach (Vector2Int corner in new[] { new Vector2Int(31, 31), new Vector2Int(96, 31), new Vector2Int(31, 96), new Vector2Int(96, 96) })
            { p.Diamond(corner.x, corner.y, 8, navy); p.Diamond(corner.x, corner.y, 4, cream); }
            for (int x = 3; x < 126; x += 3)
            {
                int length = 2 + Hash(x, 0, 16) % 5;
                p.Rect(x, 0, 1, length, cream); p.Rect(x, 128 - length, 1, length, cream);
            }
            for (int y = 3; y < 126; y += 4)
            { p.Set(2, y, cream); p.Set(125, y + 1, cream); }
            return p;
        }

        private static PixelSurface Blanket(bool red)
        {
            var p = new PixelSurface(64);
            Color32[] colors = red
                ? new[] { C(0x4c292b), C(0x743c3d), C(0x8d4947), C(0xa35d54), C(0xc5ae86) }
                : new[] { C(0x29392f), C(0x405845), C(0x526c52), C(0x718365), C(0xb5b190) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int tone = 1 + ((x / 2 + y / 2) % 2);
                if ((x + y) % 13 == 0) tone = 3;
                if (y >= 28 && y < 35) tone = 0;
                if (y >= 35 && y < 40) tone = 3;
                if ((y >= 7 && y <= 10) || (y >= 51 && y <= 54)) tone = 4;
                p.Set(x, y, colors[tone]);
            }
            for (int x = 0; x < 64; x += 4)
            { p.Rect(x, 2, 2, 1, colors[4]); p.Rect(x + 1, 61, 2, 1, colors[4]); }
            p.Line(0, 28, 63, 28, colors[1]);
            return p;
        }

        private static PixelSurface Iron()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x20272b), C(0x2b3338), C(0x374146), C(0x4a5355), C(0x727873) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) p.Set(x, y, colors[1 + Hash(x / 4, y / 5, 55) % 2]);
            p.Line(3, 4, 3, 59, colors[3]); p.Line(4, 61, 58, 61, colors[3]);
            p.Line(14, 18, 27, 22, colors[0]); p.Line(16, 19, 28, 23, colors[3]);
            p.Line(41, 42, 50, 46, colors[3]); p.Line(48, 13, 53, 14, colors[4]);
            for (int n = 0; n < 18; n++) p.Set(Hash(n, 3, 9) % 64, Hash(n, 8, 3) % 64, colors[0]);
            return p;
        }

        private static PixelSurface Leather()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x38251d), C(0x593a29), C(0x6b4932), C(0x7b583b), C(0xa58356) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int tone = Hash(x / 3, y / 4, 68) % 3 + 1;
                if (Hash(x, y, 87) % 17 == 0) tone = 1;
                if (x < 4 || x > 59 || y < 4 || y > 59) tone = 0;
                p.Set(x, y, colors[tone]);
            }
            for (int n = 7; n < 58; n += 5)
            {
                p.Rect(6, n, 1, 2, colors[4]); p.Rect(57, n + 1, 1, 2, colors[4]);
                p.Rect(n, 6, 2, 1, colors[4]); p.Rect(n + 1, 57, 2, 1, colors[4]);
            }
            p.Line(19, 24, 24, 26, colors[4]); p.Line(24, 26, 31, 26, colors[3]);
            return p;
        }

        private static PixelSurface Cloth()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x989680), C(0xb6b39a), C(0xcec9ac), C(0xe0d9bc), C(0x9c6655) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int tone = (x % 3 == 0 || y % 3 == 0) ? 2 : 3;
                if (x >= 29 && x <= 34) tone = 1;
                if (x == 28 || x == 35) tone = 0;
                if (y == 7 || y == 10 || y == 53 || y == 56) tone = 4;
                p.Set(x, y, colors[tone]);
            }
            return p;
        }

        private static PixelSurface Ceramic()
        {
            var p = new PixelSurface(64);
            Color32 cream = C(0xd8d7bd), highlight = C(0xe8e5ce), shade = C(0xb9c0ac), blue = C(0x3e6171);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) p.Set(x, y, Hash(x / 5, y / 6, 27) % 7 == 0 ? shade : (x / 8 + y / 9) % 3 == 0 ? highlight : cream);
            p.Rect(0, 57, 64, 4, blue); p.Rect(0, 54, 64, 1, blue);
            p.Line(15, 30, 22, 39, blue); p.Line(22, 39, 29, 30, blue);
            p.Line(28, 30, 35, 43, blue); p.Line(35, 43, 43, 30, blue);
            p.Line(12, 27, 47, 27, blue);
            p.Line(48, 12, 50, 20, shade); p.Line(50, 20, 48, 25, shade);
            return p;
        }

        private static PixelSurface Embers()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x171515), C(0x30201c), C(0x76251a), C(0xb4401e), C(0xec6b27), C(0xffb649) };
            p.Fill(colors[0]);
            for (int gy = 0; gy < 8; gy++)
            for (int gx = 0; gx < 8; gx++)
            {
                int x = gx * 8 + 1, y = gy * 8 + 1;
                int hot = Hash(gx, gy, 45) % 4;
                p.Rect(x, y, 6, 6, colors[1]); p.Rect(x + 1, y + 1, 4, 4, colors[2 + (hot > 0 ? 1 : 0)]);
                p.Line(x, y + 6, x + 4, y + 6, colors[hot > 0 ? 4 : 2]);
                p.Line(x + 5, y + 2, x + 5, y + 5, colors[hot > 1 ? 4 : 2]);
                if (hot > 1) p.Rect(x + 2, y + 3, 2, 1, colors[5]);
                if (hot == 3) p.Set(x + 3, y + 4, colors[5]);
            }
            return p;
        }

        private static PixelSurface FrostedGlass()
        {
            var p = new PixelSurface(64);
            Color32[] colors = { C(0x587783), C(0x71949f), C(0x91b1b8), C(0xb4ccd0), C(0xd6e5e2) };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(63 - x, 63 - y));
                int tone = edge < 4 ? 3 : edge < 9 ? 2 : 1;
                if ((x + y) % 2 == 0 && Hash(x / 4, y / 5, 93) % 3 == 0) tone++;
                if (Hash(x / 2, y / 2, 89) % 13 == 0) tone = 4;
                p.Set(x, y, colors[Mathf.Clamp(tone, 0, 4)]);
            }
            // Fern-like ice growth from the lower corners, with coarse stepped branches.
            for (int n = 0; n < 2; n++)
            {
                int origin = n == 0 ? 7 : 56, direction = n == 0 ? 1 : -1;
                p.Line(origin, 2, origin + direction * 17, 38, colors[3]);
                for (int branch = 0; branch < 5; branch++)
                {
                    int x = origin + direction * (3 + branch * 3), y = 9 + branch * 6;
                    p.Line(x, y, x - direction * 8, y + 5, colors[4]);
                    p.Line(x, y, x + direction * 7, y + 2, colors[3]);
                }
            }
            return p;
        }

        private static PixelSurface Paper()
        {
            var p = new PixelSurface(128);
            Color32[] colors = { C(0xa89d7a), C(0xc6bc99), C(0xdad1ad), C(0xe7dfbf), C(0xf0e8ce) };
            for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(127 - x, 127 - y));
                int tone = edge < 2 ? 0 : edge < 5 ? 1 : Hash(x / 4, y / 4, 33) % 5 == 0 ? 2 : 3;
                if (edge > 5 && Hash(x, y, 19) % 109 == 0) tone = 4;
                p.Set(x, y, colors[tone]);
            }
            return p;
        }

        private static PixelSurface Map()
        {
            var p = Paper();
            Color32 ink = C(0x343b38), contour = C(0xada17a), river = C(0x5c7d85), route = C(0x9e453b);
            p.Frame(6, 6, 116, 116, 1, contour);
            p.Text("NORTH RIDGE", 31, 117, 1, ink);
            p.Line(12, 106, 116, 106, contour);
            p.Path(new[] { 9,72, 16,81, 25,85, 29,94, 40,101, 51,96, 57,86, 54,73, 44,67, 32,64, 21,65, 9,72 }, contour);
            p.Path(new[] { 17,74, 24,81, 33,86, 36,94, 45,93, 50,84, 48,75, 40,71, 29,70, 17,74 }, contour);
            p.Path(new[] { 27,75, 32,82, 39,88, 44,84, 42,76, 35,73, 27,75 }, contour);
            p.Path(new[] { 67,47, 69,59, 78,67, 92,68, 104,62, 113,53, 109,44, 96,39, 80,39, 67,47 }, contour);
            p.Path(new[] { 75,48, 78,58, 88,63, 99,59, 105,52, 100,46, 88,44, 75,48 }, contour);
            p.Path(new[] { 83,50, 88,57, 96,54, 96,49, 88,47, 83,50 }, contour);
            p.Path(new[] { 73,103, 70,94, 64,87, 62,78, 66,70, 63,61, 57,54, 58,43, 53,35, 54,23, 49,10 }, river, 2);
            Peak(p, 38, 80, 9, ink); Peak(p, 86, 53, 10, ink); Peak(p, 96, 88, 8, ink);
            p.Path(new[] { 21,24, 31,34, 44,42, 48,58, 58,69, 75,76, 83,88, 95,96 }, route, 2, 6);
            p.Rect(17, 19, 11, 7, ink); p.Rect(19, 20, 7, 4, C(0xe7dfbf));
            p.Line(15, 26, 22, 32, ink); p.Line(22, 32, 29, 26, ink);
            p.Line(106, 17, 106, 31, ink); p.Line(100, 23, 112, 23, ink);
            p.Triangle(new Vector2Int(106, 34), new Vector2Int(103, 27), new Vector2Int(109, 27), ink);
            p.Text("N", 104, 44, 1, ink);
            p.Text("FIELD MAP", 35, 14, 1, ink);
            return p;
        }

        private static PixelSurface Poster()
        {
            var p = Paper();
            Color32 ink = C(0x3b4540), red = C(0x934b3d), sky = C(0x536d78), pine = C(0x354c40), snow = C(0xd7dfce);
            p.Frame(7, 7, 114, 114, 2, red);
            p.Text("RANGER POST", 31, 115, 1, ink);
            p.Rect(13, 36, 102, 64, sky);
            p.Triangle(new Vector2Int(14, 38), new Vector2Int(47, 89), new Vector2Int(80, 38), C(0x8faaa9));
            p.Triangle(new Vector2Int(53, 38), new Vector2Int(83, 96), new Vector2Int(113, 38), C(0xb8c8bd));
            p.Triangle(new Vector2Int(34, 70), new Vector2Int(47, 89), new Vector2Int(59, 70), snow);
            p.Triangle(new Vector2Int(70, 71), new Vector2Int(83, 96), new Vector2Int(96, 71), snow);
            for (int y = 36; y < 47; y++) p.Rect(13, y, 102, 1, (y % 3 == 0) ? C(0xaebca8) : snow);
            Pine(p, 27, 42, pine); Pine(p, 102, 43, pine);
            p.Rect(48, 39, 29, 17, C(0x71503b));
            p.Triangle(new Vector2Int(44, 56), new Vector2Int(62, 69), new Vector2Int(81, 56), red);
            p.Rect(59, 39, 8, 12, ink); p.Rect(51, 46, 5, 5, C(0xd5bc78)); p.Rect(69, 46, 5, 5, C(0xd5bc78));
            p.Text("KEEP THE", 40, 28, 1, ink);
            p.Text("FIRE LIT", 40, 17, 1, red);
            p.Rect(9, 14, 2, 11, C(0xc6bc99)); p.Rect(116, 92, 3, 13, C(0xc6bc99));
            return p;
        }

        private static PixelSurface Book(int tint)
        {
            var p = new PixelSurface(64);
            Color32 dark = tint == 1 ? C(0x4c2a2d) : tint == 2 ? C(0x293b36) : C(0x443226);
            Color32 light = tint == 1 ? C(0x803e40) : tint == 2 ? C(0x486456) : C(0x745338);
            Color32 gold = C(0xbeaa70), ink = C(0xd4c59b);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) p.Set(x, y, x < 5 || x > 58 || Hash(x / 2, y / 3, 78) % 4 == 0 ? dark : light);
            p.Frame(7, 4, 50, 56, 1, gold);
            p.Rect(8, 10, 48, 2, gold); p.Rect(8, 51, 48, 2, gold);
            p.Text("FIELD", 18, 46, 1, ink);
            p.Text("NOTES", 18, 22, 1, ink);
            Peak(p, 32, 29, 6, gold);
            for (int y = 7; y < 57; y += 5) { p.Set(4, y, gold); p.Set(59, y + 1, gold); }
            return p;
        }

        private static void Peak(PixelSurface p, int x, int y, int size, Color32 ink)
        {
            p.Line(x - size, y - size / 2, x, y + size, ink);
            p.Line(x, y + size, x + size, y - size / 2, ink);
            p.Path(new[] { x - 3, y + 4, x - 1, y + 2, x + 1, y + 4, x + 3, y + 2 }, ink);
        }
        private static void Pine(PixelSurface p, int x, int y, Color32 ink)
        {
            p.Rect(x - 1, y, 3, 21, ink);
            p.Triangle(new Vector2Int(x, y + 31), new Vector2Int(x - 8, y + 17), new Vector2Int(x + 8, y + 17), ink);
            p.Triangle(new Vector2Int(x, y + 23), new Vector2Int(x - 11, y + 7), new Vector2Int(x + 11, y + 7), ink);
        }

        private sealed class PixelSurface
        {
            public readonly int size;
            public readonly Color32[] pixels;
            public PixelSurface(int size) { this.size = size; pixels = new Color32[size * size]; }
            public void Set(int x, int y, Color32 color) { if (x >= 0 && x < size && y >= 0 && y < size) pixels[y * size + x] = color; }
            public void Fill(Color32 color) { for (int i = 0; i < pixels.Length; i++) pixels[i] = color; }
            public void Rect(int x, int y, int width, int height, Color32 color)
            { for (int yy = y; yy < y + height; yy++) for (int xx = x; xx < x + width; xx++) Set(xx, yy, color); }
            public void Frame(int x, int y, int width, int height, int thickness, Color32 color)
            {
                Rect(x, y, width, thickness, color); Rect(x, y + height - thickness, width, thickness, color);
                Rect(x, y, thickness, height, color); Rect(x + width - thickness, y, thickness, height, color);
            }
            public void Line(int x0, int y0, int x1, int y1, Color32 color, int thickness = 1, int dash = 0)
            {
                int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
                int error = dx + dy, step = 0;
                while (true)
                {
                    if (dash == 0 || step % dash < 2) Rect(x0 - thickness / 2, y0 - thickness / 2, thickness, thickness, color);
                    if (x0 == x1 && y0 == y1) break;
                    int twice = 2 * error;
                    if (twice >= dy) { error += dy; x0 += sx; }
                    if (twice <= dx) { error += dx; y0 += sy; }
                    step++;
                }
            }
            public void Path(int[] points, Color32 color, int thickness = 1, int dash = 0)
            { for (int i = 0; i + 3 < points.Length; i += 2) Line(points[i], points[i + 1], points[i + 2], points[i + 3], color, thickness, dash); }
            public void Diamond(int x, int y, int radius, Color32 color)
            { for (int yy = -radius; yy <= radius; yy++) { int span = radius - Math.Abs(yy); Rect(x - span, y + yy, span * 2 + 1, 1, color); } }
            public void Triangle(Vector2Int a, Vector2Int b, Vector2Int c, Color32 color)
            {
                int minX = Math.Min(a.x, Math.Min(b.x, c.x)), maxX = Math.Max(a.x, Math.Max(b.x, c.x));
                int minY = Math.Min(a.y, Math.Min(b.y, c.y)), maxY = Math.Max(a.y, Math.Max(b.y, c.y));
                for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                {
                    int ab = (b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x);
                    int bc = (c.x - b.x) * (y - b.y) - (c.y - b.y) * (x - b.x);
                    int ca = (a.x - c.x) * (y - c.y) - (a.y - c.y) * (x - c.x);
                    if ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)) Set(x, y, color);
                }
            }
            public void Text(string text, int left, int top, int scale, Color32 color)
            {
                for (int i = 0; i < text.Length; i++)
                for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                    if (CabinPixelText.GlyphPixel(text[i], x, y)) Rect(left + (i * 6 + x) * scale, top - (y + 1) * scale + 1, scale, scale, color);
            }
        }
    }
}
#endif
