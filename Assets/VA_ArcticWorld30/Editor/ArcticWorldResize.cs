using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VAArcticWorld30.Editor
{
    public static partial class ArcticWorldSetup
    {
        const float SourceWorldWidth = 30000f;
        const float TargetWorldWidth = 3000f;
        const float TargetWorldScale = TargetWorldWidth / SourceWorldWidth;

        struct ActorPose
        {
            public Transform transform;
            public Vector3 position, localScale;
        }

        // Compatibility entry point for callers of the preceding resize package.
        public static void ResizeCurrentWorldToTenKm() { ResizeCurrentWorldToThreeKm(); }

        [MenuItem(Menu + "Resize Current World To 3 km", false, 0)]
        public static void ResizeCurrentWorldToThreeKm()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("Stop Play mode before resizing the map."); return; }
            ArcticWorldRoot world = null;
            if (Selection.activeGameObject != null && !EditorUtility.IsPersistent(Selection.activeGameObject))
                world = Selection.activeGameObject.GetComponentInParent<ArcticWorldRoot>();
            if (world == null || world.terrainVariant != HillsVariant) world = FindHillsWorld();
            if (world == null)
            { Debug.LogError("Select or enable your rolling-hills map first. Its current forest and paths will be retained."); return; }
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Resize Arctic world to 3 km");
            try
            {
                ResizeWorldToThreeKm(world, PackageFolder());
                Selection.activeGameObject = world.gameObject;
                Debug.Log("Map resized to 3,000 x 3,000 metres. Terrain, forest, paths and lakes keep the same layout at one-tenth source scale. Existing tree-size multipliers, player sizes and current player positions were preserved. Select each player and use Move Selected Player To Start, then save the scene. Running Resize again keeps the same 3 km size.", world);
            }
            catch (Exception e) { Debug.LogError("The map could not be resized: " + e.Message, world); }
            finally { Undo.CollapseUndoOperations(undoGroup); }
        }

        // The raw meshes and placements remain in their original source coordinates.
        // Set the physical size from those coordinates, never by repeatedly dividing.
        static void ResizeWorldToThreeKm(ArcticWorldRoot world, string package)
        {
            float previousScale = UniformWorldScale(world.transform);
            Vector3 start = ScaledStart(package, TargetWorldScale);
            if (world.GetComponent<Rigidbody>() != null || world.GetComponent<CharacterController>() != null)
                throw new InvalidOperationException("The map root has a player physics component. Keep the player on a separate GameObject before resizing.");
            float ratio = TargetWorldScale / previousScale;
            bool changeScale = Mathf.Abs(previousScale - TargetWorldScale) > 0.000001f;
            List<ActorPose> actors = changeScale ? CaptureNestedActors(world.transform) : new List<ActorPose>();
            Undo.RecordObject(world.transform, "Resize Arctic world to 3 km");
            Undo.RecordObject(world, "Update Arctic map size");
            Undo.RecordObject(world.gameObject, "Rename 3 km map");
            foreach (ActorPose actor in actors) Undo.RecordObject(actor.transform, "Preserve player size and position");
            if (changeScale)
            {
                world.transform.localScale *= ratio;
                foreach (ActorPose actor in actors)
                {
                    actor.transform.localScale = actor.localScale / ratio;
                    actor.transform.position = actor.position;
                    RecordResizeObject(actor.transform);
                }
            }
            world.widthMetres = TargetWorldWidth;
            world.gameObject.name = "VA_Arctic_World_3km_Hills";
            world.notes = "3000 x 3000 metres. Original terrain, lakes, paths and all forest instances are retained at one-tenth source scale. Existing tree-size multipliers are preserved. Hills keep the same slopes. Player start clearance remains 2.1 world metres. Source meshes keep their original local coordinates for compatible upgrades.";
            SetWorldStart(world, start);
            foreach (ArcticForest forest in world.GetComponentsInChildren<ArcticForest>(true))
            {
                Undo.RecordObject(forest, "Adjust forest for 3 km world");
                if (changeScale)
                {
                    forest.treeDistance *= ratio;
                    forest.bushDistance *= ratio;
                    forest.rockDistance *= ratio;
                }
                forest.maximumActiveColliders = Mathf.Max(forest.maximumActiveColliders, 2048);
                // Physical activation radius remains large enough for walking,
                // while preserving roughly the previous local collider workload.
                forest.collisionDistance = 20f;
                RecordResizeObject(forest);
            }
            RecordResizeObject(world.transform);
            RecordResizeObject(world.gameObject);
            RecordResizeObject(world);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        }

        static void SetNewForestDistances(ArcticForest forest, ArcticWorldRoot world)
        {
            float scale = UniformWorldScale(world.transform);
            forest.treeDistance = 1200f * scale;
            forest.bushDistance = 180f * scale;
            forest.rockDistance = 250f * scale;
            forest.maximumActiveColliders = 2048;
            forest.collisionDistance = 20f;
            // Keep the preceding package's tree-size setting on the smaller map.
            // Existing forests retain their chosen multiplier when resizing again.
            forest.treeSizeMultiplier = Mathf.Approximately(scale, TargetWorldScale) ? 3f : 1f;
        }

        static float UniformWorldScale(Transform root)
        {
            for (Transform t = root; t != null; t = t.parent)
            {
                Vector3 s = t.localScale;
                float tolerance = Mathf.Max(0.000001f, Mathf.Abs(s.x) * 0.0001f);
                if (!FinitePositive(s.x) || !FinitePositive(s.y) || !FinitePositive(s.z) ||
                    Mathf.Abs(s.x - s.y) > tolerance || Mathf.Abs(s.x - s.z) > tolerance)
                    throw new InvalidOperationException("The map and its parents need positive, uniform X/Y/Z scales. Correct the non-uniform scale on '" + t.name + "' before resizing.");
            }
            float value = root.lossyScale.x;
            if (!FinitePositive(value)) throw new InvalidOperationException("The map has an invalid world scale.");
            return value;
        }
        static bool FinitePositive(float value) => value > 0f && !float.IsInfinity(value) && !float.IsNaN(value);

        static Vector3 ScaledStart(string package, float worldScale)
        {
            WorldInfo info = JsonUtility.FromJson<WorldInfo>(File.ReadAllText(package + "/Data/world_info.json"));
            if (info == null || info.terrain_variant != HillsVariant || info.player_start == null ||
                info.player_start.position == null || info.player_start.position.Length != 3)
                throw new InvalidDataException("The rolling-hills world metadata has no valid player start.");
            SpawnInfo spawn = info.player_start;
            foreach (float p in spawn.position)
                if (float.IsNaN(p) || float.IsInfinity(p)) throw new InvalidDataException("The player start contains invalid coordinates.");
            float clearance = spawn.position[1] - spawn.surface_height;
            if (!FinitePositive(clearance) || clearance > 10f || !FinitePositive(worldScale))
                throw new InvalidDataException("The player start ground height or clearance is invalid. Copy the complete updated Data folder.");
            // Keep feet/body clearance in world metres while X/Z follow the map.
            return new Vector3(spawn.position[0], spawn.surface_height + clearance / worldScale, spawn.position[2]);
        }

        static void UpdateStartForWorldScale(ArcticWorldRoot world, string package)
        { SetWorldStart(world, ScaledStart(package, UniformWorldScale(world.transform))); }

        static void SetWorldStart(ArcticWorldRoot world, Vector3 start)
        {
            Undo.RecordObject(world, "Update scaled player start");
            world.playerStart = start;
            Transform marker = world.transform.Find("Player Start - position marker");
            if (marker != null)
            {
                Undo.RecordObject(marker, "Update scaled start marker");
                marker.localPosition = start;
                RecordResizeObject(marker);
            }
            RecordResizeObject(world);
        }

        static List<ActorPose> CaptureNestedActors(Transform world)
        {
            var candidates = new HashSet<Transform>();
            foreach (Rigidbody body in world.GetComponentsInChildren<Rigidbody>(true)) candidates.Add(body.transform);
            foreach (CharacterController controller in world.GetComponentsInChildren<CharacterController>(true)) candidates.Add(controller.transform);
            var result = new List<ActorPose>();
            foreach (Transform candidate in candidates)
            {
                if (candidate == world) continue;
                bool nestedActor = false;
                for (Transform parent = candidate.parent; parent != null && parent != world; parent = parent.parent)
                    if (candidates.Contains(parent)) { nestedActor = true; break; }
                if (!nestedActor) result.Add(new ActorPose { transform = candidate, position = candidate.position, localScale = candidate.localScale });
            }
            return result;
        }

        static void RecordResizeObject(UnityEngine.Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}
