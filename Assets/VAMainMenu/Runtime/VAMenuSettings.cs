using UnityEngine;
using UnityEngine.SceneManagement;

namespace VAMainMenu
{
    public static class VAMenuSettings
    {
        public const string VolumeKey = "VA.Menu.MasterVolume";
        public const string SensitivityKey = "VA.Menu.MouseSensitivity";
        public const string FullscreenKey = "VA.Menu.Fullscreen";
        public static float Volume { get; private set; } = 1f;
        public static float Sensitivity { get; private set; } = 4f;
        public static bool Fullscreen { get; private set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            Load();
        }

        public static void Load()
        {
            SetVolume(PlayerPrefs.GetFloat(VolumeKey, 1f));
            SetSensitivity(PlayerPrefs.GetFloat(SensitivityKey, 4f));
            SetFullscreen(PlayerPrefs.GetInt(FullscreenKey, 1) != 0);
        }

        public static void SetVolume(float value)
        {
            Volume = Mathf.Clamp01(float.IsNaN(value) ? 1f : value);
            AudioListener.volume = Volume;
        }

        public static void SetSensitivity(float value)
        {
            Sensitivity = Mathf.Clamp(float.IsNaN(value) ? 4f : value, .5f, 10f);
            ApplyToPlayers();
        }

        public static void SetFullscreen(bool value)
        {
            Fullscreen = value;
            // The Editor owns its windows; the standalone game owns its display mode.
            if (!Application.isEditor)
                Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void SceneLoaded(Scene scene, LoadSceneMode mode) => ApplyToPlayers();
        private static void ApplyToPlayers()
        {
            foreach (var player in Object.FindObjectsByType<mvmt>(FindObjectsInactive.Include))
                player.sens = Sensitivity;
        }
    }
}
