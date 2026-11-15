using System;
namespace VAHealth
{
    public static class HealthRules
    {
        public static float FallDamage(float metres, float safeMetres, float damagePerMetre)
        {
            if (float.IsNaN(metres) || float.IsInfinity(metres)) return 0f;
            return Math.Max(0f, metres - Math.Max(0f, safeMetres)) * Math.Max(0f, damagePerMetre);
        }
        public static float ApplyDamage(float current, float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f) return current;
            return Math.Max(0f, current - amount);
        }
        public static bool IsCritical(float current, float maximum)
        {
            return current > 0f && (double)current * 100.0 < (double)Math.Max(1f, maximum) * 15.0;
        }
        public static float HealingAmount(float current, float maximum, float amount, bool unconscious)
        {
            if (unconscious || current <= 0f || float.IsNaN(current) || float.IsInfinity(current) ||
                float.IsNaN(maximum) || float.IsInfinity(maximum) ||
                float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f) return 0f;
            return Math.Min(amount, Math.Max(0f, maximum - current));
        }
    }
    public sealed class FallTracker
    {
        public bool Airborne { get; private set; }
        public float Peak { get; private set; }
        public void Reset(float height) { Peak = height; Airborne = false; }
        public void Sample(float height, bool attachedToWall)
        {
            if (attachedToWall) { Reset(height); return; }
            Airborne = true;
            Peak = Math.Max(Peak, height);
        }
        public float Land(float height)
        {
            float distance = Airborne ? Math.Max(0f, Peak - height) : 0f;
            Reset(height);
            return distance;
        }
    }
}
