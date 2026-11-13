using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VAHotbar;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace VAInventoryDragDrop
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Backpack Drag and Drop")]
    public sealed class BackpackDragDrop : MonoBehaviour
    {
        public HotbarController hotbar;
        public Texture2D backpackTexture;
        [Tooltip("Movement, camera look and hand interaction components suspended while open.")]
        public Behaviour[] controlsToDisable = new Behaviour[0];
        public Rigidbody playerBody;
        [Range(500, 1400)] public float backpackWidth = 1120;
        [Range(400, 900)] public float inventoryHotbarWidth = 640;
        [Tooltip("Optional starter items. Leave empty to collect items with F.")]
        public item_behaviour[] startingBackpackItems = new item_behaviour[0];
        public InventoryStore<item_behaviour> Store { get; private set; }
        public bool IsOpen { get; private set; }
        public int DragSource { get; private set; } = -1;
        private int dragRevision;
        private GameObject canvasObject, ownedEvents, overlay;
        private RectTransform canvasRect, backpackRect, barRect, dragRect, selectionRect;
        private Image dragIcon;
        private Text dragName, detail;
        private readonly List<InventorySlotUI> slots = new List<InventorySlotUI>();
        private readonly Dictionary<Behaviour, bool> savedControls = new Dictionary<Behaviour, bool>();
        private CursorLockMode oldCursorLock;
        private bool oldCursorVisible, oldHotbarInput, oldHotbarViewEnabled, suspended;
        private Coroutine resume;
        private Vector2 lastSize;
        private readonly float[] hotbarCenters = { .251f, .418f, .588f, .753f };
        private readonly float[] columnLeft = { 555, 674, 792, 910, 1027 };
        private readonly float[] rowTop = { 320, 439, 558, 677 };

        private void Start()
        {
            if (hotbar == null || backpackTexture == null)
            {
                Debug.LogError("VA Inventory: run Tools > VA > Inventory > Add Backpack to Scene.", this);
                enabled = false; return;
            }
            Store = new InventoryStore<item_behaviour>(hotbar.Slots);
            Store.Changed += Refresh;
            ConnectPickupOverflow();
            BuildUI();
            foreach (var item in startingBackpackItems)
                if (item != null && !Store.TryAddToBackpack(item)) Debug.LogWarning("Starting backpack is full; item skipped: " + item.itemName, this);
            Refresh();
        }
        private void OnEnable() { if (Store != null) ConnectPickupOverflow(); }
        private void ConnectPickupOverflow()
        {
            hotbar.overflowReceiver = TryAddToBackpack;
            hotbar.overflowHasSpace = HasBackpackSpace;
        }
        public bool TryAddToBackpack(item_behaviour item) => isActiveAndEnabled && Store != null && item != null && Store.TryAddToBackpack(item);
        private bool HasBackpackSpace() => isActiveAndEnabled && Store != null && !Store.BackpackFull;
        private void Update()
        {
            if (Store == null) return;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            bool tab = keyboard != null && keyboard.tabKey.wasPressedThisFrame;
            bool esc = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool tab = Input.GetKeyDown(KeyCode.Tab), esc = Input.GetKeyDown(KeyCode.Escape);
#else
            bool tab = false, esc = false;
#endif
            if (IsOpen && (tab || esc)) SetOpen(false);
            else if (tab && Time.timeScale > 0f && hotbar.isActiveAndEnabled && hotbar.inputEnabled &&
                (hotbar.gameplayController == null || hotbar.gameplayController.isActiveAndEnabled)) SetOpen(true);
        }
        private void LateUpdate()
        {
            if (!IsOpen) return;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (canvasRect.rect.size != lastSize) Layout();
        }
        public void SetOpen(bool open)
        {
            if (Store == null || overlay == null || open == IsOpen) return;
            if (resume != null) { StopCoroutine(resume); resume = null; }
            CancelDrag();
            if (open)
            {
                if (!suspended)
                {
                    oldCursorLock = Cursor.lockState; oldCursorVisible = Cursor.visible;
                    oldHotbarInput = hotbar.inputEnabled;
                    oldHotbarViewEnabled = hotbar.view != null && hotbar.view.enabled;
                    savedControls.Clear();
                    foreach (var control in controlsToDisable)
                    {
                        if (control == null || control == this || control == hotbar || control == hotbar.view || savedControls.ContainsKey(control)) continue;
                        savedControls.Add(control, control.enabled); control.enabled = false;
                    }
                    // Stop horizontal drift while allowing falling/world simulation to continue.
                    if (playerBody != null && !playerBody.isKinematic)
                    {
#if UNITY_6000_0_OR_NEWER
                        var velocity = playerBody.linearVelocity;
                        playerBody.linearVelocity = new Vector3(0, velocity.y, 0);
#else
                        var velocity = playerBody.velocity;
                        playerBody.velocity = new Vector3(0, velocity.y, 0);
#endif
                    }
                    suspended = true;
                }
                hotbar.inputEnabled = false;
                if (hotbar.view != null) hotbar.view.enabled = false;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            IsOpen = open; overlay.SetActive(open);
            if (open)
            {
                Canvas.ForceUpdateCanvases(); Layout(); Refresh();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
            else
            {
                if (hotbar.view != null) hotbar.view.enabled = oldHotbarViewEnabled;
                Cursor.lockState = oldCursorLock; Cursor.visible = oldCursorVisible;
                resume = StartCoroutine(ResumeAfterRelease());
            }
        }
        private IEnumerator ResumeAfterRelease()
        {
            // Closing while dragging must not turn the UI click into a climbing click.
            yield return null;
            while (MouseHeld()) yield return null;
            RestoreControls(); resume = null;
        }
        private static bool MouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0) || Input.GetMouseButton(1);
#else
            return false;
#endif
        }
        private void RestoreControls()
        {
            if (!suspended) return;
            foreach (var saved in savedControls) if (saved.Key != null) saved.Key.enabled = saved.Value;
            savedControls.Clear();
            if (hotbar != null)
            {
                hotbar.inputEnabled = oldHotbarInput;
                if (hotbar.view != null) hotbar.view.enabled = oldHotbarViewEnabled;
            }
            Cursor.lockState = oldCursorLock; Cursor.visible = oldCursorVisible;
            suspended = false;
        }
        public void BeginDrag(int index, Vector2 position)
        {
            if (!IsOpen || Store.Get(index) == null) return;
            CancelDrag();
            DragSource = index; dragRevision = Store.Revision;
            var item = Store.Get(index);
            dragIcon.sprite = item.icon; dragIcon.enabled = item.icon != null;
            dragName.text = item.icon == null ? item.itemName : "";
            dragRect.gameObject.SetActive(true); dragRect.SetAsLastSibling();
            MoveDrag(position); Refresh();
        }
        public void MoveDrag(Vector2 screenPosition)
        {
            if (DragSource < 0) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, null, out var local);
            dragRect.anchoredPosition = local;
        }
        public bool DropOn(int index)
        {
            if (!IsOpen || DragSource < 0) return false;
            int from = DragSource;
            DragSource = -1;
            bool moved = Store.MoveOrSwap(from, index, dragRevision);
            CancelDrag(); return moved;
        }
        public void CancelDrag()
        {
            DragSource = -1;
            if (dragRect != null) dragRect.gameObject.SetActive(false);
            Refresh();
        }
        private void Refresh()
        {
            if (Store == null) return;
            // An external pickup/removal while dragging invalidates the drag transaction.
            if (DragSource >= 0 && Store.Revision != dragRevision)
            {
                DragSource = -1;
                if (dragRect != null) dragRect.gameObject.SetActive(false);
            }
            foreach (var slot in slots) slot.Refresh();
            if (selectionRect != null) selectionRect.anchoredPosition = new Vector2((hotbarCenters[hotbar.SelectedIndex] - .5f) * barRect.sizeDelta.x, barRect.sizeDelta.y * .04f);
        }
        public void ShowItemName(int index)
        {
            if (detail == null || Store == null) return;
            var item = Store.Get(index);
            detail.text = item != null ? item.itemName : "Drag items between your backpack and hotbar";
        }
        private void BuildUI()
        {
            canvasObject = new GameObject("VA Inventory Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasRect = canvasObject.GetComponent<RectTransform>();
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 200;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            overlay = MakeRect("Inventory overlay", canvasRect, Vector2.zero).gameObject; Stretch((RectTransform)overlay.transform);
            var shade = overlay.AddComponent<Image>(); shade.color = new Color(.015f, .02f, .03f, .7f);
            backpackRect = MakeRect("Exact backpack artwork", overlay.transform, Vector2.zero);
            var art = backpackRect.gameObject.AddComponent<RawImage>(); art.texture = backpackTexture; art.raycastTarget = false;
            for (int row = 0; row < 4; row++) for (int col = 0; col < 5; col++)
            {
                var rect = MakeRect("Backpack slot " + (row * 5 + col + 1), backpackRect, Vector2.zero);
                // Normalized artwork coordinates keep every target attached when resized.
                rect.anchorMin = new Vector2(columnLeft[col] / 1536f, 1 - (rowTop[row] + 108) / 1024f);
                rect.anchorMax = new Vector2((columnLeft[col] + 107) / 1536f, 1 - rowTop[row] / 1024f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                AddSlot(rect, row * 5 + col);
            }
            barRect = MakeRect("Hotbar transfer area", overlay.transform, Vector2.zero);
            var barArt = barRect.gameObject.AddComponent<RawImage>();
            barArt.texture = hotbar.view != null ? hotbar.view.hotbarTexture : null; barArt.raycastTarget = false;
            barArt.color = barArt.texture != null ? Color.white : new Color(.1f, .1f, .13f, 1);
            for (int i = 0; i < 4; i++)
            {
                var rect = MakeRect("Hotbar slot " + (i + 1), barRect, Vector2.zero);
                rect.anchorMin = new Vector2(hotbarCenters[i] - .073f, .32f);
                rect.anchorMax = new Vector2(hotbarCenters[i] + .073f, .76f);
                rect.offsetMin = rect.offsetMax = Vector2.zero; AddSlot(rect, 20 + i);
            }
            selectionRect = MakeRect("Selected hotbar slot", barRect, Vector2.zero);
            if (hotbar.view != null && hotbar.view.selectionTexture != null)
            {
                var frame = selectionRect.gameObject.AddComponent<RawImage>(); frame.texture = hotbar.view.selectionTexture;
                frame.uvRect = hotbar.view.selectionUV; frame.raycastTarget = false;
            }
            var footer = MakeLabel("Controls", overlay.transform, 18); footer.text = "TAB / ESC  Close     |     LEFT MOUSE  Drag and drop";
            footer.rectTransform.anchorMin = footer.rectTransform.anchorMax = new Vector2(.5f, 0);
            footer.rectTransform.anchoredPosition = new Vector2(0, 22); footer.rectTransform.sizeDelta = new Vector2(900, 28);
            detail = MakeLabel("Item name", overlay.transform, 20);
            detail.rectTransform.anchorMin = detail.rectTransform.anchorMax = new Vector2(.5f, 1);
            detail.rectTransform.anchoredPosition = new Vector2(0, -25); detail.rectTransform.sizeDelta = new Vector2(1000, 30);
            ShowItemName(-1);
            dragRect = MakeRect("Dragged item", overlay.transform, new Vector2(80, 80));
            dragIcon = dragRect.gameObject.AddComponent<Image>(); dragIcon.preserveAspect = true; dragIcon.raycastTarget = false;
            dragName = MakeLabel("Name", dragRect, 16); Stretch(dragName.rectTransform); dragRect.gameObject.SetActive(false);
            if (EventSystem.current == null)
            {
                ownedEvents = new GameObject("VA Inventory EventSystem", typeof(EventSystem));
                ownedEvents.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
                ownedEvents.AddComponent<InputSystemUIInputModule>();
#else
                ownedEvents.AddComponent<StandaloneInputModule>();
#endif
            }
            overlay.SetActive(false);
        }
        private void AddSlot(RectTransform rect, int index)
        {
            var slot = rect.gameObject.AddComponent<InventorySlotUI>(); slot.Initialize(this, index); slots.Add(slot);
        }
        private void Layout()
        {
            lastSize = canvasRect.rect.size;
            float barWidth = Mathf.Min(inventoryHotbarWidth, lastSize.x - 40);
            float barHeight = barWidth / 3f;
            barRect.sizeDelta = new Vector2(barWidth, barHeight);
            barRect.anchorMin = barRect.anchorMax = new Vector2(.5f, 0);
            barRect.pivot = new Vector2(.5f, 0); barRect.anchoredPosition = new Vector2(0, 42);
            selectionRect.sizeDelta = Vector2.one * barWidth * .184f;
            float aspect = (float)backpackTexture.width / backpackTexture.height;
            float availableHeight = Mathf.Max(80, lastSize.y - barHeight - 108);
            float width = Mathf.Max(1, Mathf.Min(backpackWidth, lastSize.x - 40, availableHeight * aspect));
            backpackRect.sizeDelta = new Vector2(width, width / aspect);
            backpackRect.anchorMin = backpackRect.anchorMax = new Vector2(.5f, 1);
            backpackRect.pivot = new Vector2(.5f, 1); backpackRect.anchoredPosition = new Vector2(0, -50);
            Refresh();
        }
        public static RectTransform MakeRect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f; rect.sizeDelta = size; return rect;
        }
        public static Text MakeLabel(string name, Transform parent, int size)
        {
            var text = MakeRect(name, parent, Vector2.zero).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter; text.color = new Color(.96f, .94f, .88f);
            text.supportRichText = false; text.raycastTarget = false; return text;
        }
        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private void OnApplicationFocus(bool focused) { if (!focused && IsOpen) SetOpen(false); }
        private void OnDisable()
        {
            if (resume != null) { StopCoroutine(resume); resume = null; }
            CancelDrag(); IsOpen = false;
            if (overlay != null) overlay.SetActive(false);
            RestoreControls();
            if (hotbar != null)
            {
                if (hotbar.overflowReceiver == TryAddToBackpack) hotbar.overflowReceiver = null;
                if (hotbar.overflowHasSpace == HasBackpackSpace) hotbar.overflowHasSpace = null;
            }
        }
        private void OnDestroy()
        {
            if (Store != null) { Store.Changed -= Refresh; Store.Dispose(); }
            if (canvasObject != null) Destroy(canvasObject);
            if (ownedEvents != null) Destroy(ownedEvents);
        }
    }
}
