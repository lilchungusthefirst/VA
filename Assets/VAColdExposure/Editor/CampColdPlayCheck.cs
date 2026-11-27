using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VAHealth;
using VAMainMenu;
using VAMultiplayer;

namespace VAColdExposure.Editor
{
    [InitializeOnLoad]
    public static class CampColdPlayCheck
    {
        private const string MenuPath = "VA Game/Verify Camp Cold in Play Mode";
        private const string Armed = "VAColdExposure.Check.Armed";
        private const string Deadline = "VAColdExposure.Check.Deadline";
        private static double nextProbe;
        private static readonly List<string> passed = new List<string>();
        private static IEnumerator<bool> verification;

        static CampColdPlayCheck()
        {
            if (SessionState.GetBool(Armed, false))
                Subscribe();
        }

        [MenuItem(MenuPath, true)]
        private static bool CanStart()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorApplication.isCompiling && !SessionState.GetBool(Armed, false);
        }

        [MenuItem(MenuPath)]
        public static void Run()
        {
            if (!CanStart())
                return;

            SessionState.SetBool(Armed, true);
            SessionState.SetFloat(Deadline, (float)EditorApplication.timeSinceStartup + 180f);
            passed.Clear();
            Subscribe();
            WriteReport("waiting", null);
            EditorApplication.isPlaying = true;
        }

        private static void Subscribe()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged -= OnPlayState;
            EditorApplication.playModeStateChanged += OnPlayState;
        }

        private static void OnPlayState(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Armed, false))
                Finish("cancelled", "Play Mode ended before the checks finished.");
        }

        private static void Poll()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!EditorApplication.isPlaying || now < nextProbe)
                return;
            nextProbe = now + .25;

            try
            {
                if (now > SessionState.GetFloat(Deadline, 0))
                    throw new TimeoutException("The single-player camp and its player did not become ready.");

                var session = VANetworkSession.Instance;
                if (session != null && session.IsOnline)
                {
                    Finish("cancelled", "An online game is active.", stopPlay: false);
                    return;
                }

                if (VAGameMode.Current == VAGameMode.Mode.Menu)
                {
                    var menu = UnityEngine.Object.FindAnyObjectByType<VAMainMenuController>();
                    if (menu != null && !menu.IsLoading && menu.MainButtons != null && menu.MainButtons.Length > 0)
                        menu.StartOfflineGame();
                    return;
                }
                if (!VAGameMode.IsSinglePlayer || Time.timeScale <= 0f ||
                    UnityEngine.Object.FindAnyObjectByType<VAIntroSequence>() != null)
                    return;

                if (verification != null)
                {
                    if (!verification.MoveNext()) Finish("passed", null);
                    return;
                }
                var controllers = UnityEngine.Object.FindObjectsByType<SurveyCampCold>();
                if (controllers.Length == 0)
                    return;
                Check(controllers.Length == 1, "Exactly one local cold controller");
                var cold = controllers[0];
                if (cold.Camp == null || cold.Tent == null)
                    throw new InvalidOperationException("The cold controller has no camp or tent.");
                var player = cold.GetComponent<mvmt>();
                var health = cold.GetComponent<PlayerHealth>();
                Check(player != null && player.isActiveAndEnabled && health != null && !health.IsUnconscious,
                    "Cold controller is attached to the conscious, playable character");
                verification = Verify(cold, player, health);
                if (!verification.MoveNext()) Finish("passed", null);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish("failed", exception.ToString());
            }
        }

        private static IEnumerator<bool> Verify(SurveyCampCold cold, mvmt player, PlayerHealth health)
        {
            float startingHp = health.CurrentHealth;
            float damage = health.maxHealth * .05f;
            if (startingHp <= damage * 3f)
                throw new InvalidOperationException("Fresh solo player has too little health for this check.");

            var originalPosition = player.transform.position;
            float yaw = player.transform.eulerAngles.y;
            float pitch = player.cam != null ? Mathf.DeltaAngle(0, player.cam.localEulerAngles.x) : 0f;
            var body = player.GetComponent<Rigidbody>();
            var velocity = body.linearVelocity;
            var angularVelocity = body.angularVelocity;
            float halfHeight = player.GetComponent<CapsuleCollider>().bounds.extents.y;
            var outside = StandOnTrail(cold.Camp, -22f, halfHeight);
            var wind = StandOnTrail(cold.Camp, -10f, halfHeight);
            var inside = cold.Tent.TransformPoint(new Vector3(0f, .96f, 0f));

            void Move(Vector3 point)
            {
                player.RestoreNetworkPose(point, yaw, pitch);
                Physics.SyncTransforms();
                health.ResetFallTracking();
            }

            try
            {
                Move(outside);
                cold.Advance(25f);
                Check(!cold.IsExposed && !cold.IsWarningVisible && Near(health.CurrentHealth, startingHp),
                    "Safe trail approach causes no damage or warning");

                Move(wind);
                cold.Advance(10f);
                Check(cold.IsExposed && !cold.IsSheltered && cold.IsWarningVisible &&
                    Near(cold.ExposureSeconds, 10f) && Near(health.CurrentHealth, startingHp),
                    "Warning icon is visible during the ten-second grace period");
                float speed = Time.timeScale;
                try
                {
                    Time.timeScale = 0f;
                    cold.Advance(5f);
                    Check(Near(cold.ExposureSeconds, 10f) && Near(health.CurrentHealth, startingHp),
                        "Solo pause freezes cold exposure");
                }
                finally
                {
                    Time.timeScale = speed;
                }
                cold.Advance(4.75f);
                Check(Near(health.CurrentHealth, startingHp), "No damage before 15 seconds");
                cold.Advance(.25f);
                Check(Near(health.CurrentHealth, startingHp - damage), "First 5% loss at 15 seconds");
                cold.Advance(5f);
                Check(Near(health.CurrentHealth, startingHp - damage * 2f), "Second 5% loss at 20 seconds");

                Move(inside);
                cold.Advance(30f);
                float afterCold = startingHp - damage * 2f;
                Check(cold.IsSheltered && !cold.IsExposed && !cold.IsWarningVisible &&
                    Near(cold.ExposureSeconds, 0f) && Near(health.CurrentHealth, afterCold),
                    "Tent immediately stops damage and clears the warning without healing");

                Move(wind);
                cold.Advance(14.75f);
                Check(cold.IsExposed && cold.IsWarningVisible && Near(health.CurrentHealth, afterCold),
                    "Leaving shelter starts a fresh exposure timer");
                Move(outside);
                cold.Advance(30f);
                Check(!cold.IsExposed && !cold.IsWarningVisible &&
                    Near(cold.ExposureSeconds, 0f) && Near(health.CurrentHealth, afterCold),
                    "Retreating from the wind also cancels pending damage");

                // The previous checks advance the clock explicitly for exact boundaries. From here the
                // character stays in the level, and only ordinary gameplay Update advances exposure.
                player.RestoreNetworkPose(wind, cold.Camp.eulerAngles.y, 0f);
                Physics.SyncTransforms();
                health.ResetFallTracking();
                bool sawWeather = false;
                double enteredAt = Time.timeAsDouble;
                while (cold.ExposureSeconds < 15.5f)
                {
                    yield return true;
                    if (Time.timeAsDouble - enteredAt > 18.5)
                        throw new InvalidOperationException("Normal gameplay did not accumulate 15 seconds of exposure.");
                    if (!sawWeather && cold.ExposureSeconds >= 3f)
                    {
                        var windAudio = player.transform.Find("Wind across the survey trail")?.GetComponent<AudioSource>();
                        var snowfall = cold.Camp.Find("Blowing snow over the boot tracks")?.GetComponent<ParticleSystem>();
                        Check(windAudio != null && windAudio.clip != null && windAudio.isPlaying && windAudio.volume > .1f,
                            "Looping wind clip plays at audible volume on the actual trail");
                        Check(snowfall != null && snowfall.isPlaying && snowfall.particleCount > 0,
                            "The trail emits visible snow particles during normal gameplay");
                        Check(cold.IsWarningVisible && Near(health.CurrentHealth, afterCold),
                            "The snowflake appears before damage in ordinary gameplay");
                        ScreenCapture.CaptureScreenshot(
                            Path.Combine(Application.dataPath, "..", "Temp", "CampColdTrail.png"));
                        sawWeather = true;
                    }
                }
                Check(sawWeather && Near(health.CurrentHealth, afterCold - damage),
                    "Ordinary gameplay applies the first 5% cold hit after 15 seconds");
            }
            finally
            {
                Move(originalPosition);
                body.linearVelocity = velocity;
                body.angularVelocity = angularVelocity;
                health.Heal(Mathf.Max(0f, startingHp - health.CurrentHealth));
                cold.Advance(0f);
            }
        }

        private static Vector3 StandOnTrail(Transform camp, float localZ, float halfHeight)
        {
            var point = camp.TransformPoint(0f, 0f, localZ);
            var hits = Physics.RaycastAll(point + Vector3.up * 10f, Vector3.down, 25f,
                ~0, QueryTriggerInteraction.Ignore);
            var ground = hits.Where(hit => hit.collider.name == "Ground collision" && hit.normal.y > .6f)
                .OrderBy(hit => hit.distance).FirstOrDefault();
            if (ground.collider == null)
                throw new InvalidOperationException("Missing walkable ground at " + point);
            return ground.point + Vector3.up * (halfHeight + .02f);
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < .005f;

        private static void Check(bool result, string description)
        {
            if (!result)
                throw new InvalidOperationException(description);
            passed.Add(description);
        }

        private static void Finish(string status, string error, bool stopPlay = true)
        {
            SessionState.SetBool(Armed, false);
            EditorApplication.update -= Poll;
            EditorApplication.playModeStateChanged -= OnPlayState;
            verification?.Dispose();
            verification = null;
            WriteReport(status, error);
            if (stopPlay && EditorApplication.isPlaying && status != "cancelled")
                EditorApplication.isPlaying = false;
        }

        private static void WriteReport(string status, string error)
        {
            var path = Path.Combine(Application.dataPath, "..", "Temp", "CampColdCheck.json");
            var result = new { status, scene = SceneManager.GetActiveScene().path, checks = passed.ToArray(), error };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonConvert.SerializeObject(result, Formatting.Indented));
            if (status == "passed")
                Debug.Log("Survey camp cold exposure passed " + passed.Count + " Play Mode checks.");
        }
    }
}
