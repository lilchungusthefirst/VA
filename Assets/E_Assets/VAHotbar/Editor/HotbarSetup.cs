#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VAHotbar.Editor
{
    public static class HotbarSetup
    {
        private const string Art = "Assets/VAHotbar/Art/Hotbar.png";
        [MenuItem("Tools/VA/Hotbar/1 - Add Hotbar to Scene")]
        public static void AddHotbar()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
            var scene = SceneManager.GetActiveScene();
            var existing = Object.FindObjectsByType<HotbarController>(FindObjectsInactive.Include).FirstOrDefault(x => x.gameObject.scene == scene);
            if (existing != null) { Selection.activeGameObject = existing.gameObject; Debug.Log("Hotbar already exists; selected it without changing its settings.", existing); return; }
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Where(x => x.gameObject.scene == scene).ToArray();
            Camera camera = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInChildren<Camera>() : null;
            if (camera == null) camera = cameras.FirstOrDefault(x => x.CompareTag("MainCamera"));
            if (camera == null && cameras.Length == 1) camera = cameras[0];
            if (camera == null) { Debug.LogError("Select your player or player camera in the Hierarchy, then run Add Hotbar again."); return; }
            var movement = camera.GetComponentsInParent<MonoBehaviour>(true).FirstOrDefault(x => x != null && x.GetType().Name == "mvmt");
            var body = camera.GetComponentInParent<Rigidbody>();
            Transform player = movement != null ? movement.transform : body != null ? body.transform : camera.transform;
            var go = new GameObject("VA Hotbar");
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "Add VA Hotbar");
            var controller = Undo.AddComponent<HotbarController>(go);
            var view = Undo.AddComponent<HotbarView>(go);
            controller.playerCamera = camera;
            controller.playerRoot = player;
            controller.gameplayController = movement;
            controller.view = view;
            view.controller = controller;
            ConfigureTexture(Art);
            view.hotbarTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art);
            string framePath = "Assets/VAHotbar/Art/Selection.png";
            ConfigureTexture(framePath);
            view.selectionTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(framePath);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = go;
            Debug.Log("VA Hotbar added. Assign your yellow PNG to Hotbar View > Selection Texture, then save the scene. F picks up; 1-4 select.", go);
        }

        [MenuItem("Tools/VA/Hotbar/2 - Make Selected Object Pickable")]
        public static void MakePickable()
        {
            var go = Selection.activeGameObject;
            if (EditorApplication.isPlayingOrWillChangePlaymode || go == null || !go.scene.IsValid())
            { Debug.LogWarning("Stop Play mode, then select an item object in the scene Hierarchy."); return; }
            var pickup = go.GetComponent<HotbarPickup>();
            if (pickup == null) pickup = Undo.AddComponent<HotbarPickup>(go);
            if (!go.GetComponentsInChildren<Collider>(true).Any(x => !x.isTrigger))
                Undo.AddComponent<BoxCollider>(go);
            EditorSceneManager.MarkSceneDirty(go.scene);
            EditorGUIUtility.PingObject(pickup);
            Debug.Log("Pickable component added. Drag the matching item asset into its Item field. Check that the collider encloses the model.", pickup);
        }

        [MenuItem("Tools/VA/Hotbar/3 - Configure Selected PNG for Pixel UI")]
        public static void ConfigureSelected()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (AssetImporter.GetAtPath(path) is TextureImporter) ConfigureTexture(path);
            else Debug.LogWarning("Select a PNG texture in the Project window first.");
        }

        private static void ConfigureTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
    }
}
#endif
