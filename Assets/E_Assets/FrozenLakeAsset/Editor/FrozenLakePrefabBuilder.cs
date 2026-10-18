#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FrozenLakeAlpine.Editor
{
    /// <summary>
    /// Optional, explicit menu tool. Never runs automatically during asset import.
    /// Place this file inside an Editor folder in a Unity project.
    /// </summary>
    public static class FrozenLakePrefabBuilder
    {
        private const string VisualFile = "FrozenLake_Alpine.fbx";
        private const string CollisionFile = "FrozenLake_Collision.fbx";
        private const string PaletteFile = "FrozenLake_Palette.png";
        private const string MenuPath = "Assets/Frozen Lake/Create prefab from selected FBX";

        [MenuItem(MenuPath, false, 30)]
        private static void CreatePrefab()
        {
            string visualPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            string folder = Path.GetDirectoryName(visualPath).Replace('\\', '/');
            string collisionPath = folder + "/" + CollisionFile;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(collisionPath) == null)
            {
                EditorUtility.DisplayDialog("Frozen Lake", "Put " + CollisionFile +
                    " beside " + VisualFile + " before creating the prefab.", "OK");
                return;
            }

            GameObject root = null;
            try
            {
                Shader shader = GetSupportedShader();
                string palettePath = folder + "/" + PaletteFile;
                Texture2D palette = ConfigurePalette(palettePath);
                ConfigureModel(visualPath, false);
                ConfigureModel(collisionPath, true);
                GameObject visualAsset = AssetDatabase.LoadAssetAtPath<GameObject>(visualPath);
                GameObject collisionAsset = AssetDatabase.LoadAssetAtPath<GameObject>(collisionPath);
                if (visualAsset == null || collisionAsset == null)
                    throw new InvalidOperationException("One of the FBX assets failed to import.");

                root = new GameObject("FrozenLake_Alpine");
                GameObject visuals = (GameObject)PrefabUtility.InstantiatePrefab(visualAsset);
                PrefabUtility.UnpackPrefabInstance(visuals, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visuals.name = "Visuals";
                visuals.transform.SetParent(root.transform, false);
                GameObject collision = (GameObject)PrefabUtility.InstantiatePrefab(collisionAsset);
                PrefabUtility.UnpackPrefabInstance(collision, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                collision.name = "Collision";
                collision.transform.SetParent(root.transform, false);

                // Both imported hierarchies retain the same coordinate conversion.
                // Never reset individual imported object transforms.
                int colliderCount = 0;
                bool hasMain = false;
                foreach (MeshFilter filter in collision.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null ||
                        !filter.name.StartsWith("Collision_", StringComparison.OrdinalIgnoreCase))
                        continue;

                    MeshCollider collider = filter.GetComponent<MeshCollider>();
                    if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.convex = false;
                    collider.isTrigger = false;
                    collider.sharedMesh = filter.sharedMesh;
                    filter.gameObject.SetActive(true);
                    colliderCount++;
                    hasMain |= filter.name.Equals("Collision_Main", StringComparison.OrdinalIgnoreCase);
                }
                if (!hasMain)
                    throw new InvalidOperationException("Collision_Main was not found in the collision FBX.");

                string generatedFolder = AssetDatabase.GenerateUniqueAssetPath(folder + "/FrozenLake_Unity");
                string generatedName = Path.GetFileName(generatedFolder);
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(folder, generatedName)))
                    throw new InvalidOperationException("Could not create the prefab output folder.");
                ApplyPaletteMaterials(visuals, shader, palette, generatedFolder);

                foreach (Renderer renderer in collision.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.isStatic = true;

                string prefabPath = generatedFolder + "/FrozenLake_Alpine.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                if (prefab == null) throw new InvalidOperationException("Unity could not save the prefab.");

                Bounds bounds = new Bounds();
                bool hasBounds = false;
                foreach (Renderer renderer in visuals.GetComponentsInChildren<Renderer>(true))
                {
                    if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                Debug.Log("Frozen Lake prefab created: " + prefabPath + ". " + colliderCount +
                    " static mesh colliders. Visual bounds in meters (X,Y,Z): " + bounds.size.ToString("F2") +
                    ". Check materials and test your character controller before shipping.", prefab);
                AssetDatabase.SaveAssets();
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Frozen Lake", exception.Message, "OK");
            }
            finally
            {
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateSelection()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                Path.GetFileName(path).Equals(VisualFile, StringComparison.OrdinalIgnoreCase) &&
                AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        }

        private static void ConfigureModel(string path, bool collision)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Missing model importer for " + path);
            importer.globalScale = 1f;
            importer.useFileScale = true;
#if UNITY_2020_2_OR_NEWER
            importer.bakeAxisConversion = true;
#endif
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            // The small collision mesh remains readable for runtime physics/navmesh workflows.
            // The larger visual mesh does not need a retained CPU copy.
            importer.isReadable = collision;
            importer.SaveAndReimport();
        }

        private static Shader GetSupportedShader()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            string shaderName;
            if (pipeline == null) shaderName = "Standard";
            else if (pipeline.GetType().Name.IndexOf("UniversalRenderPipeline", StringComparison.Ordinal) >= 0)
                shaderName = "Universal Render Pipeline/Lit";
            else throw new NotSupportedException("The prefab helper supports Built-in and URP. " +
                "For HDRP or a custom render pipeline, follow the manual material and collider setup in README_Unity.md.");
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Required shader is unavailable: " + shaderName);
            return shader;
        }

        private static Texture2D ConfigurePalette(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Put " + PaletteFile + " beside the two FBXs.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
            Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (palette == null) throw new InvalidOperationException("Unity could not load the palette texture.");
            return palette;
        }

        private static void ApplyPaletteMaterials(GameObject visuals, Shader shader, Texture2D palette, string folder)
        {
            var materials = new Dictionary<string, Material>();
            foreach (Renderer renderer in visuals.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string sourceName = slots[i] == null ? "" : slots[i].name;
                    string role;
                    float smoothness;
                    if (sourceName.StartsWith("Ice_Palette", StringComparison.Ordinal))
                    { role = "Ice_Palette"; smoothness = 0.935f; }
                    else if (sourceName.StartsWith("SnowRock_Palette", StringComparison.Ordinal))
                    { role = "SnowRock_Palette"; smoothness = 0.14f; }
                    else if (sourceName.StartsWith("Frost_Palette", StringComparison.Ordinal))
                    { role = "Frost_Palette"; smoothness = 0.62f; }
                    else throw new InvalidOperationException("Unexpected visual material '" + sourceName +
                        "' on " + renderer.name + ". Restore the FBX material names or assign materials manually.");

                    Material material;
                    if (!materials.TryGetValue(role, out material))
                    {
                        material = new Material(shader) { name = role };
                        material.mainTexture = palette;
                        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", palette);
                        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
                        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
                        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
                        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
                        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
                        if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 1f);
                        if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 1f);
                        if (material.HasProperty("_EnvironmentReflections")) material.SetFloat("_EnvironmentReflections", 1f);
                        material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        material.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
                        material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        AssetDatabase.CreateAsset(material, folder + "/" + role + ".mat");
                        materials.Add(role, material);
                    }
                    slots[i] = material;
                }
                renderer.sharedMaterials = slots;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
        }
    }
}
#endif
