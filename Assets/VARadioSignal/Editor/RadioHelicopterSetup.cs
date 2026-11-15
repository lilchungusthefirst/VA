using System;
using UnityEditor;
using UnityEngine;

namespace VARadioSignal.Editor
{
    /// <summary>Adapts the imported PS1 aircraft to the existing deterministic rescue animation.</summary>
    public static class RadioHelicopterSetup
    {
        private const string Imported = "Assets/PS1_Rescue_Helicopter_Unity/Unity/Assets/RescueHelicopterPS1";
        private const string PrefabPath = RadioSetup.Folder + "/PS1_Rescue_Helicopter_Animated.prefab";

        public static bool TryBuild(Transform parent, RadioPresentation view)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Imported + "/Models/PS1_Rescue_Helicopter.fbx") == null)
                    return false;
                prefab = CreatePrefab();
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(instance, "Install PS1 rescue helicopter");
            view.helicopter = instance.transform;
            view.mainRotor = instance.transform.Find("Main Rotor Animation");
            view.tailRotor = instance.transform.Find("Tail Rotor Animation");
            return true;
        }

        private static GameObject CreatePrefab()
        {
            var texturePath = Imported + "/Textures/Rescue_Pixel_Atlas.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            var shader = Shader.Find("RescueHelicopterPS1/PS1 Faceted");
            if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Imported helicopter shader is unavailable or has errors.");
            var materialPath = RadioSetup.Folder + "/PS1_Rescue_Helicopter.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "PS1 Rescue Helicopter" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            EditorUtility.SetDirty(material);

            var root = new GameObject("PS1 Rescue Helicopter - Animated");
            try
            {
                var alignment = new GameObject("Model Alignment").transform;
                alignment.SetParent(root.transform, false);
                // Imported nose is +X; the rescue flight controller points local +Z along the approach.
                alignment.localRotation = Quaternion.Euler(0, -90, 0);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Imported + "/Models/PS1_Rescue_Helicopter.fbx");
                var model = UnityEngine.Object.Instantiate(source, alignment);
                model.name = "Imported PS1 Rescue Helicopter";
                var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
                if (renderers.Length != 3) throw new InvalidOperationException("Expected body and two rotor meshes.");
                foreach (var renderer in renderers) renderer.sharedMaterial = material;
                var body = Array.Find(renderers, r => r.name == "Helicopter_Body");
                if (body == null) throw new InvalidOperationException("Helicopter body missing.");
                // Match the previous aircraft's cabin-centred flight origin without altering imported scale.
                alignment.localPosition = Vector3.down * body.bounds.center.y;
                Transform main = null, tail = null;
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                {
                    if (part.name == "MainRotor_Pivot") main = part;
                    if (part.name == "TailRotor_Pivot") tail = part;
                }
                if (main == null || tail == null) throw new InvalidOperationException("Imported rotor pivots missing.");
                // Wrapper axes match RadioPresentation (+Y main, +X tail). Preserve FBX bind transforms below them.
                WrapRotor(root.transform, main, "Main Rotor Animation");
                WrapRotor(root.transform, tail, "Tail Rotor Animation");
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void WrapRotor(Transform root, Transform importedPivot, string name)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(root, false);
            pivot.position = importedPivot.position;
            importedPivot.SetParent(pivot, true);
        }

        [MenuItem("Tools/VA Grind/Use Imported PS1 Rescue Helicopter")]
        public static void ReplaceCurrent()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Exit Play mode before installing the aircraft.");
            var view = UnityEngine.Object.FindAnyObjectByType<RadioPresentation>();
            if (view == null || view.helicopter == null) throw new InvalidOperationException("Radio rescue setup not found.");
            var old = view.helicopter;
            Undo.RecordObject(view, "Replace rescue helicopter");
            if (!TryBuild(old.parent, view)) throw new InvalidOperationException("Imported PS1 helicopter not found.");
            view.helicopter.SetPositionAndRotation(old.position, old.rotation);
            view.helicopter.gameObject.SetActive(old.gameObject.activeSelf);
            if (view.rotorSource != null && view.rotorSource.transform.IsChildOf(old))
            {
                Undo.SetTransformParent(view.rotorSource.transform, view.helicopter, "Move rotor sound");
                view.rotorSource.transform.localPosition = Vector3.zero;
            }
            Undo.DestroyObjectImmediate(old.gameObject);
            EditorUtility.SetDirty(view);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        }
    }
}
