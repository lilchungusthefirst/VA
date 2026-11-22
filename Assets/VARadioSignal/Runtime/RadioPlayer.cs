using UnityEngine;
using VALockedCabin;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VARadioSignal
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-310)]
    public sealed class RadioPlayer : MonoBehaviour
    {
        public CabinInteractor interactor;
        public VAGameplayBridge modalBridge;
        public RadioPanelUI ui;
        public RadioPuzzleState puzzle;
        public string actorId = "local-player";
        public bool localOwner = true;
        public Transform rescueView;
        public bool IsOpen => active != null && ui != null && ui.IsOpen;
        public bool IsBusy => active != null || releasing || cinematic;
        public bool AuthorityCanAct => isActiveAndEnabled && interactor != null &&
            (interactor.isActiveAndEnabled || !localOwner) && interactor.gameplay != null &&
            interactor.gameplay.health != null && interactor.gameplay.health.isActiveAndEnabled &&
            !interactor.gameplay.health.IsUnconscious && interactor.gameplay.movement != null &&
            interactor.gameplay.movement.isActiveAndEnabled && interactor.gameplay.movement.IsGrounded &&
            !interactor.gameplay.movement.IsClimbing;
        private RadioAction active;
        private int openedFrame, closeFrame;
        private float heartbeatAt, nextTuneAt;
        private bool releasing, registered, cinematic;
        private string observedSession;
        private Vector3 cameraPosition;
        private Quaternion cameraRotation;
        private bool cameraSaved;
        private Renderer[] heldRenderers;
        private bool[] rendererStates;
        private Canvas[] gameplayCanvases;
        private bool[] canvasStates;

        private void OnEnable()
        {
            if (puzzle != null)
            {
                registered = puzzle.Register(this); observedSession = puzzle.Snapshot.sessionId;
                puzzle.StateChanged += Changed; puzzle.Feedback += Feedback;
            }
            if (ui != null) { ui.Tuned += Tune; ui.Transmitted += Transmit; ui.Closed += Close; }
            if (puzzle != null) Changed(puzzle.Snapshot);
        }
        private void Start() { if (!registered && puzzle != null) registered = puzzle.Register(this); }
        public bool Open(RadioAction source)
        {
            if (!localOwner || !registered || IsBusy || source == null || ui == null || modalBridge == null ||
                interactor == null || ReferenceEquals(modalBridge, interactor.gameplay) || !modalBridge.TryAcquire()) return false;
            var result = puzzle.Request(this, RadioCommandKind.Begin, source.station);
            if (result != RadioResult.Accepted && result != RadioResult.Pending)
            { modalBridge.Release(); return false; }
            active = source; openedFrame = Time.frameCount; heartbeatAt = Time.unscaledTime + .25f;
            ui.Show(source.station, puzzle.SoloMode); ui.SetSnapshot(puzzle.Snapshot);
            if (result == RadioResult.Pending) ui.SetStatus("WAITING FOR HOST...");
            return true;
        }
        public void Tune(float delta, float secondary)
        {
            if (!IsOpen || !modalBridge.CanContinue || puzzle == null) return;
            puzzle.Request(this, RadioCommandKind.Tune, active.station, delta, secondary);
        }
        public void Transmit()
        {
            if (IsOpen && active.station == RadioStation.Radio && modalBridge.CanContinue)
                puzzle.Request(this, RadioCommandKind.Transmit, active.station);
        }
        private void Changed(RadioSnapshot s)
        {
            if (observedSession != s.sessionId)
            {
                observedSession = s.sessionId;
                // A new session must not receive a closing command from the previous world.
                active = null; if (ui != null) ui.Hide();
                EndCinematic(); ReleaseNow();
            }
            if (IsOpen) ui.SetSnapshot(s);
            if (!s.powered && s.phase < RadioPhase.Rescue) { Close(); return; }
            // Present the current rescue state on a join; no event or request is replayed.
            if (localOwner && s.phase >= RadioPhase.Rescue) BeginCinematic();
        }
        private void Update()
        {
            if (!localOwner) return;
            if (puzzle == null || !puzzle.isActiveAndEnabled)
            { Close(); EndCinematic(); ReleaseNow(); return; }
            if (!cinematic && puzzle.Snapshot.phase >= RadioPhase.Rescue) BeginCinematic();
            if (cinematic)
            {
                if (modalBridge != null && !modalBridge.IsHeld) modalBridge.TryAcquire();
                return;
            }
            if (!AuthorityCanAct || !Application.isFocused || Time.timeScale <= 0)
            { Close(); ReleaseNow(); return; }
            if (active != null)
            {
                if (!IsOpen || !ui.isActiveAndEnabled || !active.isActiveAndEnabled ||
                    !modalBridge.CanContinue || interactor.FindTarget()?.action != active ||
                    !puzzle.Snapshot.powered || (Time.frameCount != openedFrame && ClosePressed()))
                { Close(); return; }
                if (Time.unscaledTime >= heartbeatAt)
                {
                    heartbeatAt = Time.unscaledTime + .25f;
                    var result = puzzle.Request(this, RadioCommandKind.Heartbeat, active.station);
                    if (result != RadioResult.Accepted && result != RadioResult.Pending) { Close(); return; }
                }
                if (Time.frameCount != openedFrame) TickTuning();
            }
            else if (ui != null && ui.IsOpen) ui.Hide();
            if (releasing && Time.frameCount > closeFrame && !ModalKeyHeld()) ReleaseNow();
        }
        private void TickTuning()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return;
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Transmit();
            if (Time.unscaledTime < nextTuneAt) return;
            float horizontal = (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) -
                               (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0);
            float vertical = (k.upArrowKey.isPressed || k.wKey.isPressed ? 1 : 0) -
                             (k.downArrowKey.isPressed || k.sKey.isPressed ? 1 : 0);
            if (horizontal == 0 && vertical == 0) return;
            nextTuneAt = Time.unscaledTime + .09f;
            if (active.station == RadioStation.Radio) Tune(horizontal * .05f, 0);
            else Tune(horizontal, vertical);
#endif
        }
        public void Close()
        {
            var old = active; active = null;
            if (ui != null) ui.Hide();
            if (old != null && puzzle != null) puzzle.Request(this, RadioCommandKind.End, old.station);
            releasing = modalBridge != null && modalBridge.IsHeld;
            closeFrame = Time.frameCount;
        }
        private void BeginCinematic()
        {
            if (cinematic) return;
            bool held = modalBridge != null && modalBridge.IsHeld;
            cinematic = true; Close(); releasing = false;
            // Keep diegetic world labels and high-order pause/network/ending overlays.
            // Disable only rendering, so HUD behaviour and health continue normally.
            gameplayCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            canvasStates = new bool[gameplayCanvases.Length];
            for (int i = 0; i < gameplayCanvases.Length; i++)
            {
                var canvas = gameplayCanvases[i];
                if (canvas.renderMode == RenderMode.WorldSpace || canvas.sortingOrder >= 32000)
                { gameplayCanvases[i] = null; continue; }
                canvasStates[i] = canvas.enabled;
                canvas.enabled = false;
            }
            if (!held && modalBridge != null) modalBridge.TryAcquire();
            if (rescueView != null && interactor != null && interactor.playerCamera != null)
            {
                var cam = interactor.playerCamera.transform;
                cameraPosition = cam.localPosition; cameraRotation = cam.localRotation; cameraSaved = true;
                heldRenderers = modalBridge != null && modalBridge.movement != null ? modalBridge.movement.GetComponentsInChildren<Renderer>(true) : cam.GetComponentsInChildren<Renderer>(true);
                rendererStates = new bool[heldRenderers.Length];
                for (int n = 0; n < heldRenderers.Length; n++)
                { rendererStates[n] = heldRenderers[n].enabled; heldRenderers[n].enabled = false; }
            }
        }
        private void LateUpdate()
        {
            if (cinematic && cameraSaved && rescueView != null && interactor != null && interactor.playerCamera != null)
                interactor.playerCamera.transform.SetPositionAndRotation(rescueView.position, rescueView.rotation);
            else if (localOwner && !AuthorityCanAct) { Close(); ReleaseNow(); }
        }
        private void EndCinematic()
        {
            if (gameplayCanvases != null && canvasStates != null)
                for (int i = 0; i < gameplayCanvases.Length; i++)
                    if (gameplayCanvases[i] != null) gameplayCanvases[i].enabled = canvasStates[i];
            gameplayCanvases = null; canvasStates = null;
            if (cameraSaved && interactor != null && interactor.playerCamera != null)
            { interactor.playerCamera.transform.localPosition = cameraPosition; interactor.playerCamera.transform.localRotation = cameraRotation; }
            if (heldRenderers != null && rendererStates != null)
                for (int n = 0; n < heldRenderers.Length; n++)
                    if (heldRenderers[n] != null) heldRenderers[n].enabled = rendererStates[n];
            heldRenderers = null; rendererStates = null;
            cameraSaved = false; cinematic = false;
        }
        private void ReleaseNow() { if (modalBridge != null) modalBridge.Release(); releasing = false; }
        private void Feedback(string id, RadioResult result)
        {
            if (!localOwner || id != actorId || ui == null || result == RadioResult.Accepted) return;
            string message = result == RadioResult.NeedPartner ? "TWO DIFFERENT OPERATORS REQUIRED" :
                result == RadioResult.NotPowered ? "GENERATOR POWER LOST" :
                result == RadioResult.Unstable ? "HOLD AT LEAST 95% SIGNAL FOR 3 SECONDS" :
                result == RadioResult.NotReady ? "TUNE BOTH STATIONS AND HOLD A STRONG SIGNAL" :
                result == RadioResult.Busy ? "STATION IN USE BY YOUR PARTNER" :
                result == RadioResult.Pending ? "WAITING FOR HOST..." :
                result == RadioResult.Stale ? "STATE CHANGED // TRY AGAIN" : "RADIO ACTION UNAVAILABLE";
            ui.SetStatus(message);
        }
        private void OnApplicationFocus(bool focus)
        { if (!focus && localOwner && !cinematic) { Close(); ReleaseNow(); } }
        private void OnDisable()
        {
            Close(); EndCinematic(); ReleaseNow();
            if (puzzle != null) { puzzle.StateChanged -= Changed; puzzle.Feedback -= Feedback; puzzle.Unregister(this); }
            if (ui != null) { ui.Tuned -= Tune; ui.Transmitted -= Transmit; ui.Closed -= Close; }
            registered = false;
        }
        private static bool ClosePressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && (k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame);
#else
            return false;
#endif
        }
        private static bool ModalKeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            return (m != null && (m.leftButton.isPressed || m.rightButton.isPressed)) ||
                (k != null && (k.fKey.isPressed || k.eKey.isPressed || k.tabKey.isPressed || k.escapeKey.isPressed ||
                k.enterKey.isPressed || k.numpadEnterKey.isPressed || k.digit1Key.isPressed || k.digit2Key.isPressed ||
                k.digit3Key.isPressed || k.digit4Key.isPressed || k.aKey.isPressed || k.dKey.isPressed ||
                k.wKey.isPressed || k.sKey.isPressed || k.leftArrowKey.isPressed || k.rightArrowKey.isPressed ||
                k.upArrowKey.isPressed || k.downArrowKey.isPressed));
#else
            return false;
#endif
        }
    }
}

