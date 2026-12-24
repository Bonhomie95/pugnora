using System.Collections.Generic;
using UnityEngine;
using Pugnora.Sim;

namespace Pugnora.Game
{
    // Single speech channel. The referee always takes priority over ringside analysis.
    public static class Broadcast
    {
        public static float Ring = 1, Commentary = .91f, Corner = 1;
        public static bool DeviceNames, Captions = true;
        public static bool Talk = true;   // the ringside commentary, on or off: some people want only the fight
        static AudioSource source;
        static string speaker;
        static readonly float[] waveform = new float[256];

        public static float Speech(string who)
        {
            if (speaker != who || source == null || !source.isPlaying) return 0;
            source.GetOutputData(waveform,0);
            float energy = 0;
            foreach (float sample in waveform) energy += sample * sample;
            return Mathf.Clamp01(Mathf.Sqrt(energy / waveform.Length) * 6f);
        }
        static readonly Dictionary<string, AudioClip> clips = new();
        static readonly Dictionary<string, string> keys = new();
        static readonly Dictionary<string, string> lines = new();

        public static void Init(GameObject go)
        {
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            var script = Resources.Load<TextAsset>("Broadcast");
            if (script == null) return;
            foreach (string row in script.text.Split('\n'))
            {
                var pair = row.Trim().Split('|');
                if (pair.Length != 2) continue;
                lines[pair[0]] = pair[1];
                keys[pair[1]] = pair[0];
            }
        }

        public static string Line(string id) => lines.TryGetValue(id, out var line) ? line : "";
        public static void Stop() { if (source != null) source.Stop(); Voice.Stop(); }

        // Fighter names and judges' scores are generated per bout. The offline PA
        // track announces the sides and method while captions give the full billing.
        static string Key(string line)
        {
            if (keys.TryGetValue(line, out var key)) return key;
            if (line.StartsWith("Ladies")) return "pa_welcome";
            if (line.StartsWith("In the blue")) return "pa_blue";
            if (line.StartsWith("And in the red")) return "pa_red";
            if (line.StartsWith("For the")) return "pa_belt";
            if (line.StartsWith("Round "))
                for (int i = 2; i <= 15; i++)
                    if (line.StartsWith("Round " + Calls.Number(i).ToLowerInvariant() + "!") ||
                        line.StartsWith("Round " + Calls.Number(i).ToLowerInvariant() + ".")) return "pa_" + i;
            if (line.Contains("by knockout")) return "pa_ko";
            if (line.Contains("technical knockout")) return "pa_tko";
            if (line.Contains("doctor has stopped")) return "pa_doctor";
            if (line.Contains("referee stops")) return "pa_stopped";
            if (line.Contains("scorecards")) return "pa_score";
            if (line.Contains("split decision")) return "pa_split";
            if (line.Contains("majority decision")) return "pa_majority";
            if (line.Contains("unanimous decision")) return "pa_decision";
            if (line.Contains("is still")) return "pa_hold";
            if (line.Contains("new ")) return "pa_new";
            return null;
        }

        public static float Play(string who, string line)
        {
            Stop();
            bool analyst = who == "RINGSIDE";
            float gain = analyst ? (Talk ? Commentary : 0) : who == "COACH" ? Corner : Ring;
            if (gain <= 0 || string.IsNullOrEmpty(line)) return 0;
            string id = Key(line);
            if (source == null || id == null || (DeviceNames && Voice.Ready && who == "ANNOUNCER" && Line(id) != line))
            {
                Voice.Say(line, 1f, 1f, true, gain);
                return 0;
            }
            if (!clips.TryGetValue(id, out var clip)) clips[id] = clip = Resources.Load<AudioClip>("Commentary/" + id);
            if (clip == null) { Voice.Say(line, 1f, 1f, true, gain); return 0; }
            speaker = who;
            source.clip = clip;
            source.volume = gain;
            source.Play();
            return clip.length;
        }
    }
}
