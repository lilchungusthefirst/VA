using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VALockedCabin;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace VAGeneratorWiring
{
    /// <summary>Local presentation. The existing player integration owns the modal input lease.</summary>
    [DisallowMultipleComponent]
    public sealed class GeneratorWiringUI : MonoBehaviour
    {
        public event Action<int, int> Connected;
        public event Action Closed;
        public bool IsOpen { get; private set; }
        public bool SoloTestMode { get; set; }

        private static readonly Color Ink = new Color32(230, 226, 205, 255);
        private static readonly Color Muted = new Color32(144, 153, 149, 255);
        private static readonly Color Amber = new Color32(238, 187, 69, 255);
        private static readonly Color Good = new Color32(146, 207, 134, 255);
        private static readonly Color Bad = new Color32(246, 133, 109, 255);
        private static readonly Color[] WireColors = {
            new Color32(218, 80, 65, 255), new Color32(93, 160, 226, 255), new Color32(232, 195, 77, 255)
        };
        private static readonly string[] WireNames = { "01  RED", "02  BLUE", "03  YELLOW" };
        private readonly GeneratorWireHandle[] handles = new GeneratorWireHandle[3];
        private readonly Image[] handleFrames = new Image[3];
        private readonly Image[] terminalLamps = new Image[3];
        private readonly GeneratorWireGraphic[] cables = new GeneratorWireGraphic[3];
        private readonly int[] connections = { -1, -1, -1 };
        private GameObject canvasObject, ownedEventSystem;
        private RectTransform board;
        private CabinPixelText status, parts, instruction, progress;
        private GeneratorWireGraphic ghost;
        private int selected = -1, dragWire = -1;
        private bool ready, complete, powered, pending;
        private float pendingUntil, suppressClickUntil;

        public void Show()
        {
            EnsureBuilt();
            EnsureEventSystem();
            IsOpen = true;
            canvasObject.SetActive(true);
            CancelDrag();
            Refresh();
        }

        /// <summary>Silent close. The integration must restore its own input/cursor lease.</summary>
        public void Hide()
        {
            IsOpen = false;
            pending = false;
            selected = -1;
            CancelDrag();
            if (canvasObject != null) canvasObject.SetActive(false);
        }

        public void SetSnapshot(GeneratorSnapshot snapshot)
        {
            EnsureBuilt();
            pending = false;
            if (snapshot == null)
            {
                ready = complete = powered = false;
                for (int i = 0; i < connections.Length; i++) connections[i] = -1;
                parts.text = "FUSE: --       WIRE SPOOL: --";
                SetStatus("WAITING FOR GENERATOR STATE", true);
                Refresh();
                return;
            }
            ready = snapshot.fuseInstalled && snapshot.spoolInstalled;
            complete = snapshot.wiringComplete;
            powered = snapshot.powered;
            parts.text = "FUSE: " + (snapshot.fuseInstalled ? "INSTALLED" : "MISSING") +
                "       WIRE SPOOL: " + (snapshot.spoolInstalled ? "INSTALLED" : "MISSING");
            for (int i = 0; i < 3; i++) connections[i] = snapshot.connections != null && snapshot.connections.Length == 3 ? snapshot.connections[i] : -1;
            if (complete) selected = -1;
            if (powered) SetStatus("POWER ONLINE // TOWER AND RADIO ENABLED");
            else if (snapshot.starting) SetStatus("STARTING // KEEP THE SAFETY LEVER HELD");
            else if (complete) SetStatus("CIRCUIT COMPLETE // CLOSE PANEL TO START");
            else if (!ready) SetStatus("INSTALL THE FUSE AND WIRE SPOOL FIRST", true);
            else SetStatus("USE THE SERVICE NOTE TO MATCH THE TERMINALS");
            Refresh();
        }

        public void SetStatus(string text, bool error = false)
        {
            EnsureBuilt();
            pending = false;
            status.text = text ?? "";
            status.color = error ? Bad : (complete ? Good : Amber);
        }

        internal void SelectWire(int wire)
        {
            if (Time.unscaledTime < suppressClickUntil || !CanEdit(wire)) return;
            selected = selected == wire ? -1 : wire;
            SetStatus(selected < 0 ? "SELECT A WIRE OR DRAG ITS PLUG" : "SELECT TERMINAL A, B OR C");
            Refresh();
        }

        internal void ClickTerminal(int terminal)
        {
            if (Time.unscaledTime < suppressClickUntil || selected < 0) return;
            SendConnection(selected, terminal);
        }

        internal void BeginWireDrag(int wire, PointerEventData eventData)
        {
            if (!CanEdit(wire) || eventData.button != PointerEventData.InputButton.Left) return;
            selected = dragWire = wire;
            ghost.gameObject.SetActive(true);
            DragWire(eventData);
            Refresh();
        }

        internal void DragWire(PointerEventData eventData)
        {
            if (dragWire < 0 || !IsOpen) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(board, eventData.position, eventData.pressEventCamera, out Vector2 end))
            {
                end.x = Mathf.Clamp(end.x, -390, 390);
                end.y = Mathf.Clamp(end.y, -148, 130);
                ghost.SetPath(Source(dragWire), end, -80 + dragWire * 60, WireColors[dragWire], true);
            }
        }

        internal void DropWire(int terminal, PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || dragWire < 0) return;
            SendConnection(dragWire, terminal);
        }

        internal void EndWireDrag()
        {
            suppressClickUntil = Time.unscaledTime + .1f;
            CancelDrag();
            Refresh();
        }

        private void SendConnection(int wire, int terminal)
        {
            if (!CanEdit(wire) || terminal < 0 || terminal > 2) return;
            if (Connected == null) { SetStatus("GENERATOR CONNECTION UNAVAILABLE", true); return; }
            pending = true;
            pendingUntil = Time.unscaledTime + 8;
            selected = -1;
            status.text = "CHECKING CONNECTION...";
            status.color = Amber;
            // Do not connect locally: only an authoritative snapshot changes cable routing.
            Connected.Invoke(wire, terminal);
            Refresh();
        }

        private bool CanEdit(int wire) => IsOpen && isActiveAndEnabled && ready && !complete && !powered && !pending && wire >= 0 && wire < 3;
        private static Vector2 Source(int wire) => new Vector2(-183, 72 - wire * 88);
        private static Vector2 Destination(int terminal) => new Vector2(228, 72 - terminal * 88);

        private void CancelDrag()
        {
            dragWire = -1;
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            if (canvasObject == null) return;
            int count = 0;
            for (int i = 0; i < 3; i++)
            {
                bool attached = connections[i] >= 0 && connections[i] < 3;
                if (attached) count++;
                handleFrames[i].color = selected == i ? Amber : (Color)new Color32(78, 88, 84, 255);
                cables[i].gameObject.SetActive(attached);
                if (attached) cables[i].SetPath(Source(i), Destination(connections[i]), -80 + i * 60, WireColors[i], false);
                bool terminalConnected = false;
                for (int j = 0; j < 3; j++) if (connections[j] == i) terminalConnected = true;
                terminalLamps[i].color = terminalConnected ? Good : (Color)new Color32(56, 66, 56, 255);
            }
            progress.text = complete ? "03 / 03  VERIFIED" : count.ToString("00") + " / 03  CONNECTED";
            progress.color = complete ? Good : Amber;
            instruction.text = complete ? (SoloTestMode ?
                "SOLO TEST: LATCH LEVER WITH F, THEN WALK TO START" :
                "PLAYER 1: HOLD SAFETY LEVER    PLAYER 2: PRESS START") :
                "DRAG A PLUG TO A TERMINAL // OR CLICK WIRE, THEN TERMINAL";
        }

        private void Update()
        {
            if (!IsOpen || !pending || Time.unscaledTime < pendingUntil) return;
            SetStatus("NO REPLY // TRY THE CONNECTION AGAIN", true);
        }

        private void RequestClose()
        {
            if (!IsOpen) return;
            if (Closed != null) Closed.Invoke(); else Hide();
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            ownedEventSystem = new GameObject("Generator UI Event System", typeof(EventSystem));
            ownedEventSystem.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
            ownedEventSystem.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
            ownedEventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        private void EnsureBuilt()
        {
            if (canvasObject != null) return;
            canvasObject = new GameObject("Generator Wiring Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 350;
            canvas.pixelPerfect = true;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 600);
            // Expand preserves the full 960x600 design on both narrow and wide screens.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var dim = Rect("Modal Shade", canvasObject.transform, Vector2.zero, Vector2.zero);
            Stretch(dim);
            Fill(dim, new Color32(5, 8, 11, 231), true);
            var panel = Rect("Service Panel", dim, Vector2.zero, new Vector2(864, 520));
            Fill(panel, new Color32(24, 31, 33, 255));
            Bevel(panel, new Vector2(864, 520), new Color32(103, 112, 106, 255));
            Fill(Rect("Header", panel, new Vector2(0, 218), new Vector2(852, 72)), new Color32(43, 52, 49, 255));
            Fill(Rect("Amber Rule", panel, new Vector2(0, 180), new Vector2(852, 4)), Amber);
            Label("Title", panel, new Vector2(-37, 226), new Vector2(746, 28), "GENERATOR // WIRING PANEL", 3, Ink, TextAnchor.MiddleLeft);
            Label("Subtitle", panel, new Vector2(-37, 199), new Vector2(746, 16), "ALPINE RESCUE SERVICE    /    CIRCUIT 03", 1, Muted, TextAnchor.MiddleLeft);
            MakeButton("Close", panel, new Vector2(389, 219), new Vector2(48, 46), "X", RequestClose);
            parts = Label("Installed Parts", panel, new Vector2(-92, 151), new Vector2(622, 22), "FUSE: --       WIRE SPOOL: --", 2, Ink, TextAnchor.MiddleLeft);
            progress = Label("Progress", panel, new Vector2(288, 151), new Vector2(222, 22), "00 / 03  CONNECTED", 2, Amber, TextAnchor.MiddleRight);

            board = Rect("Wiring Board", panel, new Vector2(0, -3), new Vector2(810, 282));
            Fill(board, new Color32(13, 20, 23, 255));
            Bevel(board, new Vector2(810, 282), new Color32(54, 67, 66, 255));
            for (int x = -160; x <= 200; x += 20)
                Fill(Rect("Grid", board, new Vector2(x, 0), new Vector2(1, 270)), new Color32(24, 36, 38, 255));
            for (int y = -120; y <= 120; y += 20)
                Fill(Rect("Grid", board, new Vector2(28, y), new Vector2(390, 1)), new Color32(24, 36, 38, 255));
            for (int i = 0; i < 3; i++)
            {
                cables[i] = MakeCable("Connected Wire " + i);
                cables[i].gameObject.SetActive(false);
            }
            ghost = MakeCable("Dragged Wire");
            ghost.gameObject.SetActive(false);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var wire = Rect("Wire " + WireNames[i], board, new Vector2(-282, 72 - i * 88), new Vector2(184, 62));
                handleFrames[i] = Fill(wire, new Color32(78, 88, 84, 255), true);
                Fill(Rect("Wire Face", wire, Vector2.zero, new Vector2(176, 54)), new Color32(34, 43, 44, 255));
                Fill(Rect("Color Stripe", wire, new Vector2(-75, 0), new Vector2(10, 42)), WireColors[i]);
                Label("Wire Name", wire, new Vector2(1, 4), new Vector2(140, 22), WireNames[i], 2, Ink);
                Label("Wire Hint", wire, new Vector2(1, -17), new Vector2(140, 12), "DRAG / SELECT", 1, Muted);
                Fill(Rect("Wire Plug", wire, new Vector2(95, 0), new Vector2(16, 22)), WireColors[i]);
                handles[i] = wire.gameObject.AddComponent<GeneratorWireHandle>();
                handles[i].Initialize(this, index);

                var socket = Rect("Terminal " + (char)('A' + i), board, new Vector2(301, 72 - i * 88), new Vector2(146, 62));
                Fill(socket, new Color32(73, 85, 82, 255), true);
                Fill(Rect("Terminal Face", socket, Vector2.zero, new Vector2(138, 54)), new Color32(37, 46, 46, 255));
                Fill(Rect("Socket Recess", socket, new Vector2(-66, 0), new Vector2(20, 28)), new Color32(4, 9, 11, 255));
                terminalLamps[i] = Fill(Rect("Terminal Lamp", socket, new Vector2(56, 0), new Vector2(9, 9)), new Color32(56, 66, 56, 255));
                Label("Terminal Label", socket, new Vector2(-4, 4), new Vector2(104, 26), "" + (char)('A' + i), 3, Ink);
                Label("Terminal Number", socket, new Vector2(-4, -17), new Vector2(104, 12), "TERMINAL", 1, Muted);
                socket.gameObject.AddComponent<GeneratorWireSocket>().Initialize(this, index);
            }
            instruction = Label("Instructions", panel, new Vector2(0, -170), new Vector2(806, 22), "", 2, Muted);
            Fill(Rect("Status Well", panel, new Vector2(0, -210), new Vector2(810, 42)), new Color32(10, 16, 19, 255));
            status = Label("Status", panel, new Vector2(0, -210), new Vector2(792, 30), "WAITING FOR GENERATOR STATE", 2, Amber);
            Label("Footer", panel, new Vector2(0, -245), new Vector2(806, 18), "ESC / TAB CLOSE    //    CHECK THE SERVICE NOTE BEFORE CONNECTING", 1, Muted);
            for (int i = 0; i < 4; i++)
            {
                var screw = Rect("Panel Screw", panel, new Vector2(i % 2 == 0 ? -421 : 421, i < 2 ? 248 : -248), new Vector2(8, 8));
                Fill(screw, new Color32(130, 139, 128, 255));
                Fill(Rect("Screw Slot", screw, Vector2.zero, new Vector2(6, 2)), new Color32(22, 31, 33, 255));
            }
            canvasObject.SetActive(false);
            Refresh();
        }

        private GeneratorWireGraphic MakeCable(string name)
        {
            var rect = Rect(name, board, Vector2.zero, board.sizeDelta);
            var line = rect.gameObject.AddComponent<GeneratorWireGraphic>();
            line.raycastTarget = false;
            return line;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Fill(RectTransform rect, Color tint, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = tint; image.raycastTarget = raycast;
            return image;
        }

        private static CabinPixelText Label(string name, Transform parent, Vector2 position, Vector2 size, string text, int pixels, Color tint, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(name, parent, position, size).gameObject.AddComponent<CabinPixelText>();
            label.text = text; label.pixelSize = pixels; label.color = tint;
            label.alignment = alignment; label.raycastTarget = false;
            return label;
        }

        private static void Bevel(Transform parent, Vector2 size, Color light)
        {
            Fill(Rect("Top Edge", parent, new Vector2(0, size.y * .5f - 2), new Vector2(size.x, 4)), light);
            Fill(Rect("Left Edge", parent, new Vector2(-size.x * .5f + 2, 0), new Vector2(4, size.y)), light);
            Fill(Rect("Bottom Edge", parent, new Vector2(0, -size.y * .5f + 2), new Vector2(size.x, 4)), Color.black);
            Fill(Rect("Right Edge", parent, new Vector2(size.x * .5f - 2, 0), new Vector2(4, size.y)), Color.black);
        }

        private static void MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string text, Action action)
        {
            var rect = Rect(name, parent, position, size);
            var fill = Fill(rect, new Color32(77, 69, 52, 255), true);
            Bevel(rect, size, new Color32(155, 140, 99, 255));
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.onClick.AddListener(() => action());
            Label("Label", rect, Vector2.zero, size - new Vector2(8, 8), text, 3, Amber);
        }

        private void OnDisable()
        {
            bool wasOpen = IsOpen;
            Hide();
            if (wasOpen) Closed?.Invoke();
        }

        private void OnDestroy()
        {
            if (canvasObject != null)
            {
                if (Application.isPlaying) Destroy(canvasObject); else DestroyImmediate(canvasObject);
            }
            if (ownedEventSystem != null)
            {
                if (Application.isPlaying) Destroy(ownedEventSystem); else DestroyImmediate(ownedEventSystem);
            }
        }
    }
}
