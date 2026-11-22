using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using VARadioSignal;

namespace VARouteDiscoveries
{
    /// <summary>Optional world events. Does not write quest, inventory, health, or rescue state.</summary>
    [DisallowMultipleComponent]
    public sealed class TrailMomentDirector : MonoBehaviour
    {
        public TrailMoment[] moments;
        public RadioPuzzleState rescueState;
        public Font subtitleFont;
        [Tooltip("Disable automatic triggering on a replica; a transport can call ApplySharedMoment.")]
        public bool isAuthority = true;
        [Min(0)] public float minimumQuietSeconds = 55;
        public event Action<string, double> MomentStarted;
        private TrailParticipant[] participants = Array.Empty<TrailParticipant>();
        private double nextScan, nextMoment;
        private CanvasGroup subtitleGroup;
        private Text subtitleText;
        public int PlayedCount => moments == null ? 0 : moments.Count(m => m != null && m.HasPlayed);

        private void Start()
        {
            RefreshParticipants();
            nextMoment = Time.timeAsDouble + 2;
        }

        public void RefreshParticipants()
        {
            foreach (var movement in FindObjectsByType<mvmt>())
                if (movement.GetComponent<TrailParticipant>() == null) movement.gameObject.AddComponent<TrailParticipant>();
            participants = FindObjectsByType<TrailParticipant>();
            nextScan = Time.timeAsDouble + .5;
        }

        private bool RescueHasStarted => rescueState != null && rescueState.Snapshot.phase >= RadioPhase.Rescue;
        private bool PartyBusy => participants.Any(p => p != null && p.IsAlive && p.IsBusy);

        private void Update()
        {
            if (Time.timeScale <= 0 || moments == null) { HideSubtitle(); return; }
            if (Time.timeAsDouble >= nextScan) RefreshParticipants();
            if (RescueHasStarted)
            {
                foreach (var moment in moments) if (moment != null && moment.IsPlaying) moment.StopPresentation();
                HideSubtitle(); return;
            }
            foreach (var moment in moments) if (moment != null) moment.Tick();
            if (isAuthority && Time.timeAsDouble >= nextMoment && !PartyBusy && !moments.Any(m=>m != null && m.IsPlaying))
            {
                foreach (var moment in moments)
                {
                    if (moment == null || moment.HasPlayed || !moment.isActiveAndEnabled) continue;
                    bool nearby = false, groupTogether = true;
                    foreach (var person in participants)
                    {
                        if (person == null || !person.IsAlive) continue;
                        nearby |= moment.IsNear(person.transform.position, moment.triggerRadius);
                        groupTogether &= moment.IsNear(person.transform.position, moment.partyRadius);
                    }
                    if (!nearby || !groupTogether || !moment.Begin()) continue;
                    nextMoment = Time.timeAsDouble + moment.duration + minimumQuietSeconds;
                    MomentStarted?.Invoke(moment.momentId, Time.timeAsDouble);
                    break;
                }
            }
            UpdateSubtitle();
        }

        /// <summary>Transport hook: elapsed seconds avoids restarting an in-flight event on another client.</summary>
        public bool ApplySharedMoment(string id, float elapsed, bool historical = false)
        {
            if (isAuthority || moments == null || RescueHasStarted) return false;
            var moment = moments.FirstOrDefault(m => m != null && m.momentId == id);
            return moment != null && moment.Begin(elapsed, historical);
        }

        private void UpdateSubtitle()
        {
            if (PartyBusy) { HideSubtitle(); return; }
            var camera = Camera.main;
            var radio = moments.FirstOrDefault(m => m != null && m.IsPlaying && m.kind == TrailMoment.MomentKind.Radio &&
                !string.IsNullOrEmpty(m.subtitle) && camera != null && Vector3.Distance(camera.transform.position, m.transform.position) < 48);
            if (radio == null) { HideSubtitle(); return; }
            if (subtitleGroup == null) CreateSubtitle();
            subtitleText.text = radio.subtitle;
            subtitleGroup.alpha = Mathf.Clamp01(Mathf.Min(radio.Elapsed * 3, (radio.duration - radio.Elapsed) * 3));
        }

        private void CreateSubtitle()
        {
            var root = new GameObject("Overheard Radio Caption", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 110;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280,720);
            subtitleGroup = root.GetComponent<CanvasGroup>(); subtitleGroup.blocksRaycasts = false; subtitleGroup.interactable = false;
            var panel = new GameObject("Caption Backing", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(root.transform, false);
            var rect=(RectTransform)panel.transform; rect.anchorMin=rect.anchorMax=new Vector2(.5f,.29f); rect.sizeDelta=new Vector2(820,82);
            panel.GetComponent<Image>().color=new Color(0,0,0,.68f); panel.GetComponent<Image>().raycastTarget=false;
            var label = new GameObject("Radio Words", typeof(RectTransform), typeof(Text)); label.transform.SetParent(panel.transform,false);
            var lr=(RectTransform)label.transform; lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(18,7);lr.offsetMax=new Vector2(-18,-7);
            subtitleText=label.GetComponent<Text>(); subtitleText.font=subtitleFont != null ? subtitleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            subtitleText.fontSize=25;subtitleText.color=new Color32(231,229,211,255);subtitleText.alignment=TextAnchor.MiddleCenter;subtitleText.raycastTarget=false;
        }

        private void HideSubtitle() { if (subtitleGroup != null) subtitleGroup.alpha=0; }
        private void OnDisable()
        {
            if (moments != null) foreach(var moment in moments) if(moment != null) moment.StopPresentation();
            HideSubtitle();
        }
    }
}
