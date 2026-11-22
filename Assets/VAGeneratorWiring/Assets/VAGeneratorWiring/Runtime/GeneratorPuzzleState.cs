using System;
using System.Collections.Generic;
using UnityEngine;
using VALanternSymbols;

namespace VAGeneratorWiring
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-400)]
    public sealed class GeneratorPuzzleState : MonoBehaviour
    {
        public string puzzleId = "generator-01";
        public bool isAuthority = true;
        [Header("Temporary solo testing")]
        [Tooltip("Set before Play. In the Unity Editor, F toggles a latched lever and the same player may start. Turn off for two-player testing. Ignored in builds.")]
        public bool soloTesting = true;
        public LanternPuzzleState lanternPuzzle;
        public GeneratorAction[] targets = Array.Empty<GeneratorAction>();
        public event Action<GeneratorSnapshot> StateChanged;
        public event Action<GeneratorPlayer, GeneratorRequest> RequestRaised;
        public event Action<string, GeneratorResult> Feedback;
        // Required for server-side remote actors, whose local-input mvmt/Interactor must be disabled.
        // The transport supplies authoritative life, grounded, climbing, scene and pose validation.
        public Func<GeneratorPlayer, bool> ValidateRemoteActor;
        public bool LastChangeWasBaseline { get; private set; }
        public bool HasReplicaBaseline { get; private set; }
        public string LastError { get; private set; }
        private GeneratorModel model;
        private readonly Dictionary<string, GeneratorPlayer> actors = new Dictionary<string, GeneratorPlayer>();
        public GeneratorSnapshot Snapshot { get { EnsureModel(); return model.Snapshot; } }
        public bool SoloTestMode => isAuthority && Application.isEditor && model != null && model.SoloTesting;
        private double Now => Time.timeAsDouble;

        private void Awake() { EnsureModel(); }
        private void EnsureModel()
        {
            if (model == null) model = new GeneratorModel(puzzleId, Guid.NewGuid().ToString("N"),
                isAuthority && Application.isEditor && soloTesting);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void FreshPlaySession()
        {
            foreach (var state in FindObjectsByType<GeneratorPuzzleState>(FindObjectsInactive.Include))
            {
                state.model = null;
                state.HasReplicaBaseline = false;
                state.EnsureModel();
                state.Publish(true);
            }
        }

        public void BeginOnlineAuthority()
        {
            isAuthority = true; soloTesting = false;
            model = new GeneratorModel(puzzleId, Guid.NewGuid().ToString("N"), false);
            HasReplicaBaseline = false; Publish(true);
        }
        public bool Register(GeneratorPlayer actor)
        {
            if (actor == null || string.IsNullOrWhiteSpace(actor.actorId)) return false;
            if (actors.TryGetValue(actor.actorId, out var existing) && existing != null && existing != actor)
            { Debug.LogError("Generator actor IDs must be unique. Bind them to authenticated connections.", actor); return false; }
            actors[actor.actorId] = actor;
            return true;
        }
        public void Unregister(GeneratorPlayer actor)
        {
            if (actor == null) return;
            if (actors.TryGetValue(actor.actorId, out var value) && value == actor)
            {
                if (isAuthority && model != null && model.ReleaseActor(actor.actorId)) Publish(false);
                actors.Remove(actor.actorId);
            }
        }

        private void Update()
        {
            if (!isAuthority) return;
            EnsureModel();
            ValidateParticipants();
            if (model.Tick(Now)) Publish(false);
        }

        private void ValidateParticipants()
        {
            var s = model.Snapshot;
            if (!string.IsNullOrEmpty(s.holderId) &&
                (!actors.TryGetValue(s.holderId, out var holder) || !ValidLeverHolder(holder)))
                if (model.ReleaseActor(s.holderId)) Publish(false);
            s = model.Snapshot;
            if (s.starting && (!actors.TryGetValue(s.starterId, out var starter) ||
                !ValidateWorldActor(starter, GeneratorCommandKind.Start)))
                if (model.ReleaseActor(s.starterId)) Publish(false);
        }

        public GeneratorResult Request(GeneratorPlayer actor, GeneratorCommandKind kind, int wire = -1, int terminal = -1)
        {
            if (actor == null || !actor.localOwner || !actor.isActiveAndEnabled || !isActiveAndEnabled)
                return GeneratorResult.Unavailable;
            EnsureModel();
            var s = model.Snapshot;
            var request = new GeneratorRequest { puzzleId = puzzleId, sessionId = s.sessionId,
                expectedRevision = s.revision, kind = kind, wire = wire, terminal = terminal };
            if (isAuthority) return ApplyAuthenticatedRequest(request, actor);
            if (!HasReplicaBaseline || RequestRaised == null) return Report(actor.actorId, GeneratorResult.Unavailable);
            Report(actor.actorId, GeneratorResult.Pending);
            RequestRaised(actor, request);
            return GeneratorResult.Pending;
        }

        // Transport boundary: resolve actor from authenticated connection, NEVER from payload data.
        // Transport must validate ownership/pose, deduplicate request IDs, rate limit, and correlate replies.
        public GeneratorResult ApplyAuthenticatedRequest(GeneratorRequest request, GeneratorPlayer actor)
        {
            if (!isAuthority || !isActiveAndEnabled || actor == null ||
                !actors.TryGetValue(actor.actorId, out var registered) || registered != actor)
                return GeneratorResult.Unavailable;
            EnsureModel();
            if (request == null) return Report(actor.actorId, GeneratorResult.Invalid);
            ValidateParticipants();
            if (request.kind != GeneratorCommandKind.EndHold && !ValidateWorldActor(actor, request.kind))
                return Report(actor.actorId, GeneratorResult.Unavailable);
            // Recheck the OTHER participant at the instant Start arrives, not only during Update.
            if (request.kind == GeneratorCommandKind.Start)
            {
                var current = model.Snapshot;
                if (!actors.TryGetValue(current.holderId ?? "", out var holder) ||
                    !ValidLeverHolder(holder))
                {
                    if (model.ReleaseActor(current.holderId)) Publish(false);
                    return Report(actor.actorId, GeneratorResult.NotReady);
                }
            }
            var rewards = lanternPuzzle != null && lanternPuzzle.isAuthority && !lanternPuzzle.CommandsBlocked
                ? lanternPuzzle.Snapshot : null;
            long before = model.Snapshot.revision;
            var result = model.Apply(request, actor.actorId, Now,
                rewards != null && rewards.HasReward(LanternPuzzleModel.Fuse),
                rewards != null && rewards.HasReward(LanternPuzzleModel.WireSpool));
            if (model.Snapshot.revision != before) Publish(false);
            return Report(actor.actorId, result);
        }

        private bool ValidateWorldActor(GeneratorPlayer actor, GeneratorCommandKind kind)
        {
            if (actor == null || !actor.isActiveAndEnabled || Time.timeScale <= 0) return false;
            if (actor.localOwner ? !actor.AuthorityCanAct :
                (ValidateRemoteActor == null || !ValidateRemoteActor(actor))) return false;
            var action = FindAction(kind);
            if (action == null || !action.isActiveAndEnabled || actor.interactor == null) return false;
            // The existing eye-origin, nearest-hit ray includes walls and skips own colliders.
            var seen = actor.interactor.FindTarget();
            return seen != null && seen.action == action;
        }

        private bool ValidLeverHolder(GeneratorPlayer actor)
        {
            if (!SoloTestMode) return ValidateWorldActor(actor, GeneratorCommandKind.Heartbeat);
            // A latched test lever allows walking/jumping away; death/despawn still releases it.
            return actor != null && actor.localOwner && actor.isActiveAndEnabled &&
                actor.interactor != null && actor.interactor.gameplay != null &&
                actor.interactor.gameplay.health != null && actor.interactor.gameplay.health.isActiveAndEnabled &&
                !actor.interactor.gameplay.health.IsUnconscious;
        }

        public GeneratorAction FindAction(GeneratorCommandKind kind)
        {
            var wanted = kind == GeneratorCommandKind.InstallFuse ? GeneratorActionKind.InstallFuse :
                kind == GeneratorCommandKind.InstallSpool ? GeneratorActionKind.InstallSpool :
                kind == GeneratorCommandKind.Connect ? GeneratorActionKind.Panel :
                kind == GeneratorCommandKind.Start ? GeneratorActionKind.Start : GeneratorActionKind.SafetyLever;
            foreach (var target in targets) if (target != null && target.kind == wanted) return target;
            return null;
        }

        // Call once on an authenticated join/reconnect BEFORE the baseline from the new session.
        public bool BeginReplicaSession(string sessionId)
        {
            if (isAuthority || string.IsNullOrWhiteSpace(sessionId)) return false;
            model = new GeneratorModel(puzzleId, sessionId);
            HasReplicaBaseline = false;
            Publish(true);
            return true;
        }
        public bool ApplyReplicaSnapshot(GeneratorSnapshot snapshot, bool continuousDelivery = false)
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
        public void ReceiveRequestOutcome(string actorId, GeneratorResult result)
        {
            // Acknowledgements never commit state or trigger power; snapshots alone do that.
            if (!isAuthority && result != GeneratorResult.Accepted)
                Report(actorId, result);
        }
        public void DisconnectActor(GeneratorPlayer actor) { Unregister(actor); }
        private GeneratorResult Report(string actor, GeneratorResult result)
        { Feedback?.Invoke(actor, result); return result; }
        private void Publish(bool baseline)
        { LastChangeWasBaseline = baseline; StateChanged?.Invoke(model.Snapshot); }
        private void OnDisable()
        {
            if (isAuthority && model != null)
            {
                var s = model.Snapshot;
                if (model.ReleaseActor(s.holderId)) Publish(false);
            }
        }
    }
}
