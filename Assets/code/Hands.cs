using UnityEngine;
using UnityEngine.UI;

public class Hands : MonoBehaviour
{
    [SerializeField] public Transform Player;
    [Header("check for wall")]
    public float distance = 1.2f;
    public float sphere_radius = 0.2f;
    public LayerMask wallmask;
    [Header("climbing")]
    public float climbSpeed;
    public float maxwallLookAngle = 80f;
    // Kept for existing Inspector references. mvmt owns stamina and regeneration.
    [HideInInspector] public float stamina = 100f;
    [HideInInspector] public float staminaRegen = 1f;
    public Image Stamina_full;
    public bool wallcheck;
    private RaycastHit wallHit;
    private RaycastHit[] wallHits = new RaycastHit[32];
    private bool releaseRequired;
    public Vector3 WallNormal => wallHit.normal;

    // mvmt calls this once per physics step, before spending stamina.
    public bool CheckWall(bool pressed, bool canClimb)
    {
        wallcheck = false;
        if (!pressed)
        {
            releaseRequired = false;
            return false;
        }
        if (!canClimb || releaseRequired || Player == null) return false;
        Vector3 direction = Player.forward;
        int hits = Physics.SphereCastNonAlloc(transform.position, Mathf.Max(0.01f, sphere_radius),
            direction, wallHits, Mathf.Max(0.01f, distance), ~0, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < hits; i++)
        {
            Collider hit = wallHits[i].collider;
            if (hit.transform == Player || hit.transform.IsChildOf(Player)) continue;
            if (wallHits[i].distance >= closest) continue;
            closest = wallHits[i].distance;
            wallHit = wallHits[i];
            found = true;
        }
        if (!found || (wallmask.value & (1 << wallHit.collider.gameObject.layer)) == 0) return false;
        float angle = Vector3.Angle(direction, -wallHit.normal);
        // Floors and ceilings cannot become climbing walls.
        if (Mathf.Abs(wallHit.normal.y) > 0.7f) return false;
        wallcheck = angle <= (maxwallLookAngle > 0f ? maxwallLookAngle : 80f);
        return wallcheck;
    }

    public void ReleaseWall()
    {
        wallcheck = false;
        releaseRequired = true; // Release and click again after exhaustion.
    }

    public void ShowStamina(float current, float maximum)
    {
        stamina = current;
        if (Stamina_full != null) Stamina_full.fillAmount = Mathf.Clamp01(current / Mathf.Max(1f, maximum));
    }

    void OnDisable()
    {
        ReleaseWall();
    }
}
