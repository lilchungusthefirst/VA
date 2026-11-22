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

        // An online authority can approve a pickup before any copy disappears.
        public System.Func<HotbarController, bool> CollectionHandler;
        public bool TryCollect(HotbarController hotbar)
        {
            return CollectionHandler != null ? CollectionHandler(hotbar) : CollectLocally(hotbar);
        }
        public bool CollectLocally(HotbarController hotbar)
        {
            if (IsCollected || !isActiveAndEnabled || item == null || hotbar == null) return false;
            if (!hotbar.TryAdd(item)) return false;
            MarkCollected();
            return true;
        }
        public void MarkCollected()
        {
            if (IsCollected) return;
            IsCollected = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
