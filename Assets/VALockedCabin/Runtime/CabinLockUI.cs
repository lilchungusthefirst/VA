using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VALockedCabin
{
    /// <summary>Local presentation only. The player controller owns input and shared state.</summary>
    [DisallowMultipleComponent]
    public sealed class CabinLockUI : MonoBehaviour
    {
        public event Action<string> Submitted;
        public event Action Closed;
        public bool IsOpen { get; private set; }
        public bool IsLockMode { get; private set; }

        private readonly int[] digits = new int[4];
        private readonly CabinPixelText[] digitLabels = new CabinPixelText[4];
        private readonly RawImage[] digitFrames = new RawImage[4];
        private readonly Image[][] digitBevels = new Image[4][];
        private readonly Button[] editButtons = new Button[12];
        private GameObject canvasObject;
        private GameObject overlay;
        private GameObject lockContents;
        private GameObject clueContents;
        private CabinPixelText titleLabel;
        private CabinPixelText clueLabel;
        private CabinPixelText statusLabel;
        private CabinPixelText promptLabel;
        private CabinPixelText footerLabel;
        private CanvasScaler canvasScaler;
        private Canvas canvas;
        private Texture2D noise;
        private Button confirmButton;
        private int selected;
        private bool busy;
        private bool built;
        private int lastSubmitFrame = -1;
        private int lastCloseFrame = -1;
        private static readonly Color Ink = new Color32(233, 232, 210, 255);
        private static readonly Color Muted = new Color32(174, 181, 197, 255);
        private static readonly Color Accent = new Color32(240, 195, 63, 255);
        private static readonly Color Error = new Color32(231, 135, 113, 255);
        private static readonly Color Surface = new Color32(43, 49, 73, 255);
        private static readonly Color BevelLight = new Color32(143, 150, 172, 255);
        private static readonly Color BevelDark = new Color32(46, 49, 67, 255);

        private void Awake() { EnsureBuilt(); }

        public void EnsureBuilt()
        {
            if (built) return;
            built = true;
            noise = MakeNoise();
            canvasObject = new GameObject("Cabin Puzzle Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            canvas.pixelPerfect = true;
            canvasScaler = canvasObject.GetComponent<CanvasScaler>();
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            RefreshScale();

            RectTransform prompt = Rect("Interaction Prompt", canvasObject.transform, new Vector2(0, 78), new Vector2(540, 28));
            prompt.anchorMin = prompt.anchorMax = new Vector2(.5f, 0);
            promptLabel = Label(prompt, "", 1, Ink, TextAnchor.MiddleCenter);
            promptLabel.wrap = true;

            RectTransform overlayRect = Rect("Modal Overlay", canvasObject.transform, Vector2.zero, Vector2.zero);
            Stretch(overlayRect);
            overlay = overlayRect.gameObject;
            Image shade = overlay.AddComponent<Image>();
            shade.color = new Color32(0, 0, 0, 225);
            shade.raycastTarget = true;
            Border(overlay.transform, "Frame Shadow", new Vector2(3, -3), new Vector2(540, 300), Color.black);
            RectTransform panel = Rect("Lock Frame", overlay.transform, Vector2.zero, new Vector2(540, 300));
            TextureFill(panel, new Color32(17, 23, 41, 255));
            TextureFill(Rect("Header Band", panel, new Vector2(0, 130), new Vector2(532, 32)), new Color32(63, 69, 98, 255)).raycastTarget = false;
            AddBevel(panel, new Vector2(540, 300), BevelLight, BevelDark, true);
            Border(panel, "Header Rule", new Vector2(0, 111), new Vector2(532, 3), Accent);
            Border(panel, "Header Rule Shadow", new Vector2(0, 108), new Vector2(532, 2), new Color32(95, 67, 20, 255));
            Border(panel, "Footer Rule", new Vector2(0, -125), new Vector2(516, 2), new Color32(105, 111, 134, 255));
            titleLabel = Label(Rect("Title", panel, new Vector2(-16, 130), new Vector2(476, 27)), "CABIN // FIELD LOCK", 3, Ink, TextAnchor.MiddleLeft);

            Button closeButton = MakeButton("Close Button", panel, new Vector2(246, 130), new Vector2(28, 28), "X", RequestClose);
            closeButton.GetComponentInChildren<CabinPixelText>().pixelSize = 3;
            footerLabel = Label(Rect("Footer", panel, new Vector2(0, -137), new Vector2(516, 13)), "", 1, Muted, TextAnchor.MiddleCenter);

            lockContents = Rect("Lock Contents", panel, Vector2.zero, new Vector2(520, 260)).gameObject;
            Label(Rect("Instruction", lockContents.transform, new Vector2(0, 91), new Vector2(500, 20)), "ENTER FOUR-DIGIT COMBINATION", 2, Muted, TextAnchor.MiddleCenter);
            RectTransform wheels = Rect("Digit Wheels", lockContents.transform, new Vector2(0, 25), new Vector2(360, 100));
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                RectTransform wheel = Rect("Digit " + (i + 1), wheels, new Vector2(-135 + 90 * i, 0), new Vector2(70, 100));
                editButtons[i * 3] = MakeButton("Increase", wheel, new Vector2(0, 36), new Vector2(70, 24), "+", () => { Select(index); Change(1); });
                editButtons[i * 3 + 1] = MakeButton("Value", wheel, Vector2.zero, new Vector2(70, 48), "0", () => Select(index));
                // The selected field gets its own gold bevel and textured olive interior.
                digitFrames[i] = editButtons[i * 3 + 1].GetComponent<RawImage>();
                digitBevels[i] = editButtons[i * 3 + 1].GetComponentsInChildren<Image>();
                digitLabels[i] = editButtons[i * 3 + 1].GetComponentInChildren<CabinPixelText>();
                digitLabels[i].pixelSize = 5;
                editButtons[i * 3 + 2] = MakeButton("Decrease", wheel, new Vector2(0, -36), new Vector2(70, 24), "-", () => { Select(index); Change(-1); });
            }
            Label(Rect("Keyboard Hint", lockContents.transform, new Vector2(0, -40), new Vector2(510, 16)), "0-9 TYPE / LEFT-RIGHT SELECT / UP-DOWN CHANGE", 1, Muted, TextAnchor.MiddleCenter);
            statusLabel = Label(Rect("Status", lockContents.transform, new Vector2(0, -63), new Vector2(510, 22)), "", 2, Accent, TextAnchor.MiddleCenter);
            confirmButton = MakeButton("Confirm Button", lockContents.transform, new Vector2(0, -98), new Vector2(260, 32), "CONFIRM  [ ENTER ]", Submit);

            clueContents = Rect("Clue Contents", panel, new Vector2(0, -15), new Vector2(480, 212)).gameObject;
            clueLabel = Label(Rect("Clue Body", clueContents.transform, Vector2.zero, new Vector2(460, 198)), "", 2, Ink, TextAnchor.MiddleCenter);
            clueLabel.wrap = true;
            clueLabel.lineSpacing = 3;
            SetPrompt("");
            Close();
        }

        private void LateUpdate() { RefreshScale(); }

        private void RefreshScale()
        {
            if (canvasScaler == null || canvas == null) return;
            // Whole physical pixels on normal game windows. Tiny editor views fit safely.
            float fit = Mathf.Min(Screen.width / 560f, Screen.height / 320f);
            float scale = fit >= 1 ? Mathf.Floor(fit) : Mathf.Max(.25f, fit);
            canvasScaler.scaleFactor = scale;
            canvas.scaleFactor = scale;
        }

        public void ShowLock(string title = "CABIN // FIELD LOCK")
        {
            EnsureBuilt();
            titleLabel.text = title;
            IsLockMode = true;
            selected = 0;
            for (int i = 0; i < digits.Length; i++) digits[i] = 0;
            SetBusy(false);
            SetStatus("THE LATCH IS LOCKED.");
            footerLabel.text = "ESC/TAB CLOSE | THE MOUNTAIN DOES NOT PAUSE";
            Show();
        }

        public void ShowClue(string title, string body)
        {
            EnsureBuilt();
            titleLabel.text = title;
            clueLabel.text = body;
            IsLockMode = false;
            busy = false;
            footerLabel.text = "REMEMBER THE DIGITS    |    ESC / TAB CLOSE";
            Show();
        }

        /// <summary>Keep the actual world/book visible while the player inspects it.</summary>
        public void ShowWorldInspection(string hint)
        {
            EnsureBuilt();
            IsOpen = true;
            IsLockMode = false;
            busy = false;
            overlay.SetActive(false);
            SetPrompt(hint);
            ClearSelection();
        }

        private void Show()
        {
            IsOpen = true;
            overlay.SetActive(true);
            lockContents.SetActive(IsLockMode);
            clueContents.SetActive(!IsLockMode);
            ClearSelection();
            RefreshDigits();
        }

        /// <summary>Silent programmatic close; does not raise Closed.</summary>
        public void Close()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            IsLockMode = false;
            busy = false;
            if (overlay != null) overlay.SetActive(false);
            if (wasOpen) ClearSelection();
        }

        public void SetStatus(string text, bool error = false)
        {
            EnsureBuilt();
            statusLabel.text = text ?? "";
            statusLabel.color = error ? Error : Accent;
        }

        public void SetBusy(bool value)
        {
            EnsureBuilt();
            busy = value;
            foreach (Button button in editButtons) button.interactable = !value;
            confirmButton.interactable = !value;
            RefreshDigits();
        }

        public void SetPrompt(string text)
        {
            EnsureBuilt();
            promptLabel.text = text ?? "";
            promptLabel.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>Call once per frame from the owning LOCAL player's interaction driver.</summary>
        public void TickKeyboard()
        {
            if (!IsOpen) return;
            // All keyboard commands are routed here. EventSystem handles pointer clicks only.
            ClearSelection();
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame) { RequestClose(); return; }
            if (!IsLockMode || busy) return;
            if (keyboard.leftArrowKey.wasPressedThisFrame) Select((selected + 3) % 4);
            if (keyboard.rightArrowKey.wasPressedThisFrame) Select((selected + 1) % 4);
            if (keyboard.upArrowKey.wasPressedThisFrame) Change(1);
            if (keyboard.downArrowKey.wasPressedThisFrame) Change(-1);
            if (keyboard.digit0Key.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame) TypeDigit(0);
            else if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) TypeDigit(1);
            else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) TypeDigit(2);
            else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) TypeDigit(3);
            else if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) TypeDigit(4);
            else if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame) TypeDigit(5);
            else if (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame) TypeDigit(6);
            else if (keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame) TypeDigit(7);
            else if (keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame) TypeDigit(8);
            else if (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame) TypeDigit(9);
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) Submit();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab)) { RequestClose(); return; }
            if (!IsLockMode || busy) return;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Select((selected + 3) % 4);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Select((selected + 1) % 4);
            if (Input.GetKeyDown(KeyCode.UpArrow)) Change(1);
            if (Input.GetKeyDown(KeyCode.DownArrow)) Change(-1);
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)) TypeDigit(0);
            else if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) TypeDigit(1);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) TypeDigit(2);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) TypeDigit(3);
            else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) TypeDigit(4);
            else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) TypeDigit(5);
            else if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) TypeDigit(6);
            else if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) TypeDigit(7);
            else if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) TypeDigit(8);
            else if (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)) TypeDigit(9);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Submit();
#endif
        }

        private void Select(int index)
        {
            if (!IsOpen || !IsLockMode || busy) return;
            selected = Mathf.Clamp(index, 0, 3);
            RefreshDigits();
        }

        private void Change(int amount)
        {
            if (!IsOpen || !IsLockMode || busy) return;
            digits[selected] = (digits[selected] + amount + 10) % 10;
            SetStatus("READY TO CHECK COMBINATION");
            RefreshDigits();
        }

        private void TypeDigit(int value)
        {
            digits[selected] = value;
            selected = (selected + 1) % 4;
            SetStatus("READY TO CHECK COMBINATION");
            RefreshDigits();
        }

        private void RefreshDigits()
        {
            for (int i = 0; i < 4; i++)
            {
                if (digitLabels[i] == null) continue;
                digitLabels[i].text = digits[i].ToString();
                bool highlighted = i == selected && !busy;
                digitLabels[i].color = highlighted ? Accent : Ink;
                digitFrames[i].color = highlighted ? new Color32(122, 108, 44, 255) : Surface;
                if (digitBevels[i] == null) continue;
                foreach (Image bevel in digitBevels[i])
                {
                    bool light = bevel.name.Contains("Light");
                    bevel.color = highlighted ? (light ? Accent : new Color32(130, 99, 34, 255)) : (light ? BevelLight : BevelDark);
                }
            }
        }

        private void Submit()
        {
            if (!IsOpen || !IsLockMode || busy || lastSubmitFrame == Time.frameCount) return;
            lastSubmitFrame = Time.frameCount;
            Submitted?.Invoke(new string(new[] { (char)('0' + digits[0]), (char)('0' + digits[1]), (char)('0' + digits[2]), (char)('0' + digits[3]) }));
        }

        private void RequestClose()
        {
            if (!IsOpen || lastCloseFrame == Time.frameCount) return;
            lastCloseFrame = Time.frameCount;
            Closed?.Invoke();
        }

        private Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string text, Action action)
        {
            Border(parent, name + " Shadow", position + new Vector2(2, -3), size, Color.black);
            RectTransform rect = Rect(name, parent, position, size);
            RawImage image = TextureFill(rect, Surface);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(255, 247, 209, 255);
            colors.pressedColor = new Color32(164, 162, 145, 255);
            colors.disabledColor = new Color32(105, 111, 113, 255);
            colors.fadeDuration = 0;
            button.colors = colors;
            AddBevel(rect, size, BevelLight, BevelDark, false);
            RectTransform label = Rect("Label", rect, new Vector2(0, 1), size - new Vector2(8, 6));
            Label(label, text, 2, Ink, TextAnchor.MiddleCenter);
            button.onClick.AddListener(() => { ClearSelection(); action(); });
            return button;
        }

        private CabinPixelText Label(RectTransform rect, string text, int size, Color color, TextAnchor alignment)
        {
            CabinPixelText label = rect.gameObject.AddComponent<CabinPixelText>();
            label.text = text;
            label.pixelSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.shadow = true;
            return label;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Fill(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private RawImage TextureFill(RectTransform rect, Color color)
        {
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.texture = noise;
            image.color = color;
            image.uvRect = new UnityEngine.Rect(0, 0, rect.sizeDelta.x / 64f, rect.sizeDelta.y / 64f);
            return image;
        }

        private static Texture2D MakeNoise()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.name = "Cabin Navy Pixel Mottle";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                // Two-pixel blocks and coarse patches. No UnityEngine.Random state changes.
                uint hash = (uint)((x / 2 + 13) * 374761393) ^ (uint)((y / 2 + 37) * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                int value = 169 + (int)((hash >> 24) % 7) * 12 + ((x / 8 + y / 8) % 2) * 3;
                byte v = (byte)Mathf.Clamp(value, 0, 255);
                pixels[y * 64 + x] = new Color32(v, v, v, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void AddBevel(Transform parent, Vector2 size, Color light, Color dark, bool steppedCorners)
        {
            float w = size.x, h = size.y;
            Border(parent, "Bevel Light Top", new Vector2(0, h / 2 - 1), new Vector2(w - 4, 2), light);
            Border(parent, "Bevel Light Left", new Vector2(-w / 2 + 1, 0), new Vector2(2, h - 4), light);
            Border(parent, "Bevel Dark Bottom", new Vector2(0, -h / 2 + 1), new Vector2(w - 4, 2), dark);
            Border(parent, "Bevel Dark Right", new Vector2(w / 2 - 1, 0), new Vector2(2, h - 4), dark);
            Border(parent, "Bevel Light Inner Top", new Vector2(0, h / 2 - 3), new Vector2(w - 8, 1), light * .65f);
            Border(parent, "Bevel Light Inner Left", new Vector2(-w / 2 + 3, 0), new Vector2(1, h - 8), light * .65f);
            if (!steppedCorners) return;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                Border(parent, "Corner Cut", new Vector2(x * (w / 2 - 1), y * (h / 2 - 1)), new Vector2(2, 2), Color.black);
                Border(parent, "Corner Step", new Vector2(x * (w / 2 - 3), y * (h / 2 - 3)), new Vector2(2, 2), light);
            }
        }

        private static void Border(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            Fill(Rect(name, parent, position, size), color).raycastTarget = false;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnDisable() { Close(); SetPrompt(""); }
        private void OnDestroy()
        {
            if (canvasObject != null) Destroy(canvasObject);
            if (noise != null) Destroy(noise);
        }
    }
}
