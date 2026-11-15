#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VARoadFootsteps.Editor
{
    public class RoadFootstepsSetup : EditorWindow
    {
        [SerializeField] private mvmt player;
        [SerializeField] private AudioClip walking;
        [SerializeField] private AudioClip running;
        [SerializeField] private GameObject roadObject;

        [MenuItem("Tools/VA/Footsteps/Setup Window")]
        public static void Open() { GetWindow<RoadFootstepsSetup>("VA Footsteps").Show(); }

        void OnEnable()
        {
            if (Selection.activeGameObject != null) player = Selection.activeGameObject.GetComponentInParent<mvmt>();
            mvmt[] players = UnityEngine.Object.FindObjectsByType<mvmt>(FindObjectsInactive.Exclude);
            if (player == null && players.Length == 1) player = players[0];
            RoadFootsteps existing = player != null ? player.GetComponent<RoadFootsteps>() : null;
            if (existing != null) { walking = existing.walkingOnDirt; running = existing.runningOnGravel; }
            FindAudio();
        }

        private void FindAudio()
        {
            string[] paths = AssetDatabase.FindAssets("t:AudioClip").Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string[] walks = paths.Where(path =>
            {
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                return name.Contains("footstep") && !name.Contains("running");
            }).ToArray();
            string[] runs = paths.Where(path =>
            {
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                return name.Contains("running") && name.Contains("gravel");
            }).ToArray();
            // Ambiguous matches stay unassigned so the user can select the intended recording.
            if (walking == null && walks.Length == 1) walking = AssetDatabase.LoadAssetAtPath<AudioClip>(walks[0]);
            if (running == null && runs.Length == 1) running = AssetDatabase.LoadAssetAtPath<AudioClip>(runs[0]);
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("Dirt-road walking and running sounds", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Import your two audio files, assign them below, then add the footsteps. Your generated Soil Paths are detected automatically.", MessageType.Info);
            player = (mvmt)EditorGUILayout.ObjectField("Player (mvmt)", player, typeof(mvmt), true);
            walking = (AudioClip)EditorGUILayout.ObjectField("Walking - footsteps file", walking, typeof(AudioClip), false);
            running = (AudioClip)EditorGUILayout.ObjectField("Running - gravel file", running, typeof(AudioClip), false);
            roadObject = (GameObject)EditorGUILayout.ObjectField("Other road (optional)", roadObject, typeof(GameObject), true);
            EditorGUILayout.HelpBox("Leave Other road empty for your generated map. For a custom road, select only its dirt-road mesh or parent, not the whole map.", MessageType.None);
            if (GUILayout.Button("Find imported audio again")) FindAudio();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || player == null || walking == null || running == null))
            {
                if (GUILayout.Button("Add / update road footsteps", GUILayout.Height(34f)))
                {
                    try { Setup(); }
                    catch (Exception error) { Debug.LogException(error); EditorUtility.DisplayDialog("Footsteps setup", error.Message, "OK"); }
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Walk: footsteps. Sprint with Shift: running on gravel.");
            EditorGUILayout.LabelField("Stops off-road, while still, jumping, climbing or unconscious.");
        }

        private void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            if (player == null || !player.gameObject.scene.IsValid()) throw new InvalidOperationException("Choose your player from the scene Hierarchy.");
            MeshFilter[] roads;
            if (roadObject != null)
            {
                if (roadObject.scene != player.gameObject.scene) throw new InvalidOperationException("Choose a road in the player's scene.");
                roads = roadObject.GetComponentsInChildren<MeshFilter>(true);
            }
            else
                roads = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
                    .Where(mesh => mesh.gameObject.scene == player.gameObject.scene &&
                        (mesh.name == "Soil Paths - drawn route" ||
                        (mesh.sharedMesh != null && mesh.sharedMesh.name == "Terrain Conforming Soil Paths"))).ToArray();
            if (roads.Length == 0) throw new InvalidOperationException("No dirt-road mesh found. Drag the Soil Paths object from Hierarchy into Other road, then try again.");
            if (roads.Any(road => road.sharedMesh == null || !road.sharedMesh.isReadable))
                throw new InvalidOperationException("A road has no readable mesh. Enable Read/Write in that road model's import settings. The generated Soil Paths mesh is already readable.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set up dirt-road footsteps");
            DirtRoadSurface[] surfaces = new DirtRoadSurface[roads.Length];
            for (int i = 0; i < roads.Length; i++)
            {
                DirtRoadSurface surface = roads[i].GetComponent<DirtRoadSurface>();
                if (surface == null) surface = Undo.AddComponent<DirtRoadSurface>(roads[i].gameObject);
                surfaces[i] = surface;
            }
            RoadFootsteps footsteps = player.GetComponent<RoadFootsteps>();
            if (footsteps == null) footsteps = Undo.AddComponent<RoadFootsteps>(player.gameObject);
            Undo.RecordObject(footsteps, "Assign road sounds");
            footsteps.movement = player;
            footsteps.walkingOnDirt = walking;
            footsteps.runningOnGravel = running;
            footsteps.dirtRoads = surfaces;
            footsteps.enabled = true;
            EditorUtility.SetDirty(footsteps);
            if (PrefabUtility.IsPartOfPrefabInstance(footsteps)) PrefabUtility.RecordPrefabInstancePropertyModifications(footsteps);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = player.gameObject;
            EditorUtility.DisplayDialog("Road footsteps ready", "Both sounds are assigned to " + roads.Length + " dirt-road mesh(es). Save the scene with Ctrl+S, then test walking and sprinting on the road.", "OK");
        }
    }
}
#endif
