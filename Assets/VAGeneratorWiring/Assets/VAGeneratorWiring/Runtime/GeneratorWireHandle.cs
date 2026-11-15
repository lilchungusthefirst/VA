using UnityEngine;
using UnityEngine.EventSystems;

namespace VAGeneratorWiring
{
    /// <summary>A stationary source plug. Dragging draws a separate non-blocking cable.</summary>
    public sealed class GeneratorWireHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private GeneratorWiringUI owner;
        private int wire;
        public void Initialize(GeneratorWiringUI ui, int index) { owner = ui; wire = index; }
        public void OnBeginDrag(PointerEventData data) { if (owner != null) owner.BeginWireDrag(wire, data); }
        public void OnDrag(PointerEventData data) { if (owner != null) owner.DragWire(data); }
        public void OnEndDrag(PointerEventData data) { if (owner != null) owner.EndWireDrag(); }
        public void OnPointerClick(PointerEventData data)
        { if (owner != null && data.button == PointerEventData.InputButton.Left) owner.SelectWire(wire); }
    }
}
