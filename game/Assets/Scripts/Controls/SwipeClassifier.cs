using System;

namespace Pugnora.Controls
{
    /// Pure logic (no UnityEngine) so it is unit-testable. Screen space: +y is up.
    /// ponytail: fixed thresholds in screen fractions; tune on device, expose in Settings later.
    public static class SwipeClassifier
    {
        public const float MinLength = 0.04f;   // fraction of screen height; below = tap/ignored
        public const float CrossLength = 0.18f; // longer upward swipe = cross
        public const float MaxLength = 0.35f;   // power saturates here

        public static FightAction Classify(float dx, float dy)
        {
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < MinLength) return new FightAction(Intent.None, 0f);
            float power = Math.Min(len / MaxLength, 1f);
            float ax = Math.Abs(dx), ay = Math.Abs(dy);

            if (ax > ay * 1.2f) return new FightAction(dx < 0 ? Intent.HookLeft : Intent.HookRight, power);
            if (dy < 0) return new FightAction(Intent.Uppercut, power); // swipe down-then-release scoops up
            return new FightAction(len >= CrossLength ? Intent.Cross : Intent.Jab, power);
        }
    }
}
