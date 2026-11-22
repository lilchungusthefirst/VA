using UnityEngine;
using VAHealth;

namespace VARouteDiscoveries
{
    /// <summary>One world-space party member; also supports a remote avatar without local movement.</summary>
    [DisallowMultipleComponent]
    public sealed class TrailParticipant : MonoBehaviour
    {
        public mvmt movement;
        public PlayerHealth health;
        public bool IsAlive => isActiveAndEnabled && (health == null || !health.IsUnconscious);
        [System.NonSerialized] public bool remoteBusy;
        public bool IsBusy => remoteBusy || (movement != null && !movement.isActiveAndEnabled);
        private void Awake()
        {
            if (movement == null) movement = GetComponent<mvmt>();
            if (health == null) health = GetComponent<PlayerHealth>();
        }
    }
}
