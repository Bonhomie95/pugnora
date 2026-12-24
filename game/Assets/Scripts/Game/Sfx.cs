using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    /// The sound of the fight, made in code as the game starts: leather, the bell and a hall full of people,
    /// with no audio files to ship or to license.
    public static class Sfx
    {
        public static readonly string[] Names = { "head", "heavy", "body", "block", "whoosh", "thud", "bell", "bells", "tick", "crowd", "roar", "water", "pulse", "cheer", "ooh", "applause" };
        const int Rate = 44100, Voices = 8;
        public static float Effects = 1, Audience = .68f;
        const float Murmur = 0.22f;
        static AudioSource[] pool, cheers, shouts; static int next, cheer, shout; static float cheerLevel; static AudioSource crowd;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static void Init(GameObject go)
        {
            Broadcast.Init(go);
            pool = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) pool[i] = go.AddComponent<AudioSource>();   // each has its own pitch, so a new sound never bends one still playing
            cheers = new[] { go.AddComponent<AudioSource>(), go.AddComponent<AudioSource>() };
            shouts = new[] { go.AddComponent<AudioSource>(), go.AddComponent<AudioSource>(), go.AddComponent<AudioSource>() };
            crowd = go.AddComponent<AudioSource>();
            foreach (var name in Names)
            {
                var d = Synth(name);
                var c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); clips[name] = c;
            }
            crowd.clip = clips["crowd"]; crowd.loop = true; crowd.volume = Murmur * Audience; crowd.Play();
        }

        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (pool == null || pool[0] == null || !clips.TryGetValue(name, out var c)) return;
            var s = pool[next = (next + 1) % Voices]; s.Stop(); s.pitch = pitch; s.PlayOneShot(c, vol * Effects);
        }

        /// Something worth shouting about: 1 is a knockdown or the end, about 0.4 a big shot.
        public static void Roar(float strength)
        {
            if (cheers == null || cheers[0] == null || (cheers[cheer].isPlaying && strength <= cheerLevel + 0.2f)) return;
            cheer = 1 - cheer; cheerLevel = strength;   // the last one dies away on the other source, so nothing clicks
            var s = cheers[cheer]; s.clip = clips["roar"]; s.volume = Audience * Mathf.Clamp01(0.1f + 0.4f * strength); s.pitch = UnityEngine.Random.Range(0.92f, 1.08f); s.Play();
            // the hall's rush of noise, and over it people: a cheer for the big moments, an "ooh" for a hard shot, hands for the rest
            Shout(strength > 0.6f ? "cheer" : strength > 0.37f ? "ooh" : "applause", Mathf.Clamp01(0.3f + 0.65f * strength));
        }

        /// The crowd's own voice: "cheer", "ooh" or "applause".
        public static void Shout(string kind, float vol)
        {
            if (shouts == null || shouts[0] == null || !clips.TryGetValue(kind, out var c)) return;
            var s = shouts[shout = (shout + 1) % shouts.Length]; s.clip = c; s.volume = Audience * vol; s.pitch = UnityEngine.Random.Range(0.95f, 1.06f); s.Play();
        }

        /// The hall gets louder with the action, and settles again in Tick.
        public static void Gym(bool quiet)
        {
            if (crowd != null) crowd.mute = quiet;
            if (cheers != null) foreach (var source in cheers) if (source != null) source.mute = quiet;
            if (shouts != null) foreach (var source in shouts) if (source != null) source.mute = quiet;
        }
        public static void CrowdLevel(float v) { if (crowd != null) crowd.volume = Mathf.Max(crowd.volume, Audience * Mathf.Clamp01(v)); }
        public static void Tick(float dt) { if (crowd != null) crowd.volume = Mathf.MoveTowards(crowd.volume, Murmur * Audience, dt * .22f); }

        // ---------------------------------------------------------------- synthesis

        /// One sound as samples at 44.1 kHz. The same every time.
        public static float[] Synth(string name)
        {
            var r = new System.Random(Array.IndexOf(Names, name) + 11);
            float Hiss() => (float)(r.NextDouble() * 2 - 1);
            switch (name)
            {
                case "pulse":
                    return Mix(.41f, .8f, (Sweep(.41f, 124, 49, .045f), 1f, Hit(19)),
                        (Sweep(.41f, 94, 56, .22f), .48f, t => Mathf.Exp(-Mathf.Abs(t - .155f) * 35f)));
                case "water":
                    return Mix(.56f, .56f, (Band(r, .56f, 3200, 1.1f), .32f, t => Mathf.Sin(t * 5.61f)),
                        (Sweep(.56f, 370, 790, .4f), .19f, t => Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 53f)), 9) * Mathf.Sin(t * 5.61f)),
                        (Low(r, .56f, 630), .7f, t => Mathf.Exp(-Mathf.Abs(t - .35f) * 17f)));
                case "head":
                    return Mix(0.22f, 0.75f, (Band(r, 0.22f, 2600, 0.9f), 0.8f, Hit(85)), (Band(r, 0.22f, 950, 1.4f), 0.7f, Hit(38)), (Sweep(0.22f, 200, 95, 0.03f), 0.6f, Hit(26)));
                case "heavy":
                    return Mix(0.45f, 0.9f, (Band(r, 0.45f, 1900, 0.8f), 0.8f, Hit(55)), (Low(r, 0.45f, 260), 0.9f, Hit(13)), (Sweep(0.45f, 150, 45, 0.05f), 1f, Hit(10)), (Band(r, 0.45f, 700, 1.2f), 0.5f, Hit(25)));
                case "body":
                    return Mix(0.3f, 0.8f, (Sweep(0.3f, 120, 48, 0.04f), 1f, Hit(16)), (Low(r, 0.3f, 420), 0.8f, Hit(28)), (Band(r, 0.3f, 1300, 1f), 0.25f, Hit(80)));
                case "block":
                    return Mix(0.14f, 0.65f, (Band(r, 0.14f, 620, 2f), 1f, Hit(55)), (Sweep(0.14f, 170, 90, 0.02f), 0.5f, Hit(45)), (Band(r, 0.14f, 1800, 1f), 0.3f, Hit(120)));
                case "whoosh":
                    return Mix(0.22f, 0.3f, (Band(r, 0.22f, t => 450 + t / 0.22f * 1100, 1.6f), 1f, t => Mathf.Pow(Mathf.Sin(Mathf.PI * t / 0.22f), 2)));
                case "thud":
                    return Mix(0.6f, 0.85f, (Sweep(0.6f, 80, 38, 0.08f), 1f, Hit(9)), (Low(r, 0.6f, 220), 0.8f, Hit(15)), (Band(r, 0.6f, 900, 1f), 0.2f, Hit(60)));
                case "bell": return Mix(2.2f, 0.6f, (Bell(r, 2.2f), 1f, t => 1f));
                case "bells":
                    {   // three strikes: that is the fight
                        var one = Bell(r, 2.2f); var all = new float[(int)(Rate * 2.9f)];
                        for (int k = 0; k < 3; k++) for (int i = 0, o = (int)(k * 0.32f * Rate); i < one.Length && o + i < all.Length; i++) all[o + i] += one[i];
                        return Level(all, 0.65f);
                    }
                case "tick": return Mix(0.08f, 0.35f, (Sweep(0.08f, 900, 900, 1f), 1f, Hit(60)));
                case "crowd":
                    {   // a bed of noise under a dozen people talking, joined end to start so the loop has no seam
                        const float len = 6f, join = 0.5f;
                        var all = Scale(Low(r, len + join, 700), 0.5f);
                        for (int v = 0; v < 14; v++)
                        {
                            float pitch = 250 + (float)r.NextDouble() * 700, beat = 2f + (float)r.NextDouble() * 3f, gate = 0.1f + (float)r.NextDouble() * 0.3f, a = Hiss() * 3.14f, b = Hiss() * 3.14f;
                            var voice = Band(r, len + join, pitch, 4f);
                            for (int i = 0; i < voice.Length; i++)
                            {
                                float t = i / (float)Rate, s = Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * beat * t + a));
                                all[i] += voice[i] * 0.22f * s * s * (0.4f + 0.6f * Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * gate * t + b)));
                            }
                        }
                        int n = (int)(Rate * len), fade = (int)(Rate * join);
                        var loop = new float[n]; Array.Copy(all, loop, n);
                        for (int i = 0; i < fade; i++) { float w = i / (float)fade; loop[i] = all[i] * w + all[n + i] * (1 - w); }
                        return Level(loop, 0.5f);
                    }
                case "cheer":   // "yeah!": up, held, and falling away
                    return Throats(r, 2.9f, 30, 0.45f, t => t < 0.35f ? 0.9f + 0.4f * t / 0.35f : 1.3f - 0.22f * Mathf.Min(1f, (t - 0.35f) / 2f), new[] { 540f, 1800f, 2600f }, new[] { 760f, 1250f, 2700f }, 0.75f);
                case "ooh":   // a hard shot or a near thing: down the scale together
                    return Throats(r, 1.5f, 22, 0.18f, t => 1.12f - 0.3f * Mathf.Min(1f, t / 1.1f), new[] { 430f, 950f, 2400f }, new[] { 370f, 800f, 2300f }, 0.6f);
                case "applause":
                    {   // hundreds of hands, thick at first and thinning out
                        const float len = 3.2f; var d = new float[(int)(Rate * len)];
                        var claps = new[] { Mix(0.03f, 1f, (Band(r, 0.03f, 1500, 1.2f), 1f, Hit(150))), Mix(0.03f, 1f, (Band(r, 0.03f, 2200, 1.2f), 1f, Hit(170))), Mix(0.03f, 1f, (Band(r, 0.03f, 3000, 1.4f), 1f, Hit(190))) };
                        for (int k = 0; k < 1000; k++)
                        {
                            var clap = claps[r.Next(3)]; float gain = 0.25f + 0.75f * (float)r.NextDouble();
                            int at = (int)(Math.Pow(r.NextDouble(), 1.7) * (len - 0.05f) * Rate);
                            for (int i = 0; i < clap.Length && at + i < d.Length; i++) d[at + i] += clap[i] * gain;
                        }
                        return Level(d, 0.55f);
                    }
                default:   // roar
                    Func<float, float> swell = t => Mathf.Min(1f, t / 0.3f) * Mathf.Exp(-Mathf.Max(0, t - 0.9f) * 1.5f) * (1f + 0.15f * Mathf.Sin(2 * Mathf.PI * 6.5f * t));
                    return Mix(3.2f, 0.7f, (Band(r, 3.2f, 600, 1.2f), 1f, swell), (Band(r, 3.2f, 1100, 1.5f), 0.7f, swell), (Band(r, 3.2f, 2200, 1.5f), 0.35f, swell));
            }
        }

        /// A crowd finding its voice: many throats on one vowel, each a buzz through three resonances, no two starting together.
        /// bend: the pitch over a voice's own time, as a multiple of where it started. from, to: the vowel's resonances as it opens.
        static float[] Throats(System.Random r, float len, int count, float stagger, Func<float, float> bend, float[] from, float[] to, float peak)
        {
            int n = (int)(Rate * len); var all = new float[n]; var lp = new float[3]; var bp = new float[3];
            for (int v = 0; v < count; v++)
            {
                bool woman = r.NextDouble() < 0.4;
                float note = (woman ? 215f : 120f) * (0.85f + 0.45f * (float)r.NextDouble()), throat = (woman ? 1.15f : 1f) * (0.94f + 0.12f * (float)r.NextDouble());
                float start = (float)r.NextDouble() * stagger, hold = len * (0.4f + 0.35f * (float)r.NextDouble()), waver = 4.5f + 2f * (float)r.NextDouble(), gain = 0.5f + 0.5f * (float)r.NextDouble(), phase = 0;
                lp[0] = lp[1] = lp[2] = bp[0] = bp[1] = bp[2] = 0;
                for (int i = (int)(start * Rate); i < n; i++)
                {
                    float t = i / (float)Rate - start; if (t > hold + 0.6f) break;
                    float loud = Mathf.Min(1f, t / 0.07f) * (t < hold ? 1f : Mathf.Exp(-(t - hold) * 7f)) * Mathf.Min(1f, (n - i) / (0.05f * Rate));
                    phase += note * bend(t) * (1f + 0.012f * Mathf.Sin(2 * Mathf.PI * waver * t)) / Rate; phase -= Mathf.Floor(phase);
                    float buzz = 2f * phase - 1f + 0.18f * (float)(r.NextDouble() * 2 - 1), open = Mathf.Min(1f, t / 0.4f), sum = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Lerp(from[k], to[k], open) * throat / Rate);
                        lp[k] += f * bp[k]; bp[k] += f * (buzz - lp[k] - bp[k] / 7f);
                        sum += bp[k] * (k == 0 ? 1f : k == 1 ? 0.6f : 0.3f);
                    }
                    all[i] += sum * loud * gain;
                }
            }
            return Level(all, peak);
        }

        /// A struck ring bell: partials that do not line up, two of them beating, and the tap of the hammer.
        static float[] Bell(System.Random r, float len)
        {
            var d = new float[(int)(Rate * len)]; var tap = Band(r, len, 3000, 1f);
            (float f, float amp, float decay)[] partials = { (740, 1f, 1.7f), (741.9f, 0.5f, 1.7f), (1718, 0.55f, 2.8f), (3150, 0.3f, 4.5f), (4910, 0.15f, 7f) };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, v = tap[i] * 0.4f * Mathf.Exp(-t * 220);
                foreach (var p in partials) v += p.amp * Mathf.Sin(2 * Mathf.PI * p.f * t) * Mathf.Exp(-t * p.decay);
                d[i] = v;
            }
            return d;
        }

        /// Sharp start (2 ms, so it does not click), then dies away.
        static Func<float, float> Hit(float decay) => t => Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.002f);

        /// A tone whose pitch falls from one note towards another.
        static float[] Sweep(float len, float from, float to, float over)
        {
            var d = new float[(int)(Rate * len)]; float phase = 0;
            for (int i = 0; i < d.Length; i++) { phase += 2 * Mathf.PI * (to + (from - to) * Mathf.Exp(-i / (Rate * over))) / Rate; d[i] = Mathf.Sin(phase); }
            return d;
        }

        static float[] Band(System.Random r, float len, float centre, float q) => Band(r, len, t => centre, q);
        static float[] Band(System.Random r, float len, Func<float, float> centre, float q) => Filter(r, len, centre, q, false);
        static float[] Low(System.Random r, float len, float cutoff) => Filter(r, len, t => cutoff, 0.7f, true);

        /// White noise through a two-pole state-variable filter.
        static float[] Filter(System.Random r, float len, Func<float, float> at, float q, bool low)
        {
            var d = new float[(int)(Rate * len)]; float lp = 0, bp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(at(i / (float)Rate), Rate / 6f) / Rate);
                lp += f * bp; bp += f * ((float)(r.NextDouble() * 2 - 1) - lp - bp / q);
                d[i] = low ? lp : bp;
            }
            return d;
        }

        /// Layers, each brought to the same height first so the gains mean what they say, then the whole set to the given peak.
        static float[] Mix(float len, float peak, params (float[] layer, float gain, Func<float, float> shape)[] parts)
        {
            var d = new float[(int)(Rate * len)];
            foreach (var p in parts)
            {
                var layer = Level(p.layer, p.gain);
                for (int i = 0; i < d.Length && i < layer.Length; i++) d[i] += layer[i] * p.shape(i / (float)Rate);
            }
            return Level(d, peak);
        }

        static float[] Level(float[] d, float peak)
        {
            float max = 1e-6f; foreach (var v in d) max = Mathf.Max(max, Mathf.Abs(v));
            return Scale(d, peak / max);
        }

        static float[] Scale(float[] d, float by) { for (int i = 0; i < d.Length; i++) d[i] *= by; return d; }
    }
}
