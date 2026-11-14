using UnityEngine;

namespace VAArcticWorld30
{
    [DisallowMultipleComponent]
    public sealed class ArcticClimbSurface : MonoBehaviour
    {
        [Tooltip("These triangles are steeper than the configured walking limit.")]
        public float walkingLimit = 55f;
    }
}
