using UnityEngine;

namespace VALanternSymbols
{
    public sealed class LanternCompartment : MonoBehaviour
    {
        public LanternPuzzleState puzzle;
        public Transform door;
        public Vector3 openOffset = new Vector3(0, 1.5f, 0);
        [Min(.01f)] public float duration = 1.2f;
        public bool IsOpen => amount >= .999f;
        private Vector3 closedPosition;
        private float amount;
        private bool initialized;
        private void Awake() { if (door != null) closedPosition = door.localPosition; }
        private void Start()
        {
            if (door == null || puzzle == null || puzzle.Snapshot == null) return;
            amount = puzzle.Snapshot.solved ? 1 : 0;
            initialized = true;
            Apply();
        }
        private void Update()
        {
            if (!initialized || door == null || puzzle == null || puzzle.Snapshot == null) return;
            float target = puzzle.Snapshot.solved ? 1 : 0;
            if (puzzle.LastChangeWasRestore) amount = target;
            else amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(.01f, duration));
            Apply();
        }
        private void Apply() { door.localPosition = closedPosition + openOffset * Mathf.SmoothStep(0, 1, amount); }
    }
}
