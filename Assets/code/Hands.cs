
using System;
using UnityEngine;
using UnityEngine.UI;

public class Hands : MonoBehaviour
{
    private InputSystem_Actions controls;
    [SerializeField]public Transform hands;
    [SerializeField]public Transform Player;
    [Header("hand materials")]
    public Material hand_active;
    public Material hand_inactive;
    [Header("check for wall")]
    public float distance = 20f;
    public float sphere_radius;
    public LayerMask wallmask;
    [Header("climbing")]
    public float climbSpeed;
    public float maxwallLookAngle;
    private bool staminaRegenerating = false;
    public float stamina = 100.0f;
    public float staminaRegen = 0.1f;
    private float max_stamina = 100.0f;
    private float climbStaminaCost = 0.25f;
    private float wallLookAngle;
    [Header("UI")] 
    public Image Stamina_full;
    private CanvasGroup stamina_bar_canvas_group;
    
    
    public bool wallcheck ;
    private RaycastHit wallHit;
    
    
    
    void Awake()
    {
        controls = new InputSystem_Actions();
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
        climbcheck();
        
    }
    public void ActivateHitbox(bool state)
    {
        hands.GetChild(2).gameObject.SetActive(state);
    }

   /*private void OnTriggerEnter(Collider other)
    {
        clmb = other.gameObject.layer == LayerMask.NameToLayer("cimable");
        
    }*/
   private void climbcheck()
   {
       bool pressed = controls.Pbody.Left.IsPressed();
       Material currentMat = pressed ? hand_active : hand_inactive ;
       hands.GetChild(0).GetComponent<MeshRenderer>().material = currentMat;
       hands.GetChild(1).GetComponent<MeshRenderer>().material = currentMat;
       if (pressed && !staminaRegenerating )
       {
           wallcheck = Physics.SphereCast(transform.position, sphere_radius, Player.forward ,out wallHit, distance, wallmask) && stamina != 0;
           wallLookAngle = Vector3.Angle(hands.forward, - wallHit.normal);
       }
       else wallcheck = false;

       if (!wallcheck || stamina == 0)
       {
           StaminaRegen();
       }
       else
       {
           stamina -= climbStaminaCost;
       }
       Stamina_full.fillAmount = stamina / 100;
   }

   void StaminaRegen()
   {
       if (stamina <= max_stamina - 0.01 )
       {
           staminaRegenerating = true;
           stamina += staminaRegen;
       }
       else
       {
           staminaRegenerating = false;
       }
   }
}
