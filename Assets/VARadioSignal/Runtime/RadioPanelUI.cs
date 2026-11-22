using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using VALockedCabin;

namespace VARadioSignal
{
    /// <summary>Presentation only. RadioPlayer owns the input lease and sends all requests.</summary>
    [DisallowMultipleComponent]
    public sealed class RadioPanelUI : MonoBehaviour
    {
        public event Action<float, float> Tuned;
        public event Action Transmitted;
        public event Action Closed;
        public bool IsOpen { get; private set; }
        public RadioStation Station { get; private set; }
        private GameObject canvasObject, radioControls, antennaControls;
        private CabinPixelText title, reading, signal, status, partner, stability, mode;
        private Image[] segments = new Image[40];
        private Button transmit;
        private RadioSnapshot snapshot;
        private bool solo;
        private float feedbackUntil;
        private static readonly Color Ink = new Color32(227, 229, 207, 255);
        private static readonly Color Amber = new Color32(238, 184, 67, 255);
        private static readonly Color Green = new Color32(150, 233, 164, 255);
        private static readonly Color Muted = new Color32(137, 155, 149, 255);
        public void Show(RadioStation station, bool soloMode)
        {
            EnsureBuilt(); Station = station; solo = soloMode; IsOpen = true;
            canvasObject.SetActive(true); feedbackUntil = 0;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Refresh();
        }
        public void Hide()
        {
            IsOpen = false;
            if (canvasObject != null) canvasObject.SetActive(false);
        }
        public void SetSnapshot(RadioSnapshot value) { snapshot = value; if (IsOpen) Refresh(); }
        public void SetStatus(string message)
        {
            EnsureBuilt(); status.text = message; status.color = Amber; feedbackUntil = Time.unscaledTime + 2.5f;
        }
        private void Refresh()
        {
            if (canvasObject == null) return;
            bool radio = Station == RadioStation.Radio;
            title.text = radio ? "EMERGENCY // FIELD RADIO" : "ROOFTOP // ANTENNA CONTROL";
            radioControls.SetActive(radio); antennaControls.SetActive(!radio);
            mode.text = solo ? "SOLO // ALIGN ANTENNA, THEN USE RADIO" : "CO-OP // ONE OPERATOR AT EACH STATION";
            if (snapshot == null) return;
            reading.text = radio ? snapshot.frequency.ToString("000.00", System.Globalization.CultureInfo.InvariantCulture) + " MHZ" :
                "AZ " + snapshot.yaw.ToString("000") + " / EL " + snapshot.elevation.ToString("00");
            signal.text = Mathf.RoundToInt(snapshot.signal * 100).ToString("00") + "% SIGNAL";
            signal.color = snapshot.signal >= .95f ? Green : Amber;
            int lit = Mathf.RoundToInt(snapshot.signal * segments.Length);
            for (int i = 0; i < segments.Length; i++)
                segments[i].color = i < lit ? (i >= 38 ? Green : Amber) : new Color32(32, 53, 45, 255);
            stability.text = snapshot.phase == RadioPhase.Contact ? "CONTACT LOCKED // TRANSMIT READY" :
                "STABLE " + snapshot.stableSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " / 3.0 SEC    TARGET 95%";
            partner.text = "RADIO: " + (string.IsNullOrEmpty(snapshot.radioActor) ? "UNATTENDED" : "OPERATOR READY") +
                "     ANTENNA: " + (string.IsNullOrEmpty(snapshot.antennaActor) ? (solo && !string.IsNullOrEmpty(snapshot.antennaTunedBy) ? "ALIGNMENT SAVED" : "UNATTENDED") : "OPERATOR READY");
            transmit.interactable = radio && snapshot.phase == RadioPhase.Contact;
            if (Time.unscaledTime < feedbackUntil) return;
            status.color = snapshot.phase == RadioPhase.Contact ? Green : Amber;
            if (!snapshot.powered) status.text = "NO GENERATOR POWER";
            else if (snapshot.phase >= RadioPhase.Rescue) status.text = "MOUNTAIN RESCUE INBOUND";
            else if (snapshot.phase == RadioPhase.Transmitting) status.text = "TRANSMITTING MAYDAY // KEEP THE CHANNEL OPEN";
            else if (snapshot.phase == RadioPhase.Contact) status.text = radio ? "CONTACT ESTABLISHED // PRESS ENTER TO TRANSMIT" : "CONTACT ESTABLISHED // PARTNER CAN TRANSMIT";
            else if (solo) status.text = radio ?
                (string.IsNullOrEmpty(snapshot.antennaTunedBy) ? "ALIGN THE ROOFTOP ANTENNA FIRST, THEN RETURN HERE" : "TUNE THE RESCUE CHANNEL // ANTENNA ALIGNMENT SAVED") :
                "ALIGN TO THE RANGER BEARING, THEN CLOSE AND USE THE RADIO";
            else status.text = radio ? "TUNE THE RESCUE CHANNEL // PARTNER ALIGNS ANTENNA" : "ALIGN TO THE RANGER BEARING // WATCH SIGNAL STRENGTH";
        }
        private void Update() { if (IsOpen && feedbackUntil > 0 && Time.unscaledTime >= feedbackUntil) { feedbackUntil = 0; Refresh(); } }
        private void Adjust(float delta, float secondary)
        { if (IsOpen && snapshot != null && snapshot.phase < RadioPhase.Transmitting) Tuned?.Invoke(delta, secondary); }
        private void EnsureBuilt()
        {
            if (canvasObject != null) return;
            canvasObject = new GameObject("Emergency Radio Pixel UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var c = canvasObject.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 370; c.pixelPerfect = true;
            var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 600); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var shade = Rect("Shade", canvasObject.transform, Vector2.zero, Vector2.zero);
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
            Fill(shade, new Color32(4, 9, 12, 228), true);
            var panel = Rect("Receiver", shade, Vector2.zero, new Vector2(864, 536));
            Fill(panel, new Color32(33, 44, 41, 255));
            Fill(Rect("Upper edge", panel, new Vector2(0, 265), new Vector2(864, 6)), Muted);
            Fill(Rect("Lower edge", panel, new Vector2(0, -265), new Vector2(864, 6)), Color.black);
            title = Label("Title", panel, new Vector2(-15, 225), new Vector2(780, 34), "", 3, Ink, TextAnchor.MiddleLeft);
            Label("Series", panel, new Vector2(-15, 199), new Vector2(780, 14), "ALPINE RESCUE SERVICE    /    STATION 04    /    VHF", 1, Muted, TextAnchor.MiddleLeft);
            Button("Close", panel, new Vector2(387, 224), new Vector2(48, 42), "X", () => Closed?.Invoke());
            var display = Rect("Phosphor Display", panel, new Vector2(0, 97), new Vector2(790, 150));
            Fill(display, new Color32(6, 21, 17, 255));
            for (int y = -68; y < 75; y += 6) Fill(Rect("Scanline", display, new Vector2(0, y), new Vector2(782, 1)), new Color32(14, 36, 26, 255));
            reading = Label("Reading", display, new Vector2(-130, 28), new Vector2(500, 54), "119.00 MHZ", 5, Green);
            signal = Label("Signal", display, new Vector2(260, 27), new Vector2(240, 38), "00% SIGNAL", 3, Amber);
            for (int i = 0; i < 40; i++) segments[i] = Fill(Rect("Signal segment " + i, display, new Vector2(-363 + i * 18.6f, -24), new Vector2(13, 25)), Muted);
            Label("Meter Legend", display, new Vector2(0, -56), new Vector2(755, 14), "WEAK                                      SIGNAL STRENGTH                         95% LOCK", 1, Muted);
            radioControls = Rect("Frequency controls", panel, new Vector2(0, -24), new Vector2(790, 70)).gameObject;
            Button("Tune down", radioControls.transform, new Vector2(-260, 0), new Vector2(226, 52), "- 0.05 MHZ", () => Adjust(-.05f, 0));
            Label("Tune instruction", radioControls.transform, Vector2.zero, new Vector2(245, 44), "A / D\nTUNE FREQUENCY", 2, Muted);
            Button("Tune up", radioControls.transform, new Vector2(260, 0), new Vector2(226, 52), "+ 0.05 MHZ", () => Adjust(.05f, 0));
            antennaControls = Rect("Antenna controls", panel, new Vector2(0, -24), new Vector2(790, 70)).gameObject;
            Button("Azimuth left", antennaControls.transform, new Vector2(-302, 0), new Vector2(160, 52), "< AZ -1", () => Adjust(-1, 0));
            Button("Azimuth right", antennaControls.transform, new Vector2(-113, 0), new Vector2(160, 52), "AZ +1 >", () => Adjust(1, 0));
            Button("Elevation down", antennaControls.transform, new Vector2(113, 0), new Vector2(160, 52), "EL -1", () => Adjust(0, -1));
            Button("Elevation up", antennaControls.transform, new Vector2(302, 0), new Vector2(160, 52), "EL +1", () => Adjust(0, 1));
            stability = Label("Stability", panel, new Vector2(0, -82), new Vector2(800, 22), "", 2, Ink);
            partner = Label("Operators", panel, new Vector2(0, -111), new Vector2(800, 20), "", 1, Muted);
            transmit = Button("Emergency Transmit", panel, new Vector2(0, -154), new Vector2(470, 47), "TRANSMIT MAYDAY [ ENTER ]", () => { if (IsOpen) Transmitted?.Invoke(); });
            Fill(Rect("Status well", panel, new Vector2(0, -205), new Vector2(810, 35)), new Color32(10, 21, 22, 255));
            status = Label("Status", panel, new Vector2(0, -205), new Vector2(790, 28), "", 1, Amber);
            mode = Label("Mode", panel, new Vector2(0, -237), new Vector2(800, 14), "", 1, Muted);
            Label("Controls", panel, new Vector2(0, -253), new Vector2(800, 14), "ARROWS / WASD TUNE    //    ESC / TAB CLOSE    //    F USES THE WORLD STATIONS", 1, Muted);
            canvasObject.SetActive(false);
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = position; r.sizeDelta = size; return r;
        }
        private static Image Fill(RectTransform r, Color color, bool raycast = false)
        { var i = r.gameObject.AddComponent<Image>(); i.color = color; i.raycastTarget = raycast; return i; }
        private static CabinPixelText Label(string name, Transform parent, Vector2 pos, Vector2 size, string text, int px, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        { var l = Rect(name, parent, pos, size).gameObject.AddComponent<CabinPixelText>(); l.text = text; l.pixelSize = px; l.color = color; l.alignment = align; l.raycastTarget = false; return l; }
        private static Button Button(string name, Transform parent, Vector2 pos, Vector2 size, string text, Action action)
        {
            var r = Rect(name, parent, pos, size); var fill = Fill(r, new Color32(71, 79, 62, 255), true);
            Fill(Rect("Bevel", r, new Vector2(0, size.y / 2 - 2), new Vector2(size.x, 3)), new Color32(150, 157, 125, 255));
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = fill; b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => action()); Label("Label", r, Vector2.zero, size - new Vector2(8, 8), text, 2, Ink); return b;
        }
        private void OnDisable() { bool open = IsOpen; Hide(); if (open) Closed?.Invoke(); }
        private void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); }
    }
}
