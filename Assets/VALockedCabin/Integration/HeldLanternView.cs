using UnityEngine;
using VAHealth;
using VAHotbar;
using VAInventoryDragDrop;

namespace VALockedCabin
{
    /// <summary>
    /// Local first-person presentation of the selected lantern. The existing hotbar owns
    /// pickup, selection, and inventory; this component never adds or removes an item.
    /// Enable only for the locally controlled player in a future multiplayer adapter.
    /// </summary>
    [DefaultExecutionOrder(350), DisallowMultipleComponent]
    [AddComponentMenu("VA/Locked Cabin/Held Lantern View")]
    public sealed class HeldLanternView : MonoBehaviour
    {
        public HotbarController hotbar;
        [Tooltip("The SAME item asset assigned to the world lantern's HotbarPickup.")]
        public item_behaviour lanternItem;
        [Tooltip("A visual-only prefab. If empty, lanternItem.handHeld is used.")]
        public GameObject heldVisualPrefab;
        [Tooltip("Authored right-hand anchor under the player's camera. Existing arms are untouched.")]
        public Transform handAnchor;
        public Camera playerCamera;
        public PlayerHealth health;
        public BackpackDragDrop backpack;
        public CabinInteractor cabinInteractor;
        public VAGameplayBridge puzzleBridge;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = Vector3.one;
        [Tooltip("Optional existing arms VISUAL root only, never the player or Hands controller.")]
        public Transform armsVisual;
        [Tooltip("Additive position offset in the arms parent's local space while the lantern is visible.")]
        public Vector3 heldArmsLocalOffset;

        public bool IsVisible => visualRoot != null && visualRoot.activeInHierarchy;
        public GameObject VisualInstance => visualInstance;

        private HotbarController subscribedHotbar;
        private PlayerHealth subscribedHealth;
        private GameObject visualRoot;
        private GameObject visualInstance;
        private GameObject instantiatedPrefab;
        private Light[] visualLights;
        private bool warned;
        private Transform posedArms;
        private Vector3 savedArmsLocalPosition;
        private bool armsPoseHeld;

        private void Awake()
        {
            if (playerCamera == null && hotbar != null) playerCamera = hotbar.playerCamera;
        }

        private void OnEnable()
        {
            BindEvents();
            Refresh();
        }

        private void BindEvents()
        {
            if (subscribedHotbar != hotbar)
            {
                if (subscribedHotbar != null) subscribedHotbar.Slots.Changed -= Refresh;
                subscribedHotbar = hotbar;
                // Changed covers selection, F pickup, consumption/removal, and committed
                // backpack drag/drop swaps. Reading SelectedItem avoids stale event data.
                if (subscribedHotbar != null) subscribedHotbar.Slots.Changed += Refresh;
            }
            if (subscribedHealth != health)
            {
                if (subscribedHealth != null) subscribedHealth.BecameUnconscious -= Hide;
                subscribedHealth = health;
                if (subscribedHealth != null) subscribedHealth.BecameUnconscious += Hide;
            }
        }

        private void LateUpdate()
        {
            // Menu and life-state changes are not slot changes. Evaluate after the book's
            // camera pose and other gameplay Updates, without touching player simulation.
            BindEvents();
            Refresh();
        }

        public void Refresh()
        {
            if (!ShouldShow()) { Hide(); return; }
            GameObject source = heldVisualPrefab != null ? heldVisualPrefab : lanternItem.handHeld;
            if (source == null || handAnchor == null)
            {
                Hide();
                if (!warned)
                {
                    Debug.LogWarning("Held lantern: assign the right-hand anchor and a visual prefab (or lanternItem.handHeld).", this);
                    warned = true;
                }
                return;
            }
            if (visualRoot == null || visualInstance == null || instantiatedPrefab != source)
                BuildVisual(source);
            if (visualRoot == null) return;
            ApplyArmsPose();
            if (visualRoot.transform.parent != handAnchor) visualRoot.transform.SetParent(handAnchor, false);
            visualRoot.transform.localPosition = localPosition;
            visualRoot.transform.localRotation = Quaternion.Euler(localEulerAngles);
            visualRoot.transform.localScale = localScale;
            if (!visualRoot.activeSelf)
            {
                foreach (Light lamp in visualLights) if (lamp != null) lamp.enabled = true;
                visualRoot.SetActive(true);
            }
        }

        private bool ShouldShow()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || hotbar == null ||
                !hotbar.isActiveAndEnabled || !hotbar.inputEnabled || lanternItem == null ||
                hotbar.SelectedItem != lanternItem || playerCamera == null || !playerCamera.isActiveAndEnabled)
                return false;
            if (hotbar.gameplayController != null && !hotbar.gameplayController.isActiveAndEnabled) return false;
            if (health != null && (!health.isActiveAndEnabled || health.IsUnconscious)) return false;
            if (backpack != null && backpack.IsOpen) return false;
            if (cabinInteractor != null && cabinInteractor.IsViewing) return false;
            if (puzzleBridge != null && puzzleBridge.IsHeld) return false;
            return true;
        }

        private void BuildVisual(GameObject source)
        {
            DestroyVisual();
            visualRoot = new GameObject("Held Lantern (Local Visual)");
            visualRoot.SetActive(false);
            visualRoot.transform.SetParent(handAnchor, false);
            // The inactive wrapper keeps a source prefab's active state from briefly
            // spawning a colliding or collectible object while its clone is prepared.
            visualInstance = Instantiate(source, visualRoot.transform, false);
            visualInstance.name = "Rusty Lantern In Hand";
            visualInstance.transform.localPosition = Vector3.zero;
            visualInstance.transform.localRotation = Quaternion.identity;
            visualInstance.transform.localScale = source.transform.localScale;
            foreach (Collider collider in visualInstance.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (Rigidbody body in visualInstance.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = false;
            }
            // This is a presentation copy, not a second world item or a new input owner.
            foreach (MonoBehaviour behaviour in visualInstance.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            foreach (Camera camera in visualInstance.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (AudioListener listener in visualInstance.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            foreach (AudioSource audio in visualInstance.GetComponentsInChildren<AudioSource>(true))
            { audio.playOnAwake = false; audio.Stop(); audio.enabled = false; }
            visualLights = visualInstance.GetComponentsInChildren<Light>(true);
            foreach (Light lamp in visualLights) lamp.enabled = true;
            visualInstance.SetActive(true);
            instantiatedPrefab = source;
            warned = false;
        }

        private void Hide()
        {
            RestoreArmsPose();
            if (visualRoot != null) visualRoot.SetActive(false);
        }

        private void ApplyArmsPose()
        {
            if (armsPoseHeld && posedArms != armsVisual) RestoreArmsPose();
            if (armsVisual == null) return;
            if (!armsPoseHeld)
            {
                posedArms = armsVisual;
                savedArmsLocalPosition = posedArms.localPosition;
                armsPoseHeld = true;
            }
            // Capture once per visible interval. Repeated refreshes and live offset tuning
            // are always relative to that original pose, never to an accumulated offset.
            posedArms.localPosition = savedArmsLocalPosition + heldArmsLocalOffset;
        }

        private void RestoreArmsPose()
        {
            if (!armsPoseHeld) return;
            if (posedArms != null) posedArms.localPosition = savedArmsLocalPosition;
            posedArms = null;
            armsPoseHeld = false;
        }

        private void DestroyVisual()
        {
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
                Destroy(visualRoot);
            }
            visualRoot = null;
            visualInstance = null;
            instantiatedPrefab = null;
            visualLights = null;
        }

        private void OnDisable()
        {
            if (subscribedHotbar != null) subscribedHotbar.Slots.Changed -= Refresh;
            if (subscribedHealth != null) subscribedHealth.BecameUnconscious -= Hide;
            subscribedHotbar = null;
            subscribedHealth = null;
            Hide();
        }

        private void OnDestroy() { RestoreArmsPose(); DestroyVisual(); }
    }
}
