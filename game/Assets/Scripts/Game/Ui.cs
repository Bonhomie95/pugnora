using UnityEngine;

namespace Pugnora.Game
{
    /// Tiny theme for IMGUI: rounded textures, one accent colour, safe-area scaling to a 720-high canvas.
    public static class Ui
    {
        public static readonly Color Gold = new Color(0.98f, 0.73f, 0.2f), Red = new Color(0.86f, 0.18f, 0.16f), Green = new Color(0.22f, 0.75f, 0.42f),
            Panel = new Color(0.09f, 0.1f, 0.15f, 0.96f), Back = new Color(0.03f, 0.035f, 0.06f, 0.94f), Dim = new Color(0.62f, 0.65f, 0.72f);
        static Texture2D up, down, gold, off, panel, track, knob;
        static GUIStyle label, button, primary, field, box;
        public static float Scale = 1f, W = 1280f;

        static Texture2D Round(Color fill, int r = 12)
        {
            int n = r * 2 + 4; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0, r - x - 0.5f, x + 0.5f - (n - r)), dy = Mathf.Max(0, r - y - 0.5f, y + 0.5f - (n - r));
                    var c = fill; c.a *= Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f); t.SetPixel(x, y, c);
                }
            t.Apply(); return t;
        }

        static void Init()
        {
            if (label != null && up != null) return;
            up = Round(new Color(0.17f, 0.19f, 0.27f)); down = Round(new Color(0.27f, 0.3f, 0.42f)); gold = Round(Gold); off = Round(new Color(0.11f, 0.12f, 0.16f));
            panel = Round(Color.white); track = Round(new Color(0.2f, 0.22f, 0.3f), 5); knob = Round(Gold, 10);
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, padding = new RectOffset(2, 2, 0, 0) };
            button = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, border = new RectOffset(13, 13, 13, 13), padding = new RectOffset(8, 8, 2, 2), wordWrap = true };
            button.normal.background = up; button.normal.textColor = Color.white; button.active.background = down; button.active.textColor = Color.white;
            primary = new GUIStyle(button); primary.normal.background = gold; primary.normal.textColor = new Color(0.1f, 0.07f, 0.02f); primary.active.background = down;
            field = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            box = new GUIStyle { border = new RectOffset(13, 13, 13, 13) }; box.normal.background = panel;
        }

        /// Call at the top of OnGUI. Lays out inside the safe area (notches, rounded corners).
        public static void Begin()
        {
            Init();
            var a = Screen.safeArea; Scale = a.height / 720f; W = a.width / Scale;
            GUI.matrix = Matrix4x4.TRS(new Vector3(a.x, Screen.height - a.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        }

        public static void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }
        /// Cover the whole screen, including outside the safe area.
        public static void Backdrop(Color c) => Fill(new Rect(-200, -100, W + 400, 920), c);
        public static void Card(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.Label(r, GUIContent.none, box); GUI.color = o; }
        public static void Card(Rect r) => Card(r, Panel);

        public static void Text(Rect r, string s, int size = 18, Color? c = null, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
        {
            label.fontSize = size; label.alignment = anchor; label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; label.normal.textColor = c ?? Color.white;
            GUI.Label(r, s, label);
        }

        public static bool Button(Rect r, string s, int size = 20, bool accent = false, bool enabled = true)
        {
            var st = accent && enabled ? primary : button; st.fontSize = size;
            if (!enabled)
            {
                var bg = button.normal.background; var tc = button.normal.textColor; button.normal.background = off; button.normal.textColor = new Color(0.45f, 0.47f, 0.54f);
                GUI.Label(r, s, button); button.normal.background = bg; button.normal.textColor = tc; return false;
            }
            bool hit = GUI.Button(r, s, st);
            if (hit) Sfx.Play("tick", 0.5f);
            return hit;
        }

        public static string Field(Rect r, string s, int max) => GUI.TextField(r, s, max, field);

        public static void Bar(Rect r, float v, Color c)
        {
            Fill(r, new Color(0, 0, 0, 0.65f)); Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4), c);
        }

        public static float Slider(Rect r, float v)
        {
            GUI.DrawTexture(new Rect(r.x, r.center.y - 4, r.width, 8), track); GUI.DrawTexture(new Rect(r.x + (r.width - 20) * v, r.center.y - 10, 20, 20), knob);
            var e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && new Rect(r.x, r.y - 8, r.width, r.height + 16).Contains(e.mousePosition))
            { v = Mathf.Clamp01((e.mousePosition.x - r.x - 10) / (r.width - 20)); e.Use(); }
            return v;
        }

        /// Row of mutually exclusive choices; returns the selected index.
        public static int Choice(Rect r, int selected, params string[] options)
        {
            float w = (r.width - 8 * (options.Length - 1)) / options.Length;
            for (int i = 0; i < options.Length; i++)
                if (Button(new Rect(r.x + i * (w + 8), r.y, w, r.height), options[i], 18, i == selected)) selected = i;
            return selected;
        }
    }
}
