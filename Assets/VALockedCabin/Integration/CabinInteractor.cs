using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace VALockedCabin
{
    // Earlier than BackpackDragDrop (-100), HotbarController (0), and consumables (200).
    [DefaultExecutionOrder(-250), DisallowMultipleComponent]
    public sealed class CabinInteractor : MonoBehaviour
    {
        public Camera playerCamera;
        public Transform playerRoot;
        public VAGameplayBridge gameplay;
        public CabinLockUI ui;
        [Tooltip("Optional local checklist. Counts each successfully opened physical clue book once.")]
        public CabinQuestProgress quests;
        [Min(.1f)] public float interactionDistance = 2.5f;
        [Tooltip("Include walls and items, not only puzzle objects. Own player colliders are skipped.")]
        public LayerMask raycastLayers = ~0;
        [Min(1)] public float remoteReplyTimeout = 8f;
        private CabinInteractable active;
        private CabinBookView activeBook;
        private bool bookSession;
        private CabinSharedState subscribedState;
        private int openedFrame, releaseAfterFrame = -1;
        private float successCloseAt = -1, pendingUntil = -1, nextSubmitAt;
        private int responseVersion;
        public bool IsViewing => active != null;
        // Read-only observation for contextual help, including actions without a screen.
        public int LastInteractionFrame { get; private set; } = -1;

        private void OnEnable()
        {
            if (ui == null) return;
            ui.Submitted += Submit;
            ui.Closed += Close;
        }

        private void Update()
        {
            if (ui == null || !ui.isActiveAndEnabled || gameplay == null || playerCamera == null)
            {
                if (active != null || bookSession) Close();
                if (gameplay != null && gameplay.IsHeld)
                { Close(); gameplay.Release(); releaseAfterFrame = -1; }
                return;
            }
            // Wait for a fresh frame AND released modal keys/mouse before returning gameplay input.
            if (releaseAfterFrame >= 0)
            {
                if (Time.frameCount > releaseAfterFrame && !ModalKeyHeld())
                {
                    gameplay.Release();
                    releaseAfterFrame = -1;
                }
                return;
            }
            if (active != null)
            {
                if (!ui.IsOpen) { Close(); return; }
                if (bookSession && (activeBook == null || !activeBook.isActiveAndEnabled || !activeBook.IsViewing))
                { Close(); return; }
                if (!gameplay.CanContinue || !active.isActiveAndEnabled || Time.timeScale <= 0f ||
                    (!IsSolved && (Vector3.Distance(playerRoot != null ? playerRoot.position : gameplay.movement.transform.position,
                        active.transform.position) > interactionDistance + .75f)))
                { Close(); return; }
                if (successCloseAt >= 0 && Time.unscaledTime >= successCloseAt) { Close(); return; }
                if (pendingUntil >= 0 && Time.unscaledTime >= pendingUntil)
                {
                    pendingUntil = -1; ui.SetBusy(false);
                    ui.SetStatus("NO REPLY. TRY AGAIN.", true);
                }
                if (Time.frameCount != openedFrame) ui.TickKeyboard();
                return;
            }
            // Also handles destruction of the active object while its panel was open.
            if (gameplay.IsHeld) { Close(); return; }
            if (!gameplay.CanInteract || Time.timeScale <= 0f) { ui.SetPrompt(""); return; }
            CabinInteractable target = FindTarget();
            bool canUse = target != null && target.CanOpen;
            if (target != null && target.kind == CabinInteractable.InteractionKind.Action)
            {
                canUse = canUse && target.action.CanInteract(this);
                ui.SetPrompt(target.action != null && target.action.isActiveAndEnabled ?
                    target.action.GetPrompt(this) : "");
            }
            else ui.SetPrompt(target == null ? "" : target.CanOpen ? target.prompt : "CABIN UNLOCKED");
            // Tab wins if pressed on the same frame as F; inventory remains its own system.
            if (canUse && InteractPressed() && !TabPressed()) Open(target);
        }

        public CabinInteractable FindTarget()
        {
            if (playerCamera == null) return null;
            // Begin at the eye: ViewportPointToRay starts at the near clip plane,
            // which can already be behind a door when this small player stands close.
            Ray ray = new Ray(playerCamera.transform.position,
                playerCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0)).direction);
            var hits = Physics.RaycastAll(ray, interactionDistance, raycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (playerRoot != null && hit.transform.IsChildOf(playerRoot)) continue;
                // Give an existing pickup exclusive ownership of F. Never interact through it.
                if (hit.collider.GetComponentInParent<VAHotbar.HotbarPickup>() != null) return null;
                var target = hit.collider.GetComponentInParent<CabinInteractable>();
                return target != null && target.isActiveAndEnabled ? target : null;
            }
            return null;
        }

        private bool IsSolved => active != null && active.kind == CabinInteractable.InteractionKind.CodeLock &&
                                 active.state != null && active.state.IsUnlocked;

        public bool Open(CabinInteractable target)
        {
            if (!isActiveAndEnabled || active != null || releaseAfterFrame >= 0 || ui == null ||
                target == null || !target.CanOpen || gameplay == null) return false;
            if (target.kind == CabinInteractable.InteractionKind.Action)
            {
                // Keep the existing grounded/alive/menu/input gates. Actions do not open
                // a panel or suspend movement, health, gravity, stamina, or item selection.
                if (!gameplay.CanInteract || !target.action.CanInteract(this)) return false;
                if (gameplay.hotbar != null) gameplay.hotbar.SuppressPickupThisFrame();
                target.action.Interact(this);
                LastInteractionFrame = Time.frameCount;
                return true;
            }
            CabinBookView requestedBook = target.kind == CabinInteractable.InteractionKind.Clue ? target.book : null;
            if (requestedBook != null && (!requestedBook.isActiveAndEnabled || requestedBook.IsViewing ||
                requestedBook.readViewPoint == null || !requestedBook.readViewPoint.gameObject.activeInHierarchy)) return false;
            if (!gameplay.TryAcquire()) return false;
            active = target; openedFrame = Time.frameCount;
            successCloseAt = pendingUntil = -1; nextSubmitAt = 0;
            ui.SetPrompt("");
            if (target.kind == CabinInteractable.InteractionKind.Clue)
            {
                if (requestedBook != null)
                {
                    activeBook = requestedBook;
                    bookSession = true;
                    if (!activeBook.Begin(playerCamera)) { Close(); return false; }
                    if (quests != null) quests.RecordBook(requestedBook.clueIndex);
                    ui.ShowWorldInspection("ESC / TAB RETURN TO THE MOUNTAIN");
                }
                else ui.ShowClue(target.title, target.clueText);
            }
            else
            {
                subscribedState = target.state;
                subscribedState.StateChanged += StateChanged;
                ui.ShowLock(target.title);
                if (subscribedState.IsUnlocked) ShowSuccess();
            }
            LastInteractionFrame = Time.frameCount;
            return true;
        }

        private void Submit(string code)
        {
            if (active == null || active.kind != CabinInteractable.InteractionKind.CodeLock ||
                active.state == null || !gameplay.CanContinue || pendingUntil >= 0 ||
                Time.unscaledTime < nextSubmitAt || successCloseAt >= 0) return;
            nextSubmitAt = Time.unscaledTime + .35f;
            int beforeResponse = responseVersion;
            CabinSubmitResult result = active.state.Submit(code);
            if (result == CabinSubmitResult.Pending)
            {
                if (responseVersion != beforeResponse) return;
                // An in-process host adapter may have published the success synchronously.
                if (active.state.IsUnlocked) ShowSuccess();
                else { pendingUntil = Time.unscaledTime + remoteReplyTimeout; ui.SetBusy(true); ui.SetStatus("CHECKING LOCK..."); }
            }
            else ReceiveSubmitResult(active.state, result);
        }

        // Optional transport response. Adapter must discard replies for older request IDs.
        // A success response NEVER unlocks locally; only the authoritative snapshot does that.
        public void ReceiveSubmitResult(CabinSharedState source, CabinSubmitResult result)
        {
            if (active == null || source != active.state || successCloseAt >= 0) return;
            responseVersion++;
            pendingUntil = -1;
            if (source.IsUnlocked) { ShowSuccess(); return; }
            ui.SetBusy(false);
            if (result == CabinSubmitResult.WrongCode) ui.SetStatus("WRONG CODE. TRY AGAIN.", true);
            else if (result == CabinSubmitResult.InvalidCode) ui.SetStatus("ENTER FOUR DIGITS.", true);
            else if (result == CabinSubmitResult.Unavailable) ui.SetStatus("LOCK CONNECTION UNAVAILABLE.", true);
            else if (result == CabinSubmitResult.Unlocked || result == CabinSubmitResult.AlreadyUnlocked)
            { ui.SetStatus("WAITING FOR DOOR STATE..."); ui.SetBusy(true); pendingUntil = Time.unscaledTime + remoteReplyTimeout; }
        }

        private void StateChanged(CabinSnapshot snapshot) { if (snapshot.unlocked) ShowSuccess(); }
        private void ShowSuccess()
        {
            if (ui == null || active == null) return;
            pendingUntil = -1; ui.SetBusy(true); ui.SetStatus("ACCESS GRANTED // CABIN UNLOCKED");
            if (successCloseAt < 0) successCloseAt = Time.unscaledTime + .8f;
        }

        public void Close()
        {
            EndBookView();
            Unsubscribe(); active = null;
            successCloseAt = pendingUntil = -1;
            if (ui != null) { ui.Close(); ui.SetPrompt(""); }
            if (gameplay != null && gameplay.IsHeld) releaseAfterFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            // Health can change later in the frame. Its cursor/disabled controls take precedence.
            if (gameplay != null && gameplay.IsHeld && !gameplay.CanContinue)
            {
                Close(); gameplay.Release(); releaseAfterFrame = -1;
            }
        }

        private void Unsubscribe()
        {
            if (subscribedState != null) subscribedState.StateChanged -= StateChanged;
            subscribedState = null;
        }
        private void EndBookView()
        {
            // Retain the view separately from the target: destroying the target must
            // still restore the player's camera before gameplay input is returned.
            if (activeBook != null) activeBook.End();
            activeBook = null;
            bookSession = false;
        }
        private void OnDisable()
        {
            EndBookView();
            Unsubscribe(); active = null; releaseAfterFrame = -1;
            if (ui != null) { ui.Submitted -= Submit; ui.Closed -= Close; ui.Close(); ui.SetPrompt(""); }
            if (gameplay != null) gameplay.Release();
        }
        private static bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F);
#else
            return false;
#endif
        }
        private static bool TabPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Tab);
#else
            return false;
#endif
        }
        private static bool ModalKeyHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            if (m != null && (m.leftButton.isPressed || m.rightButton.isPressed)) return true;
            return k != null && (k.fKey.isPressed || k.eKey.isPressed || k.tabKey.isPressed ||
                k.escapeKey.isPressed || k.enterKey.isPressed || k.numpadEnterKey.isPressed ||
                k.digit1Key.isPressed || k.digit2Key.isPressed || k.digit3Key.isPressed || k.digit4Key.isPressed ||
                k.numpad1Key.isPressed || k.numpad2Key.isPressed || k.numpad3Key.isPressed || k.numpad4Key.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetKey(KeyCode.F) ||
                Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Tab) || Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.Return);
#else
            return false;
#endif
        }
    }
}

