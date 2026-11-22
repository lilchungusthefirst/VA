using System;

namespace VAGeneratorWiring
{
    public enum GeneratorCommandKind { InstallFuse, InstallSpool, Connect, BeginHold, Heartbeat, EndHold, Start }
    public enum GeneratorResult
    {
        Accepted, AlreadyDone, MissingParts, WrongWire, NotReady, Busy, NeedPartner,
        HoldTooShort, Invalid, Stale, Unavailable, Pending
    }

    [Serializable]
    public sealed class GeneratorRequest
    {
        public string puzzleId, sessionId;
        public long expectedRevision;
        public GeneratorCommandKind kind;
        public int wire, terminal;
    }

    [Serializable]
    public sealed class GeneratorSnapshot
    {
        public int schemaVersion = 1;
        public string puzzleId, sessionId;
        public long revision;
        public bool fuseInstalled, spoolInstalled;
        public int[] connections = { -1, -1, -1 };
        public bool wiringComplete;
        public string holderId = "";
        public double holdSince, holdUntil;
        public bool starting;
        public double startAt;
        public bool powered;
        public string starterId = "";

        public GeneratorSnapshot Copy()
        {
            var result = (GeneratorSnapshot)MemberwiseClone();
            result.connections = connections == null ? null : (int[])connections.Clone();
            return result;
        }
    }

    /// <summary>
    /// Transport-independent world state. Invoke commands serially on the authority.
    /// actorId MUST be resolved by the transport from the authenticated connection;
    /// item flags MUST come from the authoritative Puzzle 2 quest ledger.
    /// </summary>
    public sealed class GeneratorModel
    {
        public const double MinimumHoldSeconds = 1.5;
        public const double HoldLeaseSeconds = .75;
        public const double StartupSeconds = 2;
        private static readonly int[] Solution = { 1, 2, 0 };
        private GeneratorSnapshot state;
        private double lastNow = -1;
        private bool replicaBaseline;
        private readonly bool soloTesting;
        public bool SoloTesting => soloTesting;
        public GeneratorSnapshot Snapshot => state.Copy();
        internal long Revision => state.revision;
        internal string HolderId => state.holderId;
        internal string StarterId => state.starterId;
        internal bool Starting => state.starting;

        public GeneratorModel(string puzzleId, string sessionId, bool soloTesting = false)
        {
            if (!ValidId(puzzleId) || !ValidId(sessionId))
                throw new ArgumentException("Puzzle and session IDs must contain 1-128 non-control characters.");
            this.soloTesting = soloTesting;
            state = new GeneratorSnapshot { puzzleId = puzzleId, sessionId = sessionId };
        }

        public GeneratorResult Apply(GeneratorRequest request, string actorId, double now, bool hasFuse, bool hasSpool)
        {
            if (request == null || request.puzzleId != state.puzzleId || request.sessionId != state.sessionId ||
                !ValidId(actorId) || !Finite(now) || now < 0 || now < lastNow ||
                !Enum.IsDefined(typeof(GeneratorCommandKind), request.kind) || request.expectedRevision < 0)
                return GeneratorResult.Invalid;
            Tick(now);
            // Lease maintenance tolerates older revisions so key-up cannot strand a lever.
            // Start also tolerates them: frequent heartbeat revisions must not make a
            // network-delayed partner's press unusable. Every startup gate is rechecked
            // below against CURRENT authority state; future revisions are never accepted.
            bool revalidateCurrent = request.kind == GeneratorCommandKind.Heartbeat ||
                request.kind == GeneratorCommandKind.EndHold || request.kind == GeneratorCommandKind.Start;
            if (request.expectedRevision > state.revision || (!revalidateCurrent && request.expectedRevision != state.revision))
                return GeneratorResult.Stale;
            if (state.powered) return GeneratorResult.AlreadyDone;
            switch (request.kind)
            {
                case GeneratorCommandKind.InstallFuse:
                    if (state.fuseInstalled) return GeneratorResult.AlreadyDone;
                    if (!hasFuse) return GeneratorResult.MissingParts;
                    state.fuseInstalled = true; Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.InstallSpool:
                    if (state.spoolInstalled) return GeneratorResult.AlreadyDone;
                    if (!hasSpool) return GeneratorResult.MissingParts;
                    state.spoolInstalled = true; Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.Connect:
                    if (!state.fuseInstalled || !state.spoolInstalled) return GeneratorResult.MissingParts;
                    if (request.wire < 0 || request.wire > 2 || request.terminal < 0 || request.terminal > 2)
                        return GeneratorResult.Invalid;
                    if (state.wiringComplete) return GeneratorResult.AlreadyDone;
                    if (Solution[request.wire] != request.terminal)
                    {
                        state.connections = new[] { -1, -1, -1 };
                        Commit(); return GeneratorResult.WrongWire;
                    }
                    if (state.connections[request.wire] == request.terminal) return GeneratorResult.AlreadyDone;
                    state.connections[request.wire] = request.terminal;
                    state.wiringComplete = Solved(state.connections);
                    Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.BeginHold:
                    if (!state.wiringComplete) return GeneratorResult.NotReady;
                    if (state.holderId.Length != 0)
                        return state.holderId == actorId ? GeneratorResult.AlreadyDone : GeneratorResult.Busy;
                    state.holderId = actorId; state.holdSince = now; state.holdUntil = now + HoldLeaseSeconds;
                    Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.Heartbeat:
                    if (state.holderId != actorId) return GeneratorResult.NotReady;
                    double nextExpiry = now + HoldLeaseSeconds;
                    if (nextExpiry <= state.holdUntil) return GeneratorResult.AlreadyDone;
                    state.holdUntil = nextExpiry; Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.EndHold:
                    if (state.holderId != actorId) return GeneratorResult.NotReady;
                    ClearHold(); CancelStartup(); Commit(); return GeneratorResult.Accepted;
                case GeneratorCommandKind.Start:
                    if (!state.wiringComplete || state.holderId.Length == 0) return GeneratorResult.NotReady;
                    if (!soloTesting && state.holderId == actorId) return GeneratorResult.NeedPartner;
                    if (state.starting) return GeneratorResult.AlreadyDone;
                    if (now - state.holdSince < MinimumHoldSeconds) return GeneratorResult.HoldTooShort;
                    state.starting = true; state.startAt = now; state.starterId = actorId;
                    Commit(); return GeneratorResult.Accepted;
                default: return GeneratorResult.Invalid;
            }
        }

        /// <summary>Authority time only. Solo testing explicitly latches the lever without heartbeat expiry.</summary>
        public bool Tick(double now)
        {
            if (!Finite(now) || now < 0 || now < lastNow) return false;
            lastNow = now;
            if (state.powered) return false;
            if (!soloTesting && state.holderId.Length != 0 && now >= state.holdUntil)
            {
                ClearHold(); CancelStartup(); Commit(); return true;
            }
            if (state.starting && now >= state.startAt + StartupSeconds)
            {
                state.powered = true; ClearHold(); CancelStartup(); Commit(); return true;
            }
            return false;
        }

        /// <summary>Call on authority for death, disconnect, scene change, range/LOS loss.</summary>
        public bool ReleaseActor(string actorId)
        {
            if (!ValidId(actorId) || state.powered) return false;
            bool changed = false;
            if (state.holderId == actorId) { ClearHold(); CancelStartup(); changed = true; }
            else if (state.starting && state.starterId == actorId) { CancelStartup(); changed = true; }
            if (changed) Commit();
            return changed;
        }

        /// <summary>
        /// Only trusted authority snapshots from this exact world/session may enter here.
        /// First baseline may skip history; subsequent states cannot undo permanent progress.
        /// Same-revision snapshots must be identical, including lease state.
        /// </summary>
        public bool ApplyReplica(GeneratorSnapshot snapshot, out string error)
        {
            if (!Validate(snapshot, out error)) return false;
            if (replicaBaseline && snapshot.revision < state.revision) { error = "Older snapshot."; return false; }
            if (replicaBaseline && snapshot.revision == state.revision)
            {
                if (!Same(state, snapshot)) { error = "Conflicting snapshot revision."; return false; }
                return true;
            }
            if (replicaBaseline && ((state.fuseInstalled && !snapshot.fuseInstalled) ||
                (state.spoolInstalled && !snapshot.spoolInstalled) || (state.wiringComplete && !snapshot.wiringComplete) ||
                (state.powered && !snapshot.powered))) { error = "Permanent progress regression."; return false; }
            state = snapshot.Copy(); replicaBaseline = true;
            return true;
        }

        /// <summary>
        /// Optional initial authority load, before any commands. Transient hold/startup state
        /// is discarded because old player connections and clocks are not valid after reload.
        /// Default game sessions do not call this method and always start fresh.
        /// </summary>
        public bool Restore(GeneratorSnapshot snapshot, out string error)
        {
            if (state.revision != 0 || replicaBaseline || lastNow >= 0) { error = "Restore must precede gameplay."; return false; }
            if (!Validate(snapshot, out error)) return false;
            state = snapshot.Copy(); ClearHold(); CancelStartup(); return true;
        }

        private bool Validate(GeneratorSnapshot s, out string error)
        {
            error = null;
            if (s == null || s.schemaVersion != 1 || s.puzzleId != state.puzzleId || s.sessionId != state.sessionId ||
                s.revision < 0 || s.connections == null || s.connections.Length != 3 || s.holderId == null || s.starterId == null ||
                !Finite(s.holdSince) || !Finite(s.holdUntil) || !Finite(s.startAt) || s.holdSince < 0 || s.holdUntil < 0 || s.startAt < 0)
            { error = "Invalid snapshot schema, identity, revision, or values."; return false; }
            bool anyConnection = false;
            for (int i = 0; i < 3; i++)
            {
                if (s.connections[i] != -1 && s.connections[i] != Solution[i]) { error = "Impossible wire state."; return false; }
                anyConnection |= s.connections[i] != -1;
            }
            if ((anyConnection && (!s.fuseInstalled || !s.spoolInstalled)) || s.wiringComplete != Solved(s.connections) ||
                (s.powered && (!s.wiringComplete || s.starting || s.holderId.Length != 0)))
            { error = "Impossible installed/wiring/power state."; return false; }
            if (s.holderId.Length == 0)
            {
                if (s.holdSince != 0 || s.holdUntil != 0 || s.starting)
                { error = "Lease without a holder."; return false; }
            }
            else if (!ValidId(s.holderId) || !s.wiringComplete || s.holdUntil <= s.holdSince)
            { error = "Invalid hold lease."; return false; }
            if (s.starting)
            {
                if (!ValidId(s.starterId) || (!soloTesting && s.starterId == s.holderId) || s.startAt < s.holdSince + MinimumHoldSeconds)
                { error = "Invalid cooperative startup."; return false; }
            }
            else if (s.startAt != 0 || s.starterId.Length != 0)
            { error = "Orphaned startup."; return false; }
            if (s.revision == 0 && (s.fuseInstalled || s.spoolInstalled || anyConnection || s.holderId.Length != 0 || s.powered))
            { error = "Mutated initial revision."; return false; }
            return true;
        }

        private static bool Same(GeneratorSnapshot a, GeneratorSnapshot b)
        {
            if (a.fuseInstalled != b.fuseInstalled || a.spoolInstalled != b.spoolInstalled || a.wiringComplete != b.wiringComplete ||
                a.holderId != b.holderId || a.holdSince != b.holdSince || a.holdUntil != b.holdUntil || a.starting != b.starting ||
                a.startAt != b.startAt || a.powered != b.powered || a.starterId != b.starterId) return false;
            for (int i = 0; i < 3; i++) if (a.connections[i] != b.connections[i]) return false;
            return true;
        }
        private static bool Solved(int[] values) => values[0] == 1 && values[1] == 2 && values[2] == 0;
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        private static bool ValidId(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 128) return false;
            foreach (char c in value) if (char.IsControl(c)) return false;
            return true;
        }
        private void ClearHold() { state.holderId = ""; state.holdSince = state.holdUntil = 0; }
        private void CancelStartup() { state.starting = false; state.startAt = 0; state.starterId = ""; }
        private void Commit()
        {
            if (state.revision == long.MaxValue) throw new InvalidOperationException("Generator revision exhausted; start a new session.");
            state.revision++;
        }
    }
}
