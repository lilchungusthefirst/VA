using UnityEngine;
using VAHotbar;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VAHealth
{
    // Run after inventory, hotbar selection and health so E uses this frame's selected slot.
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    [AddComponentMenu("VA/Health Consumables")]
    public sealed class HealthConsumables : MonoBehaviour
    {
        public PlayerHealth player;
        public HotbarController hotbar;
        [Tooltip("Optional selected-item handler (for example a lantern toggle). E remains owned by this component.")]
        public SelectedItemUseHandler selectedItemUseHandler;
        [Header("Protein bar")]
        [Tooltip("Use the same Item asset assigned to Hotbar Pickup on the protein bar.")]
        public item_behaviour proteinBarItem;
        [Min(0)] public float proteinBarHealing = 25f;
        [Header("Water bottle")]
        [Tooltip("Use the same Item asset assigned to Hotbar Pickup on the water bottle.")]
        public item_behaviour waterBottleItem;
        [Min(0)] public float waterBottleHealing = 10f;
        public System.Func<item_behaviour, bool> NetworkUse;
        private bool usingItem;

        private void Awake()
        {
            if (player == null) player = GetComponent<PlayerHealth>();
        }
        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            bool pressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            bool pressed = Input.GetKeyDown(KeyCode.E);
#else
            bool pressed = false;
#endif
            if (pressed) TryUseSelected();
        }
        public bool TryUseSelected()
        {
            if (usingItem || !Application.isPlaying || !isActiveAndEnabled ||
                player == null || !player.isActiveAndEnabled || player.IsUnconscious ||
                hotbar == null || !hotbar.isActiveAndEnabled || !hotbar.inputEnabled ||
                Time.timeScale <= 0f ||
                (hotbar.gameplayController != null && !hotbar.gameplayController.isActiveAndEnabled) ||
                (hotbar.blockWhileCursorUnlocked && Cursor.lockState != CursorLockMode.Locked)) return false;

            var item = hotbar.SelectedItem;
            if (item == null) return false;
            if (NetworkUse != null && NetworkUse(item)) return true;
            if (selectedItemUseHandler != null && selectedItemUseHandler.isActiveAndEnabled)
            {
                // Apply the same re-entrancy guard to extensions as to consumption.
                usingItem = true;
                try { if (selectedItemUseHandler.TryUseSelected(item)) return true; }
                finally { usingItem = false; }
            }
            float amount = item == proteinBarItem ? proteinBarHealing :
                item == waterBottleItem ? waterBottleHealing : 0f;
            if (HealthRules.HealingAmount(player.CurrentHealth, player.maxHealth, amount, player.IsUnconscious) <= 0f)
                return false;

            usingItem = true;
            int index = hotbar.SelectedIndex;
            // Commit the slot before publishing health changes. Inventory listens to the
            // same slots, so a consumed item cannot reappear when opening the backpack.
            hotbar.Slots.SetAt(index, null, false);
            try
            {
                if (player.Heal(amount) > 0f) return true;
                hotbar.Slots.SetAt(index, item, false);
                return false;
            }
            finally
            {
                try { hotbar.Slots.NotifyChanged(); }
                finally { usingItem = false; }
            }
        }
    }
}
