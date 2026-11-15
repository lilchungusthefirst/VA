using UnityEngine;
using UnityEngine.Events;

namespace VALockedCabin
{
    [DisallowMultipleComponent]
    [AddComponentMenu("VA/Locked Cabin/Door View")]
    public sealed class CabinDoorView : MonoBehaviour
    {
        public CabinSharedState state;
        [Tooltip("Place this pivot on the hinge edge. The door mesh and collider are children.")]
        public Transform hinge;
        public Vector3 openEulerOffset = new Vector3(0f, 105f, 0f);
        [Min(0f)] public float duration = 1.2f;
        public AudioSource unlockAudio;
        public AudioClip unlockClip;
        [Tooltip("Local presentation only. Put shared rewards on the authority state change.")]
        public UnityEvent onUnlocked = new UnityEvent();

        private Quaternion closedRotation;
        private Quaternion startRotation;
        private Quaternion targetRotation;
        private float elapsed;
        private bool animating;
        private bool sawUnlocked;
        private CabinSharedState subscribedState;

        private void Awake()
        {
            if (hinge == null) hinge = transform;
            if (state == null) state = GetComponent<CabinSharedState>();
            closedRotation = hinge.localRotation;
        }

        private void OnEnable()
        {
            subscribedState = state;
            if (subscribedState == null) return;
            subscribedState.StateChanged += HandleState;
            // Re-enable and late-join reconstruct the world without replaying sound/rewards.
            sawUnlocked = subscribedState.IsUnlocked;
            animating = false;
            if (hinge != null) hinge.localRotation = sawUnlocked ? OpenRotation : closedRotation;
        }

        private Quaternion OpenRotation => closedRotation * Quaternion.Euler(openEulerOffset);

        private void HandleState(CabinSnapshot snapshot)
        {
            if (!snapshot.unlocked || sawUnlocked) return;
            sawUnlocked = true;
            if (hinge != null)
            {
                startRotation = hinge.localRotation;
                targetRotation = OpenRotation;
                elapsed = 0f;
                animating = duration > 0f;
                if (!animating) hinge.localRotation = targetRotation;
            }
            if (unlockAudio != null && unlockClip != null) unlockAudio.PlayOneShot(unlockClip);
            onUnlocked.Invoke();
        }

        private void Update()
        {
            if (!animating || hinge == null) return;
            elapsed += Time.deltaTime;
            float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            hinge.localRotation = Quaternion.Slerp(startRotation, targetRotation, t * t * (3f - 2f * t));
            if (t >= 1f) animating = false;
        }

        private void OnDisable()
        {
            if (subscribedState != null) subscribedState.StateChanged -= HandleState;
            subscribedState = null;
            animating = false;
        }
    }
}
