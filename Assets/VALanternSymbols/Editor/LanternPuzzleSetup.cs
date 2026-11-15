#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VALockedCabin;
using VAHealth;
using VAArcticWorld30;

namespace VALanternSymbols.Editor
{
    /// <summary>Builds additive, inspectable art and connects the existing VA input owners.</summary>
    public static class LanternPuzzleSetup
    {
        public const string Folder = "Assets/VALanternSymbols/Generated";
        public const string RootName = "Puzzle 2 - Lantern Grotto";
        static readonly string[] Symbols = { "SUN", "PEAK", "RIVER", "MOON" };
        static readonly string[][] Glyphs =
        {
            new[] {"000010000","010010010","001111100","001000100","111000111","001000100","001111100","010010010","000010000"},
            new[] {"000010000","000111000","001101100","011000110","110010011","100111001","001101100","011000110","111111111"},
            new[] {"001100110","011001100","110011000","100110001","001100110","011001100","110011000","100110001","001100110"},
            new[] {"000111100","001110000","011100000","111000000","111000000","111000001","011100011","001111110","000111100"}
        };

        [MenuItem("Tools/VA/Lantern Symbols/1 - Install In Mountain Map")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing.");
            var cabin = UnityEngine.Object.FindObjectsByType<CabinSharedState>(FindObjectsInactive.Include)
                .SingleOrDefault(s => s.puzzleId == "mountain-cabin-01");
            if (cabin == null) throw new InvalidOperationException("Open the mountain scene containing the installed mountain-cabin-01 puzzle. For another map use CreateAt(position, rotation).");
            CreateAt(FindPlacement(cabin.transform.position), Quaternion.identity);
        }

        public static GameObject CreateAt(Vector3 position, Quaternion rotation)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing.");
            if (UnityEngine.Object.FindObjectsByType<LanternPuzzleState>(FindObjectsInactive.Include).Any(s => s.puzzleId == "lantern-cave-01"))
                throw new InvalidOperationException("Lantern Cave 01 already exists. Move or edit its root; do not install twice.");
            var actors = UnityEngine.Object.FindObjectsByType<CabinInteractor>(FindObjectsInactive.Include);
            if (actors.Length != 1) throw new InvalidOperationException("This offline installer needs exactly one existing CabinInteractor. Wire additional local/remote players manually.");
            var actor = actors[0];
            var held = actor.GetComponent<HeldLanternView>();
            var uses = UnityEngine.Object.FindObjectsByType<HealthConsumables>(FindObjectsInactive.Include)
                .SingleOrDefault(c => actor.gameplay != null && c.hotbar == actor.gameplay.hotbar);
            if (held == null || held.lanternItem == null || actor.playerCamera == null || actor.gameplay == null || uses == null)
                throw new InvalidOperationException("Existing cabin player, held lantern, camera, and HealthConsumables must be connected first.");
            if (uses.selectedItemUseHandler != null || actor.GetComponent<LanternController>() != null)
                throw new InvalidOperationException("An item-use handler or LanternController already exists. Inspect it instead of replacing the connection.");
            EnsureFolder(Folder);
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install lantern symbol cave");
            GameObject root = null;
            try
            {
                root = BuildWorld();
                root.transform.SetPositionAndRotation(position, rotation);
                FitEntranceRamp(root);
                ConnectForestClearing(root);
                var state = root.GetComponent<LanternPuzzleState>();
                var controller = Undo.AddComponent<LanternController>(actor.gameObject);
                controller.heldView = held; controller.localOwner = true;
                var beamObject = new GameObject("Lantern Reveal Spot");
                Undo.RegisterCreatedObjectUndo(beamObject, "Create lantern spotlight");
                beamObject.transform.SetParent(actor.playerCamera.transform, false);
                beamObject.transform.localPosition = Vector3.zero;
                beamObject.transform.localRotation = Quaternion.identity;
                var spot = beamObject.AddComponent<Light>();
                spot.type = LightType.Spot; spot.range = 7; spot.spotAngle = 44; spot.innerSpotAngle = 32;
                spot.intensity = 3; spot.color = new Color(1f, .72f, .36f); spot.shadows = LightShadows.Hard;
                spot.enabled = false; spot.cullingMask = ~0;
                var beam = beamObject.AddComponent<LanternBeam>(); beam.spot = spot;
                beam.ownerRoot = actor.playerRoot != null ? actor.playerRoot : actor.gameplay.movement.transform;
                beam.occlusionMask = ~0; controller.beam = beam;
                Undo.RecordObject(uses, "Route existing E action to lantern"); uses.selectedItemUseHandler = controller;
                var hud = Undo.AddComponent<LanternPuzzleHUD>(actor.gameObject);
                hud.puzzle = state; hud.lantern = controller; hud.player = beam.ownerRoot; hud.showDistance = 14;
                EditorUtility.SetDirty(controller); EditorUtility.SetDirty(uses); EditorUtility.SetDirty(hud);
                // Save only world objects: reusable prefab has no external scene/player references.
                var worldPosition = root.transform.position; var worldRotation = root.transform.rotation;
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Puzzle2_LanternCave.prefab");
                root.transform.SetPositionAndRotation(worldPosition, worldRotation);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(root.scene);
                Undo.CollapseUndoOperations(undo); Selection.activeGameObject = root;
                Debug.Log("Lantern grotto installed at " + position + ". Save the scene. Existing F/E handlers, hotbar, health and movement remain in use.", root);
                return root;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        [MenuItem("Tools/VA/Lantern Symbols/2 - Connect Existing Forest Clearing")]
        public static void ConnectExistingForestClearing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before connecting the forest clearing.");
            var state = UnityEngine.Object.FindObjectsByType<LanternPuzzleState>(FindObjectsInactive.Include)
                .SingleOrDefault(s => s.puzzleId == "lantern-cave-01");
            if (state == null) throw new InvalidOperationException("Install Lantern Cave 01 first.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Clear forest inside lantern cave");
            int count = ConnectForestClearing(state.gameObject);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(state.gameObject.scene);
            Debug.Log("Connected lantern cave clearing to " + count + " active forest renderer(s). Source placements are unchanged. Save the scene.", state);
        }

        static int ConnectForestClearing(GameObject root)
        {
            int count = 0;
            foreach (var forest in UnityEngine.Object.FindObjectsByType<ArcticForest>(FindObjectsInactive.Exclude))
            {
                if (!forest.isActiveAndEnabled || forest.gameObject.scene != root.scene) continue;
                if (forest.clearings == null || !forest.clearings.Any(box => box != null && box.anchor == root.transform))
                {
                    Undo.RecordObject(forest, "Anchor a local forest clearing to the cave");
                    var boxes = new List<ArcticForest.Clearing>(forest.clearings ?? Array.Empty<ArcticForest.Clearing>());
                    boxes.Add(new ArcticForest.Clearing { anchor = root.transform,
                        center = new Vector3(0, 1.4f, 4.1f), size = new Vector3(8.2f, 6f, 11.8f) });
                    forest.clearings = boxes.ToArray();
                    EditorUtility.SetDirty(forest);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
                }
                forest.RefreshClearings(); count++;
            }
            return count;
        }

        [MenuItem("Tools/VA/Lantern Symbols/3 - Repair Existing Cache Shell")]
        public static void RepairExistingCacheShell()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before repairing the cache shell.");
            var state = UnityEngine.Object.FindObjectsByType<LanternPuzzleState>(FindObjectsInactive.Include)
                .SingleOrDefault(s => s.puzzleId == "lantern-cave-01");
            if (state == null) throw new InvalidOperationException("Install Lantern Cave 01 first.");
            var root = state.gameObject;
            var shell = root.transform.Find("Rock Shell And Colliders");
            if (shell == null) throw new InvalidOperationException("The existing cave shell was not found.");
            EnsureFolder(Folder);
            var darkStone = Material("Cave Dark", new Color32(36,44,49,255));
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Enclose the ranger cache");
            SetCacheBox(shell,"Cache Rear Wall",new Vector3(1.95f,1.4f,9f),new Vector3(2.3f,2.8f,.2f),darkStone);
            SetCacheBox(shell,"Cache Left Return",new Vector3(.9f,1.4f,8.55f),new Vector3(.2f,2.8f,1.1f),darkStone);
            SetCacheBox(shell,"Cache Right Return",new Vector3(3f,1.4f,8.55f),new Vector3(.2f,2.8f,1.1f),darkStone);
            SetCacheBox(shell,"Cache Roof Cap",new Vector3(1.95f,2.9f,8.55f),new Vector3(2.3f,.4f,1.3f),darkStone);
            var position=root.transform.position;var rotation=root.transform.rotation;
            try
            {
                root.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Puzzle2_LanternCave.prefab");
            }
            finally {root.transform.SetPositionAndRotation(position,rotation);}
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.scene);Undo.CollapseUndoOperations(group);
            Debug.Log("Enclosed the ranger cache rear, sides, and ceiling; updated its reusable prefab. Save the scene.",root);
        }

        static void SetCacheBox(Transform shell,string name,Vector3 position,Vector3 scale,Material material)
        {
            var existing=shell.Find(name);
            if(existing==null)
            {
                var created=Box(name,shell,position,scale,material);Undo.RegisterCreatedObjectUndo(created,"Enclose cache");return;
            }
            Undo.RecordObject(existing,"Resize cache shell");existing.localPosition=position;existing.localRotation=Quaternion.identity;existing.localScale=scale;
            var renderer=existing.GetComponent<Renderer>();
            if(renderer!=null){Undo.RecordObject(renderer,"Match cache stone");renderer.sharedMaterial=material;EditorUtility.SetDirty(renderer);}
            if(existing.GetComponent<BoxCollider>()==null)Undo.AddComponent<BoxCollider>(existing.gameObject);
            EditorUtility.SetDirty(existing);
        }

        static Vector3 FindPlacement(Vector3 cabin)
        {
            // Sample the footprint so the walkable slab sits just above all terrain samples.
            Vector2[] candidates = { new Vector2(0, 20), new Vector2(5, 18), new Vector2(18, 12), new Vector2(-18, 12), new Vector2(18, -18), new Vector2(-18, -18), new Vector2(28, 0) };
            foreach (var offset in candidates)
            {
                float x = cabin.x + offset.x, z = cabin.z + offset.y;
                float low = float.MaxValue, high = float.MinValue; bool valid = true;
                for (int ix = -1; ix <= 1 && valid; ix++) for (int iz = 0; iz <= 2; iz++)
                {
                    var hits = Physics.RaycastAll(new Vector3(x + ix * 3.4f, cabin.y + 30, z + iz * 4.5f), Vector3.down, 60, ~0, QueryTriggerInteraction.Ignore);
                    var hit = hits.OrderBy(h => h.distance).FirstOrDefault();
                    if (hit.collider == null || hit.normal.y < .94f || Mathf.Abs(hit.point.y - cabin.y) > 6) { valid = false; break; }
                    low = Mathf.Min(low, hit.point.y); high = Mathf.Max(high, hit.point.y);
                }
                if (valid && high - low < .4f)
                {
                    var centre = new Vector3(x, high + 1.6f, z + 4.5f);
                    bool blocked = Physics.OverlapBox(centre, new Vector3(3.55f, 1.35f, 4.7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        .Any(c => !(c is TerrainCollider));
                    if (!blocked) return new Vector3(x, high + .055f, z);
                }
            }
            throw new InvalidOperationException("No clear, level cave footprint found near the cabin. Select a clear 7 x 9 metre area and call CreateAt with its floor height; no scene objects were changed.");
        }

        static GameObject BuildWorld()
        {
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Create lantern grotto");
            var state = root.AddComponent<LanternPuzzleState>(); state.puzzleId = "lantern-cave-01";
            state.correctSequence = new[] { 0, 2, 1, 3 }; state.isAuthority = true;
            var save = root.AddComponent<LanternPuzzleSave>(); save.state = state; save.saveSlot = "world-01";
            save.loadOnStart = false; save.saveOnChanges = false;
            var audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 1;
            audio.minDistance = 2; audio.maxDistance = 18; audio.rolloffMode = AudioRolloffMode.Linear;
            var feedback = root.AddComponent<LanternPuzzleFeedback>(); feedback.puzzle = state; feedback.audioSource = audio;
            feedback.accepted = Sound("Switch Accepted", 520, .13f, .03f);
            feedback.wrong = Sound("Wrong Order Reset", 95, .55f, .22f);
            feedback.solved = Sound("Cache Released", 220, 1.1f, .08f);
            feedback.collected = Sound("Quest Part Collected", 760, .23f, .01f);
            var stone = Material("Cave Stone", new Color32(58, 66, 70, 255));
            var darkStone = Material("Cave Dark", new Color32(36, 44, 49, 255));
            var snow = Material("Wind Packed Snow", new Color32(162, 177, 183, 255));
            var bronze = Material("Old Bronze", new Color32(119, 89, 47, 255));
            var dark = Material("Switch Recess", new Color32(25, 30, 33, 255));
            var amber = Material("Lit Amber", new Color32(255, 184, 76, 255), true);
            var chalk = Material("Worn Chalk", new Color32(201, 210, 186, 255), true);
            var glyphInk = Material("Lantern Glyph Gold", new Color32(255, 205, 105, 255), true);
            var iron = Material("Fuse Iron", new Color32(100, 119, 125, 255));
            var wire = Material("Copper Wire", new Color32(151, 83, 43, 255));
            var shell = Child("Rock Shell And Colliders", root.transform);
            Box("Walkable Grotto Floor", shell, new Vector3(0, -.15f, 4.4f), new Vector3(7.3f,.3f,9.4f), stone);
            Box("Left Wall", shell, new Vector3(-3.6f,1.4f,4.3f), new Vector3(.4f,2.8f,8.6f), darkStone);
            Box("Right Wall", shell, new Vector3(3.6f,1.4f,4.3f), new Vector3(.4f,2.8f,8.6f), darkStone);
            Box("Roof", shell, new Vector3(0,2.9f,4.25f), new Vector3(7.6f,.4f,8.9f), darkStone);
            Box("Rear Glyph Wall", shell, new Vector3(-1.3f,1.4f,8.1f), new Vector3(4.6f,2.8f,.4f), stone);
            Box("Cache Right Jamb", shell, new Vector3(3.23f,1.4f,8.1f), new Vector3(.74f,2.8f,.4f), stone);
            Box("Cache Lintel", shell, new Vector3(1.95f,2.15f,8.1f), new Vector3(1.85f,1.3f,.4f), stone);
            Box("Cache Rear Wall", shell, new Vector3(1.95f,1.4f,9f), new Vector3(2.3f,2.8f,.2f), darkStone);
            Box("Cache Left Return", shell, new Vector3(.9f,1.4f,8.55f), new Vector3(.2f,2.8f,1.1f), darkStone);
            Box("Cache Right Return", shell, new Vector3(3f,1.4f,8.55f), new Vector3(.2f,2.8f,1.1f), darkStone);
            Box("Cache Roof Cap", shell, new Vector3(1.95f,2.9f,8.55f), new Vector3(2.3f,.4f,1.3f), darkStone);
            var ramp = MeshObject("Entrance Terrain Ramp",shell,null,stone);
            ramp.AddComponent<MeshCollider>();
            var rocks = Child("Faceted Snow Rock Dressing", root.transform);
            var rockMesh = RockMesh(); var rng = new System.Random(20417);
            for (int side = -1; side <= 1; side += 2) for (int i = 0; i < 7; i++)
            {
                var boulder = MeshObject("Rock " + side + " " + i, rocks, rockMesh, stone);
                boulder.transform.localPosition = new Vector3(side * 3.65f,.7f, .2f + i * 1.35f);
                boulder.transform.localScale = new Vector3(.8f + (float)rng.NextDouble()*.3f, 1.2f, .85f);
                boulder.transform.localRotation = Quaternion.Euler(0,rng.Next(0,180),0);
                var cap = MeshObject("Snow Cap " + side + " " + i, rocks, rockMesh, snow);
                cap.transform.localPosition = boulder.transform.localPosition + Vector3.up * 1.16f;
                cap.transform.localScale = new Vector3(.85f,.17f,.7f);
            }
            for(int i=0;i<6;i++)
            {
                var arch=MeshObject("Entrance Arch Rock "+i,rocks,rockMesh,stone);
                arch.transform.localPosition=new Vector3(-3.1f+i*1.24f,2.75f,.15f);
                arch.transform.localScale=new Vector3(.8f,.55f,.85f);
                arch.transform.localRotation=Quaternion.Euler(0,20+i*35,0);
            }
            var ceilingSnow=Box("Snow Roof",rocks,new Vector3(0,3.14f,4.25f),new Vector3(7.6f,.09f,8.9f),snow,false);
            ceilingSnow.transform.localRotation=Quaternion.Euler(0,0,.5f);
            // The order is revealed only by direct lantern illumination. Numbers are hidden too.
            var hidden = Child("Hidden Glyphs - Read Left To Right", root.transform);
            int[] sequence = {0,2,1,3};
            for(int i=0;i<4;i++)
            {
                var plate=Box("Clue "+(i+1)+" - "+Symbols[sequence[i]],hidden,new Vector3(-2.85f+i*.95f,1.25f,7.86f),new Vector3(.78f,.95f,.1f),darkStone);
                var art=Child("Lantern Only Ink",plate.transform); art.localScale=new Vector3(1/.78f,1/.95f,10);
                art.localPosition=new Vector3(0,0,-.7f);
                Glyph("Glyph "+Symbols[sequence[i]],art,sequence[i],.045f,glyphInk,new Vector3(0,.11f,0));
                Text("Hidden Order Number",art,(i+1).ToString(),.023f,glyphInk,new Vector3(0,-.27f,0));
                var reveal=plate.AddComponent<LanternRevealTarget>(); reveal.glyphRenderers=art.GetComponentsInChildren<Renderer>();
                var sample=Child("Light Sample",art); sample.localPosition=new Vector3(0,.08f,-.015f);
                reveal.samplePoint=sample; reveal.localNormal=Vector3.back; reveal.requireFrontFace=true;
                foreach(var renderer in reveal.glyphRenderers) renderer.enabled=false;
            }
            var switches=Child("Stone Switches",root.transform);
            int[] physicalOrder={2,0,3,1};
            foreach(int i in Enumerable.Range(0,4))
            {
                int symbol=physicalOrder[i];
                var socket=Child("Switch "+Symbols[symbol],switches); socket.localPosition=new Vector3(-3.32f,.6f,2+i*1.2f);
                socket.localRotation=Quaternion.Euler(0,-90,0);
                Box("Stone Socket",socket,Vector3.zero,new Vector3(.72f,.72f,.17f),stone);
                var button=Box("Press Face",socket,new Vector3(0,0,-.12f),new Vector3(.55f,.55f,.15f),dark);
                Glyph("Always Visible Symbol",socket,symbol,.038f,chalk,new Vector3(0,0,-.205f));
                var indicator=Box("Progress Inlay",socket,new Vector3(0,-.3f,-.101f),new Vector3(.4f,.025f,.025f),dark,false).GetComponent<Renderer>();
                var action=socket.gameObject.AddComponent<StoneSwitch>();action.puzzle=state;action.symbolIndex=symbol;
                action.indicator=indicator;action.idleMaterial=dark;action.pressedMaterial=amber;
                var interactable=socket.gameObject.AddComponent<CabinInteractable>();interactable.kind=CabinInteractable.InteractionKind.Action;
                interactable.action=action;interactable.prompt="[ F ] PRESS "+Symbols[symbol]+" STONE";
            }
            var cache=Child("Hidden Ranger Cache",root.transform);
            var door=Box("Sliding Stone Door",cache,new Vector3(1.95f,.73f,7.84f),new Vector3(1.8f,1.46f,.22f),stone);
            Text("Cache Mark",door.transform,"RANGER\nCACHE",.023f,chalk,new Vector3(0,0,-.52f),true);
            var compartment=cache.gameObject.AddComponent<LanternCompartment>();compartment.puzzle=state;
            compartment.door=door.transform;compartment.openOffset=new Vector3(0,1.65f,0);compartment.duration=1.2f;
            Box("Cache Shelf",cache,new Vector3(1.95f,.22f,8.42f),new Vector3(1.8f,.12f,.8f),darkStone);
            BuildReward(cache,state,compartment,0,new Vector3(1.5f,.33f,8.36f),iron,bronze,wire,chalk);
            BuildReward(cache,state,compartment,1,new Vector3(2.4f,.33f,8.36f),iron,bronze,wire,chalk);
            var sign=Box("Cave Instructions",root.transform,new Vector3(2.9f,.7f,.18f),new Vector3(1,.7f,.15f),darkStone);
            Text("Instructions",sign.transform,"RANGER CACHE\nE - LANTERN\nREAD LEFT TO RIGHT\nF - MATCH STONES",.012f,chalk,new Vector3(0,0,-.56f),true);
            return root;
        }

        static void BuildReward(Transform cache,LanternPuzzleState state,LanternCompartment compartment,int index,Vector3 position,Material iron,Material bronze,Material wire,Material chalk)
        {
            var root=Child(index==0?"Generator Fuse - Quest Pickup":"Wire Spool - Quest Pickup",cache);root.localPosition=position;
            var visual=Child("Visible Part",root);
            if(index==0)
            {
                Cylinder("Ceramic Fuse Body",visual,new Vector3(0,.18f,0),new Vector3(.13f,.16f,.13f),chalk);
                Cylinder("Fuse Lower Contact",visual,new Vector3(0,.045f,0),new Vector3(.15f,.035f,.15f),bronze);
                Cylinder("Fuse Upper Contact",visual,new Vector3(0,.315f,0),new Vector3(.15f,.035f,.15f),bronze);
            }
            else
            {
                Cylinder("Copper Winding",visual,new Vector3(0,.12f,0),new Vector3(.27f,.1f,.27f),wire);
                Cylinder("Upper Spool Flange",visual,new Vector3(0,.225f,0),new Vector3(.34f,.02f,.34f),iron);
                Cylinder("Lower Spool Flange",visual,new Vector3(0,.025f,0),new Vector3(.34f,.02f,.34f),iron);
                Cylinder("Spool Axle",visual,new Vector3(0,.13f,0),new Vector3(.06f,.14f,.06f),bronze);
            }
            var pickup=root.gameObject.AddComponent<BoxCollider>();pickup.center=new Vector3(0,.18f,0);pickup.size=new Vector3(.4f,.4f,.38f);
            var action=root.gameObject.AddComponent<LanternRewardPickup>();action.puzzle=state;action.rewardIndex=index;
            action.visual=visual.gameObject;action.pickupColliders=new Collider[]{pickup};action.compartment=compartment;
            var interactable=root.gameObject.AddComponent<CabinInteractable>();interactable.kind=CabinInteractable.InteractionKind.Action;
            interactable.action=action;interactable.prompt=index==0?"[ F ] TAKE GENERATOR FUSE":"[ F ] TAKE WIRE SPOOL";
        }

        static void FitEntranceRamp(GameObject root)
        {
            // Match both outside corners to actual ground. The upper half metre overlaps the
            // floor as a flat landing, avoiding a small vertical lip for the scaled player.
            float[] ground = new float[2];
            for(int side=0;side<2;side++)
            {
                var front=root.transform.TransformPoint(new Vector3(side==0?-1.6f:1.6f,0,-1.7f));
                var hits=Physics.RaycastAll(front+Vector3.up*10,Vector3.down,30,~0,QueryTriggerInteraction.Ignore)
                    .Where(h=>!h.transform.IsChildOf(root.transform)).OrderBy(h=>h.distance).ToArray();
                if(hits.Length==0 || hits[0].normal.y<.75f)
                    throw new InvalidOperationException("The cave entrance needs solid walkable ground 1.7 metres in front of the root. Choose a clear entrance position.");
                ground[side]=root.transform.InverseTransformPoint(hits[0].point+Vector3.up*.015f).y;
                if(Mathf.Abs(ground[side])>1f)
                    throw new InvalidOperationException("The cave entrance is more than a metre from the floor height. Lower or reposition the cave.");
            }
            var vertices=new List<Vector3>();var indices=new List<int>();
            Action<Vector3,Vector3,Vector3> tri=(a,b,c)=>{int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);indices.AddRange(new[]{n,n+1,n+2});};
            var lf=new Vector3(-1.6f,ground[0],-1.7f);var rf=new Vector3(1.6f,ground[1],-1.7f);
            var lk=new Vector3(-1.6f,.012f,-.35f);var rk=new Vector3(1.6f,.012f,-.35f);
            var lb=new Vector3(-1.6f,.012f,.1f);var rb=new Vector3(1.6f,.012f,.1f);
            tri(lf,rk,rf);tri(lf,lk,rk);tri(lk,rb,rk);tri(lk,lb,rb);
            float bottom=Mathf.Min(ground[0],ground[1],0)-.15f;
            var lfb=new Vector3(-1.6f,bottom,-1.7f);var rfb=new Vector3(1.6f,bottom,-1.7f);
            var lbb=new Vector3(-1.6f,bottom,.1f);var rbb=new Vector3(1.6f,bottom,.1f);
            tri(lfb,rfb,rbb);tri(lfb,rbb,lbb);
            tri(lfb,lf,rf);tri(lfb,rf,rfb);tri(lbb,rbb,rb);tri(lbb,rb,lb);
            tri(lfb,lbb,lb);tri(lfb,lb,lk);tri(lfb,lk,lf);
            tri(rfb,rf,rk);tri(rfb,rk,rb);tri(rfb,rb,rbb);
            string path=Folder+"/Entrance Terrain Ramp.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=new Mesh{name="Terrain Matched Entrance Ramp"};AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var ramp=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="Entrance Terrain Ramp");
            ramp.GetComponent<MeshFilter>().sharedMesh=mesh;ramp.GetComponent<MeshCollider>().sharedMesh=mesh;
        }

        static Transform Child(string name,Transform parent)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static GameObject Box(string name,Transform parent,Vector3 position,Vector3 scale,Material material,bool collider=true)
        {return Primitive(name,PrimitiveType.Cube,parent,position,scale,material,collider);}
        static GameObject Cylinder(string name,Transform parent,Vector3 position,Vector3 scale,Material material)
        {return Primitive(name,PrimitiveType.Cylinder,parent,position,scale,material,false);}
        static GameObject Primitive(string name,PrimitiveType type,Transform parent,Vector3 position,Vector3 scale,Material material,bool collider)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.layer=0;go.transform.SetParent(parent,false);
            go.transform.localPosition=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;
            if(!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        static GameObject MeshObject(string name,Transform parent,Mesh mesh,Material material)
        {
            var go=Child(name,parent).gameObject;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=material;return go;
        }
        static void Glyph(string name,Transform parent,int symbol,float unit,Material material,Vector3 position)
        {
            string path=Folder+"/Glyph_"+Symbols[symbol]+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=PixelMesh(Glyphs[symbol]);mesh.name="Pixel "+Symbols[symbol];AssetDatabase.CreateAsset(mesh,path);}
            var go=MeshObject(name,parent,mesh,material);go.transform.localPosition=position;go.transform.localScale=Vector3.one*unit;
            go.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;go.GetComponent<Renderer>().receiveShadows=false;
        }
        static void Text(string name,Transform parent,string text,float unit,Material material,Vector3 position,bool undoParentScale=false)
        {
            string file="Text_"+string.Concat(text.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
            string path=Folder+"/"+file+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null)
            {
                string[] lines=text.Split('\n');int width=lines.Max(l=>l.Length)*6-1;int height=lines.Length*10-3;
                string[] pixels=new string[height];
                for(int y=0;y<height;y++)
                {
                    char[] row=Enumerable.Repeat('0',width).ToArray();int line=y/10,gy=y%10;
                    if(line<lines.Length&&gy<7)
                    {
                        int start=(width-(lines[line].Length*6-1))/2;
                        for(int c=0;c<lines[line].Length;c++)for(int gx=0;gx<5;gx++)
                            if(CabinPixelText.GlyphPixel(lines[line][c],gx,gy))row[start+c*6+gx]='1';
                    }
                    pixels[y]=new string(row);
                }
                mesh=PixelMesh(pixels);mesh.name=name;AssetDatabase.CreateAsset(mesh,path);
            }
            var go=MeshObject(name,parent,mesh,material);go.transform.localPosition=position;
            go.transform.localScale=undoParentScale?new Vector3(unit/parent.localScale.x,unit/parent.localScale.y,unit/parent.localScale.z):Vector3.one*unit;
            go.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;go.GetComponent<Renderer>().receiveShadows=false;
        }
        static Mesh PixelMesh(string[] rows)
        {
            var vertices=new List<Vector3>();var indices=new List<int>();int width=rows.Max(r=>r.Length);
            for(int y=0;y<rows.Length;y++)for(int x=0;x<rows[y].Length;x++)if(rows[y][x]=='1')
            {
                int n=vertices.Count;float px=x-width*.5f,py=rows.Length*.5f-y;
                vertices.Add(new Vector3(px,py-1,0));vertices.Add(new Vector3(px+1,py-1,0));vertices.Add(new Vector3(px+1,py,0));vertices.Add(new Vector3(px,py,0));
                indices.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh RockMesh()
        {
            string path=Folder+"/FacetedRock.asset";var cached=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(cached!=null)return cached;
            var vertices=new List<Vector3>();var triangles=new List<int>();const int sides=7;
            Vector3[] ringA=new Vector3[sides],ringB=new Vector3[sides];
            for(int i=0;i<sides;i++){float a=i*Mathf.PI*2/sides;ringA[i]=new Vector3(Mathf.Cos(a),-.45f,Mathf.Sin(a));ringB[i]=new Vector3(Mathf.Cos(a+.25f)*.72f,.5f,Mathf.Sin(a+.25f)*.8f);}
            Action<Vector3,Vector3,Vector3> tri=(a,b,c)=>{int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.AddRange(new[]{n,n+1,n+2});};
            for(int i=0;i<sides;i++){int j=(i+1)%sides;tri(ringA[i],ringB[i],ringA[j]);tri(ringA[j],ringB[i],ringB[j]);tri(ringB[i],new Vector3(.05f,.8f,-.04f),ringB[j]);tri(ringA[j],new Vector3(0,-.65f,0),ringA[i]);}
            var mesh=new Mesh{name="Seven Sided Faceted Rock"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static Material Material(string name,Color color,bool unlit=false)
        {
            string path=Folder+"/"+name+".mat";var cached=AssetDatabase.LoadAssetAtPath<Material>(path);if(cached!=null)return cached;
            var shader=Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
            if(shader==null)shader=Shader.Find(unlit?"Unlit/Color":"Standard");
            if(shader==null)throw new InvalidOperationException("Could not find a compatible shader.");
            var material=new Material(shader){name=name,color=color};
            if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",0);
            if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",0);
            if(!unlit)
            {
                string texturePath=Folder+"/"+name+" Mottle.asset";
                var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if(texture==null)
                {
                    texture=new Texture2D(32,32,TextureFormat.RGBA32,false){name=name+" Mottle",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};
                    var pixels=new Color32[1024];var rng=new System.Random(4173+name.Length);
                    for(int i=0;i<pixels.Length;i++){byte v=(byte)rng.Next(185,255);pixels[i]=new Color32(v,v,v,255);}texture.SetPixels32(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,texturePath);
                }
                material.mainTexture=texture;material.mainTextureScale=new Vector2(3,3);
            }
            AssetDatabase.CreateAsset(material,path);return material;
        }
        static AudioClip Sound(string name,float frequency,float duration,float noise)
        {
            string path=Folder+"/"+name+".wav";var cached=AssetDatabase.LoadAssetAtPath<AudioClip>(path);if(cached!=null)return cached;
            const int rate=22050;int count=Mathf.CeilToInt(duration*rate);var rng=new System.Random(1729+(int)frequency);
            using(var stream=File.Create(path))using(var writer=new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
                for(int i=0;i<count;i++)
                {
                    float t=(float)i/rate;float envelope=Mathf.Min(1,t/.008f)*Mathf.Pow(1-t/duration,2);
                    float tone=Mathf.Sin(t*frequency*Mathf.PI*2)+.35f*Mathf.Sin(t*frequency*1.5f*Mathf.PI*2);
                    if(name=="Cache Released")tone=.6f*Mathf.Sin(t*(t<.35f?220:t<.7f?277:330)*Mathf.PI*2);
                    float sample=(tone*.22f+((float)rng.NextDouble()*2-1)*noise)*envelope;
                    writer.Write((short)(Mathf.Clamp(sample,-1,1)*32767));
                }
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);var settings=importer.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;
            importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        static void EnsureFolder(string path)
        {
            var parts=path.Split('/');string current=parts[0];for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,parts[i]);current=next;}
        }
    }
}
#endif
