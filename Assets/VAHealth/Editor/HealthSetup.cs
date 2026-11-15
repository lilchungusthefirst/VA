#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using VAHotbar;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace VAHealth.Editor
{
    public static class HealthSetup
    {
        [MenuItem("Tools/VA/Health/Add Health System")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode before adding health."); return; }
            var scene = SceneManager.GetActiveScene();
            mvmt selected = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<mvmt>() : null;
            var players = UnityEngine.Object.FindObjectsByType<mvmt>(FindObjectsInactive.Include)
                .Where(x => x.gameObject.scene == scene).ToArray();
            if (selected == null && players.Length == 1) selected = players[0];
            if (selected == null || selected.gameObject.scene != scene)
            { Debug.LogError("Select your Player object (the object with mvmt) in the Hierarchy, then run Tools > VA > Health > Add Health System."); return; }
            Setup(selected);
        }
        public static HealthHUD Setup(mvmt movement)
        {
            string script = AssetDatabase.FindAssets("HealthSetup t:MonoScript").Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.EndsWith("/VAHealth/Editor/HealthSetup.cs", StringComparison.Ordinal));
            if (script == null) throw new InvalidOperationException("Import the entire VAHealth folder, including Art, Audio and Editor.");
            string root = script.Substring(0, script.Length - "/Editor/HealthSetup.cs".Length);
            var frame = ImportTexture(root + "/Art/HealthFrame.png");
            var fill = ImportTexture(root + "/Art/HealthFill.png");
            var death = ImportTexture(root + "/Art/Unconscious.png");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(root + "/Audio/LowHealthBreathing.mp3");
            var unconsciousClip = AssetDatabase.LoadAssetAtPath<AudioClip>(root + "/Audio/UnconsciousAmbience.mp3");
            var damageClip = AssetDatabase.LoadAssetAtPath<AudioClip>(root + "/Audio/DamageHurt.mp3");
            var material = AssetDatabase.LoadAssetAtPath<Material>(root + "/Art/HealthFrame.mat");
            var buttonMaterial = AssetDatabase.LoadAssetAtPath<Material>(root + "/Art/UnconsciousButton.mat");
            if (frame == null || fill == null || death == null || clip == null || unconsciousClip == null || damageClip == null || material == null || buttonMaterial == null)
                throw new InvalidOperationException("A health asset is missing. Copy the WHOLE VAHealth folder from the ZIP, not just its scripts.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Add VA health system");
            var health = movement.GetComponent<PlayerHealth>();
            if (health == null)
            {
                health = Undo.AddComponent<PlayerHealth>(movement.gameObject);
                health.landingLayers = movement.groundMask;
            }
            Undo.RecordObject(health, "Connect health"); health.movement = movement;
            health.damageClip = damageClip;
            var scripts = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include)
                .Where(x => x != null && x.gameObject.scene == movement.gameObject.scene).ToArray();
            var inventory = scripts.Where(x => x.GetType().FullName == "VAInventoryDragDrop.BackpackDragDrop" &&
                ReferenceEquals(Field(x, "playerBody"), movement.GetComponent<Rigidbody>())).Cast<Behaviour>().ToList();
            var controls = new List<Behaviour> { movement };
            controls.AddRange(movement.GetComponentsInChildren<Hands>(true));
            if (movement.handsScript != null) controls.Add(movement.handsScript);
            controls.AddRange(scripts.Where(x => x.GetType().FullName == "VAHotbar.HotbarController" &&
                (ReferenceEquals(Field(x, "gameplayController"), movement) || ReferenceEquals(Field(x, "playerRoot"), movement.transform))));
            var consumables = ConnectConsumables(health, controls.OfType<HotbarController>().ToArray());
            controls.Add(consumables);
            health.inventoryControls = inventory.Concat(health.inventoryControls ?? new Behaviour[0]).Where(x => x != null).Distinct().ToArray();
            health.gameplayControls = controls.Concat(health.gameplayControls ?? new Behaviour[0]).Where(x => x != null && x != health).Distinct().ToArray();
            var hud = UnityEngine.Object.FindObjectsByType<HealthHUD>(FindObjectsInactive.Include).FirstOrDefault(x => x.player == health);
            if (hud == null)
            {
                var go = new GameObject("VA Health UI", typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(go, movement.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(go, "Create health UI");
                hud = Undo.AddComponent<HealthHUD>(go);
            }
            Undo.RecordObject(hud, "Connect health artwork");
            hud.player = health; hud.frameTexture = frame; hud.fillTexture = fill;
            hud.unconsciousTexture = death; hud.breathingClip = clip; hud.frameMaterial = material;
            hud.unconsciousClip = unconsciousClip;
            hud.unconsciousButtonMaterial = buttonMaterial;
            hud.Build(); hud.Refresh();
            EnsureEvents(movement.gameObject.scene);
            EditorUtility.SetDirty(health); EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(movement.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = movement.gameObject;
            Debug.Log("Health installed. Save the scene and press Play. Pick up with F, select a hotbar slot with 1-4, then press E to heal. Select Player > Health Consumables to change the two Item assets or healing amounts. Player Health has damage test buttons.", health);
            return hud;
        }
        private static HealthConsumables ConnectConsumables(PlayerHealth health, HotbarController[] hotbars)
        {
            var use = health.GetComponent<HealthConsumables>();
            if (use == null) use = Undo.AddComponent<HealthConsumables>(health.gameObject);
            Undo.RecordObject(use, "Connect healing items");
            use.player = health;
            if (use.hotbar == null && hotbars.Length == 1) use.hotbar = hotbars[0];
            var items = AssetDatabase.FindAssets("t:item_behaviour").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<item_behaviour>).Where(x => x != null).ToArray();
            if (use.proteinBarItem == null) use.proteinBarItem = FindItem(items, "proteinbar");
            if (use.waterBottleItem == null) use.waterBottleItem = FindItem(items, "waterbottle");
            EditorUtility.SetDirty(use);
            PrefabUtility.RecordPrefabInstancePropertyModifications(use);
            if (use.hotbar == null || use.proteinBarItem == null || use.waterBottleItem == null)
                Debug.LogWarning("Check Player > Health Consumables: assign Hotbar and both Item assets. Use the same Item assets as the pickups, not their 3D models. Existing assignments and healing amounts are preserved.", use);
            return use;
        }
        private static item_behaviour FindItem(item_behaviour[] items, string key)
        {
            var matches = items.Where(item =>
                new string((item.name + " " + item.itemName).Where(char.IsLetterOrDigit).ToArray())
                    .IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            // Do not guess between different assets with the same display name.
            return matches.Length == 1 ? matches[0] : null;
        }
        private static object Field(MonoBehaviour component, string name)
        { return component.GetType().GetField(name)?.GetValue(component); }
        private static Texture2D ImportTexture(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None; importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        private static void EnsureEvents(Scene scene)
        {
            var events = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude)
                .FirstOrDefault(x => x.isActiveAndEnabled);
            if (events == null)
            {
                var go = new GameObject("VA UI EventSystem"); SceneManager.MoveGameObjectToScene(go, scene);
                Undo.RegisterCreatedObjectUndo(go, "Create UI input"); events = Undo.AddComponent<EventSystem>(go);
            }
#if ENABLE_INPUT_SYSTEM
            var module = events.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = Undo.AddComponent<InputSystemUIInputModule>(events.gameObject);
            Undo.RecordObject(module, "Enable UI input"); module.enabled = true;
            if (module.actionsAsset == null) module.AssignDefaultActions();
            var legacy = events.GetComponent<StandaloneInputModule>();
            if (legacy != null) { Undo.RecordObject(legacy, "Use Input System UI"); legacy.enabled = false; }
#else
            var module = events.GetComponent<StandaloneInputModule>();
            if (module == null) module = Undo.AddComponent<StandaloneInputModule>(events.gameObject);
            Undo.RecordObject(module, "Enable UI input"); module.enabled = true;
#endif
        }
    }
    [CustomEditor(typeof(PlayerHealth))]
    public sealed class PlayerHealthInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var health = (PlayerHealth)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Last fall", health.LastFallHeight.ToString("0.00") + " m / " + health.LastFallDamage.ToString("0.0") + " damage");
            EditorGUILayout.HelpBox("Damage plays your hurt sound. Below 15%: red edges + breathing. Select a protein bar or water bottle with 1-4 and press E to heal. At 0: faint to the unconscious screen. Give Up has visual feedback only; items cannot revive you.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || health.IsUnconscious))
            {
                if (GUILayout.Button("Test: take 25 damage")) health.TestDamage();
                if (GUILayout.Button("Test: go to 14% health")) health.TestCritical();
                if (GUILayout.Button("Test: become unconscious")) health.TestUnconscious();
            }
            if (Application.isPlaying) Repaint();
        }
    }
    [CustomEditor(typeof(HealthConsumables))]
    public sealed class HealthConsumablesInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var use = (HealthConsumables)target;
            EditorGUILayout.HelpBox("F picks up an item. Keys 1-4 select a hotbar slot. E uses one selected item. Health stops at Max Health. At full health, with the backpack open or while unconscious, nothing is consumed. Move backpack items into the hotbar before using them.", MessageType.Info);
            if (use.player == null || use.hotbar == null || use.proteinBarItem == null || use.waterBottleItem == null)
                EditorGUILayout.HelpBox("Run Tools > VA > Health > Add Health System with your Player selected. If an Item field remains empty, drag in the same .asset used in that object's Hotbar Pickup > Item field.", MessageType.Warning);
            if (use.proteinBarItem != null && use.proteinBarItem == use.waterBottleItem)
                EditorGUILayout.HelpBox("Assign different Item assets to the protein bar and water bottle. A shared asset is treated as a protein bar.", MessageType.Warning);
        }
    }
}
#endif
