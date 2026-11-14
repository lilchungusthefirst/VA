using System;
namespace VAHealth
{
    public struct FaintFrame
    {
        public float BlackAlpha;
        public float ScreenAlpha;
        public bool ScreenVisible;
        public bool Complete;
    }
    public static class FaintTransition
    {
        // The caller supplies unscaled elapsed time: pausing gameplay cannot freeze the fade.
        public static FaintFrame Evaluate(float elapsed, float faintDuration, float screenFadeDuration)
        {
            float blackout = Math.Max(0f, faintDuration);
            float reveal = Math.Max(0f, screenFadeDuration);
            float time = Math.Max(0f, elapsed);
            bool show = time >= blackout;
            return new FaintFrame
            {
                BlackAlpha = blackout > 0f ? Smooth(time / blackout) : 1f,
                ScreenAlpha = !show ? 0f : reveal > 0f ? Smooth((time - blackout) / reveal) : 1f,
                ScreenVisible = show,
                Complete = time >= blackout + reveal
            };
        }
        private static float Smooth(float value)
        {
            float t = Math.Max(0f, Math.Min(1f, value));
            return t * t * (3f - 2f * t);
        }
    }
}
