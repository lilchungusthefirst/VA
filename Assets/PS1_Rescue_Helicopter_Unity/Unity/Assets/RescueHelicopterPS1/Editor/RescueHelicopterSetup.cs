using System;
using UnityEditor;
using UnityEngine;

namespace VARescueHelicopter.Editor
{
    public static class RescueHelicopterSetup
    {
        const string Folder = "Assets/RescueHelicopterPS1";

        [MenuItem("Tools/VA Grind/Create Rescue Helicopter Prefab")]
        public static void CreatePrefab()
        {
            const string modelPath = Folder + "/Models/PS1_Rescue_Helicopter.fbx";
            const string texturePath = Folder + "/Textures/Rescue_Pixel_Atlas.png";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null || textureImporter == null)
            {
                Debug.LogError("Import the complete RescueHelicopterPS1 folder before running setup.");
                return;
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importLights = false;
            importer.importCameras = false;
            importer.SaveAndReimport();
            textureImporter.filterMode = FilterMode.Point;
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.mipmapEnabled = false;
            textureImporter.wrapMode = TextureWrapMode.Clamp;
            textureImporter.maxTextureSize = 256;
            textureImporter.SaveAndReimport();
            var shader = Shader.Find("RescueHelicopterPS1/PS1 Faceted");
            if (shader == null || ShaderUtil.ShaderHasError(shader))
            {
                Debug.LogError("PS1 shader missing or could not compile. Check the Console and import the complete package.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(Folder + "/Materials")) AssetDatabase.CreateFolder(Folder, "Materials");
            if (!AssetDatabase.IsValidFolder(Folder + "/Prefabs")) AssetDatabase.CreateFolder(Folder, "Prefabs");
            string materialPath = Folder + "/Materials/PS1_Rescue.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "PS1_Rescue" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            EditorUtility.SetDirty(material);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null) { Debug.LogError("Unity could not load the FBX."); return; }
            var root = new GameObject("PS1 Rescue Helicopter");
            try
            {
                var model = UnityEngine.Object.Instantiate(source, root.transform);
                model.name = "Model";
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Imported FBX has no meshes.");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    renderer.sharedMaterial = material;
                    bounds.Encapsulate(renderer.bounds);
                }
                if (bounds.size.y < 3.5f || bounds.size.y > 4.5f)
                    throw new InvalidOperationException("Unexpected FBX height: " + bounds.size.y + " m. Check Model Scale Factor (normally 1).");
                model.transform.localPosition -= Vector3.up * bounds.min.y;
                bool main = false, tail = false;
                foreach (var child in model.GetComponentsInChildren<Transform>())
                {
                    main |= child.name == "MainRotor_Pivot";
                    tail |= child.name == "TailRotor_Pivot";
                }
                if (!main || !tail) throw new InvalidOperationException("Rotor pivots are missing.");
                // A simple cabin collider; add further colliders to suit your rescue sequence.
                var bodyRenderer = Array.Find(renderers, r => r.name == "Helicopter_Body");
                if (bodyRenderer != null)
                {
                    var collider = root.AddComponent<BoxCollider>();
                    collider.center = new Vector3(-.7f, 1.5f, 0);
                    collider.size = new Vector3(5.5f, 2f, 2.15f);
                }
                string path = Folder + "/Prefabs/PS1_Rescue_Helicopter.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                AssetDatabase.SaveAssets();
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("Rescue helicopter prefab created: " + path + ". Drag it into your scene.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
