using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    /// Procedural placeholder audio so the game has feedback with zero asset files.
    public static class Sfx
    {
        static AudioSource src, crowd; static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static System.Random rnd = new System.Random(5);

        public static void Init(GameObject go)
        {
            src = go.AddComponent<AudioSource>(); crowd = go.AddComponent<AudioSource>();
            clips["thud"] = Make(0.22f, (t, n) => (float)(Math.Sin(2 * Math.PI * (90 - 120 * t) * t) * Math.Exp(-t * 22) * 0.9 + n * Math.Exp(-t * 60) * 0.4));
            clips["block"] = Make(0.16f, (t, n) => (float)(Math.Sin(2 * Math.PI * 60 * t) * Math.Exp(-t * 30) * 0.6 + n * Math.Exp(-t * 90) * 0.2));
            clips["whoosh"] = Make(0.25f, (t, n) => (float)(n * Math.Sin(Math.PI * t / 0.25) * 0.18));
            clips["bell"] = Make(1.2f, (t, n) => (float)((Math.Sin(2 * Math.PI * 880 * t) + 0.5 * Math.Sin(2 * Math.PI * 1320 * t)) * Math.Exp(-t * 3) * 0.35));
            clips["tick"] = Make(0.08f, (t, n) => (float)(Math.Sin(2 * Math.PI * 600 * t) * Math.Exp(-t * 50) * 0.4));
            float lp = 0;
            var c = AudioClip.Create("crowd", 44100 * 3, 1, 44100, false);
            var d = new float[44100 * 3];
            for (int i = 0; i < d.Length; i++) { lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * 0.04f; d[i] = lp * 0.9f; }
            c.SetData(d, 0); crowd.clip = c; crowd.loop = true; crowd.volume = 0.25f; crowd.Play();
        }

        static AudioClip Make(float len, Func<float, float, float> f)
        {
            int n = (int)(44100 * len); var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = f(i / 44100f, (float)(rnd.NextDouble() * 2 - 1));
            var c = AudioClip.Create("sfx", n, 1, 44100, false); c.SetData(d, 0); return c;
        }

        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (src == null || !clips.TryGetValue(name, out var c)) return;
            src.pitch = pitch; src.PlayOneShot(c, vol);
        }
        public static void CrowdLevel(float v) { if (crowd != null) crowd.volume = Mathf.Clamp01(v); }
    }
}
