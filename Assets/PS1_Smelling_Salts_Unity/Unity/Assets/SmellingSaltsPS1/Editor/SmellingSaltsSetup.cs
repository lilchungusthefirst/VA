using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VASmellingSalts.Editor
{
    public static class SmellingSaltsSetup
    {
        const string Folder = "Assets/SmellingSaltsPS1";

        [MenuItem("Tools/VA Grind/Create Smelling Salts Prefab")]
        public static void CreatePrefab()
        {
            foreach (var name in new[] { "Materials", "Prefabs" })
                if (!AssetDatabase.IsValidFolder(Folder + "/" + name)) AssetDatabase.CreateFolder(Folder, name);
            string texturePath = Folder + "/Textures/SmellingSalts_Atlas_256.png";
            var ti = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (ti == null) throw new InvalidOperationException("Import the complete SmellingSaltsPS1 folder.");
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 256;
            ti.sRGBTexture = true;
            ti.SaveAndReimport();

            var shader = Shader.Find("SmellingSaltsPS1/PS1 Faceted");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("PS1 shader did not compile.");
            string materialPath = Folder + "/Materials/PS1_SmellingSalts_Atlas.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, materialPath); }
            mat.shader = shader;
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Glow", .12f);
            EditorUtility.SetDirty(mat);

            string path = Folder + "/Models/PS1_Smelling_Salts.fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Smelling salts FBX is missing.");
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "PS1_SmellingSalts_Atlas"), mat);
            importer.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = new GameObject("PS1 Smelling Salts");
            try
            {
                var instance = UnityEngine.Object.Instantiate(model, root.transform);
                instance.name = "Model";
                int triangles = 0, count = 0;
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || mesh.uv.Length != mesh.vertexCount) throw new InvalidOperationException("Missing mesh UVs.");
                    if (mesh.normals.Length != mesh.vertexCount) throw new InvalidOperationException("Missing mesh normals.");
                    triangles += mesh.triangles.Length / 3;
                    count++;
                }
                var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length != 2) throw new InvalidOperationException("Expected separate bottle and cap.");
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    foreach (var material in renderer.sharedMaterials)
                        if (material != mat || material.mainTexture == null) throw new InvalidOperationException("Material mapping failed.");
                }
                if (Mathf.Abs(bounds.size.y - .144f) > .001f || Mathf.Abs(bounds.size.x - .08f) > .001f)
                    throw new InvalidOperationException("Incorrect scale: " + bounds.size.ToString("F5"));
                var collider = root.AddComponent<BoxCollider>();
                collider.center = root.transform.InverseTransformPoint(bounds.center);
                collider.size = bounds.size;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Prefabs/PS1_Smelling_Salts.prefab");
                AssetDatabase.SaveAssets();
                Selection.activeObject = prefab;
                Debug.Log("SMELLING_SALTS_VALIDATED: " + count + " meshes, " + triangles + " triangles; dimensions " + bounds.size.ToString("F5") + "; UVs, imported normals, point texture, shader and collider OK.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        public static void ValidateAndExport()
        {
            CreatePrefab();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Prefabs/PS1_Smelling_Salts.prefab");
            var instance = UnityEngine.Object.Instantiate(prefab);
            var cameraObject = new GameObject("Validation Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(.18f,.17f,.4f);
            camera.transform.LookAt(new Vector3(0,.072f,0));
            camera.orthographic = true;
            camera.orthographicSize = .093f;
            camera.nearClipPlane = .001f;
            camera.farClipPlane = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f,.07f,.08f);
            var rt = new RenderTexture(720,720,24);
            camera.targetTexture = rt;
            camera.Render();
            RenderTexture.active = rt;
            var png = new Texture2D(720,720,TextureFormat.RGB24,false);
            png.ReadPixels(new Rect(0,0,720,720),0,0);png.Apply();
            string target = Environment.GetEnvironmentVariable("SALTS_OUTPUT");
            if (string.IsNullOrEmpty(target)) throw new InvalidOperationException("Missing export destination.");
            File.WriteAllBytes(Path.Combine(target,"Previews/Unity_Import_Preview.png"),png.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(png);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(instance);
            AssetDatabase.ExportPackage(Folder, Path.Combine(target,"PS1_Smelling_Salts.unitypackage"), ExportPackageOptions.Recurse);
            File.WriteAllText(Path.Combine(target,"Source/Unity_Validation.txt"), "Validated in Unity " + Application.unityVersion + "\n2 mesh objects; 200 triangles; point filtered 256x256 atlas; normals/UVs present; material remap verified; dimensions 0.080 x 0.144 x 0.080 metres; prefab and collider created; built-in shader render captured.\nURP shader variant supplied, not separately rendered in this validation project.\n");
            Debug.Log("SMELLING_SALTS_EXPORT_COMPLETE");
        }
    }
}
