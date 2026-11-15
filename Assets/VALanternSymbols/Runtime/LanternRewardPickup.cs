using UnityEngine;
using VALockedCabin;

namespace VALanternSymbols
{
    /// <summary>Physical F pickup into the shared quest ledger. Takes no hotbar/backpack slot.</summary>
    public sealed class LanternRewardPickup : CabinActionBehaviour
    {
        public LanternPuzzleState puzzle;
        [Range(0, 1)] public int rewardIndex;
        [Tooltip("Child visual only; keep this component's root active to receive snapshots.")]
        public GameObject visual;
        public Collider[] pickupColliders;
        public LanternCompartment compartment;
        public override bool CanInteract(CabinInteractor actor) => puzzle != null && puzzle.isActiveAndEnabled &&
            !puzzle.CommandsBlocked && puzzle.Snapshot != null && puzzle.Snapshot.solved && !puzzle.Snapshot.HasReward(rewardIndex) &&
            (compartment == null || compartment.IsOpen);
        public override string GetPrompt(CabinInteractor actor) => "[ F ] TAKE " + (rewardIndex == 0 ? "GENERATOR FUSE" : "WIRE SPOOL");
        public override void Interact(CabinInteractor actor) { if (CanInteract(actor)) puzzle.RequestReward(rewardIndex); }
        private void OnEnable() { if (puzzle != null) { puzzle.StateChanged += Refresh; Refresh(puzzle.Snapshot); } }
        private void Start() { if (puzzle != null) Refresh(puzzle.Snapshot); }
        private void OnDisable() { if (puzzle != null) puzzle.StateChanged -= Refresh; }
        private void Refresh(LanternPuzzleSnapshot snapshot)
        {
            bool present = snapshot != null && snapshot.solved && !snapshot.HasReward(rewardIndex);
            if (visual != null && visual != gameObject) visual.SetActive(present);
            if (pickupColliders != null) foreach (var collider in pickupColliders) if (collider != null) collider.enabled = present;
        }
    }
}
