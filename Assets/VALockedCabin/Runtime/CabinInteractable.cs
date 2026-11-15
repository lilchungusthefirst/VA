using UnityEngine;

namespace VALockedCabin
{
    [DisallowMultipleComponent]
    public sealed class CabinInteractable : MonoBehaviour
    {
        public enum InteractionKind { CodeLock = 0, Clue = 1, Action = 2 }
        public InteractionKind kind;
        public CabinSharedState state;
        [Tooltip("Optional non-modal action using the existing F interaction and prompt. Used by stone switches and shared rewards.")]
        public CabinActionBehaviour action;
        [Tooltip("Optional for a clue: inspect this real 3D book instead of opening a text panel.")]
        public CabinBookView book;
        public string title = "CABIN // FIELD LOCK";
        [TextArea(3, 8)] public string clueText;
        public string prompt = "[ F ]  Inspect cabin lock";

        public bool CanOpen => isActiveAndEnabled &&
            (kind == InteractionKind.Action ? action != null && action.isActiveAndEnabled :
                kind == InteractionKind.Clue || (state != null && !state.IsUnlocked));
    }
}
