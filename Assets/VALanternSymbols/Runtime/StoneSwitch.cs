using UnityEngine;
using VALockedCabin;

namespace VALanternSymbols
{
    public sealed class StoneSwitch : CabinActionBehaviour
    {
        public LanternPuzzleState puzzle;
        [Range(0, 3)] public int symbolIndex;
        public Renderer indicator;
        public Material idleMaterial, pressedMaterial;
        public static readonly string[] SymbolNames = { "SUN", "PEAK", "RIVER", "MOON" };
        private float nextPress;
        public override bool CanInteract(CabinInteractor actor) => puzzle != null && puzzle.isActiveAndEnabled &&
            !puzzle.CommandsBlocked && puzzle.Snapshot != null && !puzzle.Snapshot.solved && symbolIndex >= 0 && symbolIndex < 4 && Time.unscaledTime >= nextPress;
        public override string GetPrompt(CabinInteractor actor) => puzzle != null && puzzle.Snapshot != null && puzzle.Snapshot.solved ?
            "SEAL OPEN" : "[ F ] PRESS " + SymbolNames[Mathf.Clamp(symbolIndex, 0, 3)];
        public override void Interact(CabinInteractor actor)
        {
            if (!CanInteract(actor)) return;
            nextPress = Time.unscaledTime + .2f;
            puzzle.RequestSwitch(symbolIndex);
        }
        private void OnEnable() { if (puzzle != null) { puzzle.StateChanged += Refresh; Refresh(puzzle.Snapshot); } }
        private void OnDisable() { if (puzzle != null) puzzle.StateChanged -= Refresh; }
        private void Start() { if (puzzle != null) Refresh(puzzle.Snapshot); }
        private void Refresh(LanternPuzzleSnapshot snapshot)
        {
            if (snapshot == null) return;
            bool pressed = false;
            for (int i = 0; i < snapshot.progress && i < puzzle.correctSequence.Length; i++)
                if (puzzle.correctSequence[i] == symbolIndex) pressed = true;
            if (indicator != null && idleMaterial != null && pressedMaterial != null)
                indicator.sharedMaterial = pressed ? pressedMaterial : idleMaterial;
        }
    }
}
