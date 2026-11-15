using UnityEngine;

namespace VALanternSymbols
{
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class LanternRevealTarget : MonoBehaviour
    {
        [Tooltip("Only rune and ordinal renderers. Never put the backing wall here.")]
        public Renderer[] glyphRenderers;
        public Transform samplePoint;
        public Vector3 localNormal = Vector3.back;
        public bool requireFrontFace = true;
        public bool IsRevealed { get; private set; }
        private void Awake() { SetVisible(false); }
        private void LateUpdate() { Evaluate(); }
        public bool Evaluate()
        {
            var sample = samplePoint != null ? samplePoint : transform;
            bool visible = isActiveAndEnabled && LanternBeam.IsLit(sample.position,
                sample.TransformDirection(localNormal), requireFrontFace, gameObject.layer);
            SetVisible(visible);
            return visible;
        }
        private void SetVisible(bool value)
        {
            IsRevealed = value;
            if (glyphRenderers != null)
                foreach (var renderer in glyphRenderers) if (renderer != null) renderer.enabled = value;
        }
        private void OnDisable() { SetVisible(false); }
    }
}
