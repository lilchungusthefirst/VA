using UnityEngine;
using VALockedCabin;

namespace VAGeneratorWiring
{
    public enum GeneratorActionKind { InstallFuse, InstallSpool, Panel, SafetyLever, Start, Radio }
    public sealed class GeneratorAction : CabinActionBehaviour
    {
        public GeneratorPuzzleState puzzle;
        public GeneratorActionKind kind;
        public GeneratorRadioPower radioPower;
        private GeneratorPlayer Player(CabinInteractor actor)
        {
            if (actor == null) return null;
            foreach (var player in actor.GetComponentsInChildren<GeneratorPlayer>(true))
                if (player.interactor == actor && player.puzzle == puzzle && player.localOwner && player.isActiveAndEnabled) return player;
            return null;
        }
        public override bool CanInteract(CabinInteractor actor)
        {
            var p = Player(actor);
            return puzzle != null && puzzle.isActiveAndEnabled && p != null && !p.IsBusy &&
                (kind != GeneratorActionKind.Radio || radioPower != null);
        }
        public override string GetPrompt(CabinInteractor actor)
        {
            if (puzzle == null) return "GENERATOR CONNECTION MISSING";
            var s = puzzle.Snapshot;
            if (kind == GeneratorActionKind.Radio) return s.powered ? "RADIO POWER READY // PUZZLE 4" : "RADIO OFFLINE // REPAIR GENERATOR";
            if (s.powered) return "GENERATOR RUNNING // TOWER POWER RESTORED";
            if (puzzle.SoloTestMode)
            {
                if (kind == GeneratorActionKind.SafetyLever) return string.IsNullOrEmpty(s.holderId) ?
                    "[ F ] LATCH LEVER DOWN // SOLO TEST" : "[ F ] RELEASE LEVER // SOLO TEST";
                if (kind == GeneratorActionKind.Start) return s.starting ?
                    "ENGINE STARTING // STAY AT START BUTTON" : "[ F ] START GENERATOR // SOLO TEST";
            }
            switch (kind)
            {
                case GeneratorActionKind.InstallFuse: return s.fuseInstalled ? "FUSE INSTALLED" : "[ F ] INSTALL CAVE FUSE";
                case GeneratorActionKind.InstallSpool: return s.spoolInstalled ? "WIRE SPOOL INSTALLED" : "[ F ] INSTALL CAVE WIRE SPOOL";
                case GeneratorActionKind.Panel: return "[ F ] OPEN WIRING PANEL";
                case GeneratorActionKind.SafetyLever: return s.starting ? "KEEP HOLDING F UNTIL ENGINE STARTS" : "[ HOLD F ] SAFETY LEVER // PARTNER STARTS";
                default: return s.starting ? "ENGINE STARTING // BOTH STAY AT CONTROLS" : "[ F ] START // PARTNER MUST HOLD LEVER";
            }
        }
        public override void Interact(CabinInteractor actor)
        {
            var player = Player(actor);
            if (player == null || !CanInteract(actor)) return;
            switch (kind)
            {
                case GeneratorActionKind.Panel: player.OpenPanel(this); break;
                case GeneratorActionKind.SafetyLever: player.BeginSafetyHold(this); break;
                case GeneratorActionKind.InstallFuse: puzzle.Request(player, GeneratorCommandKind.InstallFuse); break;
                case GeneratorActionKind.InstallSpool: puzzle.Request(player, GeneratorCommandKind.InstallSpool); break;
                case GeneratorActionKind.Start: puzzle.Request(player, GeneratorCommandKind.Start); break;
                case GeneratorActionKind.Radio: break; // Power gate only; Puzzle 4 owns radio gameplay.
            }
        }
    }
}
