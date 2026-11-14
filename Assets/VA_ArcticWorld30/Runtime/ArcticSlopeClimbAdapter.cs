using System.Reflection;
using UnityEngine;

namespace VAArcticWorld30
{
    // Optional compatibility component. Existing input, stamina, exhaustion and
    // attachment decisions remain owned by the user's mvmt/Hands components.
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class ArcticSlopeClimbAdapter : MonoBehaviour
    {
        public MonoBehaviour movement;
        public MonoBehaviour hands;
        [Range(0f, 2f)] public float contactSpeed = 0.6f;
        Rigidbody body;
        PropertyInfo climbing;
        FieldInfo wallHit;
        bool compatible;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (movement == null || hands == null) return;
            climbing = movement.GetType().GetProperty("IsClimbing", BindingFlags.Instance | BindingFlags.Public);
            wallHit = hands.GetType().GetField("wallHit", BindingFlags.Instance | BindingFlags.NonPublic);
            compatible = climbing != null && climbing.PropertyType == typeof(bool) && wallHit != null && wallHit.FieldType == typeof(RaycastHit);
            if (!compatible) Debug.LogWarning("Arctic slope adapter: the climbing controller has changed; adapter remains inactive.", this);
        }

        void FixedUpdate()
        {
            if (!compatible || movement == null || hands == null || !movement.isActiveAndEnabled || !hands.isActiveAndEnabled) return;
            if (!(bool)climbing.GetValue(movement)) return;
            RaycastHit hit = (RaycastHit)wallHit.GetValue(hands);
            if (hit.collider == null || hit.collider.GetComponent<ArcticClimbSurface>() == null) return;
            Vector3 normal = hit.normal.normalized;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            if (up.sqrMagnitude < 0.1f) return;
            Vector3 right = Vector3.Cross(normal, Vector3.up).normalized;
            Vector3 commanded = body.linearVelocity;
            body.linearVelocity = up * commanded.y + right * Vector3.Dot(commanded, right) - normal * contactSpeed;
        }
    }
}
