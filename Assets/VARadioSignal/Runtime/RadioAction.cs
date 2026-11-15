using UnityEngine;
using VALockedCabin;

namespace VARadioSignal
{
    // F is dispatched exclusively by the existing CabinInteractor.
    public sealed class RadioAction : CabinActionBehaviour
    {
        public RadioPuzzleState puzzle;
        public RadioStation station;
        private RadioPlayer Player(CabinInteractor actor)
        {
            if (actor == null) return null;
            foreach (var p in actor.GetComponentsInChildren<RadioPlayer>(true))
                if (p.interactor == actor && p.puzzle == puzzle && p.localOwner && p.isActiveAndEnabled) return p;
            return null;
        }
        public override bool CanInteract(CabinInteractor actor)
        {
            var p = Player(actor);
            return puzzle != null && puzzle.isActiveAndEnabled && p != null && !p.IsBusy &&
                puzzle.Snapshot.powered && puzzle.Snapshot.phase < RadioPhase.Transmitting;
        }
        public override string GetPrompt(CabinInteractor actor)
        {
            if (puzzle == null) return "RADIO CONNECTION UNAVAILABLE";
            var s = puzzle.Snapshot;
            if (!s.powered && s.phase < RadioPhase.Rescue) return "RADIO OFFLINE // REPAIR GENERATOR";
            if (s.phase >= RadioPhase.Rescue) return "RESCUE INBOUND // STAY AT THE TOWER";
            if (s.phase == RadioPhase.Transmitting) return "MAYDAY TRANSMITTING // HOLD POSITION";
            return station == RadioStation.Radio ? "[ F ] EMERGENCY RADIO // TUNE FREQUENCY" : "[ F ] ROOFTOP ANTENNA // ALIGN SIGNAL";
        }
        public override void Interact(CabinInteractor actor)
        { if (CanInteract(actor)) Player(actor).Open(this); }
    }
}
