using System;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VAHotbar
{
    [Serializable] public sealed class HotbarItemEvent : UnityEvent<item_behaviour> { }

    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Hotbar Controller")]
    public sealed class HotbarController : MonoBehaviour
    {
        public Camera playerCamera;
        [Tooltip("The player body root. Its own colliders are ignored by the pickup ray.")]
        public Transform playerRoot;
        [Min(.1f)] public float pickupDistance = 3f;
        [Tooltip("Keep walls in this mask, otherwise items could be collected through them.")]
        public LayerMask raycastLayers = ~0;
        [Tooltip("Optional movement component. When disabled by a menu, hotbar input also stops.")]
        public Behaviour gameplayController;
        public bool inputEnabled = true;
        public bool blockWhileCursorUnlocked = true;
        public HotbarView view;
        public HotbarItemEvent onSelectedItemChanged = new HotbarItemEvent();
        public HotbarSlots<item_behaviour> Slots { get; } = new HotbarSlots<item_behaviour>();
        public item_behaviour SelectedItem => Slots.SelectedItem;
        public int SelectedIndex => Slots.SelectedIndex;
        public string Prompt { get; private set; } = "";
        private HotbarPickup target;
        private int pickupSuppressedFrame = -1;
        // Optional backpack integration. A standalone hotbar still works as before.
        public Func<item_behaviour, bool> overflowReceiver;
        public Func<bool> overflowHasSpace;

        private void Awake()
        {
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerRoot == null) playerRoot = transform;
            Slots.Changed += Refresh;
        }
        private void Start()
        {
            if (playerCamera == null) Debug.LogError("VA Hotbar: assign your player Camera.", this);
            Refresh();
        }
        private void OnDestroy() { Slots.Changed -= Refresh; }
        private void OnDisable() { target = null; Prompt = ""; if (view != null) view.SetPrompt(""); }

        private void Update()
        {
            if (!inputEnabled || Time.timeScale == 0f || playerCamera == null ||
                (gameplayController != null && !gameplayController.isActiveAndEnabled) ||
                (blockWhileCursorUnlocked && Cursor.lockState != CursorLockMode.Locked))
            {
                target = null;
                Prompt = "";
                if (view != null) view.SetPrompt("");
                return;
            }
            ReadSelection();
            target = FindTarget();
            if (target == null) Prompt = "";
            else if (Slots.IsFull && (overflowHasSpace == null || !overflowHasSpace())) Prompt = overflowReceiver == null ? "HOTBAR FULL" : "INVENTORY FULL";
            else Prompt = "[ F ]  Pick up " + target.item.itemName;
            if (target != null && Time.frameCount != pickupSuppressedFrame && PickupPressed() && target.TryCollect(this))
            {
                target = null;
                Prompt = "";
            }
            if (view != null) view.SetPrompt(Prompt);
        }

        public HotbarPickup FindTarget()
        {
            if (playerCamera == null) return null;
            var ray = playerCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
            // Sort hits so the player's own colliders can be skipped without ignoring walls.
            var hits = Physics.RaycastAll(ray, pickupDistance, raycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (playerRoot != null && hit.collider.transform.IsChildOf(playerRoot)) continue;
                var pickup = hit.collider.GetComponentInParent<HotbarPickup>();
                return pickup != null && pickup.isActiveAndEnabled && !pickup.IsCollected && pickup.item != null ? pickup : null;
            }
            return null;
        }

        public bool TryAdd(item_behaviour item) => item != null && (Slots.TryAdd(item) || (overflowReceiver != null && overflowReceiver(item)));
        public void SelectSlot(int zeroBasedIndex) => Slots.Select(zeroBasedIndex);
        public item_behaviour RemoveSelected() => Slots.RemoveSelected();
        public void SetInputEnabled(bool value) { inputEnabled = value; }
        // A non-modal puzzle action uses F earlier in this frame. Selection and input stay enabled.
        public void SuppressPickupThisFrame() { pickupSuppressedFrame = Time.frameCount; }
        private void Refresh()
        {
            if (view != null) view.Refresh();
            onSelectedItemChanged.Invoke(SelectedItem);
        }
        private bool PickupPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F);
#else
            return false;
#endif
        }
        private void ReadSelection()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) SelectSlot(0);
            else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) SelectSlot(1);
            else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) SelectSlot(2);
            else if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) SelectSlot(3);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectSlot(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectSlot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectSlot(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectSlot(3);
#endif
        }
    }
}
