#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace VARadioSignal.Editor
{
    /// <summary>Deterministic model checks. These are not rendered Play Mode or connected transport tests.</summary>
    public static class RadioModelChecks
    {
        private sealed class Session
        {
            public readonly RadioModel model;
            public double now;
            private readonly Dictionary<string, long> sequences = new Dictionary<string, long>();
            public Session(bool solo = false) { model = new RadioModel("test-radio", "test-session", solo); }
            public RadioRequest Request(string actor, RadioCommandKind kind, RadioStation station, float delta = 0, float second = 0)
            {
                sequences.TryGetValue(actor, out long sequence); sequences[actor] = ++sequence;
                var s = model.Snapshot;
                return new RadioRequest { puzzleId = s.puzzleId, sessionId = s.sessionId, expectedRevision = s.revision,
                    sequence = sequence, kind = kind, station = station, delta = delta, secondary = second };
            }
            public RadioResult Do(string actor, RadioCommandKind kind, RadioStation station, float delta = 0, float second = 0)
                => model.Apply(Request(actor, kind, station, delta, second), actor, now);
            public void Antenna(string actor)
            {
                Check(Do(actor, RadioCommandKind.Begin, RadioStation.Antenna) == RadioResult.Accepted, "Begin antenna");
                while (model.Snapshot.yaw > RadioModel.TargetYaw)
                    Do(actor, RadioCommandKind.Tune, RadioStation.Antenna, -Math.Min(5, model.Snapshot.yaw - RadioModel.TargetYaw));
                while (model.Snapshot.elevation < RadioModel.TargetElevation)
                    Do(actor, RadioCommandKind.Tune, RadioStation.Antenna, 0, Math.Min(5, RadioModel.TargetElevation - model.Snapshot.elevation));
            }
            public void Radio(string actor)
            {
                Check(Do(actor, RadioCommandKind.Begin, RadioStation.Radio) == RadioResult.Accepted, "Begin radio");
                while (model.Snapshot.frequency < RadioModel.TargetFrequency)
                    Do(actor, RadioCommandKind.Tune, RadioStation.Radio, .25f);
            }
            public void Advance(float seconds, string radio = "B", string antenna = "A")
            {
                double end = now + seconds;
                while (now < end - .00001)
                {
                    now = Math.Min(end, now + .25);
                    if (radio != null) Do(radio, RadioCommandKind.Heartbeat, RadioStation.Radio);
                    if (antenna != null) Do(antenna, RadioCommandKind.Heartbeat, RadioStation.Antenna);
                    model.Tick(now);
                }
            }
            public void Ready()
            {
                model.SetPowered(true, now); Antenna("A"); Radio("B"); Advance(3.25f);
                Check(model.Snapshot.phase == RadioPhase.Contact, "Reach cooperative contact");
            }
        }
        private static int passed;
        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Radio model check failed: " + label);
            passed++;
        }

        public static string Run()
        {
            passed = 0;
            var off = new Session();
            Check(off.Do("A", RadioCommandKind.Begin, RadioStation.Radio) == RadioResult.NotPowered, "Real power gate");
            Check(off.model.Snapshot.signal == 0 && off.model.Snapshot.phase == RadioPhase.Searching, "No power cannot contact");
            var clone = off.model.Snapshot; clone.powered = true; clone.frequency = 124;
            Check(!off.model.Snapshot.powered && off.model.Snapshot.frequency == 119, "Snapshots are defensive copies");

            var cooperative = new Session(); cooperative.model.SetPowered(true, 0); cooperative.Antenna("A");
            Check(cooperative.Do("A", RadioCommandKind.Begin, RadioStation.Radio) == RadioResult.NeedPartner, "Distinct operators required");
            cooperative.Radio("B");
            Check(cooperative.model.Snapshot.signal == 1 && cooperative.model.Snapshot.stableSeconds == 0, "Tuning does not skip stable dwell");
            Check(cooperative.Do("B", RadioCommandKind.Transmit, RadioStation.Radio) == RadioResult.Unstable, "Early transmit rejected");
            cooperative.Advance(2.75f);
            Check(cooperative.model.Snapshot.phase == RadioPhase.Searching, "Three-second dwell enforced");
            cooperative.Advance(.5f);
            Check(cooperative.model.Snapshot.phase == RadioPhase.Contact, "Stable strong signal establishes contact");
            Check(cooperative.Do("A", RadioCommandKind.Transmit, RadioStation.Antenna) == RadioResult.NotReady, "Only radio operator transmits");
            Check(cooperative.Do("B", RadioCommandKind.Transmit, RadioStation.Radio) == RadioResult.Accepted, "Emergency transmit accepted");
            cooperative.Advance(2);
            cooperative.Do("A", RadioCommandKind.End, RadioStation.Antenna);
            Check(cooperative.model.Snapshot.phase == RadioPhase.Searching, "Partner leaving cancels transmission");

            var timeout = new Session(); timeout.Ready(); timeout.now += 2; timeout.model.Tick(timeout.now);
            Check(timeout.model.Snapshot.phase == RadioPhase.Searching && timeout.model.Snapshot.radioActor == "", "Missing heartbeat expires ownership and contact");

            var deadline = new Session(); deadline.Ready(); deadline.Do("B", RadioCommandKind.Transmit, RadioStation.Radio);
            deadline.Advance(3.75f); deadline.now += .25; deadline.model.SetPowered(false, deadline.now);
            Check(deadline.model.Snapshot.phase == RadioPhase.Searching && deadline.model.Snapshot.rescueSequence == 0, "Power off exactly at transmit deadline cannot commit rescue");

            var death = new Session(); death.Ready(); death.Do("B", RadioCommandKind.Transmit, RadioStation.Radio);
            death.model.ReleaseActor("A");
            Check(death.model.Snapshot.phase == RadioPhase.Searching && death.model.Snapshot.antennaTunedBy == "", "Disconnect/death invalidates participant and tuning ownership");

            var solo = new Session(true); solo.model.SetPowered(true, 0); solo.Antenna("A");
            solo.Do("A", RadioCommandKind.End, RadioStation.Antenna); solo.now = 20; solo.model.Tick(solo.now);
            Check(solo.model.Snapshot.antennaActor == "" && solo.model.Snapshot.antennaTunedBy == "A", "Solo normal close retains antenna setting");
            solo.Radio("A"); solo.Advance(3.25f, "A", null);
            Check(solo.model.Snapshot.phase == RadioPhase.Contact && solo.model.Snapshot.soloTesting, "Explicit solo sequential tuning succeeds");
            Check(solo.Do("A", RadioCommandKind.Transmit, RadioStation.Radio) == RadioResult.Accepted, "Solo transmission still needs contact");
            solo.Advance(4.25f, "A", null);
            Check(solo.model.Snapshot.phase == RadioPhase.Rescue && solo.model.Snapshot.rescueSequence == 1, "Transmission commits rescue once");
            Check(solo.Do("A", RadioCommandKind.Transmit, RadioStation.Radio) == RadioResult.AlreadyDone, "Repeated transmit cannot restart rescue");
            solo.model.SetPowered(false, solo.now); solo.Advance(22, null, null);
            Check(solo.model.Snapshot.phase == RadioPhase.Fading, "Committed rescue survives later power loss");
            solo.Advance(3, null, null);
            Check(solo.model.Snapshot.phase == RadioPhase.Complete && solo.model.Snapshot.rescueSequence == 1, "Fade reaches stable ending");
            var completeRevision = solo.model.Snapshot.revision;
            solo.Advance(15, null, null);
            Check(solo.model.Snapshot.revision == completeRevision, "Completed rescue never restarts or reticks");

            var untunedSolo = new Session(true); untunedSolo.model.SetPowered(true, 0); untunedSolo.Radio("A");
            untunedSolo.Advance(5, "A", null);
            Check(untunedSolo.model.Snapshot.phase == RadioPhase.Searching, "Solo flag does not bypass antenna");

            var stream = new Session(); stream.model.SetPowered(true, 0); stream.Do("A", RadioCommandKind.Begin, RadioStation.Radio);
            var once = stream.Request("A", RadioCommandKind.Tune, RadioStation.Radio, .05f);
            Check(stream.model.Apply(once, "A", 0) == RadioResult.Accepted, "First sequence applied");
            float frequency = stream.model.Snapshot.frequency;
            Check(stream.model.Apply(once, "A", 0) == RadioResult.Stale && stream.model.Snapshot.frequency == frequency, "Duplicate sequence cannot tune twice");
            var wrongSession = stream.Request("A", RadioCommandKind.Tune, RadioStation.Radio, .05f); wrongSession.sessionId = "old-session";
            Check(stream.model.Apply(wrongSession, "A", 0) == RadioResult.Invalid, "Old-session request rejected");
            var future = stream.Request("A", RadioCommandKind.Tune, RadioStation.Radio, .05f); future.expectedRevision += 100;
            Check(stream.model.Apply(future, "A", 0) == RadioResult.Stale, "Future revision rejected");
            Check(stream.Do("A", RadioCommandKind.Tune, RadioStation.Radio, float.NaN) == RadioResult.Invalid, "NaN tuning rejected");
            stream.Do("A", RadioCommandKind.Tune, RadioStation.Radio, 1000);
            Check(Math.Abs(stream.model.Snapshot.frequency - frequency - .25f) < .001, "Excess tuning is bounded");
            stream.now = 1; stream.model.Tick(1);
            Check(stream.model.Apply(stream.Request("A", RadioCommandKind.Heartbeat, RadioStation.Radio), "A", .5) == RadioResult.Invalid, "Clock regression rejected");
            Check(Math.Abs(RadioModel.CalculateSignal(121.5f, 35f, 22f) - 1) < .0001f &&
                RadioModel.CalculateSignal(121.55f, 35f, 22f) < .95f, "95 percent threshold requires correct frequency");
            Check(RadioModel.CalculateSignal(121.5f, 395f, 22f) == 1, "Heading wraps correctly");

            var replica = new RadioModel("test-radio", "test-session");
            Check(replica.ApplyReplica(solo.model.Snapshot, out string error), "Late-join completed baseline accepted: " + error);
            Check(replica.Snapshot.phase == RadioPhase.Complete && replica.Snapshot.rescueSequence == 1, "Late join receives current completion without historical commands");
            var conflict = solo.model.Snapshot; conflict.powered = true; conflict.signal = RadioModel.CalculateSignal(conflict.frequency, conflict.yaw, conflict.elevation);
            Check(!replica.ApplyReplica(conflict, out error), "Same-revision conflicting snapshot rejected");
            var old = solo.model.Snapshot; old.revision--;
            Check(!replica.ApplyReplica(old, out error), "Older snapshot rejected");
            var bad = solo.model.Snapshot; bad.revision++; bad.phaseSeconds = float.NaN;
            Check(!replica.ApplyReplica(bad, out error), "Invalid snapshot values rejected");
            var alien = solo.model.Snapshot; alien.sessionId = "previous-session";
            Check(!replica.ApplyReplica(alien, out error), "Snapshot from another session rejected");
            var rollback = solo.model.Snapshot; rollback.revision++; rollback.phase = RadioPhase.Rescue; rollback.phaseSeconds = 0;
            Check(!replica.ApplyReplica(rollback, out error), "Committed timeline regression rejected");
            return "PASS: " + passed + " deterministic radio model assertions. These checks do not claim rendered Play Mode or network transport coverage.";
        }
    }
}
#endif
