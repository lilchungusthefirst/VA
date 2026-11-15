using System;
using VAGeneratorWiring;

public static class GeneratorModelChecks
{
    private static int checks;
    private static void Check(bool value, string label)
    { checks++; if (!value) throw new Exception("FAILED: " + label); }
    private static GeneratorModel New() => new GeneratorModel("generator-01", "world-session-A");
    private static GeneratorRequest Request(GeneratorModel m, GeneratorCommandKind kind, int wire = 0, int terminal = 0)
    {
        var s = m.Snapshot;
        return new GeneratorRequest { puzzleId = s.puzzleId, sessionId = s.sessionId,
            expectedRevision = s.revision, kind = kind, wire = wire, terminal = terminal };
    }
    private static GeneratorResult Do(GeneratorModel m, GeneratorCommandKind kind, string actor = "P1", double t = 0,
        bool fuse = true, bool spool = true, int wire = 0, int terminal = 0)
        => m.Apply(Request(m, kind, wire, terminal), actor, t, fuse, spool);
    private static GeneratorModel Ready()
    {
        var m = New();
        Do(m, GeneratorCommandKind.InstallFuse); Do(m, GeneratorCommandKind.InstallSpool);
        Do(m, GeneratorCommandKind.Connect, wire: 0, terminal: 1);
        Do(m, GeneratorCommandKind.Connect, wire: 1, terminal: 2);
        Do(m, GeneratorCommandKind.Connect, wire: 2, terminal: 0);
        return m;
    }
    private static void HoldUntil(GeneratorModel m, double from, double until)
    { for (double t = from; t <= until; t += .5) Check(Do(m, GeneratorCommandKind.Heartbeat, t: t) == GeneratorResult.Accepted, "continuous heartbeat " + t); }

    public static int Main()
    {
        try
        {
            var m = New();
            Check(m.Snapshot.revision == 0 && !m.Snapshot.powered, "fresh world");
            Check(Do(m, GeneratorCommandKind.InstallFuse, fuse: false) == GeneratorResult.MissingParts, "fuse requires Puzzle2 ledger");
            Check(Do(m, GeneratorCommandKind.InstallSpool, spool: false) == GeneratorResult.MissingParts, "spool requires Puzzle2 ledger");
            Check(m.Snapshot.revision == 0, "failed installation no progress");
            Check(Do(m, GeneratorCommandKind.Connect, terminal: 1) == GeneratorResult.MissingParts, "wiring requires both parts");
            Check(Do(m, GeneratorCommandKind.InstallFuse) == GeneratorResult.Accepted, "install fuse");
            var r = m.Snapshot.revision;
            Check(Do(m, GeneratorCommandKind.InstallFuse) == GeneratorResult.AlreadyDone && m.Snapshot.revision == r, "fuse installation exactly once");
            Check(Do(m, GeneratorCommandKind.InstallSpool) == GeneratorResult.Accepted, "install spool");
            Check(Do(m, GeneratorCommandKind.Connect, wire: 0, terminal: 1) == GeneratorResult.Accepted, "red to B");
            Check(Do(m, GeneratorCommandKind.Connect, wire: 1, terminal: 1) == GeneratorResult.WrongWire, "incorrect wiring rejected");
            Check(m.Snapshot.connections[0] == -1 && m.Snapshot.connections[1] == -1 && m.Snapshot.connections[2] == -1, "wrong connection clears earlier progress");
            r = m.Snapshot.revision;
            Check(Do(m, GeneratorCommandKind.Connect, wire: -1) == GeneratorResult.Invalid && m.Snapshot.revision == r, "negative wire rejected");
            Check(Do(m, GeneratorCommandKind.Connect, wire: 0, terminal: 3) == GeneratorResult.Invalid, "terminal bounds rejected");
            Check(Do(m, GeneratorCommandKind.BeginHold) == GeneratorResult.NotReady, "lever gated by wiring");
            Check(Do(m, GeneratorCommandKind.Start, actor: "P2") == GeneratorResult.NotReady, "starter gated by wiring");
            m = Ready();
            Check(m.Snapshot.wiringComplete, "three correct wires complete");
            r = m.Snapshot.revision;
            Check(Do(m, GeneratorCommandKind.Connect, wire: 0, terminal: 0) == GeneratorResult.AlreadyDone && m.Snapshot.revision == r, "solved wiring permanent");
            var copy = m.Snapshot; copy.connections[0] = 0; copy.powered = true;
            Check(m.Snapshot.connections[0] == 1 && !m.Snapshot.powered, "snapshot defensive copies");

            Check(Do(m, GeneratorCommandKind.Start, actor: "P2") == GeneratorResult.NotReady, "start needs active holder");
            Check(Do(m, GeneratorCommandKind.BeginHold) == GeneratorResult.Accepted, "begin lever");
            Check(Do(m, GeneratorCommandKind.BeginHold, actor: "P2") == GeneratorResult.Busy, "lever exclusive");
            Check(Do(m, GeneratorCommandKind.Start) == GeneratorResult.NeedPartner, "one actor cannot perform both roles");
            Check(Do(m, GeneratorCommandKind.Start, actor: "P2") == GeneratorResult.HoldTooShort, "minimum hold enforced");
            Check(Do(m, GeneratorCommandKind.Heartbeat, actor: "P2", t: .1) == GeneratorResult.NotReady, "other actor cannot renew lease");
            HoldUntil(m, .5, 1.5);
            Check(Do(m, GeneratorCommandKind.Start, actor: "P2", t: 1.5) == GeneratorResult.Accepted, "partner starts after charge");
            Check(m.Snapshot.starting && !m.Snapshot.powered, "startup delay visible");
            Check(!m.Tick(1.6), "not powered before startup completes");
            HoldUntil(m, 2, 3);
            Check(m.Tick(3.5) && m.Snapshot.powered, "power latches after uninterrupted cooperative startup");
            Check(m.Snapshot.holderId == "" && !m.Snapshot.starting && m.Snapshot.starterId == "", "completion clears transient roles");
            r = m.Snapshot.revision;
            Check(!m.ReleaseActor("P1") && !m.Tick(100) && m.Snapshot.revision == r && m.Snapshot.powered, "latched power survives actors leaving");
            Check(Do(m, GeneratorCommandKind.Start, actor: "P2", t: 100) == GeneratorResult.AlreadyDone, "cannot start twice");

            var powered = m.Snapshot;
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold);
            Check(!m.Tick(.74) && m.Snapshot.holderId == "P1", "lease valid before expiry");
            Check(m.Tick(.75) && m.Snapshot.holderId == "", "missing heartbeat releases at expiry");
            Check(Do(m, GeneratorCommandKind.Heartbeat, t: 1) == GeneratorResult.NotReady, "expired hold cannot be revived by heartbeat");
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold); HoldUntil(m, .5, 1.5);
            Do(m, GeneratorCommandKind.Start, actor: "P2", t: 1.5);
            Check(m.Tick(5) && !m.Snapshot.powered && !m.Snapshot.starting, "time jump past lease cannot complete startup");
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold); HoldUntil(m, .5, 1.5);
            Do(m, GeneratorCommandKind.Start, actor: "P2", t: 1.5);
            Check(m.ReleaseActor("P1") && !m.Snapshot.starting && m.Snapshot.holderId == "", "holder death/disconnect aborts startup");
            Check(!m.Tick(50) && !m.Snapshot.powered && m.Snapshot.wiringComplete, "abort preserves repair for retry");
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold); HoldUntil(m, .5, 1.5);
            Do(m, GeneratorCommandKind.Start, actor: "P2", t: 1.5);
            Check(m.ReleaseActor("P2") && !m.Snapshot.starting && m.Snapshot.holderId == "P1", "starter death/disconnect aborts only startup");
            Check(!m.ReleaseActor("intruder"), "unrelated actor departure changes nothing");
            var keyup = Request(m, GeneratorCommandKind.EndHold); keyup.expectedRevision = 0;
            Check(m.Apply(keyup, "P1", 1.6, true, true) == GeneratorResult.Accepted && m.Snapshot.holderId == "", "stale release still clears own lever");

            m = Ready(); Do(m, GeneratorCommandKind.BeginHold);
            var delayedStart = Request(m, GeneratorCommandKind.Start);
            HoldUntil(m, .5, 1.5);
            Check(m.Apply(delayedStart, "P2", 1.5, true, true) == GeneratorResult.Accepted && m.Snapshot.starting,
                "network-delayed partner start survives multiple heartbeat revisions");
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold);
            delayedStart = Request(m, GeneratorCommandKind.Start);
            HoldUntil(m, .5, 1.5);
            Check(m.Apply(delayedStart, "P1", 1.5, true, true) == GeneratorResult.NeedPartner && !m.Snapshot.starting,
                "older revision start cannot bypass distinct-player rule");
            Check(m.Apply(delayedStart, "P2", 2.25, true, true) == GeneratorResult.NotReady && !m.Snapshot.starting,
                "older revision start rechecks expired holder");
            m = Ready(); Do(m, GeneratorCommandKind.BeginHold);
            delayedStart = Request(m, GeneratorCommandKind.Start);
            HoldUntil(m, .5, 1.5);
            m.ReleaseActor("P1");
            Check(m.Apply(delayedStart, "P2", 1.5, true, true) == GeneratorResult.NotReady && !m.Snapshot.starting,
                "older revision start cannot bypass removed holder");
            Do(m, GeneratorCommandKind.BeginHold, actor: "P3", t: 1.5);
            Check(m.Apply(delayedStart, "P2", 1.5, true, true) == GeneratorResult.HoldTooShort && !m.Snapshot.starting,
                "older revision start rechecks replacement holder charge time");
            var futureStart = Request(m, GeneratorCommandKind.Start); futureStart.expectedRevision++;
            Check(m.Apply(futureStart, "P2", 1.5, true, true) == GeneratorResult.Stale,
                "future revision start rejected");

            m = New(); var stale = Request(m, GeneratorCommandKind.InstallSpool);
            Do(m, GeneratorCommandKind.InstallFuse);
            Check(m.Apply(stale, "P1", 0, true, true) == GeneratorResult.Stale && !m.Snapshot.spoolInstalled, "stale mutation rejected");
            var future = Request(m, GeneratorCommandKind.Heartbeat); future.expectedRevision++;
            Check(m.Apply(future, "P1", 0, true, true) == GeneratorResult.Stale, "future maintenance revision rejected");
            var bad = Request(m, GeneratorCommandKind.InstallSpool); bad.sessionId = "old-world";
            Check(m.Apply(bad, "P1", 0, true, true) == GeneratorResult.Invalid, "cross-session requests rejected");
            bad = Request(m, GeneratorCommandKind.InstallSpool); bad.puzzleId = "other-puzzle";
            Check(m.Apply(bad, "P1", 0, true, true) == GeneratorResult.Invalid, "cross-puzzle requests rejected");
            Check(Do(m, GeneratorCommandKind.InstallSpool, actor: "") == GeneratorResult.Invalid, "missing actor rejected");
            Check(Do(m, GeneratorCommandKind.InstallSpool, t: double.NaN) == GeneratorResult.Invalid, "NaN request time rejected");
            Check(Do(m, GeneratorCommandKind.InstallSpool, t: double.PositiveInfinity) == GeneratorResult.Invalid, "infinite request time rejected");
            Check(!m.Tick(double.NaN) && !m.Tick(-1), "invalid tick time inert");
            Check(Do(m, GeneratorCommandKind.InstallSpool, t: 10) == GeneratorResult.Accepted, "forward authority clock");
            Check(Do(m, GeneratorCommandKind.Connect, t: 9, terminal: 1) == GeneratorResult.Invalid, "clock regression rejected");
            Check(!m.Tick(9), "tick regression inert");
            bad = Request(m, GeneratorCommandKind.Connect); bad.kind = (GeneratorCommandKind)99;
            Check(m.Apply(bad, "P1", 10, true, true) == GeneratorResult.Invalid, "unknown enum rejected");

            string error;
            var replica = New();
            Check(replica.ApplyReplica(powered, out error) && replica.Snapshot.powered, "late join receives completed state");
            Check(replica.ApplyReplica(powered, out error), "identical snapshot replay accepted");
            var conflict = powered.Copy(); conflict.powered = false;
            Check(!replica.ApplyReplica(conflict, out error) && error != null, "same revision conflict rejected");
            conflict.revision++;
            Check(!replica.ApplyReplica(conflict, out error), "newer permanent regression rejected");
            Check(!replica.ApplyReplica(Ready().Snapshot, out error), "old snapshot rejected");
            conflict = powered.Copy(); conflict.sessionId = "other";
            Check(!replica.ApplyReplica(conflict, out error), "other-session snapshot rejected");
            conflict = powered.Copy(); conflict.schemaVersion = 42;
            Check(!New().ApplyReplica(conflict, out error), "unknown schema rejected");
            conflict = powered.Copy(); conflict.connections[0] = 0;
            Check(!New().ApplyReplica(conflict, out error), "impossible wire snapshot rejected");
            conflict = powered.Copy(); conflict.connections = null;
            Check(!New().ApplyReplica(conflict, out error), "missing wire array rejected");
            conflict = powered.Copy(); conflict.fuseInstalled = false;
            Check(!New().ApplyReplica(conflict, out error), "powered snapshot missing fuse rejected");
            conflict = powered.Copy(); conflict.holdUntil = double.NaN;
            Check(!New().ApplyReplica(conflict, out error), "NaN snapshot time rejected");
            conflict = powered.Copy(); conflict.revision = 0;
            Check(!New().ApplyReplica(conflict, out error), "mutated revision zero rejected");
            replica = New(); var ready = Ready().Snapshot;
            Check(replica.ApplyReplica(ready, out error), "replica baseline wires complete");
            ready.connections[0] = -1;
            Check(replica.Snapshot.connections[0] == 1, "replica snapshots copied on input");
            conflict = replica.Snapshot; conflict.revision++; conflict.wiringComplete = false; conflict.connections = new[] {-1,-1,-1};
            Check(!replica.ApplyReplica(conflict, out error), "wiring cannot regress after completion");

            m = Ready(); Do(m, GeneratorCommandKind.BeginHold); HoldUntil(m, .5, 1.5);
            Do(m, GeneratorCommandKind.Start, actor: "P2", t: 1.5);
            var held = m.Snapshot;
            replica = New(); Check(replica.ApplyReplica(held, out error), "late join during startup");
            conflict = held.Copy(); conflict.starterId = conflict.holderId;
            Check(!New().ApplyReplica(conflict, out error), "forged same-player startup snapshot rejected");
            conflict = held.Copy(); conflict.holderId = "";
            Check(!New().ApplyReplica(conflict, out error), "orphaned startup snapshot rejected");
            conflict = held.Copy(); conflict.startAt = 1;
            Check(!New().ApplyReplica(conflict, out error), "premature startup snapshot rejected");
            var restored = New();
            Check(restored.Restore(held, out error) && restored.Snapshot.wiringComplete && restored.Snapshot.holderId == "" &&
                !restored.Snapshot.starting, "restore keeps repair, discards obsolete hold/clock");
            Check(!restored.Restore(powered, out error), "restore cannot overwrite an active world");
            restored = New();
            Check(restored.Restore(powered, out error) && restored.Snapshot.powered, "restore completed world");
            restored = New(); restored.Tick(0);
            Check(!restored.Restore(powered, out error), "restore must precede time advancement");
            Console.WriteLine("PASS: " + checks + " generator model assertions."); return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
