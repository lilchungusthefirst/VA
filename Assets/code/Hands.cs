<<<<<<< HEAD
=======

using Unity.VisualScripting;
>>>>>>> parent of 96f5196 (Add stamina UI and climbing regen)
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class Hands : MonoBehaviour
{
<<<<<<< HEAD
    [SerializeField] public Transform hands;
    [SerializeField] public Transform Player;
=======
    private InputSystem_Actions controls;
    [SerializeField]public Transform obj;
    [SerializeField]public Transform Player;
    [Header("hand materials")]
>>>>>>> parent of 96f5196 (Add stamina UI and climbing regen)
    public Material hand_active;
    public Material hand_inactive;
    [Header("Wall detection")]
    public float distance = 1.5f;
    public float sphere_radius = 0.5f;
    public LayerMask wallmask;
    public float climbSpeed;
    public float maxwallLookAngle;
<<<<<<< HEAD
    [Header("Stamina (units per second)")]
    public float stamina = 100f;
    public float staminaRegen = 60f;
    public float maximumStamina = 100f;
    public float climbStaminaCost = 15f;
    [Range(0f, 1f)] public float restartStaminaFraction = 0.25f;
    [Header("UI")]
    public Image Stamina_full;
    public bool wallcheck;
    public bool IsClimbing => isActiveAndEnabled && wallcheck;
    public bool IsExhausted { get; private set; }
    public RaycastHit WallHit { get; private set; }
    private InputAction climbInput;
    private bool requireRelease;

    private void Awake()
=======
    public float stamina = 100.0f;
    public float staminaRegen = 1;
    private float max_stamina = 100.0f;
    private float climbStaminaCost = 0.05f;
    private float wallLookAngle;
    
    
    public bool wallcheck ;
    private RaycastHit wallHit;
    
    
    
    void Awake()
>>>>>>> parent of 96f5196 (Add stamina UI and climbing regen)
    {
        if (Player == null) Player = transform;
        climbInput = new InputAction("Climb", InputActionType.Button, "<Mouse>/rightButton");
    }
    private void OnEnable() { climbInput?.Enable(); }
    private void OnDisable()
    {
        climbInput?.Disable();
        wallcheck = false;
    }
    private void OnDestroy() { climbInput?.Dispose(); }

    private void Update()
    {
        maximumStamina = Mathf.Max(1f, maximumStamina);
        stamina = Mathf.Clamp(stamina, 0f, maximumStamina);
        bool pressed = climbInput != null && climbInput.IsPressed();
        if (!pressed) requireRelease = false;
        if (stamina <= 0f)
        {
            IsExhausted = true;
            if (pressed) requireRelease = true;
        }
        if (IsExhausted && !requireRelease && stamina >= maximumStamina * restartStaminaFraction)
            IsExhausted = false;

        wallcheck = false;
        if (pressed && !IsExhausted && !requireRelease && stamina > 0f && Player != null)
        {
            if (Physics.SphereCast(transform.position, Mathf.Max(0.01f, sphere_radius), Player.forward,
                out RaycastHit hit, Mathf.Max(0f, distance), wallmask, QueryTriggerInteraction.Ignore))
            {
                float angle = Vector3.Angle(Player.forward, -hit.normal);
                wallcheck = maxwallLookAngle <= 0f || angle <= maxwallLookAngle;
                if (wallcheck) WallHit = hit;
            }
        }
        if (wallcheck)
        {
            stamina = Mathf.Max(0f, stamina - Mathf.Max(0f, climbStaminaCost) * Time.deltaTime);
            if (stamina <= 0f)
            {
                wallcheck = false;
                IsExhausted = true;
                requireRelease = true;
            }
        }
        else stamina = Mathf.Min(maximumStamina, stamina + Mathf.Max(0f, staminaRegen) * Time.deltaTime);
        if (Stamina_full != null) Stamina_full.fillAmount = stamina / maximumStamina;
    }
<<<<<<< HEAD

    // Retain the old public entry point without depending on a particular mesh hierarchy.
    public void ActivateHitbox(bool state)
    {
        if (hands != null && hands.childCount > 2) hands.GetChild(2).gameObject.SetActive(state);
    }
=======
    void Update()
    {
        climbcheck();
        Debug.Log(stamina);
        
    }
    public void ActivateHitbox(bool state)
    {
        obj.GetChild(2).gameObject.SetActive(state);
    }

   /*private void OnTriggerEnter(Collider other)
    {
        clmb = other.gameObject.layer == LayerMask.NameToLayer("cimable");
        
    }*/
   private void climbcheck()
   {
       bool pressed = controls.Pbody.Left.IsPressed();
       Material currentMat = pressed ? hand_active : hand_inactive ;
       obj.GetChild(0).GetComponent<MeshRenderer>().material = currentMat;
       obj.GetChild(1).GetComponent<MeshRenderer>().material = currentMat;
       if (pressed)
       {
           wallcheck = Physics.SphereCast(transform.position, sphere_radius, Player.forward ,out wallHit, distance, wallmask) && stamina != 0;
           wallLookAngle = Vector3.Angle(obj.forward, - wallHit.normal);
       }
       else wallcheck = false;

       if (!wallcheck)
       {
           if (stamina <= max_stamina - 0.01)
           {
               stamina += staminaRegen;
           }
       }
       else stamina -= climbStaminaCost;
   }
>>>>>>> parent of 96f5196 (Add stamina UI and climbing regen)
}
