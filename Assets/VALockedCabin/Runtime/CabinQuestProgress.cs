using System;
using UnityEngine;

namespace VALockedCabin
{
    /// <summary>
    /// Local player's four-book checklist. Reading the same book again does not
    /// advance progress. The door objective observes the existing shared state.
    /// No transport or cross-session save is implied by the local read mask.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("VA/Locked Cabin/Quest Progress")]
    public sealed class CabinQuestProgress : MonoBehaviour
    {
        public const int BookCount = 4;
        [Tooltip("The same shared state used by the cabin door and lock.")]
        public CabinSharedState state;
        [SerializeField, HideInInspector] private int readMask;
        private CabinSharedState observedState;

        public event Action Changed;
        public int ReadMask => readMask & 15;
        public int BooksRead
        {
            get
            {
                int count = 0, mask = ReadMask;
                for (int i = 0; i < BookCount; i++) if ((mask & (1 << i)) != 0) count++;
                return count;
            }
        }
        public int BooksRemaining => BookCount - BooksRead;
        public bool AllBooksRead => ReadMask == 15;
        public bool CabinUnlocked => state != null && state.IsUnlocked;

        /// <returns>True only when index 0..3 is recorded for the first time.</returns>
        public bool RecordBook(int index)
        {
            if (index < 0 || index >= BookCount) return false;
            int bit = 1 << index;
            if ((ReadMask & bit) != 0) return false;
            readMask = ReadMask | bit;
            Changed?.Invoke();
            return true;
        }

        private void OnEnable()
        {
            ObserveState();
            Changed?.Invoke();
        }

        private void Update()
        {
            // Supports scene setup or a network adapter assigning the state after OnEnable.
            if (observedState == state) return;
            ObserveState();
            Changed?.Invoke();
        }

        private void ObserveState()
        {
            StopObserving();
            observedState = state;
            if (observedState != null) observedState.StateChanged += StateChanged;
        }

        private void StateChanged(CabinSnapshot snapshot) { Changed?.Invoke(); }
        private void StopObserving()
        {
            if (observedState != null) observedState.StateChanged -= StateChanged;
            observedState = null;
        }
        private void OnDisable() { StopObserving(); }
        private void OnDestroy() { StopObserving(); }
    }
}
