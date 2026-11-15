using UnityEngine;

namespace VAHealth
{
    /// <summary>
    /// Optional selected-item extension of the existing E-use owner. Return true only
    /// when this item is handled; false keeps the existing consumable dispatch intact.
    /// Implementations must not read E themselves or remove a non-consumable item.
    /// </summary>
    public abstract class SelectedItemUseHandler : MonoBehaviour
    {
        public abstract bool TryUseSelected(item_behaviour item);
    }
}
