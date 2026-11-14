using UnityEngine;
using UnityEngine.UI;

namespace VAHealth
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class HealthHUD : MonoBehaviour
    {
        public PlayerHealth player;
        [Header("Your original artwork and breathing MP3")]
        public Texture2D frameTexture, fillTexture, unconsciousTexture;
        public Material frameMaterial;
        public Material unconsciousButtonMaterial;
        public AudioClip breathingClip;
        [Header("Unconscious screen audio and faint animation")]
        public AudioClip unconsciousClip;
        [Min(0)] public float faintDuration = .65f;
        [Min(0)] public float screenFadeDuration = .45f;
        [Range(0, 1)] public float unconsciousVolume = .45f;
        [Header("Bottom left, above the stamina bar")]
        public Vector2 margin = new Vector2(28, 112);
        [Range(180, 700)] public float barWidth = 360f;
        [Header("Critical health effect")]
        [Range(0, 1)] public float bloodIntensity = .8f;
        [Range(0, 1)] public float breathingVolume = .65f;
        [Range(.25f, 2)] public float pulseFrequency = .8f;
        [SerializeField, HideInInspector] private RectTransform bar, fillRect, deathArt;
        [SerializeField, HideInInspector] private RawImage frame, fill, blood, death;
        [SerializeField, HideInInspector] private Image faint;
        [SerializeField, HideInInspector] private GameObject deathRoot;
        [SerializeField, HideInInspector] private AudioSource breathing;
        [SerializeField, HideInInspector] private AudioSource unconsciousAudio;
        [SerializeField, HideInInspector] private CanvasGroup deathArtworkGroup;
        [SerializeField, HideInInspector] private Image deathBackdrop;
        private Texture2D bloodTexture;
        private float intensity;
        private bool wasUnconscious;
        private float unconsciousStartedAt;
        private static readonly Rect FrameCrop = new Rect(156f/2048f, 249f/682f, 1736f/2048f, 198f/682f);
        private static readonly Rect FillCrop = new Rect(208f/2048f, 264f/682f, 1652f/2048f, 125f/682f);

        private void OnEnable() { wasUnconscious = false; Build(); Refresh(); }
        private void Update() { Refresh(); }
        public void Build()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            if (bar == null)
            {
                bar = Rect("Health bar", transform);
                bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
                frame = Image("Heart and frame", bar); Stretch(frame.rectTransform);
                fill = Image("Red health fill", bar); fillRect = fill.rectTransform;
                fillRect.anchorMin = fillRect.anchorMax = fillRect.pivot = Vector2.zero;
                blood = Image("Blood at screen edges", transform); Stretch(blood.rectTransform);
                faint = Rect("Fainting pulse", transform).gameObject.AddComponent<Image>();
                Stretch(faint.rectTransform); faint.raycastTarget = false;
                deathRoot = Rect("Unconscious screen", transform).gameObject;
                Stretch((RectTransform)deathRoot.transform);
                var backdrop = deathRoot.AddComponent<Image>(); backdrop.color = Color.black;
                deathArt = Rect("Original unconscious artwork", deathRoot.transform);
                death = deathArt.gameObject.AddComponent<RawImage>(); death.raycastTarget = false;
                var fit = deathArt.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 1672f/941f;
                var buttonRect = Rect("Give Up - intentionally no action", deathArt);
                buttonRect.anchorMin = new Vector2(530f/1672f, 71f/941f);
                buttonRect.anchorMax = new Vector2(1142f/1672f, 204f/941f);
                buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;
                var buttonImage = buttonRect.gameObject.AddComponent<Image>(); buttonImage.color = Color.clear;
                var button = buttonRect.gameObject.AddComponent<Button>();
                button.targetGraphic = buttonImage; button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                // No onClick listeners. Give Up deliberately has no effect in this version.
                deathRoot.SetActive(false);
            }
            // Upgrade existing saved HUDs without recreating their artwork or resetting settings.
            if (deathArtworkGroup == null)
            {
                deathArtworkGroup = deathArt.GetComponent<CanvasGroup>();
                if (deathArtworkGroup == null) deathArtworkGroup = deathArt.gameObject.AddComponent<CanvasGroup>();
                deathArtworkGroup.alpha = 0f;
                deathArtworkGroup.interactable = false;
                deathArtworkGroup.blocksRaycasts = false;
            }
            if (deathBackdrop == null) deathBackdrop = deathRoot.GetComponent<Image>();
            var giveUp = deathArt.GetComponentInChildren<Button>(true);
            if (giveUp != null)
            {
                var feedback = giveUp.GetComponent<GiveUpPressFeedback>();
                if (feedback == null) feedback = giveUp.gameObject.AddComponent<GiveUpPressFeedback>();
                feedback.Configure(death, unconsciousButtonMaterial);
            }
            if (breathing == null)
            {
                var audioObject = new GameObject("Low health breathing"); audioObject.transform.SetParent(transform, false);
                breathing = audioObject.AddComponent<AudioSource>();
                breathing.playOnAwake = false; breathing.loop = true; breathing.spatialBlend = 0f;
                breathing.volume = 0f;
            }
            if (unconsciousAudio == null)
            {
                var audioObject = new GameObject("Unconscious screen ambience"); audioObject.transform.SetParent(transform, false);
                unconsciousAudio = audioObject.AddComponent<AudioSource>();
                unconsciousAudio.playOnAwake = false; unconsciousAudio.loop = true;
                unconsciousAudio.spatialBlend = 0f; unconsciousAudio.volume = 0f;
            }
            if (bloodTexture == null)
            {
                bloodTexture = CreateBloodTexture();
                if (blood != null) blood.texture = bloodTexture;
            }
        }
        public void Refresh()
        {
            if (bar == null) return;
            bool playing = Application.isPlaying;
            bool down = playing && player != null && player.IsUnconscious;
            float fraction = playing && player != null ? player.HealthFraction : 1f;
            float width = Mathf.Max(180, barWidth), height = width * 198f/1736f;
            bar.sizeDelta = new Vector2(width, height); bar.anchoredPosition = margin;
            frame.texture = frameTexture; frame.uvRect = FrameCrop; frame.material = frameMaterial;
            fill.texture = fillTexture;
            fillRect.anchoredPosition = new Vector2(width * 374f/1736f, height * 34f/198f);
            fillRect.sizeDelta = new Vector2(width * 1304f/1736f * fraction, height * 88f/198f);
            // Both the width and UV width shrink: the artwork is clipped, never squashed.
            fill.uvRect = new Rect(FillCrop.x, FillCrop.y, FillCrop.width * fraction, FillCrop.height);
            fill.enabled = fraction > 0f;
            bar.gameObject.SetActive(!down);
            death.texture = unconsciousTexture;
            if (unconsciousTexture != null)
                deathArt.GetComponent<AspectRatioFitter>().aspectRatio = (float)unconsciousTexture.width / unconsciousTexture.height;
            RefreshUnconscious(down, playing);
            bool critical = playing && player != null && player.IsCritical;
            intensity = playing ? Mathf.MoveTowards(intensity, critical ? 1f : 0f, Time.unscaledDeltaTime * 2f) : 0f;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * pulseFrequency);
            blood.color = new Color(1, 1, 1, intensity * bloodIntensity * (.72f + .28f * pulse));
            faint.color = new Color(.06f, 0, 0, intensity * (.035f + .1f * pulse));
            blood.enabled = faint.enabled = intensity > .001f;
            if (!playing) return;
            if (breathing.clip != breathingClip) { breathing.Stop(); breathing.clip = breathingClip; }
            float targetVolume = critical ? breathingVolume : 0f;
            breathing.volume = Mathf.MoveTowards(breathing.volume, targetVolume, Time.unscaledDeltaTime * 1.5f);
            if (critical && breathing.clip != null && !breathing.isPlaying) breathing.Play();
            if (!critical && breathing.volume < .001f) { breathing.Stop(); breathing.volume = 0f; }
        }
        private void RefreshUnconscious(bool down, bool playing)
        {
            if (!down)
            {
                wasUnconscious = false;
                deathArtworkGroup.alpha = 0f;
                deathArtworkGroup.interactable = deathArtworkGroup.blocksRaycasts = false;
                if (deathRoot.activeSelf) deathRoot.SetActive(false);
                if (playing && unconsciousAudio.isPlaying) unconsciousAudio.Stop();
                unconsciousAudio.volume = 0f;
                return;
            }
            if (!wasUnconscious)
            {
                unconsciousStartedAt = Time.unscaledTime;
                wasUnconscious = true;
                unconsciousAudio.Stop();
            }
            FaintFrame state = FaintTransition.Evaluate(Time.unscaledTime - unconsciousStartedAt,
                faintDuration, screenFadeDuration);
            deathBackdrop.color = new Color(0f, 0f, 0f, state.BlackAlpha);
            deathBackdrop.raycastTarget = true; // Blocks gameplay clicks throughout the transition.
            deathArtworkGroup.alpha = state.ScreenAlpha;
            deathArtworkGroup.interactable = deathArtworkGroup.blocksRaycasts = state.Complete;
            if (!deathRoot.activeSelf) deathRoot.SetActive(true);
            if (unconsciousAudio.clip != unconsciousClip)
            { unconsciousAudio.Stop(); unconsciousAudio.clip = unconsciousClip; }
            unconsciousAudio.volume = Mathf.Clamp01(unconsciousVolume) * state.ScreenAlpha;
            if (state.ScreenVisible && unconsciousAudio.clip != null && !unconsciousAudio.isPlaying)
                unconsciousAudio.Play();
        }
        private static Texture2D CreateBloodTexture()
        {
            const int w = 320, h = 180;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.name = "PSX blood vignette (procedural)";
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[w*h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = x/(float)(w-1), v = y/(float)(h-1);
                float edge = Mathf.Max(Mathf.Abs(u*2-1), Mathf.Abs(v*2-1));
                float noise = Mathf.PerlinNoise(u*18f+13f, v*12f+6f);
                float fine = Mathf.PerlinNoise(u*63f+4f, v*38f+11f);
                float irregular = Mathf.SmoothStep(.57f, 1f, Mathf.InverseLerp(.57f, 1f, edge));
                // Uneven dark-red stains cling to the edge; the centre remains clear.
                float alpha = Mathf.Clamp01((edge - .57f - noise*.16f) / .27f);
                alpha = alpha * alpha * (.65f + .35f*fine);
                float red = .23f + noise*.18f + irregular*.06f;
                pixels[y*w+x] = new Color(red, .003f+fine*.013f, .008f, alpha);
            }
            texture.SetPixels32(pixels); texture.Apply(false, true); return texture;
        }
        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one*.5f;
            rect.sizeDelta = Vector2.zero; return rect;
        }
        private static RawImage Image(string name, Transform parent)
        {
            var image = Rect(name, parent).gameObject.AddComponent<RawImage>(); image.raycastTarget = false; return image;
        }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private void OnDisable()
        {
            if (breathing != null) breathing.Stop();
            if (unconsciousAudio != null) unconsciousAudio.Stop();
            wasUnconscious = false;
        }
        private void OnDestroy()
        {
            if (bloodTexture == null) return;
            if (Application.isPlaying) Destroy(bloodTexture); else DestroyImmediate(bloodTexture);
        }
    }
}
