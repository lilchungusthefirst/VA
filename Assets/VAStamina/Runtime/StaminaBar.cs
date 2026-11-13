using UnityEngine;
using UnityEngine.UI;

namespace VAStamina
{
    [ExecuteAlways]
    public class StaminaBar : MonoBehaviour
    {
        public mvmt player;
        [Header("your two PNG images")]
        public Texture2D frameTexture;
        public Texture2D fillTexture;
        [Header("bottom left position")]
        public Vector2 margin = new Vector2(28f, 38f);
        public Vector2 barSize = new Vector2(360f, 60f);
        [Header("crop empty padding - normalized texture coordinates")]
        public Rect frameCrop = new Rect(0.03125f, 0.2463f, 0.927f, 0.4634f);
        public Rect fillCrop = new Rect(0.041f, 0.36f, 0.915f, 0.223f);
        [Header("green area inside frame")]
        public Rect fillArea = new Rect(0.22f, 0.23f, 0.735f, 0.44f);
        public bool showRecoveryHint = true;
        [SerializeField, HideInInspector] private RectTransform bar;
        [SerializeField, HideInInspector] private RawImage frame;
        [SerializeField, HideInInspector] private RawImage fill;
        [SerializeField, HideInInspector] private Text recoveryHint;

        void OnEnable()
        {
            if (bar == null) Build();
            Refresh();
        }

        void Update()
        {
            Refresh();
        }

        public void Build()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            if (bar != null) return;
            bar = new GameObject("Stamina bar", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(transform, false);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.zero;
            bar.pivot = Vector2.zero;
            frame = MakeImage("Frame", bar);
            fill = MakeImage("Green fill", bar);
            recoveryHint = new GameObject("Recovery hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            recoveryHint.transform.SetParent(bar, false);
            recoveryHint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            recoveryHint.fontSize = 12;
            recoveryHint.alignment = TextAnchor.MiddleLeft;
            recoveryHint.color = new Color(0.95f, 0.85f, 0.66f);
            recoveryHint.raycastTarget = false;
            RectTransform label = recoveryHint.rectTransform;
            label.anchorMin = Vector2.zero;
            label.anchorMax = new Vector2(1f, 0f);
            label.pivot = new Vector2(0f, 1f);
            label.anchoredPosition = new Vector2(4f, -2f);
            label.sizeDelta = new Vector2(-4f, 18f);
        }

        private RawImage MakeImage(string objectName, RectTransform parent)
        {
            RawImage result = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            result.transform.SetParent(parent, false);
            result.raycastTarget = false;
            result.rectTransform.anchorMin = Vector2.zero;
            result.rectTransform.anchorMax = Vector2.one;
            result.rectTransform.offsetMin = Vector2.zero;
            result.rectTransform.offsetMax = Vector2.zero;
            return result;
        }

        public void Refresh()
        {
            if (bar == null || frame == null || fill == null) return;
            bar.anchoredPosition = margin;
            bar.sizeDelta = new Vector2(Mathf.Max(80f, barSize.x), Mathf.Max(16f, barSize.y));
            float percent = Application.isPlaying && player != null ? player.StaminaPercent : 1f;
            frame.texture = frameTexture;
            frame.uvRect = frameCrop;
            frame.enabled = frameTexture != null;
            fill.texture = fillTexture;
            fill.uvRect = new Rect(fillCrop.x, fillCrop.y, fillCrop.width * percent, fillCrop.height);
            fill.rectTransform.anchorMin = fillArea.position;
            fill.rectTransform.anchorMax = new Vector2(fillArea.x + fillArea.width * percent, fillArea.yMax);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            fill.enabled = fillTexture != null && percent > 0f;
            recoveryHint.text = Application.isPlaying && showRecoveryHint && player != null && player.IsExhausted
                ? "REST TO RECOVER - RELEASE MOVEMENT KEYS" : "";
        }
    }
}
