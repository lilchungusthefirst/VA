using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace VACellularStation.Editor
{
    public static class CellularStationSetup
    {
        const string Folder = "Assets/CellularStationPS1";
        static float collisionXSign = 1;

        [MenuItem("Tools/VA Grind/Create Cellular Station Prefab")]
        public static void CreatePrefab()
        {
            string modelPath = Folder + "/Models/PS1_Cellular_Station.fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Import the entire CellularStationPS1 package first.");
            foreach (string directory in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(Folder + "/" + directory)) AssetDatabase.CreateFolder(Folder, directory);
            foreach (string name in new[] { "Station_Atlas_256", "Helipad_Marking_128" })
            {
                var textureImporter = AssetImporter.GetAtPath(Folder + "/Textures/" + name + ".png") as TextureImporter;
                if (textureImporter == null) throw new InvalidOperationException("Missing pixel texture: " + name);
                textureImporter.filterMode = FilterMode.Point;
                textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
                textureImporter.mipmapEnabled = false;
                textureImporter.wrapMode = TextureWrapMode.Clamp;
                textureImporter.maxTextureSize = 256;
                textureImporter.SaveAndReimport();
            }
            var shader = Shader.Find("CellularStationPS1/PS1 Faceted");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Cellular station shader is missing or has compile errors.");
            var materials = new Dictionary<string, Material>();
            materials.Add("PS1_Station_Atlas", MakeMaterial("PS1_Station_Atlas", shader, "Station_Atlas_256", Color.white, 0));
            materials.Add("PS1_Helipad_Marking", MakeMaterial("PS1_Helipad_Marking", shader, "Helipad_Marking_128", Color.white, 0));
            materials.Add("Beacon_Red_Emission", MakeMaterial("Beacon_Red_Emission", shader, null, new Color(.88f, .015f, .008f), .7f));
            materials.Add("Door_Lamp_Warm_Emission", MakeMaterial("Door_Lamp_Warm_Emission", shader, null, new Color(.95f, .72f, .30f), .45f));
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = true;
            importer.addCollider = false;
            foreach (var pair in materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new InvalidOperationException("Cellular station FBX import failed.");
            var root = new GameObject("PS1 Cellular Station");
            try
            {
                var instance = UnityEngine.Object.Instantiate(model, root.transform);
                instance.name = "Model";
                int triangles = 0, meshes = 0;
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || mesh.uv.Length != mesh.vertexCount) throw new InvalidOperationException("Missing geometry or UVs: " + filter.name);
                    triangles += mesh.triangles.Length / 3; meshes++;
                    // Smooth ramp replaces tread colliders; fence uses simple blocking panels.
                    if (filter.name == "Stairs" || filter.name == "Fence" || filter.name.Contains("Snow") || filter.name.Contains("Beacon") || filter.name == "Tower_Cables") continue;
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh;
                    collider.convex = false;
                }
                var collision = new GameObject("Simple Colliders"); collision.transform.SetParent(root.transform, false);
                // Derive axis conversion from exported markers, independent of FBX handedness.
                var origin = Find(instance.transform, "Collision_Origin").position;
                var axisX = Find(instance.transform, "Collision_Axis_X").position - origin;
                var axisY = Find(instance.transform, "Collision_Axis_Y").position - origin;
                var axisZ = Find(instance.transform, "Collision_Axis_Z").position - origin;
                collision.transform.position = origin;
                collision.transform.rotation = Quaternion.LookRotation(axisZ.normalized, axisY.normalized);
                collisionXSign = Mathf.Sign(Vector3.Dot(axisX, collision.transform.right));
                collision.transform.localScale = new Vector3(axisX.magnitude, axisY.magnitude, axisZ.magnitude);
                AddBox(collision.transform, "Ground", new Vector3(0, -.08f, 0), new Vector3(13.5f, .16f, 12.1f));
                AddBox(collision.transform, "Roof", new Vector3(0, 3.75f, 0), new Vector3(8.68f, .12f, 8.3f));
                // Coordinates below are in the marker frame. Openings align with door and stairs.
                AddBox(collision.transform, "Fence Front Left", new Vector3(-3.5f, .75f, -5.3f), new Vector3(5, 1.5f, .08f));
                AddBox(collision.transform, "Fence Front Right", new Vector3(2.585f, .75f, -5.3f), new Vector3(3.17f, 1.5f, .08f));
                AddBox(collision.transform, "Fence Left", new Vector3(-6, .75f, 0), new Vector3(.08f, 1.5f, 10.6f));
                AddBox(collision.transform, "Fence Right", new Vector3(6.05f, .75f, 0), new Vector3(.08f, 1.5f, 10.6f));
                AddBox(collision.transform, "Fence Rear", new Vector3(.025f, .75f, 5.3f), new Vector3(12.05f, 1.5f, .08f));
                CreateRamp(collision.transform);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Prefabs/PS1_Cellular_Station.prefab");
                AssetDatabase.SaveAssets(); Selection.activeObject = prefab;
                Debug.Log("CELLULAR_STATION_VALIDATED: " + meshes + " meshes; " + triangles + " triangles; point textures; 4 materials; static colliders; smooth stair ramp.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static Material MakeMaterial(string name, Shader shader, string texture, Color color, float glow)
        {
            string path = Folder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.mainTexture = texture == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Textures/" + texture + ".png");
            material.SetColor("_Color", color); material.SetFloat("_Glow", glow);
            EditorUtility.SetDirty(material); return material;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>()) if (child.name == name) return child;
            throw new InvalidOperationException("Missing FBX coordinate marker: " + name);
        }

        static void AddBox(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);go.transform.SetParent(parent, false);
            centre.x *= collisionXSign;
            var box = go.AddComponent<BoxCollider>();box.center = centre;box.size = size;
        }

        static void CreateRamp(Transform parent)
        {
            // Continuous walk surface follows the tread noses, ending exactly at the landing.
            float left = 4.36f, right = 5.74f, front = -5.77f, rear = -.13f, top = 4.905f;
            var mesh = new Mesh();mesh.name = "Cellular Station Stair Ramp";
            mesh.vertices = new[] {
                new Vector3(left,0,front),new Vector3(right,0,front),new Vector3(right,0,rear),new Vector3(left,0,rear),
                new Vector3(left,.005f,front),new Vector3(right,.005f,front),new Vector3(right,top,rear),new Vector3(left,top,rear)
            };
            mesh.triangles = new[] {4,7,6,4,6,5,0,1,2,0,2,3,0,4,5,0,5,1,3,2,6,3,6,7,0,3,7,0,7,4,1,5,6,1,6,2};
            if (collisionXSign < 0)
            {
                var vertices = mesh.vertices;for (int i = 0; i < vertices.Length; i++) vertices[i].x = -vertices[i].x;mesh.vertices = vertices;
                var indices = mesh.triangles;for (int i = 0; i < indices.Length; i += 3) { int temp = indices[i];indices[i] = indices[i + 2];indices[i + 2] = temp; }mesh.triangles = indices;
            }
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path = Folder + "/Models/Stair_Ramp_Collider.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, saved); UnityEngine.Object.DestroyImmediate(mesh); mesh = saved; }
            var go = new GameObject("Smooth Stair Ramp");go.transform.SetParent(parent, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
