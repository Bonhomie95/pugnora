using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    [System.Serializable] sealed class ClipJson { public int n; public bool loop; public float[] rot; public float[] loc; }

    /// Plays Blender-authored clips (baked to JSON) on the imported joint hierarchy.
    /// The FBX keeps Blender-space local transforms under a root that carries the axis conversion, so clip values are used raw.
    public sealed class BoxerRig
    {
        sealed class Clip { public int n; public bool loop; public Quaternion[] rot; public Vector3[] loc; }
        static Dictionary<string, Clip> clips; static string[] jointNames; static float fps = 30f;

        readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
        public readonly GameObject Go, Holder; readonly Quaternion[] rest;
        Clip cur; string curName; float t, dur = 1f; float fade, fadeT; Quaternion[] snapRot; Vector3[] snapLoc;
        public string Current => curName; public bool Finished => cur != null && !cur.loop && t >= dur;
        readonly List<Renderer> rends = new List<Renderer>();

        static void Load()
        {
            if (clips != null) return;
            clips = new Dictionary<string, Clip>();
            var ta = Resources.Load<TextAsset>("BoxerClips");
            var root = JsonUtility.FromJson<Wrapper>(Fix(ta.text));
            fps = root.fps; jointNames = root.joints;
            foreach (var e in root.clips)
            {
                var c = new Clip { n = e.data.n, loop = e.data.loop, rot = new Quaternion[e.data.n * jointNames.Length], loc = new Vector3[e.data.n * 2] };
                for (int i = 0; i < c.rot.Length; i++) { var r = e.data.rot; int k = i * 4; c.rot[i] = new Quaternion(r[k], r[k + 1], r[k + 2], r[k + 3]); }
                for (int i = 0; i < c.loc.Length; i++) { var l = e.data.loc; int k = i * 3; c.loc[i] = new Vector3(l[k], l[k + 1], l[k + 2]); }
                clips[e.name] = c;
            }
        }

        // JsonUtility can't read dictionaries: turn {"clips":{"Jab":{...}}} into a list of {name,data}.
        [System.Serializable] sealed class Entry { public string name; public ClipJson data; }
        [System.Serializable] sealed class Wrapper { public float fps; public string[] joints; public List<Entry> clips; }
        static string Fix(string json)
        {
            var o = (Dictionary<string, object>)MiniJson.Parse(json);
            var sb = new System.Text.StringBuilder("{\"fps\":" + System.Convert.ToString(o["fps"], System.Globalization.CultureInfo.InvariantCulture) + ",\"joints\":[");
            var js = (List<object>)o["joints"]; for (int i = 0; i < js.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(js[i]).Append('"');
            sb.Append("],\"clips\":[");
            bool first = true;
            foreach (var kv in (Dictionary<string, object>)o["clips"])
            {
                var c = (Dictionary<string, object>)kv.Value;
                sb.Append(first ? "" : ",").Append("{\"name\":\"").Append(kv.Key).Append("\",\"data\":{\"n\":").Append(c["n"]).Append(",\"loop\":").Append((bool)c["loop"] ? "true" : "false")
                  .Append(",\"rot\":").Append(Arr((List<object>)c["rot"])).Append(",\"loc\":").Append(Arr((List<object>)c["loc"])).Append("}}");
                first = false;
            }
            return sb.Append("]}").ToString();
        }
        static string Arr(List<object> l)
        {
            var sb = new System.Text.StringBuilder("[");
            for (int i = 0; i < l.Count; i++) sb.Append(i > 0 ? "," : "").Append(System.Convert.ToString(l[i], System.Globalization.CultureInfo.InvariantCulture));
            return sb.Append("]").ToString();
        }

        public BoxerRig(string modelName, string name, Color skin, Color trunks, Color gloves, Color hair)
        {
            Load();
            var prefab = Resources.Load<GameObject>("Boxers/" + modelName);
            Go = Object.Instantiate(prefab); Go.name = name;
            foreach (var a in Go.GetComponentsInChildren<Animator>()) Object.Destroy(a);
            Holder = new GameObject(name); Go.transform.SetParent(Holder.transform, false);
            foreach (var tr in Go.GetComponentsInChildren<Transform>()) joints[tr.name] = tr;
            if (!joints.ContainsKey("Root")) joints["Root"] = Go.transform;   // importer merged the single top node into the model root
            Go.transform.localScale = Vector3.one;
            rest = new Quaternion[jointNames.Length];
            for (int i = 0; i < jointNames.Length; i++) rest[i] = joints[jointNames[i]].localRotation;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            foreach (var r in Go.GetComponentsInChildren<Renderer>())
            {
                var src = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                Color c = src.Contains("Skin") ? skin : src.Contains("Trunks") ? trunks : src.Contains("Gloves") ? gloves : src.Contains("Dark") ? hair : Color.white;
                var m = new Material(sh); m.color = c; if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", src.Contains("Gloves") ? 0.6f : 0.25f);
                r.sharedMaterial = m; rends.Add(r);
            }
            snapRot = new Quaternion[jointNames.Length]; snapLoc = new Vector3[2];
            Play("Guard", 1f, 0f);
        }

        public Transform Joint(string n) => joints.TryGetValue(n, out var t) ? t : null;

        public void SetFirstPerson(bool fp)
        {
            foreach (var r in rends)
            {
                string n = r.name; bool arm = n.StartsWith("Glove") || n.StartsWith("Cuff") || n.StartsWith("Fore") || n.StartsWith("Bicep");
                r.enabled = !fp || arm;
                if (n.StartsWith("GloveMesh")) r.transform.localScale = Vector3.one * (fp ? 0.75f : 1f);
            }
        }

        public void Tint(Color c, float amt)
        {
            foreach (var r in rends) { var m = r.sharedMaterial; if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * amt); } }
        }

        /// seconds = how long the whole clip should take to play.
        public void Play(string name, float seconds, float fadeSecs = 0.08f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            for (int i = 0; i < jointNames.Length; i++) { var j = Joint(jointNames[i]); if (j != null) snapRot[i] = j.localRotation; }
            snapLoc[0] = Joint("Root").localPosition; snapLoc[1] = Joint("Hips").localPosition;
            cur = c; curName = name; t = 0; dur = Mathf.Max(0.05f, seconds); fade = fadeSecs; fadeT = 0f;
        }

        public void Update(float dt)
        {
            if (cur == null) return;
            t += dt; fadeT += dt;
            float ft = cur.loop ? (t % dur) : Mathf.Min(t, dur);
            float fi = ft / dur * (cur.n - 1); int f0 = Mathf.Min((int)fi, cur.n - 1), f1 = Mathf.Min(f0 + 1, cur.n - 1); float u = fi - f0;
            float w = fade <= 0f ? 1f : Mathf.Clamp01(fadeT / fade);
            for (int i = 0; i < jointNames.Length; i++)
            {
                var j = Joint(jointNames[i]); if (j == null) continue;
                var q = Quaternion.Slerp(cur.rot[f0 * jointNames.Length + i], cur.rot[f1 * jointNames.Length + i], u);
                q = rest[i] * q; j.localRotation = w >= 1f ? q : Quaternion.Slerp(snapRot[i], q, w);
            }
            for (int k = 0; k < 2; k++)
            {
                var j = Joint(k == 0 ? "Root" : "Hips"); var p = Vector3.Lerp(cur.loc[f0 * 2 + k], cur.loc[f1 * 2 + k], u); if (k == 0) p = rest[0] * p;
                j.localPosition = w >= 1f ? p : Vector3.Lerp(snapLoc[k], p, w);
            }
        }
    }

    /// Tiny JSON reader (JsonUtility cannot parse dictionaries).
    static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i); char c = s[i];
            if (c == '{') { i++; var d = new Dictionary<string, object>(); Ws(s, ref i); if (s[i] == '}') { i++; return d; } while (true) { Ws(s, ref i); var k = (string)Val(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i++] == '}') return d; } }
            if (c == '[') { i++; var l = new List<object>(); Ws(s, ref i); if (s[i] == ']') { i++; return l; } while (true) { l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; } }
            if (c == '"') { int st = ++i; while (s[i] != '"') i++; return s.Substring(st, i++ - st); }
            if (s.Substring(i, 4) == "true") { i += 4; return true; }
            if (s.Substring(i, 5) == "false") { i += 5; return false; }
            int b = i; while (i < s.Length && "+-.0123456789eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(b, i - b), System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
