using UnityEngine;

namespace VALanternSymbols
{
    /// <summary>Decorative brazier presentation only. Never registers a lantern or reads input.</summary>
    public sealed class CaveTorchFlicker : MonoBehaviour
    {
        public Light flameLight;
        public Transform flameVisual;
        public float baseIntensity = 4.2f;
        public float frequency = 5.3f;
        public float phase;
        private Vector3 originalScale;
        private void Awake() { if (flameVisual != null) originalScale = flameVisual.localScale; }
        private void Update()
        {
            float t = Time.time * frequency + phase;
            float wave = Mathf.PerlinNoise(t, phase * .17f);
            if (flameLight != null) flameLight.intensity = baseIntensity * (.82f + wave * .32f);
            if (flameVisual != null) flameVisual.localScale = Vector3.Scale(originalScale,
                new Vector3(.97f + wave * .06f, .9f + wave * .22f, .97f + wave * .06f));
        }
        private void OnDisable() { if (flameLight != null) flameLight.intensity = baseIntensity; }
    }
}
