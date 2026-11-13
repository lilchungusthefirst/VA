#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VAHotbar;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace VAInventoryDragDrop.Editor
{
    public static class InventorySetup
    {
        [MenuItem("Tools/VA/Inventory/Add Backpack to Scene")]
        public static void AddBackpack()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before setup."); return; }
            var scene = SceneManager.GetActiveScene();
            var existing = InScene<BackpackDragDrop>(scene);
            if (existing.Length > 0)
            {
                Selection.activeGameObject = existing[0].gameObject;
                Debug.Log("Backpack already exists. Existing slots and settings were preserved.", existing[0]); return;
            }
            HotbarController hotbar = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<HotbarController>() : null;
            if (hotbar == null)
            {
                var bars = InScene<HotbarController>(scene);
                if (bars.Length != 1) { Debug.LogError("Select your VA Hotbar object in the Hierarchy first. Exactly one player hotbar must be selected."); return; }
                hotbar = bars[0];
            }
            if (hotbar.gameObject.scene != scene) { Debug.LogError("Select a hotbar in the active scene."); return; }
            const string path = "Assets/VAInventoryDragDrop/Art/Backpack.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput; importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false; importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
                importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) { Debug.LogError("Backpack.png is missing. Import the entire inventory package."); return; }
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Add VA backpack inventory");
            var go = new GameObject("VA Backpack Inventory - Drag and Drop");
            SceneManager.MoveGameObjectToScene(go, scene); Undo.RegisterCreatedObjectUndo(go, "Add backpack");
            var inventory = Undo.AddComponent<BackpackDragDrop>(go);
            inventory.hotbar = hotbar; inventory.backpackTexture = texture;
            if (hotbar.view == null)
            {
                Undo.RecordObject(hotbar, "Connect hotbar view"); hotbar.view = hotbar.GetComponent<HotbarView>();
            }
            var movement = hotbar.gameplayController;
            if (movement == null && hotbar.playerCamera != null)
                movement = hotbar.playerCamera.GetComponentsInParent<MonoBehaviour>(true).FirstOrDefault(x => x != null && x.GetType().Name == "mvmt");
            var root = movement != null ? movement.transform : hotbar.playerRoot;
            inventory.playerBody = root != null ? root.GetComponent<Rigidbody>() : null;
            var controls = root != null ? root.GetComponentsInChildren<MonoBehaviour>(true).Where(x => x != null && x.GetType().Name == "Hands").Cast<Behaviour>().ToList() : new System.Collections.Generic.List<Behaviour>();
            if (movement != null) controls.Insert(0, movement);
            inventory.controlsToDisable = controls.Distinct().ToArray();
            if (movement == null) Debug.LogWarning("Assign your movement and camera scripts to Controls To Disable on the backpack component.", inventory);
            foreach (var events in InScene<EventSystem>(scene))
            {
                if (!events.isActiveAndEnabled) continue;
#if ENABLE_INPUT_SYSTEM
                var module = events.GetComponent<InputSystemUIInputModule>();
                if (module == null) module = Undo.AddComponent<InputSystemUIInputModule>(events.gameObject);
                Undo.RecordObject(module, "Enable inventory mouse input"); module.enabled = true;
                if (module.actionsAsset == null) module.AssignDefaultActions();
                var legacy = events.GetComponent<StandaloneInputModule>();
                if (legacy != null) { Undo.RecordObject(legacy, "Use Input System UI"); legacy.enabled = false; }
#else
                var module = events.GetComponent<StandaloneInputModule>();
                if (module == null) module = Undo.AddComponent<StandaloneInputModule>(events.gameObject);
                Undo.RecordObject(module, "Enable UI"); module.enabled = true;
#endif
            }
            // Hide only the inspected unfinished backpack panel; keep other HUDs intact.
            foreach (var image in InScene<RawImage>(scene))
            {
                var oldSlots = image.transform.Find("slots");
                if (image.name != "inventory" || oldSlots == null || oldSlots.childCount != 20 || oldSlots.GetComponent<GridLayoutGroup>() == null) continue;
                Undo.RecordObject(image.gameObject, "Hide old backpack panel"); image.gameObject.SetActive(false);
            }
            EditorUtility.SetDirty(inventory); EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = go;
            Debug.Log("Backpack ready. Save the scene, press Play, then TAB. Drag between all 20 backpack slots and 4 hotbar slots. F collects items; 1-4 select the hotbar when closed.", go);
        }
        private static T[] InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true)).ToArray();
    }
}
#endif
