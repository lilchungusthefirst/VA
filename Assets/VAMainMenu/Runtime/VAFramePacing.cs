using UnityEngine;
using UnityEngine.SceneManagement;

namespace VAMainMenu
{
    /// <summary>Bound rendering work without changing physics or online time.</summary>
    public sealed class VAFramePacing : MonoBehaviour
    {
        private static VAFramePacing instance;
        private bool menu;
        private int applied = int.MinValue;
        private int previousTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var root = new GameObject("VA Frame Pacing");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<VAFramePacing>();
        }

        private void OnEnable()
        {
            previousTarget = Application.targetFrameRate;
            SceneManager.activeSceneChanged += SceneChanged;
            SceneChanged(default, SceneManager.GetActiveScene());
        }

        private void SceneChanged(Scene before, Scene after)
        {
            menu = !after.IsValid() || after.name == "MainMenu";
            Apply();
        }

        private void Update() => Apply();

        private void Apply()
        {
            // Never throttle an unfocused online host: that would slow the partner.
            int target = menu || Time.timeScale == 0 ? 60 : 120;
            if (applied == target) return;
            applied = target;
            Application.targetFrameRate = target;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            if (Application.targetFrameRate == applied) Application.targetFrameRate = previousTarget;
        }
    }
}
