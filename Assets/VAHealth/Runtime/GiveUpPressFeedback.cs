using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VAHealth
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class GiveUpPressFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISubmitHandler, ICancelHandler
    {
        [SerializeField] private RawImage artwork;
        [SerializeField] private Material effectMaterial;
        [Min(.01f)] public float pressSeconds = .06f;
        [Min(.01f)] public float releaseSeconds = .12f;
        private Button button;
        private Material instance;
        private bool hovering, holding;
        private int pointerId;
        private float press, hover, minimumPressUntil;
        private static readonly int PressId = Shader.PropertyToID("_Press");
        private static readonly int HoverId = Shader.PropertyToID("_Hover");

        public void Configure(RawImage image, Material material)
        {
            if (artwork != image || effectMaterial != material) ReleaseMaterial();
            artwork = image; effectMaterial = material;
            if (Application.isPlaying && isActiveAndEnabled) EnsureMaterial();
        }
        private void OnEnable()
        {
            button = GetComponent<Button>(); ResetPress();
            if (Application.isPlaying) EnsureMaterial();
        }
        private bool CanPress => button != null && button.isActiveAndEnabled && button.IsInteractable();
        private void EnsureMaterial()
        {
            if (instance != null || artwork == null || effectMaterial == null) return;
            instance = new Material(effectMaterial) { name = "Give Up feedback (local)", hideFlags = HideFlags.HideAndDontSave };
            instance.SetFloat(PressId, 0f); instance.SetFloat(HoverId, 0f);
            artwork.material = instance;
        }
        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!CanPress) ResetPress();
            bool pushed = CanPress && ((holding && hovering) || Time.unscaledTime < minimumPressUntil);
            float duration = pushed ? pressSeconds : releaseSeconds;
            press = Mathf.MoveTowards(press, pushed ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(.01f, duration));
            hover = Mathf.MoveTowards(hover, CanPress && hovering ? 1f : 0f, Time.unscaledDeltaTime * 12f);
            if (instance != null)
            {
                instance.SetFloat(PressId, press); instance.SetFloat(HoverId, hover);
            }
        }
        public void OnPointerEnter(PointerEventData e) { hovering = true; }
        public void OnPointerExit(PointerEventData e) { hovering = false; minimumPressUntil = 0f; }
        public void OnPointerDown(PointerEventData e)
        {
            if (!CanPress || e.button != PointerEventData.InputButton.Left || holding) return;
            pointerId = e.pointerId; holding = hovering = true;
            minimumPressUntil = Time.unscaledTime + .09f; // A very quick tap still has visible feedback.
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && holding && e.pointerId == pointerId) holding = false;
        }
        public void OnSubmit(BaseEventData e)
        { if (CanPress) minimumPressUntil = Time.unscaledTime + .09f; }
        public void OnCancel(BaseEventData e) { ResetPress(); }
        private void OnApplicationFocus(bool focus) { if (!focus) ResetPress(); }
        private void ResetPress()
        {
            hovering = holding = false; press = hover = minimumPressUntil = 0f;
            if (instance != null) { instance.SetFloat(PressId, 0f); instance.SetFloat(HoverId, 0f); }
        }
        private void OnDisable() { ResetPress(); ReleaseMaterial(); }
        private void OnDestroy() { ReleaseMaterial(); }
        private void ReleaseMaterial()
        {
            if (instance == null) return;
            if (artwork != null && artwork.material == instance) artwork.material = effectMaterial;
            if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance);
            instance = null;
        }
    }
}
