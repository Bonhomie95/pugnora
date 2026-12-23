using UnityEngine;

namespace Pugnora.Game
{
    /// Graphics levels. "Auto" starts at the top each run and steps down on a phone that cannot keep up.
    public static class Quality
    {
        public static int Choice;   // 0 auto, 1 high, 2 medium, 3 low
        static int longSide, shortSide, auto;   // auto: how far Auto has stepped down this run

        public static int Tier => Choice > 0 ? Choice - 1 : auto;   // 0 high, 1 medium, 2 low

        public static void Apply()
        {
            int tier = Tier;
            QualitySettings.antiAliasing = tier == 0 ? 4 : tier == 1 ? 2 : 0;
            QualitySettings.shadows = tier == 2 ? ShadowQuality.Disable : ShadowQuality.All;
            QualitySettings.shadowResolution = tier == 0 ? ShadowResolution.VeryHigh : ShadowResolution.High;
            QualitySettings.skinWeights = tier == 2 ? SkinWeights.TwoBones : SkinWeights.FourBones;   // the phone presets cap at two
            QualitySettings.pixelLightCount = tier == 0 ? 4 : 2;
            if (Application.isEditor) return;   // the editor's window is not a phone's screen
            longSide = Mathf.Max(Display.main.systemWidth, Display.main.systemHeight); shortSide = Mathf.Min(Display.main.systemWidth, Display.main.systemHeight);   // the panel's own size, whatever we last asked for
            float s = Mathf.Min(1f, (tier == 0 ? 1080f : tier == 1 ? 900f : 720f) / shortSide);   // a 1280-line phone does not need them all
            int w = Mathf.RoundToInt(longSide * s), h = Mathf.RoundToInt(shortSide * s);
            Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            Debug.Log($"GFX level {tier} ({(Choice == 0 ? "auto" : "chosen")}): {w}x{h} of {longSide}x{shortSide}");
        }

        /// A folding phone opened or closed, or the window was resized: size the picture for the new screen.
        public static void Watch()
        {
            if (Application.isEditor || shortSide == 0) return;
            if (Mathf.Max(Display.main.systemWidth, Display.main.systemHeight) != longSide || Mathf.Min(Display.main.systemWidth, Display.main.systemHeight) != shortSide) Apply();
        }

        /// The frame watch saw a slow spell. ponytail: never steps back up within a run; the next launch starts at the top again.
        public static void StepDown()
        {
            if (Choice != 0 || Tier >= 2) return;
            auto++; Apply();
        }
    }

    public sealed class FrameWatch
    {
        float grace = 3f, time; int frames; bool slowBefore;

        /// True after two spells running under 45 frames a second: one passing stall must not lower the graphics for good.
        public bool Slow(float dt)
        {
            if (dt > 0.5f) return false;   // back from a pause or a load: not the frame rate
            if (grace > 0) { grace -= dt; return false; }
            time += dt; frames++;
            if (time < 4f) return false;
            bool slow = frames < 45f * time; time = 0; frames = 0;
            bool down = slow && slowBefore; slowBefore = slow && !down;
            if (down) grace = 3f;   // let the new level settle before judging it
            return down;
        }
    }
}
