using UnityEngine;

namespace VARouteDiscoveries
{
    [DisallowMultipleComponent]
    public sealed class TrailMoment : MonoBehaviour
    {
        public enum MomentKind { Radio, Flyby, Branches }
        public string momentId;
        public MomentKind kind;
        [Min(1)] public float triggerRadius = 32;
        [Min(1)] public float partyRadius = 90;
        [Min(0)] public float maximumHeightDifference = 8;
        [Min(1)] public float duration = 12;
        public AudioSource sound;
        public Transform visual;
        public Transform flightStart, flightEnd, mainRotor, tailRotor;
        public ParticleSystem looseSnow;
        [TextArea] public string subtitle;
        public bool HasPlayed { get; private set; }
        public bool IsPlaying { get; private set; }
        public int TriggerCount { get; private set; }
        public float Elapsed => IsPlaying ? Mathf.Max(0, (float)(Time.timeAsDouble - startedAt)) : duration;
        private double startedAt;
        private Quaternion restingRotation, rotorRotation, tailRotation;

        private void Awake()
        {
            if (visual != null) restingRotation = visual.localRotation;
            if (mainRotor != null) rotorRotation = mainRotor.localRotation;
            if (tailRotor != null) tailRotation = tailRotor.localRotation;
            if (kind == MomentKind.Flyby && visual != null) visual.gameObject.SetActive(false);
            if (sound != null) { sound.playOnAwake = false; sound.Stop(); }
        }

        public bool IsNear(Vector3 position, float radius)
        {
            Vector3 delta = position - transform.position;
            return Mathf.Abs(delta.y) <= maximumHeightDifference &&
                new Vector2(delta.x, delta.z).sqrMagnitude <= radius * radius;
        }

        // A shared director owns activation. Remote adapters may apply the same elapsed time.
        public bool Begin(float elapsed = 0, bool historical = false)
        {
            if (HasPlayed || !isActiveAndEnabled || float.IsNaN(elapsed) || float.IsInfinity(elapsed)) return false;
            HasPlayed = true;
            elapsed = Mathf.Max(0, elapsed);
            if (elapsed >= duration || historical) return true;
            TriggerCount++;
            IsPlaying = true;
            startedAt = Time.timeAsDouble - elapsed;
            if (kind == MomentKind.Flyby && visual != null) visual.gameObject.SetActive(true);
            if (looseSnow != null) looseSnow.Play();
            Tick();
            if (sound != null && sound.clip != null)
            {
                sound.time = sound.loop ? elapsed % sound.clip.length : Mathf.Min(elapsed, sound.clip.length - .01f);
                if (sound.loop || elapsed < sound.clip.length) sound.Play();
            }
            return true;
        }

        public void Tick()
        {
            if (!IsPlaying) return;
            float elapsed = Elapsed;
            if (elapsed >= duration) { StopPresentation(); return; }
            if (kind == MomentKind.Flyby && visual != null && flightStart != null && flightEnd != null)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                visual.position = Vector3.Lerp(flightStart.position, flightEnd.position, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 8;
                visual.rotation = Quaternion.LookRotation(flightEnd.position - flightStart.position);
                if (mainRotor != null) mainRotor.localRotation = rotorRotation * Quaternion.AngleAxis(elapsed * 1350, Vector3.up);
                if (tailRotor != null) tailRotor.localRotation = tailRotation * Quaternion.AngleAxis(elapsed * 1900, Vector3.right);
                if (sound != null) sound.volume = .48f * Mathf.SmoothStep(0, 1, Mathf.Min(t * 5, (1-t) * 5));
            }
            else if (kind == MomentKind.Branches && visual != null)
            {
                float sway = Mathf.Sin(elapsed * 9) * Mathf.Exp(-elapsed * .65f);
                visual.localRotation = restingRotation * Quaternion.Euler(sway * 6, 0, sway * 9);
            }
        }

        public void StopPresentation()
        {
            IsPlaying = false;
            if (sound != null) sound.Stop();
            if (looseSnow != null) looseSnow.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (visual != null)
            {
                if (kind == MomentKind.Flyby) visual.gameObject.SetActive(false);
                else visual.localRotation = restingRotation;
            }
        }

        private void OnDisable() => StopPresentation();
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.9f, .65f, .25f, .8f);
            Gizmos.DrawWireSphere(transform.position, triggerRadius);
            if (flightStart != null && flightEnd != null) Gizmos.DrawLine(flightStart.position, flightEnd.position);
        }
    }
}
