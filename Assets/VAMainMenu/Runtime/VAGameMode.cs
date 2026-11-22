using UnityEngine;

namespace VAMainMenu
{
    /// <summary>The mode is chosen before loading the adventure and stays fixed for that run.</summary>
    public static class VAGameMode
    {
        public enum Mode { Menu, SinglePlayer, Cooperative }
        public static Mode Current { get; private set; }
        public static bool IsSinglePlayer => Current == Mode.SinglePlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetToMenu() => Current = Mode.Menu;
        public static void BeginSinglePlayer() => Current = Mode.SinglePlayer;
        public static void BeginCooperative() => Current = Mode.Cooperative;

        public static bool UseSoloPuzzles(bool editorPreview)
            => IsSinglePlayer || (Current == Mode.Menu && Application.isEditor && editorPreview);
    }
}
