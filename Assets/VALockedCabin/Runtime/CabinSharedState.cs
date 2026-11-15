using System;
using UnityEngine;

namespace VALockedCabin
{
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Locked Cabin/Shared State")]
    public sealed class CabinSharedState : MonoBehaviour
    {
        [Tooltip("Stable and unique within a multiplayer session or saved game.")]
        public string puzzleId = "cabin-01";
        [Tooltip("Exactly four digits; leading zeroes are supported. Configure before Play.")]
        public string code = "4173";
        [Tooltip("On for offline play or the server. Off on remote clients.")]
        public bool localAuthority = true;
        [Tooltip("Set before first access/Awake when loading a saved unlocked cabin.")]
        public bool initiallyUnlocked;

        public event Action<CabinSnapshot> StateChanged;
        /// <summary>
        /// Client transport hook. Send the candidate and this puzzle ID to the server.
        /// The server must validate ownership, range, line of sight, life state and rate limits
        /// before calling SubmitAuthoritative. A client event does not unlock the door.
        /// </summary>
        public event Action<string> CodeRequested;

        private CabinStateModel model;
        public bool IsUnlocked => Snapshot.unlocked;
        public CabinSnapshot Snapshot { get { EnsureModel(); return model.Snapshot; } }

        private void Awake() { EnsureModel(); }
        private void EnsureModel()
        {
            if (model == null) model = new CabinStateModel(puzzleId, code, initiallyUnlocked);
        }

        public CabinSubmitResult Submit(string candidate)
        {
            EnsureModel();
            if (!CabinStateModel.IsFourDigitCode(candidate)) return CabinSubmitResult.InvalidCode;
            if (model.Snapshot.unlocked) return CabinSubmitResult.AlreadyUnlocked;
            if (localAuthority) return SubmitAuthoritative(candidate);
            if (CodeRequested == null) return CabinSubmitResult.Unavailable;
            CodeRequested.Invoke(candidate);
            return CabinSubmitResult.Pending;
        }

        public CabinSubmitResult SubmitAuthoritative(string candidate)
        {
            if (!localAuthority) return CabinSubmitResult.Unavailable;
            EnsureModel();
            CabinSubmitResult result = model.TrySubmit(candidate);
            if (result == CabinSubmitResult.Unlocked) StateChanged?.Invoke(model.Snapshot);
            return result;
        }

        /// <summary>
        /// Remote clients only. Call on Unity's main thread with authenticated server data.
        /// Send Snapshot to newly joined clients, not just a one-off unlock notification.
        /// Returns true for an identical replay, without publishing duplicate events.
        /// </summary>
        public bool ApplySnapshot(CabinSnapshot incoming)
        {
            if (localAuthority) return false;
            EnsureModel();
            CabinSnapshot old = model.Snapshot;
            if (!model.ApplySnapshot(incoming)) return false;
            CabinSnapshot current = model.Snapshot;
            if (current.revision != old.revision || current.unlocked != old.unlocked)
                StateChanged?.Invoke(current);
            return true;
        }
    }
}
