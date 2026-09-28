
using Unity.VisualScripting;
using UnityEngine;

public class Hands : MonoBehaviour
{
    private InputSystem_Actions controls;
    [SerializeField]public Transform obj;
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
    private float wallLookAngle;
    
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
           wallcheck = Physics.SphereCast(transform.position, sphere_radius, Player.forward ,out wallHit, distance, wallmask);
           wallLookAngle = Vector3.Angle(obj.forward, - wallHit.normal);
       }
       else wallcheck = false;
       
   }
}
