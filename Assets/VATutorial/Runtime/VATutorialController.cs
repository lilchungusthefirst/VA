using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VAFieldMap;
using VAHealth;
using VAHotbar;
using VAInventoryDragDrop;
using VALanternSymbols;
using VALockedCabin;
using VAMainMenu;
using VAPause;
using VARadioSignal;
using VARouteDiscoveries;

namespace VATutorial
{
    // Observes the existing controls and game state. Never owns input or changes a quest.
    [DefaultExecutionOrder(1500), DisallowMultipleComponent]
    public sealed class VATutorialController : MonoBehaviour
    {
        public enum Hint { None, Look, Move, Interact, Inventory, Hotbar, Lantern, Map, Pause }
        public mvmt movement;
        public Camera playerCamera;
        public PlayerHealth health;
        public HotbarController hotbar;
        public BackpackDragDrop backpack;
        public CabinInteractor interactor;
        public LanternController lantern;
        public FieldMapController map;
        public VAPauseMenu pauseMenu;
        public RadioPuzzleState rescue;
        public TrailMomentDirector trail;
        public Transform cave;
        public Font font;
        public Sprite panelSkin;
        [Min(0)] public float wakeUpDelay = 1.2f;
        [Min(1)] public float lanternHintDistance = 45;

        public Hint CurrentHint { get; private set; }
        public bool HasBegun { get; private set; }
        public int LearnedMask { get; private set; }
        public int DismissedMask { get; private set; }
        public bool IsVisible => panel != null && panel.activeSelf && canvas != null && canvas.enabled;
        public bool HasLearned(Hint hint) => hint != Hint.None && (LearnedMask & Bit(hint)) != 0;
        public bool HasFinished(Hint hint) => hint != Hint.None && ((LearnedMask | DismissedMask) & Bit(hint)) != 0;

        private VAIntroSequence intro;
        private VAGameplayBridge[] bridges;
        private Canvas canvas;
        private GameObject panel;
        private Text title, keys, description;
        private Vector3 previousPosition;
        private Quaternion previousView;
        private float walked, looked, activeSeconds, nextHintAt;
        private bool sampled;
        private static readonly Color Gold = new Color32(255, 207, 49, 255);
        private static int Bit(Hint hint) => 1 << (int)hint;

        private void Start()
        {
            intro = FindAnyObjectByType<VAIntroSequence>();
            bridges = FindObjectsByType<VAGameplayBridge>();
            BuildUI();
        }

        private void LateUpdate()
        {
            if (movement == null || playerCamera == null || hotbar == null || panel == null) return;
            Vector3 position = movement.transform.position;
            Quaternion view = playerCamera.transform.rotation;
            float distance = sampled ? Vector2.Distance(new Vector2(position.x, position.z), new Vector2(previousPosition.x, previousPosition.z)) : 0;
            float angle = sampled ? Quaternion.Angle(view, previousView) : 0;
            previousPosition = position; previousView = view; sampled = true;

            // These actions are learned while their own screen is open, before hiding our card.
            if (HasBegun)
            {
                if (backpack != null && backpack.IsOpen) Learn(Hint.Inventory);
                if (map != null && map.IsOpen) Learn(Hint.Map);
                if (pauseMenu != null && pauseMenu.IsOpen) Learn(Hint.Pause);
                if (interactor != null && (interactor.IsViewing || interactor.LastInteractionFrame >= 0)) Learn(Hint.Interact);
                if (HasAnyItem()) Learn(Hint.Interact);
            }
            if (!CanTeach()) { Hide(); return; }

            HasBegun = true;
            activeSeconds += Time.deltaTime;
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.wKey.isPressed || keyboard.aKey.isPressed || keyboard.sKey.isPressed || keyboard.dKey.isPressed))
            {
                // Ignore teleports and vertical falling after spawning.
                if (distance < 1) walked += distance;
                if (walked >= 2) Learn(Hint.Move);
            }
            if (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > .01f)
            {
                if (angle < 60) looked += angle;
                if (looked >= 15) Learn(Hint.Look);
            }
            if (hotbar.SelectedItem != null && SelectedSlotPressed(keyboard, hotbar.SelectedIndex)) Learn(Hint.Hotbar);
            if (lantern != null && lantern.IsEmitting) Learn(Hint.Lantern);

            if (IsVisible && keyboard != null && keyboard.hKey.wasPressedThisFrame) DismissCurrent();
            if (activeSeconds < wakeUpDelay || activeSeconds < nextHintAt || StoryMomentPlaying()) { Hide(); return; }
            Show(ChooseHint());
        }

        private bool CanTeach()
        {
            if (intro != null && intro.Stage != VAIntroSequence.IntroStage.Complete) return false;
            if (Time.timeScale <= 0 || !movement.isActiveAndEnabled || !hotbar.isActiveAndEnabled || !hotbar.inputEnabled ||
                !playerCamera.isActiveAndEnabled || Cursor.lockState != CursorLockMode.Locked) return false;
            if (health != null && (!health.isActiveAndEnabled || health.IsUnconscious)) return false;
            if ((backpack != null && backpack.IsOpen) || (map != null && map.IsOpen) ||
                (pauseMenu != null && pauseMenu.IsOpen) || (interactor != null && interactor.IsViewing)) return false;
            if (rescue != null && rescue.Snapshot.phase >= RadioPhase.Rescue) return false;
            if (bridges != null) foreach (var bridge in bridges) if (bridge != null && bridge.IsHeld) return false;
            return true;
        }

        private bool StoryMomentPlaying()
        {
            if (trail != null && trail.moments != null)
                foreach (var moment in trail.moments) if (moment != null && moment.IsPlaying) return true;
            return false;
        }

        private Hint ChooseHint()
        {
            if (!HasFinished(Hint.Look)) return Hint.Look;
            if (!HasFinished(Hint.Move)) return Hint.Move;
            var lamp = lantern != null && lantern.heldView != null ? lantern.heldView.lanternItem : null;
            if (!HasFinished(Hint.Lantern) && lamp != null && HasItem(lamp) && cave != null &&
                Vector3.Distance(movement.transform.position, cave.position) <= lanternHintDistance) return Hint.Lantern;
            if (!HasFinished(Hint.Interact) && HasInteractionTarget()) return Hint.Interact;
            if (HasAnyItem())
            {
                if (!HasFinished(Hint.Inventory)) return Hint.Inventory;
                if (!HasFinished(Hint.Hotbar) && HasHotbarItem()) return Hint.Hotbar;
            }
            if (!HasFinished(Hint.Map) && map != null) return Hint.Map;
            if (!HasFinished(Hint.Pause) && pauseMenu != null) return Hint.Pause;
            return Hint.None;
        }

        private bool HasInteractionTarget()
        {
            if (hotbar.FindTarget() != null) return true;
            if (interactor == null) return false;
            var target = interactor.FindTarget();
            return target != null && target.CanOpen && (target.kind != CabinInteractable.InteractionKind.Action ||
                (target.action != null && target.action.CanInteract(interactor)));
        }
        private bool HasHotbarItem()
        {
            for (int i = 0; i < HotbarSlots<item_behaviour>.Capacity; i++) if (hotbar.Slots.Get(i) != null) return true;
            return false;
        }
        private bool HasAnyItem()
        {
            if (HasHotbarItem()) return true;
            if (backpack != null && backpack.Store != null)
                for (int i = 0; i < InventoryStore<item_behaviour>.BackpackSize; i++) if (backpack.Store.Get(i) != null) return true;
            return false;
        }
        private bool HasItem(item_behaviour item)
        {
            for (int i = 0; i < HotbarSlots<item_behaviour>.Capacity; i++) if (hotbar.Slots.Get(i) == item) return true;
            if (backpack != null && backpack.Store != null)
                for (int i = 0; i < InventoryStore<item_behaviour>.BackpackSize; i++) if (backpack.Store.Get(i) == item) return true;
            return false;
        }
        private static bool SelectedSlotPressed(Keyboard k, int slot)
        {
            if (k == null) return false;
            switch (slot)
            {
                case 0: return k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame;
                case 1: return k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame;
                case 2: return k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame;
                case 3: return k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame;
                default: return false;
            }
        }
        private void Learn(Hint hint)
        {
            if (HasLearned(hint)) return;
            LearnedMask |= Bit(hint);
            if (CurrentHint == hint) { nextHintAt = activeSeconds + .7f; Hide(); }
        }
        public void DismissCurrent()
        {
            if (!IsVisible || CurrentHint == Hint.None) return;
            DismissedMask |= Bit(CurrentHint);
            nextHintAt = activeSeconds + .7f;
            Hide();
        }
        private void Hide()
        {
            CurrentHint = Hint.None;
            if (panel != null) panel.SetActive(false);
        }
        private void OnDisable() => Hide();

        private void Show(Hint hint)
        {
            if (hint == Hint.None) { Hide(); return; }
            CurrentHint = hint;
            string heading, shortcut, words;
            switch (hint)
            {
                case Hint.Look: heading = "GET YOUR BEARINGS"; shortcut = "[MOUSE] LOOK AROUND"; words = "Look around the crash site."; break;
                case Hint.Move: heading = "BACK ON YOUR FEET"; shortcut = "[W A S D] MOVE"; words = "Take a few steps along the path."; break;
                case Hint.Interact: heading = "EXPLORE YOUR SURROUNDINGS"; shortcut = "[F] INTERACT"; words = "Look at an item or object,\nthen press F."; break;
                case Hint.Inventory: heading = "YOUR SUPPLIES"; shortcut = "[TAB] OPEN BACKPACK"; words = "Manage your supplies and hotbar."; break;
                case Hint.Hotbar: heading = "KEEP IT WITHIN REACH"; shortcut = "[1 - 4] SELECT AN ITEM"; words = "Choose an occupied hotbar slot."; break;
                case Hint.Lantern:
                    heading = "LIGHT THE WAY"; shortcut = "[1 - 4] EQUIP  /  [E] USE";
                    words = "The cave is dark. Select your\nlantern, then press E to light it.";
                    if (hotbar.SelectedItem == lantern.heldView.lanternItem) { shortcut = "[E] LIGHT THE LANTERN"; words = "Press E to turn your lantern\non or off."; }
                    else if (!LanternInHotbar()) { shortcut = "[TAB] FIND YOUR LANTERN"; words = "Move the lantern to your hotbar.\nSelect its slot, then press E."; }
                    break;
                case Hint.Map: heading = "FIND YOUR WAY"; shortcut = "[M] OPEN MAP"; words = "Check your position and\nnearby landmarks."; break;
                default: heading = "TAKE A BREATHER"; shortcut = "[ESC] PAUSE"; words = "Resume, adjust settings,\nor return to the menu."; break;
            }
            title.text = heading; keys.text = shortcut; description.text = words;
            panel.SetActive(true);
        }
        private bool LanternInHotbar()
        {
            for (int i = 0; i < HotbarSlots<item_behaviour>.Capacity; i++)
                if (hotbar.Slots.Get(i) == lantern.heldView.lanternItem) return true;
            return false;
        }

        private RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private void Label(string name, Transform parent, string words, float y, int size, Color color, out Text text)
        {
            var rect = Rect(name, parent, new Vector2(0, y), new Vector2(340, name == "Description" ? 44 : 26));
            text = rect.gameObject.AddComponent<Text>(); text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.alignment = TextAnchor.MiddleLeft; text.text = words; text.color = color; text.raycastTarget = false;
        }
        private void BuildUI()
        {
            var root = new GameObject("VA Tutorial Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 115; canvas.pixelPerfect = true;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var group = root.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            var card = Rect("Tutorial Hint", root.transform, new Vector2(24, 148), new Vector2(376, 152));
            card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
            panel = card.gameObject;
            var background = panel.AddComponent<Image>(); background.sprite = panelSkin;
            background.color = panelSkin != null ? Color.white : new Color32(12, 19, 30, 245); background.raycastTarget = false;
            Label("Title", card, "", 49, 18, Gold, out title);
            Label("Keys", card, "", 20, 25, new Color32(235, 237, 239, 255), out keys);
            Label("Description", card, "", -17, 18, new Color32(198, 207, 218, 255), out description);
            Label("Dismiss", card, "[H] DISMISS HINT", -55, 16, new Color32(149, 161, 176, 255), out _);
            Hide();
        }
    }
}
