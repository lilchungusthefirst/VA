using System;
using UnityEngine;

namespace VAGeneratorWiring
{
    /// <summary>Presentation follows authoritative snapshots; it never decides when power is granted.</summary>
    [DisallowMultipleComponent]
    public sealed class GeneratorPowerView : MonoBehaviour
    {
        public GeneratorPuzzleState puzzle;
        public Transform towerAnchor;
        public Light[] towerLights = Array.Empty<Light>();
        public GameObject[] poweredGlows = Array.Empty<GameObject>();
        public GameObject installedFuse, installedSpool;
        public Transform engineBody, flywheel, lever;
        public AudioSource effectsSource, engineSource;
        public AudioClip startupClip, engineLoop, installedClip, connectedClip, wrongClip, poweredClip;
        private GeneratorSnapshot previous;
        private Vector3 engineRest, leverRest;
        private bool captured;
        private float speed;

        private void Awake() { CaptureRest(); }
        private void OnEnable()
        {
            CaptureRest();
            if (puzzle != null) { puzzle.StateChanged += Changed; puzzle.Feedback += Feedback; Apply(puzzle.Snapshot, true); }
        }
        private void Start() { if (puzzle != null) Apply(puzzle.Snapshot, true); }
        private void CaptureRest()
        {
            if (captured) return;
            captured = true;
            if (engineBody != null) engineRest = engineBody.localPosition;
            if (lever != null) leverRest = lever.localEulerAngles;
        }
        private void Changed(GeneratorSnapshot snapshot)
        { Apply(snapshot, puzzle == null || puzzle.LastChangeWasBaseline); }

        private void Apply(GeneratorSnapshot snapshot, bool baseline)
        {
            bool powered = snapshot != null && snapshot.powered;
            foreach (var lamp in towerLights ?? Array.Empty<Light>()) if (lamp != null) lamp.enabled = powered;
            foreach (var glow in poweredGlows ?? Array.Empty<GameObject>()) if (glow != null) glow.SetActive(powered);
            if (installedFuse != null) installedFuse.SetActive(snapshot != null && snapshot.fuseInstalled);
            if (installedSpool != null) installedSpool.SetActive(snapshot != null && snapshot.spoolInstalled);
            if (engineSource != null)
            {
                engineSource.loop = true; engineSource.clip = engineLoop;
                if (powered && engineLoop != null && !engineSource.isPlaying) engineSource.Play();
                if (!powered && engineSource.isPlaying) engineSource.Stop();
            }
            // Snapshot jumps intentionally suppress historical install/connect/start sounds.
            bool live = !baseline && previous != null && snapshot != null && snapshot.revision == previous.revision + 1;
            if (live)
            {
                if (snapshot.starting && !previous.starting) Play(startupClip);
                if (previous.starting && !snapshot.starting && !snapshot.powered)
                { if (effectsSource != null) effectsSource.Stop(); Play(wrongClip); }
                if (snapshot.powered && !previous.powered) Play(poweredClip);
                if ((snapshot.fuseInstalled && !previous.fuseInstalled) || (snapshot.spoolInstalled && !previous.spoolInstalled)) Play(installedClip);
                int before = ConnectionCount(previous), after = ConnectionCount(snapshot);
                if (after > before) Play(connectedClip);
            }
            previous = snapshot;
        }

        private static int ConnectionCount(GeneratorSnapshot snapshot)
        {
            int count = 0;
            if (snapshot != null && snapshot.connections != null) foreach (int connection in snapshot.connections) if (connection >= 0) count++;
            return count;
        }
        private void Play(AudioClip clip) { if (effectsSource != null && clip != null) effectsSource.PlayOneShot(clip); }
        private void Feedback(string actorId, GeneratorResult result)
        { if (result == GeneratorResult.WrongWire) Play(wrongClip); }
        private void Update()
        {
            bool running = previous != null && (previous.starting || previous.powered);
            speed = Mathf.MoveTowards(speed, running ? previous.powered ? 720 : 230 : 0, Time.deltaTime * 720);
            if (flywheel != null) flywheel.Rotate(Vector3.forward, speed * Time.deltaTime, Space.Self);
            if (engineBody != null) engineBody.localPosition = engineRest +
                (running ? new Vector3(Mathf.Sin(Time.time * 71), Mathf.Sin(Time.time * 83), 0) * .0025f : Vector3.zero);
            if (lever != null)
            {
                float angle = previous != null && (!string.IsNullOrEmpty(previous.holderId) ||
                    (previous.powered && puzzle != null && puzzle.SoloTestMode)) ? -55 : 0;
                lever.localRotation = Quaternion.Slerp(lever.localRotation, Quaternion.Euler(leverRest + new Vector3(angle, 0, 0)), Time.deltaTime * 14);
            }
        }
        private void OnDisable()
        {
            if (puzzle != null) { puzzle.StateChanged -= Changed; puzzle.Feedback -= Feedback; }
            if (engineSource != null) engineSource.Stop();
            if (effectsSource != null) effectsSource.Stop();
            if (engineBody != null) engineBody.localPosition = engineRest;
            if (lever != null) lever.localEulerAngles = leverRest;
        }
    }
}
