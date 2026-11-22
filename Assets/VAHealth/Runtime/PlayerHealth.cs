using System;
using UnityEngine;
namespace VAHealth
{
    [DefaultExecutionOrder(150), DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class PlayerHealth : MonoBehaviour
    {
        public mvmt movement;
        [Header("Health")]
        [Min(1)] public float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;
        [Header("Damage sound")]
        public AudioClip damageClip;
        [Range(0, 1)] public float damageVolume = .8f;
        [SerializeField, HideInInspector] private AudioSource damageAudio;
        [Header("Fall damage (1 Unity unit = 1 metre)")]
        [Min(0)] public float safeFallHeight = 5f;
        [Min(0)] public float damagePerMetre = 10f;
        [Range(0, 89)] public float maximumLandingAngle = 55f;
        public LayerMask landingLayers = ~0;
        [Header("Disable when unconscious")]
        [Tooltip("Inventory components are disabled first so their cleanup cannot restore movement.")]
        public Behaviour[] inventoryControls = new Behaviour[0];
        public Behaviour[] gameplayControls = new Behaviour[0];
        public bool freezeBodyWhenUnconscious = true;
        public float CurrentHealth => currentHealth;
        public float HealthFraction => Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth));
        public bool IsUnconscious { get; private set; }
        public bool IsCritical => !IsUnconscious && HealthRules.IsCritical(currentHealth, maxHealth);
        public float LastFallHeight { get; private set; }
        public float LastFallDamage { get; private set; }
        public event Action HealthChanged;
        public event Action BecameUnconscious;
        private Rigidbody body;
        private readonly System.Collections.Generic.List<Behaviour> reviveControls = new System.Collections.Generic.List<Behaviour>();
        private bool bodyWasKinematic;
        private readonly FallTracker fall = new FallTracker();
        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (movement == null) movement = GetComponent<mvmt>();
            maxHealth = Mathf.Max(1f, maxHealth);
            currentHealth = maxHealth;
            EnsureDamageAudio();
            ResetFallTracking();
        }
        private void FixedUpdate()
        {
            if (IsUnconscious) return;
            bool climbing = movement != null && movement.isActiveAndEnabled && movement.IsClimbing;
            fall.Sample(body.position.y, climbing);
        }
        private void OnCollisionEnter(Collision collision) { CheckLanding(collision); }
        private void OnCollisionStay(Collision collision) { CheckLanding(collision); }
        private void CheckLanding(Collision collision)
        {
            if (!isActiveAndEnabled || IsUnconscious || body == null) return;
            if ((landingLayers.value & (1 << collision.gameObject.layer)) == 0) return;
            float minimumUp = Mathf.Cos(maximumLandingAngle * Mathf.Deg2Rad);
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (contact.normal.y < minimumUp || contact.point.y > body.worldCenterOfMass.y) continue;
                float drop = fall.Land(body.position.y);
                if (movement != null && movement.isActiveAndEnabled && movement.IsClimbing) return;
                if (drop <= safeFallHeight) return;
                LastFallHeight = drop;
                LastFallDamage = HealthRules.FallDamage(drop, safeFallHeight, damagePerMetre);
                TakeDamage(LastFallDamage);
                return;
            }
        }
        public void TakeDamage(float amount)
        {
            if (IsUnconscious || !Application.isPlaying) return;
            float next = HealthRules.ApplyDamage(currentHealth, amount);
            if (next == currentHealth) return;
            currentHealth = next;
            // Only actual HP loss reaches here. Play before the fatal-hit transition.
            if (damageClip != null)
            {
                EnsureDamageAudio();
                damageAudio.PlayOneShot(damageClip, Mathf.Clamp01(damageVolume));
            }
            if (currentHealth <= 0f)
            {
                reviveControls.Clear();
                foreach (var control in inventoryControls) if (control != null && control.enabled && !reviveControls.Contains(control)) reviveControls.Add(control);
                bodyWasKinematic = body != null && body.isKinematic;
                IsUnconscious = true;
                DisableControls(inventoryControls);
                // Closing the backpack restores controls it temporarily suspended.
                // Capture those restored states before disabling gameplay for the faint.
                foreach (var control in gameplayControls) if (control != null && control.enabled && !reviveControls.Contains(control)) reviveControls.Add(control);
                if (movement != null && movement.enabled && !reviveControls.Contains(movement)) reviveControls.Add(movement);
                DisableControls(gameplayControls);
                if (movement != null) movement.enabled = false;
                if (freezeBodyWhenUnconscious && body != null)
                {
                    if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                    body.isKinematic = true;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                BecameUnconscious?.Invoke();
            }
            HealthChanged?.Invoke();
        }
        // Returns the HP actually restored. Food and water cannot revive a downed player.
        public float Heal(float amount)
        {
            if (!Application.isPlaying) return 0f;
            float restored = HealthRules.HealingAmount(currentHealth, maxHealth, amount, IsUnconscious);
            if (restored <= 0f) return 0f;
            currentHealth += restored;
            HealthChanged?.Invoke();
            return restored;
        }
        // Only an approved co-op revival calls this; ordinary food cannot revive.
        public bool Revive(float restoredHealth)
        {
            if (!Application.isPlaying || !IsUnconscious || float.IsNaN(restoredHealth) || float.IsInfinity(restoredHealth) || restoredHealth <= 0) return false;
            IsUnconscious = false;
            currentHealth = Mathf.Clamp(restoredHealth, 1, maxHealth);
            if (body != null) { body.isKinematic = bodyWasKinematic; if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; } }
            ResetFallTracking();
            foreach (var control in reviveControls) if (control != null) control.enabled = true;
            reviveControls.Clear();
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            HealthChanged?.Invoke();
            return true;
        }
        private void EnsureDamageAudio()
        {
            if (damageAudio != null) return;
            var go = new GameObject("Damage sound"); go.transform.SetParent(transform, false);
            damageAudio = go.AddComponent<AudioSource>();
            damageAudio.playOnAwake = false; damageAudio.loop = false;
            damageAudio.spatialBlend = 0f; damageAudio.volume = 1f;
        }
        private void LateUpdate()
        {
            if (!IsUnconscious) return;
            DisableControls(inventoryControls);
            DisableControls(gameplayControls);
            if (movement != null) movement.enabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        private void DisableControls(Behaviour[] controls)
        {
            if (controls == null) return;
            foreach (Behaviour control in controls)
                if (control != null && control != this && control.enabled) control.enabled = false;
        }
        // Call immediately after a scripted teleport; catching a wall resets automatically.
        public void ResetFallTracking()
        {
            fall.Reset(body != null ? body.position.y : transform.position.y);
            LastFallHeight = LastFallDamage = 0f;
        }
        [ContextMenu("TEST (Play Mode)/Damage 25 HP")]
        public void TestDamage() { TakeDamage(25f); }
        [ContextMenu("TEST (Play Mode)/Set to 14 percent")]
        public void TestCritical() { TakeDamage(Mathf.Max(0, currentHealth - maxHealth * .14f)); }
        [ContextMenu("TEST (Play Mode)/Become unconscious")]
        public void TestUnconscious() { TakeDamage(currentHealth); }
    }
}
