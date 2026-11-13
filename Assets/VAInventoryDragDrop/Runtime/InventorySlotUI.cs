using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VAInventoryDragDrop
{
    public sealed class InventorySlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IDropHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public BackpackDragDrop Owner { get; private set; }
        public int Index { get; private set; }
        private Image hit, icon;
        private Text fallback;
        public void Initialize(BackpackDragDrop owner, int index)
        {
            Owner = owner; Index = index;
            hit = gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var iconRect = BackpackDragDrop.MakeRect("Item icon", transform, Vector2.zero);
            iconRect.anchorMin = Vector2.zero; iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = Vector2.one * 7; iconRect.offsetMax = Vector2.one * -7;
            icon = iconRect.gameObject.AddComponent<Image>();
            icon.preserveAspect = true; icon.raycastTarget = false;
            fallback = BackpackDragDrop.MakeLabel("Item without icon", transform, 15);
            BackpackDragDrop.Stretch(fallback.rectTransform);
        }
        public void Refresh()
        {
            var item = Owner.Store.Get(Index);
            bool hidden = Owner.DragSource == Index;
            icon.sprite = item != null ? item.icon : null;
            icon.enabled = !hidden && item != null && item.icon != null;
            fallback.text = !hidden && item != null && item.icon == null ? item.itemName : "";
        }
        public void OnPointerEnter(PointerEventData e)
        {
            hit.color = new Color(1f, .8f, .35f, .13f);
            Owner.ShowItemName(Index);
        }
        public void OnPointerExit(PointerEventData e) { hit.color = Color.clear; Owner.ShowItemName(-1); }
        public void OnPointerClick(PointerEventData e)
        {
            if (Owner.IsOpen && !e.dragging && e.button == PointerEventData.InputButton.Left && Index >= 20)
                Owner.hotbar.SelectSlot(Index - 20);
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Owner.BeginDrag(Index, e.position);
        }
        public void OnDrag(PointerEventData e) { Owner.MoveDrag(e.position); }
        public void OnDrop(PointerEventData e)
        {
            var source = e.pointerDrag != null ? e.pointerDrag.GetComponent<InventorySlotUI>() : null;
            if (source != null && source.Owner == Owner) Owner.DropOn(Index);
        }
        public void OnEndDrag(PointerEventData e) { Owner.CancelDrag(); }
        private void OnDisable() { if (hit != null) hit.color = Color.clear; }
    }
}
