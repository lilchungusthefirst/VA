using System;
using System.Collections.Generic;
using UnityEngine;
using VAGeneratorWiring;

namespace VARadioSignal
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-390)]
    public sealed class RadioPuzzleState : MonoBehaviour
    {
        public string puzzleId = "emergency-radio-01";
        public bool isAuthority = true;
        public GeneratorRadioPower powerGate;
        public RadioAction radioStation, antennaStation;
        [Header("Explicit Editor-only solo test")]
        [Tooltip("Set before Play. Allows one player to tune antenna, close it, then tune/transmit at the radio. Still requires real generator power, actual tuning and three seconds at 95% signal. Ignored in builds.")]
        public bool soloTesting;
        public event Action<RadioSnapshot> StateChanged;
        public event Action<RadioPlayer, RadioRequest> RequestRaised;
        public event Action<string, RadioResult> Feedback;
        // Transport must validate authoritative life, grounding, scene and pose for its registered remote actors.
        // The same nearest-hit station ray remains mandatory after this check.
        public Func<RadioPlayer, bool> ValidateRemoteActor;
        public bool LastChangeWasBaseline { get; private set; }
        public bool HasReplicaBaseline { get; private set; }
        public string LastError { get; private set; }
        private RadioModel model;
        private readonly Dictionary<string, RadioPlayer> actors = new Dictionary<string, RadioPlayer>();
        private readonly Dictionary<string, long> localSequences = new Dictionary<string, long>();
        public RadioSnapshot Snapshot { get { EnsureModel(); return model.Snapshot; } }
        public bool SoloTestMode => isAuthority && Application.isEditor && model != null && model.SoloTesting;
        private double Now => Time.timeAsDouble;

        private void Awake() => EnsureModel();
        private void EnsureModel()
        {
            if (model == null) model = new RadioModel(puzzleId, Guid.NewGuid().ToString("N"),
                isAuthority && Application.isEditor && soloTesting);
        }
        private void OnEnable()
        {
            EnsureModel();
            if (powerGate != null) powerGate.PowerChanged += PowerChanged;
        }
        private void Start() { if (isAuthority) PowerChanged(powerGate != null && powerGate.IsPowered); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FreshPlaySession()
        {
            foreach (var state in FindObjectsByType<RadioPuzzleState>(FindObjectsInactive.Include))
            {
                state.model = null; state.HasReplicaBaseline = false; state.localSequences.Clear();
                state.EnsureModel();
                if (state.isAuthority) state.model.SetPowered(state.powerGate != null && state.powerGate.IsPowered, state.Now);
                state.Publish(true);
            }
        }

        public void BeginOnlineAuthority()
        {
            isAuthority = true; soloTesting = false;
            model = new RadioModel(puzzleId, Guid.NewGuid().ToString("N"), false);
            localSequences.Clear(); HasReplicaBaseline = false;
            model.SetPowered(powerGate != null && powerGate.IsPowered, Now); Publish(true);
        }
        public bool Register(RadioPlayer actor)
        {
            if (actor == null || string.IsNullOrWhiteSpace(actor.actorId) || actor.actorId.Length > 128) return false;
            if (actors.TryGetValue(actor.actorId, out var existing) && existing != null && existing != actor)
            { Debug.LogError("Radio actor IDs must be unique and bound to authenticated connections.", actor); return false; }
            actors[actor.actorId] = actor;
            return true;
        }
        public void Unregister(RadioPlayer actor)
        {
            if (actor == null || !actors.TryGetValue(actor.actorId, out var registered) || registered != actor) return;
            if (isAuthority && model != null && model.ReleaseActor(actor.actorId)) Publish(false);
            actors.Remove(actor.actorId);
        }
        public void DisconnectActor(RadioPlayer actor) => Unregister(actor);

        private void PowerChanged(bool powered)
        {
            if (!isAuthority) return;
            EnsureModel();
            if (model.SetPowered(powered && powerGate != null && powerGate.IsPowered, Now)) Publish(false);
        }
        private void Update()
        {
            if (!isAuthority) return;
            EnsureModel();
            long before = model.Snapshot.revision;
            ValidateParticipants(); SyncPower(); model.Tick(Now);
            if (model.Snapshot.revision != before) Publish(false);
        }
        private void SyncPower()
        {
            // Read the real gate each authority tick/request, including a gate disabled or destroyed in flight.
            model.SetPowered(powerGate != null && powerGate.isActiveAndEnabled && powerGate.IsPowered, Now);
        }
        private void ValidateParticipants()
        {
            var s = model.Snapshot;
            if (s.phase >= RadioPhase.Rescue) return;
            if (s.radioActor.Length > 0 && (!actors.TryGetValue(s.radioActor, out var radio) || !ValidateWorldActor(radio, RadioStation.Radio)))
                model.ReleaseActor(s.radioActor);
            s = model.Snapshot;
            if (s.antennaActor.Length > 0 && (!actors.TryGetValue(s.antennaActor, out var antenna) || !ValidateWorldActor(antenna, RadioStation.Antenna)))
                model.ReleaseActor(s.antennaActor);
            s = model.Snapshot;
            if (SoloTestMode && s.antennaTunedBy.Length > 0 &&
                (!actors.TryGetValue(s.antennaTunedBy, out var retained) || !SoloActorAlive(retained)))
                model.ReleaseActor(s.antennaTunedBy);
        }
        private static bool SoloActorAlive(RadioPlayer actor)
        {
            // Walking/jumping between the stations is allowed. Death, despawn and disabled health are not.
            return actor != null && actor.localOwner && actor.isActiveAndEnabled && actor.interactor != null &&
                actor.interactor.gameplay != null && actor.interactor.gameplay.health != null &&
                actor.interactor.gameplay.health.isActiveAndEnabled && !actor.interactor.gameplay.health.IsUnconscious;
        }
        private bool ValidateWorldActor(RadioPlayer actor, RadioStation station)
        {
            if (actor == null || !actor.isActiveAndEnabled || Time.timeScale <= 0) return false;
            if (actor.localOwner ? !actor.AuthorityCanAct : ValidateRemoteActor == null || !ValidateRemoteActor(actor)) return false;
            var target = station == RadioStation.Radio ? radioStation : antennaStation;
            if (target == null || !target.isActiveAndEnabled || actor.interactor == null ||
                actor.gameObject.scene != gameObject.scene || target.gameObject.scene != gameObject.scene) return false;
            var seen = actor.interactor.FindTarget();
            return seen != null && seen.action == target;
        }

        public RadioResult Request(RadioPlayer actor, RadioCommandKind kind, RadioStation station, float delta = 0, float secondary = 0)
        {
            if (actor == null || !actor.localOwner || !actor.isActiveAndEnabled || !isActiveAndEnabled)
                return RadioResult.Unavailable;
            EnsureModel();
            if (!actors.TryGetValue(actor.actorId, out var registered) || registered != actor) return RadioResult.Unavailable;
            localSequences.TryGetValue(actor.actorId, out long sequence);
            if (sequence == long.MaxValue) return RadioResult.Unavailable;
            localSequences[actor.actorId] = ++sequence;
            var s = model.Snapshot;
            var request = new RadioRequest { puzzleId = puzzleId, sessionId = s.sessionId, expectedRevision = s.revision,
                sequence = sequence, kind = kind, station = station, delta = delta, secondary = secondary };
            if (isAuthority) return ApplyAuthenticatedRequest(request, actor);
            if (!HasReplicaBaseline || RequestRaised == null) return Report(actor.actorId, RadioResult.Unavailable);
            Report(actor.actorId, RadioResult.Pending);
            RequestRaised(actor, request);
            return RadioResult.Pending;
        }

        /// <summary>
        /// Call on the authority using the actor resolved from the authenticated connection, never from a supplied ID.
        /// The model deduplicates sequences. The transport must rate-limit, bind pose ownership and correlate replies.
        /// Tuning is a bounded relative request revalidated against CURRENT state, so partner heartbeats do not starve it.
        /// </summary>
        public RadioResult ApplyAuthenticatedRequest(RadioRequest request, RadioPlayer actor)
        {
            if (!isAuthority || !isActiveAndEnabled || actor == null ||
                !actors.TryGetValue(actor.actorId, out var registered) || registered != actor) return RadioResult.Unavailable;
            EnsureModel();
            if (request == null) return Report(actor.actorId, RadioResult.Invalid);
            long before = model.Snapshot.revision;
            ValidateParticipants(); SyncPower();
            RadioResult result;
            if (request.kind != RadioCommandKind.End && !ValidateWorldActor(actor, request.station)) result = RadioResult.Unavailable;
            else result = model.Apply(request, actor.actorId, Now);
            if (model.Snapshot.revision != before) Publish(false);
            return Report(actor.actorId, result);
        }

        /// <summary>Authenticate the world/session before delivering its first baseline. No previous event history replays.</summary>
        public bool BeginReplicaSession(string sessionId)
        {
            if (isAuthority || string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 128) return false;
            foreach (char character in sessionId) if (char.IsControl(character)) return false;
            // A reconnect to the same running world must not reuse sequence numbers already seen by its host.
            bool newSession = model == null || model.Snapshot.sessionId != sessionId;
            model = new RadioModel(puzzleId, sessionId); HasReplicaBaseline = false;
            if (newSession) localSequences.Clear();
            Publish(true); return true;
        }

        /// <summary>
        /// A newly created client reconnecting as an existing actor obtains its last accepted sequence from
        /// the authenticated host handshake. This advances its counter without replaying any action.
        /// </summary>
        public bool ResumeLocalRequestSequence(RadioPlayer actor, long lastAcceptedSequence)
        {
            if (isAuthority || actor == null || !actor.localOwner || lastAcceptedSequence < 0 ||
                !actors.TryGetValue(actor.actorId, out var registered) || registered != actor) return false;
            localSequences.TryGetValue(actor.actorId, out long current);
            localSequences[actor.actorId] = Math.Max(current, lastAcceptedSequence);
            return true;
        }
        public bool ApplyReplicaSnapshot(RadioSnapshot snapshot, bool continuousDelivery = false)
        {
            if (isAuthority) return false;
            EnsureModel();
            long before = model.Snapshot.revision;
            if (!model.ApplyReplica(snapshot, out string error)) { LastError = error; return false; }
            // Ordered transport updates can span authority ticks without being a reconnect baseline.
            bool baseline = !HasReplicaBaseline || (!continuousDelivery && snapshot.revision > before + 1);
            HasReplicaBaseline = true; LastError = null;
            if (baseline || snapshot.revision != before) Publish(baseline);
            return true;
        }
        public void ReceiveRequestOutcome(string actorId, RadioResult result)
        {
            // Outcomes never commit contact, play rescue, or advance the timeline. Only snapshots do.
            if (!isAuthority && result != RadioResult.Accepted) Report(actorId, result);
        }
        private RadioResult Report(string actorId, RadioResult result) { Feedback?.Invoke(actorId, result); return result; }
        private void Publish(bool baseline) { LastChangeWasBaseline = baseline; StateChanged?.Invoke(model.Snapshot); }
        private void OnDisable()
        {
            if (powerGate != null) powerGate.PowerChanged -= PowerChanged;
            if (!isAuthority || model == null) return;
            bool changed = false;
            foreach (var id in actors.Keys) changed |= model.ReleaseActor(id);
            if (changed) Publish(false);
        }
    }
}
