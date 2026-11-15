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
using VAGeneratorWiring;
using VAArcticWorld30;

namespace VARadioSignal.Editor
{
    /// <summary>Additive setup for the inspected mountain scene. Run only after making a scene backup.</summary>
    public static class RadioSetup
    {
        public const string Folder = "Assets/VARadioSignal/Generated";
        public const string RootName = "Puzzle 4 - Emergency Radio Signal";

        [MenuItem("Tools/VA/Emergency Radio/Install In Active Mountain Scene")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing the radio puzzle.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("Open the mountain scene first.");
            if (UnityEngine.Object.FindObjectsByType<RadioPuzzleState>(FindObjectsInactive.Include).Length != 0)
                throw new InvalidOperationException("The radio puzzle is already installed. Edit its existing references instead.");
            var gates = UnityEngine.Object.FindObjectsByType<GeneratorRadioPower>(FindObjectsInactive.Include).Where(p => p.gameObject.scene == scene).ToArray();
            var actors = UnityEngine.Object.FindObjectsByType<CabinInteractor>(FindObjectsInactive.Include).Where(p => p.gameObject.scene == scene).ToArray();
            if (gates.Length != 1 || actors.Length != 1) throw new InvalidOperationException("Expected the installed generator radio gate and one local cabin interactor.");
            var gate = gates[0]; var actor = actors[0];
            var generatorView = gate.puzzle != null ? gate.puzzle.GetComponent<GeneratorPowerView>() : null;
            var tower = generatorView != null ? generatorView.towerAnchor : null;
            if (tower == null || tower.gameObject.scene != scene) throw new InvalidOperationException("The generator must reference the existing mountain tower.");
            var radioCase = gate.GetComponentsInChildren<GeneratorAction>(true).FirstOrDefault(a => a.kind == GeneratorActionKind.Radio);
            if (radioCase == null || actor.gameplay == null || actor.playerCamera == null) throw new InvalidOperationException("The existing radio case and player bridge are required.");
            var voice = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Rescue_Response.wav");
            if (voice == null) throw new InvalidOperationException("Import the supplied Rescue_Response.wav before installing.");
            EnsureFolder(Folder);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install emergency radio puzzle");
            try
            {
                var root = New(RootName, null);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.position = tower.position;
                var state = root.AddComponent<RadioPuzzleState>(); state.powerGate = gate; state.isAuthority = true; state.soloTesting = false;
                var presentation = root.AddComponent<RadioPresentation>(); presentation.puzzle = state;
                presentation.endingArtwork = Resources.Load<Texture2D>("VARadioSignal/Ending_Thanks_For_Playing");
                var iron = Material("Weathered Iron", new Color32(44, 53, 57, 255));
                var snow = Material("Roof Snow", new Color32(181, 195, 195, 255));
                var wood = Material("Maintenance Timber", new Color32(101, 78, 56, 255));
                var red = Material("Rescue Red", new Color32(166, 47, 39, 255));
                var white = Material("Rescue Ivory", new Color32(207, 206, 179, 255));
                var glass = Material("Cockpit Glass", new Color32(28, 52, 62, 255));
                var ink = Material("Luminous Lettering", new Color32(213, 231, 181, 255), true);
                var amber = Material("Safety Amber", new Color32(221, 161, 54, 255));
                var towerRenderers = tower.GetComponentsInChildren<Renderer>(true);
                if (towerRenderers.Length == 0) throw new InvalidOperationException("Tower mesh is missing.");
                Bounds bounds = towerRenderers[0].bounds;
                foreach (var renderer in towerRenderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                float roofY = bounds.max.y + .18f;

                // Reuse the working power-gated radio; the generator's serialized Radio action remains intact.
                Undo.RecordObject(gate.transform, "Place existing emergency radio at tower");
                Undo.SetTransformParent(gate.transform, root.transform, "Reuse existing emergency radio");
                Vector3 radioFloor = Floor(tower.position + new Vector3(0, 0, -5.0f), tower, root.transform);
                gate.transform.SetPositionAndRotation(radioFloor, Quaternion.identity);
                var radio = Undo.AddComponent<RadioAction>(radioCase.gameObject); radio.puzzle = state; radio.station = RadioStation.Radio;
                var radioTarget = radioCase.GetComponent<CabinInteractable>(); Undo.RecordObject(radioTarget, "Connect radio interaction");
                radioTarget.kind = CabinInteractable.InteractionKind.Action; radioTarget.action = radio; radioTarget.title = "EMERGENCY RADIO";
                state.radioStation = radio;
                var radioBoard = New("Radio Operating Instructions", root.transform).transform;
                radioBoard.position = radioFloor + new Vector3(.95f, .86f, .15f);
                Box("Instruction plate", radioBoard, Vector3.zero, new Vector3(1.0f, .67f, .055f), iron);
                Label("EMERGENCY 121.50\nPARTNER: ROOFTOP\nAZ035 / EL022\nSTABLE SIGNAL 95%", radioBoard, new Vector3(0, 0, -.031f), .009f, ink);
                Box("Instruction post", radioBoard, new Vector3(0, -.43f, 0), new Vector3(.08f, .86f, .08f), wood);

                var access = New("Rooftop Maintenance Access", root.transform).transform;
                BuildAccess(access, tower, root.transform, roofY, bounds, iron, wood, amber, snow, ink);
                var rooftop = New("Rooftop Antenna Station", root.transform).transform;
                rooftop.position = new Vector3(tower.position.x, roofY, tower.position.z);
                Box("Antenna base", rooftop, new Vector3(0, .1f, .4f), new Vector3(1.0f, .2f, 1.0f), iron);
                Box("Mast", rooftop, new Vector3(0, 1.1f, .4f), new Vector3(.1f, 2.0f, .1f), iron, false);
                var crank = Box("Antenna Direction Controls", rooftop, new Vector3(0, .65f, -.10f), new Vector3(.7f, .4f, .24f), amber);
                var antennaAction = Undo.AddComponent<RadioAction>(crank); antennaAction.puzzle = state; antennaAction.station = RadioStation.Antenna;
                var antennaTarget = Undo.AddComponent<CabinInteractable>(crank); antennaTarget.kind = CabinInteractable.InteractionKind.Action; antennaTarget.action = antennaAction; antennaTarget.title = "ROOFTOP ANTENNA";
                state.antennaStation = antennaAction;
                Label("ANTENNA\nAZ035 EL022\n[ F ]", rooftop, new Vector3(0, .69f, -.231f), .008f, ink);
                var yaw = New("Antenna Azimuth Pivot", rooftop).transform; yaw.localPosition = new Vector3(0, 2.13f, .4f);
                var elevation = New("Antenna Elevation Pivot", yaw).transform;
                BuildAntenna(elevation, iron, white, red);
                presentation.antennaYaw = yaw; presentation.antennaElevation = elevation;

                var local = New("Radio Local Player", actor.transform);
                var bridge = local.AddComponent<VAGameplayBridge>();
                bridge.movement = actor.gameplay.movement; bridge.hotbar = actor.gameplay.hotbar;
                bridge.backpack = actor.gameplay.backpack; bridge.health = actor.gameplay.health;
                var ui = local.AddComponent<RadioPanelUI>();
                var player = local.AddComponent<RadioPlayer>();
                player.interactor = actor; player.modalBridge = bridge; player.ui = ui; player.puzzle = state;
                player.actorId = "local-player"; player.localOwner = true;

                presentation.approachStart = New("Helicopter Approach Start", root.transform).transform;
                presentation.approachStart.position = tower.position + new Vector3(115, 58, -145);
                presentation.rescueHover = New("Helicopter Rescue Hover", root.transform).transform;
                presentation.rescueHover.position = tower.position + new Vector3(0, 21, -18);
                player.rescueView = New("Rescue Cinematic View", root.transform).transform;
                player.rescueView.position = tower.position + new Vector3(-9, 15, -32);
                player.rescueView.LookAt(presentation.rescueHover.position + new Vector3(6, 3, 0));
                BuildHelicopter(root.transform, presentation, iron, white, red, glass, ink);
                presentation.helicopter.position = presentation.approachStart.position;

                presentation.staticSource = Audio("Radio Static Audio", gate.transform, .10f, false);
                presentation.effectsSource = Audio("Radio Contact and Rescue Response", root.transform, .85f, false);
                presentation.rotorSource = Audio("Helicopter Rotor Audio", presentation.helicopter, .7f, true);
                presentation.staticLoop = Sound("Radio_Static", 2f, 0);
                presentation.tuningClip = Sound("Tuning_Click", .065f, 1);
                presentation.contactClip = Sound("Contact_Lock", .65f, 2);
                presentation.transmitClip = Sound("Emergency_Transmit", 1.8f, 3);
                presentation.rotorLoop = Sound("Rescue_Rotor_Loop", 2f, 4);
                presentation.rescueVoiceClip = voice;
                presentation.helicopter.gameObject.SetActive(false);
                ConnectForestClearing(root);
                EditorUtility.SetDirty(state); EditorUtility.SetDirty(presentation); EditorUtility.SetDirty(player); EditorUtility.SetDirty(bridge); EditorUtility.SetDirty(radioTarget);
                EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = root;
                Debug.Log("Emergency Radio installed using the existing F dispatcher and generator power gate. Radio solo testing defaults OFF. Save the scene after validation.", root);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        /// <summary>Exclude forest visuals and generated colliders around the authored radio/stairs only.</summary>
        public static void ConnectForestClearing(GameObject root)
        {
            if (root == null || !root.scene.IsValid()) throw new ArgumentException("A scene radio root is required.");
            foreach (var forest in UnityEngine.Object.FindObjectsByType<ArcticForest>(FindObjectsInactive.Exclude))
            {
                if (forest.gameObject.scene != root.scene) continue;
                Undo.RecordObject(forest, "Clear emergency radio service area");
                var clearings = new List<ArcticForest.Clearing>(forest.clearings ?? Array.Empty<ArcticForest.Clearing>());
                var clearing = clearings.FirstOrDefault(c => c != null && c.anchor == root.transform);
                if (clearing == null)
                {
                    clearing = new ArcticForest.Clearing { anchor = root.transform };
                    clearings.Add(clearing);
                }
                clearing.center = new Vector3(3, 5, -1);
                clearing.size = new Vector3(17, 30, 15);
                forest.clearings = clearings.ToArray();
                forest.RefreshClearings();
                EditorUtility.SetDirty(forest);
                PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
            }
        }

        static void BuildAccess(Transform parent, Transform tower, Transform puzzleRoot, float roofY, Bounds towerBounds, Material iron, Material wood, Material amber, Material snow, Material ink)
        {
            float sideX = towerBounds.max.x + 1.65f;
            float zNear = tower.position.z - 3.3f, zFar = tower.position.z + 3.3f;
            Vector3 entrance = Floor(new Vector3(sideX, tower.position.y, zNear - 1.4f), tower, puzzleRoot);
            float baseY = entrance.y + .08f;
            float totalRise = roofY - baseY;
            int flights = Mathf.Max(2, Mathf.CeilToInt(totalRise / 3.0f)); if ((flights & 1) != 0) flights++;
            float rise = totalRise / flights;
            const float width = 2.1f, lane = 2.45f;
            BoxWorld("Stair entry landing", parent, new Vector3(sideX, baseY - .09f, zNear - .45f), new Vector3(width, .18f, 2.1f), wood);
            var entryRamp = New("Ground threshold ramp", parent).transform;
            Vector3 thresholdFrom = Floor(entrance + new Vector3(0, 0, -1.0f), tower, puzzleRoot);
            thresholdFrom.y -= .08f;
            Ramp(entryRamp, thresholdFrom, new Vector3(sideX, baseY + .02f, zNear - 1.55f), width, wood);
            for (int i = 0; i < flights; i++)
            {
                bool outbound = (i & 1) == 0;
                float x = sideX + (outbound ? 0 : lane);
                Vector3 from = new Vector3(x, baseY + i * rise, outbound ? zNear : zFar);
                Vector3 to = new Vector3(x, baseY + (i + 1) * rise, outbound ? zFar : zNear);
                var flight = New("Maintenance stair flight " + (i + 1), parent).transform;
                Ramp(flight, from, to, width, wood);
                // The collision surface is a smooth walkable ramp; timber nosings provide the stepped PSX silhouette.
                for (int step = 1; step < 23; step++)
                {
                    float t = step / 23f;
                    var tread = BoxWorld("Timber stair nosing", flight, Vector3.Lerp(from, to, t) + Vector3.up * .014f, new Vector3(width, .026f, .055f), amber, false);
                    tread.transform.rotation = Quaternion.identity;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 offset = new Vector3(side * width * .5f, .9f, 0);
                    Beam("Stair handrail", flight, from + offset, to + offset, .055f, iron, true);
                    Beam("Stair mid rail", flight, from + offset - Vector3.up * .45f, to + offset - Vector3.up * .45f, .045f, iron, true);
                    for (int post = 0; post <= 6; post++)
                    {
                        Vector3 bottom = Vector3.Lerp(from, to, post / 6f) + new Vector3(side * width * .5f, 0, 0);
                        Beam("Rail post", flight, bottom, bottom + Vector3.up * .92f, .055f, iron, true);
                    }
                }
                float landingZ = outbound ? zFar + .55f : zNear - .55f;
                BoxWorld("Switchback landing " + (i + 1), parent, new Vector3(sideX + lane * .5f, to.y - .09f, landingZ), new Vector3(lane + width, .18f, 1.35f), wood);
                Beam("Landing safety rail", parent, new Vector3(sideX - width*.5f, to.y + .9f, outbound ? zFar + 1.18f : zNear - 1.18f),
                    new Vector3(sideX + lane + width*.5f, to.y + .9f, outbound ? zFar + 1.18f : zNear - 1.18f), .055f, iron, true);
            }
            // The top landing joins a full roof deck. The entrance side is intentionally open.
            BoxWorld("Roof access bridge", parent, new Vector3((sideX + lane + tower.position.x) * .5f, roofY - .09f, zNear - .5f),
                new Vector3(sideX + lane - tower.position.x + width, .18f, 1.5f), wood);
            BoxWorld("Rooftop maintenance deck", parent, new Vector3(tower.position.x, roofY - .1f, tower.position.z), new Vector3(7.0f, .2f, 8.2f), snow);
            float deckX = tower.position.x, deckZ = tower.position.z;
            Beam("Roof west safety rail", parent, new Vector3(deckX - 3.45f, roofY + .9f, deckZ - 4), new Vector3(deckX - 3.45f, roofY + .9f, deckZ + 4), .07f, iron, true);
            Beam("Roof north safety rail", parent, new Vector3(deckX - 3.45f, roofY + .9f, deckZ + 4), new Vector3(deckX + 3.45f, roofY + .9f, deckZ + 4), .07f, iron, true);
            Beam("Roof south safety rail", parent, new Vector3(deckX - 3.45f, roofY + .9f, deckZ - 4), new Vector3(deckX + 3.45f, roofY + .9f, deckZ - 4), .07f, iron, true);
            Beam("Roof east safety rail", parent, new Vector3(deckX + 3.45f, roofY + .9f, deckZ - 2.7f), new Vector3(deckX + 3.45f, roofY + .9f, deckZ + 4), .07f, iron, true);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? sideX - width * .5f - .15f : sideX + lane + width * .5f + .15f;
                float z = (i < 2 ? zNear : zFar);
                Beam("Stair support column", parent, new Vector3(x, baseY - .3f, z), new Vector3(x, roofY, z), .12f, iron, true);
            }
            var sign = New("Rooftop Access Sign", parent).transform; sign.position = entrance + new Vector3(-1.5f, .8f, -.6f);
            Box("Access sign", sign, Vector3.zero, new Vector3(1.18f, .55f, .04f), iron);
            Label("ROOFTOP ACCESS\nANTENNA STATION\nFOLLOW STAIRS", sign, new Vector3(0, 0, -.025f), .009f, ink);
            Box("Access sign post", sign, new Vector3(0, -.4f, 0), new Vector3(.08f, .8f, .08f), wood);
        }

        static void BuildAntenna(Transform parent, Material iron, Material white, Material red)
        {
            // A recognisable directional Yagi: the boom points toward +Z before tuning.
            Box("Directional boom", parent, new Vector3(0, 0, .35f), new Vector3(.055f, .055f, 2.8f), iron, false);
            for (int i = 0; i < 7; i++)
                Box("Yagi element " + (i + 1), parent, new Vector3(0, 0, -.8f + i * .37f), new Vector3(1.9f - i * .17f, .04f, .04f), white, false);
            Box("Signal feed box", parent, new Vector3(0, -.10f, -.56f), new Vector3(.20f, .22f, .23f), red, false);
            Box("Reflector spine", parent, new Vector3(0, .15f, -.98f), new Vector3(.045f, .35f, .045f), iron, false);
            Box("Reflector upper", parent, new Vector3(0, .30f, -.98f), new Vector3(2, .04f, .04f), white, false);
            Box("Reflector lower", parent, new Vector3(0, -.30f, -.98f), new Vector3(2, .04f, .04f), white, false);
        }

        static void BuildHelicopter(Transform parent, RadioPresentation view, Material iron, Material white, Material red, Material glass, Material ink)
        {
            if (RadioHelicopterSetup.TryBuild(parent, view)) return;
            var heli = New("Mountain Rescue Helicopter", parent).transform; view.helicopter = heli;
            var body = New("Faceted rescue fuselage", heli);
            body.AddComponent<MeshFilter>().sharedMesh = FuselageMesh(); body.AddComponent<MeshRenderer>().sharedMaterial = white;
            Box("Red belly", heli, new Vector3(0, -.35f, .3f), new Vector3(1.75f, .38f, 3.0f), red, false);
            Box("Engine cowling", heli, new Vector3(0, 1.02f, -.25f), new Vector3(1.2f, .55f, 1.9f), red, false);
            Box("Cockpit windshield", heli, new Vector3(0, .42f, 2.05f), new Vector3(1.35f, .7f, .07f), glass, false).transform.localRotation = Quaternion.Euler(-23, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Cockpit side window", heli, new Vector3(side * .91f, .47f, 1.05f), new Vector3(.05f, .72f, 1.15f), glass, false);
                Box("Cabin side window", heli, new Vector3(side * .96f, .39f, -.32f), new Vector3(.045f, .62f, .95f), glass, false);
                Box("Rescue cross vertical", heli, new Vector3(side * .98f, .1f, -.9f), new Vector3(.05f, .5f, .18f), red, false);
                Box("Rescue cross horizontal", heli, new Vector3(side * .98f, .1f, -.9f), new Vector3(.05f, .18f, .5f), red, false);
                Beam("Skid forward strut", heli, new Vector3(side * .7f, -.43f, 1), new Vector3(side * 1.16f, -1.02f, 1), .10f, iron, false, false);
                Beam("Skid rear strut", heli, new Vector3(side * .7f, -.43f, -1), new Vector3(side * 1.16f, -1.02f, -1), .10f, iron, false, false);
                Box("Landing skid", heli, new Vector3(side * 1.16f, -1.05f, 0), new Vector3(.12f, .12f, 4.0f), iron, false);
                Beam("Skid nose", heli, new Vector3(side * 1.16f, -1.05f, 2), new Vector3(side * 1.16f, -.8f, 2.4f), .12f, iron, false, false);
            }
            Beam("Tapered tail boom", heli, new Vector3(0, .2f, -1.5f), new Vector3(0, .85f, -5.2f), .38f, red, false, false);
            Box("Tail stabilizer", heli, new Vector3(0, .75f, -4.65f), new Vector3(2.6f, .08f, .55f), white, false);
            var fin = Box("Tail fin", heli, new Vector3(0, 1.25f, -5.1f), new Vector3(.10f, 1.8f, .78f), red, false); fin.transform.localRotation = Quaternion.Euler(-16,0,0);
            Box("Rotor mast", heli, new Vector3(0, 1.65f, -.1f), new Vector3(.16f, .9f, .16f), iron, false);
            view.mainRotor = New("Main Rotor", heli).transform; view.mainRotor.localPosition = new Vector3(0, 2.06f, -.1f);
            Box("Main rotor blade A", view.mainRotor, Vector3.zero, new Vector3(10.5f, .055f, .22f), iron, false);
            Box("Main rotor blade B", view.mainRotor, Vector3.zero, new Vector3(.22f, .055f, 10.5f), iron, false);
            Box("Main rotor hub", view.mainRotor, Vector3.zero, new Vector3(.45f, .16f, .45f), red, false);
            view.tailRotor = New("Tail Rotor", heli).transform; view.tailRotor.localPosition = new Vector3(.22f, 1.12f, -5.15f);
            Box("Tail rotor blade A", view.tailRotor, Vector3.zero, new Vector3(.05f, 1.7f, .14f), iron, false);
            Box("Tail rotor blade B", view.tailRotor, Vector3.zero, new Vector3(.05f, .14f, 1.7f), iron, false);
            Box("Nose rescue lamp", heli, new Vector3(0, -.3f, 2.08f), new Vector3(.24f, .18f, .10f), ink, false);
        }

        static Mesh FuselageMesh()
        {
            string path = Folder + "/Rescue_Fuselage.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing != null) return existing;
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            float[] zs = { -1.8f, -1.2f, 1.2f, 2.25f }, widths = { .48f, .97f, .94f, .60f }, heights = { .5f, .9f, .86f, .45f };
            Vector3[,] rings = new Vector3[4,8];
            for (int z=0; z<4; z++) for (int j=0; j<8; j++)
            { float a=(j*45+22.5f)*Mathf.Deg2Rad; rings[z,j]=new Vector3(Mathf.Cos(a)*widths[z],Mathf.Sin(a)*heights[z]+.12f,zs[z]); }
            for (int ring=0; ring<3; ring++) for (int j=0;j<8;j++)
            {
                int n=vertices.Count; vertices.Add(rings[ring,j]); vertices.Add(rings[ring,(j+1)%8]); vertices.Add(rings[ring+1,(j+1)%8]); vertices.Add(rings[ring+1,j]);
                triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            for (int cap=0;cap<2;cap++) for (int j=0;j<8;j++)
            {
                int ring=cap==0?0:3,n=vertices.Count; vertices.Add(new Vector3(0,.12f,zs[ring])); vertices.Add(rings[ring,j]); vertices.Add(rings[ring,(j+1)%8]);
                triangles.AddRange(cap==0?new[]{n,n+2,n+1}:new[]{n,n+1,n+2});
            }
            var mesh=new Mesh{name="Faceted rescue helicopter fuselage"}; mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }

        static Vector3 Floor(Vector3 point, Transform tower, Transform puzzle)
        {
            var hits=Physics.RaycastAll(point+Vector3.up*80,Vector3.down,180,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
            foreach(var hit in hits)
                if(!hit.transform.IsChildOf(tower) && !hit.transform.IsChildOf(puzzle) && hit.normal.y>.75f && hit.collider.GetComponentInParent<mvmt>()==null)
                    return new Vector3(point.x,hit.point.y+.025f,point.z);
            return point;
        }
        static GameObject New(string name, Transform parent)
        {var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create radio object");if(parent!=null)go.transform.SetParent(parent,false);return go;}
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collision=true)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Undo.RegisterCreatedObjectUndo(go,"Create radio geometry");go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;if(!collision)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
        static GameObject BoxWorld(string name,Transform parent,Vector3 position,Vector3 size,Material material,bool collision=true)
        {var go=Box(name,parent,Vector3.zero,size,material,collision);go.transform.position=position;return go;}
        static void Beam(string name,Transform parent,Vector3 a,Vector3 b,float thickness,Material material,bool collision,bool world=true)
        {var go=Box(name,parent,(a+b)*.5f,new Vector3(thickness,thickness,Vector3.Distance(a,b)),material,collision);if(world){go.transform.position=(a+b)*.5f;go.transform.rotation=Quaternion.LookRotation(b-a);}else go.transform.localRotation=Quaternion.LookRotation(b-a);}
        static void Ramp(Transform parent,Vector3 from,Vector3 to,float width,Material material)
        {
            float extraLength=.18f;
            if(parent.name.StartsWith("Maintenance stair flight",StringComparison.Ordinal))
            {
                // Reach the landing's height before its leading edge. The overlap eliminates
                // an uphill collision lip for the existing Rigidbody controller (no step offset).
                // The short descent onto each landing stays inside mvmt's .3m ground snap.
                Vector3 horizontal=Vector3.ProjectOnPlane(to-from,Vector3.up).normalized;
                from+=horizontal*.30f;to-=horizontal*.30f;extraLength=.90f;
            }
            Quaternion rotation=Quaternion.LookRotation(to-from);
            var go=BoxWorld("Walkable ramp collider",parent,(from+to)*.5f-rotation*Vector3.up*.09f,
                new Vector3(width,.18f,Vector3.Distance(from,to)+extraLength),material);
            go.transform.rotation=rotation;
        }
        static AudioSource Audio(string name,Transform parent,float volume,bool spatial)
        {var source=New(name,parent).AddComponent<AudioSource>();source.playOnAwake=false;source.volume=volume;source.spatialBlend=spatial?1:0;source.minDistance=10;source.maxDistance=240;source.rolloffMode=AudioRolloffMode.Linear;return source;}
        static Material Material(string name,Color color,bool unlit=false)
        {
            string path=Folder+"/"+name+".mat";var cached=AssetDatabase.LoadAssetAtPath<Material>(path);if(cached!=null)return cached;
            var shader=Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");if(shader==null)shader=Shader.Find(unlit?"Unlit/Color":"Standard");
            var material=new Material(shader){name=name,color=color};if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",0);
            if(!unlit)
            {
                string tp=Folder+"/"+name+" Dither.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                if(texture==null){texture=new Texture2D(16,16,TextureFormat.RGBA32,false){name=name+" Dither",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};var pixels=new Color32[256];var random=new System.Random(4581+name.Length);for(int i=0;i<pixels.Length;i++){byte v=(byte)random.Next(184,255);pixels[i]=new Color32(v,v,v,255);}texture.SetPixels32(pixels);texture.Apply();AssetDatabase.CreateAsset(texture,tp);}
                material.mainTexture=texture;material.mainTextureScale=new Vector2(3,3);
            }
            AssetDatabase.CreateAsset(material,path);return material;
        }
        static void Label(string text,Transform parent,Vector3 position,float unit,Material ink)
        {
            string path=Folder+"/Label_"+string.Concat(text.Select(c=>char.IsLetterOrDigit(c)?c:'_'))+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null)
            {
                var vertices=new List<Vector3>();var triangles=new List<int>();string[] lines=text.Split('\n');
                for(int line=0;line<lines.Length;line++)for(int i=0;i<lines[line].Length;i++)for(int y=0;y<7;y++)for(int x=0;x<5;x++)if(CabinPixelText.GlyphPixel(lines[line][i],x,y))
                {float px=i*6+x-(lines[line].Length*6-1)*.5f,py=(lines.Length*10-3)*.5f-line*10-y;int n=vertices.Count;vertices.Add(new Vector3(px,py-1,0));vertices.Add(new Vector3(px+1,py-1,0));vertices.Add(new Vector3(px+1,py,0));vertices.Add(new Vector3(px,py,0));triangles.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});}
                mesh=new Mesh{name="Radio plate lettering"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            var go=New("Label "+text.Replace('\n',' '),parent);go.transform.localPosition=position;go.transform.localScale=Vector3.one*unit;go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=ink;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        static AudioClip Sound(string name,float duration,int mode)
        {
            string path=Folder+"/"+name+".wav";var cached=AssetDatabase.LoadAssetAtPath<AudioClip>(path);if(cached!=null)return cached;
            const int rate=22050;int count=Mathf.RoundToInt(duration*rate);var random=new System.Random(8181+mode);double filtered=0;
            using(var stream=File.Create(path))using(var writer=new BinaryWriter(stream))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
                for(int i=0;i<count;i++)
                {
                    double t=(double)i/rate,noise=random.NextDouble()*2-1,sample,envelope=Math.Min(1,t/.008)*Math.Min(1,(duration-t)/.025);filtered=filtered*.55+noise*.45;
                    if(mode==0)sample=(noise-filtered)*.35;
                    else if(mode==1)sample=(noise*.45+Math.Sin(t*2*Math.PI*950)*.15)*Math.Exp(-t*55)*envelope;
                    else if(mode==2)sample=Math.Sin(t*2*Math.PI*(t<.3?660:990))*.22*envelope;
                    else if(mode==3)sample=(Math.Sin(t*2*Math.PI*820)*.19+noise*.06)*(Math.Sin(t*2*Math.PI*6)>0?1:.25)*envelope;
                    else {double blade=Math.Pow(Math.Max(0,Math.Sin(t*2*Math.PI*18)),5);sample=(Math.Sin(t*2*Math.PI*54)*.24+Math.Sin(t*2*Math.PI*108)*.12+Math.Sin(t*2*Math.PI*727)*.035)*(.2+.8*blade);}
                    writer.Write((short)(Math.Max(-1,Math.Min(1,sample))*32767));
                }
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=(AudioImporter)AssetImporter.GetAtPath(path);var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        static void EnsureFolder(string path)
        {string[] parts=path.Split('/');string current=parts[0];for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,parts[i]);current=next;}}
    }
}
#endif
