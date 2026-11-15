using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace VAArcticWorld30
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ArcticForest : MonoBehaviour
    {
        [Serializable] public sealed class Part { public Mesh mesh; public Material material; }
        [Serializable] public sealed class Model
        {
            public string name; public float height, radius, colliderRadius, colliderHeight, colliderCenterX, colliderCenterZ;
            public Part[] parts;
        }
        public TextAsset placements;
        public Model[] models;
        [Tooltip("Keeps the forest's instanced shader variant referenced by the scene and prewarms it at runtime.")]
        public ShaderVariantCollection shaderVariants;
        [Header("Tree size")]
        [Tooltip("Changes pine and bare-tree size around their grounded bases. Placement, bushes, rocks and map size stay unchanged.")]
        [Range(1, 4)] public float treeSizeMultiplier = 1f;
        [Serializable] public sealed class Clearing
        {
            [Tooltip("Moves the clearing with its authored structure. A missing or inactive anchor has no effect.")]
            public Transform anchor;
            public Vector3 center = new Vector3(0, 1.4f, 4.1f);
            public Vector3 size = new Vector3(8.2f, 6f, 11.8f);
        }
        [Header("Local structure clearings")]
        [Tooltip("Small anchored boxes exclude intersecting forest visuals AND their runtime colliders. Source placements stay unchanged.")]
        public Clearing[] clearings = Array.Empty<Clearing>();
        [Header("Visibility")]
        [Range(10, 1800)] public float treeDistance = 1200;
        [Range(1, 400)] public float bushDistance = 180;
        [Range(1, 600)] public float rockDistance = 250;
        [Header("Collision near players")]
        [Tooltip("Optional player roots, especially for a server without cameras. Otherwise active game cameras are used.")]
        public Transform[] collisionTargets = Array.Empty<Transform>();
        [Tooltip("Collision activation radius in world metres, independent of the map's scale.")]
        [Range(15, 150)] public float collisionDistance = 65;
        [Range(64, 2048)] public int maximumActiveColliders = 512;
        [SerializeField] int instanceCount;
        public int InstanceCount => instanceCount;
        const int CellSize = 250, Grid = 120;
        struct Instance { public byte model; public Vector3 position; public float yaw, scale; }
        sealed class Batch { public int model; public Matrix4x4[] matrices; public Bounds bounds; }
        sealed class Cell { public int[] indices; public Batch[] batches; }
        sealed class ColliderSlot { public GameObject obj; public CapsuleCollider capsule; public BoxCollider box; }
        Instance[] instances;
        readonly Dictionary<int, Cell> cells = new Dictionary<int, Cell>();
        readonly Plane[] planes = new Plane[6];
        readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[4];
        readonly Dictionary<int, ColliderSlot> activeColliders = new Dictionary<int, ColliderSlot>();
        readonly Stack<ColliderSlot> freeColliders = new Stack<ColliderSlot>();
        readonly HashSet<int> wanted = new HashSet<int>();
        readonly List<int> remove = new List<int>();
        readonly List<Vector3> targets = new List<Vector3>();
        readonly List<int> candidates = new List<int>();
        Camera[] cameras = new Camera[8];
        Transform colliderRoot;
        Matrix4x4 lastRootMatrix;
        float nextCollisionUpdate, maximumCollisionLocalRadius, lastTreeSizeMultiplier;
        bool ready, warnedCapacity;
        struct ClearingVolume { public Matrix4x4 worldToLocal; public Vector3 center, halfSize; public float radiusScale; }
        readonly List<ClearingVolume> clearingVolumes = new List<ClearingVolume>();
        int lastClearingsStamp;
        bool clearingRefreshRequested;

        void OnEnable()
        {
            Camera.onPreCull += RenderBuiltIn;
            RenderPipelineManager.beginCameraRendering += RenderSRP;
            if (placements != null && models != null && models.Length == 4) Initialize();
        }
        void OnDisable()
        {
            Camera.onPreCull -= RenderBuiltIn;
            RenderPipelineManager.beginCameraRendering -= RenderSRP;
            ClearCollision(); cells.Clear(); instances = null; ready = false;
        }
        void OnValidate()
        {
            treeSizeMultiplier = SafeTreeSize();
            treeDistance = Mathf.Clamp(treeDistance, 10, 1800);
            collisionDistance = Mathf.Clamp(collisionDistance, 15, 150);
            maximumActiveColliders = Mathf.Clamp(maximumActiveColliders, 64, 2048);
            nextCollisionUpdate = 0;
            clearingRefreshRequested = true;
        }
        public void Initialize()
        {
            ready = false; cells.Clear(); ClearCollision(); maximumCollisionLocalRadius = 0;
            if (placements == null || models == null || models.Length != 4) return;
            try
            {
                byte[] data = placements.bytes;
                using (var stream = new MemoryStream(data, false)) using (var reader = new BinaryReader(stream))
                {
                    if (System.Text.Encoding.ASCII.GetString(reader.ReadBytes(8)) != "VAFRST01") throw new InvalidDataException("Invalid forest placement header.");
                    int count = reader.ReadInt32();
                    if (count < 0 || count > 2000000 || data.LongLength != 12L + count * 21L) throw new InvalidDataException("Incomplete forest placement data.");
                    instances = new Instance[count];
                    for (int i = 0; i < count; i++)
                    {
                        var v = new Instance { model = reader.ReadByte(), position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), yaw = reader.ReadSingle(), scale = reader.ReadSingle() };
                        if (v.model >= models.Length || !Finite(v.position.x) || !Finite(v.position.y) || !Finite(v.position.z) || !Finite(v.yaw) || !Finite(v.scale) || v.scale <= 0 || v.scale > 10 || Mathf.Abs(v.position.x) > 15000 || Mathf.Abs(v.position.z) > 15000) throw new InvalidDataException("Invalid forest placement.");
                        instances[i] = v;
                    }
                    instanceCount = count;
                }
                BuildCells();
                for (int i = 0; i < blocks.Length; i++) blocks[i] = new MaterialPropertyBlock();
                if (Application.isPlaying && SystemInfo.supportsInstancing && shaderVariants != null && !shaderVariants.isWarmedUp)
                    shaderVariants.WarmUp();
                ready = true; nextCollisionUpdate = 0;
            }
            catch (Exception e) { Debug.LogError("Forest could not load: " + e.Message, this); instances = null; }
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static int Coordinate(float value) => Mathf.Clamp(Mathf.FloorToInt((value + 15000) / CellSize), 0, Grid - 1);
        static int Key(Vector3 p) => Coordinate(p.x) + Grid * Coordinate(p.z);
        float DistanceFor(int index) => index < 2 ? treeDistance : index == 2 ? bushDistance : rockDistance;
        float SafeTreeSize() => Finite(treeSizeMultiplier) ? Mathf.Clamp(treeSizeMultiplier, 1f, 4f) : 1f;
        float InstanceScale(Instance value) => value.scale * (value.model < 2 ? treeSizeMultiplier : 1f);
        Vector3 InstancePosition(Instance value)
        {
            // The canonical tree bases sit 0.12 local metres below ground.
            // Retain that proportional grounding when enlarging only the model.
            return value.position - (value.model < 2 ? Vector3.up * (.12f * (treeSizeMultiplier - 1f)) : Vector3.zero);
        }
        public void RefreshTreeSizes()
        {
            treeSizeMultiplier = SafeTreeSize();
            if (!ready || instances == null) return;
            ClearCollision(); cells.Clear(); BuildCells(); nextCollisionUpdate = 0;
        }
        /// <summary>Rebuilds the shared visual/collision membership after adding a structure clearing.</summary>
        public void RefreshClearings()
        {
            if (!ready || instances == null) { clearingRefreshRequested = true; return; }
            ClearCollision(); cells.Clear(); BuildCells(); nextCollisionUpdate = 0;
        }
        int ClearingsStamp()
        {
            unchecked
            {
                int stamp = 17;
                if (clearings == null) return stamp;
                foreach (var box in clearings)
                {
                    if (box == null || box.anchor == null) { stamp = stamp * 31; continue; }
                    stamp = stamp * 31 + box.anchor.GetHashCode();
                    stamp = stamp * 31 + box.anchor.localToWorldMatrix.GetHashCode();
                    stamp = stamp * 31 + box.center.GetHashCode();
                    stamp = stamp * 31 + box.size.GetHashCode();
                    stamp = stamp * 31 + (box.anchor.gameObject.activeInHierarchy ? 1 : 0);
                }
                return stamp;
            }
        }
        void CacheClearingVolumes()
        {
            clearingVolumes.Clear();
            if (clearings == null) return;
            foreach (var box in clearings)
            {
                if (box == null || box.anchor == null || !box.anchor.gameObject.activeInHierarchy) continue;
                var scale = box.anchor.lossyScale;
                float minimum = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                if (minimum < .0001f || !Finite(minimum) || !Finite(box.size.sqrMagnitude) || !Finite(box.center.sqrMagnitude)) continue;
                clearingVolumes.Add(new ClearingVolume { worldToLocal = box.anchor.worldToLocalMatrix, center = box.center,
                    halfSize = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z)) * .5f,
                    radiusScale = 1f / minimum });
            }
        }
        bool ExcludedByClearing(Instance instance, Matrix4x4 root, float rootScale)
        {
            if (clearingVolumes.Count == 0) return false;
            var model = models[instance.model]; float size = InstanceScale(instance);
            Vector3 baseWorld = root.MultiplyPoint3x4(InstancePosition(instance));
            // Horizontal crown radius catches overhanging needles even when the trunk is outside.
            float radius = model.radius * size * rootScale;
            Vector3 topWorld = root.MultiplyPoint3x4(InstancePosition(instance) + Vector3.up * (model.height * size));
            foreach (var box in clearingVolumes)
            {
                Vector3 bottom = box.worldToLocal.MultiplyPoint3x4(baseWorld) - box.center;
                Vector3 top = box.worldToLocal.MultiplyPoint3x4(topWorld) - box.center;
                float padding = radius * box.radiusScale;
                if (Mathf.Min(bottom.y, top.y) > box.halfSize.y + padding || Mathf.Max(bottom.y, top.y) < -box.halfSize.y - padding) continue;
                float dx = Mathf.Max(Mathf.Abs(bottom.x) - box.halfSize.x, 0);
                float dz = Mathf.Max(Mathf.Abs(bottom.z) - box.halfSize.z, 0);
                if (dx * dx + dz * dz <= padding * padding) return true;
            }
            return false;
        }
        void BuildCells()
        {
            treeSizeMultiplier = SafeTreeSize(); maximumCollisionLocalRadius = 0;
            CacheClearingVolumes();
            Matrix4x4 root = transform.localToWorldMatrix;
            Vector3 rootSize = transform.lossyScale;
            float clearingRootScale = Mathf.Max(Mathf.Abs(rootSize.x), Mathf.Abs(rootSize.y), Mathf.Abs(rootSize.z));
            var indices = new Dictionary<int, List<int>>();
            for (int i = 0; i < instances.Length; i++)
            {
                if (ExcludedByClearing(instances[i], root, clearingRootScale)) continue;
                int key = Key(instances[i].position);
                if (!indices.TryGetValue(key, out var list)) indices.Add(key, list = new List<int>());
                list.Add(i);
                Instance value = instances[i];
                if (value.model != 2) maximumCollisionLocalRadius = Mathf.Max(maximumCollisionLocalRadius, models[value.model].radius * InstanceScale(value));
            }
            foreach (var item in indices)
            {
                var batches = new List<Batch>();
                for (int model = 0; model < models.Length; model++)
                {
                    var matrices = new List<Matrix4x4>(); Bounds bounds = default; bool first = true;
                    foreach (int id in item.Value)
                    {
                        Instance v = instances[id]; if (v.model != model) continue;
                        float size = InstanceScale(v); Vector3 position = InstancePosition(v);
                        matrices.Add(root * Matrix4x4.TRS(position, Quaternion.Euler(0, v.yaw, 0), Vector3.one * size));
                        Vector3 worldCentre = transform.TransformPoint(position + Vector3.up * (models[model].height * size * .5f));
                        float rootScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z));
                        float radius = Mathf.Max(models[model].radius, models[model].height * .5f) * size * rootScale;
                        Bounds shape = new Bounds(worldCentre, Vector3.one * radius * 2f);
                        if (first) { bounds = shape; first = false; } else bounds.Encapsulate(shape);
                        if (matrices.Count == 1023) { batches.Add(new Batch { model = model, matrices = matrices.ToArray(), bounds = bounds }); matrices.Clear(); first = true; }
                    }
                    if (matrices.Count > 0) batches.Add(new Batch { model = model, matrices = matrices.ToArray(), bounds = bounds });
                }
                cells[item.Key] = new Cell { indices = item.Value.ToArray(), batches = batches.ToArray() };
            }
            lastRootMatrix = root;
            lastTreeSizeMultiplier = treeSizeMultiplier;
            lastClearingsStamp = ClearingsStamp(); clearingRefreshRequested = false;
        }
        void RenderBuiltIn(Camera camera) { if (GraphicsSettings.currentRenderPipeline == null) Draw(camera); }
        void RenderSRP(ScriptableRenderContext context, Camera camera) { Draw(camera); }
        void Draw(Camera camera)
        {
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || camera == null || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            if (!ready) { if (placements == null) return; Initialize(); if (!ready) return; }
            if (!SystemInfo.supportsInstancing) return;
            if (lastTreeSizeMultiplier != treeSizeMultiplier) RefreshTreeSizes();
            if (clearingRefreshRequested || lastClearingsStamp != ClearingsStamp()) RefreshClearings();
            if (lastRootMatrix != transform.localToWorldMatrix) { cells.Clear(); BuildCells(); }
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            Vector3 local = transform.InverseTransformPoint(camera.transform.position);
            float minRootScale = Mathf.Max(.001f, Mathf.Min(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
            float far = Mathf.Max(treeDistance, Mathf.Max(bushDistance, rockDistance)) / minRootScale + 50;
            int x0 = Coordinate(local.x - far), x1 = Coordinate(local.x + far), z0 = Coordinate(local.z - far), z1 = Coordinate(local.z + far);
            for (int k = 0; k < 4; k++) { blocks[k].SetFloat("_DrawDistance", DistanceFor(k)); blocks[k].SetFloat("_FadeWidth", DistanceFor(k) * (k < 2 ? 1f / 12f : k == 2 ? 1f / 6f : .12f)); }
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
            {
                if (!cells.TryGetValue(x + Grid * z, out Cell cell)) continue;
                foreach (Batch batch in cell.batches)
                {
                    float distance = DistanceFor(batch.model);
                    if (batch.bounds.SqrDistance(camera.transform.position) > distance * distance || !GeometryUtility.TestPlanesAABB(planes, batch.bounds)) continue;
                    foreach (Part part in models[batch.model].parts)
                        Graphics.DrawMeshInstanced(part.mesh, 0, part.material, batch.matrices, batch.matrices.Length, blocks[batch.model], ShadowCastingMode.Off, false, gameObject.layer, camera, LightProbeUsage.Off);
                }
            }
        }
        void FixedUpdate()
        {
            if (!Application.isPlaying || !ready) return;
            if (lastTreeSizeMultiplier != treeSizeMultiplier) RefreshTreeSizes();
            if (clearingRefreshRequested || lastClearingsStamp != ClearingsStamp()) RefreshClearings();
            if (Time.time < nextCollisionUpdate) return;
            nextCollisionUpdate = Time.time + .2f; targets.Clear();
            if (collisionTargets != null) foreach (Transform target in collisionTargets) if (target != null && target.gameObject.activeInHierarchy) targets.Add(transform.InverseTransformPoint(target.position));
            if (targets.Count == 0)
            {
                int count = Camera.allCamerasCount;
                if (cameras.Length < count) cameras = new Camera[count];
                count = Camera.GetAllCameras(cameras);
                for (int i = 0; i < count; i++) if (cameras[i] != null && cameras[i].cameraType == CameraType.Game && cameras[i].isActiveAndEnabled) targets.Add(transform.InverseTransformPoint(cameras[i].transform.position));
            }
            wanted.Clear(); candidates.Clear();
            Vector3 rootScale = transform.lossyScale;
            float minimumScale = Mathf.Max(.001f, Mathf.Min(Mathf.Abs(rootScale.x), Mathf.Abs(rootScale.z)));
            float maximumScale = Mathf.Max(Mathf.Abs(rootScale.x), Mathf.Abs(rootScale.y), Mathf.Abs(rootScale.z));
            // Cells and placements are local metres; activation and ranking use physical world metres.
            float radius = (collisionDistance + maximumCollisionLocalRadius * maximumScale) / minimumScale;
            foreach (Vector3 target in targets)
            {
                for (int z = Coordinate(target.z - radius); z <= Coordinate(target.z + radius); z++) for (int x = Coordinate(target.x - radius); x <= Coordinate(target.x + radius); x++)
                {
                    if (!cells.TryGetValue(x + Grid * z, out Cell cell)) continue;
                    foreach (int id in cell.indices)
                    {
                        Instance v = instances[id]; if (v.model == 2) continue;
                        Vector3 delta = transform.TransformVector(InstancePosition(v) - target);
                        float reach = collisionDistance + models[v.model].radius * InstanceScale(v) * maximumScale;
                        if (delta.x * delta.x + delta.z * delta.z <= reach * reach && wanted.Add(id)) candidates.Add(id);
                    }
                }
            }
            // Nearest candidates take precedence if a user raises density beyond the pool cap.
            if (candidates.Count > maximumActiveColliders)
            {
                candidates.Sort((a, b) => NearestDistance(a).CompareTo(NearestDistance(b)));
                wanted.Clear(); for (int i = 0; i < maximumActiveColliders; i++) wanted.Add(candidates[i]);
                if (!warnedCapacity) { warnedCapacity = true; Debug.LogWarning("Forest collision pool reached its limit. Raise Maximum Active Colliders if you use very dense trees or many players.", this); }
            }
            remove.Clear(); foreach (var pair in activeColliders) if (!wanted.Contains(pair.Key)) remove.Add(pair.Key);
            foreach (int id in remove) { ColliderSlot slot = activeColliders[id]; slot.obj.SetActive(false); freeColliders.Push(slot); activeColliders.Remove(id); }
            foreach (int id in wanted)
            {
                if (activeColliders.ContainsKey(id)) continue;
                ColliderSlot slot = freeColliders.Count > 0 ? freeColliders.Pop() : CreateCollider();
                Instance v = instances[id]; Model model = models[v.model];
                slot.obj.transform.localPosition = InstancePosition(v); slot.obj.transform.localRotation = Quaternion.Euler(0, v.yaw, 0); slot.obj.transform.localScale = Vector3.one * InstanceScale(v);
                bool rock = v.model == 3;
                slot.capsule.enabled = !rock; slot.box.enabled = rock;
                slot.capsule.radius = Mathf.Max(.05f, model.colliderRadius); slot.capsule.height = Mathf.Max(slot.capsule.radius * 2, model.colliderHeight); slot.capsule.center = new Vector3(model.colliderCenterX, slot.capsule.height * .5f, model.colliderCenterZ);
                slot.box.size = new Vector3(model.colliderRadius * 2, model.colliderHeight, model.colliderRadius * 2); slot.box.center = new Vector3(model.colliderCenterX, model.colliderHeight * .5f, model.colliderCenterZ);
                slot.obj.SetActive(true); activeColliders.Add(id, slot);
            }
        }
        float NearestDistance(int id)
        { float d = float.MaxValue; foreach (Vector3 target in targets) { Vector3 p = transform.TransformVector(InstancePosition(instances[id]) - target); p.y = 0; d = Mathf.Min(d, p.sqrMagnitude); } return d; }
        ColliderSlot CreateCollider()
        {
            if (colliderRoot == null) { var root = new GameObject("Nearby forest collision (runtime)"); root.hideFlags = HideFlags.DontSave; root.transform.SetParent(transform, false); colliderRoot = root.transform; }
            var obj = new GameObject("Tree or rock collision"); obj.hideFlags = HideFlags.DontSave; obj.layer = gameObject.layer; obj.transform.SetParent(colliderRoot, false);
            return new ColliderSlot { obj = obj, capsule = obj.AddComponent<CapsuleCollider>(), box = obj.AddComponent<BoxCollider>() };
        }
        void ClearCollision()
        {
            activeColliders.Clear(); freeColliders.Clear(); wanted.Clear();
            if (colliderRoot != null) { colliderRoot.gameObject.SetActive(false); if (Application.isPlaying) Destroy(colliderRoot.gameObject); else DestroyImmediate(colliderRoot.gameObject); colliderRoot = null; }
        }
    }
}
