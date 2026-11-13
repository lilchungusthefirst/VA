#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace VAStamina.Editor
{
    public class StaminaSetup : EditorWindow
    {
        [SerializeField] private mvmt player;
        [SerializeField] private Texture2D frame;
        [SerializeField] private Texture2D fill;
        [SerializeField] private GameObject oldStaminaBar;

        [MenuItem("Tools/VA/Stamina/Setup Window")]
        public static void Open()
        {
            GetWindow<StaminaSetup>("VA Stamina").Show();
        }

        void OnEnable()
        {
            if (Selection.activeGameObject != null) player = Selection.activeGameObject.GetComponentInParent<mvmt>();
            mvmt[] players = Object.FindObjectsByType<mvmt>(FindObjectsInactive.Exclude);
            if (player == null && players.Length == 1) player = players[0];
            if (player != null && player.handsScript != null && player.handsScript.Stamina_full != null)
            {
                Transform old = player.handsScript.Stamina_full.transform;
                if (old.parent != null && old.parent.GetComponent<Canvas>() == null &&
                    old.parent.name.ToLowerInvariant().Contains("stamina")) old = old.parent;
                oldStaminaBar = old.gameObject;
            }
            StaminaBar existing = Object.FindObjectsByType<StaminaBar>(FindObjectsInactive.Include)
                .FirstOrDefault(x => x.player == player);
            if (existing != null) { frame = existing.frameTexture; fill = existing.fillTexture; }
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Bottom-left stamina bar", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Drag in your two original PNGs. The empty margins are cropped automatically for the images you supplied. Stop Play mode before setup.", MessageType.Info);
            player = (mvmt)EditorGUILayout.ObjectField("Player (mvmt)", player, typeof(mvmt), true);
            frame = (Texture2D)EditorGUILayout.ObjectField("Empty frame PNG", frame, typeof(Texture2D), false);
            fill = (Texture2D)EditorGUILayout.ObjectField("Green fill PNG", fill, typeof(Texture2D), false);
            oldStaminaBar = (GameObject)EditorGUILayout.ObjectField("Old stamina UI root", oldStaminaBar, typeof(GameObject), true);
            EditorGUILayout.HelpBox("Old stamina UI root: select only the old bar's parent from the Hierarchy. It will be disabled. Do not select your whole Canvas, player, or hotbar.", MessageType.None);
            GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode && player != null && frame != null && fill != null;
            if (GUILayout.Button("Create / update stamina bar", GUILayout.Height(34f)))
            {
                try { Setup(player, frame, fill, oldStaminaBar); }
                catch (System.Exception error) { Debug.LogException(error); }
            }
            GUI.enabled = true;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Controls: WASD, Shift, Space, hold left mouse.");
            EditorGUILayout.LabelField("At zero: fall, then stand still to recover.");
        }

        public static StaminaBar Setup(mvmt player, Texture2D frame, Texture2D fill, GameObject oldUI)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play mode first.");
            if (player == null || !player.gameObject.scene.IsValid()) throw new System.InvalidOperationException("Choose your player in the scene Hierarchy.");
            if (oldUI != null && (oldUI.GetComponent<RectTransform>() == null || oldUI.GetComponentInChildren<Graphic>(true) == null ||
                oldUI.GetComponentInChildren<StaminaBar>(true) != null))
                throw new System.InvalidOperationException("Old stamina UI root must be the old UI bar, not a world object or the new stamina bar.");
            if (oldUI != null && (oldUI.GetComponent<Canvas>() != null || oldUI.GetComponentInChildren<mvmt>(true) != null ||
                oldUI.GetComponentsInChildren<MonoBehaviour>(true).Any(x => x != null && x.GetType().Name.StartsWith("Hotbar"))))
                throw new System.InvalidOperationException("Choose only the old stamina bar. The player, whole Canvas and hotbar are protected.");
            ConfigureTexture(frame);
            ConfigureTexture(fill);
            Undo.RecordObject(player, "Configure stamina player");
            if (player.handsScript == null) player.handsScript = player.GetComponentInChildren<Hands>(true);
            if (player.cam == null)
            {
                Camera camera = player.GetComponentInChildren<Camera>(true);
                if (camera != null) player.cam = camera.transform;
            }
            if (player.handsScript != null)
            {
                Hands hands = player.handsScript;
                Undo.RecordObject(hands, "Configure stamina climbing");
                hands.Player = player.transform;
                // The original 20-unit reach could grab walls from across the room.
                if (hands.distance > 2f || hands.distance <= 0f) hands.distance = 1.2f;
                if (hands.sphere_radius <= 0f) hands.sphere_radius = 0.2f;
                if (hands.maxwallLookAngle <= 0f) hands.maxwallLookAngle = 80f;
                if (oldUI != null && hands.Stamina_full != null && hands.Stamina_full.transform.IsChildOf(oldUI.transform))
                    hands.Stamina_full = null;
                EditorUtility.SetDirty(hands);
                if (hands.wallmask.value == 0) Debug.LogWarning("Hands > Wallmask is empty. Select your existing climbable-wall layer.", hands);
            }
            else Debug.LogWarning("Assign your Hands component to mvmt > Hands Script to enable climbing.", player);
            StaminaBar view = Object.FindObjectsByType<StaminaBar>(FindObjectsInactive.Include)
                .FirstOrDefault(x => x.player == player && x.gameObject.scene == player.gameObject.scene);
            if (view == null)
            {
                GameObject root = new GameObject("VA Stamina UI", typeof(RectTransform));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, player.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(root, "Create stamina UI");
                view = Undo.AddComponent<StaminaBar>(root);
            }
            Undo.RecordObject(view, "Configure stamina images");
            view.player = player;
            view.frameTexture = frame;
            view.fillTexture = fill;
            view.Build();
            view.Refresh();
            if (!view.gameObject.activeSelf)
            {
                Undo.RecordObject(view.gameObject, "Show stamina UI");
                view.gameObject.SetActive(true);
            }
            if (oldUI != null)
            {
                Undo.RecordObject(oldUI, "Hide old stamina UI");
                oldUI.SetActive(false);
            }
            EditorUtility.SetDirty(view);
            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Selection.activeGameObject = view.gameObject;
            Debug.Log("Stamina ready. Save the scene. Adjust Bar Size / Margin on VA Stamina UI if needed.", view);
            return view;
        }

        private static void ConfigureTexture(Texture2D texture)
        {
            if (texture == null) throw new System.InvalidOperationException("Assign both PNG textures first.");
            TextureImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
            if (importer == null) return;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
    }
}
#endif
