using System;
using UnityEditor;
using UnityEngine;

namespace VAWoodenSign.Editor
{
    public static class WoodenSignSetup
    {
        const string Folder = "Assets/WoodenSignPS1";
        [MenuItem("Tools/VA Grind/Create Wooden Sign Prefab")]
        public static void CreatePrefab()
        {
            string modelPath = Folder + "/Models/PS1_Wooden_Sign.fbx";
            string texturePath = Folder + "/Textures/Sign_Pixel_Atlas.png";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null || textureImporter == null)
                throw new InvalidOperationException("Import the complete WoodenSignPS1 package first.");
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importLights = false;
            importer.importCameras = false;
            importer.SaveAndReimport();
            textureImporter.filterMode = FilterMode.Point;
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.mipmapEnabled = false;
            textureImporter.wrapMode = TextureWrapMode.Clamp;
            textureImporter.maxTextureSize = 512;
            textureImporter.SaveAndReimport();
            var shader = Shader.Find("WoodenSignPS1/PS1 Faceted");
            if (shader == null || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Wooden sign shader is missing or failed to compile.");
            foreach (string name in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(Folder + "/" + name)) AssetDatabase.CreateFolder(Folder, name);
            string materialPath = Folder + "/Materials/PS1_Wooden_Sign.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            EditorUtility.SetDirty(material);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null) throw new InvalidOperationException("Unable to load the FBX.");
            var root = new GameObject("PS1 Wooden Ranger Sign");
            try
            {
                var model = UnityEngine.Object.Instantiate(source, root.transform);
                model.name = "Model";
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length != 1) throw new InvalidOperationException("Expected one sign mesh.");
                var bounds = renderers[0].bounds;
                if (Mathf.Abs(bounds.size.y - 1.69f) > .03f)
                    throw new InvalidOperationException("Unexpected sign height: " + bounds.size.y);
                foreach (var renderer in renderers) renderer.sharedMaterial = material;
                model.transform.localPosition -= Vector3.up * bounds.min.y;
                int triangles = 0;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    triangles += mf.sharedMesh.triangles.Length / 3;
                    if (mf.sharedMesh.uv.Length != mf.sharedMesh.vertexCount)
                        throw new InvalidOperationException("Sign UVs are missing.");
                    var collider = mf.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mf.sharedMesh;
                    collider.convex = false;
                }
                string path = Folder + "/Prefabs/PS1_Wooden_Sign.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                AssetDatabase.SaveAssets();
                Selection.activeObject = prefab;
                Debug.Log("WOODEN_SIGN_VALIDATED: " + triangles + " triangles. Prefab: " + path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
