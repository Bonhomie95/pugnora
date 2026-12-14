using System;

namespace Pugnora.Controls
{
    /// Pure logic (no UnityEngine) so it is unit-testable. Screen space: +y is up.
    /// Straight punches are taps; a swipe follows the path of the glove. Pulling down ducks.
    /// ponytail: fixed thresholds in screen fractions; tune on device, expose in Settings later.
    public static class SwipeClassifier
    {
        public const float MinLength = 0.05f;   // fraction of screen height; below = a tap
        public const float MaxLength = 0.3f;    // power saturates here

        public static FightAction Classify(float dx, float dy)
        {
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < MinLength) return new FightAction(Intent.None, 0f);
            float power = Math.Min(0.5f + len / MaxLength * 0.5f, 1f);

            // left to right = the left hand sweeping across, and the reverse
            if (Math.Abs(dx) > Math.Abs(dy) * 1.1f) return new FightAction(dx > 0 ? Intent.HookLeft : Intent.HookRight, power);
            return new FightAction(dy > 0 ? Intent.Uppercut : Intent.Duck, power);
        }
    }
}
