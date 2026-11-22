using System;
using System.Collections.Generic;

namespace VARadioSignal
{
    public enum RadioStation { Radio, Antenna }
    public enum RadioPhase { Searching, Contact, Transmitting, Rescue, Fading, Complete }
    public enum RadioCommandKind { Begin, Tune, Heartbeat, End, Transmit }
    public enum RadioResult { Accepted, AlreadyDone, NotPowered, NotReady, Busy, NeedPartner, Unstable, Invalid, Stale, Unavailable, Pending }

    [Serializable]
    public sealed class RadioRequest
    {
        public string puzzleId, sessionId;
        public long expectedRevision, sequence;
        public RadioCommandKind kind;
        public RadioStation station;
        public float delta, secondary;
    }

    [Serializable]
    public sealed class RadioSnapshot
    {
        public int schemaVersion = 1;
        public string puzzleId, sessionId;
        public long revision;
        public bool powered, soloTesting;
        public RadioPhase phase;
        public float frequency = 119f, yaw = 170f, elevation = 5f, signal, stableSeconds, phaseSeconds;
        public string radioActor = "", antennaActor = "", radioTunedBy = "", antennaTunedBy = "";
        public double radioLeaseUntil, antennaLeaseUntil;
        public int rescueSequence;
        public RadioSnapshot Copy() => (RadioSnapshot)MemberwiseClone();
    }

    /// <summary>
    /// Serial authority-owned state. Identity comes from an authenticated actor registration, never the payload.
    /// All times are authority game time; request sequence numbers are monotonically increasing per session/actor.
    /// A rescue is committed exactly once after successful transmission and cannot be replayed by another request.
    /// </summary>
    public sealed class RadioModel
    {
        public const float TargetFrequency = 121.5f, TargetYaw = 35f, TargetElevation = 22f;
        public const float SignalThreshold = .95f, StableDuration = 3f, TransmissionDuration = 4f;
        public const float RescueDuration = 22f, FadeDuration = 3f;
        public const double LeaseDuration = 1.5;
        private RadioSnapshot state;
        private readonly Dictionary<string, long> sequences = new Dictionary<string, long>();
        private double lastNow = -1;
        private bool replicaBaseline;
        public bool SoloTesting => state.soloTesting;
        public RadioSnapshot Snapshot => state.Copy();
        // Primitive reads avoid defensive snapshot allocations in authority validation.
        // Public snapshots still copy state, preserving the transport boundary.
        internal long Revision => state.revision;
        internal RadioPhase Phase => state.phase;
        internal string RadioActor => state.radioActor;
        internal string AntennaActor => state.antennaActor;
        internal string AntennaTunedBy => state.antennaTunedBy;

        public RadioModel(string puzzleId, string sessionId, bool soloTesting = false)
        {
            if (!ValidId(puzzleId) || !ValidId(sessionId)) throw new ArgumentException("Invalid puzzle/session identity.");
            state = new RadioSnapshot { puzzleId = puzzleId, sessionId = sessionId, soloTesting = soloTesting };
        }

        public bool SetPowered(bool powered, double now)
        {
            if (!ValidTime(now)) return false;
            if (state.powered == powered) return false;
            state.powered = powered;
            if (!powered && state.phase < RadioPhase.Rescue)
            {
                ClearStation(RadioStation.Radio); ClearStation(RadioStation.Antenna);
                state.radioTunedBy = state.antennaTunedBy = "";
                ResetContact();
            }
            state.signal = CalculateSignal(state.frequency, state.yaw, state.elevation, powered);
            // Do not credit time spent before a power transition to a newly powered contact.
            // In particular an off event at transmission's boundary must cancel before rescue is committed.
            Tick(now);
            Commit(); return true;
        }

        public RadioResult Apply(RadioRequest request, string actorId, double now)
        {
            if (request == null || request.puzzleId != state.puzzleId || request.sessionId != state.sessionId ||
                !ValidId(actorId) || !ValidTime(now) || request.sequence <= 0 || request.expectedRevision < 0 ||
                !Enum.IsDefined(typeof(RadioCommandKind), request.kind) || !Enum.IsDefined(typeof(RadioStation), request.station) ||
                !Finite(request.delta) || !Finite(request.secondary)) return RadioResult.Invalid;
            if (request.expectedRevision > state.revision) return RadioResult.Stale;
            if (sequences.TryGetValue(actorId, out long seen) && request.sequence <= seen) return RadioResult.Stale;
            // Every accepted envelope consumes its sequence, including rejected gameplay actions.
            // Retransmission cannot mutate state twice. A caller retries with a fresh sequence.
            sequences[actorId] = request.sequence;
            Tick(now);
            if (request.kind == RadioCommandKind.End)
            {
                if (Actor(request.station) != actorId) return RadioResult.AlreadyDone;
                ClearStation(request.station);
                if (state.phase < RadioPhase.Rescue) ResetContact();
                Commit(); return RadioResult.Accepted;
            }
            if (state.phase >= RadioPhase.Rescue) return RadioResult.AlreadyDone;
            if (!state.powered) return RadioResult.NotPowered;
            switch (request.kind)
            {
                case RadioCommandKind.Begin:
                    if (state.phase == RadioPhase.Transmitting) return RadioResult.Busy;
                    if (!string.IsNullOrEmpty(Actor(request.station)))
                        return Actor(request.station) == actorId ? RadioResult.AlreadyDone : RadioResult.Busy;
                    var other = request.station == RadioStation.Radio ? RadioStation.Antenna : RadioStation.Radio;
                    if (!SoloTesting && Actor(other) == actorId) return RadioResult.NeedPartner;
                    SetActor(request.station, actorId, now + LeaseDuration);
                    Commit(); return RadioResult.Accepted;
                case RadioCommandKind.Heartbeat:
                    if (Actor(request.station) != actorId) return RadioResult.NotReady;
                    SetActor(request.station, actorId, now + LeaseDuration);
                    Commit(); return RadioResult.Accepted;
                case RadioCommandKind.Tune:
                    if (state.phase == RadioPhase.Transmitting) return RadioResult.Busy;
                    if (Actor(request.station) != actorId) return RadioResult.NotReady;
                    bool tuned;
                    if (request.station == RadioStation.Radio)
                    {
                        float next = Clamp((float)Math.Round((state.frequency + Clamp(request.delta, -.25f, .25f)) * 20f) / 20f, 118f, 124f);
                        tuned = Math.Abs(next - state.frequency) > .001f;
                        state.frequency = next;
                        if (tuned) state.radioTunedBy = actorId;
                    }
                    else
                    {
                        float nextYaw = Wrap(state.yaw + Clamp(request.delta, -5f, 5f));
                        float nextElevation = Clamp(state.elevation + Clamp(request.secondary, -5f, 5f), 0f, 60f);
                        tuned = Math.Abs(nextYaw - state.yaw) > .001f || Math.Abs(nextElevation - state.elevation) > .001f;
                        state.yaw = nextYaw; state.elevation = nextElevation;
                        if (tuned) state.antennaTunedBy = actorId;
                    }
                    SetActor(request.station, actorId, now + LeaseDuration);
                    state.signal = CalculateSignal(state.frequency, state.yaw, state.elevation, state.powered);
                    if (!Ready()) ResetContact();
                    Commit(); return tuned ? RadioResult.Accepted : RadioResult.AlreadyDone;
                case RadioCommandKind.Transmit:
                    if (request.station != RadioStation.Radio || state.radioActor != actorId) return RadioResult.NotReady;
                    if (state.phase == RadioPhase.Transmitting) return RadioResult.AlreadyDone;
                    if (!ParticipantsReady()) return SoloTesting ? RadioResult.NotReady : RadioResult.NeedPartner;
                    if (!Ready() || state.phase != RadioPhase.Contact || state.stableSeconds < StableDuration) return RadioResult.Unstable;
                    state.phase = RadioPhase.Transmitting; state.phaseSeconds = 0;
                    Commit(); return RadioResult.Accepted;
                default: return RadioResult.Invalid;
            }
        }

        public bool Tick(double now)
        {
            if (!ValidTime(now)) return false;
            float elapsed = lastNow < 0 ? 0f : (float)(now - lastNow);
            lastNow = now;
            if (state.phase == RadioPhase.Complete) return false;
            bool changed = false;
            if (state.phase < RadioPhase.Rescue)
            {
                if (state.radioActor.Length > 0 && now >= state.radioLeaseUntil) { ClearStation(RadioStation.Radio); changed = true; }
                if (state.antennaActor.Length > 0 && now >= state.antennaLeaseUntil) { ClearStation(RadioStation.Antenna); changed = true; }
                if (!Ready())
                {
                    changed |= state.phase != RadioPhase.Searching || state.stableSeconds != 0 || state.phaseSeconds != 0;
                    ResetContact();
                }
                else if (state.phase == RadioPhase.Transmitting)
                {
                    state.phaseSeconds += elapsed; changed |= elapsed > 0;
                    if (state.phaseSeconds >= TransmissionDuration)
                    {
                        // Commit rescue once. Subsequent time is presentation only and power/leases can no longer undo it.
                        state.phaseSeconds -= TransmissionDuration;
                        state.phase = RadioPhase.Rescue; state.rescueSequence = 1;
                        ClearStation(RadioStation.Radio); ClearStation(RadioStation.Antenna);
                    }
                }
                else
                {
                    float previous = state.stableSeconds;
                    state.stableSeconds = Math.Min(StableDuration, state.stableSeconds + elapsed);
                    if (state.stableSeconds >= StableDuration) state.phase = RadioPhase.Contact;
                    changed |= state.stableSeconds != previous;
                }
            }
            else { state.phaseSeconds += elapsed; changed |= elapsed > 0; }
            if (state.phase == RadioPhase.Rescue && state.phaseSeconds >= RescueDuration)
            { state.phaseSeconds -= RescueDuration; state.phase = RadioPhase.Fading; changed = true; }
            if (state.phase == RadioPhase.Fading && state.phaseSeconds >= FadeDuration)
            { state.phaseSeconds = FadeDuration; state.phase = RadioPhase.Complete; changed = true; }
            if (changed) Commit();
            return changed;
        }

        /// <summary>Death/disconnect invalidates even a retained solo antenna setting's ownership.</summary>
        public bool ReleaseActor(string actorId)
        {
            if (!ValidId(actorId) || state.phase >= RadioPhase.Rescue) return false;
            bool changed = false;
            if (state.radioActor == actorId) { ClearStation(RadioStation.Radio); changed = true; }
            if (state.antennaActor == actorId) { ClearStation(RadioStation.Antenna); changed = true; }
            if (state.radioTunedBy == actorId) { state.radioTunedBy = ""; changed = true; }
            if (state.antennaTunedBy == actorId) { state.antennaTunedBy = ""; changed = true; }
            if (changed) { ResetContact(); Commit(); }
            return changed;
        }

        public bool ApplyReplica(RadioSnapshot incoming, out string error)
        {
            if (!Validate(incoming, out error)) return false;
            if (replicaBaseline && incoming.revision < state.revision) { error = "Older snapshot."; return false; }
            if (replicaBaseline && incoming.revision == state.revision)
            {
                if (!Same(state, incoming)) { error = "Conflicting snapshot revision."; return false; }
                return true;
            }
            if (replicaBaseline && state.rescueSequence > incoming.rescueSequence)
            { error = "Rescue commitment cannot regress."; return false; }
            if (replicaBaseline && state.phase >= RadioPhase.Rescue && (incoming.phase < state.phase ||
                (incoming.phase == state.phase && incoming.phaseSeconds < state.phaseSeconds)))
            { error = "Rescue timeline cannot regress."; return false; }
            state = incoming.Copy(); replicaBaseline = true; return true;
        }

        private bool Validate(RadioSnapshot s, out string error)
        {
            error = null;
            if (s == null || s.schemaVersion != 1 || s.puzzleId != state.puzzleId || s.sessionId != state.sessionId || s.revision < 0 ||
                !Enum.IsDefined(typeof(RadioPhase), s.phase) || !Finite(s.frequency) || s.frequency < 118 || s.frequency > 124 ||
                !Finite(s.yaw) || s.yaw < 0 || s.yaw >= 360 || !Finite(s.elevation) || s.elevation < 0 || s.elevation > 60 ||
                !Finite(s.signal) || s.signal < 0 || s.signal > 1 || !Finite(s.stableSeconds) || s.stableSeconds < 0 || s.stableSeconds > StableDuration ||
                !Finite(s.phaseSeconds) || s.phaseSeconds < 0 || !Finite(s.radioLeaseUntil) || s.radioLeaseUntil < 0 ||
                !Finite(s.antennaLeaseUntil) || s.antennaLeaseUntil < 0 || !OptionalId(s.radioActor) || !OptionalId(s.antennaActor) ||
                !OptionalId(s.radioTunedBy) || !OptionalId(s.antennaTunedBy) || s.rescueSequence < 0 || s.rescueSequence > 1)
            { error = "Invalid radio schema, identity, revision, or values."; return false; }
            if (Math.Abs(s.signal - CalculateSignal(s.frequency, s.yaw, s.elevation, s.powered)) > .0001f ||
                (s.radioActor.Length == 0) != (s.radioLeaseUntil == 0) || (s.antennaActor.Length == 0) != (s.antennaLeaseUntil == 0) ||
                (!s.soloTesting && s.radioActor.Length > 0 && s.radioActor == s.antennaActor) ||
                (s.phase >= RadioPhase.Rescue) != (s.rescueSequence == 1) ||
                (s.phase >= RadioPhase.Rescue && (s.radioActor.Length > 0 || s.antennaActor.Length > 0)) ||
                (s.phase < RadioPhase.Rescue && !s.powered && (s.phase != RadioPhase.Searching || s.stableSeconds != 0 || s.radioActor.Length > 0 || s.antennaActor.Length > 0)) ||
                (s.phase == RadioPhase.Searching && s.phaseSeconds != 0) ||
                (s.phase == RadioPhase.Contact && (s.phaseSeconds != 0 || s.stableSeconds != StableDuration)) ||
                (s.phase == RadioPhase.Transmitting && (s.phaseSeconds >= TransmissionDuration || s.stableSeconds != StableDuration)) ||
                (s.phase == RadioPhase.Rescue && s.phaseSeconds >= RescueDuration) ||
                (s.phase == RadioPhase.Fading && s.phaseSeconds >= FadeDuration) ||
                (s.phase == RadioPhase.Complete && s.phaseSeconds != FadeDuration))
            { error = "Impossible radio state."; return false; }
            if ((s.phase == RadioPhase.Contact || s.phase == RadioPhase.Transmitting) &&
                (!s.powered || s.signal < SignalThreshold || !ParticipantsReady(s)))
            { error = "Contact without signal or cooperative operators."; return false; }
            if (s.phase < RadioPhase.Rescue && s.stableSeconds > 0 &&
                (!s.powered || s.signal < SignalThreshold || !ParticipantsReady(s)))
            { error = "Stability without signal or cooperative operators."; return false; }
            if (s.revision == 0 && (s.powered || s.phase != RadioPhase.Searching || s.frequency != 119f ||
                s.yaw != 170f || s.elevation != 5f || s.signal != 0 || s.stableSeconds != 0 || s.phaseSeconds != 0 ||
                s.radioActor.Length > 0 || s.antennaActor.Length > 0 || s.radioTunedBy.Length > 0 || s.antennaTunedBy.Length > 0))
            { error = "Mutated initial revision."; return false; }
            return true;
        }

        public static float CalculateSignal(float frequency, float yaw, float elevation, bool powered = true)
        {
            if (!powered || !Finite(frequency) || !Finite(yaw) || !Finite(elevation)) return 0f;
            float angle = Math.Abs(Wrap(yaw - TargetYaw + 180f) - 180f);
            return Math.Min(Clamp(1f - Math.Abs(frequency - TargetFrequency) / .6f, 0, 1),
                Math.Min(Clamp(1f - angle / 35f, 0, 1), Clamp(1f - Math.Abs(elevation - TargetElevation) / 25f, 0, 1)));
        }
        private bool ParticipantsReady() => ParticipantsReady(state);
        private static bool ParticipantsReady(RadioSnapshot s)
        {
            if (s.radioActor.Length == 0 || s.radioTunedBy != s.radioActor || s.antennaTunedBy.Length == 0) return false;
            if (s.soloTesting) return s.antennaTunedBy == s.radioActor;
            return s.antennaActor.Length > 0 && s.antennaActor != s.radioActor && s.antennaTunedBy == s.antennaActor;
        }
        private bool Ready() => state.powered && state.signal >= SignalThreshold && ParticipantsReady();
        private string Actor(RadioStation station) => station == RadioStation.Radio ? state.radioActor : state.antennaActor;
        private void SetActor(RadioStation station, string actor, double until)
        {
            if (station == RadioStation.Radio) { state.radioActor = actor; state.radioLeaseUntil = until; }
            else { state.antennaActor = actor; state.antennaLeaseUntil = until; }
        }
        private void ClearStation(RadioStation station) => SetActor(station, "", 0);
        private void ResetContact() { state.phase = RadioPhase.Searching; state.stableSeconds = state.phaseSeconds = 0; }
        private bool ValidTime(double now) => Finite(now) && now >= 0 && now >= lastNow;
        private static bool Same(RadioSnapshot a, RadioSnapshot b) => a.powered == b.powered && a.soloTesting == b.soloTesting &&
            a.phase == b.phase && a.frequency == b.frequency && a.yaw == b.yaw && a.elevation == b.elevation && a.signal == b.signal &&
            a.stableSeconds == b.stableSeconds && a.phaseSeconds == b.phaseSeconds && a.radioActor == b.radioActor &&
            a.antennaActor == b.antennaActor && a.radioTunedBy == b.radioTunedBy && a.antennaTunedBy == b.antennaTunedBy &&
            a.radioLeaseUntil == b.radioLeaseUntil && a.antennaLeaseUntil == b.antennaLeaseUntil && a.rescueSequence == b.rescueSequence;
        private static float Clamp(float value, float minimum, float maximum) => Math.Max(minimum, Math.Min(maximum, value));
        private static float Wrap(float angle) => (angle % 360f + 360f) % 360f;
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        private static bool OptionalId(string value) => value != null && (value.Length == 0 || ValidId(value));
        private static bool ValidId(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 128) return false;
            foreach (char c in value) if (char.IsControl(c)) return false;
            return true;
        }
        private void Commit()
        {
            if (state.revision == long.MaxValue) throw new InvalidOperationException("Radio revision exhausted. Start a new session.");
            state.revision++;
        }
    }
}
