using System;

namespace VAStamina
{
    // No engine dependencies: the same rules can be checked without opening Unity.
    public static class StaminaRules
    {
        public static void Step(ref float stamina, ref bool exhausted, ref float restTime,
            float delta, float maxStamina, float cost, bool standingStill,
            float staminaRegen, float recoveryDelay, float exhaustionCooldown)
        {
            if (delta <= 0f) return;
            maxStamina = Math.Max(1f, maxStamina);
            stamina = Math.Max(0f, Math.Min(stamina, maxStamina));
            if (cost > 0f && !exhausted)
            {
                stamina = Math.Max(0f, stamina - cost * delta);
                restTime = 0f;
            }
            if (stamina <= 0f && !exhausted)
            {
                exhausted = true;
                restTime = 0f;
            }
            if (cost > 0f) return;
            if (!standingStill)
            {
                restTime = 0f;
                return;
            }
            float delay = Math.Max(0f, exhausted ? exhaustionCooldown : recoveryDelay);
            float previousRestTime = restTime;
            restTime += delta;
            float rechargeTime = Math.Max(0f, restTime - delay) - Math.Max(0f, previousRestTime - delay);
            stamina = Math.Min(maxStamina, stamina + Math.Max(0f, staminaRegen) * rechargeTime);
            if (stamina >= maxStamina) exhausted = false;
        }
    }
}
