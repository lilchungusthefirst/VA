using System;
using UnityEngine;
using VALockedCabin;
using VAHealth;

namespace VALanternSymbols
{
    /// <summary>Called by the existing E owner. No new input polling, inventory, or movement code.</summary>
    [DefaultExecutionOrder(450), DisallowMultipleComponent]
    public sealed class LanternController : SelectedItemUseHandler
    {
        public HeldLanternView heldView;
        public LanternBeam beam;
        [Tooltip("Only the owning player's handler may use local input. Remote lights use replicated state.")]
        public bool localOwner = true;
        public bool initiallyOn;
        public bool IsOn { get; private set; }
        public bool IsEmitting => beam != null && beam.Emitting;
        public event Action<bool> EmissionChanged;
        private bool lastEmission;
        private GameObject observedVisual;
        private Light[] heldLights = Array.Empty<Light>();

        private void Awake() { IsOn = initiallyOn; }
        public override bool TryUseSelected(item_behaviour item)
        {
            if (!localOwner || heldView == null || item == null || item != heldView.lanternItem) return false;
            // A known lantern action is handled even when unavailable. Never fall through to consumption.
            if (CanUse()) { IsOn = !IsOn; RefreshLight(); }
            return true;
        }
        private bool CanUse() => isActiveAndEnabled && heldView != null && heldView.isActiveAndEnabled &&
            heldView.hotbar != null && heldView.hotbar.isActiveAndEnabled && heldView.hotbar.inputEnabled &&
            heldView.hotbar.SelectedItem == heldView.lanternItem &&
            (heldView.health == null || (heldView.health.isActiveAndEnabled && !heldView.health.IsUnconscious)) &&
            (heldView.backpack == null || !heldView.backpack.IsOpen) &&
            (heldView.cabinInteractor == null || !heldView.cabinInteractor.IsViewing) &&
            (heldView.puzzleBridge == null || !heldView.puzzleBridge.IsHeld) && Time.timeScale > 0;

        private void LateUpdate() { if (localOwner) RefreshLight(); }
        public void RefreshLight()
        {
            bool emitting = localOwner && CanUse() && heldView.IsVisible && IsOn;
            if (heldView != null && observedVisual != heldView.VisualInstance)
            {
                observedVisual = heldView.VisualInstance;
                heldLights = observedVisual != null ? observedVisual.GetComponentsInChildren<Light>(true) : Array.Empty<Light>();
            }
            // HeldLanternView owns its visual at order 350; finalize its light state before rendering.
            foreach (var lamp in heldLights) if (lamp != null) lamp.enabled = emitting;
            if (beam != null) beam.SetEmission(emitting);
            if (lastEmission != emitting) { lastEmission = emitting; EmissionChanged?.Invoke(emitting); }
        }

        /// <summary>For an authenticated remote-player adapter only; replicate pose separately.</summary>
        public void ApplyRemoteEmission(bool emitting)
        {
            if (localOwner || !isActiveAndEnabled) return;
            IsOn = emitting;
            if (beam != null) beam.SetEmission(emitting);
        }
        private void OnDisable()
        {
            foreach (var lamp in heldLights) if (lamp != null) lamp.enabled = false;
            if (beam != null) beam.SetEmission(false);
            if (lastEmission) { lastEmission = false; EmissionChanged?.Invoke(false); }
        }
    }
}
