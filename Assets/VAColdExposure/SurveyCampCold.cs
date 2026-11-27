using UnityEngine;
using UnityEngine.SceneManagement;
using VAHealth;
using VAMultiplayer;
using VARadioSignal;
using VARouteDiscoveries;

namespace VAColdExposure
{
    [DisallowMultipleComponent]
    public sealed class SurveyCampCold : MonoBehaviour
    {
        private const float GraceSeconds = 10f;
        private const float DamageInterval = 5f;
        private const float DamageFraction = .05f;
        private const float AudibleApproach = 5f;

        // Camp-local metres. The long axis follows the existing tracks from the forest.
        private static readonly Bounds WindField = new Bounds(
            new Vector3(-.6f, 1.45f, -5f), new Vector3(8f, 7f, 16f));

        public Transform Camp { get; private set; }
        public Transform Tent { get; private set; }
        public float ExposureSeconds => (float)exposure;
        public bool IsExposed { get; private set; }
        public bool IsSheltered { get; private set; }
        public bool IsWarningVisible => feedback != null && feedback.IsWarningVisible;

        private PlayerHealth health;
        private ColdExposureFeedback feedback;
        private RadioPuzzleState rescue;
        private bool rescueStarted;
        private double exposure;
        private double nextHit = GraceSeconds + DamageInterval;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterForCamp()
        {
            SceneManager.sceneLoaded -= BindScene;
            SceneManager.sceneLoaded += BindScene;
        }

        private static void BindScene(Scene scene, LoadSceneMode mode)
        {
            foreach (var director in FindObjectsByType<TrailMomentDirector>())
            {
                if (director.gameObject.scene != scene || director.moments == null) continue;
                foreach (var moment in director.moments)
                {
                    if (moment == null || moment.momentId != "camp-radio") continue;
                    Transform camp = moment.transform.parent;
                    Transform tent = camp.Find("Camp Improvements/Expedition Tent");
                    if (tent == null) continue;

                    // Each peer has one playable capsule. Network replicas have no mvmt or PlayerHealth.
                    foreach (var movement in FindObjectsByType<mvmt>(FindObjectsInactive.Include))
                    {
                        if (movement.gameObject.scene != scene || movement.TryGetComponent<SurveyCampCold>(out _)) continue;
                        if (!movement.TryGetComponent<PlayerHealth>(out var localHealth)) continue;
                        var cold = movement.gameObject.AddComponent<SurveyCampCold>();
                        cold.Bind(localHealth, camp, tent, director.rescueState);
                    }
                    return;
                }
            }
        }

        private void Bind(PlayerHealth player, Transform camp, Transform tent, RadioPuzzleState radio)
        {
            health = player;
            Camp = camp;
            Tent = tent;
            rescue = radio;
            if (rescue != null)
            {
                UpdateRescue(rescue.Snapshot);
                rescue.StateChanged += UpdateRescue;
            }
            feedback = gameObject.AddComponent<ColdExposureFeedback>();
            feedback.Initialize(health, Camp, WindField.center, WindField.size);
        }

        private void UpdateRescue(RadioSnapshot snapshot) => rescueStarted = snapshot.phase >= RadioPhase.Rescue;

        private void Update() => Advance(Time.deltaTime);

        public void Advance(float deltaSeconds)
        {
            if (health == null || feedback == null) return;
            var session = VANetworkSession.Instance;
            if (health.IsUnconscious || !health.isActiveAndEnabled || rescueStarted ||
                (session != null && session.IsOnline && session.State != VANetworkSession.Stage.Playing))
            {
                LeaveWind(false, 0f);
                return;
            }

            Vector3 local = Camp.InverseTransformPoint(transform.position);
            bool sheltered = InsideTent(transform.position);
            if (sheltered || !WindField.Contains(local))
            {
                float wind = sheltered ? 0f : 1f - Mathf.Clamp01(Mathf.Sqrt(WindField.SqrDistance(local)) / AudibleApproach);
                LeaveWind(sheltered, wind);
                return;
            }

            IsSheltered = false;
            IsExposed = true;
            if (Time.timeScale > 0 && deltaSeconds > 0f && !float.IsInfinity(deltaSeconds))
                exposure += deltaSeconds;

            while (exposure >= nextHit)
            {
                nextHit += DamageInterval;
                health.TakeDamage(health.maxHealth * DamageFraction);
                if (health.IsUnconscious)
                {
                    LeaveWind(false, 0f);
                    return;
                }
            }
            feedback.SetConditions(true, Mathf.Clamp01((float)exposure / GraceSeconds), 1f);
        }

        private bool InsideTent(Vector3 position)
        {
            Vector3 local = Tent.InverseTransformPoint(position);
            // Interior faces of the canvas, from the groundsheet to the sloped roof.
            float roof = 2.7f - Mathf.Abs(local.x) / 1.7f;
            return Mathf.Abs(local.x) <= 1.64f && Mathf.Abs(local.z) <= 2.16f &&
                   local.y >= .02f && local.y <= roof;
        }

        private void LeaveWind(bool sheltered, float approachWind)
        {
            IsSheltered = sheltered;
            IsExposed = false;
            exposure = 0;
            nextHit = GraceSeconds + DamageInterval;
            feedback.SetConditions(false, 0f, approachWind);
        }

        private void OnDisable()
        {
            if (feedback != null) LeaveWind(false, 0f);
        }

        private void OnDestroy()
        {
            if (rescue != null) rescue.StateChanged -= UpdateRescue;
        }
    }
}
