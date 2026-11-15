using System;
using UnityEngine;
using UnityEngine.Events;

namespace VAGeneratorWiring
{
    /// <summary>Puzzle 4's power prerequisite. It does not implement or bypass the radio puzzle.</summary>
    [DisallowMultipleComponent]
    public sealed class GeneratorRadioPower : MonoBehaviour
    {
        public GeneratorPuzzleState puzzle;
        [Tooltip("Optional Puzzle 4 interaction/input behaviours. Do not include this component or GeneratorAction.")]
        public Behaviour[] gatedBehaviours = Array.Empty<Behaviour>();
        public GameObject[] poweredIndicators = Array.Empty<GameObject>();
        public UnityEvent onPowerRestored = new UnityEvent();
        public UnityEvent onPowerLost = new UnityEvent();
        public event Action<bool> PowerChanged;
        public bool IsPowered { get; private set; }
        private bool initialized;

        private void OnEnable()
        {
            if (puzzle != null) puzzle.StateChanged += Refresh;
            Apply(puzzle != null && puzzle.Snapshot != null && puzzle.Snapshot.powered, true);
        }
        private void Start() { if (puzzle != null) Refresh(puzzle.Snapshot); }
        private void OnDisable() { if (puzzle != null) puzzle.StateChanged -= Refresh; }
        private void Refresh(GeneratorSnapshot snapshot)
        { Apply(snapshot != null && snapshot.powered, puzzle == null || puzzle.LastChangeWasBaseline); }
        private void Apply(bool powered, bool baseline)
        {
            bool changed = !initialized || powered != IsPowered;
            bool wasInitialized = initialized;
            initialized = true; IsPowered = powered;
            foreach (var behaviour in gatedBehaviours ?? Array.Empty<Behaviour>())
                if (behaviour != null && behaviour != this && !(behaviour is GeneratorAction)) behaviour.enabled = powered;
            foreach (var indicator in poweredIndicators ?? Array.Empty<GameObject>())
                if (indicator != null && indicator != gameObject && !transform.IsChildOf(indicator.transform)) indicator.SetActive(powered);
            if (!changed) return;
            // This event always publishes baseline power for a late-joining radio system.
            PowerChanged?.Invoke(powered);
            // Gameplay completion events are live transitions only, not load/join replays.
            if (!baseline && wasInitialized)
            { if (powered) onPowerRestored.Invoke(); else onPowerLost.Invoke(); }
        }
    }
}
