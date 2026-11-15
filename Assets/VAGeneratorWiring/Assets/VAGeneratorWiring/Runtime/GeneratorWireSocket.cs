using UnityEngine;
using UnityEngine.EventSystems;

namespace VAGeneratorWiring
{
    public sealed class GeneratorWireSocket : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        private GeneratorWiringUI owner;
        private int terminal;
        public void Initialize(GeneratorWiringUI ui, int index) { owner = ui; terminal = index; }
        public void OnDrop(PointerEventData data) { if (owner != null) owner.DropWire(terminal, data); }
        public void OnPointerClick(PointerEventData data)
        { if (owner != null && data.button == PointerEventData.InputButton.Left) owner.ClickTerminal(terminal); }
    }
}
