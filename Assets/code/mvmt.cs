using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class mvmt : MonoBehaviour
{
    private InputSystem_Actions controls;
    private Vector2 moveInput;
    private Rigidbody myRb;
    private CapsuleCollider myCollider;
    [SerializeField] public Transform cam;

    [Header("Camera settings")]
    public float sens = 4f;
    private float xRotation = 0f;
    private float yRotation = 0f;
    private float freelookxRotation = 0f;
    private float MouseX;
    private float MouseY;

    [Header("hand script")]
    public Hands handsScript;

    [Header("speeds of actions")]
    public float speed = 10f;
    public float climbingSpeed = 0.5f;
    public float sprintMultiplier = 1.6f;
    public float acceleration = 35f;
    public float airAcceleration = 5f;
    Vector3 movedir;

    [Header("jumping and gravity")]
    public float jumpHeight = 1.2f;
    public float gravity = 9.81f;
    public float maxFallSpeed = 53f;
    public LayerMask groundMask = ~0;
    public float groundCheckDistance = 0.12f;
    public float maxGroundAngle = 55f;
    private bool jumpRequested;
    private float groundIgnoreTime;
    private RaycastHit[] groundHits = new RaycastHit[32];

    [Header("stamina settings - amounts per second")]
    public float maxStamina = 100f;
    public float stamina = 100f;
    public float climbingStaminaCost = 12f;
    public float sprintStaminaCost = 18f;
    public float staminaRegen = 25f;
    public float recoveryDelay = 0.75f;
    public float exhaustionCooldown = 2.5f;
    private float restTime;

    [Header("current state - do not change")]
    [SerializeField] private bool exhausted;
    [SerializeField] private bool isGrounded;
    [SerializeField] private bool isClimbing;
    [SerializeField] private bool isSprinting;
    public bool IsExhausted => exhausted;
    public bool IsGrounded => isGrounded;
    public bool IsClimbing => isClimbing;
    public bool IsSprinting => isSprinting;
    public float StaminaPercent => Mathf.Clamp01(stamina / Mathf.Max(1f, maxStamina));

    //declaring variables
    void Awake()
    {
        myRb = GetComponent<Rigidbody>();
        myCollider = GetComponent<CapsuleCollider>();
        myRb.isKinematic = false;
        myRb.useGravity = false; // Gravity() applies it once, in the physics loop.
        myRb.constraints |= RigidbodyConstraints.FreezeRotation;
        myRb.interpolation = RigidbodyInterpolation.Interpolate;
        myRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        myRb.linearDamping = 0f;
        xRotation = transform.eulerAngles.y;
        if (cam == null)
        {
            Camera playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera != null) cam = playerCamera.transform;
        }
        if (handsScript == null) handsScript = GetComponentInChildren<Hands>();
        if (handsScript != null) handsScript.Player = transform;
        stamina = Mathf.Max(1f, maxStamina);
        Cursor.lockState = CursorLockMode.Locked;
        if (controls == null)
        {
            controls = new InputSystem_Actions();
            RegisterEvents();
        }
    }

    private void RegisterEvents()
    {
        // Subscribe to event callbacks
        controls.Pbody.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        controls.Pbody.Move.canceled += ctx => moveInput = Vector2.zero;
        controls.Pbody.Jump.performed += ctx => Jump();
    }

    void OnEnable()
    {
        if (controls == null)
        {
            controls = new InputSystem_Actions();
            RegisterEvents();
        }
        controls.Enable();
    }

    void OnDisable()
    {
        if (controls != null) controls.Disable();
        moveInput = Vector2.zero;
        jumpRequested = false;
        isClimbing = false;
        isSprinting = false;
        restTime = 0f;
        if (handsScript != null) handsScript.ReleaseWall();
        if (myRb != null) myRb.useGravity = true;
    }

    void OnDestroy()
    {
        if (controls != null) controls.Dispose();
    }

    void Update()
    {
        Vector2 lookInput = controls.Pbody.Look.ReadValue<Vector2>();
        MouseX = lookInput.x * sens * Time.deltaTime;
        MouseY = lookInput.y * sens * Time.deltaTime;
        yRotation = Mathf.Clamp(yRotation - MouseY, -90f, 90f);
        if (cam == null) return;
        switch (isClimbing)
        {
        case true:
            freelookxRotation = Mathf.Clamp(freelookxRotation + MouseX, -180f, 180f);
            cam.localRotation = Quaternion.Euler(yRotation, freelookxRotation, 0f);
            break;
        case false:
            // Keep the direction you looked towards when releasing the wall.
            xRotation = Mathf.Repeat(xRotation + freelookxRotation + MouseX + 180f, 360f) - 180f;
            freelookxRotation = 0f;
            cam.localRotation = Quaternion.Euler(yRotation, 0f, 0f);
            break;
        }
    }

    void FixedUpdate()
    {
        float delta = Time.fixedDeltaTime;
        myRb.useGravity = false;
        groundIgnoreTime = Mathf.Max(0f, groundIgnoreTime - delta);
        GroundCheck();
        bool wasClimbing = isClimbing;
        bool leftPressed = controls.Pbody.Left.IsPressed();
        isClimbing = handsScript != null && handsScript.isActiveAndEnabled &&
            handsScript.CheckWall(leftPressed, !exhausted && stamina > 0f);
        bool shiftPressed = controls.Pbody.Sprint.IsPressed() ||
            (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed));
        isSprinting = shiftPressed && moveInput.sqrMagnitude > 0.01f && isGrounded && !isClimbing && !exhausted;

        Stamina(delta);
        if (exhausted)
        {
            isClimbing = false;
            isSprinting = false;
            if (handsScript != null) handsScript.ReleaseWall();
        }

        if (wasClimbing && !isClimbing)
        {
            Vector3 velocity = myRb.linearVelocity;
            velocity.y = Mathf.Min(velocity.y, 0f);
            myRb.linearVelocity = velocity;
        }
        switch (isClimbing)
        {
        case true:
            Climbing();
            break;
        case false:
            Walking();
            if (jumpRequested && isGrounded && !exhausted)
            {
                Vector3 velocity = myRb.linearVelocity;
                velocity.y = Mathf.Sqrt(2f * Mathf.Max(0.1f, gravity) * Mathf.Max(0f, jumpHeight));
                myRb.linearVelocity = velocity;
                isGrounded = false;
                groundIgnoreTime = 0.15f;
                restTime = 0f;
            }
            Gravity();
            break;
        }
        jumpRequested = false;
        if (handsScript != null) handsScript.ShowStamina(stamina, maxStamina);
    }

    void Jump()
    {
        jumpRequested = true; // Apply the jump in FixedUpdate, once per press.
    }

    void Climbing()
    {
        Vector2 input = Vector2.ClampMagnitude(moveInput, 1f);
        Vector3 wallRight = Vector3.Cross(handsScript.WallNormal, Vector3.up).normalized;
        movedir = wallRight * input.x + Vector3.up * input.y;
        myRb.linearVelocity = movedir * (Mathf.Max(0f, speed) * Mathf.Max(0f, climbingSpeed));
    }

    void Walking()
    {
        Quaternion facing = Quaternion.Euler(0f, xRotation, 0f);
        myRb.MoveRotation(facing);
        Vector2 input = exhausted ? Vector2.zero : Vector2.ClampMagnitude(moveInput, 1f);
        movedir = facing * new Vector3(input.x, 0f, input.y);
        float currentSpeed = Mathf.Max(0f, speed) * (isSprinting ? Mathf.Max(1f, sprintMultiplier) : 1f);
        Vector3 velocity = myRb.linearVelocity;
        Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
        float currentAcceleration = isGrounded ? acceleration : airAcceleration;
        horizontal = Vector3.MoveTowards(horizontal, movedir * currentSpeed, Mathf.Max(0f, currentAcceleration) * Time.fixedDeltaTime);
        if (exhausted && isGrounded) horizontal = Vector3.zero;
        myRb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);
    }

    void Gravity()
    {
        Vector3 velocity = myRb.linearVelocity;
        velocity.y = Mathf.Max(velocity.y - Mathf.Max(0.1f, gravity) * Time.fixedDeltaTime, -Mathf.Max(1f, maxFallSpeed));
        myRb.linearVelocity = velocity;
    }

    void GroundCheck()
    {
        isGrounded = false;
        if (groundIgnoreTime > 0f || myRb.linearVelocity.y > 0.2f || !myCollider.enabled) return;
        Bounds bounds = myCollider.bounds;
        float radius = Mathf.Max(0.02f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f);
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + radius + 0.05f, bounds.center.z);
        int hits = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits,
            Mathf.Max(0.01f, groundCheckDistance) + 0.05f, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Collider hit = groundHits[i].collider;
            if (hit.attachedRigidbody == myRb || hit.transform.IsChildOf(transform)) continue;
            if (Vector3.Angle(groundHits[i].normal, Vector3.up) > maxGroundAngle) continue;
            isGrounded = true;
            break;
        }
    }

    void Stamina(float delta)
    {
        maxStamina = Mathf.Max(1f, maxStamina);
        float cost = isClimbing ? climbingStaminaCost : isSprinting ? sprintStaminaCost : 0f;
        Vector3 velocity = myRb.linearVelocity;
        bool standingStill = isGrounded && !isClimbing && moveInput.sqrMagnitude <= 0.01f &&
            new Vector2(velocity.x, velocity.z).sqrMagnitude < 0.01f && Mathf.Abs(velocity.y) < 0.5f;
        VAStamina.StaminaRules.Step(ref stamina, ref exhausted, ref restTime, delta,
            maxStamina, cost, standingStill, staminaRegen, recoveryDelay, exhaustionCooldown);
    }
}
