using System;
using UnityEngine;

namespace VALanternSymbols
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-500)]
    public sealed class LanternPuzzleState : MonoBehaviour
    {
        public string puzzleId = "lantern-cave-01";
        public int[] correctSequence = { 0, 2, 1, 3 };
        [Tooltip("True only on the offline game or authoritative host/server. Set before enabling.")]
        public bool isAuthority = true;
        public event Action<LanternPuzzleSnapshot> StateChanged;
        public event Action<LanternPuzzleRequest> RequestRaised;
        /// <summary>Live outcome only. Loading and first replica snapshot do not replay sounds.</summary>
        public event Action<LanternPuzzleOutcome> Feedback;
        public string LastError { get; private set; }
        public bool LastChangeWasRestore { get; private set; }
        public bool HasReplicaBaseline { get; private set; }
        public bool CommandsBlocked { get; private set; }
        private LanternPuzzleModel model;
        private bool hasAcceptedCommands;
        public LanternPuzzleSnapshot Snapshot => EnsureModel() ? model.Snapshot : null;

        private void Awake() { EnsureModel(); }

        private bool EnsureModel()
        {
            if (model != null) return true;
            try { model = new LanternPuzzleModel(puzzleId, correctSequence); LastError = null; return true; }
            catch (ArgumentException exception) { LastError = exception.Message; Debug.LogError("Lantern puzzle: " + LastError, this); return false; }
        }

        public LanternPuzzleOutcome RequestSwitch(int symbol) => Request(LanternPuzzleRequestKind.Switch, symbol);
        public LanternPuzzleOutcome RequestReward(int reward) => Request(LanternPuzzleRequestKind.Reward, reward);

        private LanternPuzzleOutcome Request(LanternPuzzleRequestKind kind, int value)
        {
            if (!isActiveAndEnabled || CommandsBlocked || !EnsureModel()) return Report(LanternPuzzleOutcome.Unavailable);
            var request = new LanternPuzzleRequest { puzzleId = puzzleId, expectedRevision = model.Snapshot.revision, kind = kind, value = value };
            if (isAuthority) return ApplyRequest(request);
            if (!HasReplicaBaseline || RequestRaised == null) return Report(LanternPuzzleOutcome.Unavailable);
            // Report pending before dispatch: an in-process adapter may reply synchronously.
            Feedback?.Invoke(LanternPuzzleOutcome.Pending);
            RequestRaised(request);
            return LanternPuzzleOutcome.Pending;
        }

        /// <summary>
        /// Trusted authority boundary. The transport validates sender ownership, life, range,
        /// line of sight, request IDs and rate limits FIRST. Requests never trust a client actor ID.
        /// </summary>
        public LanternPuzzleOutcome ApplyRequest(LanternPuzzleRequest request)
        {
            if (!isAuthority || !isActiveAndEnabled || CommandsBlocked || !EnsureModel()) return Report(LanternPuzzleOutcome.Unavailable);
            long before = model.Snapshot.revision;
            LanternPuzzleOutcome outcome = model.Apply(request);
            if (model.Snapshot.revision != before)
            {
                hasAcceptedCommands = true;
                Publish(false);
            }
            return Report(outcome);
        }

        /// <summary>
        /// Transport reply after correlating/deduplicating its request ID. Success feedback
        /// comes from the authoritative snapshot, never from an acknowledgement alone.
        /// </summary>
        public bool ReceiveRequestOutcome(LanternPuzzleOutcome outcome)
        {
            if (isAuthority) return false;
            if (outcome != LanternPuzzleOutcome.Unavailable && outcome != LanternPuzzleOutcome.Invalid &&
                outcome != LanternPuzzleOutcome.Stale && outcome != LanternPuzzleOutcome.AlreadySolved &&
                outcome != LanternPuzzleOutcome.AlreadyCollected) return false;
            Report(outcome);
            return true;
        }

        private LanternPuzzleOutcome Report(LanternPuzzleOutcome outcome)
        { Feedback?.Invoke(outcome); return outcome; }

        public bool RestoreAuthority(LanternPuzzleSnapshot snapshot)
        {
            if (!isAuthority || hasAcceptedCommands || !EnsureModel()) { LastError = "Restore only on authority before gameplay commands."; return false; }
            if (!model.Restore(snapshot, out string error)) { LastError = error; return false; }
            LastError = null;
            Publish(true);
            return true;
        }

        public bool ApplyReplicaSnapshot(LanternPuzzleSnapshot snapshot)
        {
            if (isAuthority || !EnsureModel()) { LastError = "Replica snapshots cannot overwrite authority."; return false; }
            long before = model.Snapshot.revision;
            if (!model.ApplyReplica(snapshot, out string error)) { LastError = error; return false; }
            bool initial = !HasReplicaBaseline;
            HasReplicaBaseline = true;
            LastError = null;
            if (initial || snapshot.revision != before) Publish(initial);
            // A snapshot may skip multiple events. Only contiguous updates replay feedback.
            if (!initial && snapshot.revision == before + 1) Feedback?.Invoke(snapshot.lastOutcome);
            return true;
        }

        public void SetCommandsBlocked(bool blocked) { CommandsBlocked = blocked; }

        /// <summary>Explicit offline/new-session reset. Recreate replica sessions before reconnecting.</summary>
        public bool ResetAuthority()
        {
            if (!isAuthority) return false;
            model = null;
            hasAcceptedCommands = false;
            HasReplicaBaseline = false;
            if (!EnsureModel()) return false;
            Publish(true);
            return true;
        }

        private void Publish(bool restored)
        {
            LastChangeWasRestore = restored;
            StateChanged?.Invoke(model.Snapshot);
        }
    }
}
