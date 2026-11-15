using UnityEngine;
using UnityEngine.UI;

namespace VALockedCabin
{
    /// <summary>Compact non-interactive local checklist. Owns only its generated Canvas.</summary>
    [DisallowMultipleComponent, AddComponentMenu("VA/Locked Cabin/Quest HUD")]
    public sealed class CabinQuestHUD : MonoBehaviour
    {
        public CabinQuestProgress quests;
        private CabinQuestProgress observedQuests;
        private GameObject canvasObject;
        private Canvas canvas;
        private CanvasScaler scaler;
        private CabinPixelText booksLabel;
        private CabinPixelText doorLabel;
        private Texture2D noise;
        private static readonly Color Ink = new Color32(220, 224, 214, 255);
        private static readonly Color Gold = new Color32(240, 195, 63, 255);
        private static readonly Color Done = new Color32(168, 192, 154, 255);

        private void Awake() { EnsureBuilt(); }
        private void OnEnable()
        {
            EnsureBuilt();
            ObserveQuests();
            Refresh();
        }

        private void EnsureBuilt()
        {
            if (canvasObject != null) return;
            canvasObject = new GameObject("Cabin Quest Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90; // Below inventory and lock overlays; no raycaster needed.
            canvas.pixelPerfect = true;
            scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var group = canvasObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            RectTransform panel = Rect("Objectives", canvasObject.transform, new Vector2(12, -12), new Vector2(184, 64));
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            var background = panel.gameObject.AddComponent<RawImage>();
            noise = MakeNoise();
            background.texture = noise;
            background.uvRect = new UnityEngine.Rect(0, 0, 184f / 32f, 2);
            background.color = new Color32(29, 37, 60, 242);
            background.raycastTarget = false;
            Stripe("Top Bevel", panel, new Vector2(0, 31), new Vector2(180, 2), new Color32(131, 143, 166, 255));
            Stripe("Left Bevel", panel, new Vector2(-91, 0), new Vector2(2, 60), new Color32(96, 109, 135, 255));
            Stripe("Bottom Bevel", panel, new Vector2(0, -31), new Vector2(180, 2), new Color32(8, 13, 24, 255));
            Stripe("Right Bevel", panel, new Vector2(91, 0), new Vector2(2, 60), new Color32(8, 13, 24, 255));
            Label("Heading", panel, new Vector2(0, 19), new Vector2(162, 10), "CABIN OBJECTIVES", Gold);
            Stripe("Gold Rule", panel, new Vector2(0, 9), new Vector2(162, 1), new Color32(154, 126, 49, 255));
            booksLabel = Label("Book Objective", panel, new Vector2(0, -2), new Vector2(162, 11), "", Ink);
            doorLabel = Label("Door Objective", panel, new Vector2(0, -19), new Vector2(162, 11), "", Ink);
            RefreshScale();
        }

        private void LateUpdate()
        {
            if (observedQuests != quests) { ObserveQuests(); Refresh(); }
            RefreshScale();
        }

        private void ObserveQuests()
        {
            StopObserving();
            observedQuests = quests;
            if (observedQuests != null) observedQuests.Changed += Refresh;
        }

        private void StopObserving()
        {
            if (observedQuests != null) observedQuests.Changed -= Refresh;
            observedQuests = null;
        }

        private void Refresh()
        {
            if (canvasObject == null) return;
            bool visible = isActiveAndEnabled && quests != null;
            canvasObject.SetActive(visible);
            if (!visible) return;
            bool booksDone = quests.AllBooksRead;
            booksLabel.text = booksDone ? "[X] READ FOUR BOOKS" : "[ ] READ BOOKS: " + quests.BooksRemaining + " LEFT";
            booksLabel.color = booksDone ? Done : Ink;
            bool doorDone = quests.CabinUnlocked;
            doorLabel.text = doorDone ? "[X] UNLOCK CABIN" : "[ ] UNLOCK CABIN";
            doorLabel.color = doorDone ? Done : Ink;
        }

        private void RefreshScale()
        {
            if (canvas == null || scaler == null) return;
            // Keep a compact 368 x 128 panel at 1280 x 720 or larger.
            float fit = Mathf.Min(Screen.width / 640f, Screen.height / 360f);
            float size = fit >= 1 ? Mathf.Clamp(Mathf.Floor(fit), 1, 2) : Mathf.Max(.25f, fit);
            scaler.scaleFactor = size;
            canvas.scaleFactor = size;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static CabinPixelText Label(string name, Transform parent, Vector2 position, Vector2 size, string value, Color ink)
        {
            var label = Rect(name, parent, position, size).gameObject.AddComponent<CabinPixelText>();
            label.text = value;
            label.pixelSize = 1;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = ink;
            label.raycastTarget = false;
            return label;
        }

        private static void Stripe(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static Texture2D MakeNoise()
        {
            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            texture.name = "Cabin Quest Pixel Mottle";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                uint hash = (uint)((x / 2 + 17) * 374761393) ^ (uint)((y / 2 + 29) * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                byte v = (byte)(174 + ((hash >> 24) % 7) * 11);
                pixels[y * 32 + x] = new Color32(v, v, v, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDisable()
        {
            StopObserving();
            if (canvasObject != null) canvasObject.SetActive(false);
        }
        private void OnDestroy()
        {
            StopObserving();
            if (canvasObject != null) Destroy(canvasObject);
            if (noise != null) Destroy(noise);
        }
    }
}
