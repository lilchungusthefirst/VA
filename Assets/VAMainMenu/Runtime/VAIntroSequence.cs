using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace VAMainMenu
{
    [DisallowMultipleComponent]
    public sealed class VAIntroSequence : MonoBehaviour
    {
        public enum IntroStage { Preparing, Playing, LoadingGame, OpeningEyes, Complete }
        public IntroStage Stage { get; private set; }
        public VideoPlayer Player { get; private set; }
        public float EyeOpening => eyelids != null ? eyelids.Opening : 0;
        public bool VideoCompletedNaturally { get; private set; }
        public string PlaybackError { get; private set; }
        private static VAIntroSequence active;
        private RawImage picture;
        private Image black;
        private VAEyelidOverlay eyelids;
        private RenderTexture videoTexture;
        private AudioSource soundtrack;
        private bool firstFrame, frozen;
        private float savedTimeScale;
        private bool savedAudioPause;
        private readonly List<Behaviour> pausedControls = new List<Behaviour>();
        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active = null;

        public static void Begin(VideoClip clip, string gameplayScenePath)
        {
            if (active != null) return;
            var root = new GameObject("VA Intro Sequence", typeof(RectTransform));
            DontDestroyOnLoad(root);
            active = root.AddComponent<VAIntroSequence>();
            active.CreateView();
            active.StartCoroutine(active.Run(clip, gameplayScenePath));
        }

        private void CreateView()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            gameObject.AddComponent<GraphicRaycaster>();
            black = FullScreen("Black Background").gameObject.AddComponent<Image>();
            black.color = Color.black;
            picture = FullScreen("Intro Video").gameObject.AddComponent<RawImage>();
            picture.color = Color.white;
            picture.raycastTarget = false;
            picture.enabled = false;
            var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;
            eyelids = FullScreen("Opening Eyelids").gameObject.AddComponent<VAEyelidOverlay>();
            eyelids.raycastTarget = true;
            eyelids.enabled = false;
        }

        private RectTransform FullScreen(string objectName)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private IEnumerator Run(VideoClip clip, string scenePath)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.None;
            Stage = IntroStage.Preparing;
            if (clip != null)
            {
                soundtrack = gameObject.AddComponent<AudioSource>();
                soundtrack.playOnAwake = false;
                soundtrack.spatialBlend = 0;
                soundtrack.volume = 1;
                Player = gameObject.AddComponent<VideoPlayer>();
                Player.playOnAwake = false;
                Player.source = VideoSource.VideoClip;
                Player.clip = clip;
                Player.isLooping = false;
                Player.waitForFirstFrame = true;
                Player.skipOnDrop = true;
                Player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                Player.renderMode = VideoRenderMode.RenderTexture;
                videoTexture = new RenderTexture((int)clip.width, (int)clip.height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                videoTexture.name = "VA Intro Video Frame";
                videoTexture.Create();
                Player.targetTexture = videoTexture;
                picture.texture = videoTexture;
                picture.GetComponent<AspectRatioFitter>().aspectRatio = clip.width / (float)clip.height;
                Player.audioOutputMode = VideoAudioOutputMode.AudioSource;
                Player.controlledAudioTrackCount = (ushort)(clip.audioTrackCount > 0 ? 1 : 0);
                if (clip.audioTrackCount > 0)
                {
                    Player.EnableAudioTrack(0, true);
                    Player.SetTargetAudioSource(0, soundtrack);
                }
                Player.errorReceived += OnVideoError;
                Player.loopPointReached += OnVideoEnd;
                Player.sendFrameReadyEvents = true;
                Player.frameReady += OnFirstFrame;
                Player.Prepare();
                float deadline = Time.realtimeSinceStartup + 30f;
                while (!Player.isPrepared && PlaybackError == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                if (!Player.isPrepared && PlaybackError == null)
                    PlaybackError = "Video preparation timed out.";
                if (PlaybackError == null)
                {
                    Stage = IntroStage.Playing;
                    Player.Play();
                    long previousFrame = -1;
                    float lastProgress = Time.realtimeSinceStartup;
                    while (!VideoCompletedNaturally && PlaybackError == null)
                    {
                        if (Player.frame != previousFrame)
                        {
                            previousFrame = Player.frame;
                            lastProgress = Time.realtimeSinceStartup;
                        }
                        if (Time.realtimeSinceStartup - lastProgress > 30f)
                            PlaybackError = "Video playback stopped responding.";
                        yield return null;
                    }
                    if (firstFrame)
                    {
                        float fadeTime = 0;
                        while (fadeTime < .2f)
                        {
                            fadeTime += Time.unscaledDeltaTime;
                            float alpha = 1f - Mathf.Clamp01(fadeTime / .2f);
                            picture.color = new Color(1, 1, 1, alpha);
                            soundtrack.volume = alpha;
                            yield return null;
                        }
                    }
                }
            }
            else PlaybackError = "The intro video is not assigned.";

            if (PlaybackError != null)
                Debug.LogWarning("VA intro: " + PlaybackError + " Continuing to the game.", this);
            picture.enabled = false;
            ReleaseVideo();
            Stage = IntroStage.LoadingGame;
            savedTimeScale = Time.timeScale;
            savedAudioPause = AudioListener.pause;
            frozen = true;
            Time.timeScale = 0;
            AudioListener.pause = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var load = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
            if (load != null) while (!load.isDone) yield return null;
            // Allow Start-created HUDs and the starting camera to initialize behind black.
            yield return null;
            HoldGameplay();
            yield return new WaitForSecondsRealtime(.4f);
            Stage = IntroStage.OpeningEyes;
            eyelids.Opening = 0;
            eyelids.enabled = true;
            black.enabled = false;
            yield return MoveLids(0, .24f, .85f);
            yield return MoveLids(.24f, 0, .25f);
            yield return new WaitForSecondsRealtime(.15f);
            yield return MoveLids(0, 1, 2.1f);
            RestoreGameplay();
            Stage = IntroStage.Complete;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Destroy(gameObject);
        }

        private IEnumerator MoveLids(float from, float to, float duration)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                eyelids.Opening = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, elapsed / duration));
                yield return null;
            }
            eyelids.Opening = to;
        }

        private void OnFirstFrame(VideoPlayer source, long frame)
        {
            firstFrame = true;
            picture.enabled = true;
            source.sendFrameReadyEvents = false;
        }
        private void OnVideoEnd(VideoPlayer source) => VideoCompletedNaturally = true;
        private void OnVideoError(VideoPlayer source, string message) => PlaybackError = message;
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => HoldGameplay();

        private void LateUpdate()
        {
            if (!frozen) return;
            HoldGameplay();
            Cursor.visible = false;
        }

        private void HoldGameplay()
        {
            // Disable input as well as time, so a held key cannot queue a jump during the reveal.
            foreach (var player in FindObjectsByType<mvmt>()) PauseControl(player);
            foreach (var input in FindObjectsByType<PlayerInput>()) PauseControl(input);
            foreach (var canvas in FindObjectsByType<Canvas>())
            {
                if (!canvas.enabled || canvas.transform.IsChildOf(transform)) continue;
                if (!hiddenCanvases.Contains(canvas)) hiddenCanvases.Add(canvas);
                canvas.enabled = false;
            }
        }

        private void PauseControl(Behaviour control)
        {
            if (!control.enabled) return;
            if (!pausedControls.Contains(control)) pausedControls.Add(control);
            control.enabled = false;
        }

        private void RestoreGameplay()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (!frozen) return;
            frozen = false;
            foreach (var control in pausedControls) if (control != null) control.enabled = true;
            foreach (var canvas in hiddenCanvases) if (canvas != null) canvas.enabled = true;
            pausedControls.Clear();
            hiddenCanvases.Clear();
            Time.timeScale = savedTimeScale;
            AudioListener.pause = savedAudioPause;
        }

        private void ReleaseVideo()
        {
            if (Player != null)
            {
                Player.errorReceived -= OnVideoError;
                Player.loopPointReached -= OnVideoEnd;
                Player.frameReady -= OnFirstFrame;
                Player.Stop();
                Player.targetTexture = null;
                Destroy(Player);
            }
            if (soundtrack != null) soundtrack.Stop();
            if (picture != null) picture.texture = null;
            if (videoTexture != null)
            {
                videoTexture.Release();
                Destroy(videoTexture);
                videoTexture = null;
            }
        }

        private void OnDestroy()
        {
            ReleaseVideo();
            RestoreGameplay();
            if (active == this) active = null;
        }
    }
}
