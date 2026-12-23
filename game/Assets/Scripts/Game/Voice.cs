using UnityEngine;

namespace Pugnora.Game
{
    /// The phone's own speech engine: free, offline on nearly every handset, and it can say any fighter's name.
    /// Captions carry every line too, so silence (no engine, no English voice, muted) costs nothing.
    public static class Voice
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        public static bool Ready => status == 0;
        static AndroidJavaObject tts; static volatile int status = int.MinValue; static bool tuned;

        sealed class OnInit : AndroidJavaProxy
        {
            public OnInit() : base("android.speech.tts.TextToSpeech$OnInitListener") { }
            [UnityEngine.Scripting.Preserve] public void onInit(int result) => status = result;   // not Unity's thread: only note it
        }

        /// The engine takes a moment to start, so ask for it before the first line is needed.
        public static void Warm()
        {
            if (tts != null) return;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", player.GetStatic<AndroidJavaObject>("currentActivity"), new OnInit());
        }

        public static void Say(string line, float rate, float pitch, bool interrupt, float gain = 1f)
        {
            Warm();
            if (status != 0 || AudioListener.volume <= 0f) { Debug.Log($"VOICE skipped (engine {status}, volume {AudioListener.volume}): {line}"); return; }
            if (!tuned)
            {
                tuned = true;
                using var locale = new AndroidJavaClass("java.util.Locale");
                if (tts.Call<int>("setLanguage", locale.GetStatic<AndroidJavaObject>("UK")) < 0) tts.Call<int>("setLanguage", locale.GetStatic<AndroidJavaObject>("US"));
            }
            tts.Call<int>("setSpeechRate", rate); tts.Call<int>("setPitch", pitch);
            using var extras = new AndroidJavaObject("android.os.Bundle");
            extras.Call("putFloat", "volume", gain * AudioListener.volume);
            int sent = tts.Call<int>("speak", line, interrupt ? 0 : 1, extras, "pugnora");   // QUEUE_FLUSH, QUEUE_ADD
            Debug.Log($"VOICE {(sent == 0 ? "said" : "failed")}: {line}");
        }

        public static void Stop() { if (status == 0) tts.Call<int>("stop"); }
#elif UNITY_IOS && !UNITY_EDITOR
        public static bool Ready => true;
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void pugnora_say(string line, float rate, float pitch, float volume, int interrupt);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void pugnora_hush();

        public static void Warm() { }
        public static void Say(string line, float rate, float pitch, bool interrupt, float gain = 1f) { if (AudioListener.volume > 0f) pugnora_say(line, rate, pitch, gain * AudioListener.volume, interrupt ? 1 : 0); }
        public static void Stop() => pugnora_hush();
#else
        public static bool Ready => false;
        public static void Warm() { }
        public static void Say(string line, float rate, float pitch, bool interrupt, float gain = 1f) { }
        public static void Stop() { }
#endif
    }
}
