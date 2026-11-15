using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace VAArcticWorld30.Editor
{
    public static partial class ArcticWorldSetup
    {
        const string Menu = "VA Game/Arctic World 3 km/";
        const string HillsCache = "/GeneratedHills";
        const string HillsPrefab = "ArcticWorld30_Hills.prefab";
        const string HillsVariant = "rolling_hills";
        const int TileCells = 64;
        static readonly Vector3 Sun = new Vector3(-0.75f, 0.30f, -0.55f).normalized;
        static readonly Color Shadow = new Color(0.40f, 0.52f, 0.69f);
        static readonly Color Light = new Color(1f, 1f, 0.97f);

        [Serializable] sealed class SpawnInfo { public float[] position = null; public float surface_height = float.NaN; }
        [Serializable] sealed class WorldInfo
        {
            public SpawnInfo player_start = null;
            public float water_colour_depth_metres = 0.6f;
            public string terrain_variant = "";
            public int version = 0;
            public float max_walkable_design_slope_degrees = 0f;
        }

        sealed class WorldData
        {
            public int n; public float width, walkAngle, water; public float waterColourDepth = 0.6f; public float[] heights; public byte[] materials; public Color32[] colours;
            public float Step => width / n;
            public int Index(int i, int j) => j * (n + 1) + i;
            public Vector3 Point(int i, int j) => new Vector3(i * Step - width * 0.5f, heights[Index(i, j)], j * Step - width * 0.5f);
            public int Mat(int i, int j, int side) => materials[(j * n + i) * 2 + side];
            public Color32 Colour(int i, int j) => colours[Index(i, j)];
            public double ValidateHills()
            {
                foreach (byte material in materials) if (material == 2) throw new InvalidDataException("This is the older mountain data. Copy the full updated rolling-hills VA_ArcticWorld30 folder, including Data.");
                double maximumGradientSquared = 0d;
                double scale = 1d / Step;
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    double a = heights[Index(i, j)], b = heights[Index(i, j + 1)], c = heights[Index(i + 1, j)], e = heights[Index(i + 1, j + 1)];
                    double dx = (c - a) * scale, dz = (b - a) * scale;
                    maximumGradientSquared = Math.Max(maximumGradientSquared, dx * dx + dz * dz);
                    dx = (e - b) * scale; dz = (e - c) * scale;
                    maximumGradientSquared = Math.Max(maximumGradientSquared, dx * dx + dz * dz);
                }
                double maximumAngle = Math.Atan(Math.Sqrt(maximumGradientSquared)) * 180d / Math.PI;
                if (maximumAngle >= 18d) throw new InvalidDataException("The source is not the rolling-hills world: a terrain slope exceeds the 18-degree limit. Copy the complete updated folder.");
                return maximumAngle;
            }
            public static WorldData Load(string filename)
            {
                using (BinaryReader r = new BinaryReader(File.OpenRead(filename)))
                {
                    if (Encoding.ASCII.GetString(r.ReadBytes(8)) != "VAWRLD01") throw new InvalidDataException("The new world data header is invalid.");
                    WorldData d = new WorldData { n = r.ReadInt32(), width = r.ReadSingle(), walkAngle = r.ReadSingle(), water = r.ReadSingle() };
                    if (d.n < TileCells || d.n > 4096 || d.n % TileCells != 0 || Math.Abs(d.width - 30000f) > 0.01f || d.walkAngle < 45f || d.walkAngle > 65f)
                        throw new InvalidDataException("The world grid, dimensions or walking angle are invalid.");
                    int vertices = checked((d.n + 1) * (d.n + 1));
                    long expected = 24L + vertices * 8L + d.n * (long)d.n * 2L;
                    if (r.BaseStream.Length != expected) throw new InvalidDataException("world.bytes is incomplete. Copy the entire VA_ArcticWorld30 folder.");
                    d.heights = new float[vertices];
                    for (int i = 0; i < vertices; i++) { d.heights[i] = r.ReadSingle(); if (float.IsNaN(d.heights[i]) || float.IsInfinity(d.heights[i])) throw new InvalidDataException("Non-finite terrain height."); }
                    d.materials = r.ReadBytes(d.n * d.n * 2);
                    foreach (byte material in d.materials) if (material > 2) throw new InvalidDataException("Invalid terrain material.");
                    d.colours = new Color32[vertices];
                    for (int i = 0; i < vertices; i++) d.colours[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    return d;
                }
            }
        }

        sealed class SurfaceMesh
        {
            readonly List<Vector3> positions = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color32> colours = new List<Color32>();
            readonly List<int>[] triangles;
            readonly Vector3 origin;
            readonly float waterColourDepth;
            public int Count => positions.Count;
            public SurfaceMesh(Vector3 origin, int materials = 3, float waterColourDepth = 0.6f)
            {
                this.origin = origin; this.waterColourDepth = Mathf.Max(0.01f, waterColourDepth); triangles = new List<int>[materials];
                for (int i = 0; i < materials; i++) triangles[i] = new List<int>();
            }
            public void Face(Vector3 a, Vector3 b, Vector3 c, int material, Color32? tintA = null, Color32? tintB = null, Color32? tintC = null)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                if (normal.sqrMagnitude < 0.1f) return;
                Color shade = Color.Lerp(Shadow, Light, Mathf.Clamp01(Vector3.Dot(normal, Sun) * 0.88f + 0.20f));
                Add(a, TextureUV(a, normal, material), shade * (tintA.HasValue ? (Color)tintA.Value : Color.white), material);
                Add(b, TextureUV(b, normal, material), shade * (tintB.HasValue ? (Color)tintB.Value : Color.white), material);
                Add(c, TextureUV(c, normal, material), shade * (tintC.HasValue ? (Color)tintC.Value : Color.white), material);
            }
            static Vector2 TextureUV(Vector3 p, Vector3 normal, int material)
            {
                if (material == 2) return new Vector2(Mathf.Abs(normal.x) > Mathf.Abs(normal.z) ? p.z / 12f : p.x / 12f, p.y / 12f);
                return new Vector2(p.x / 16f, p.z / 16f);
            }
            void Add(Vector3 position, Vector2 texUV, Color colour, int material)
            {
                triangles[material].Add(positions.Count); positions.Add(position - origin); uv.Add(texUV); colours.Add(colour);
            }
            public void WaterFace(Vector3 a, Vector3 b, Vector3 c, float da, float db, float dc)
            {
                WaterVertex(a, da); WaterVertex(b, db); WaterVertex(c, dc);
            }
            void WaterVertex(Vector3 p, float depth)
            {
                float t = Mathf.Exp(-Mathf.Max(0f, depth) / waterColourDepth);
                Color colour = Color.Lerp(new Color(7f / 255, 27f / 255, 33f / 255), new Color(33f / 255, 135f / 255, 151f / 255), t);
                Add(p, new Vector2(p.x / 32f, p.z / 32f), colour, 0);
            }
            public Mesh Build(string name)
            {
                if (positions.Count == 0) return null;
                Mesh m = new Mesh { name = name, indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(positions); m.SetUVs(0, uv); m.SetColors(colours); m.subMeshCount = triangles.Length;
                for (int i = 0; i < triangles.Length; i++) m.SetTriangles(triangles[i], i, false);
                m.RecalculateBounds(); return m;
            }
        }

        sealed class CollisionMesh
        {
            readonly Dictionary<int, int> lookup = new Dictionary<int, int>();
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> indices = new List<int>();
            readonly Vector3 origin;
            public CollisionMesh(Vector3 origin) { this.origin = origin; }
            public void Face(WorldData d, int ai, int aj, int bi, int bj, int ci, int cj)
            { Add(d, ai, aj); Add(d, bi, bj); Add(d, ci, cj); }
            void Add(WorldData d, int i, int j)
            {
                int key = d.Index(i, j), index;
                if (!lookup.TryGetValue(key, out index)) { index = vertices.Count; lookup.Add(key, index); vertices.Add(d.Point(i, j) - origin); }
                indices.Add(index);
            }
            public Mesh Build(string name)
            {
                if (indices.Count == 0) return null;
                Mesh m = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(vertices); m.SetTriangles(indices, 0); m.RecalculateBounds(); return m;
            }
        }

        // Compatibility for callers of the earlier build methods; only the hills
        // command is shown in the menu to avoid two ambiguous build choices.
        public static void BuildNewWorld() { BuildRollingHillsWorld(); }
        public static void BuildFlatWorld() { BuildRollingHillsWorld(); }

        [MenuItem(Menu + "Build Rolling Hills World", false, 1)]
        public static void BuildRollingHillsWorld()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before building the world."); return; }
            foreach (ArcticWorldRoot existing in Object.FindObjectsByType<ArcticWorldRoot>(FindObjectsInactive.Include))
            {
                if (existing.terrainVariant != HillsVariant) continue;
                ApplySoilPaths(existing);
                ResizeWorldToThreeKm(existing, PackageFolder());
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("The existing rolling-hills world is now 3 x 3 km. Its terrain, forest and paths were retained. Save the scene.", existing); return;
            }
            string folder = PackageFolder();
            string cached = FindCachedPrefab(folder);
            if (cached != null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cached);
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                ApplySoilPaths(instance.GetComponent<ArcticWorldRoot>());
                ResizeWorldToThreeKm(instance.GetComponent<ArcticWorldRoot>(), folder);
                Undo.RegisterCreatedObjectUndo(instance, "Add Arctic World"); Selection.activeGameObject = instance;
                EditorSceneManager.MarkSceneDirty(instance.scene); return;
            }
            string dataFolder = folder + "/Data";
            WorldData world = WorldData.Load(dataFolder + "/world.bytes");
            world.ValidateHills();
            string[] names = { "Snow", "Rock", "Ice", "Water" };
            byte[][] pixels = new byte[4][]; int[] widths = new int[4], heights = new int[4];
            // Validate all source files before creating scene objects or project assets.
            for (int i = 0; i < 4; i++) pixels[i] = ReadTexture(dataFolder + "/" + (i == 2 ? "Ice_Reference.bytes" : names[i] + "_256.bytes"), out widths[i], out heights[i]);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(folder + "/Shaders/ArcticWorldPixel.shader");
            if (shader == null) throw new InvalidOperationException("Copy the complete VA_ArcticWorld30 folder and wait for Unity to finish importing the shader.");
            Vector3 spawn = ReadSpawn(dataFolder, world);
            int climbLayer = -1; // The rolling-hills source has no unwalkable ice faces.
            EnsureFolder(folder + HillsCache);
            string buildFolder = AssetDatabase.GenerateUniqueAssetPath(folder + HillsCache + "/World_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            EnsureFolder(buildFolder);
            GameObject root = null;
            bool completed = false;
            try
            {
                Material[] materials = new Material[4];
                for (int i = 0; i < 4; i++)
                {
                    // The reference ice is an atlas with unused dark regions. It
                    // deliberately has no mip chain, which would average them in.
                    bool mipmaps = i != 2;
                    Texture2D texture = new Texture2D(widths[i], heights[i], TextureFormat.RGBA32, mipmaps, false) { name = names[i] + "_Pixels", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0 };
                    texture.SetPixelData(pixels[i], 0); texture.Apply(mipmaps, false);
                    AssetDatabase.CreateAsset(texture, buildFolder + "/" + names[i] + ".asset");
                    Material material = new Material(shader) { name = names[i], mainTexture = texture };
                    material.SetFloat("_Brightness", 1f);
                    material.SetVector("_AtlasRect", i == 2 ? new Vector4(0.06f, 0.59f, 0.37f, 0.34f) : new Vector4(0f, 0f, 1f, 1f));
                    if (i == 3) material.SetVector("_Scroll", new Vector4(0.006f, 0.002f, 0f, 0f));
                    AssetDatabase.CreateAsset(material, buildFolder + "/" + names[i] + ".mat"); materials[i] = material;
                }
                root = new GameObject("VA_Arctic_World_30km_Hills");
                ArcticWorldRoot info = root.AddComponent<ArcticWorldRoot>(); info.widthMetres = world.width; info.walkableAngle = world.walkAngle; info.climbingLayer = climbLayer; info.playerStart = spawn; info.isFlatVariant = false; info.terrainVariant = HillsVariant;
                Transform terrain = Child(root.transform, "Terrain - 225 sections").transform;
                Transform water = Child(root.transform, "Water - visual only").transform;
                int tiles = world.n / TileCells;
                for (int tz = 0; tz < tiles; tz++) for (int tx = 0; tx < tiles; tx++)
                {
                    int current = tz * tiles + tx;
                    if (EditorUtility.DisplayCancelableProgressBar("Building Rolling Hills World 3 km", "Section " + (current + 1) + " / " + tiles * tiles + " - rounded hills, collision and LODs", current / (float)(tiles * tiles))) throw new OperationCanceledException();
                    BuildTile(world, tx, tz, terrain, water, materials, climbLayer, buildFolder);
                }
                GameObject start = Child(root.transform, "Player Start - position marker"); start.transform.localPosition = spawn;
                BuildSoilPaths(root.transform, folder, buildFolder);
                ResizeWorldToThreeKm(info, folder);
                string prefabPath = buildFolder + "/" + HillsPrefab;
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.AutomatedAction);
                AssetDatabase.SaveAssets();
                Undo.RegisterCreatedObjectUndo(root, "Build Arctic World 3 km");
                Selection.activeGameObject = root; EditorSceneManager.MarkSceneDirty(root.scene);
                completed = true;
                Debug.Log("Created the rolling-hills 3,000 x 3,000 metre Arctic world with the original terrain and path layout at one-tenth source scale. Disable older worlds before playing. Use Add Forest To Current World, then select your player and use Move Selected Player To Start. World prefab: " + prefabPath, root);
            }
            catch (OperationCanceledException) { Debug.LogWarning("World build cancelled. The incomplete generated assets and new world were removed."); }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!completed) { if (root != null) Object.DestroyImmediate(root); AssetDatabase.DeleteAsset(buildFolder); }
            }
        }

        // For an isolated test project only: never runs automatically on import.
        public static void BatchBuildValidation()
        {
            BuildRollingHillsWorld();
            ArcticWorldRoot root = FindHillsWorld();
            if (root == null) throw new InvalidOperationException("Validation: no world was built.");
            if (Math.Abs(root.widthMetres - 3000f) > 0.01f || Math.Abs(SourceWorldWidth * UniformWorldScale(root.transform) - 3000f) > 0.01f) throw new InvalidOperationException("Validation: wrong 3 km footprint.");
            LODGroup[] groups = root.GetComponentsInChildren<LODGroup>(true);
            if (groups.Length != 225) throw new InvalidOperationException("Validation: expected 225 LOD sections.");
            long colliderTriangles = 0; int climbColliders = 0, groundColliders = 0; float maximumSlope = 0f;
            foreach (MeshCollider collider in root.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!collider.enabled || collider.isTrigger || collider.convex || collider.sharedMesh == null)
                    throw new InvalidOperationException("Validation: invalid static terrain collider.");
                int[] indices = collider.sharedMesh.triangles; Vector3[] vertices = collider.sharedMesh.vertices;
                colliderTriangles += indices.Length / 3;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                    maximumSlope = Mathf.Max(maximumSlope, Vector3.Angle(Vector3.Cross(b - a, c - a), Vector3.up));
                }
                if (collider.GetComponent<ArcticClimbSurface>() != null)
                { if (collider.gameObject.layer != root.climbingLayer) throw new InvalidOperationException("Validation: ice layer mismatch."); climbColliders++; }
                else groundColliders++;
            }
            if (colliderTriangles != 1843200 || climbColliders != 0 || groundColliders != 225 || maximumSlope >= 18f)
                throw new InvalidOperationException("Validation: the rolling-hills terrain collision count or slope is wrong.");
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                foreach (Material material in renderer.sharedMaterials)
                    if (material == null || material.shader == null || !(material.mainTexture is Texture2D) || !AssetDatabase.Contains(material.mainTexture))
                        throw new InvalidOperationException("Validation: missing persistent native texture or material.");
            foreach (LODGroup group in groups)
                if (group.GetLODs().Length != 3) throw new InvalidOperationException("Validation: wrong LOD count.");
            string prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root.gameObject);
            string scenePath = Path.GetDirectoryName(prefab).Replace('\\', '/') + "/ValidationScene.unity";
            if (!EditorSceneManager.SaveScene(root.gameObject.scene, scenePath)) throw new InvalidOperationException("Validation scene could not be saved.");
            Debug.Log("ARCTIC_HILLS_WORLD_VALIDATION_PASSED: 225 sections; 3 render LODs; 1,843,200 ground collision triangles; zero ice colliders; maximum slope " + maximumSlope + " degrees; persistent Texture2D materials; scene " + scenePath);
        }

        static void BuildTile(WorldData world, int tx, int tz, Transform terrain, Transform waterRoot, Material[] materials, int climbLayer, string folder)
        {
            int x0 = tx * TileCells, z0 = tz * TileCells;
            Vector3 origin = new Vector3((x0 + TileCells * 0.5f) * world.Step - world.width * 0.5f, 0f, (z0 + TileCells * 0.5f) * world.Step - world.width * 0.5f);
            string id = "Section_" + tx.ToString("00") + "_" + tz.ToString("00");
            GameObject tile = Child(terrain, id); tile.transform.localPosition = origin;
            List<Renderer> renderers = new List<Renderer>();
            string meshAsset = folder + "/" + id + ".asset";
            bool assetCreated = false;
            Action<Mesh> save = mesh => { if (mesh == null) return; if (!assetCreated) { AssetDatabase.CreateAsset(mesh, meshAsset); assetCreated = true; } else AssetDatabase.AddObjectToAsset(mesh, meshAsset); };
            for (int lod = 0; lod < 3; lod++)
            {
                int step = 1 << lod; SurfaceMesh surface = new SurfaceMesh(origin);
                for (int j = z0; j < z0 + TileCells; j += step) for (int i = x0; i < x0 + TileCells; i += step)
                {
                    Vector3 a = world.Point(i, j), b = world.Point(i, j + step), c = world.Point(i + step, j), d = world.Point(i + step, j + step);
                    int mi = Math.Min(i + step / 2, world.n - 1), mj = Math.Min(j + step / 2, world.n - 1);
                    surface.Face(a, b, c, world.Mat(mi, mj, 0), world.Colour(i, j), world.Colour(i, j + step), world.Colour(i + step, j));
                    surface.Face(c, b, d, world.Mat(mi, mj, 1), world.Colour(i + step, j), world.Colour(i, j + step), world.Colour(i + step, j + step));
                }
                // Both sides of a mixed-detail seam need skirts: the coarse edge
                // may lie either above or below the full-resolution edge.
                AddSkirts(surface, world, x0, z0, step);
                Mesh mesh = surface.Build(id + "_LOD" + lod); save(mesh);
                renderers.Add(RenderObject(tile.transform, "LOD " + lod, mesh, new[] { materials[0], materials[1], materials[2] }));
            }
            LODGroup group = tile.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.18f, new[] { renderers[0] }), new LOD(0.06f, new[] { renderers[1] }), new LOD(0.001f, new[] { renderers[2] }) });
            group.fadeMode = LODFadeMode.None; group.RecalculateBounds();

            CollisionMesh ground = new CollisionMesh(origin), ice = new CollisionMesh(origin);
            SurfaceMesh water = new SurfaceMesh(origin, 1, world.waterColourDepth);
            for (int j = z0; j < z0 + TileCells; j++) for (int i = x0; i < x0 + TileCells; i++)
            {
                (world.Mat(i, j, 0) == 2 ? ice : ground).Face(world, i, j, i, j + 1, i + 1, j);
                (world.Mat(i, j, 1) == 2 ? ice : ground).Face(world, i + 1, j, i, j + 1, i + 1, j + 1);
                ClipWater(water, world.Point(i, j), world.Point(i, j + 1), world.Point(i + 1, j), world.water);
                ClipWater(water, world.Point(i + 1, j), world.Point(i, j + 1), world.Point(i + 1, j + 1), world.water);
            }
            Mesh groundMesh = ground.Build(id + "_GroundCollision"); save(groundMesh);
            ColliderObject(tile.transform, "Ground collision", groundMesh, 0, false, world.walkAngle);
            Mesh iceMesh = ice.Build(id + "_IceCollision"); save(iceMesh);
            ColliderObject(tile.transform, "Ice - climbable collision", iceMesh, climbLayer, true, world.walkAngle);
            Mesh waterMesh = water.Build(id + "_Water");
            if (waterMesh != null)
            {
                save(waterMesh); Renderer renderer = RenderObject(waterRoot, id + "_Water", waterMesh, new[] { materials[3] }); renderer.transform.localPosition = origin;
            }
        }

        static void AddSkirts(SurfaceMesh mesh, WorldData d, int x0, int z0, int step)
        {
            for (int k = 0; k < TileCells; k += step)
            {
                Skirt(mesh, d.Point(x0 + k, z0), d.Point(x0 + k + step, z0));
                Skirt(mesh, d.Point(x0 + TileCells, z0 + k), d.Point(x0 + TileCells, z0 + k + step));
                Skirt(mesh, d.Point(x0 + TileCells - k, z0 + TileCells), d.Point(x0 + TileCells - k - step, z0 + TileCells));
                Skirt(mesh, d.Point(x0, z0 + TileCells - k), d.Point(x0, z0 + TileCells - k - step));
            }
        }
        static void Skirt(SurfaceMesh mesh, Vector3 a, Vector3 b)
        { Vector3 c = a - Vector3.up * 24f, d = b - Vector3.up * 24f; mesh.Face(a, b, c, 1); mesh.Face(b, d, c, 1); }
        static void ClipWater(SurfaceMesh output, Vector3 a, Vector3 b, Vector3 c, float level)
        {
            if (a.y >= level && b.y >= level && c.y >= level) return;
            Vector3[] input = { a, b, c }; Vector3[] points = new Vector3[4]; float[] depth = new float[4]; int count = 0;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = input[i], q = input[(i + 1) % 3];
                if (p.y < level) { depth[count] = level - p.y; p.y = level; points[count++] = p; }
                p = input[i];
                if ((p.y < level) != (q.y < level)) { Vector3 hit = Vector3.Lerp(p, q, (level - p.y) / (q.y - p.y)); hit.y = level; depth[count] = 0f; points[count++] = hit; }
            }
            for (int i = 1; i < count - 1; i++) output.WaterFace(points[0], points[i], points[i + 1], depth[0], depth[i], depth[i + 1]);
        }
        static Renderer RenderObject(Transform parent, string name, Mesh mesh, Material[] materials)
        {
            GameObject o = Child(parent, name); o.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = o.AddComponent<MeshRenderer>(); renderer.sharedMaterials = materials; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return renderer;
        }
        static void ColliderObject(Transform parent, string name, Mesh mesh, int layer, bool ice, float walkLimit)
        {
            if (mesh == null) return;
            GameObject o = Child(parent, name); o.layer = layer;
            MeshCollider collider = o.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; collider.convex = false; collider.isTrigger = false;
            if (ice) o.AddComponent<ArcticClimbSurface>().walkingLimit = walkLimit;
        }
        static GameObject Child(Transform parent, string name)
        { GameObject child = new GameObject(name); child.transform.SetParent(parent, false); return child; }

        static byte[] ReadTexture(string filename, out int width, out int height)
        {
            if (!File.Exists(filename)) throw new FileNotFoundException("Copy the complete VA_ArcticWorld30 folder. Missing texture data:", filename);
            using (BinaryReader r = new BinaryReader(File.OpenRead(filename)))
            {
                width = r.ReadInt32(); height = r.ReadInt32();
                if (width < 8 || width > 4096 || height < 8 || height > 4096 || r.BaseStream.Length != 8L + width * (long)height * 4)
                    throw new InvalidDataException("Invalid texture data: " + filename);
                return r.ReadBytes(width * height * 4);
            }
        }
        static Vector3 ReadSpawn(string folder, WorldData data)
        {
            string filename = folder + "/world_info.json";
            if (!File.Exists(filename)) throw new FileNotFoundException("Copy the complete rolling-hills folder, including its Data/world_info.json.", filename);
            WorldInfo info = JsonUtility.FromJson<WorldInfo>(File.ReadAllText(filename));
            if (info == null || info.terrain_variant != HillsVariant || info.version < 3 || Math.Abs(info.max_walkable_design_slope_degrees - 18f) > 0.001f)
                throw new InvalidDataException("The metadata belongs to an older world. Copy the complete updated rolling-hills VA_ArcticWorld30 folder.");
            if (info.water_colour_depth_metres > 0f) data.waterColourDepth = info.water_colour_depth_metres;
            if (info.player_start == null || info.player_start.position == null || info.player_start.position.Length != 3)
                throw new InvalidDataException("The rolling-hills metadata has no valid player start.");
            float[] p = info.player_start.position;
            foreach (float value in p) if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException("The player start contains a non-finite coordinate.");
            if (Math.Abs(p[0]) > data.width * 0.5f || Math.Abs(p[2]) > data.width * 0.5f)
                throw new InvalidDataException("The player start lies outside the terrain.");
            return new Vector3(p[0], p[1], p[2]);
        }
        static string PackageFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets("ArcticWorldSetup t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path) != "ArcticWorldSetup.cs") continue;
                string folder = Path.GetDirectoryName(Path.GetDirectoryName(path)).Replace('\\', '/');
                if (File.Exists(folder + "/Data/world.bytes")) return folder;
            }
            throw new DirectoryNotFoundException("Copy the complete VA_ArcticWorld30 folder into Assets, then wait for compilation.");
        }
        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/'); EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
        static string FindCachedPrefab(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder + HillsCache)) return null;
            foreach (string guid in AssetDatabase.FindAssets("ArcticWorld30_Hills t:Prefab", new[] { folder + HillsCache }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid); if (Path.GetFileName(path) != HillsPrefab) continue;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                ArcticWorldRoot marker = prefab != null ? prefab.GetComponent<ArcticWorldRoot>() : null;
                if (marker != null && marker.terrainVariant == HillsVariant) return path;
            }
            return null;
        }
        static ArcticWorldRoot FindHillsWorld()
        {
            foreach (ArcticWorldRoot world in Object.FindObjectsByType<ArcticWorldRoot>()) if (world.terrainVariant == HillsVariant) return world;
            return null;
        }

        [MenuItem(Menu + "Configure Selected Player", false, 20)]
        public static void ConfigureSelectedPlayer()
        {
            GameObject player = SelectedPlayer(); if (player == null) return;
            int count = 0;
            foreach (Camera camera in player.GetComponentsInChildren<Camera>(true))
            { Undo.RecordObject(camera, "Set Arctic camera distance"); camera.farClipPlane = 4500f; EditorUtility.SetDirty(camera); count++; }
            EditorSceneManager.MarkSceneDirty(player.scene);
            Debug.Log("Configured " + count + " player camera(s) for the 3 km rolling-hills world. No movement, input, stamina, climbing masks or project layers were changed.", player);
        }
        [MenuItem(Menu + "Move Selected Player To Start", false, 21)]
        public static void MoveSelectedPlayerToStart()
        {
            GameObject player = SelectedPlayer(); if (player == null) return;
            ArcticWorldRoot world = FindHillsWorld();
            if (world == null) { Debug.LogWarning("Build and enable the rolling-hills world first."); return; }
            UpdateStartForWorldScale(world, PackageFolder());
            Undo.RecordObject(player.transform, "Move player to Arctic start"); player.transform.position = world.transform.TransformPoint(world.playerStart);
            EditorSceneManager.MarkSceneDirty(player.scene); Selection.activeGameObject = player;
            Debug.Log("Moved the selected player to the rolling-hills world's dry lakeshore start. Disable older flat or mountain worlds before playing. Adjust height for your character's collider if required.", player);
        }
        [MenuItem(Menu + "Legacy Mountain World/Add Optional Slope Climb Adapter To Selected Player", false, 22)]
        public static void AddSlopeAdapter()
        {
            GameObject player = SelectedPlayer(); if (player == null) return;
            MonoBehaviour movement = null, hands = null;
            foreach (MonoBehaviour component in player.GetComponentsInChildren<MonoBehaviour>(true))
            { if (component == null) continue; if (component.GetType().Name == "mvmt") movement = component; if (component.GetType().Name == "Hands") hands = component; }
            if (movement == null || hands == null || movement.GetComponent<Rigidbody>() == null)
            { Debug.LogWarning("Select the player containing the existing mvmt, Hands and Rigidbody components. No adapter was added."); return; }
            ArcticSlopeClimbAdapter adapter = movement.GetComponent<ArcticSlopeClimbAdapter>();
            if (adapter == null) adapter = Undo.AddComponent<ArcticSlopeClimbAdapter>(movement.gameObject);
            Undo.RecordObject(adapter, "Configure slope climb adapter"); adapter.movement = movement; adapter.hands = hands;
            EditorUtility.SetDirty(adapter); EditorSceneManager.MarkSceneDirty(player.scene);
            Debug.Log("Added the optional sloped-ice adapter. It only affects active climbing on this new world's marked ice colliders; existing stamina and input remain in charge. Playtest climbing before relying on it.", adapter);
        }
        static GameObject SelectedPlayer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before changing player setup."); return null; }
            GameObject selected = Selection.activeGameObject;
            if (selected == null || EditorUtility.IsPersistent(selected)) { Debug.LogWarning("Select your player GameObject in the scene Hierarchy first."); return null; }
            Rigidbody body = selected.GetComponentInParent<Rigidbody>();
            return body != null ? body.gameObject : selected;
        }
    }
}
