using System;

namespace VALockedCabin
{
    public enum CabinSubmitResult
    {
        WrongCode, Unlocked, AlreadyUnlocked, InvalidCode, Pending, Unavailable
    }

    /// <summary>A transport-friendly value copy. Mutating a copy never changes the model.</summary>
    [Serializable]
    public struct CabinSnapshot
    {
        public string puzzleId;
        public int revision;
        public bool unlocked;

        public CabinSnapshot(string puzzleId, int revision, bool unlocked)
        {
            this.puzzleId = puzzleId;
            this.revision = revision;
            this.unlocked = unlocked;
        }
    }

    /// <summary>
    /// One permanent unlock per session. Independent of Unity, input, UI, and transport.
    /// Create a new model/session when loading another save; do not send a reset as a snapshot.
    /// </summary>
    public sealed class CabinStateModel
    {
        private readonly string puzzleId;
        private readonly string code;
        private int revision;
        private bool unlocked;

        public CabinSnapshot Snapshot => new CabinSnapshot(puzzleId, revision, unlocked);

        public CabinStateModel(string puzzleId, string code, bool initiallyUnlocked = false)
        {
            if (string.IsNullOrWhiteSpace(puzzleId))
                throw new ArgumentException("A stable puzzle ID is required.", nameof(puzzleId));
            if (!IsFourDigitCode(code))
                throw new ArgumentException("The code must contain exactly four ASCII digits.", nameof(code));
            this.puzzleId = puzzleId;
            this.code = code;
            unlocked = initiallyUnlocked;
            revision = initiallyUnlocked ? 1 : 0;
        }

        public static bool IsFourDigitCode(string value)
        {
            if (value == null || value.Length != 4) return false;
            for (int i = 0; i < value.Length; i++)
                if (value[i] < '0' || value[i] > '9') return false;
            return true;
        }

        public CabinSubmitResult TrySubmit(string candidate)
        {
            if (!IsFourDigitCode(candidate)) return CabinSubmitResult.InvalidCode;
            if (unlocked) return CabinSubmitResult.AlreadyUnlocked;
            if (!string.Equals(candidate, code, StringComparison.Ordinal)) return CabinSubmitResult.WrongCode;
            unlocked = true;
            revision++;
            return CabinSubmitResult.Unlocked;
        }

        /// <summary>
        /// Returns whether this snapshot is accepted. An identical replay is accepted but
        /// causes no change. Conflicting same-revision data, older data, and relocking fail.
        /// A fresh client starts at locked/revision 0; a saved unlocked state starts at 1.
        /// Only apply data from the trusted authority in the same session.
        /// </summary>
        public bool ApplySnapshot(CabinSnapshot incoming)
        {
            if (!string.Equals(incoming.puzzleId, puzzleId, StringComparison.Ordinal) ||
                incoming.revision < 0 || incoming.revision < revision) return false;
            // This model has no locked-state mutations: locked can only be revision zero.
            // Unlock must have a positive revision. Reject impossible combinations before
            // they can poison the model (for example locked/int.MaxValue before TrySubmit).
            if ((!incoming.unlocked && incoming.revision != 0) ||
                (incoming.unlocked && incoming.revision == 0)) return false;
            if (incoming.revision == revision) return incoming.unlocked == unlocked;
            if (unlocked && !incoming.unlocked) return false;
            revision = incoming.revision;
            unlocked = incoming.unlocked;
            return true;
        }
    }
}
