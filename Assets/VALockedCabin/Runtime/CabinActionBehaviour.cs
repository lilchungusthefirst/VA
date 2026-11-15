using UnityEngine;

namespace VALockedCabin
{
    /// <summary>
    /// Non-modal extension of the existing cabin F interaction. Implementations never
    /// read keys, acquire the modal input lease, or change the player's movement state.
    /// </summary>
    public abstract class CabinActionBehaviour : MonoBehaviour
    {
        public abstract bool CanInteract(CabinInteractor actor);
        public abstract string GetPrompt(CabinInteractor actor);
        public abstract void Interact(CabinInteractor actor);
    }
}
