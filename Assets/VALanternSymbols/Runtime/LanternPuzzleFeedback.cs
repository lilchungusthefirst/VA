using UnityEngine;

namespace VALanternSymbols
{
    public sealed class LanternPuzzleFeedback : MonoBehaviour
    {
        public LanternPuzzleState puzzle;
        public AudioSource audioSource;
        public AudioClip accepted, wrong, solved, collected;
        private void OnEnable() { if (puzzle != null) puzzle.Feedback += Play; }
        private void OnDisable() { if (puzzle != null) puzzle.Feedback -= Play; }
        private void Play(LanternPuzzleOutcome outcome)
        {
            if (audioSource == null) return;
            AudioClip clip = outcome == LanternPuzzleOutcome.Accepted ? accepted :
                outcome == LanternPuzzleOutcome.WrongOrder ? wrong :
                outcome == LanternPuzzleOutcome.Solved ? solved :
                outcome == LanternPuzzleOutcome.RewardCollected ? collected : null;
            if (clip != null) audioSource.PlayOneShot(clip);
        }
    }
}
