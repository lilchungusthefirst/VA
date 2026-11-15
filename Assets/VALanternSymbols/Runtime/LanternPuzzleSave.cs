using System;
using System.IO;
using UnityEngine;

namespace VALanternSymbols
{
    /// <summary>Fresh sessions by default; optional authority-only disk persistence.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-450)]
    public sealed class LanternPuzzleSave : MonoBehaviour
    {
        public LanternPuzzleState state;
        [Tooltip("Use the same stable slot as the rest of your world save. Safe filename characters only.")]
        public string saveSlot = "world-01";
        [Tooltip("Resume the previous saved puzzle on launch. Off starts with a closed cache and unclaimed rewards.")]
        public bool loadOnStart = false;
        [Tooltip("Write progress to disk during play. Off keeps progress only for the current game session.")]
        public bool saveOnChanges = false;
        public bool HasError { get; private set; }
        public string LastError { get; private set; }
        public string SavePath { get; private set; }
        private bool initialized;
        private bool loading;
        private LanternPuzzleState subscribed;

        // Runs on app launch AND each Editor Play entry, including when both reloads
        // are disabled. A retained in-memory model must not carry claims into a new run.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BeginGameSession()
        {
            foreach (var saver in FindObjectsByType<LanternPuzzleSave>(FindObjectsInactive.Include))
                if (saver.isActiveAndEnabled) saver.BeginSession();
        }

        private void BeginSession()
        {
            if (subscribed != null) subscribed.StateChanged -= Changed;
            subscribed = null;
            initialized = false;
            loading = false;
            HasError = false;
            LastError = null;
            SavePath = null;
            if (state == null) state = GetComponent<LanternPuzzleState>();
            if (state != null && state.isAuthority)
            {
                state.SetCommandsBlocked(false);
                if (!state.ResetAuthority()) { Fail(state.LastError); return; }
            }
            Initialize();
        }

        private void Start() { Initialize(); }

        public bool Initialize() => InitializeCore(loadOnStart);

        private bool InitializeCore(bool shouldLoad)
        {
            if (initialized) return !HasError;
            if (state == null) state = GetComponent<LanternPuzzleState>();
            if (state == null) return Fail("Assign LanternPuzzleState.");
            initialized = true;
            if (!state.isAuthority) return true;
            if (!IsSafeName(saveSlot) || !IsSafeName(state.puzzleId)) return Fail("Save slot and puzzle ID must contain 1–64 ASCII letters, digits, '-' or '_'.");
            SavePath = Path.Combine(Application.persistentDataPath, "VALanternSymbols", saveSlot + "__" + state.puzzleId + ".json");
            subscribed = state;
            state.StateChanged += Changed;
            if (shouldLoad && File.Exists(SavePath)) return LoadExisting();
            return true;
        }

        public bool Load()
        {
            if (!initialized && !InitializeCore(false)) return false;
            return LoadExisting();
        }

        private bool LoadExisting()
        {
            if (state == null || !state.isAuthority || string.IsNullOrEmpty(SavePath)) return false;
            if (!File.Exists(SavePath)) return true;
            try
            {
                loading = true;
                string json = File.ReadAllText(SavePath);
                if (string.IsNullOrWhiteSpace(json)) return Fail("The save file is empty. The original is preserved.");
                var snapshot = JsonUtility.FromJson<LanternPuzzleSnapshot>(json);
                if (!state.RestoreAuthority(snapshot)) return Fail(state.LastError + " The original save is preserved.");
                HasError = false; LastError = null; state.SetCommandsBlocked(false);
                return true;
            }
            catch (Exception exception) { return Fail("Could not load puzzle save: " + exception.Message); }
            finally { loading = false; }
        }

        private void Changed(LanternPuzzleSnapshot snapshot)
        {
            if (isActiveAndEnabled && !loading && !state.LastChangeWasRestore && saveOnChanges) SaveNow();
        }

        public bool SaveNow()
        {
            if (!initialized && !Initialize()) return false;
            if (HasError || state == null || !state.isAuthority || string.IsNullOrEmpty(SavePath)) return false;
            try
            {
                LanternPuzzleSnapshot snapshot = state.Snapshot;
                if (snapshot == null) return Fail("Puzzle state is not configured.");
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                string temporary = SavePath + ".tmp";
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(snapshot, true));
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(SavePath)) File.Replace(temporary, SavePath, SavePath + ".bak");
                else File.Move(temporary, SavePath);
                return true;
            }
            catch (Exception exception) { return Fail("Could not save puzzle state: " + exception.Message); }
        }

        /// <summary>Explicit New Game. Keeps the previous file as a dated archive, even if corrupt.</summary>
        public bool StartNewSave()
        {
            if (!initialized) Initialize();
            if (state == null || !state.isAuthority || string.IsNullOrEmpty(SavePath)) return false;
            try
            {
                if (File.Exists(SavePath)) File.Move(SavePath, SavePath + ".archived-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff"));
                loading = true;
                if (!state.ResetAuthority()) return false;
                HasError = false; LastError = null; state.SetCommandsBlocked(false);
                loading = false;
                return SaveNow();
            }
            catch (Exception exception) { return Fail("Could not start new puzzle save: " + exception.Message); }
            finally { loading = false; }
        }

        private bool Fail(string message)
        {
            HasError = true; LastError = message;
            if (state != null && state.isAuthority) state.SetCommandsBlocked(true);
            Debug.LogError("Lantern puzzle persistence: " + message, this);
            return false;
        }

        private static bool IsSafeName(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64) return false;
            foreach (char c in value)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '-' && c != '_') return false;
            return true;
        }

        private void OnDestroy() { if (subscribed != null) subscribed.StateChanged -= Changed; }
    }
}
