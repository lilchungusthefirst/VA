using UnityEngine;

namespace VARoadFootsteps
{
    [DisallowMultipleComponent, RequireComponent(typeof(mvmt), typeof(Rigidbody))]
    public class RoadFootsteps : MonoBehaviour
    {
        [Header("player and dirt roads")]
        public mvmt movement;
        public DirtRoadSurface[] dirtRoads = new DirtRoadSurface[0];

        [Header("your audio recordings")]
        public AudioClip walkingOnDirt;
        public AudioClip runningOnGravel;
        [Range(0f, 1f)] public float volume = 0.65f;
        [Min(0.01f)] public float fadeTime = 0.08f;

        [Header("surface detection")]
        [Min(0.05f)] public float roadHeightTolerance = 0.75f;
        [Min(0.01f)] public float minimumMovingSpeed = 0.15f;
        private Rigidbody myRb;
        private CapsuleCollider myCollider;
        private AudioSource walkingSource;
        private AudioSource runningSource;
        private Vector3 previousPosition;
        private bool actuallyMoving;

        void Awake()
        {
            if (movement == null) movement = GetComponent<mvmt>();
            myRb = GetComponent<Rigidbody>();
            myCollider = GetComponent<CapsuleCollider>();
            // Dedicated sources keep damage, breathing and other player audio separate.
            walkingSource = CreateSource("Dirt walking audio");
            runningSource = CreateSource("Gravel running audio");
        }

        private AudioSource CreateSource(string objectName)
        {
            GameObject child = new GameObject(objectName);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = 0f;
            return source;
        }

        void OnEnable()
        {
            previousPosition = transform.position;
            actuallyMoving = false;
        }

        void FixedUpdate()
        {
            // Sample displacement from the completed physics step, not commanded velocity.
            // This stays silent when pushing into a wall and ignores vertical bouncing.
            Vector3 position = myRb.position;
            Vector3 delta = position - previousPosition;
            previousPosition = position;
            delta.y = 0f;
            float step = Time.fixedDeltaTime;
            float measuredSpeed = delta.magnitude / Mathf.Max(0.0001f, step);
            float teleportLimit = Mathf.Max(5f, movement.speed * Mathf.Max(1f, movement.sprintMultiplier) * step * 3f);
            actuallyMoving = measuredSpeed >= minimumMovingSpeed && delta.sqrMagnitude < teleportLimit * teleportLimit;
        }

        void LateUpdate()
        {
            bool active = movement != null && movement.isActiveAndEnabled && Time.timeScale > 0f;
            if (!active)
            {
                StopSounds();
                return;
            }
            bool onRoad = false;
            if (actuallyMoving && movement.IsGrounded && !movement.IsClimbing && myCollider != null)
            {
                // Bottom of the upright player capsule, near the ground coating.
                Bounds bounds = myCollider.bounds;
                Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                foreach (DirtRoadSurface road in dirtRoads)
                    if (road != null && road.Contains(feet, Mathf.Max(0.05f, roadHeightTolerance)))
                    {
                        onRoad = true;
                        break;
                    }
            }
            RoadFootstepMode mode = RoadFootstepRules.Select(active, movement.IsGrounded,
                movement.IsClimbing, onRoad, actuallyMoving, movement.IsSprinting, movement.IsExhausted);
            UpdateSound(walkingSource, walkingOnDirt, mode == RoadFootstepMode.Walking);
            UpdateSound(runningSource, runningOnGravel, mode == RoadFootstepMode.Running);
        }

        private void UpdateSound(AudioSource source, AudioClip clip, bool wanted)
        {
            if (source.clip != clip)
            {
                source.Stop();
                source.volume = 0f;
                source.clip = clip;
            }
            if (wanted && clip != null && !source.isPlaying) source.Play();
            float target = wanted && clip != null ? Mathf.Clamp01(volume) : 0f;
            source.volume = Mathf.MoveTowards(source.volume, target,
                Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
            if (target == 0f && source.volume <= 0f && source.isPlaying) source.Stop();
        }

        private void StopSounds()
        {
            if (walkingSource != null) { walkingSource.Stop(); walkingSource.volume = 0f; }
            if (runningSource != null) { runningSource.Stop(); runningSource.volume = 0f; }
        }

        void OnDisable() { actuallyMoving = false; StopSounds(); }

        void OnDestroy()
        {
            if (walkingSource != null) Destroy(walkingSource.gameObject);
            if (runningSource != null) Destroy(runningSource.gameObject);
        }
    }
}
