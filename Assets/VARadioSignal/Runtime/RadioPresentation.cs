using System;
using UnityEngine;
using UnityEngine.UI;
using VALockedCabin;

namespace VARadioSignal
{
    /// <summary>
    /// Renders current authoritative state. Joining a rescue seeks its current pose;
    /// historical snapshots never replay one-shot audio or start another sequence.
    /// This component does not own gameplay input, player movement, or health.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RadioPresentation : MonoBehaviour
    {
        public RadioPuzzleState puzzle;
        [Header("Ending")]
        [Tooltip("Shown in full after the rescue fade, preserving its original aspect ratio.")]
        public Texture2D endingArtwork;
        [Header("Antenna pivots (neutral axes: yaw +Y, elevation -X)")]
        public Transform antennaYaw;
        public Transform antennaElevation;
        [Header("Rescue aircraft (nose faces local +Z)")]
        public Transform helicopter;
        public Transform mainRotor;
        public Transform tailRotor;
        public Transform approachStart;
        public Transform rescueHover;
        [Tooltip("Optional touchdown pose after the approach. Leave empty for a hovering rescue.")]
        public Transform rescueLanding;
        [Min(1f)] public float approachSeconds = 14f;
        [Min(1f)] public float landingSeconds = 6f;
        [Min(0f)] public float mainRotorDegreesPerSecond = 1300f;
        [Min(0f)] public float tailRotorDegreesPerSecond = 1800f;
        [Header("Audio")]
        public AudioSource staticSource;
        public AudioSource effectsSource;
        public AudioSource rotorSource;
        public AudioClip tuningClip;
        public AudioClip contactClip;
        public AudioClip transmitClip;
        public AudioClip rescueVoiceClip;
        public AudioClip rotorLoop;
        public AudioClip staticLoop;
        [Range(0f, 1f)] public float staticVolume = .22f;
        [Range(0f, 1f)] public float rotorVolume = .65f;
        [Tooltip("Keep radio hiss quiet when nobody is actively using a tuning station.")]
        public bool staticOnlyWhilePanelOpen = true;

        public bool IsEnding => snapshot != null &&
            (snapshot.phase == RadioPhase.Fading || snapshot.phase == RadioPhase.Complete);

        private RadioSnapshot snapshot;
        private RadioPlayer[] players = Array.Empty<RadioPlayer>();
        private bool hasSnapshot;
        private float nextTuningSoundAt, nextPlayerScanAt;
        private GameObject overlayCanvas, subtitlePanel, endingPanel, soloLabel;
        private CanvasGroup fadeShade;
        private static readonly Color Cream = new Color32(232, 228, 196, 255);
        private static readonly Color Green = new Color32(160, 205, 145, 255);

        private void OnEnable()
        {
            hasSnapshot = false;
            nextTuningSoundAt = 0;
            nextPlayerScanAt = 0;
            if (puzzle != null)
            {
                puzzle.StateChanged += Changed;
                Accept(puzzle.Snapshot, true);
            }
            UpdatePresentation();
        }

        private void Changed(RadioSnapshot current)
        {
            Accept(current, puzzle == null || puzzle.LastChangeWasBaseline);
        }

        private void Accept(RadioSnapshot current, bool baseline)
        {
            if (current == null) return;
            bool freshSession = !hasSnapshot || snapshot == null || snapshot.sessionId != current.sessionId;
            bool live = !baseline && !freshSession;
            if (!live && effectsSource != null) effectsSource.Stop();

            if (live && snapshot.phase != current.phase)
            {
                if (current.phase == RadioPhase.Contact) Play(contactClip, .8f);
                else if (current.phase == RadioPhase.Transmitting) Play(transmitClip, .85f);
                else if (current.phase == RadioPhase.Rescue) Play(rescueVoiceClip, 1f);
            }
            if (live && current.powered && IsTuning(current.phase) &&
                (Math.Abs(current.frequency - snapshot.frequency) > .0001 ||
                 Math.Abs(current.yaw - snapshot.yaw) > .0001 ||
                 Math.Abs(current.elevation - snapshot.elevation) > .0001) &&
                Time.unscaledTime >= nextTuningSoundAt)
            {
                nextTuningSoundAt = Time.unscaledTime + .09f;
                if (PanelOpen()) Play(tuningClip, .35f);
            }
            snapshot = current;
            hasSnapshot = true;
            UpdatePresentation();
        }

        private static bool IsTuning(RadioPhase phase)
        {
            return phase == RadioPhase.Searching || phase == RadioPhase.Contact;
        }

        private static bool IsRescue(RadioPhase phase)
        {
            return phase == RadioPhase.Rescue || phase == RadioPhase.Fading || phase == RadioPhase.Complete;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (effectsSource != null && clip != null && isActiveAndEnabled)
                effectsSource.PlayOneShot(clip, volume);
        }

        private bool PanelOpen()
        {
            if (Time.unscaledTime >= nextPlayerScanAt)
            {
                nextPlayerScanAt = Time.unscaledTime + 1f;
                players = FindObjectsByType<RadioPlayer>(FindObjectsInactive.Include);
            }
            foreach (var player in players)
                if (player != null && player.isActiveAndEnabled && player.IsOpen && player.puzzle == puzzle)
                    return true;
            return false;
        }

        private void Update()
        {
            // The model advances phaseSeconds from authority time even when no command occurs.
            // Read it every frame so interpolation does not depend on StateChanged frequency.
            if (puzzle != null && hasSnapshot) snapshot = puzzle.Snapshot;
            UpdatePresentation();
        }

        private void UpdatePresentation()
        {
            if (snapshot == null) return;
            if (antennaYaw != null) antennaYaw.localRotation = Quaternion.Euler(0, (float)snapshot.yaw, 0);
            if (antennaElevation != null) antennaElevation.localRotation = Quaternion.Euler(-(float)snapshot.elevation, 0, 0);

            bool rescue = IsRescue(snapshot.phase);
            if (helicopter != null)
            {
                if (helicopter.gameObject.activeSelf != rescue) helicopter.gameObject.SetActive(rescue);
                if (rescue && approachStart != null && rescueHover != null)
                {
                    float t = snapshot.phase == RadioPhase.Rescue
                        ? Mathf.Clamp01((float)snapshot.phaseSeconds / Mathf.Max(1f, approachSeconds)) : 1f;
                    float smooth = t * t * (3f - 2f * t);
                    Vector3 start = approachStart.position, end = rescueHover.position;
                    Vector3 position = Vector3.Lerp(start, end, smooth);
                    // A small hovering motion remains tied to the current snapshot clock.
                    float clock = snapshot.phase == RadioPhase.Rescue
                        ? (float)snapshot.phaseSeconds : 22f + (float)snapshot.phaseSeconds;
                    float landing = rescueLanding == null ? 0f : snapshot.phase == RadioPhase.Rescue
                        ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((clock - approachSeconds) / Mathf.Max(1f, landingSeconds))) : 1f;
                    if (rescueLanding != null) position = Vector3.Lerp(position, rescueLanding.position, landing);
                    position.y += Mathf.Sin(clock * 2.4f) * .13f * smooth * (1f - landing);
                    helicopter.position = position;
                    Vector3 forward = end - start;
                    forward.y = 0;
                    if (forward.sqrMagnitude > .001f)
                        helicopter.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up) *
                            Quaternion.Euler(-6f * (1f - smooth), 0, Mathf.Sin(clock * 1.3f) * .7f * smooth * (1f - landing));
                }
            }
            // Seek the blade angle as well as the aircraft pose when entering mid-rescue.
            if (rescue)
            {
                float clock = snapshot.phase == RadioPhase.Rescue ? (float)snapshot.phaseSeconds : 22f + (float)snapshot.phaseSeconds;
                if (mainRotor != null) mainRotor.localRotation = Quaternion.Euler(0, Mathf.Repeat(clock * mainRotorDegreesPerSecond, 360f), 0);
                if (tailRotor != null) tailRotor.localRotation = Quaternion.Euler(Mathf.Repeat(clock * tailRotorDegreesPerSecond, 360f), 0, 0);
            }

            float signal = Mathf.Clamp01((float)snapshot.signal);
            bool hiss = snapshot.powered && IsTuning(snapshot.phase) &&
                (!staticOnlyWhilePanelOpen || PanelOpen());
            if (staticSource != null)
            {
                staticSource.pitch = .88f + signal * .22f;
                SetLoop(staticSource, staticLoop, hiss, staticVolume * Mathf.Lerp(1f, .12f, signal));
            }
            if (rotorSource != null)
            {
                float fade = snapshot.phase == RadioPhase.Fading ? 1f - Mathf.Clamp01((float)snapshot.phaseSeconds / 3f) : 1f;
                bool rotor = rescue && snapshot.phase != RadioPhase.Complete;
                // Leave room for the rescue voice, then restore the aircraft smoothly.
                // The authority clock also gives reconnects a consistent mix.
                float voiceMix = rescueVoiceClip != null && snapshot.phase == RadioPhase.Rescue
                    ? Mathf.SmoothStep(.3f, 1f, Mathf.InverseLerp(rescueVoiceClip.length, rescueVoiceClip.length + 1.25f, snapshot.phaseSeconds)) : 1f;
                SetLoop(rotorSource, rotorLoop, rotor, rotorVolume * fade * voiceMix);
            }
            UpdateOverlay();
        }

        private static void SetLoop(AudioSource source, AudioClip clip, bool play, float volume)
        {
            source.volume = Mathf.Clamp01(volume);
            if (!play || clip == null)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            if (source.clip != clip) { source.Stop(); source.clip = clip; }
            source.loop = true;
            if (!source.isPlaying) source.Play();
        }

        private void UpdateOverlay()
        {
            bool ending = IsEnding;
            bool response = snapshot != null && snapshot.phase == RadioPhase.Rescue && snapshot.phaseSeconds < Mathf.Max(9f, rescueVoiceClip != null ? rescueVoiceClip.length : 0f);
            if (!ending && !response)
            {
                if (overlayCanvas != null) overlayCanvas.SetActive(false);
                return;
            }
            EnsureOverlay();
            overlayCanvas.SetActive(true);
            subtitlePanel.SetActive(response);
            fadeShade.gameObject.SetActive(ending);
            fadeShade.alpha = !ending ? 0f : snapshot.phase == RadioPhase.Complete
                ? 1f : Mathf.Clamp01(snapshot.phaseSeconds / RadioModel.FadeDuration);
            endingPanel.SetActive(snapshot.phase == RadioPhase.Complete);
            if (soloLabel != null) soloLabel.SetActive(Application.isEditor && VAMainMenu.VAGameMode.Current == VAMainMenu.VAGameMode.Mode.Menu && puzzle != null && puzzle.SoloMode);
        }

        private void EnsureOverlay()
        {
            if (overlayCanvas != null) return;
            // Own uGUI geometry is independent of the global IMGUI state used by earlier puzzles.
            overlayCanvas = new GameObject("Radio Rescue and Ending Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlayCanvas.transform.SetParent(transform, false);
            var canvas = overlayCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // The existing health canvas uses 30000. Ending must cover it as well.
            canvas.sortingOrder = 32000;
            canvas.pixelPerfect = true;
            var scaler = overlayCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 600);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var shade = UIRect("Full Screen Black Fade", overlayCanvas.transform, Vector2.zero, Vector2.zero);
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            UIBlock(shade, Color.black);
            fadeShade = shade.gameObject.AddComponent<CanvasGroup>();
            fadeShade.interactable = false; fadeShade.blocksRaycasts = false;

            var ending = UIRect("Ending", overlayCanvas.transform, Vector2.zero, new Vector2(960, 600));
            endingPanel = ending.gameObject;
            // Resource fallback also upgrades existing scenes without rewriting their saved state.
            var artwork = endingArtwork != null ? endingArtwork
                : Resources.Load<Texture2D>("VARadioSignal/Ending_Thanks_For_Playing");
            if (artwork != null)
            {
                ending.anchorMin = Vector2.zero; ending.anchorMax = Vector2.one;
                ending.offsetMin = ending.offsetMax = Vector2.zero;
                UIBlock(ending, Color.black);
                var artRect = UIRect("Thanks for Playing Artwork", ending, Vector2.zero, Vector2.zero);
                var image = artRect.gameObject.AddComponent<RawImage>();
                image.texture = artwork;
                image.color = Color.white;
                image.raycastTarget = false;
                var fit = artRect.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)artwork.width / artwork.height;
            }
            else
            {
            UIBlock(UIRect("Upper rule", ending, new Vector2(0, 218), new Vector2(720, 3)), Green);
            UILabel("Signal received", ending, new Vector2(0, 174), new Vector2(800, 42), "SIGNAL RECEIVED", 3, Green);
            UILabel("You made it", ending, new Vector2(0, 75), new Vector2(840, 90), "YOU MADE IT", 8, Cream);
            UILabel("Mountain rescue", ending, new Vector2(0, -27), new Vector2(800, 36), "MOUNTAIN RESCUE", 3, Cream);
            UILabel("Survivors extracted", ending, new Vector2(0, -77), new Vector2(840, 30), VAMainMenu.VAGameMode.IsSinglePlayer ? "SURVIVOR EXTRACTED" : "BOTH SURVIVORS EXTRACTED", 2, Cream);
            UILabel("End of transmission", ending, new Vector2(0, -174), new Vector2(800, 28), "END OF TRANSMISSION", 2, Green);
            UIBlock(UIRect("Lower rule", ending, new Vector2(0, -218), new Vector2(720, 3)), Green);
            soloLabel = UILabel("Solo test", ending, new Vector2(0, -260), new Vector2(800, 20), "SOLO EDITOR TEST", 1, Green).gameObject;
            }

            var subtitle = UIRect("Rescue Response Subtitle", overlayCanvas.transform, new Vector2(0, 80), new Vector2(800, 104));
            subtitle.anchorMin = subtitle.anchorMax = new Vector2(.5f, 0);
            subtitlePanel = subtitle.gameObject;
            UIBlock(subtitle, new Color32(6, 12, 10, 244));
            UIBlock(UIRect("Subtitle stripe", subtitle, new Vector2(-398, 0), new Vector2(4, 104)), Green);
            UILabel("Rescue response title", subtitle, new Vector2(0, 29), new Vector2(756, 25), "MOUNTAIN RESCUE // INBOUND", 2, Green);
            UILabel("Rescue response words", subtitle, new Vector2(0, -15), new Vector2(756, 48),
                "WE HAVE YOUR SIGNAL. HOLD POSITION.\nRESCUE IS ON THE WAY.", 2, Cream);
        }

        private static RectTransform UIRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }

        private static void UIBlock(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false;
        }

        private static CabinPixelText UILabel(string name, Transform parent, Vector2 position, Vector2 size, string text, int pixels, Color color)
        {
            var label = UIRect(name, parent, position, size).gameObject.AddComponent<CabinPixelText>();
            label.text = text; label.pixelSize = pixels;
            label.color = color; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            return label;
        }

        private void OnDisable()
        {
            if (puzzle != null) puzzle.StateChanged -= Changed;
            if (staticSource != null) staticSource.Stop();
            if (effectsSource != null) effectsSource.Stop();
            if (rotorSource != null) rotorSource.Stop();
            if (helicopter != null) helicopter.gameObject.SetActive(false);
            if (overlayCanvas != null) overlayCanvas.SetActive(false);
            snapshot = null;
            hasSnapshot = false;
        }
        private void OnDestroy()
        {
            if (overlayCanvas != null) Destroy(overlayCanvas);
        }
    }
}

