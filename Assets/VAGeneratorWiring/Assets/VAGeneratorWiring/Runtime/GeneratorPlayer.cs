using UnityEngine;
using VALockedCabin;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VAGeneratorWiring
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-300)]
    public sealed class GeneratorPlayer : MonoBehaviour
    {
        public CabinInteractor interactor;
        public VAGameplayBridge modalBridge;
        public GeneratorWiringUI wiringUI;
        public GeneratorPuzzleState puzzle;
        [Tooltip("Transport binds this to its authenticated connection before registering. Never accept an ID from a client request.")]
        public string actorId = "local-player";
        public bool localOwner = true;
        public bool IsBusy => panel != null || holding != null || releasing;
        public bool AuthorityCanAct => isActiveAndEnabled && interactor != null && (interactor.isActiveAndEnabled || !localOwner) &&
            interactor.gameplay != null && interactor.gameplay.health != null &&
            interactor.gameplay.health.isActiveAndEnabled && !interactor.gameplay.health.IsUnconscious &&
            interactor.gameplay.movement != null && interactor.gameplay.movement.isActiveAndEnabled &&
            interactor.gameplay.movement.IsGrounded && !interactor.gameplay.movement.IsClimbing;
        private GeneratorAction panel, holding;
        private bool releasing;
        private int openedFrame, closeFrame;
        private float heartbeatAt, messageUntil;
        private string message;
        private bool registered;
        private string observedSession;

        private void OnEnable()
        {
            if (puzzle != null) { registered = puzzle.Register(this); observedSession = puzzle.Snapshot.sessionId; puzzle.StateChanged += Changed; puzzle.Feedback += Feedback; }
            if (wiringUI != null) { wiringUI.Connected += Connect; wiringUI.Closed += ClosePanel; }
        }
        private void Start()
        {
            if (!registered && puzzle != null) registered = puzzle.Register(this);
        }
        public void OpenPanel(GeneratorAction source)
        {
            if (!localOwner || !registered || IsBusy || source == null || wiringUI == null || modalBridge == null ||
                interactor == null || ReferenceEquals(modalBridge, interactor.gameplay)) return;
            var s = puzzle.Snapshot;
            if (!s.fuseInstalled || !s.spoolInstalled) { Feedback(actorId, GeneratorResult.MissingParts); return; }
            if (!modalBridge.TryAcquire()) return;
            panel = source; openedFrame = Time.frameCount;
            wiringUI.SoloMode = puzzle.SoloMode;
            wiringUI.Show(); wiringUI.SetSnapshot(s);
        }
        public void BeginSafetyHold(GeneratorAction source)
        {
            if (!localOwner || !registered || IsBusy || source == null) return;
            if (puzzle.SoloMode)
            {
                bool latchedByMe = puzzle.Snapshot.holderId == actorId;
                var soloResult = puzzle.Request(this, latchedByMe ? GeneratorCommandKind.EndHold : GeneratorCommandKind.BeginHold);
                if (soloResult == GeneratorResult.Accepted)
                {
                    message = latchedByMe ? "LEVER RELEASED" : "LEVER LATCHED - WALK TO START";
                    messageUntil = Time.unscaledTime + 4f;
                }
                // No held-input session: releasing F and moving away must not unlatch it.
                return;
            }
            var result = puzzle.Request(this, GeneratorCommandKind.BeginHold);
            if (result == GeneratorResult.Accepted || result == GeneratorResult.Pending)
            { holding = source; heartbeatAt = Time.unscaledTime + .2f; }
        }
        private void Connect(int wire, int terminal)
        {
            if (panel != null && modalBridge != null && modalBridge.CanContinue)
                puzzle.Request(this, GeneratorCommandKind.Connect, wire, terminal);
        }
        private void Changed(GeneratorSnapshot snapshot)
        {
            if (observedSession != snapshot.sessionId)
            {
                observedSession = snapshot.sessionId;
                // No commands may leak from a former world into the newly joined session.
                holding = null; panel = null; message = null;
                if (wiringUI != null) wiringUI.Hide();
                ReleaseNow();
            }
            if (panel != null && wiringUI != null) wiringUI.SetSnapshot(snapshot);
            if (snapshot.powered) EndHold();
        }
        private void Update()
        {
            if (!localOwner) return;
            if (!AuthorityCanAct || !Application.isFocused || Time.timeScale <= 0)
            { ClosePanel(); EndHold(); ReleaseNow(); return; }
            if (panel == null && wiringUI != null && wiringUI.IsOpen) ClosePanel();
            if (panel == null && !releasing && modalBridge != null && modalBridge.IsHeld)
            { releasing = true; closeFrame = Time.frameCount; }
            if (panel != null)
            {
                if (wiringUI == null || !wiringUI.isActiveAndEnabled || !wiringUI.IsOpen ||
                    modalBridge == null || !modalBridge.CanContinue || !panel.isActiveAndEnabled ||
                    interactor.FindTarget()?.action != panel || (Time.frameCount != openedFrame && ClosePressed()))
                    ClosePanel();
            }
            if (holding != null)
            {
                if (!FIsHeld() || !holding.isActiveAndEnabled || interactor.FindTarget()?.action != holding ||
                    !interactor.gameplay.CanInteract)
                    EndHold();
                else if (Time.unscaledTime >= heartbeatAt)
                {
                    heartbeatAt = Time.unscaledTime + .2f;
                    var result = puzzle.Request(this, GeneratorCommandKind.Heartbeat);
                    if (result != GeneratorResult.Accepted && result != GeneratorResult.Pending) EndHold();
                }
            }
            if (releasing && Time.frameCount > closeFrame && !ModalKeyHeld()) ReleaseNow();
        }
        private void LateUpdate()
        {
            if (localOwner && !AuthorityCanAct) { ClosePanel(); EndHold(); ReleaseNow(); }
        }
        public void ClosePanel()
        {
            if (panel == null && (wiringUI == null || !wiringUI.IsOpen)) return;
            panel = null;
            if (wiringUI != null) wiringUI.Hide();
            releasing = modalBridge != null && modalBridge.IsHeld; closeFrame = Time.frameCount;
        }
        private void ReleaseNow()
        {
            if (modalBridge != null) modalBridge.Release(); // Existing bridge will not restore unconscious controls.
            releasing = false;
        }
        private void EndHold()
        {
            if (holding == null) return;
            holding = null;
            if (puzzle != null) puzzle.Request(this, GeneratorCommandKind.EndHold);
        }
        private void Feedback(string actor, GeneratorResult result)
        {
            if (!localOwner || actor != actorId) return;
            switch (result)
            {
                case GeneratorResult.Accepted: message = "GENERATOR UPDATED"; break;
                case GeneratorResult.AlreadyDone: message = "ALREADY INSTALLED / COMPLETE"; break;
                case GeneratorResult.MissingParts: message = "COLLECT FUSE + WIRE SPOOL FROM THE LANTERN CAVE"; break;
                case GeneratorResult.WrongWire: message = "WRONG TERMINAL // WIRES RESET"; break;
                case GeneratorResult.HoldTooShort: message = puzzle != null && puzzle.SoloMode ?
                    "WAIT 1.5 SECONDS AFTER LATCHING THE LEVER" : "PARTNER MUST HOLD THE LEVER FOR 1.5 SECONDS"; break;
                case GeneratorResult.NeedPartner: message = "A DIFFERENT PLAYER MUST PRESS START"; break;
                case GeneratorResult.Pending: message = "WAITING FOR HOST..."; break;
                case GeneratorResult.Stale: message = "STATE CHANGED // TRY AGAIN"; break;
                case GeneratorResult.Busy: message = "LEVER IN USE / ENGINE STARTING"; break;
                case GeneratorResult.NotReady: message = puzzle != null && puzzle.SoloMode ?
                    "INSTALL PARTS, CONNECT WIRES, THEN LATCH SAFETY LEVER" : "INSTALL PARTS, CONNECT WIRES, THEN HOLD SAFETY LEVER"; break;
                default: message = "ACTION UNAVAILABLE // CHECK CONNECTION AND DISTANCE"; break;
            }
            messageUntil = Time.unscaledTime + 3.5f;
            if (panel != null && wiringUI != null && result != GeneratorResult.Pending)
                wiringUI.SetStatus(message, result != GeneratorResult.Accepted && result != GeneratorResult.Pending);
        }
        private void OnGUI()
        {
            if (!localOwner || panel != null || string.IsNullOrEmpty(message) || Time.unscaledTime > messageUntil) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Box(new Rect(Screen.width * .2f, Screen.height * .72f, Screen.width * .6f, 54), message, style);
        }
        private void OnDisable()
        {
            ClosePanel(); EndHold(); ReleaseNow();
            if (puzzle != null) { puzzle.StateChanged -= Changed; puzzle.Feedback -= Feedback; puzzle.Unregister(this); }
            if (wiringUI != null) { wiringUI.Connected -= Connect; wiringUI.Closed -= ClosePanel; }
            registered = false;
        }
        private void OnApplicationFocus(bool focus) { if (!focus && localOwner) { ClosePanel(); EndHold(); ReleaseNow(); } }
        private static bool FIsHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.fKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.F);
#else
            return false;
#endif
        }
        private static bool ClosePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab);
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
                    k.digit3Key.isPressed || k.digit4Key.isPressed || k.numpad1Key.isPressed || k.numpad2Key.isPressed ||
                    k.numpad3Key.isPressed || k.numpad4Key.isPressed));
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.anyKey;
#else
            return false;
#endif
        }
    }
}
