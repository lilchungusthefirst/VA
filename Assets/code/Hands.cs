
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class Hands : MonoBehaviour
{
    private InputSystem_Actions controls;
    [SerializeField]public Transform Player;
    [Header("check for wall")]
    public float distance = 20f;
    public float sphere_radius;
    public LayerMask wallmask;
    [Header("climbing")]
    public float climbSpeed;
    public float maxwallLookAngle;
    public float stamina = 100.0f;
    public float staminaRegen = 1;
    private float max_stamina = 100.0f;
    private float climbStaminaCost = 0.05f;
    private float wallLookAngle;
    public Image Stamina_full;
    
    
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
        Debug.Log(stamina);
        
    }
    
    
   private void climbcheck()
   {
       bool pressed = controls.Pbody.Left.IsPressed();
       if (pressed)
       {
           wallcheck = Physics.SphereCast(transform.position, sphere_radius, Player.forward ,out wallHit, distance, wallmask) && stamina != 0;
           wallLookAngle = Vector3.Angle(Player.forward, - wallHit.normal);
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
       Stamina_full.fillAmount = stamina / 100;
   }
}
