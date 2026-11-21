using UnityEngine;
using UnityEngine.EventSystems;

namespace VAMainMenu
{
    public sealed class VAMenuSelection : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        public VAMainMenuController menu;
        public int index;
        public void OnPointerEnter(PointerEventData data)
        {
            // Reopening a panel beneath a stationary cursor must not steal keyboard focus.
            if (data.delta.sqrMagnitude < .01f) return;
            if (EventSystem.current != null && menu != null && !menu.IsLoading)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
        public void OnSelect(BaseEventData data)
        {
            if (menu != null) menu.SelectMain(index);
        }
    }
}
