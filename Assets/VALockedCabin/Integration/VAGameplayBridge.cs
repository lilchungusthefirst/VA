using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using VAHealth;
using VAHotbar;
using VAInventoryDragDrop;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VALockedCabin
{
    /// <summary>
    /// Optional adapter for the inspected VA project. Suspends input, never mvmt itself:
    /// mvmt must keep running to calculate stamina, grounding, and gravity.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Locked Cabin/VA Gameplay Bridge")]
    public sealed class VAGameplayBridge : MonoBehaviour
    {
        public mvmt movement;
        public HotbarController hotbar;
        public BackpackDragDrop backpack;
        public PlayerHealth health;

        public bool IsHeld { get; private set; }
        public string LastFailure { get; private set; } = "";

        private bool oldHotbarInput;
        private CursorLockMode oldCursorLock;
        private bool oldCursorVisible;
        private bool warned;

#if ENABLE_INPUT_SYSTEM
        private readonly List<InputAction> enabledActions = new List<InputAction>();
        private InputActionMap heldMap;
        private IInputActionCollection2 heldControls;
        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo ControlsField = typeof(mvmt).GetField("controls", PrivateInstance);
        private static readonly FieldInfo MoveField = typeof(mvmt).GetField("moveInput", PrivateInstance);
        private static readonly FieldInfo JumpField = typeof(mvmt).GetField("jumpRequested", PrivateInstance);
#endif

        private bool GameplayAvailable => Application.isPlaying &&
            movement != null && movement.isActiveAndEnabled &&
            hotbar != null && hotbar.isActiveAndEnabled &&
            backpack != null && backpack.isActiveAndEnabled && !backpack.IsOpen &&
            health != null && health.isActiveAndEnabled && !health.IsUnconscious;

        /// <summary>Only the local, conscious, grounded player may begin an interaction.</summary>
        public bool CanInteract => isActiveAndEnabled && !IsHeld && GameplayAvailable &&
            Time.timeScale > 0f && hotbar.inputEnabled &&
            Cursor.lockState == CursorLockMode.Locked && movement.IsGrounded && !movement.IsClimbing;

        /// <summary>Input being disabled by this bridge is intentionally not a rejection.</summary>
        public bool CanContinue => IsHeld && isActiveAndEnabled && GameplayAvailable && Time.timeScale > 0f;

        /// <summary>
        /// Call before normal hotbar/backpack Update (the cabin driver uses order -250).
        /// If the inspected movement implementation changes, fail without touching controls.
        /// </summary>
        public bool TryAcquire()
        {
            if (!CanInteract) return false;
#if ENABLE_INPUT_SYSTEM
            if (ControlsField == null || MoveField == null || JumpField == null ||
                !typeof(IInputActionCollection2).IsAssignableFrom(ControlsField.FieldType) ||
                MoveField.FieldType != typeof(Vector2) || JumpField.FieldType != typeof(bool))
                return Fail("The mvmt input fields have changed. Update the VA Gameplay Bridge before using the cabin.");

            IInputActionCollection2 controls;
            InputActionMap map;
            try
            {
                controls = ControlsField.GetValue(movement) as IInputActionCollection2;
                var move = controls != null ? controls.FindAction("Pbody/Move", false) : null;
                map = move != null ? move.actionMap : null;
                if (map == null || map.name != "Pbody" || !map.enabled ||
                    controls.FindAction("Pbody/Look", false) == null ||
                    controls.FindAction("Pbody/Jump", false) == null ||
                    controls.FindAction("Pbody/Left", false) == null)
                    return Fail("The player's Pbody actions are not ready or have changed. The cabin left gameplay untouched.");
            }
            catch (Exception exception)
            {
                return Fail("Cannot inspect the player's input: " + exception.Message);
            }

            enabledActions.Clear();
            foreach (var action in map.actions)
                if (action.enabled) enabledActions.Add(action);
            oldHotbarInput = hotbar.inputEnabled;
            oldCursorLock = Cursor.lockState;
            oldCursorVisible = Cursor.visible;
            heldControls = controls;
            heldMap = map;
            IsHeld = true;
            try
            {
                // Move.canceled normally clears the cached vector; explicit clearing also
                // handles an input action that has not yet emitted a cancellation callback.
                map.Disable();
                MoveField.SetValue(movement, Vector2.zero);
                JumpField.SetValue(movement, false);
                hotbar.inputEnabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                LastFailure = "";
                return true;
            }
            catch (Exception exception)
            {
                Release();
                return Fail("Cannot suspend the player's input: " + exception.Message);
            }
#else
            return Fail("The VA Gameplay Bridge requires the Input System used by mvmt. Enable the new Input System.");
#endif
        }

        /// <summary>
        /// The caller waits until the closing key and mouse buttons are released before calling.
        /// restore=false abandons the lease after a terminal transition such as player death.
        /// </summary>
        public void Release(bool restore = true)
        {
            if (!IsHeld) return;
            IsHeld = false;
            bool safe = restore && GameplayAvailable;
#if ENABLE_INPUT_SYSTEM
            // If mvmt was replaced or rebuilt during the modal, do not enable a stale asset.
            safe = safe && ControlsField != null &&
                ReferenceEquals(ControlsField.GetValue(movement), heldControls);
            if (safe)
            {
                foreach (var action in enabledActions)
                    if (action != null && action.actionMap == heldMap) action.Enable();
            }
            enabledActions.Clear();
            heldMap = null;
            heldControls = null;
#endif
            if (!safe) return;
            hotbar.inputEnabled = oldHotbarInput;
            Cursor.lockState = oldCursorLock;
            Cursor.visible = oldCursorVisible;
        }

        private void LateUpdate()
        {
            if (!CanContinue) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private bool Fail(string message)
        {
            LastFailure = message;
            if (!warned) { Debug.LogWarning("Locked Cabin: " + message, this); warned = true; }
            return false;
        }

        private void OnDisable() { Release(); }
    }
}
