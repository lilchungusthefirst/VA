// Install under Assets/code/Editor. This editor-only runner changes objects only in Play Mode.
// Menu: Tools > Alpine Arms > Run Input Checks (Ctrl+Alt+T on Windows).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace AlpineIntegrationChecks
{
    [InitializeOnLoad]
    public static class AlpineArmsPlayModeChecks
    {
        private const string KeyPrefix = "AlpineArmsInputChecks.";
        private static readonly string ReportPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/AlpineArmsInputChecks.json"));
        private static readonly List<Step> Steps = new List<Step>();
        private static Keyboard testKeyboard, previousKeyboard;
        private static Mouse testMouse, previousMouse;
        private static Hands hands;
        private static mvmt movement;
        private static AlpinePlayerArms arms;
        private static Rigidbody body;
        private static Transform player;
        private static GameObject testObjects, wall;
        private static Vector3 testPosition;
        private static bool heldRight, initialized, finishing;
        private static SavedState saved;
        private static readonly List<RuntimeField> RuntimeFields = new List<RuntimeField>();
        private static Key[] heldKeys = Array.Empty<Key>();
        private static int stepIndex = -1, stepFrame;
        private static double stepStart, bootstrapStart;
        private static double screenshotUntil;
        private static int screenshotFrame;
        private static bool screenshotPending;
        private static Report report;

        [Serializable] private sealed class Report
        {
            public string startedUtc, finishedUtc, unityVersion, scene, status = "requested", reportPath;
            public bool passed;
            public int testKeyboardId, testMouseId;
            public Vector3 temporaryTestPosition;
            public List<Check> checks = new List<Check>();
            public List<string> errors = new List<string>(), runtimeErrorLogs = new List<string>();
            public List<string> screenshots = new List<string>();
            public string scope = "Real queued Input System device events in the loaded scene; actual Animator states and clips checked. Temporary wall/floor and player relocation exist only in Play Mode. Three Game-view screenshots are requested using ScreenCapture; no saved-scene edits.";
        }
        [Serializable] private sealed class Check
        {
            public string name, detail;
            public bool passed;
            public double elapsedSeconds;
            public int elapsedPlayerFrames;
            public Snapshot state;
        }
        [Serializable] private sealed class Snapshot
        {
            public int playerFrame, animatorStateHash, axesAssigned, axesEnabled;
            public float stamina, maximumStamina, animatorNormalizedTime;
            public bool climbing, exhausted, running, gravity, animatorTransition, keyboardF, keyboardShift, keyboardW, mouseRight;
            public string requestedAnimation, lastPickup, actualClips;
            public Vector3 playerPosition;
        }
        private sealed class Step
        {
            public string name;
            public Action enter;
            public Func<string> verify;
            public float seconds;
            public int frames = 4;
            public bool record = true;
        }
        [Serializable] private sealed class SavedState
        {
            public string playerGlobalId;
            public string playerEntityId;
            public Vector3 bodyPosition, linearVelocity, angularVelocity;
            public Quaternion bodyRotation;
            public float stamina, fillAmount, timeScale;
            public bool handsEnabled, wallcheck, gravity, runInBackground, cursorVisible;
            public int cursorLock;
            public bool[] axeEnabled;
            public List<Pose> poses = new List<Pose>();
        }
        [Serializable] private sealed class Pose
        {
            public string indices;
            public Vector3 position, scale;
            public Quaternion rotation;
        }
        private sealed class RuntimeField
        {
            public Object target;
            public FieldInfo field;
            public object value;
        }

        static AlpineArmsPlayModeChecks()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
            bootstrapStart = EditorApplication.timeSinceStartup;
        }

        [MenuItem("Tools/Alpine Arms/Run Input Checks %&t")]
        public static void Run()
        {
            if (SessionState.GetBool(KeyPrefix + "Active", false)) { Debug.Log("Alpine input checks are already running."); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Debug.LogWarning("Wait for compilation/import before starting Alpine input checks."); return; }
            report = new Report { startedUtc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion, reportPath = ReportPath };
            if (Selection.activeObject != null)
                SessionState.SetString(KeyPrefix + "Selection", GlobalObjectId.GetGlobalObjectIdSlow(Selection.activeObject).ToString());
            else SessionState.EraseString(KeyPrefix + "Selection");
            SessionState.SetBool(KeyPrefix + "RestoreSelection", true);
            SessionState.SetBool(KeyPrefix + "Active", true);
            SessionState.SetBool(KeyPrefix + "Initialized", false);
            SessionState.SetInt(KeyPrefix + "KeyboardId", -1);
            SessionState.SetInt(KeyPrefix + "MouseId", -1);
            initialized = finishing = screenshotPending = false; stepIndex = -1;
            testObjects = wall = null; testKeyboard = null; testMouse = null;
            saved = null; RuntimeFields.Clear();
            SessionState.EraseString(KeyPrefix + "SavedState");
            SessionState.EraseString(KeyPrefix + "TemporaryRootEntityId");
            // Capture before entering Play Mode too: this project disables scene/domain reload.
            // Camera, bones, stamina, and gravity must return to their actual pre-test values.
            if (ResolvePlayer(false)) CaptureSavedState();
            Checkpoint(); bootstrapStart = EditorApplication.timeSinceStartup;
            EditorApplication.isPaused = false;
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
            Debug.Log("Alpine input checks requested. The test will return to Edit Mode and write " + ReportPath);
        }

        [MenuItem("Tools/Alpine Arms/Cancel Input Checks")]
        public static void Cancel()
        {
            if (!SessionState.GetBool(KeyPrefix + "Active", false)) return;
            RestoreReport(); report.errors.Add("Checks cancelled by user."); Finish("cancelled");
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) bootstrapStart = EditorApplication.timeSinceStartup;
            if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(KeyPrefix + "Active", false) && !finishing)
            {
                RestoreReport(); report.errors.Add("Play Mode ended before the test sequence completed."); Finish("aborted", false);
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(KeyPrefix + "RestoreSelection", false))
            {
                // The same objects can survive an exit when Reload Scene is disabled.
                RestoreSavedState();
                SessionState.SetBool(KeyPrefix + "RestoreSelection", false);
                string id = SessionState.GetString(KeyPrefix + "Selection", "");
                if (GlobalObjectId.TryParse(id, out GlobalObjectId parsed))
                {
                    Object selected = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(parsed);
                    if (selected != null) Selection.activeObject = selected;
                }
            }
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(KeyPrefix + "Active", false) || finishing || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (!initialized)
                {
                    if (EditorApplication.timeSinceStartup - bootstrapStart < 0.6 || Time.frameCount < 3) return;
                    if (SessionState.GetBool(KeyPrefix + "Initialized", false))
                        throw new InvalidOperationException("Unexpected script/domain reload during checks; refusing to report a partial sequence as passed.");
                    Initialize(); return;
                }
                if (EditorApplication.isPaused) throw new InvalidOperationException("Editor was paused during input checks.");
                PumpInput();
                EditorApplication.QueuePlayerLoopUpdate();
                if (screenshotPending)
                {
                    if (EditorApplication.timeSinceStartup < screenshotUntil || Time.frameCount < screenshotFrame + 2) return;
                    screenshotPending = false; NextStep(); return;
                }
                if (stepIndex < 0) { NextStep(); return; }
                Step step = Steps[stepIndex];
                double elapsed = EditorApplication.timeSinceStartup - stepStart;
                int frames = Time.frameCount - stepFrame;
                if (elapsed > Math.Max(step.seconds + 8f, 12f) && frames < step.frames)
                    throw new TimeoutException("Player loop stopped advancing during " + step.name);
                if (elapsed < step.seconds || frames < step.frames) return;
                string failure = step.verify == null ? null : step.verify();
                if (step.record)
                {
                    report.checks.Add(new Check { name = step.name, passed = failure == null, detail = failure ?? "Observed expected runtime state and Animator clip.", elapsedSeconds = elapsed, elapsedPlayerFrames = frames, state = Capture() });
                    if (failure != null) report.errors.Add(step.name + ": " + failure);
                    Debug.Log("Alpine check " + (failure == null ? "PASS: " : "FAIL: ") + step.name + (failure == null ? "" : " — " + failure));
                }
                Checkpoint();
                if (failure == null && CaptureScreenshot(step.name)) return;
                NextStep();
            }
            catch (Exception ex)
            {
                RestoreReport(); report.errors.Add(ex.ToString()); Finish("failed");
            }
        }

        private static void Initialize()
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Test setup is permitted only in Play Mode.");
            RestoreReport();
            ResolvePlayer(true);
            if (body == null || !hands.enabled || !movement.enabled) throw new InvalidOperationException("Player Rigidbody or enabled Hands/mvmt is missing.");
            if (hands.wallmask.value == 0 || hands.distance <= 0 || hands.climbStaminaCost <= 0 || hands.staminaRegen <= 0)
                throw new InvalidOperationException("Wall mask/range and positive stamina drain/regeneration are required to exercise this scene.");
            report.scene = player.gameObject.scene.path;
            if (saved == null)
            {
                string savedJson = SessionState.GetString(KeyPrefix + "SavedState", "");
                if (!string.IsNullOrEmpty(savedJson)) saved = JsonUtility.FromJson<SavedState>(savedJson);
                else CaptureSavedState();
            }
            if (RuntimeFields.Count == 0) CaptureRuntimeFields();
            Time.timeScale = 1f; Application.runInBackground = true;
            previousKeyboard = Keyboard.current; previousMouse = Mouse.current;
            testKeyboard = InputSystem.AddDevice<Keyboard>("AlpineCheckKeyboard");
            SessionState.SetInt(KeyPrefix + "KeyboardId", testKeyboard.deviceId);
            testMouse = InputSystem.AddDevice<Mouse>("AlpineCheckMouse");
            report.testKeyboardId = testKeyboard.deviceId; report.testMouseId = testMouse.deviceId;
            SessionState.SetInt(KeyPrefix + "KeyboardId", testKeyboard.deviceId);
            SessionState.SetInt(KeyPrefix + "MouseId", testMouse.deviceId);
            testKeyboard.MakeCurrent(); testMouse.MakeCurrent();
            testPosition = FindEmptyArea(); report.temporaryTestPosition = testPosition;
            testObjects = new GameObject("TEMP_AlpineInputChecks_PlayModeOnly");
            SessionState.SetString(KeyPrefix + "TemporaryRootEntityId", EntityId.ToULong(testObjects.GetEntityId()).ToString());
            var collider = player.GetComponent<Collider>();
            float bottomOffset = collider == null ? -1f : collider.bounds.min.y - player.position.y;
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TEMP_TestFloor"; floor.transform.SetParent(testObjects.transform);
            floor.transform.position = testPosition + new Vector3(0, bottomOffset - 0.27f, 0);
            floor.transform.localScale = new Vector3(32, 0.5f, 32);
            floor.layer = 0;
            wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TEMP_ClimbableWall"; wall.transform.SetParent(testObjects.transform);
            wall.layer = FirstLayer(hands.wallmask.value);
            wall.transform.localScale = new Vector3(8, 8, 0.25f); wall.SetActive(false);
            ResetPlayer(); hands.stamina = hands.maximumStamina;
            SetInput(false);
            report.status = "running";
            SessionState.SetBool(KeyPrefix + "Initialized", true); initialized = true;
            BuildSteps(); Checkpoint(); NextStep();
        }

        private static bool ResolvePlayer(bool required)
        {
            arms = Object.FindObjectsByType<AlpinePlayerArms>(FindObjectsInactive.Exclude).FirstOrDefault(a => a.enabled);
            if (arms != null)
            {
                hands = arms.climbing; movement = arms.movement;
                if (hands != null && movement != null && arms.armsAnimator != null && arms.armsAnimator.runtimeAnimatorController != null)
                {
                    player = movement.transform; body = movement.GetComponent<Rigidbody>();
                    if (body != null) return true;
                }
            }
            if (required) throw new InvalidOperationException("No enabled AlpinePlayerArms with complete Hands, mvmt, Animator/controller, and Rigidbody references exists in the loaded scene.");
            return false;
        }
        private static void CaptureSavedState()
        {
            saved = new SavedState { playerGlobalId = GlobalObjectId.GetGlobalObjectIdSlow(player).ToString(), playerEntityId = EntityId.ToULong(player.GetEntityId()).ToString(),
                bodyPosition = body.position, bodyRotation = body.rotation, linearVelocity = body.linearVelocity, angularVelocity = body.angularVelocity,
                stamina = hands.stamina, handsEnabled = hands.enabled, wallcheck = hands.wallcheck, gravity = body.useGravity,
                fillAmount = hands.Stamina_full == null ? 0f : hands.Stamina_full.fillAmount,
                timeScale = Time.timeScale, runInBackground = Application.runInBackground, cursorVisible = Cursor.visible, cursorLock = (int)Cursor.lockState,
                axeEnabled = arms.axeRenderers == null ? Array.Empty<bool>() : arms.axeRenderers.Select(r => r != null && r.enabled).ToArray() };
            CapturePose(player, ""); CaptureRuntimeFields();
            SessionState.SetString(KeyPrefix + "SavedState", JsonUtility.ToJson(saved));
        }
        private static void CapturePose(Transform target, string indices)
        {
            saved.poses.Add(new Pose { indices = indices, position = target.localPosition, rotation = target.localRotation, scale = target.localScale });
            for (int i = 0; i < target.childCount; i++) CapturePose(target.GetChild(i), indices.Length == 0 ? i.ToString() : indices + "/" + i);
        }
        private static void CaptureRuntimeFields()
        {
            // Keep private value state too when domain reload is off (pickup alternation,
            // exhaustion latch, camera angles). No input-action/device ownership is copied.
            RuntimeFields.Clear();
            foreach (Object target in new Object[] { hands, movement, arms })
                foreach (FieldInfo field in target.GetType().GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    if (!field.IsInitOnly && (field.FieldType.IsValueType || field.FieldType == typeof(string)))
                        RuntimeFields.Add(new RuntimeField { target = target, field = field, value = field.GetValue(target) });
        }
        private static void RestoreSavedState()
        {
            if (saved == null)
            {
                string json = SessionState.GetString(KeyPrefix + "SavedState", "");
                if (!string.IsNullOrEmpty(json)) saved = JsonUtility.FromJson<SavedState>(json);
            }
            if (saved == null) return;
            Transform root = null;
            if (GlobalObjectId.TryParse(saved.playerGlobalId, out GlobalObjectId id)) root = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Transform;
            if (root == null && ulong.TryParse(saved.playerEntityId, out ulong entityId)) root = EditorUtility.EntityIdToObject(EntityId.FromULong(entityId)) as Transform;
            if (root == null && player != null) root = player;
            if (root != null)
            {
                foreach (Pose pose in saved.poses)
                {
                    Transform target = root;
                    if (pose.indices.Length != 0)
                        foreach (string part in pose.indices.Split('/'))
                        {
                            int index = int.Parse(part);
                            if (index >= target.childCount) { target = null; break; }
                            target = target.GetChild(index);
                        }
                    if (target != null) { target.localPosition = pose.position; target.localRotation = pose.rotation; target.localScale = pose.scale; }
                }
                Rigidbody restoredBody = root.GetComponent<Rigidbody>();
                if (restoredBody != null)
                {
                    restoredBody.position = saved.bodyPosition; restoredBody.rotation = saved.bodyRotation;
                    restoredBody.linearVelocity = saved.linearVelocity; restoredBody.angularVelocity = saved.angularVelocity; restoredBody.useGravity = saved.gravity;
                }
                Hands restoredHands = root.GetComponent<Hands>();
                if (restoredHands != null)
                {
                    restoredHands.enabled = saved.handsEnabled; restoredHands.stamina = saved.stamina; restoredHands.wallcheck = saved.wallcheck;
                    if (restoredHands.Stamina_full != null) restoredHands.Stamina_full.fillAmount = saved.fillAmount;
                }
                AlpinePlayerArms restoredArms = root.GetComponent<AlpinePlayerArms>();
                if (restoredArms != null && restoredArms.axeRenderers != null)
                    for (int i = 0; i < Math.Min(saved.axeEnabled.Length, restoredArms.axeRenderers.Length); i++)
                        if (restoredArms.axeRenderers[i] != null) restoredArms.axeRenderers[i].enabled = saved.axeEnabled[i];
            }
            foreach (RuntimeField field in RuntimeFields) if (field.target != null) field.field.SetValue(field.target, field.value);
            Time.timeScale = saved.timeScale; Application.runInBackground = saved.runInBackground;
            Cursor.lockState = (CursorLockMode)saved.cursorLock; Cursor.visible = saved.cursorVisible;
        }

        private static Vector3 FindEmptyArea()
        {
            for (int i = 1; i <= 8; i++)
            {
                Vector3 candidate = new Vector3(1000f * i, 100f, 1000f * i);
                if (Physics.OverlapBox(candidate, new Vector3(18, 8, 18), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Length == 0) return candidate;
            }
            throw new InvalidOperationException("No empty isolated test area found; existing geometry was left untouched.");
        }
        private static int FirstLayer(int mask) { for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i; throw new InvalidOperationException("Empty wall mask."); }
        private static void ResetPlayer()
        {
            body.position = testPosition; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        private static void PlaceWall()
        {
            ResetPlayer();
            Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.9f) forward = Vector3.forward;
            float faceDistance = Mathf.Max(0.01f, hands.sphere_radius) + Mathf.Min(0.7f, hands.distance * 0.5f);
            wall.transform.SetPositionAndRotation(testPosition + forward * (faceDistance + 0.125f), Quaternion.LookRotation(forward, Vector3.up));
            wall.SetActive(true); Physics.SyncTransforms();
        }

        private static void BuildSteps()
        {
            Steps.Clear();
            Add("Standing is Idle", 2.3f, () => SetInput(false), () => Combine(State("Idle_Loop"), Expect(!movement.IsRunning && !hands.IsClimbing, "Standing reported locomotion."), LoopCompleted(), Axes(false)));
            Add("Shift alone remains Idle", 0.35f, () => SetInput(false, Key.LeftShift), () => Combine(State("Idle_Loop"), Expect(!movement.IsRunning, "Shift without movement reported running."), Axes(false)));
            Add("Shift + W runs", 1.1f, () => SetInput(false, Key.LeftShift, Key.W), () => Combine(State("Run_Loop"), Expect(movement.IsRunning, "Movement did not report running."), LoopCompleted(), Axes(false)));
            Add("Releasing movement returns Idle", 0.35f, () => { SetInput(false); ResetPlayer(); }, () => Combine(State("Idle_Loop"), Expect(!movement.IsRunning, "Running remained active after release.")));
            Add("F first press selects right pickup", 0.35f, () => SetInput(false, Key.F), () => Pickup("Pickup_Right"));
            Gap();
            Add("F second press selects left pickup", 0.35f, () => SetInput(false, Key.F), () => Pickup("Pickup_Left"));
            Gap();
            Add("F third press restarts right pickup", 0.35f, () => SetInput(false, Key.F), () => Combine(Pickup("Pickup_Right"), Expect(arms.armsAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.4f, "Right pickup did not start near the beginning.")));
            Add("Holding F does not repeat pickup", 0.4f, () => SetInput(false, Key.F), () => Pickup("Pickup_Right"));
            Add("Pickup completes back to Idle", 2.2f, () => SetInput(false), () => Combine(State("Idle_Loop"), Axes(false)));
            Add("RMB without a wall cannot climb", 0.3f, () => { wall.SetActive(false); SetInput(true); }, () => Combine(State("Idle_Loop"), Expect(!hands.IsClimbing && body.useGravity, "No-wall RMB enabled climbing or disabled gravity."), Axes(false)));
            Add("RMB at valid wall climbs with four axe renderers", 4f, () => { PlaceWall(); hands.stamina = hands.maximumStamina; SetInput(true); }, () => Combine(Climbing(), LoopCompleted()));
            Add("RMB release stops climb immediately", 0.08f, () => SetInput(false), () => Stopped(), 3);
            Add("Near-zero stamina stops climb and restores gravity", 0.15f, () => { hands.stamina = 0.001f; SetInput(true); }, () => Combine(Stopped(), Expect(hands.IsExhausted, "Near-zero stamina did not enter exhaustion."), Expect(hands.stamina >= 0f && hands.stamina <= hands.maximumStamina, "Stamina escaped its valid range.")));
            float recoveryTime = Mathf.Min(8f, Mathf.Max(0.8f, hands.maximumStamina * hands.restartStaminaFraction / hands.staminaRegen + 0.3f));
            Add("Held RMB cannot restart after stamina recovers", recoveryTime, () => SetInput(true), () => Combine(Stopped(), Expect(hands.IsExhausted, "Exhaustion latch cleared while RMB remained held."), Expect(hands.stamina >= hands.maximumStamina * hands.restartStaminaFraction, "Recovery did not reach the configured restart threshold; cannot verify held-button lockout.")));
            Add("Release clears exhaustion after recovery", 0.25f, () => SetInput(false), () => Combine(Stopped(), Expect(!hands.IsExhausted, "Exhaustion did not clear after release and sufficient regeneration.")));
            Add("Fresh RMB press climbs again", 0.3f, () => SetInput(true), () => Climbing());
            Add("Disabling Hands stops climbing", 0.2f, () => { SetInput(false); hands.enabled = false; }, () => Stopped());
            Add("Re-enabling Hands is safe while released", 0.2f, () => { hands.enabled = true; SetInput(false); }, () => Stopped());
            Add("Hands re-enable restores fresh RMB input", 0.3f, () => SetInput(true), () => Climbing());
            Add("Final release returns Idle and hides equipment", 0.2f, () => SetInput(false), () => Stopped());
        }
        private static void Add(string name, float seconds, Action enter, Func<string> verify, int frames = 4)
        { Steps.Add(new Step { name = name, seconds = seconds, enter = enter, verify = verify, frames = frames }); }
        private static void Gap() { Steps.Add(new Step { name = "Release F between presses", seconds = 0.12f, frames = 3, enter = () => SetInput(false), record = false }); }
        private static void NextStep()
        {
            stepIndex++;
            if (stepIndex >= Steps.Count) { Finish(report.errors.Count == 0 && report.runtimeErrorLogs.Count == 0 ? "passed" : "failed"); return; }
            stepStart = EditorApplication.timeSinceStartup; stepFrame = Time.frameCount;
            Steps[stepIndex].enter?.Invoke(); PumpInput();
        }
        private static void SetInput(bool rightMouse, params Key[] keys) { heldRight = rightMouse; heldKeys = keys ?? Array.Empty<Key>(); }
        private static bool CaptureScreenshot(string stepName)
        {
            string name = stepName == "Standing is Idle" ? "01_Idle" : stepName == "F second press selects left pickup" ? "02_Pickup_Left" : stepName == "RMB at valid wall climbs with four axe renderers" ? "03_Climb" : null;
            if (name == null) return false;
            string directory = Path.Combine(Path.GetDirectoryName(ReportPath), "AlpineArmsChecks");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            report.screenshots.Add(path); Checkpoint();
            // CaptureScreenshot completes at a rendered frame boundary; keep this input and pose active.
            screenshotPending = true; screenshotUntil = EditorApplication.timeSinceStartup + 0.18; screenshotFrame = Time.frameCount;
            return true;
        }
        private static void PumpInput()
        {
            if (testKeyboard != null && testKeyboard.added) InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(heldKeys));
            if (testMouse != null && testMouse.added) InputSystem.QueueStateEvent(testMouse, new MouseState { buttons = (ushort)(heldRight ? 2 : 0) });
        }
        private static string State(string expected)
        {
            Animator animator = arms.armsAnimator;
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool actualState = state.shortNameHash == Animator.StringToHash(expected);
            bool actualClip = animator.GetCurrentAnimatorClipInfo(0).Any(c => c.clip != null && c.clip.name.EndsWith(expected, StringComparison.Ordinal) && c.weight > 0.5f);
            return Combine(Expect(arms.CurrentAnimation == expected, "CurrentAnimation is " + arms.CurrentAnimation + ", expected " + expected + "."),
                Expect(!animator.IsInTransition(0) && actualState && actualClip, "Actual Animator state/clip is not settled on " + expected + "."),
                Expect(!animator.applyRootMotion, "Animator root motion is unexpectedly enabled."));
        }
        private static string Pickup(string expected) { return Combine(State(expected), Expect(arms.LastPickup == expected, "LastPickup does not match accepted input."), Axes(false)); }
        private static string LoopCompleted()
        {
            var state = arms.armsAnimator.GetCurrentAnimatorStateInfo(0);
            return Expect(state.loop && state.normalizedTime > 1f, "Animation did not continue beyond its first looping cycle.");
        }
        private static string Climbing() { return Combine(State("Climb_Loop"), Expect(hands.IsClimbing && !body.useGravity, "Climb/gravity state is wrong."), Axes(true)); }
        private static string Stopped() { return Combine(State("Idle_Loop"), Expect(!hands.IsClimbing && body.useGravity, "Climbing did not stop or gravity was not restored."), Axes(false)); }
        private static string Axes(bool expected)
        {
            Renderer[] renderers = arms.axeRenderers;
            return Expect(renderers != null && renderers.Length == 4 && renderers.All(r => r != null && r.enabled == expected), "Expected exactly four non-null axe renderers, all " + (expected ? "enabled" : "disabled") + ".");
        }
        private static string Expect(bool condition, string failure) { return condition ? null : failure; }
        private static string Combine(params string[] errors) { string[] failures = errors.Where(e => !string.IsNullOrEmpty(e)).ToArray(); return failures.Length == 0 ? null : string.Join(" ", failures); }
        private static Snapshot Capture()
        {
            Animator animator = arms.armsAnimator; AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            return new Snapshot { playerFrame = Time.frameCount, stamina = hands.stamina, maximumStamina = hands.maximumStamina,
                climbing = hands.IsClimbing, exhausted = hands.IsExhausted, running = movement.IsRunning, gravity = body.useGravity,
                requestedAnimation = arms.CurrentAnimation, lastPickup = arms.LastPickup, animatorStateHash = state.shortNameHash,
                animatorNormalizedTime = state.normalizedTime, animatorTransition = animator.IsInTransition(0),
                actualClips = string.Join(", ", animator.GetCurrentAnimatorClipInfo(0).Select(c => c.clip == null ? "<null>" : c.clip.name)),
                axesAssigned = arms.axeRenderers == null ? 0 : arms.axeRenderers.Length,
                axesEnabled = arms.axeRenderers == null ? 0 : arms.axeRenderers.Count(r => r != null && r.enabled),
                keyboardF = testKeyboard != null && testKeyboard.fKey.isPressed, keyboardShift = testKeyboard != null && testKeyboard.leftShiftKey.isPressed,
                keyboardW = testKeyboard != null && testKeyboard.wKey.isPressed, mouseRight = testMouse != null && testMouse.rightButton.isPressed,
                playerPosition = player.position };
        }
        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(KeyPrefix + "Active", false) || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
            RestoreReport(); if (report.runtimeErrorLogs.Count < 100) report.runtimeErrorLogs.Add(type + ": " + condition + "\n" + stackTrace);
            Checkpoint();
        }
        private static void RestoreReport()
        {
            if (report != null) return;
            string json = SessionState.GetString(KeyPrefix + "Report", "");
            report = string.IsNullOrEmpty(json) ? new Report { startedUtc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion, reportPath = ReportPath } : JsonUtility.FromJson<Report>(json);
        }
        private static void Checkpoint() { if (report != null) SessionState.SetString(KeyPrefix + "Report", JsonUtility.ToJson(report)); }
        private static void Finish(string status, bool stopPlay = true)
        {
            if (finishing) return; finishing = true; RestoreReport();
            try { Cleanup(); } catch (Exception ex) { report.errors.Add("Cleanup: " + ex); status = "failed"; }
            report.status = status; report.finishedUtc = DateTime.UtcNow.ToString("o");
            report.passed = status == "passed" && report.errors.Count == 0 && report.runtimeErrorLogs.Count == 0 && report.checks.Count > 0 && report.checks.All(c => c.passed);
            Checkpoint();
            try { Directory.CreateDirectory(Path.GetDirectoryName(ReportPath)); File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true)); }
            catch (Exception ex) { report.passed = false; report.status = "failed"; Debug.LogError("Could not save Alpine input-check report: " + ex); }
            SessionState.SetBool(KeyPrefix + "Active", false); SessionState.SetBool(KeyPrefix + "Initialized", false);
            Debug.Log("Alpine input checks " + (report.passed ? "PASSED" : "DID NOT PASS") + ": " + report.checks.Count + " checks. Report: " + ReportPath);
            if (stopPlay && EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        }
        private static void Cleanup()
        {
            heldRight = false; heldKeys = Array.Empty<Key>(); PumpInput();
            InputDevice keyboard = testKeyboard ?? InputSystem.GetDeviceById(SessionState.GetInt(KeyPrefix + "KeyboardId", -1));
            InputDevice mouse = testMouse ?? InputSystem.GetDeviceById(SessionState.GetInt(KeyPrefix + "MouseId", -1));
            if (keyboard != null && keyboard.added) { InputSystem.ResetDevice(keyboard); InputSystem.RemoveDevice(keyboard); }
            if (mouse != null && mouse.added) { InputSystem.ResetDevice(mouse); InputSystem.RemoveDevice(mouse); }
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (Application.isPlaying)
            {
                if (testObjects == null && ulong.TryParse(SessionState.GetString(KeyPrefix + "TemporaryRootEntityId", ""), out ulong temporaryId)) testObjects = EditorUtility.EntityIdToObject(EntityId.FromULong(temporaryId)) as GameObject;
                // Remove our temporary hierarchy synchronously before exiting with scene reload off.
                if (testObjects != null && testObjects.name == "TEMP_AlpineInputChecks_PlayModeOnly") Object.DestroyImmediate(testObjects);
                RestoreSavedState();
            }
            testKeyboard = null; testMouse = null;
            SessionState.SetInt(KeyPrefix + "KeyboardId", -1); SessionState.SetInt(KeyPrefix + "MouseId", -1);
            SessionState.EraseString(KeyPrefix + "TemporaryRootEntityId");
        }
    }
}
