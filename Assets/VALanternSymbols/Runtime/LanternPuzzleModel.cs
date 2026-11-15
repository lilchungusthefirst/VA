using System;

namespace VALanternSymbols
{
    public enum LanternPuzzleOutcome
    {
        None, Unavailable, Pending, Stale, Invalid, Accepted, WrongOrder, Solved,
        AlreadySolved, RewardCollected, AlreadyCollected
    }

    public enum LanternPuzzleRequestKind { Switch, Reward }

    [Serializable]
    public sealed class LanternPuzzleRequest
    {
        public string puzzleId;
        public long expectedRevision;
        public LanternPuzzleRequestKind kind;
        public int value;
    }

    /// <summary>Transport/save value. Always copied on the way into and out of state.</summary>
    [Serializable]
    public sealed class LanternPuzzleSnapshot
    {
        public string puzzleId;
        public int schemaVersion = 1;
        public string sequenceKey;
        public long revision;
        public int progress;
        public bool solved;
        public int collectedRewards;
        public LanternPuzzleOutcome lastOutcome;

        public bool HasReward(int reward) => reward >= 0 && reward < 2 && (collectedRewards & (1 << reward)) != 0;
        public LanternPuzzleSnapshot Clone() => (LanternPuzzleSnapshot)MemberwiseClone();
    }

    /// <summary>Framework-neutral, serial-authority state. Call on one authority thread.</summary>
    public sealed class LanternPuzzleModel
    {
        public const int Fuse = 0;
        public const int WireSpool = 1;
        private readonly int[] order;
        private readonly string puzzleId;
        private readonly string sequenceKey;
        private LanternPuzzleSnapshot current;
        public LanternPuzzleSnapshot Snapshot => current.Clone();

        public LanternPuzzleModel(string puzzleId, int[] correctSequence)
        {
            if (string.IsNullOrWhiteSpace(puzzleId)) throw new ArgumentException("A stable puzzle ID is required.", nameof(puzzleId));
            if (correctSequence == null || correctSequence.Length != 4) throw new ArgumentException("Use four unique symbols, 0 through 3.", nameof(correctSequence));
            int mask = 0;
            foreach (int symbol in correctSequence)
            {
                if (symbol < 0 || symbol > 3 || (mask & (1 << symbol)) != 0)
                    throw new ArgumentException("Use four unique symbols, 0 through 3.", nameof(correctSequence));
                mask |= 1 << symbol;
            }
            this.puzzleId = puzzleId;
            order = (int[])correctSequence.Clone();
            sequenceKey = string.Join(",", order);
            current = new LanternPuzzleSnapshot { puzzleId = puzzleId, sequenceKey = sequenceKey };
        }

        public LanternPuzzleOutcome Apply(LanternPuzzleRequest request)
        {
            if (request == null || !string.Equals(request.puzzleId, puzzleId, StringComparison.Ordinal)) return LanternPuzzleOutcome.Invalid;
            if (request.expectedRevision != current.revision) return LanternPuzzleOutcome.Stale;
            if (current.revision >= long.MaxValue - 1) return LanternPuzzleOutcome.Unavailable;
            if (request.kind == LanternPuzzleRequestKind.Switch)
            {
                if (request.value < 0 || request.value > 3) return LanternPuzzleOutcome.Invalid;
                if (current.solved) return LanternPuzzleOutcome.AlreadySolved;
                if (order[current.progress] != request.value)
                {
                    current.progress = 0;
                    return Commit(LanternPuzzleOutcome.WrongOrder);
                }
                current.progress++;
                current.solved = current.progress == 4;
                return Commit(current.solved ? LanternPuzzleOutcome.Solved : LanternPuzzleOutcome.Accepted);
            }
            if (request.kind == LanternPuzzleRequestKind.Reward)
            {
                if (request.value < 0 || request.value > 1) return LanternPuzzleOutcome.Invalid;
                if (!current.solved) return LanternPuzzleOutcome.Unavailable;
                if (current.HasReward(request.value)) return LanternPuzzleOutcome.AlreadyCollected;
                current.collectedRewards |= 1 << request.value;
                return Commit(LanternPuzzleOutcome.RewardCollected);
            }
            return LanternPuzzleOutcome.Invalid;
        }

        private LanternPuzzleOutcome Commit(LanternPuzzleOutcome outcome)
        {
            current.revision++;
            current.lastOutcome = outcome;
            return outcome;
        }

        public bool Validate(LanternPuzzleSnapshot candidate, out string error)
        {
            error = null;
            if (candidate == null) error = "Missing puzzle snapshot.";
            else if (candidate.schemaVersion != 1) error = "Unsupported puzzle save version.";
            else if (!string.Equals(candidate.puzzleId, puzzleId, StringComparison.Ordinal)) error = "Puzzle ID does not match.";
            else if (!string.Equals(candidate.sequenceKey, sequenceKey, StringComparison.Ordinal)) error = "Symbol sequence changed; migrate this save or start a new save slot.";
            else if (candidate.revision < 0 || candidate.revision >= long.MaxValue) error = "Invalid revision.";
            else if (candidate.progress < 0 || candidate.progress > 4 || candidate.solved != (candidate.progress == 4)) error = "Invalid sequence progress.";
            else if (candidate.collectedRewards < 0 || candidate.collectedRewards > 3 || (!candidate.solved && candidate.collectedRewards != 0)) error = "Invalid reward ledger.";
            else
            {
                int rewardCount = (candidate.HasReward(0) ? 1 : 0) + (candidate.HasReward(1) ? 1 : 0);
                if (candidate.revision < candidate.progress + rewardCount) error = "Revision precedes puzzle progress.";
                else if (candidate.revision == 0)
                {
                    if (candidate.progress != 0 || candidate.collectedRewards != 0 || candidate.lastOutcome != LanternPuzzleOutcome.None)
                        error = "Invalid initial state.";
                }
                else if (candidate.lastOutcome == LanternPuzzleOutcome.Accepted)
                {
                    if (candidate.progress < 1 || candidate.progress > 3 || candidate.collectedRewards != 0) error = "Invalid accepted-switch state.";
                }
                else if (candidate.lastOutcome == LanternPuzzleOutcome.WrongOrder)
                {
                    if (candidate.progress != 0 || candidate.collectedRewards != 0) error = "Invalid reset state.";
                }
                else if (candidate.lastOutcome == LanternPuzzleOutcome.Solved)
                {
                    if (!candidate.solved || candidate.collectedRewards != 0) error = "Invalid solved state.";
                }
                else if (candidate.lastOutcome == LanternPuzzleOutcome.RewardCollected)
                {
                    if (!candidate.solved || candidate.collectedRewards == 0) error = "Invalid collection state.";
                }
                else error = "Snapshot contains an outcome that cannot change persistent state.";
            }
            return error == null;
        }

        /// <summary>Only for a trusted, validated save, before accepting commands.</summary>
        public bool Restore(LanternPuzzleSnapshot candidate, out string error)
        {
            if (!Validate(candidate, out error)) return false;
            current = candidate.Clone();
            return true;
        }

        /// <summary>Only snapshots from the authenticated authority of the current session.</summary>
        public bool ApplyReplica(LanternPuzzleSnapshot candidate, out string error)
        {
            if (!Validate(candidate, out error)) return false;
            if (candidate.revision < current.revision) { error = "Outdated snapshot."; return false; }
            if (candidate.revision == current.revision)
            {
                bool equal = candidate.progress == current.progress && candidate.solved == current.solved &&
                    candidate.collectedRewards == current.collectedRewards && candidate.lastOutcome == current.lastOutcome;
                if (!equal) error = "Conflicting same-revision snapshot.";
                return equal;
            }
            if (current.solved && !candidate.solved) { error = "A solved puzzle cannot regress in the same session."; return false; }
            if ((candidate.collectedRewards & current.collectedRewards) != current.collectedRewards)
            { error = "Collected rewards cannot regress in the same session."; return false; }
            current = candidate.Clone();
            return true;
        }
    }
}
