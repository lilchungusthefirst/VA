using System.Collections.Generic;
using UnityEngine;

namespace VALanternSymbols
{
    /// <summary>A local or replicated light source. This never reads input or solves the puzzle.</summary>
    [DisallowMultipleComponent]
    public sealed class LanternBeam : MonoBehaviour
    {
        public Light spot;
        public Transform ownerRoot;
        [Tooltip("Include every opaque world collider and other players. Own player is ignored by hierarchy.")]
        public LayerMask occlusionMask = ~0;
        private static readonly HashSet<LanternBeam> Sources = new HashSet<LanternBeam>();
        public bool Emitting => isActiveAndEnabled && spot != null && spot.isActiveAndEnabled &&
            spot.type == LightType.Spot && spot.intensity > 0 && Time.timeScale > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Sources.Clear(); }
        private void OnEnable() { Sources.Add(this); }
        private void OnDisable() { Sources.Remove(this); if (spot != null) spot.enabled = false; }
        public void SetEmission(bool value) { if (spot != null) spot.enabled = value && isActiveAndEnabled; }

        public static bool IsLit(Vector3 point, Vector3 outwardNormal, bool frontFace, int targetLayer)
        {
            foreach (var beam in Sources)
                if (beam != null && beam.Illuminates(point, outwardNormal, frontFace, targetLayer)) return true;
            return false;
        }

        public bool Illuminates(Vector3 point, Vector3 outwardNormal, bool frontFace = true, int targetLayer = 0)
        {
            if (!Emitting || (spot.cullingMask & (1 << targetLayer)) == 0) return false;
            Vector3 origin = spot.transform.position;
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance < .02f || distance > spot.range) return false;
            Vector3 direction = offset / distance;
            if (Vector3.Dot(spot.transform.forward, direction) < Mathf.Cos(spot.spotAngle * .5f * Mathf.Deg2Rad)) return false;
            if (frontFace && Vector3.Dot(outwardNormal.normalized, -direction) <= 0) return false;
            // Raycasts miss a collider containing their origin. Reject an embedded lamp first.
            foreach (var overlap in Physics.OverlapSphere(origin, .015f, occlusionMask, QueryTriggerInteraction.Ignore))
                if (!IsOwner(overlap.transform)) return false;
            // Stop just before the rune's surface. The rune has no collider; its backing wall does.
            foreach (var hit in Physics.RaycastAll(origin, direction, distance - .01f, occlusionMask, QueryTriggerInteraction.Ignore))
                if (!IsOwner(hit.transform)) return false;
            return true;
        }
        private bool IsOwner(Transform candidate) => ownerRoot != null && candidate.IsChildOf(ownerRoot);
    }
}
