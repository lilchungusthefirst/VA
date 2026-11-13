using UnityEngine;

namespace VAHotbar
{
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Hotbar Pickup")]
    public sealed class HotbarPickup : MonoBehaviour
    {
        [Tooltip("Use an existing item_behaviour asset (Create > NewItem). Its icon appears in the hotbar.")]
        public item_behaviour item;
        public bool IsCollected { get; private set; }

        public bool TryCollect(HotbarController hotbar)
        {
            if (IsCollected || !isActiveAndEnabled || item == null || hotbar == null) return false;
            if (!hotbar.TryAdd(item)) return false;
            // Hide immediately, preventing a second player/input from collecting the same object this frame.
            IsCollected = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
