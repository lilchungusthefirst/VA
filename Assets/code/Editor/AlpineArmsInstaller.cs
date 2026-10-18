using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class AlpineArmsInstaller
{
    private const string Folder = "Assets/E_Assets/AlpineIceClimb";
    private const string ModelPath = Folder + "/Alpine_IceAxe_Arms.fbx";
    private static readonly string[] ClipNames = { "Idle_Loop", "Run_Loop", "Pickup_Right", "Pickup_Left", "Climb_Loop" };

    [MenuItem("Tools/Alpine Arms/Attach to Capsule")]
    public static void Install()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before attaching the arms.");
        var scene = EditorSceneManager.GetActiveScene();
        mvmt[] players = UnityEngine.Object.FindObjectsByType<mvmt>(FindObjectsInactive.Include)
            .Where(x => x.gameObject.scene == scene && x.name == "Capsule").ToArray();
        if (players.Length != 1) throw new InvalidOperationException("Expected exactly one Capsule with mvmt in the active scene.");
        mvmt player = players[0];
        Hands hands = player.GetComponent<Hands>();
        Camera camera = player.cam == null ? null : player.cam.GetComponent<Camera>();
        if (hands == null || camera == null) throw new InvalidOperationException("Capsule needs its existing Hands and camera references.");
        string project = Directory.GetParent(Application.dataPath).FullName;
        string backupFolder = Path.Combine(project, "Logs", "AlpineArmsBackup");
        Directory.CreateDirectory(backupFolder);
        EditorSceneManager.SaveScene(scene, Path.Combine(backupFolder, "Scene_before_arms_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity"), true);

        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null) throw new InvalidOperationException("The new ice axe FBX is missing.");
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true; importer.importCameras = false; importer.importLights = false;
        importer.globalScale = 1f; importer.useFileScale = true; importer.useFileUnits = true;
        importer.preserveHierarchy = true; importer.optimizeGameObjects = false; importer.optimizeBones = false;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        importer.importNormals = ModelImporterNormals.Import;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        importer.SaveAndReimport();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Transform root = model.GetComponentsInChildren<Transform>(true).Single(x => x.name == "Root");
        ConfigureMaterials(importer);
        importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        root = model.GetComponentsInChildren<Transform>(true).Single(x => x.name == "Root");
        importer.motionNodeName = AnimationUtility.CalculateTransformPath(root, model.transform);
        var takes = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation take in takes)
        {
            take.name = Canonical(take.name);
            take.loopTime = take.name.EndsWith("Loop", StringComparison.Ordinal);
            take.loopPose = false;
        }
        if (takes.Length != 5 || ClipNames.Any(n => !takes.Any(t => t.name == n)))
            throw new InvalidOperationException("FBX must contain the five required animation takes.");
        importer.clipAnimations = takes;
        importer.SaveAndReimport();
        model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        string controllerPath = Folder + "/AlpinePlayerArms.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (string name in ClipNames)
        {
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            if (state == null) state = machine.AddState(name);
            state.motion = clips.Single(c => Canonical(c.name) == name);
            state.writeDefaultValues = true;
            if (name == "Idle_Loop") machine.defaultState = state;
        }

        Undo.RecordObjects(new UnityEngine.Object[] { player, hands, camera }, "Connect alpine first person arms");
        AlpinePlayerArms driver = player.GetComponent<AlpinePlayerArms>();
        bool firstInstall = driver == null;
        if (firstInstall) driver = Undo.AddComponent<AlpinePlayerArms>(player.gameObject);
        Transform mount = camera.transform.Find("Alpine Arms Mount");
        if (mount == null)
        {
            GameObject obj = new GameObject("Alpine Arms Mount");
            Undo.RegisterCreatedObjectUndo(obj, "Create first person arms mount");
            mount = obj.transform; mount.SetParent(camera.transform, false);
        }
        GameObject instance = mount.childCount > 0 ? mount.GetChild(0).gameObject : null;
        if (instance == null)
        {
            instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            Undo.RegisterCreatedObjectUndo(instance, "Attach winter arms and ice axes");
            instance.name = "Alpine FPS Arms";
            instance.transform.SetParent(mount, false);
        }
        instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity; instance.transform.localScale = Vector3.one;
        mount.localScale = Vector3.one;
        Quaternion idleFraming = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(0, -.16f, 1.16f), Vector3.up));
        mount.localRotation = idleFraming; mount.localPosition = idleFraming * new Vector3(0, -1.58f, .16f);
        Animator animator = instance.GetComponent<Animator>();
        if (animator == null) animator = Undo.AddComponent<Animator>(instance);
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
        animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        driver.armsAnimator = animator; driver.movement = player; driver.climbing = hands; driver.armsMount = mount;
        driver.axeRenderers = instance.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("IceAxe_", StringComparison.Ordinal)).ToArray();
        foreach (Renderer axe in driver.axeRenderers) axe.enabled = false;
        foreach (SkinnedMeshRenderer mesh in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            mesh.updateWhenOffscreen = true; mesh.shadowCastingMode = ShadowCastingMode.Off;
        }
        if (driver.axeRenderers.Length != 4) throw new InvalidOperationException("Expected body and snow meshes on both axes.");
        if (hands.hands != null)
            foreach (Renderer oldHand in hands.hands.GetComponentsInChildren<Renderer>(true))
            { Undo.RecordObject(oldHand, "Hide placeholder hands"); oldHand.enabled = false; }
        Renderer capsuleRenderer = player.GetComponent<Renderer>();
        if (capsuleRenderer != null) { Undo.RecordObject(capsuleRenderer, "Hide first person capsule mesh"); capsuleRenderer.enabled = false; }
        camera.nearClipPlane = .025f; camera.fieldOfView = 67.38f;
        player.handsScript = hands;
        if (firstInstall)
        {
            hands.staminaRegen *= 60f; // Preserve the previous per-frame setting at its 60 FPS baseline.
            hands.climbStaminaCost = 15f;
            player.sprintMultiplier = 1.5f;
        }
        hands.Player = player.transform;
        EditorUtility.SetDirty(driver); EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(hands); EditorUtility.SetDirty(player); EditorUtility.SetDirty(camera);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = player.gameObject;
        string report = "Scene: " + scene.path + "\nPlayer: " + player.name + "\nCamera: " + camera.name +
            "\nMeshes: " + instance.GetComponentsInChildren<SkinnedMeshRenderer>().Length + "\nClips: " + string.Join(", ", clips.Select(c => c.name)) +
            "\nAxe renderers: " + driver.axeRenderers.Length + "\nGeneric avatar valid: " + animator.avatar.isValid + "\nRoot motion: false\n";
        File.WriteAllText(Path.Combine(project, "Logs", "AlpineArmsSetup.txt"), report);
        Debug.Log("Alpine arms attached to Capsule and saved. RMB: climb on a valid wall; Shift+move: run; F: alternating pickup.", player);
    }

    [MenuItem("Tools/Alpine Arms/Finalize Animation Import")]
    public static void FinalizeAnimationImport()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Transform root = model.GetComponentsInChildren<Transform>(true).Single(x => x.name == "Root");
        importer.motionNodeName = AnimationUtility.CalculateTransformPath(root, model.transform);
        var clips = importer.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.name = Canonical(clip.name);
            clip.loopTime = clip.name.EndsWith("Loop", StringComparison.Ordinal);
            clip.loopPose = false;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        var actual = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "/AlpinePlayerArms.controller");
        foreach (var state in controller.layers[0].stateMachine.states)
            state.state.motion = actual.Single(c => c.name == state.state.name);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        string report = string.Join("\n", actual.Select(c => c.name + ": length=" + c.length + ", looping=" + c.isLooping));
        File.WriteAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "AlpineArmsClipImport.txt"), report);
        Debug.Log("Alpine clip import finalized. " + report);
    }

    private static void ConfigureMaterials(ModelImporter importer)
    {
        string dir = Folder + "/Materials";
        Directory.CreateDirectory(dir); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
        Texture2D color = Texture("IceAxeLP_BaseColor.png", false, true);
        Texture2D normal = Texture("IceAxeLP_Normal.png", true, false);
        Texture2D metallic = Texture("IceAxeLP_MetallicSmoothness.png", false, false);
        Texture2D ao = Texture("IceAxeLP_AO.png", false, false);
        foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>())
        {
            string name = embedded.name;
            string safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string path = dir + "/" + safe + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            Color baseColor = embedded.HasProperty("_Color") ? embedded.GetColor("_Color") : Color.white;
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", embedded.HasProperty("_Metallic") ? embedded.GetFloat("_Metallic") : 0f);
            material.SetFloat("_Smoothness", embedded.HasProperty("_Glossiness") ? embedded.GetFloat("_Glossiness") : .2f);
            if (name.Replace(" ", "").IndexOf("IceAxe", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                material.SetColor("_BaseColor", Color.white); material.SetTexture("_BaseMap", color);
                material.SetTexture("_BumpMap", normal); material.SetFloat("_BumpScale", 1f); material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_MetallicGlossMap", metallic); material.SetFloat("_Metallic", 1f); material.SetFloat("_Smoothness", 1f); material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.SetTexture("_OcclusionMap", ao); material.SetFloat("_OcclusionStrength", 1f); material.EnableKeyword("_OCCLUSIONMAP");
            }
            EditorUtility.SetDirty(material);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
        }
        AssetDatabase.SaveAssets();
    }
    private static Texture2D Texture(string file, bool normal, bool srgb)
    {
        string path = Folder + "/Textures/" + file;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) throw new FileNotFoundException(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = srgb; imp.maxTextureSize = 1024; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    private static string Canonical(string name) => ClipNames.FirstOrDefault(n => name == n || name.EndsWith("|" + n, StringComparison.Ordinal)) ?? name;
}
