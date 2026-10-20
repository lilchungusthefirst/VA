using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class mvmt : MonoBehaviour
{
    private InputSystem_Actions controls;
    private Vector2 moveInput;
    private Rigidbody myRb;
    [SerializeField] public Transform  cam;
    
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
    public float sprintMultiplier = 1.5f;
    public bool IsRunning => isActiveAndEnabled && controls != null && moveInput.sqrMagnitude > 0.01f && (handsScript == null || !handsScript.IsClimbing) && (controls.Pbody.Sprint.IsPressed() || (Keyboard.current != null && Keyboard.current.rightShiftKey.isPressed));
    Vector3 movedir;
    //declaring variables
    void Awake()
    {
        myRb = GetComponent<Rigidbody>();
        xRotation = transform.localEulerAngles.y;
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
        if (controls != null)
        {
            controls.Disable();
        }
    }

    void Update()
    {
        Vector2 lookInput = controls.Pbody.Look.ReadValue<Vector2>();
        MouseX = lookInput.x * sens * Time.deltaTime;
        MouseY = lookInput.y * sens * Time.deltaTime;
        freelookxRotation += MouseX;
        freelookxRotation = Mathf.Clamp(freelookxRotation,-180f , 180);
        xRotation = Mathf.Repeat(xRotation + 180f, 360f) - 180f;
        yRotation = Mathf.Clamp(yRotation,-90f , 90f);
        //Debug.Log(HandsScript.wallcheck);
        bool climbing = handsScript != null && handsScript.IsClimbing;
        myRb.useGravity = !climbing;
        if (climbing) myRb.linearVelocity = Vector3.zero; 
        switch (climbing)
        {
        case true:
            Climbing();
            break;
        case false:
            Walking();
            break;
        }
        
    }

    void Jump()
    {
        Debug.Log("Jump pressed!");
    }
    void Climbing()
    {
        yRotation -= MouseY;
        cam.transform.localRotation = Quaternion.Euler(yRotation,freelookxRotation ,0f);
       // cam.transform.localRotation = Quaternion.Euler(yRotation,0f ,0f);
        movedir = new Vector3 (moveInput.x, moveInput.y * climbingSpeed, 0f);
        transform.Translate(movedir*(speed * Time.deltaTime));
        

    }
    void Walking()
    {
        xRotation += MouseX;
        yRotation -= MouseY;
        freelookxRotation = 0f ;
        transform.localRotation = Quaternion.Euler(0f,xRotation ,0f);
        cam.transform.localRotation = Quaternion.Euler(yRotation,0f ,0f);
        movedir = new Vector3 (moveInput.x, 0f, moveInput.y);
        transform.Translate(movedir*(speed * (IsRunning ? sprintMultiplier : 1f) * Time.deltaTime));
    }
<<<<<<< HEAD

    private void OnDestroy() { controls?.Dispose(); }

    void gravity()
    {
        // next up gravity script for more modulat falling 
    }
}
=======
}
>>>>>>> parent of 96f5196 (Add stamina UI and climbing regen)
