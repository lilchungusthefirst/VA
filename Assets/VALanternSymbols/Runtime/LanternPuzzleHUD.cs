using UnityEngine;
using UnityEngine.UI;
using VALockedCabin;
using VAInventoryDragDrop;

namespace VALanternSymbols
{
    /// <summary>Read-only shared-item display. Never adds inventory items, intercepts input or creates an EventSystem.</summary>
    public sealed class LanternPuzzleHUD : MonoBehaviour
    {
        public LanternPuzzleState puzzle;
        public LanternController lantern;
        public Transform player;
        public float showDistance = 14;
        [Tooltip("Optional; otherwise uses the existing backpack referenced by the held lantern.")]
        public BackpackDragDrop backpack;
        [Tooltip("Optional authored sprite. A crisp generated fuse icon is used when empty.")]
        public Sprite fuseIcon;
        [Tooltip("Optional authored sprite. A crisp generated wire-spool icon is used when empty.")]
        public Sprite wireIcon;

        private const float PanelWidth = 218, PanelHeight = 162;
        private static readonly Color Gold = new Color32(233, 188, 91, 255);
        private static readonly Color Acquired = new Color32(153, 219, 178, 255);
        private static readonly Color Missing = new Color32(115, 125, 133, 255);
        private GameObject canvasObject;
        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform panel;
        private CabinPixelText heading, progress, equipment, notice;
        private readonly Image[] rewardImages = new Image[2];
        private readonly CabinPixelText[] rewardNames = new CabinPixelText[2];
        private readonly CabinPixelText[] rewardStates = new CabinPixelText[2];
        private Image noticeIcon;
        private float noticeUntil;
        private int knownRewards;
        private LanternPuzzleState observedPuzzle;
        private string collectionNotice;
        private int noticeReward = -1;

        private void Awake() { Build(); }
        private void OnEnable() { Observe(); }
        private void OnDisable()
        {
            StopObserving();
            if (canvasObject != null) canvasObject.SetActive(false);
        }
        private void Observe()
        {
            if (observedPuzzle == puzzle) return;
            StopObserving(); observedPuzzle = puzzle;
            if (observedPuzzle == null) return;
            var snapshot = observedPuzzle.Snapshot;
            knownRewards = snapshot != null ? snapshot.collectedRewards : 0;
            observedPuzzle.Feedback += Feedback;
            observedPuzzle.StateChanged += StateChanged;
        }
        private void StopObserving()
        {
            if (observedPuzzle != null)
            {
                observedPuzzle.Feedback -= Feedback;
                observedPuzzle.StateChanged -= StateChanged;
            }
            observedPuzzle = null;
        }
        private void Build()
        {
            if (canvasObject != null) return;
            canvasObject = new GameObject("Lantern Symbols HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 89; canvas.pixelPerfect = true;
            scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var group = canvasObject.GetComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;
            panel = Rect("Shared Generator Parts", canvasObject.transform, Vector2.zero, new Vector2(PanelWidth, PanelHeight));
            var background = panel.gameObject.AddComponent<Image>(); background.color = new Color32(17, 25, 33, 244); background.raycastTarget = false;
            var rule = Rect("Amber rule", panel, new Vector2(0, PanelHeight * .5f - 2), new Vector2(PanelWidth, 2)).gameObject.AddComponent<Image>();
            rule.color = Gold; rule.raycastTarget = false;
            heading = Label("Heading", panel, new Vector2(0, 63), new Vector2(202, 12), "LANTERN SYMBOLS", Gold);
            progress = Label("Progress", panel, new Vector2(0, 46), new Vector2(202, 11), "", Color.white);
            equipment = Label("Equipment", panel, new Vector2(0, 31), new Vector2(202, 11), "", new Color32(205, 201, 182, 255));
            BuildRewardRow(0, 5, "GENERATOR FUSE");
            BuildRewardRow(1, -32, "WIRE SPOOL");
            noticeIcon = Rect("Collection feedback icon", panel, new Vector2(-94, -64), new Vector2(16, 16)).gameObject.AddComponent<Image>();
            noticeIcon.preserveAspect = true; noticeIcon.raycastTarget = false; noticeIcon.enabled = false;
            notice = Label("Feedback", panel, new Vector2(0, -64), new Vector2(202, 12), "", new Color32(237, 178, 118, 255));
        }
        private void BuildRewardRow(int index, float y, string name)
        {
            var background = Rect(name + " icon frame", panel, new Vector2(-83, y), new Vector2(34, 34)).gameObject.AddComponent<Image>();
            background.color = new Color32(31, 43, 52, 255); background.raycastTarget = false;
            rewardImages[index] = Rect(name + " icon", panel, new Vector2(-83, y), new Vector2(32, 32)).gameObject.AddComponent<Image>();
            rewardImages[index].preserveAspect = true; rewardImages[index].raycastTarget = false;
            rewardNames[index] = Label(name + " name", panel, new Vector2(22, y + 6), new Vector2(144, 11), name, Color.white);
            rewardStates[index] = Label(name + " status", panel, new Vector2(22, y - 8), new Vector2(144, 11), "NOT FOUND", Missing);
        }
        private void LateUpdate()
        {
            Observe();
            if (puzzle == null || player == null) { if (canvasObject != null) canvasObject.SetActive(false); return; }
            Build();
            var state = puzzle.Snapshot;
            if (state == null) { canvasObject.SetActive(false); return; }
            var held = lantern != null ? lantern.heldView : null;
            BackpackDragDrop inventory = backpack != null ? backpack : held != null ? held.backpack : null;
            bool inventoryOpen = inventory != null && inventory.IsOpen;
            bool nearCave = Vector3.Distance(player.position, puzzle.transform.position) <= showDistance;
            bool visible = nearCave || inventoryOpen || state.collectedRewards != 0;
            if (held != null)
                visible &= (held.health == null || !held.health.IsUnconscious) &&
                    (held.cabinInteractor == null || !held.cabinInteractor.IsViewing);
            canvasObject.SetActive(visible);
            if (!visible) return;
            Layout(inventoryOpen, inventory);
            heading.text = inventoryOpen ? (VAMainMenu.VAGameMode.IsSinglePlayer ? "GENERATOR PARTS" : "SHARED GENERATOR PARTS") : nearCave ? "LANTERN SYMBOLS" : "GENERATOR PARTS";
            progress.text = inventoryOpen || !nearCave ? (VAMainMenu.VAGameMode.IsSinglePlayer ? "KEPT FOR YOUR GENERATOR" : "SHARED WITH BOTH PLAYERS") :
                state.solved ? "[X] STONE SEAL OPEN" : "SEQUENCE: " + state.progress + " / 4";
            bool selected = held != null && held.hotbar != null && held.hotbar.SelectedItem == held.lanternItem;
            equipment.text = inventoryOpen ? "QUEST ITEMS - NO SLOT COST" : !nearCave ? (VAMainMenu.VAGameMode.IsSinglePlayer ? "TAB TO VIEW QUEST ITEMS" : "TAB TO VIEW SHARED ITEMS") :
                selected ? (lantern.IsOn ? "[ E ] LANTERN ON" : "[ E ] LANTERN OFF") : "SELECT LANTERN, THEN E";
            for (int i = 0; i < 2; i++)
            {
                bool collected = state.HasReward(i);
                rewardImages[i].sprite = Icon(i);
                rewardImages[i].color = collected ? Color.white : new Color(.38f, .41f, .44f, .8f);
                rewardNames[i].color = collected ? Color.white : Missing;
                rewardStates[i].text = collected ? "[X] COLLECTED" : "[ ] NOT FOUND";
                rewardStates[i].color = collected ? Acquired : Missing;
            }
            if (puzzle.CommandsBlocked) { notice.text = "SAVE ERROR - SEE CONSOLE"; noticeReward = -1; }
            else if (Time.unscaledTime >= noticeUntil)
            {
                noticeReward = -1;
                notice.text = inventoryOpen ? "KEPT FOR THE GENERATOR" : state.collectedRewards == 3 ? "BOTH PARTS READY" :
                    state.solved ? "F TO COLLECT GENERATOR PARTS" : "FIND FOUR NUMBERED GLYPHS";
            }
            noticeIcon.enabled = noticeReward >= 0 && Time.unscaledTime < noticeUntil;
            if (noticeIcon.enabled) noticeIcon.sprite = Icon(noticeReward);
            notice.rectTransform.anchoredPosition = new Vector2(noticeIcon.enabled ? 10 : 0, -64);
            notice.rectTransform.sizeDelta = new Vector2(noticeIcon.enabled ? 182 : 202, 12);
        }
        private void Layout(bool inventoryOpen, BackpackDragDrop inventory)
        {
            float scale = Mathf.Clamp(Mathf.Floor(Mathf.Min(Screen.width / 640f, Screen.height / 360f)), 1, 2);
            float available = Screen.width - 24;
            if (inventoryOpen && inventory != null && inventory.backpackTexture != null)
            {
                // Match the inspected backpack's public layout dimensions. Its first drop
                // column starts at x=555/1536 of the centered art. This panel stays left of it.
                float inventoryScale = Mathf.Max(.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
                float logicalWidth = Screen.width / inventoryScale;
                float logicalHeight = Screen.height / inventoryScale;
                float barWidth = Mathf.Min(inventory.inventoryHotbarWidth, logicalWidth - 40);
                float aspect = (float)inventory.backpackTexture.width / inventory.backpackTexture.height;
                float artWidth = Mathf.Max(1, Mathf.Min(inventory.backpackWidth, logicalWidth - 40,
                    Mathf.Max(80, logicalHeight - barWidth / 3f - 108) * aspect)) * inventoryScale;
                float firstSlotLeft = (Screen.width - artWidth) * .5f + artWidth * (555f / 1536f);
                available = firstSlotLeft - 24;
            }
            scale = Mathf.Min(scale, Mathf.Max(.25f, available / PanelWidth), Mathf.Max(.25f, (Screen.height - 70) / PanelHeight));
            scaler.scaleFactor = scale;
            canvas.sortingOrder = inventoryOpen ? 201 : 89;
            panel.anchorMin = panel.anchorMax = panel.pivot = inventoryOpen ? new Vector2(0, .5f) : new Vector2(1, 1);
            panel.anchoredPosition = inventoryOpen ? new Vector2(12 / scale, 0) : new Vector2(-12 / scale, -12 / scale);
        }
        private Sprite Icon(int reward) => reward == 0 ?
            (fuseIcon != null ? fuseIcon : LanternRewardIcons.GetFuse()) :
            (wireIcon != null ? wireIcon : LanternRewardIcons.GetWireSpool());
        private void StateChanged(LanternPuzzleSnapshot state)
        {
            if (state == null) return;
            int added = state.collectedRewards & ~knownRewards; knownRewards = state.collectedRewards;
            if (added == 0 || puzzle == null || puzzle.LastChangeWasRestore) return;
            noticeReward = (added & 1) != 0 ? 0 : 1;
            collectionNotice = noticeReward == 0 ? "FUSE ADDED TO SHARED ITEMS" : "WIRE ADDED TO SHARED ITEMS";
            Build(); notice.text = collectionNotice; noticeUntil = Time.unscaledTime + 4;
        }
        private void Feedback(LanternPuzzleOutcome outcome)
        {
            Build();
            if (outcome != LanternPuzzleOutcome.RewardCollected) noticeReward = -1;
            switch (outcome)
            {
                case LanternPuzzleOutcome.WrongOrder: notice.text = "WRONG ORDER - SWITCHES RESET"; break;
                case LanternPuzzleOutcome.Accepted: notice.text = "STONE ACCEPTED"; break;
                case LanternPuzzleOutcome.Solved: notice.text = "THE HIDDEN CACHE OPENS"; break;
                case LanternPuzzleOutcome.RewardCollected: notice.text = string.IsNullOrEmpty(collectionNotice) ? "SHARED GENERATOR PART ADDED" : collectionNotice; break;
                case LanternPuzzleOutcome.Pending: notice.text = "WAITING FOR SHARED STATE..."; break;
                case LanternPuzzleOutcome.Stale: notice.text = "STATE CHANGED - PRESS F AGAIN"; break;
                case LanternPuzzleOutcome.Unavailable: notice.text = "PUZZLE CONNECTION UNAVAILABLE"; break;
                default: return;
            }
            noticeUntil = Time.unscaledTime + 4;
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.anchoredPosition = position; rt.sizeDelta = size; return rt;
        }
        private static CabinPixelText Label(string name, Transform parent, Vector2 position, Vector2 size, string text, Color color)
        {
            var label = Rect(name, parent, position, size).gameObject.AddComponent<CabinPixelText>();
            label.text = text; label.color = color; label.pixelSize = 1; label.alignment = TextAnchor.MiddleLeft; label.raycastTarget = false;
            return label;
        }
        private void OnDestroy() { StopObserving(); if (canvasObject != null) Destroy(canvasObject); }
    }
}
