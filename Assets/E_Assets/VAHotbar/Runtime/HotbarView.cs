using UnityEngine;
using UnityEngine.UI;

namespace VAHotbar
{
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Hotbar View")]
    public sealed class HotbarView : MonoBehaviour
    {
        public HotbarController controller;
        public Texture2D hotbarTexture;
        [Tooltip("Drag the yellow frame PNG from the chat here. No Sprite conversion is needed.")]
        public Texture2D selectionTexture;
        [Tooltip("The uploaded yellow frame has transparent padding; these UVs show only the frame.")]
        public Rect selectionUV = new Rect(.269f, .168f, .461f, .684f);
        [Range(500f, 1500f)] public float width = 960f;
        public float bottomOffset = 12f;
        public bool showCrosshair = true;
        private GameObject canvasObject;
        private RectTransform bar, selection;
        private RawImage selectionImage;
        private GameObject fallbackFrame;
        private Image[] icons;
        private Text[] missingIconLabels;
        private Text promptText, selectedName;
        private readonly float[] slotCenters = { .251f, .418f, .588f, .753f };

        private void Start() { Build(); Refresh(); }
        private void OnEnable() { if (canvasObject != null) canvasObject.SetActive(true); }
        private void OnDisable() { if (canvasObject != null) canvasObject.SetActive(false); }
        private void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); }

        public void Build()
        {
            if (canvasObject != null) return;
            if (controller == null) controller = GetComponent<HotbarController>();
            canvasObject = new GameObject("VA Hotbar Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            float height = width / 3f;
            bar = Rect("Hotbar", canvasObject.transform, new Vector2(width, height));
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0f);
            bar.pivot = new Vector2(.5f, 0f);
            bar.anchoredPosition = new Vector2(0, bottomOffset);
            var background = bar.gameObject.AddComponent<RawImage>();
            background.texture = hotbarTexture;
            background.raycastTarget = false;
            background.color = hotbarTexture != null ? Color.white : new Color(.08f, .08f, .1f, .95f);
            icons = new Image[4];
            missingIconLabels = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var rect = Rect("Slot " + (i + 1), bar, Vector2.one * width * .112f);
                rect.anchoredPosition = SlotPosition(i);
                icons[i] = rect.gameObject.AddComponent<Image>();
                icons[i].preserveAspect = true;
                icons[i].raycastTarget = false;
                icons[i].enabled = false;
                missingIconLabels[i] = Label("Item name fallback", rect, new Vector2(width * .13f, 70), 17);
                missingIconLabels[i].alignment = TextAnchor.MiddleCenter;
            }
            selection = Rect("Selected slot", bar, Vector2.one * width * .184f);
            selectionImage = selection.gameObject.AddComponent<RawImage>();
            selectionImage.raycastTarget = false;
            fallbackFrame = Rect("Fallback until yellow PNG is assigned", selection, selection.sizeDelta).gameObject;
            for (int edge = 0; edge < 4; edge++)
            {
                var border = Rect("Border", fallbackFrame.transform, edge < 2 ? new Vector2(selection.sizeDelta.x, 4) : new Vector2(4, selection.sizeDelta.y));
                border.anchoredPosition = edge < 2 ? new Vector2(0, (edge == 0 ? -1 : 1) * selection.sizeDelta.y / 2) : new Vector2((edge == 2 ? -1 : 1) * selection.sizeDelta.x / 2, 0);
                var image = border.gameObject.AddComponent<Image>();
                image.color = new Color(1f, .8f, .05f);
                image.raycastTarget = false;
            }
            selectedName = Label("Selected item name", bar, new Vector2(700, 28), 22);
            selectedName.rectTransform.anchoredPosition = new Vector2(0, height * .5f + 4f);
            promptText = Label("Pickup prompt", canvasObject.transform, new Vector2(800, 46), 26);
            promptText.rectTransform.anchoredPosition = new Vector2(0, -76);
            if (showCrosshair)
            {
                var dot = Rect("Aim dot", canvasObject.transform, new Vector2(4, 4)).gameObject.AddComponent<Image>();
                dot.color = new Color(1, 1, 1, .8f);
                dot.raycastTarget = false;
            }
        }

        public void Refresh()
        {
            if (icons == null || controller == null) return;
            for (int i = 0; i < 4; i++)
            {
                var item = controller.Slots.Get(i);
                icons[i].sprite = item != null ? item.icon : null;
                icons[i].enabled = item != null && item.icon != null;
                missingIconLabels[i].text = item != null && item.icon == null ? item.itemName : "";
            }
            selection.anchoredPosition = SlotPosition(controller.SelectedIndex);
            selectionImage.texture = selectionTexture;
            selectionImage.uvRect = selectionUV;
            selectionImage.enabled = selectionTexture != null;
            fallbackFrame.SetActive(selectionTexture == null);
            selectedName.text = controller.SelectedItem != null ? controller.SelectedItem.itemName : "";
        }
        public void SetPrompt(string value) { if (promptText != null) promptText.text = value; }
        private Vector2 SlotPosition(int index) => new Vector2((slotCenters[index] - .5f) * width, width / 3f * .04f);

        private static RectTransform Rect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            return rect;
        }
        private static Text Label(string name, Transform parent, Vector2 size, int fontSize)
        {
            var text = Rect(name, parent, size).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = new Color(.96f, .94f, .88f);
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.supportRichText = false;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .9f);
            shadow.effectDistance = new Vector2(2, -2);
            return text;
        }
    }
}
