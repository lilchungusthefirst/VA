#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using VAHotbar;
using VAHealth;
using VAInventoryDragDrop;

namespace VALockedCabin.Editor
{
    public static class CabinSetup
    {
        public const string Generated = "Assets/VALockedCabin/Generated";

        [MenuItem("Tools/VA/Locked Cabin/1 - Connect Selected Player")]
        public static void ConnectSelectedPlayer()
        {
            var player = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<mvmt>() : null;
            if (player == null) throw new InvalidOperationException("Select your local player (Capsule) with mvmt first.");
            var hotbars = UnityEngine.Object.FindObjectsByType<HotbarController>(FindObjectsInactive.Include)
                .Where(h => h.playerRoot == player.transform).ToArray();
            if (hotbars.Length != 1) throw new InvalidOperationException("Expected one HotbarController whose Player Root is the selected player.");
            var packs = UnityEngine.Object.FindObjectsByType<BackpackDragDrop>(FindObjectsInactive.Include)
                .Where(b => b.hotbar == hotbars[0]).ToArray();
            var health = player.GetComponent<PlayerHealth>();
            if (packs.Length != 1 || health == null) throw new InvalidOperationException("Player needs its existing health and one linked backpack.");
            Connect(player, hotbars[0], packs[0], health);
            EnsureEvents();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Debug.Log("Locked Cabin: local player connected. Existing scripts and settings were preserved.");
        }

        public static CabinInteractor Connect(mvmt player, HotbarController hotbar, BackpackDragDrop pack, PlayerHealth health)
        {
            var existing = player.GetComponentInChildren<CabinInteractor>(true);
            if (existing != null) return existing;
            var root = new GameObject("VA Cabin Local Player");
            Undo.RegisterCreatedObjectUndo(root, "Connect cabin player");
            root.transform.SetParent(player.transform, false);
            var bridge = root.AddComponent<VAGameplayBridge>();
            bridge.movement = player; bridge.hotbar = hotbar; bridge.backpack = pack; bridge.health = health;
            var ui = root.AddComponent<CabinLockUI>();
            var interactor = root.AddComponent<CabinInteractor>();
            interactor.gameplay = bridge; interactor.ui = ui;
            interactor.playerRoot = player.transform; interactor.playerCamera = hotbar.playerCamera;
            interactor.interactionDistance = Mathf.Min(2.5f, hotbar.pickupDistance);
            interactor.raycastLayers = hotbar.raycastLayers;
            // Health is observed by the bridge. No modifications to existing control arrays.
            return interactor;
        }

        [MenuItem("Tools/VA/Locked Cabin/2 - Add Door and Clues")]
        public static void AddDoorAndClues()
        {
            EnsureAssets();
            var go = BuildDoor();
            Undo.RegisterCreatedObjectUndo(go, "Add cabin puzzle");
            var sceneView = SceneView.lastActiveSceneView;
            if (sceneView != null) go.transform.position = sceneView.pivot;
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        [MenuItem("Tools/VA/Locked Cabin/3 - Generate Prefab and Demo Scene")]
        public static void GenerateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            EnsureAssets();
            string prefabPath = Generated + "/LockedCabinRig.prefab";
            string demoPath = Generated + "/LockedCabinDemo.unity";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null || AssetDatabase.LoadAssetAtPath<SceneAsset>(demoPath) != null)
                throw new InvalidOperationException("Generated assets already exist; use the existing demo/prefab. Nothing overwritten.");
            Scene previous = SceneManager.GetActiveScene();
            Scene demo = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(demo);
            try
            {
                var rig = BuildDoor();
                PrefabUtility.SaveAsPrefabAsset(rig, prefabPath);
                // A simple walk-in test shelter. Swap visuals for the cabin art after integration.
                Cube("Snow ground", null, new Vector3(0, -.25f, 1), new Vector3(24, .5f, 24), Material("Snow", new Color(.69f,.77f,.80f)));
                var shell = new GameObject("Demo Cabin Shell").transform;
                var timber = Material("Timber", new Color(.23f,.19f,.16f));
                Cube("Left wall", shell, new Vector3(-3,1.5f,3), new Vector3(.25f,3,6), timber);
                Cube("Right wall", shell, new Vector3(3,1.5f,3), new Vector3(.25f,3,6), timber);
                Cube("Rear wall", shell, new Vector3(0,1.5f,6), new Vector3(6,3,.25f), timber);
                Cube("Front left", shell, new Vector3(-2,1.5f,0), new Vector3(2,3,.25f), timber);
                Cube("Front right", shell, new Vector3(2,1.5f,0), new Vector3(2,3,.25f), timber);
                Cube("Roof", shell, new Vector3(0,3.15f,3), new Vector3(6.5f,.3f,6.5f), Material("Snow", Color.white));
                var p = new GameObject("Demo Player", typeof(Rigidbody), typeof(CapsuleCollider));
                p.transform.position = new Vector3(0,1.02f,-2.3f);
                var cam = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                cam.transform.SetParent(p.transform,false); cam.transform.localPosition = new Vector3(0,.6f,0); cam.tag="MainCamera";
                cam.backgroundColor=new Color(.14f,.19f,.24f); cam.clearFlags=CameraClearFlags.SolidColor; cam.farClipPlane=100;
                var move=p.AddComponent<mvmt>(); move.cam=cam.transform; move.speed=3; move.sens=2;
                var health=p.AddComponent<PlayerHealth>(); health.movement=move;
                var hotbar=new GameObject("Demo Hotbar").AddComponent<HotbarController>();
                hotbar.playerCamera=cam; hotbar.playerRoot=p.transform; hotbar.gameplayController=move;
                var pack=new GameObject("Demo Backpack").AddComponent<BackpackDragDrop>();
                pack.hotbar=hotbar; pack.backpackTexture=DemoBackpackTexture(); pack.playerBody=p.GetComponent<Rigidbody>();
                pack.controlsToDisable=new Behaviour[]{move};
                var consumables=p.AddComponent<HealthConsumables>(); consumables.player=health; consumables.hotbar=hotbar;
                health.inventoryControls=new Behaviour[]{pack}; health.gameplayControls=new Behaviour[]{hotbar,consumables};
                Connect(move,hotbar,pack,health);
                var light = new GameObject("Winter light",typeof(Light)).GetComponent<Light>();
                light.type=LightType.Directional; light.intensity=1.3f; light.transform.rotation=Quaternion.Euler(50,-30,0);
                RenderSettings.ambientLight=new Color(.55f,.61f,.67f);
                EnsureEvents();
                EditorSceneManager.SaveScene(demo,demoPath);
            }
            finally
            {
                if(previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(demo,true);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Locked Cabin prefab and isolated demo created. Open " + demoPath + " to play. Main scene unchanged.");
        }

        public static GameObject BuildDoor()
        {
            var root = new GameObject("VA Locked Cabin Puzzle");
            var state = root.AddComponent<CabinSharedState>();
            var door = root.AddComponent<CabinDoorView>(); door.state=state;
            var wood=Material("Timber",new Color(.23f,.19f,.16f));
            var iron=Material("Iron",new Color(.16f,.20f,.21f));
            Cube("Frame Left",root.transform,new Vector3(-1.1f,1.4f,0),new Vector3(.2f,2.8f,.3f),wood);
            Cube("Frame Right",root.transform,new Vector3(1.1f,1.4f,0),new Vector3(.2f,2.8f,.3f),wood);
            Cube("Frame Top",root.transform,new Vector3(0,2.7f,0),new Vector3(2.4f,.2f,.3f),wood);
            var hinge=new GameObject("DoorHinge").transform; hinge.SetParent(root.transform,false); hinge.localPosition=new Vector3(-1,0,0);
            door.hinge=hinge; door.openEulerOffset=new Vector3(0,-105,0); door.duration=1.2f;
            var leaf=Cube("DoorLeaf",hinge,new Vector3(1,1.3f,0),new Vector3(2,2.6f,.16f),wood);
            var body=hinge.gameObject.AddComponent<Rigidbody>(); body.isKinematic=true; body.useGravity=false;
            var lockObject=Cube("LockInteractable",hinge,new Vector3(1.7f,1.35f,-.16f),new Vector3(.3f,.4f,.16f),iron);
            var target=lockObject.AddComponent<CabinInteractable>(); target.state=state;
            // The whole leaf is usable, so the thin front lock need not be hit pixel-perfectly.
            var leafTarget=leaf.AddComponent<CabinInteractable>(); leafTarget.state=state;
            var audio=root.AddComponent<AudioSource>(); audio.playOnAwake=false; audio.spatialBlend=1; audio.maxDistance=12;
            door.unlockAudio=audio; door.unlockClip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VALockedCabin/Audio/LockOpen.wav");
            Clue(root.transform,"Clue A - Torn Notebook",new Vector3(-2.2f,.8f,-2),"TORN NOTEBOOK", "FIRST TWO DIGITS\n\n4  1\n\nThe rest is on the trail sign.");
            Clue(root.transform,"Clue B - Trail Sign",new Vector3(2.2f,1.1f,-2),"TRAIL SIGN", "LAST TWO DIGITS\n\n7  3\n\nRead after the notebook's pair.");
            return root;
        }

        private static void Clue(Transform parent,string name,Vector3 position,string title,string text)
        {
            var go=Cube(name,parent,position,new Vector3(.65f,.45f,.08f),Material("CluePaper",new Color(.62f,.60f,.44f)));
            var clue=go.AddComponent<CabinInteractable>(); clue.kind=CabinInteractable.InteractionKind.Clue;
            clue.title=title; clue.clueText=text; clue.prompt="[ F ]  Read "+title.ToLowerInvariant();
        }
        private static GameObject Cube(string name,Transform parent,Vector3 local,Vector3 scale,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube); go.name=name;
            go.transform.SetParent(parent,false); go.transform.localPosition=local; go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=material; return go;
        }
        private static void EnsureAssets()
        {
            if(!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/VALockedCabin","Generated");
        }
        private static Material Material(string name,Color color)
        {
            EnsureAssets(); string path=Generated+"/"+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path); if(mat!=null) return mat;
            Shader shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat=new Material(shader); mat.color=color; if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",0);
            AssetDatabase.CreateAsset(mat,path); return mat;
        }
        private static Texture2D DemoBackpackTexture()
        {
            // Reuse the inspected project's existing artwork if present; otherwise a plain demo backdrop.
            foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/VAInventoryDragDrop"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(path.ToLowerInvariant().Contains("backpack")) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return Texture2D.grayTexture;
        }
        private static void EnsureEvents()
        {
            if(UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude)
                .Any(e => e.gameObject.scene == SceneManager.GetActiveScene())) return;
            new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
        }
    }
}
#endif
