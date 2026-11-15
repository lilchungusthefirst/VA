using UnityEngine;

namespace VALockedCabin
{
    /// <summary>
    /// Frames the actual book in the world using the player's existing camera. No extra
    /// camera, listener, render target, screen text panel, or physics changes are needed.
    /// </summary>
    [DefaultExecutionOrder(250), DisallowMultipleComponent]
    public sealed class CabinBookView : MonoBehaviour
    {
        [Tooltip("An empty Transform facing the book's readable pages, clear of geometry.")]
        public Transform readViewPoint;
        [Range(10f, 100f)] public float fieldOfView = 38f;
        [Tooltip("Unique local quest book index: 0, 1, 2, or 3. -1 does not advance the checklist.")]
        public int clueIndex = -1;
        public bool IsViewing { get; private set; }

        private Camera viewingCamera;
        private Vector3 savedLocalPosition;
        private Quaternion savedLocalRotation;
        private float savedFieldOfView;

        public bool Begin(Camera camera)
        {
            if (IsViewing || !isActiveAndEnabled || readViewPoint == null ||
                !readViewPoint.gameObject.activeInHierarchy || camera == null || !camera.isActiveAndEnabled)
                return false;
            viewingCamera = camera;
            savedLocalPosition = camera.transform.localPosition;
            savedLocalRotation = camera.transform.localRotation;
            savedFieldOfView = camera.fieldOfView;
            IsViewing = true;
            ApplyPose();
            return true;
        }

        private void LateUpdate()
        {
            if (!IsViewing) return;
            if (viewingCamera == null || !viewingCamera.isActiveAndEnabled || readViewPoint == null ||
                !readViewPoint.gameObject.activeInHierarchy)
            { End(); return; }
            // mvmt still runs its normal Update/FixedUpdate for stamina and gravity.
            // Its input is held by VAGameplayBridge. Apply the reading pose after Update
            // so the movement controller's normal camera rotation does not overwrite it.
            ApplyPose();
        }

        private void ApplyPose()
        {
            viewingCamera.transform.SetPositionAndRotation(readViewPoint.position, readViewPoint.rotation);
            viewingCamera.fieldOfView = Mathf.Clamp(fieldOfView, 10f, 100f);
        }

        public void End()
        {
            if (!IsViewing) return;
            IsViewing = false;
            if (viewingCamera != null)
            {
                viewingCamera.transform.localPosition = savedLocalPosition;
                viewingCamera.transform.localRotation = savedLocalRotation;
                viewingCamera.fieldOfView = savedFieldOfView;
            }
            viewingCamera = null;
        }

        private void OnDisable() { End(); }
        private void OnDestroy() { End(); }
    }
}
