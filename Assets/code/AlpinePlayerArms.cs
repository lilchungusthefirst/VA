using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class AlpinePlayerArms : MonoBehaviour
{
    public Animator armsAnimator;
    public Hands climbing;
    public mvmt movement;
    public Transform armsMount;
    public Renderer[] axeRenderers;
    [Range(0f, 0.3f)] public float blendSeconds = 0.1f;
    public string CurrentAnimation { get; private set; } = "Idle_Loop";
    public string LastPickup { get; private set; }
    private bool nextPickupRight = true;
    private float pickupUntil;
    private float pickupRightLength = 2f, pickupLeftLength = 2f;
    private bool wasClimbing;

    private void Awake()
    {
        if (climbing == null) climbing = GetComponent<Hands>();
        if (movement == null) movement = GetComponent<mvmt>();
        if (armsAnimator == null) armsAnimator = GetComponentInChildren<Animator>();
        if (armsAnimator == null) { Debug.LogError("Alpine arms Animator is not assigned.", this); enabled = false; return; }
        armsAnimator.applyRootMotion = false;
        armsAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (armsAnimator.runtimeAnimatorController != null)
            foreach (AnimationClip clip in armsAnimator.runtimeAnimatorController.animationClips)
            {
                if (clip.name.EndsWith("Pickup_Right")) pickupRightLength = clip.length;
                if (clip.name.EndsWith("Pickup_Left")) pickupLeftLength = clip.length;
            }
    }
    private void OnEnable()
    {
        nextPickupRight = true;
        LastPickup = null;
        pickupUntil = 0f;
        wasClimbing = false;
        CurrentAnimation = "Idle_Loop";
        if (armsAnimator != null && armsAnimator.runtimeAnimatorController != null)
            armsAnimator.Play("Base Layer.Idle_Loop", 0, 0f);
        ShowAxes(false);
    }
    private void Update()
    {
        if (armsAnimator == null || armsAnimator.runtimeAnimatorController == null) return;
        bool isClimbing = climbing != null && climbing.IsClimbing;
        if (isClimbing)
        {
            pickupUntil = 0f;
            ChangeAnimation("Climb_Loop", true);
        }
        else
        {
            if (wasClimbing)
            {
                pickupUntil = 0f;
                ChangeAnimation(movement != null && movement.IsRunning ? "Run_Loop" : "Idle_Loop", true);
            }
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                string pickup = nextPickupRight ? "Pickup_Right" : "Pickup_Left";
                pickupUntil = Time.time + (nextPickupRight ? pickupRightLength : pickupLeftLength);
                nextPickupRight = !nextPickupRight;
                LastPickup = pickup;
                ChangeAnimation(pickup, false);
            }
            else if (Time.time >= pickupUntil)
                ChangeAnimation(movement != null && movement.IsRunning ? "Run_Loop" : "Idle_Loop", false);
        }
        ShowAxes(isClimbing);
        if (armsMount != null)
        {
            // Preserve the authored first-person framing while following the player's camera.
            Quaternion framing = Quaternion.Inverse(Quaternion.LookRotation(
                isClimbing ? new Vector3(0f, 0.03f, 1.16f) : new Vector3(0f, -0.16f, 1.16f), Vector3.up));
            armsMount.localRotation = framing;
            armsMount.localPosition = framing * new Vector3(0f, -1.58f, 0.16f);
        }
        wasClimbing = isClimbing;
    }
    private void ChangeAnimation(string state, bool immediate)
    {
        if (CurrentAnimation == state) return;
        CurrentAnimation = state;
        if (immediate) armsAnimator.Play("Base Layer." + state, 0, 0f);
        else armsAnimator.CrossFadeInFixedTime("Base Layer." + state, blendSeconds, 0, 0f);
    }
    private void ShowAxes(bool visible)
    {
        if (axeRenderers == null) return;
        foreach (Renderer item in axeRenderers) if (item != null) item.enabled = visible;
    }
    private void OnDisable() { pickupUntil = 0f; ShowAxes(false); }
}
