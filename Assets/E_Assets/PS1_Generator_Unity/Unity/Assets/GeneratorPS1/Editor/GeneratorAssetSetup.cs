using System;
using UnityEngine;
using UnityEditor;

namespace VAGeneratorAsset.Editor
{
    public static class GeneratorAssetSetup
    {
        const string Folder = "Assets/GeneratorPS1";
        [MenuItem("Tools/VA Grind/Create Generator Asset Prefabs")]
        public static void CreatePrefabs()
        {
            string modelPath = Folder + "/Models/PS1_Generator.fbx";
            string texturePath = Folder + "/Textures/Generator_Pixel_Atlas.png";
            var mi = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var ti = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (mi == null || ti == null) throw new InvalidOperationException("Import the whole GeneratorPS1 package first.");
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false; mi.importLights = false; mi.importCameras = false;
            mi.SaveAndReimport();
            ti.filterMode = FilterMode.Point; ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 512; ti.SaveAndReimport();
            var shader = Shader.Find("GeneratorPS1/PS1 Faceted");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Generator shader is missing or has errors.");
            foreach (string f in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(Folder + "/" + f)) AssetDatabase.CreateFolder(Folder, f);
            string matPath = Folder + "/Materials/PS1_Generator.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = shader; mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath); EditorUtility.SetDirty(mat);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new InvalidOperationException("Generator FBX could not be imported.");
            var root = new GameObject("PS1 Generator Set");
            try
            {
                var instance = UnityEngine.Object.Instantiate(model, root.transform); instance.name = "Model";
                var filters = instance.GetComponentsInChildren<MeshFilter>();
                if (filters.Length != 2) throw new InvalidOperationException("Expected generator and electrical box meshes.");
                int triangles = 0;
                foreach (var mf in filters)
                {
                    var mesh = mf.sharedMesh;
                    if (mesh.uv.Length != mesh.vertexCount) throw new InvalidOperationException("Mesh UVs are missing.");
                    triangles += mesh.triangles.Length / 3;
                    mf.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    var collider = mf.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; collider.convex = false;
                    // Standalone prefabs retain each mesh's local ground-level pivot.
                    var single = UnityEngine.Object.Instantiate(mf.gameObject);
                    try
                    {
                        single.transform.position = Vector3.zero;
                        PrefabUtility.SaveAsPrefabAsset(single, Folder + "/Prefabs/" + mf.name + ".prefab");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(single); }
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Prefabs/PS1_Generator_Set.prefab");
                AssetDatabase.SaveAssets(); Selection.activeObject = prefab;
                Debug.Log("GENERATOR_ASSET_VALIDATED: " + triangles + " triangles, 2 meshes, UVs, material, static colliders and prefabs.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
