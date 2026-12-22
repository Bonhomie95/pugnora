using UnityEngine;

namespace Pugnora.Game
{
    /// A short tap in the hand, as strong as the blow: the system's own long buzz is far too much for a jab.
    public static class Haptic
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject motor;

        public static void Tap(int strength)   // 0 light, 1 solid, 2 knockdown
        {
            if (motor == null)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                motor = player.GetStatic<AndroidJavaObject>("currentActivity").Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            using var effects = new AndroidJavaClass("android.os.VibrationEffect");   // Android 8, the oldest the game runs on
            using var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", strength == 0 ? 12L : strength == 1 ? 28L : 70L, strength == 0 ? 90 : strength == 1 ? 170 : 255);
            motor.Call("vibrate", effect);
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void pugnora_tap(int strength);
        public static void Tap(int strength) => pugnora_tap(strength);
#else
        public static void Tap(int strength) { }
#endif
    }
}
