using UnityEngine;

namespace VARoadFootsteps
{
    [DisallowMultipleComponent, RequireComponent(typeof(MeshFilter))]
    public class DirtRoadSurface : MonoBehaviour
    {
        private MeshFilter road;
        private Renderer roadRenderer;
        private Mesh cachedMesh;
        private RoadMeshLookup lookup;
        private bool failed;

        void Awake()
        {
            road = GetComponent<MeshFilter>();
            roadRenderer = GetComponent<Renderer>();
            Prepare();
        }

        private void Prepare()
        {
            Mesh mesh = road != null ? road.sharedMesh : null;
            if (mesh == cachedMesh && (lookup != null || failed)) return;
            cachedMesh = mesh;
            lookup = null;
            failed = true;
            if (mesh == null) return;
            if (!mesh.isReadable)
            {
                Debug.LogWarning("Dirt-road audio needs a readable road mesh. Enable Read/Write on its model import settings.", this);
                return;
            }
            lookup = new RoadMeshLookup(mesh.vertices, mesh.triangles);
            failed = false;
        }

        public bool Contains(Vector3 groundPoint, float heightTolerance)
        {
            if (!isActiveAndEnabled || (roadRenderer != null && !roadRenderer.enabled)) return false;
            Prepare();
            if (lookup == null) return false;
            Vector3 local = transform.InverseTransformPoint(groundPoint);
            if (!lookup.TryGetHeight(local, out float height)) return false;
            Vector3 surface = transform.TransformPoint(new Vector3(local.x, height, local.z));
            return (surface - groundPoint).sqrMagnitude <= heightTolerance * heightTolerance;
        }
    }
}
