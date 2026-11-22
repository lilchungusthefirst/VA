using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace VAMainMenu
{
    [DisallowMultipleComponent]
    public sealed class VAMainMenuController : MonoBehaviour
    {
        public Texture2D backgroundArtwork;
        public Font pixelFont;
        public string gameplayScenePath = "Assets/_Recovery/0 (1).unity";
        [Header("Opening cinematic")]
        public VideoClip introVideo;
        [Header("Menu audio")]
        public AudioClip clickSound;
        [Range(0f, 1f)] public float clickVolume = .55f;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform design;
        [SerializeField] private GameObject mainGroup, settingsGroup;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private Button[] mainButtons;
        [SerializeField] private Text[] mainLabels;
        [SerializeField] private Slider volumeSlider, sensitivitySlider;
        [SerializeField] private Text volumeValue, sensitivityValue, fullscreenValue, status;
        [SerializeField] private Button fullscreenButton, backButton;
        [SerializeField] private CanvasGroup fade;
        private int selected;
        private bool loading;
        private bool onlineMenuOpen;
        private AudioSource clickSource;
        private const float Width = 1672, Height = 941;
        private static readonly Color Normal = new Color32(210, 198, 214, 255);
        private static readonly Color Selected = new Color32(255, 242, 226, 255);
        public bool IsLoading => loading;
        public bool SettingsOpen => settingsGroup != null && settingsGroup.activeSelf;
        public Button[] MainButtons => mainButtons;
        public Slider VolumeSlider => volumeSlider;
        public Slider SensitivitySlider => sensitivitySlider;
        public Button FullscreenButton => fullscreenButton;
        public Button BackButton => backButton;
        public int SelectedIndex => selected;

        private void Awake()
        {
            VAGameMode.ResetToMenu();
            if (canvas == null) BuildView();
            EnsureCredits();
            ApplyCenteredLayout();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            VAMenuSettings.Load();
            clickSource = GetComponent<AudioSource>();
            if (clickSource == null) clickSource = gameObject.AddComponent<AudioSource>();
            clickSource.playOnAwake = false;
            clickSource.loop = false;
            clickSource.spatialBlend = 0f;
            clickSource.ignoreListenerVolume = false;
            clickSource.volume = clickVolume;
            if (EventSystem.current == null)
            {
                var events = new GameObject("Menu Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            mainButtons[0].onClick.AddListener(StartGame);
            mainButtons[1].onClick.AddListener(OpenSettings);
            mainButtons[2].onClick.AddListener(QuitGame);
            backButton.onClick.AddListener(CloseSettings);
            fullscreenButton.onClick.AddListener(ToggleFullscreen);
            volumeSlider.onValueChanged.AddListener(SetVolume);
            sensitivitySlider.onValueChanged.AddListener(SetSensitivity);
            settingsGroup.SetActive(false);
            mainGroup.SetActive(true);
            fade.alpha = 0;
            fade.blocksRaycasts = false;
            RefreshSettings();
            FitDesign();
        }

        private IEnumerator Start()
        {
            yield return null;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(mainButtons[0].gameObject);
            SelectMain(0);
        }

        private void Update()
        {
            FitDesign();
            if (loading || onlineMenuOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (SettingsOpen && ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))) CloseSettings();
        }

        private void FitDesign()
        {
            if (canvas == null || design == null) return;
            var rect = ((RectTransform)canvas.transform).rect;
            float fit = Mathf.Min(rect.width / Width, rect.height / Height);
            design.localScale = Vector3.one * Mathf.Max(.001f, fit);
        }

        public void EnsureCredits()
        {
            if (design == null || design.Find("Creator Credit") != null) return;
            var credit = Label("Creator Credit", design, 70, 882, Width - 140, 36, 25,
                "Made by Efe Aksoy und Lysander Sieber");
            credit.alignment = TextAnchor.MiddleCenter;
            credit.color = new Color32(210, 198, 214, 255);
            if (fade != null) credit.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
        }

        public void SetOnlineMenuVisible(bool visible)
        {
            onlineMenuOpen = visible;
            mainGroup.SetActive(!visible);
            if (!visible && EventSystem.current != null)
            {
                SelectMain(0);
                EventSystem.current.SetSelectedGameObject(mainButtons[0].gameObject);
            }
        }

        public void ApplyCenteredLayout()
        {
            if (canvas == null || design == null) return;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            for (int i = 0; i < mainButtons.Length; i++)
            {
                var rect = mainButtons[i].GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2((Width - 700f) * .5f, -(444 + i * 94));
                rect.sizeDelta = new Vector2(700,82);
                var label = mainLabels[i];
                label.alignment = TextAnchor.MiddleCenter;
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = new Vector2(700,82);
            }
            // The authored settings panel's centre is 69 reference pixels to the right.
            settingsGroup.GetComponent<RectTransform>().anchoredPosition = new Vector2(-69,0);
            EnsureCredits();
            Canvas.ForceUpdateCanvases();
            FitDesign(); SelectMain(selected);
        }

        public void SelectMain(int index)
        {
            if (loading || index < 0 || index >= mainButtons.Length) return;
            selected = index;
            for (int i = 0; i < mainLabels.Length; i++) mainLabels[i].color = i == index ? Selected : Normal;
            float textWidth = Mathf.Min(700, mainLabels[index].preferredWidth);
            arrow.anchoredPosition = new Vector2(Width * .5f - textWidth * .5f - 68, -(456 + index * 94));
        }

        public void OpenSettings()
        {
            if (loading) return;
            PlayClick();
            mainGroup.SetActive(false);
            settingsGroup.SetActive(true);
            RefreshSettings();
            EventSystem.current.SetSelectedGameObject(volumeSlider.gameObject);
        }

        public void CloseSettings()
        {
            if (loading) return;
            PlayClick();
            VAMenuSettings.Save();
            settingsGroup.SetActive(false);
            mainGroup.SetActive(true);
            EventSystem.current.SetSelectedGameObject(mainButtons[1].gameObject);
        }

        private void RefreshSettings()
        {
            volumeSlider.SetValueWithoutNotify(VAMenuSettings.Volume);
            sensitivitySlider.SetValueWithoutNotify(VAMenuSettings.Sensitivity);
            volumeValue.text = Mathf.RoundToInt(VAMenuSettings.Volume * 100) + "%";
            sensitivityValue.text = VAMenuSettings.Sensitivity.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            fullscreenValue.text = VAMenuSettings.Fullscreen ? "On" : "Off";
        }
        private void SetVolume(float value) { VAMenuSettings.SetVolume(value); RefreshSettings(); }
        private void SetSensitivity(float value) { VAMenuSettings.SetSensitivity(value); RefreshSettings(); }
        private void ToggleFullscreen() { PlayClick(); VAMenuSettings.SetFullscreen(!VAMenuSettings.Fullscreen); RefreshSettings(); }

        private void PlayClick()
        {
            if (clickSource != null && clickSound != null)
            {
                clickSource.volume = clickVolume;
                clickSource.PlayOneShot(clickSound);
            }
        }

        public void StartGame()
        {
            if (loading) return;
            PlayClick();
            VAMultiplayer.VANetworkSession.Ensure().OpenMenu(this);
        }

        // Single-player uses the same intro, scene and puzzles without starting online services.
        public void StartOfflineGame()
        {
            var session = VAMultiplayer.VANetworkSession.Instance;
            if (loading || (session != null && !session.CanStartSinglePlayer)) return;
            PlayClick();
            if (string.IsNullOrEmpty(gameplayScenePath) || !Application.CanStreamedLevelBeLoaded(gameplayScenePath))
            {
                status.text = "The game scene could not be opened.";
                Debug.LogError("VA main menu: gameplay scene is missing from the build: " + gameplayScenePath, this);
                return;
            }
            VAGameMode.BeginSinglePlayer();
            if (session != null) session.Menu.HideForGame();
            loading = true;
            VAMenuSettings.Save();
            foreach (var button in mainButtons) button.interactable = false;
            mainLabels[0].text = "Starting...";
            StartCoroutine(LoadGame());
        }

        private IEnumerator LoadGame()
        {
            fade.blocksRaycasts = true;
            float elapsed = 0;
            while (elapsed < .35f)
            {
                elapsed += Time.unscaledDeltaTime;
                fade.alpha = Mathf.Clamp01(elapsed / .35f);
                yield return null;
            }
            VAIntroSequence.Begin(introVideo, gameplayScenePath);
        }

        public void QuitGame()
        {
            if (loading) return;
            PlayClick();
            loading = true;
            VAMenuSettings.Save();
            StartCoroutine(QuitAfterClick());
        }

        private IEnumerator QuitAfterClick()
        {
            // Let the short confirmation finish before the application closes its audio device.
            if (clickSound != null)
                yield return new WaitForSecondsRealtime(Mathf.Min(clickSound.length + .05f, .25f));
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnApplicationPause(bool paused) { if (paused) VAMenuSettings.Save(); }
        private void OnApplicationQuit() => VAMenuSettings.Save();

        /// <summary>Authored into the menu scene by the installer; also supports an empty runtime instance.</summary>
        public void BuildView()
        {
            var go = new GameObject("VA Main Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Width, Height); scaler.matchWidthOrHeight = .5f;
            var black = new GameObject("Letterbox", typeof(RectTransform), typeof(Image)); black.transform.SetParent(go.transform, false);
            var blackRect = (RectTransform)black.transform; blackRect.anchorMin = Vector2.zero; blackRect.anchorMax = Vector2.one; blackRect.offsetMin = blackRect.offsetMax = Vector2.zero;
            black.GetComponent<Image>().color = Color.black; black.GetComponent<Image>().raycastTarget = false;
            design = new GameObject("Reference Composition", typeof(RectTransform)).GetComponent<RectTransform>(); design.SetParent(go.transform, false);
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f, .5f); design.sizeDelta = new Vector2(Width, Height);
            var art = Place("Moonlit Ruins", design, 0, 0, Width, Height).gameObject.AddComponent<RawImage>();
            art.texture = backgroundArtwork; art.raycastTarget = false;
            mainGroup = Place("Main Choices", design, 0, 0, Width, Height).gameObject;
            mainButtons = new Button[3]; mainLabels = new Text[3];
            var names = new[] { "Start the Game", "Settings", "Quit" };
            for (int i = 0; i < names.Length; i++)
            {
                mainButtons[i] = MakeButton(names[i], mainGroup.transform, 694, 444 + i * 94, 560, 82, 60, false);
                mainLabels[i] = mainButtons[i].GetComponentInChildren<Text>();
                var hover = mainButtons[i].gameObject.AddComponent<VAMenuSelection>(); hover.menu = this; hover.index = i;
            }
            for (int i = 0; i < 3; i++) mainButtons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = mainButtons[(i + 2) % 3], selectOnDown = mainButtons[(i + 1) % 3] };
            arrow = Place("Red Selection Arrow", mainGroup.transform, 620, 456, 56, 60);
            var lengths = new[] { 1, 3, 5, 7, 9, 7, 5, 3, 1 };
            for (int i = 0; i < lengths.Length; i++)
            {
                Block("Arrow shadow " + i, arrow, 6, i * 6 + 5, lengths[i] * 5, 6, new Color32(44, 6, 12, 255));
                Block("Arrow pixel row " + i, arrow, 2, i * 6 + 1, lengths[i] * 5, 6, Color.Lerp(new Color32(255, 100, 65, 255), new Color32(179, 26, 17, 255), i / 8f));
            }
            status = Label("Status", mainGroup.transform, 694, 765, 850, 60, 30, "");
            settingsGroup = Place("Settings", design, 0, 0, Width, Height).gameObject;
            Block("Settings shadow", settingsGroup.transform, 535, 390, 740, 438, new Color32(0, 0, 0, 120));
            Block("Settings panel", settingsGroup.transform, 545, 400, 720, 418, new Color32(13, 11, 23, 244));
            Block("Settings top edge", settingsGroup.transform, 545, 400, 720, 3, new Color32(119, 93, 109, 255));
            Label("Settings heading", settingsGroup.transform, 582, 416, 600, 60, 48, "Settings");
            Label("Volume label", settingsGroup.transform, 582, 495, 280, 45, 34, "Volume");
            volumeSlider = MakeSlider("Volume", settingsGroup.transform, 846, 498, 270, 40, 0, 1);
            volumeValue = Label("Volume value", settingsGroup.transform, 1140, 495, 110, 45, 32, "100%");
            Label("Sensitivity label", settingsGroup.transform, 582, 568, 280, 45, 34, "Sensitivity");
            sensitivitySlider = MakeSlider("Sensitivity", settingsGroup.transform, 846, 572, 270, 40, .5f, 10);
            sensitivityValue = Label("Sensitivity value", settingsGroup.transform, 1140, 568, 110, 45, 32, "4.0");
            Label("Fullscreen label", settingsGroup.transform, 582, 641, 280, 45, 34, "Fullscreen");
            fullscreenButton = MakeButton("Fullscreen Toggle", settingsGroup.transform, 846, 635, 270, 54, 34, true);
            fullscreenValue = fullscreenButton.GetComponentInChildren<Text>(); fullscreenValue.text = "On";
            backButton = MakeButton("Back", settingsGroup.transform, 582, 739, 180, 56, 40, true);
            volumeSlider.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = backButton, selectOnDown = sensitivitySlider };
            sensitivitySlider.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = volumeSlider, selectOnDown = fullscreenButton };
            fullscreenButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = sensitivitySlider, selectOnDown = backButton };
            backButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = fullscreenButton, selectOnDown = volumeSlider };
            settingsGroup.SetActive(false);
            var fadeRect = Place("Start Fade", design, 0, 0, Width, Height); fadeRect.gameObject.AddComponent<Image>().color = Color.black;
            fade = fadeRect.gameObject.AddComponent<CanvasGroup>(); fade.alpha = 0; fade.blocksRaycasts = false;
            SelectMain(0); FitDesign();
        }

        private RectTransform Place(string name, Transform parent, float x, float y, float width, float height)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(width, height); return r;
        }
        private Image Block(string name, Transform parent, float x, float y, float width, float height, Color color)
        {
            var image = Place(name, parent, x, y, width, height).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        private Text Label(string name, Transform parent, float x, float y, float width, float height, int size, string text)
        {
            var label = Place(name, parent, x, y, width, height).gameObject.AddComponent<Text>(); label.font = pixelFont;
            label.fontSize = size; label.text = text; label.color = Normal; label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow; label.raycastTarget = false;
            var shadow = label.gameObject.AddComponent<Shadow>(); shadow.effectColor = new Color32(10, 6, 15, 240); shadow.effectDistance = new Vector2(3, -3); return label;
        }
        private Button MakeButton(string name, Transform parent, float x, float y, float width, float height, int size, bool filled)
        {
            var rect = Place(name, parent, x, y, width, height); var image = rect.gameObject.AddComponent<Image>(); image.color = filled ? new Color32(37, 28, 42, 255) : Color.clear;
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; button.transition = filled ? Selectable.Transition.ColorTint : Selectable.Transition.None;
            if (filled) { var colors = button.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(2, 1.5f, 1.4f); colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(1.2f, .6f, .5f); button.colors = colors; }
            Label("Label", rect, filled ? 16 : 0, 0, width - 16, height, size, name); return button;
        }
        private Slider MakeSlider(string name, Transform parent, float x, float y, float width, float height, float min, float max)
        {
            var rect = Place(name, parent, x, y, width, height); var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            Block("Track", rect, 0, height / 2 - 4, width, 8, new Color32(66, 49, 65, 255));
            var fillArea = Place("Fill Area", rect, 0, height / 2 - 4, width, 8);
            var fill = Block("Red Fill", fillArea, 0, 0, width, 8, new Color32(185, 47, 34, 255));
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Place("Handle Area", rect, 8, 5, width - 16, height - 10);
            var handle = Block("Handle", handleArea, 0, 0, 18, 30, new Color32(211, 184, 174, 255)); handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.sizeDelta = new Vector2(18, 0);
            var slider = rect.gameObject.AddComponent<Slider>(); slider.minValue = min; slider.maxValue = max; slider.direction = Slider.Direction.LeftToRight;
            slider.fillRect = fill.rectTransform; slider.handleRect = handle.rectTransform; slider.targetGraphic = handle;
            var colors = slider.colors; colors.selectedColor = new Color(1.4f, 1.2f, 1.1f); colors.highlightedColor = colors.selectedColor; slider.colors = colors; return slider;
        }
    }
}

