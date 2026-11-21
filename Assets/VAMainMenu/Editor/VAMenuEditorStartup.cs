#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VAMainMenu.Editor
{
    [InitializeOnLoad]
    public static class VAMenuEditorStartup
    {
        public const string MenuPath = "Assets/VAMainMenu/Scenes/MainMenu.unity";
        static VAMenuEditorStartup() { EditorApplication.delayCall += Configure; }
        private static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuPath);
            if (menu != null) EditorSceneManager.playModeStartScene = menu;
        }
    }
}
#endif
