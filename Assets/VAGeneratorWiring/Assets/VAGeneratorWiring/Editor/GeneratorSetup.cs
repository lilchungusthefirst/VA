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
using VALanternSymbols;
using VAArcticWorld30;

namespace VAGeneratorWiring.Editor
{
    /// <summary>Additive installer for the inspected VA mountain scene. Never replaces a working input owner.</summary>
    public static class GeneratorSetup
    {
        public const string Folder = "Assets/VAGeneratorWiring/Generated";
        public const string RootName = "Puzzle 3 - Generator Wiring";

        [MenuItem("Tools/VA/Generator Wiring/Install In Mountain Map")]
        public static void Install() { Install(false); }

        [MenuItem("Tools/VA/Generator Wiring/Install Near Selected Marker")]
        public static void InstallNearSelectedMarker() { Install(true); }

        static void Install(bool useSelectedMarker)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing Puzzle 3.");
            if (UnityEngine.Object.FindObjectsByType<GeneratorPuzzleState>(FindObjectsInactive.Include).Length != 0)
                throw new InvalidOperationException("A generator puzzle is already installed. Select and edit it; do not install twice.");
            var caves = UnityEngine.Object.FindObjectsByType<LanternPuzzleState>(FindObjectsInactive.Include)
                .Where(s => s.puzzleId == "lantern-cave-01").ToArray();
            var actors = UnityEngine.Object.FindObjectsByType<CabinInteractor>(FindObjectsInactive.Include);
            if (caves.Length != 1 || actors.Length != 1)
                throw new InvalidOperationException("Open the mountain scene with one installed Lantern Symbols puzzle and one existing local CabinInteractor.");
            var cave = caves[0]; var actor = actors[0];
            if (actor.gameplay == null || actor.playerCamera == null || actor.gameplay.movement == null ||
                actor.gameplay.hotbar == null || actor.gameplay.health == null || actor.gameplay.backpack == null)
                throw new InvalidOperationException("The existing cabin player's camera, movement, hotbar, health and backpack must be connected first.");
            var tower = FindTower(cave.transform.position, cave.gameObject.scene);
            if (tower == null)
                throw new InvalidOperationException("No Wooden_Fire_Lookout_PS1 scene instance was found. Place the existing tower prefab in this scene, then run the installer.");
            Vector3 searchOrigin = tower.position;
            if (useSelectedMarker)
            {
                var marker = Selection.activeTransform;
                if (marker == null || EditorUtility.IsPersistent(marker) || marker.gameObject.scene != cave.gameObject.scene)
                    throw new InvalidOperationException("Select an Empty GameObject in the mountain scene at the desired generator location, then run Install Near Selected Marker.");
                searchOrigin = marker.position;
            }
            Vector3 position = FindPlacement(searchOrigin, cave.gameObject.scene, useSelectedMarker);
            CreateAt(position, Quaternion.identity, tower, cave, actor);
        }

        /// <summary>Manual placement API: floor position must be on clear, walkable terrain.</summary>
        public static GameObject CreateAt(Vector3 position, Quaternion rotation, Transform tower,
            LanternPuzzleState cave, CabinInteractor actor)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (tower == null || cave == null || actor == null || actor.gameplay == null) throw new ArgumentException("Tower, cave and existing player are required.");
            if (!cave.gameObject.scene.IsValid() || !cave.gameObject.scene.isLoaded ||
                tower.gameObject.scene != cave.gameObject.scene || actor.gameObject.scene != cave.gameObject.scene)
                throw new InvalidOperationException("The cave, tower and player must belong to the same loaded scene.");
            if (UnityEngine.Object.FindObjectsByType<GeneratorPuzzleState>(FindObjectsInactive.Include).Length != 0)
                throw new InvalidOperationException("A generator puzzle already exists.");
            EnsureFolder(Folder);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install generator wiring puzzle");
            GameObject root = null;
            try
            {
                root = New(RootName, null);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, cave.gameObject.scene);
                root.transform.SetPositionAndRotation(position, rotation);
                var state = root.AddComponent<GeneratorPuzzleState>();
                state.puzzleId = "generator-01"; state.isAuthority = true; state.lanternPuzzle = cave;
                var view = root.AddComponent<GeneratorPowerView>(); view.puzzle = state; view.towerAnchor = tower;
                var dark = Material("Blackened Iron", new Color32(35, 41, 43, 255));
                var olive = Material("Ranger Olive", new Color32(81, 91, 65, 255));
                var rust = Material("Rust Copper", new Color32(132, 76, 45, 255));
                var amber = Material("Amber Paint", new Color32(232, 167, 59, 255));
                var snow = Material("Packed Snow", new Color32(170, 184, 187, 255));
                var pale = Material("Printed Chalk", new Color32(222, 214, 176, 255), true);
                var red = Material("Red Button", new Color32(150, 43, 36, 255));
                var green = Material("Powered Green", new Color32(118, 230, 119, 255), true);
                var orangeGlow = Material("Lamp Amber Glow", new Color32(255, 203, 119, 255), true);
                Box("Concrete footing", root.transform, new Vector3(0, -.025f, 0), new Vector3(3.5f, .05f, 2.5f), snow);
                var machine = New("Generator Machine", root.transform).transform;
                Box("Steel base", machine, new Vector3(0, .13f, 0), new Vector3(1.7f, .2f, .8f), dark);
                var vibrating = New("Engine Vibration", machine).transform; view.engineBody = vibrating;
                Box("Olive engine housing", vibrating, new Vector3(.25f, .55f, .04f), new Vector3(1.05f, .66f, .7f), olive, false);
                Box("Fuel tank", vibrating, new Vector3(.20f, .97f, .04f), new Vector3(1.05f, .16f, .64f), rust, false);
                Box("Snow on tank", vibrating, new Vector3(.20f, 1.06f, .04f), new Vector3(1.08f, .045f, .65f), snow, false);
                for (int i = 0; i < 7; i++)
                    Box("Cooling grille " + i, vibrating, new Vector3(.20f + i * .075f, .56f, -.318f), new Vector3(.025f, .33f, .018f), dark, false);
                Box("Exhaust", vibrating, new Vector3(.65f, 1.19f, .20f), new Vector3(.12f, .45f, .12f), dark, false);
                var wheel = New("Flywheel Rotor", vibrating).transform; wheel.localPosition = new Vector3(-.61f, .53f, -.15f);
                view.flywheel = wheel;
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f; float radians = angle * Mathf.Deg2Rad;
                    var rim = Box("Octagonal rim " + i, wheel, new Vector3(Mathf.Cos(radians) * .265f, Mathf.Sin(radians) * .265f, 0),
                        new Vector3(.24f, .065f, .12f), dark, false);
                    rim.transform.localRotation = Quaternion.Euler(0, 0, angle + 90);
                }
                Box("Rotor spoke A", wheel, Vector3.zero, new Vector3(.48f, .05f, .11f), rust, false);
                Box("Rotor spoke B", wheel, Vector3.zero, new Vector3(.05f, .48f, .11f), rust, false);
                Box("Rotor pin", wheel, new Vector3(.13f, .08f, -.10f), new Vector3(.06f, .06f, .16f), amber, false);
                // Physical machine collider stays stable while only its visual engine vibrates.
                var machineCollider = machine.gameObject.AddComponent<BoxCollider>(); machineCollider.center = new Vector3(0, .55f, .02f); machineCollider.size = new Vector3(1.75f, .94f, .85f);

                var actions = new List<GeneratorAction>();
                var panel = Box("Wiring Access Panel", root.transform, new Vector3(-.26f, .70f, -.53f), new Vector3(.57f, .44f, .12f), dark);
                actions.Add(Action(panel, state, GeneratorActionKind.Panel));
                Label("WIRING PANEL", root.transform, new Vector3(-.26f, .75f, -.596f), .006f, pale);
                Label("[ F ]", root.transform, new Vector3(-.26f, .63f, -.596f), .006f, amber);
                var fuse = Box("Fuse Socket", root.transform, new Vector3(.29f, .73f, -.53f), new Vector3(.23f, .29f, .12f), dark);
                actions.Add(Action(fuse, state, GeneratorActionKind.InstallFuse));
                Label("FUSE", root.transform, new Vector3(.29f, .94f, -.596f), .0055f, pale);
                view.installedFuse = Box("Installed Fuse", root.transform, new Vector3(.29f, .73f, -.605f), new Vector3(.08f, .20f, .035f), amber, false);
                view.installedFuse.SetActive(false);
                var spool = Box("Cable Reel Socket", root.transform, new Vector3(.63f, .43f, -.53f), new Vector3(.30f, .23f, .12f), dark);
                actions.Add(Action(spool, state, GeneratorActionKind.InstallSpool));
                Label("WIRE", root.transform, new Vector3(.63f, .61f, -.596f), .0055f, pale);
                view.installedSpool = Box("Installed Wire Spool", root.transform, new Vector3(.63f, .43f, -.605f), new Vector3(.22f, .15f, .04f), rust, false);
                view.installedSpool.SetActive(false);

                var safetyPost = New("Safety Lever Station", root.transform).transform; safetyPost.localPosition = new Vector3(-1.17f, 0, -.05f);
                Box("Safety pedestal", safetyPost, new Vector3(0, .40f, 0), new Vector3(.12f, .8f, .12f), dark);
                var leverPlate = Box("Safety lever plate", safetyPost, new Vector3(0, .74f, -.04f), new Vector3(.34f, .26f, .16f), amber);
                actions.Add(Action(leverPlate, state, GeneratorActionKind.SafetyLever));
                var lever = New("Lever Pivot", safetyPost).transform; lever.localPosition = new Vector3(0, .72f, -.14f); view.lever = lever;
                Box("Lever arm", lever, new Vector3(0, .12f, 0), new Vector3(.045f, .26f, .045f), rust, false);
                Box("Lever grip", lever, new Vector3(0, .24f, 0), new Vector3(.22f, .065f, .065f), dark, false);
                Label("HOLD F", root.transform, new Vector3(-1.17f, 1.02f, -.15f), .006f, pale);
                Label("SAFETY", root.transform, new Vector3(-1.17f, .93f, -.15f), .006f, pale);
                // Distinct station, not another hotspot on the lever; a second actor must start.
                var start = Box("Generator Start Button", root.transform, new Vector3(1.15f, .72f, -.05f), new Vector3(.30f, .30f, .25f), red);
                Box("Starter pedestal", root.transform, new Vector3(1.15f, .35f, .04f), new Vector3(.11f, .7f, .11f), dark);
                actions.Add(Action(start, state, GeneratorActionKind.Start));
                Label("START", root.transform, new Vector3(1.15f, .98f, -.19f), .006f, pale);
                Label("[ F ]", root.transform, new Vector3(1.15f, .72f, -.181f), .006f, pale);

                // Place beside/behind the safety station so its board cannot occlude the lever's F ray.
                var note = New("Wiring Maintenance Note", root.transform).transform; note.localPosition = new Vector3(-1.45f, .7f, .65f);
                Box("Note board", note, Vector3.zero, new Vector3(.71f, .66f, .04f), olive);
                Label("RANGER SERVICE\nRED - B\nBLUE - C\nYELLOW - A\nHOLD SAFETY\nUNTIL ENGINE RUNS", note, new Vector3(0, 0, -.026f), .007f, pale);
                Box("Note stake", note, new Vector3(0, -.4f, .025f), new Vector3(.08f, .8f, .08f), rust);

                AddTowerPower(root, tower, view, dark, orangeGlow);
                var radio = New("Puzzle 4 - Emergency Radio Power Gate", root.transform);
                radio.transform.localPosition = new Vector3(1.22f, 0, -1.08f);
                Box("Radio stand", radio.transform, new Vector3(0, .28f, 0), new Vector3(.09f, .56f, .09f), dark);
                var radioCase = Box("Emergency Radio", radio.transform, new Vector3(0, .66f, 0), new Vector3(.55f, .38f, .25f), olive);
                Box("Radio speaker", radio.transform, new Vector3(-.11f, .67f, -.136f), new Vector3(.22f, .23f, .022f), dark, false);
                Box("Radio antenna", radio.transform, new Vector3(.20f, 1.0f, .06f), new Vector3(.018f, .5f, .018f), rust, false);
                var lamp = Box("Radio powered LED", radio.transform, new Vector3(.15f, .76f, -.14f), new Vector3(.055f, .055f, .018f), green, false);
                lamp.SetActive(false);
                Label("RADIO", radio.transform, new Vector3(0, .94f, -.15f), .006f, pale);
                var radioPower = radio.AddComponent<GeneratorRadioPower>(); radioPower.puzzle = state; radioPower.poweredIndicators = new[] { lamp };
                var radioAction = Action(radioCase, state, GeneratorActionKind.Radio); radioAction.radioPower = radioPower; actions.Add(radioAction);
                state.targets = actions.ToArray();

                var effects = New("Generator Mechanical Audio", root.transform).AddComponent<AudioSource>();
                ConfigureAudio(effects, .7f); view.effectsSource = effects;
                var engine = New("Engine Loop Audio", root.transform).AddComponent<AudioSource>();
                ConfigureAudio(engine, .35f); engine.loop = true; view.engineSource = engine;
                view.startupClip = Sound("Engine_Start", 2f, 0);
                view.engineLoop = Sound("Engine_Loop", 1f, 1);
                view.installedClip = Sound("Part_Installed", .24f, 2);
                view.connectedClip = Sound("Wire_Connected", .15f, 3);
                view.wrongClip = Sound("Circuit_Error", .30f, 4);
                view.poweredClip = Sound("Power_Restored", .60f, 5);

                // A separate lease object prevents CabinInteractor from releasing this UI's lease.
                var local = New("Generator Local Player", actor.transform);
                var bridge = local.AddComponent<VAGameplayBridge>();
                bridge.movement = actor.gameplay.movement; bridge.hotbar = actor.gameplay.hotbar;
                bridge.backpack = actor.gameplay.backpack; bridge.health = actor.gameplay.health;
                var wiringUI = local.AddComponent<GeneratorWiringUI>();
                var player = local.AddComponent<GeneratorPlayer>();
                player.interactor = actor; player.modalBridge = bridge; player.wiringUI = wiringUI;
                player.puzzle = state; player.actorId = "local-player"; player.localOwner = true;
                ConnectForestClearing(root);
                EditorUtility.SetDirty(state); EditorUtility.SetDirty(player); EditorUtility.SetDirty(view); EditorUtility.SetDirty(bridge);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(root.scene);
                Undo.CollapseUndoOperations(group); Selection.activeGameObject = root;
                Debug.Log("Puzzle 3 installed beside the existing mountain tower. Save the scene. No existing F/E, inventory, health or movement scripts were changed. Two distinct authority actors are required to start the generator.", root);
                return root;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }

        static Transform FindTower(Vector3 near, UnityEngine.SceneManagement.Scene scene)
        {
            return UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.gameObject.scene == scene && t.name.StartsWith("Wooden_Fire_Lookout_PS1", StringComparison.Ordinal) &&
                    t.GetComponentsInChildren<Renderer>(true).Length > 0)
                .OrderBy(t => Vector3.SqrMagnitude(t.position - near)).FirstOrDefault();
        }

        // The Arctic world uses generated mesh tiles, NOT Unity TerrainCollider.
        // Reuse the same constrained ground classification for support and obstruction checks.
        static bool IsPlacementGround(Collider collider, UnityEngine.SceneManagement.Scene scene)
        {
            if (collider == null || !collider.enabled || collider.isTrigger ||
                !collider.gameObject.activeInHierarchy || collider.gameObject.scene != scene) return false;
            if (collider is TerrainCollider) return true;
            var mesh = collider as MeshCollider;
            return mesh != null && !mesh.convex && mesh.sharedMesh != null &&
                mesh.name == "Ground collision" && mesh.GetComponentInParent<ArcticWorldRoot>() != null &&
                mesh.GetComponentInParent<ArcticClimbSurface>() == null;
        }

        static bool TryPlacement(Vector3 origin, UnityEngine.SceneManagement.Scene scene,
            out Vector3 position, out int rejection, out float heightSpread)
        {
            position = default; rejection = 0; heightSpread = float.PositiveInfinity;
            float low = float.MaxValue, high = float.MinValue;
            // 25 support probes cover the work area, not just the machine centre.
            for (int ix = -2; ix <= 2; ix++) for (int iz = -2; iz <= 2; iz++)
            {
                if (!Physics.Raycast(new Vector3(origin.x + ix * .925f, origin.y + 60, origin.z + iz * .8f),
                    Vector3.down, out RaycastHit hit, 180, ~0, QueryTriggerInteraction.Ignore) ||
                    !IsPlacementGround(hit.collider, scene))
                { rejection = 1; return false; }
                // Do not ray through roofs/props or place on ice/climbing faces.
                if (hit.normal.y < .94f) { rejection = 2; return false; }
                low = Mathf.Min(low, hit.point.y); high = Mathf.Max(high, hit.point.y);
            }
            // Preserve the small player's accessible footing: don't hide a bad slope with a high slab.
            heightSpread = high - low;
            if (heightSpread > .15f) { rejection = 2; return false; }
            bool blocked = Physics.OverlapBox(new Vector3(origin.x, high + .8f, origin.z),
                new Vector3(1.85f, .7f, 1.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Any(c => c.gameObject.scene == scene && !IsPlacementGround(c, scene));
            if (blocked) { rejection = 3; return false; }
            position = new Vector3(origin.x, high + .025f, origin.z);
            return true;
        }

        static Vector3 FindPlacement(Vector3 origin, UnityEngine.SceneManagement.Scene scene, bool includeCentre)
        {
            Physics.SyncTransforms();
            int[] rejections = new int[4];
            Vector3 position, fallback = default; int rejection; float heightSpread;
            bool hasFallback = false;
            if (includeCentre)
            {
                if (TryPlacement(origin, scene, out position, out rejection, out heightSpread)) return position;
                rejections[rejection]++;
            }
            // The original six points were all on a slope in this map. Search nearby rings
            // instead of relaxing collision/slope checks or flattening the player's terrain.
            float[] radii = { 6, 8, 10, 12, 16, 20, 24, 28, 30, 32, 36, 40, 48 };
            foreach (float radius in radii)
                for (int i = 0; i < 32; i++)
                {
                    float angle = i * Mathf.PI * 2 / 32;
                    Vector3 candidate = origin + new Vector3(Mathf.Sin(angle) * radius, 0, -Mathf.Cos(angle) * radius);
                    if (TryPlacement(candidate, scene, out position, out rejection, out heightSpread))
                    {
                        // Prefer very shallow footing for the scaled player, retaining the first
                        // valid <=15 cm site as a fallback if no <=8 cm site is available.
                        if (!hasFallback) { fallback = position; hasFallback = true; }
                        if (heightSpread <= .08f)
                        {
                            Debug.Log("Generator placement: found dry, clear mesh/terrain ground " + radius +
                                " m from the search centre at " + position + ".");
                            return position;
                        }
                    }
                    rejections[rejection]++;
                }
            if (hasFallback) return fallback;
            throw new InvalidOperationException("Generator placement checked 416 locations up to 48 m away. " +
                "Unsupported ground or covered probes: " + rejections[1] + "; uneven/steep: " + rejections[2] +
                "; obstructed: " + rejections[3] + ". Select an Empty GameObject on a clear, flat patch of the mountain map, " +
                "then use Tools > VA > Generator Wiring > Install Near Selected Marker. No scene objects were changed.");
        }

        static void AddTowerPower(GameObject root, Transform tower, GeneratorPowerView view, Material dark, Material glow)
        {
            var lamps = New("Fire Lookout Tower Lamps", root.transform).transform;
            lamps.SetPositionAndRotation(tower.position, tower.rotation); lamps.localScale = tower.lossyScale;
            var lights = new List<Light>(); var glows = new List<GameObject>();
            Vector3[] points = { new Vector3(-1.6f, 8.5f, -1.3f), new Vector3(1.6f, 8.5f, -1.3f), new Vector3(0, 7.8f, 1.7f) };
            for (int i = 0; i < points.Length; i++)
            {
                Box("Lamp housing " + i, lamps, points[i], new Vector3(.24f, .34f, .24f), dark, false);
                var lightVisual = Box("Lamp glow " + i, lamps, points[i] + new Vector3(0, 0, -.135f), new Vector3(.17f, .23f, .025f), glow, false);
                lightVisual.SetActive(false); glows.Add(lightVisual);
                var lightGo = New("Tower light " + i, lamps); lightGo.transform.localPosition = points[i] + new Vector3(0, 0, -.25f);
                var light = lightGo.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1, .72f, .35f);
                light.intensity = 3.5f; light.range = 11; light.shadows = LightShadows.Hard; light.enabled = false; lights.Add(light);
            }
            view.towerLights = lights.ToArray(); view.poweredGlows = glows.ToArray();
        }

        static void ConnectForestClearing(GameObject root)
        {
            foreach (var forest in UnityEngine.Object.FindObjectsByType<ArcticForest>(FindObjectsInactive.Exclude))
            {
                if (forest.gameObject.scene != root.scene) continue;
                Undo.RecordObject(forest, "Clear generator service area");
                var clearings = new List<ArcticForest.Clearing>(forest.clearings ?? Array.Empty<ArcticForest.Clearing>());
                clearings.Add(new ArcticForest.Clearing { anchor = root.transform, center = new Vector3(0, 1.5f, 0), size = new Vector3(6, 7, 6) });
                forest.clearings = clearings.ToArray(); forest.RefreshClearings(); EditorUtility.SetDirty(forest);
                PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
            }
        }

        static GeneratorAction Action(GameObject target, GeneratorPuzzleState state, GeneratorActionKind kind)
        {
            var action = target.AddComponent<GeneratorAction>(); action.puzzle = state; action.kind = kind;
            var interaction = target.AddComponent<CabinInteractable>(); interaction.kind = CabinInteractable.InteractionKind.Action; interaction.action = action;
            return action;
        }
        static GameObject New(string name, Transform parent)
        {
            var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Create generator puzzle object");
            if (parent != null) go.transform.SetParent(parent, false); return go;
        }
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Create generator geometry"); go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
        }
        static void Label(string text, Transform parent, Vector3 position, float unit, Material ink)
        {
            string name = "Label " + text.Replace('\n', ' ');
            string path = Folder + "/Label_" + string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                var vertices = new List<Vector3>(); var triangles = new List<int>(); string[] lines = text.Split('\n');
                for (int line = 0; line < lines.Length; line++) for (int i = 0; i < lines[line].Length; i++)
                    for (int y = 0; y < 7; y++) for (int x = 0; x < 5; x++) if (CabinPixelText.GlyphPixel(lines[line][i], x, y))
                    {
                        float px = i * 6 + x - (lines[line].Length * 6 - 1) * .5f;
                        float py = (lines.Length * 10 - 3) * .5f - line * 10 - y; int n = vertices.Count;
                        vertices.Add(new Vector3(px, py - 1, 0)); vertices.Add(new Vector3(px + 1, py - 1, 0));
                        vertices.Add(new Vector3(px + 1, py, 0)); vertices.Add(new Vector3(px, py, 0));
                        triangles.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                    }
                mesh = new Mesh { name = name }; mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var go = New(name, parent); go.transform.localPosition = position; go.transform.localScale = Vector3.one * unit;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }
        static Material Material(string name, Color color, bool unlit = false)
        {
            string path = Folder + "/" + name + ".mat"; var cached = AssetDatabase.LoadAssetAtPath<Material>(path); if (cached != null) return cached;
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find(unlit ? "Unlit/Color" : "Standard");
            if (shader == null) throw new InvalidOperationException("No compatible shader found.");
            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0);
            if (!unlit)
            {
                string texturePath = Folder + "/" + name + " Dither.asset";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (texture == null)
                {
                    texture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = name + " Dither", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                    var pixels = new Color32[256]; var random = new System.Random(3041 + name.Length);
                    for (int i = 0; i < pixels.Length; i++) { byte value = (byte)random.Next(186, 255); pixels[i] = new Color32(value, value, value, 255); }
                    texture.SetPixels32(pixels); texture.Apply(); AssetDatabase.CreateAsset(texture, texturePath);
                }
                material.mainTexture = texture; material.mainTextureScale = new Vector2(4, 4);
            }
            AssetDatabase.CreateAsset(material, path); return material;
        }
        static void ConfigureAudio(AudioSource source, float volume)
        { source.playOnAwake = false; source.spatialBlend = 1; source.volume = volume; source.minDistance = 1.5f; source.maxDistance = 26; source.rolloffMode = AudioRolloffMode.Linear; }
        static AudioClip Sound(string name, float duration, int mode)
        {
            string path = Folder + "/" + name + ".wav"; var existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path); if (existing != null) return existing;
            const int rate = 22050; int count = Mathf.RoundToInt(duration * rate); var random = new System.Random(7231 + mode);
            using (var stream = File.Create(path)) using (var writer = new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + count * 2); writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(count * 2);
                for (int i = 0; i < count; i++)
                {
                    double t = (double)i / rate; double noise = random.NextDouble() * 2 - 1; double sample;
                    if (mode == 1)
                    {
                        // Integer cycles and periodic deterministic texture make a seamless one-second loop.
                        double pulse = .62 + .38 * Math.Sin(t * 2 * Math.PI * 16);
                        sample = (.28 * Math.Sin(t * 2 * Math.PI * 64) + .10 * Math.Sin(t * 2 * Math.PI * 128) + .06 * Math.Sin(t * 2 * Math.PI * 997)) * pulse;
                    }
                    else if (mode == 0)
                    {
                        double spin = 25 * t + 24 * t * t; double cadence = .35 + .65 * Math.Pow(Math.Max(0, Math.Sin(t * 2 * Math.PI * 8)), 4);
                        sample = (.34 * Math.Sin(spin * 2 * Math.PI) + noise * .18) * cadence * Math.Min(1, t / .03) * Math.Min(1, (duration - t) / .08);
                    }
                    else
                    {
                        double frequency = mode == 2 ? 180 : mode == 3 ? 680 : mode == 4 ? 95 : (t < .2 ? 330 : t < .4 ? 440 : 660);
                        double envelope = Math.Min(1, t / .006) * Math.Pow(Math.Max(0, 1 - t / duration), 1.4);
                        sample = (.3 * Math.Sin(t * frequency * 2 * Math.PI) + noise * (mode == 2 ? .3 : .025)) * envelope;
                    }
                    writer.Write((short)(Math.Max(-1, Math.Min(1, sample)) * 32767));
                }
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path); var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad; settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings; importer.forceToMono = true; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/'); string current = parts[0];
            for (int i = 1; i < parts.Length; i++) { string next = current + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]); current = next; }
        }
    }
}
#endif
