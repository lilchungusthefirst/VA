#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VALockedCabin.Editor
{
    /// <summary>Authored low-poly furniture. Coordinates are in the cabin parent's local space.</summary>
    public static class CabinInteriorProps
    {
        public const string MeshFolder = "Assets/VALockedCabin/InteriorAssets";

        // All pieces face +Z. The cot's pillow/headboard is at -Z, with its long axis along Z.
        public static GameObject BuildCot(Transform parent, string name, Vector3 position, float yaw, bool red = false)
        {
            var b = new Builder();
            foreach (float x in new[] { -.425f, .425f })
            {
                b.Box(new Vector3(x, .255f, 0), new Vector3(.075f, .17f, 1.90f), "wood");
                b.Box(new Vector3(x, .41f, -.925f), new Vector3(.085f, .78f, .085f), "wood");
                b.Box(new Vector3(x, .255f, .925f), new Vector3(.085f, .47f, .085f), "wood");
                foreach (float z in new[] { -.81f, .81f })
                    b.Box(new Vector3(x, .255f, z), new Vector3(.080f, .175f, .055f), "iron");
                b.Box(new Vector3(x, .805f, -.925f), new Vector3(.105f, .035f, .105f), "planks");
                b.Box(new Vector3(x, .50f, .925f), new Vector3(.105f, .035f, .105f), "planks");
            }
            foreach (float z in new[] { -.89f, .89f })
                b.Box(new Vector3(0, .255f, z), new Vector3(.80f, .15f, .07f), "wood");
            for (int i = 0; i < 8; i++)
                b.Box(new Vector3(0, .235f, -.77f + i * .22f), new Vector3(.80f, .045f, .13f), "planks");
            b.Box(new Vector3(0, .57f, -.93f), new Vector3(.80f, .095f, .055f), "planks");
            b.Box(new Vector3(0, .715f, -.93f), new Vector3(.80f, .095f, .055f), "planks");
            b.Box(new Vector3(0, .425f, .93f), new Vector3(.80f, .075f, .055f), "planks");
            // Inset mattress, narrow piping, and a folded blanket hanging over both sides.
            b.BevelBox(new Vector3(0, .335f, 0), new Vector3(.78f, .135f, 1.72f), .030f, "cloth");
            foreach (float x in new[] { -.389f, .389f })
                b.Box(new Vector3(x, .371f, 0), new Vector3(.008f, .012f, 1.66f), "cloth");
            foreach (float z in new[] { -.859f, .859f })
                b.Box(new Vector3(0, .371f, z), new Vector3(.72f, .012f, .008f), "cloth");
            string blanket = red ? "blanket_red" : "blanket_green";
            b.Box(new Vector3(0, .422f, .245f), new Vector3(.81f, .040f, 1.235f), blanket);
            b.Box(new Vector3(0, .452f, -.29f), new Vector3(.80f, .027f, .14f), blanket);
            foreach (float x in new[] { -.411f, .411f })
                b.Box(new Vector3(x, .355f, .245f), new Vector3(.025f, .16f, 1.235f), blanket);
            b.Box(new Vector3(0, .362f, .868f), new Vector3(.81f, .15f, .026f), blanket);
            b.BevelBox(new Vector3(0, .455f, -.65f), new Vector3(.60f, .105f, .32f), .035f, "cloth", Quaternion.Euler(0, -4, 0));
            // Two leather keeper straps secure the folded field bedding.
            foreach (float z in new[] { .06f, .60f })
            {
                b.Box(new Vector3(0, .447f, z), new Vector3(.84f, .011f, .042f), "leather");
                foreach (float x in new[] { -.428f, .428f })
                    b.Box(new Vector3(x, .355f, z), new Vector3(.012f, .19f, .042f), "leather");
                b.Box(new Vector3(.22f, .455f, z), new Vector3(.065f, .009f, .052f), "iron");
            }
            GameObject go = b.Finish(parent, name, position, yaw);
            Collider(go, new Vector3(0, .26f, 0), new Vector3(.95f, .52f, 1.99f));
            Collider(go, new Vector3(0, .665f, -.93f), new Vector3(.96f, .32f, .11f));
            return go;
        }

        public static GameObject BuildStove(Transform parent, Vector3 position, float yaw)
        {
            var b = new Builder();
            foreach (float x in new[] { -.17f, .17f }) foreach (float z in new[] { -.17f, .17f })
            {
                b.Box(new Vector3(x, .075f, z), new Vector3(.065f, .15f, .065f), "iron");
                b.Box(new Vector3(x, .015f, z), new Vector3(.095f, .030f, .095f), "iron");
            }
            b.Cylinder(new Vector3(0, .395f, 0), .225f, .245f, .55f, "iron");
            b.Cylinder(new Vector3(0, .14f, 0), .247f, .247f, .04f, "iron");
            b.Cylinder(new Vector3(0, .685f, 0), .265f, .265f, .045f, "iron");
            b.Box(new Vector3(0, .425f, .23f), new Vector3(.32f, .335f, .058f), "iron");
            b.Box(new Vector3(0, .425f, .263f), new Vector3(.232f, .245f, .012f), "ember");
            foreach (float x in new[] { -.137f, .137f })
                b.Box(new Vector3(x, .425f, .281f), new Vector3(.030f, .33f, .025f), "iron");
            foreach (float y in new[] { .27f, .58f })
                b.Box(new Vector3(0, y, .281f), new Vector3(.30f, .030f, .025f), "iron");
            foreach (float x in new[] { -.074f, 0, .074f })
                b.Box(new Vector3(x, .425f, .278f), new Vector3(.014f, .25f, .018f), "iron");
            b.Box(new Vector3(0, .425f, .280f), new Vector3(.24f, .015f, .018f), "iron");
            b.Box(new Vector3(0, .194f, .237f), new Vector3(.29f, .065f, .065f), "iron");
            b.Box(new Vector3(0, .194f, .278f), new Vector3(.105f, .015f, .028f), "iron");
            b.Cylinder(new Vector3(.177f, .425f, .28f), .021f, .021f, .11f, "iron");
            foreach (float y in new[] { .32f, .53f })
                b.Cylinder(new Vector3(-.17f, y, .26f), .020f, .020f, .065f, "iron");
            b.Cylinder(new Vector3(-.065f, .715f, .035f), .118f, .118f, .020f, "iron");
            b.Cylinder(new Vector3(-.065f, .744f, .035f), .023f, .023f, .040f, "iron");
            // Pipe top is local (.10, 1.99, -.09), meeting the cabin's ceiling underside.
            b.Cylinder(new Vector3(.10f, .745f, -.09f), .082f, .082f, .055f, "iron");
            b.Cylinder(new Vector3(.10f, 1.3575f, -.09f), .063f, .063f, 1.265f, "iron");
            foreach (float y in new[] { .79f, 1.065f, 1.345f, 1.625f, 1.945f })
                b.Cylinder(new Vector3(.10f, y, -.09f), .073f, .073f, .035f, "iron");
            GameObject go = b.Finish(parent, "Cast Iron Ranger Stove", position, yaw);
            Collider(go, new Vector3(0, .37f, .025f), new Vector3(.54f, .74f, .58f));
            return go;
        }

        public static GameObject BuildChair(Transform parent, Vector3 position, float yaw)
        {
            var b = new Builder();
            foreach (float x in new[] { -.153f, .153f })
            {
                b.Box(new Vector3(x, .12f, .15f), new Vector3(.045f, .24f, .045f), "wood");
                b.Box(new Vector3(x, .31f, -.15f), new Vector3(.045f, .62f, .045f), "wood");
                b.Box(new Vector3(x, .20f, 0), new Vector3(.045f, .06f, .31f), "wood");
                b.Box(new Vector3(x, .085f, 0), new Vector3(.024f, .025f, .30f), "wood");
            }
            foreach (float z in new[] { -.15f, .15f })
            {
                b.Box(new Vector3(0, .20f, z), new Vector3(.32f, .06f, .035f), "wood");
                b.Box(new Vector3(0, .085f, z), new Vector3(.30f, .025f, .025f), "wood");
            }
            for (int i = 0; i < 5; i++)
                b.Box(new Vector3(-.144f + .072f * i, .255f, 0), new Vector3(.068f, .043f, .365f), "planks");
            foreach (float y in new[] { .385f, .585f })
                b.Box(new Vector3(0, y, -.15f), new Vector3(.35f, .05f, .035f), "wood");
            foreach (float x in new[] { -.093f, 0, .093f })
                b.Box(new Vector3(x, .49f, -.143f), new Vector3(.045f, .24f, .028f), "planks");
            foreach (float x in new[] { -.13f, .13f })
                b.Cylinder(new Vector3(x, .20f, .171f), .007f, .007f, .007f, "iron", Quaternion.Euler(90, 0, 0));
            GameObject go = b.Finish(parent, "Slatted Timber Chair", position, yaw);
            Collider(go, new Vector3(0, .145f, 0), new Vector3(.38f, .29f, .39f));
            Collider(go, new Vector3(0, .465f, -.15f), new Vector3(.38f, .35f, .07f));
            return go;
        }

        public static GameObject BuildShelf(Transform parent, Vector3 position, float yaw)
        {
            var b = new Builder();
            foreach (float x in new[] { -.615f, .615f }) foreach (float z in new[] { -.175f, .175f })
                b.Box(new Vector3(x, .625f, z), new Vector3(.065f, 1.25f, .065f), "wood");
            foreach (float y in new[] { .065f, .445f, .825f, 1.205f })
            {
                foreach (float z in new[] { -.135f, 0, .135f })
                    b.Box(new Vector3(0, y, z), new Vector3(1.30f, .045f, .125f), "planks");
                b.Box(new Vector3(0, y - .035f, .18f), new Vector3(1.29f, .065f, .030f), "wood");
            }
            b.Box(new Vector3(0, .63f, -.198f), new Vector3(.050f, 1.60f, .028f), "wood", Quaternion.Euler(0, 0, 43));
            b.Box(new Vector3(0, .63f, -.203f), new Vector3(.050f, 1.60f, .028f), "wood", Quaternion.Euler(0, 0, -43));
            // Pantry supplies are intentionally simple decoration, separate from quest pickups.
            b.Box(new Vector3(-.31f, .205f, 0), new Vector3(.44f, .23f, .29f), "planks");
            b.Box(new Vector3(-.31f, .325f, 0), new Vector3(.455f, .025f, .305f), "wood");
            foreach (float x in new[] { -.43f, -.19f })
                b.Box(new Vector3(x, .208f, .153f), new Vector3(.027f, .25f, .010f), "leather");
            b.Box(new Vector3(.30f, .175f, 0), new Vector3(.34f, .17f, .27f), "wood");
            for (int i = 0; i < 4; i++)
            {
                float x = -.39f + i * .255f;
                float h = i % 2 == 0 ? .18f : .245f;
                b.Cylinder(new Vector3(x, .47f + h / 2, .025f), .067f, .061f, h, "ceramic");
                b.Cylinder(new Vector3(x, .476f + h, .025f), .070f, .070f, .020f, "iron");
            }
            for (int i = 0; i < 3; i++)
            {
                string cover = i == 1 ? "book_red" : "book_green";
                var p = new Vector3(-.33f + .012f * i, .866f + .046f * i, .025f);
                b.Box(p, new Vector3(.28f, .033f, .27f), "cloth", Quaternion.Euler(0, i * 5 - 5, 0));
                b.Box(p + Vector3.up * .021f, new Vector3(.295f, .009f, .285f), cover, Quaternion.Euler(0, i * 5 - 5, 0));
                b.Box(p - Vector3.up * .021f, new Vector3(.295f, .009f, .285f), cover, Quaternion.Euler(0, i * 5 - 5, 0));
            }
            b.Cylinder(new Vector3(.22f, .955f, .02f), .090f, .073f, .205f, "ceramic");
            b.Cylinder(new Vector3(.22f, 1.065f, .02f), .077f, .077f, .022f, "iron");
            b.Box(new Vector3(.44f, .925f, 0), new Vector3(.16f, .155f, .22f), "leather");
            GameObject go = b.Finish(parent, "Ranger Pantry Shelves", position, yaw);
            // Stop at the top shelf surface so small pickups above it are not occluded.
            Collider(go, new Vector3(0, .61375f, 0), new Vector3(1.33f, 1.2275f, .40f));
            return go;
        }

        public static GameObject BuildCrate(Transform parent, Vector3 position, float yaw)
        {
            var b = new Builder();
            b.Box(new Vector3(0, .020f, 0), new Vector3(.46f, .035f, .44f), "wood");
            for (int row = 0; row < 4; row++)
            {
                float y = .065f + row * .093f;
                foreach (float z in new[] { -.22f, .22f })
                    b.Box(new Vector3(0, y, z), new Vector3(.46f, .085f, .030f), "planks");
                foreach (float x in new[] { -.23f, .23f })
                    b.Box(new Vector3(x, y, 0), new Vector3(.030f, .085f, .44f), "planks");
            }
            foreach (float x in new[] { -.218f, .218f }) foreach (float z in new[] { -.208f, .208f })
                b.Box(new Vector3(x, .205f, z), new Vector3(.045f, .39f, .045f), "wood");
            for (int i = 0; i < 4; i++)
                b.Box(new Vector3(-.18f + .12f * i, .407f, 0), new Vector3(.112f, .030f, .46f), "planks");
            foreach (float x in new[] { -.135f, .135f })
            {
                b.Box(new Vector3(x, .427f, 0), new Vector3(.034f, .010f, .47f), "iron");
                foreach (float z in new[] { -.24f, .24f })
                    b.Box(new Vector3(x, .22f, z), new Vector3(.034f, .41f, .010f), "iron");
            }
            foreach (float z in new[] { -.242f, .242f }) foreach (float x in new[] { -.135f, .135f })
                foreach (float y in new[] { .07f, .35f })
                    b.Cylinder(new Vector3(x, y, z), .0085f, .0085f, .008f, "iron", Quaternion.Euler(90, 0, 0));
            GameObject go = b.Finish(parent, "Banded Supply Crate", position, yaw);
            Collider(go, new Vector3(0, .22f, 0), new Vector3(.50f, .44f, .50f));
            return go;
        }

        public static GameObject BuildMug(Transform parent, Vector3 position, float yaw = 0)
        {
            var b = new Builder();
            b.Cylinder(new Vector3(0, .052f, 0), .045f, .055f, .104f, "ceramic");
            // Coffee sits inside the pale lip. Eight narrow strips form the open metal rim,
            // rather than capping the whole mouth with a solid metal disc.
            b.Cylinder(new Vector3(0, .105f, 0), .045f, .045f, .0015f, "leather");
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                float radians = angle * Mathf.Deg2Rad;
                b.Box(new Vector3(Mathf.Cos(radians) * .052f, .107f, Mathf.Sin(radians) * .052f),
                    new Vector3(.004f, .005f, .043f), "iron", Quaternion.Euler(0, -angle, 0));
            }
            // A real U-shaped side handle: the middle is empty, with two short attachments.
            b.Box(new Vector3(.071f, .083f, 0), new Vector3(.042f, .014f, .018f), "ceramic");
            b.Box(new Vector3(.071f, .026f, 0), new Vector3(.042f, .014f, .018f), "ceramic");
            b.Box(new Vector3(.092f, .0545f, 0), new Vector3(.014f, .071f, .018f), "ceramic");
            return b.Finish(parent, "Enamel Coffee Mug", position, yaw);
        }

        private static void Collider(GameObject go, Vector3 centre, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<string> keys = new List<string>();
            private readonly List<List<int>> triangles = new List<List<int>>();

            private List<int> Indices(string key)
            {
                int index = keys.IndexOf(key);
                if (index < 0) { keys.Add(key); triangles.Add(new List<int>()); index = keys.Count - 1; }
                return triangles[index];
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string key)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                Indices(key).AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            private void Triangle(Vector3 a, Vector3 b, Vector3 c, string key)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a, b, c });
                uv.AddRange(new[] { new Vector2(.5f, .5f), Vector2.zero, Vector2.right });
                Indices(key).AddRange(new[] { i, i + 1, i + 2 });
            }

            public void Box(Vector3 centre, Vector3 size, string key, Quaternion? rotation = null)
            {
                Quaternion q = rotation ?? Quaternion.identity;
                Vector3 h = size * .5f;
                Vector3 a = centre + q * new Vector3(-h.x, -h.y, -h.z);
                Vector3 b = centre + q * new Vector3(h.x, -h.y, -h.z);
                Vector3 c = centre + q * new Vector3(h.x, h.y, -h.z);
                Vector3 d = centre + q * new Vector3(-h.x, h.y, -h.z);
                Vector3 e = centre + q * new Vector3(-h.x, -h.y, h.z);
                Vector3 f = centre + q * new Vector3(h.x, -h.y, h.z);
                Vector3 g = centre + q * new Vector3(h.x, h.y, h.z);
                Vector3 h1 = centre + q * new Vector3(-h.x, h.y, h.z);
                Quad(e, f, g, h1, key); Quad(b, a, d, c, key);
                Quad(f, b, c, g, key); Quad(a, e, h1, d, key);
                Quad(d, h1, g, c, key); Quad(a, b, f, e, key);
            }

            public void Cylinder(Vector3 centre, float bottomRadius, float topRadius, float height, string key, Quaternion? rotation = null)
            {
                const int sides = 8;
                Quaternion q = rotation ?? Quaternion.identity;
                Vector3 bottom = centre + q * new Vector3(0, -height / 2, 0);
                Vector3 top = centre + q * new Vector3(0, height / 2, 0);
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + .5f) * Mathf.PI * 2 / sides;
                    float b = (i + 1.5f) * Mathf.PI * 2 / sides;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 r = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                    Vector3 lowA = bottom + q * (p * bottomRadius), lowB = bottom + q * (r * bottomRadius);
                    Vector3 highA = top + q * (p * topRadius), highB = top + q * (r * topRadius);
                    Quad(lowA, highA, highB, lowB, key);
                    Triangle(top, highB, highA, key);
                    Triangle(bottom, lowA, lowB, key);
                }
            }

            public void BevelBox(Vector3 centre, Vector3 size, float bevel, string key, Quaternion? rotation = null)
            {
                Quaternion q = rotation ?? Quaternion.identity;
                Vector3 h = size * .5f;
                float cut = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .4f);
                var rings = new Vector3[4, 8];
                for (int ring = 0; ring < 4; ring++)
                {
                    bool end = ring == 0 || ring == 3;
                    float x = h.x - (end ? cut : 0), z = h.z - (end ? cut : 0);
                    float corner = end ? cut * .5f : cut;
                    float y = ring == 0 ? -h.y : ring == 1 ? -h.y + cut : ring == 2 ? h.y - cut : h.y;
                    Vector3[] profile =
                    {
                        new Vector3(-x + corner, y, -z), new Vector3(x - corner, y, -z),
                        new Vector3(x, y, -z + corner), new Vector3(x, y, z - corner),
                        new Vector3(x - corner, y, z), new Vector3(-x + corner, y, z),
                        new Vector3(-x, y, z - corner), new Vector3(-x, y, -z + corner)
                    };
                    for (int i = 0; i < 8; i++) rings[ring, i] = centre + q * profile[i];
                }
                for (int i = 0; i < 8; i++)
                {
                    int next = (i + 1) % 8;
                    for (int ring = 0; ring < 3; ring++)
                        Quad(rings[ring, i], rings[ring + 1, i], rings[ring + 1, next], rings[ring, next], key);
                    Triangle(centre + q * new Vector3(0, h.y, 0), rings[3, next], rings[3, i], key);
                    Triangle(centre + q * new Vector3(0, -h.y, 0), rings[0, i], rings[0, next], key);
                }
            }

            public GameObject Finish(Transform parent, string name, Vector3 position, float yaw)
            {
                EnsureFolder();
                var mesh = new Mesh { name = name + " Mesh" };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = keys.Count;
                for (int i = 0; i < keys.Count; i++) mesh.SetTriangles(triangles[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                string file = name;
                foreach (char invalid in Path.GetInvalidFileNameChars()) file = file.Replace(invalid, '_');
                AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(MeshFolder + "/" + file + " Mesh.asset"));
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(go, "Decorate ranger cabin");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = position;
                go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var materials = new Material[keys.Count];
                for (int i = 0; i < keys.Count; i++) materials[i] = CabinInteriorArt.Material(keys[i]);
                go.GetComponent<MeshRenderer>().sharedMaterials = materials;
                return go;
            }

            private static void EnsureFolder()
            {
                if (!AssetDatabase.IsValidFolder("Assets/VALockedCabin")) AssetDatabase.CreateFolder("Assets", "VALockedCabin");
                if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/VALockedCabin", "InteriorAssets");
            }
        }
    }
}
#endif
