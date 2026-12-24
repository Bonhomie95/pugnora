using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    public enum Icon { Shield, Left, Right, Down, Glove, Pause, Eye, Burst, Clinch }

    /// The theme for IMGUI: gradient glass and gold, soft shadows, slanted bars. Laid out on a 720-high canvas inside the safe area.
    /// Shapes are drawn once at device resolution and cached.
    public static class Ui
    {
        public static readonly Color Gold = new Color(1f, 0.77f, 0.24f), Red = new Color(1f, 0.27f, 0.25f), Green = new Color(0.2f, 0.85f, 0.55f), Blue = new Color(0.25f, 0.6f, 1f),
            Panel = new Color(0.07f, 0.09f, 0.15f, 0.93f), Back = new Color(0.025f, 0.032f, 0.062f, 0.95f), Dim = new Color(0.66f, 0.71f, 0.82f), Ink = new Color(0.1f, 0.06f, 0.01f);
        public static float Scale = 1f, W = 1280f;

        enum Look { Button, Primary, Selected, Disabled, Panel, Tint, Danger }
        static readonly Dictionary<long, Texture2D> shapes = new Dictionary<long, Texture2D>();
        static readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>(), solids = new Dictionary<int, Texture2D>();
        static Font head, body; static GUIStyle label, field, blank; static Texture2D vignette, fade, glow, shine;

        // The project is linear for the 3D lighting, and the menu shader takes a tint as a linear value, so tinted shapes came out
        // much paler than written (mint health bars, a navy instead of near-black backdrop). Tints are converted on the way in;
        // flat fills use a texel of the colour instead, because an 8-bit linear tint turns near-black into green-black.
        static bool Linear => QualitySettings.activeColorSpace == ColorSpace.Linear;
        static Color Tint(Color c) { c.a *= GUI.color.a; return Linear ? c.linear : c; }

        // On iOS (seen in the Simulator) that shader also gamma-encodes textures by hand although the screen encodes too, so buttons
        // and portraits wash out. Not guessed from the platform: the first menu frame paints a mid-grey square and reads it back,
        // and only if it comes out pale are menu textures stored pre-darkened to cancel the second encode (half floats, exact).
        static bool looked, pale;
        /// True once the first frame has shown how this device paints the menus: pictures made before that may come out pale.
        public static bool Looked => looked;

        static void Probe()
        {
            looked = true;
            var grey = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            grey.SetPixel(0, 0, new Color32(128, 128, 128, 255)); grey.Apply();
            float x = Screen.width / 2, y = Screen.height / 2;   // the middle reads the same whichever way up the screen is stored
            GUI.DrawTexture(new Rect(x - 4, y - 4, 8, 8), grey);
            var seen = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            seen.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            float shade = seen.GetPixel(0, 0).r;
            pale = shade > 0.65f;   // painted 0.50; encoded twice it reads 0.74
            Debug.Log("[Ui] a painted 0.50 grey shows as " + shade.ToString("0.00"));
            Object.Destroy(grey); Object.Destroy(seen);
            if (pale) Portraits.Forget();   // any shot taken before this frame was stored unchanged
        }

        /// A texture for the menus that shows the given colours. Call Apply on it.
        public static Texture2D Picture(int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, pale ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, pale) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            if (!pale) { t.SetPixels32(px); return t; }
            var darker = new float[256];   // the inverse of the shader's own encode (no linear toe), applied to the linear value
            for (int i = 0; i < 256; i++) darker[i] = Mathf.Pow((Mathf.GammaToLinearSpace(i / 255f) + 0.055f) / 1.055f, 2.4f);
            var c = new Color[px.Length];
            for (int i = 0; i < px.Length; i++) c[i] = new Color(darker[px[i].r], darker[px[i].g], darker[px[i].b], px[i].a / 255f);
            t.SetPixels(c); return t;
        }

        static void Init()
        {
            if (label != null && vignette != null) return;
            head = Resources.Load<Font>("Fonts/Head"); body = Resources.Load<Font>("Fonts/Body");
            label = new GUIStyle { wordWrap = true, richText = true, padding = new RectOffset(2, 2, 0, 0) };
            field = new GUIStyle { font = head, fontSize = 28, alignment = TextAnchor.MiddleCenter }; field.normal.textColor = field.focused.textColor = Color.white;
            blank = new GUIStyle();
            vignette = Make(64, 64, (x, y) => { float dx = x / 63f - 0.5f, dy = y / 63f - 0.42f; return new Color(0, 0, 0, Mathf.Clamp01((dx * dx + dy * dy) * 1.9f - 0.08f)); });
            fade = Make(1, 32, (x, y) => new Color(1, 1, 1, y / 31f));   // white, clear at the bottom to solid at the top
            shine = Make(96,64,(x,y) => new Color(1,1,1,Mathf.Max(0,1-Mathf.Abs(x-30-y*.55f)/30)));
            glow = Make(128, 128, (x, y) => { float dx = x / 63.5f - 1f, dy = y / 63.5f - 1f; return new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 1.4f)); });
        }

        static Texture2D Make(int w, int h, System.Func<int, int, Color> at)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = at(x, y);
            var t = Picture(w, h, px); t.Apply(); return t;
        }

        /// Call at the top of OnGUI. Lays out inside the safe area (notches, rounded corners).
        public static void Begin()
        {
            Init();
            if (!looked && Event.current.type == EventType.Repaint) Probe();   // before anything of this frame is drawn
            var a = Screen.safeArea; Scale = a.height / 720f; W = a.width / Scale;
            GUI.matrix = Matrix4x4.TRS(new Vector3(a.x, Screen.height - a.yMax, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        }

        // ---- shapes ----
        static void Style(Look look, out Color top, out Color bottom, out Color edge, out float edgeW, out Color shadow, out float spread)
        {
            edgeW = 1.5f; spread = 10f; shadow = new Color(0, 0, 0, 0.42f);
            switch (look)
            {
                case Look.Primary: top = new Color(1f, 0.86f, 0.38f); bottom = new Color(1f, 0.57f, 0.1f); edge = new Color(1f, 0.95f, 0.7f, 0.9f); shadow = new Color(1f, 0.6f, 0.1f, 0.38f); spread = 14f; break;
                case Look.Selected: top = new Color(0.27f, 0.22f, 0.1f); bottom = new Color(0.15f, 0.12f, 0.06f); edge = Gold; edgeW = 2.5f; shadow = new Color(1f, 0.72f, 0.2f, 0.28f); spread = 12f; break;
                case Look.Disabled: top = new Color(0.1f, 0.12f, 0.17f, 0.85f); bottom = new Color(0.08f, 0.09f, 0.13f, 0.85f); edge = new Color(1, 1, 1, 0.05f); spread = 0f; break;
                case Look.Panel: top = new Color(0.09f, 0.115f, 0.19f, 0.94f); bottom = new Color(0.045f, 0.058f, 0.105f, 0.94f); edge = new Color(0.65f, 0.75f, 1f, 0.14f); spread = 16f; break;
                case Look.Tint: top = Color.white; bottom = new Color(0.8f, 0.8f, 0.8f); edge = new Color(1, 1, 1, 0.3f); spread = 0f; break;
                case Look.Danger: top = new Color(1f, 0.38f, 0.33f); bottom = new Color(0.76f, 0.1f, 0.16f); edge = new Color(1f, 0.75f, 0.7f, 0.7f); shadow = new Color(1f, 0.2f, 0.2f, 0.35f); spread = 12f; break;
                default: top = new Color(0.17f, 0.215f, 0.33f, 0.96f); bottom = new Color(0.085f, 0.11f, 0.185f, 0.96f); edge = new Color(0.7f, 0.8f, 1f, 0.2f); break;
            }
        }

        static void Shape(Rect r, Look look, float radius = 16f, float alpha = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            int w = Mathf.Max(4, Mathf.RoundToInt(r.width * Scale)), h = Mathf.Max(4, Mathf.RoundToInt(r.height * Scale));
            long key = ((long)w << 32) ^ ((long)h << 12) ^ ((long)look << 8) ^ (long)Mathf.RoundToInt(radius);
            Style(look, out var top, out var bottom, out var edge, out var edgeW, out var shadow, out var spread);
            int pad = Mathf.CeilToInt(spread * Scale);
            if (!shapes.TryGetValue(key, out var tex))
            {
                float rad = Mathf.Min(radius * Scale, Mathf.Min(w, h) * 0.5f), ew = edgeW * Scale, soft = Mathf.Max(1f, spread * Scale);
                float hx = w * 0.5f, hy = h * 0.5f;
                tex = Make(w + pad * 2, h + pad * 2, (x, y) =>
                {
                    float px = x + 0.5f - pad - hx, py = y + 0.5f - pad - hy;
                    float qx = Mathf.Abs(px) - (hx - rad), qy = Mathf.Abs(py) - (hy - rad);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - rad;
                    float inside = Mathf.Clamp01(0.5f - d);
                    float t = Mathf.Clamp01(py / h + 0.5f);   // 0 bottom, 1 top
                    var c = Color.Lerp(bottom, top, t);
                    if (py > 0) c = Color.Lerp(c, Color.white, Mathf.Clamp01((py / hy) - 0.72f) * 0.18f);   // a sheen along the top
                    c = Color.Lerp(c, new Color(edge.r, edge.g, edge.b, 1), Mathf.Clamp01(d + ew + 0.5f) * edge.a);
                    float sd = Mathf.Max(0, d), sa = spread > 0 ? shadow.a * Mathf.Exp(-sd * sd * 3.5f / (soft * soft)) : 0;
                    var s = new Color(shadow.r, shadow.g, shadow.b, sa);
                    return inside >= 1 ? c : Color.Lerp(s, c, inside);
                });
                tex.Apply(false,true);
                shapes[key] = tex;
            }
            var old = GUI.color; GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            float p = pad / Scale; GUI.DrawTexture(new Rect(r.x - p, r.y - p, r.width + p * 2, r.height + p * 2), tex);
            GUI.color = old;
        }

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color32 p = c; p.a = 255; int key = p.r << 16 | p.g << 8 | p.b;
            if (!solids.TryGetValue(key, out var t)) { t = Picture(1, 1, new[] { p }); t.Apply(); solids[key] = t; }
            var o = GUI.color; GUI.color = new Color(1, 1, 1, c.a * o.a); GUI.DrawTexture(r, t); GUI.color = o;
        }
        /// Cover the whole screen, including outside the safe area, with darkened corners.
        public static void Backdrop(Color c)
        {
            var r = new Rect(-200, -100, W + 400, 920);
            // Linear blending lets more of the scene through a dark veil and makes a coloured one glare; these alphas keep the written look.
            Fill(r, new Color(c.r, c.g, c.b, !Linear ? c.a : c.maxColorComponent < 0.2f ? 1f - Mathf.Pow(1f - c.a, 1.6f) : Mathf.Pow(c.a, 1.6f)));
            var o = GUI.color; GUI.color = new Color(1, 1, 1, c.a * 0.75f); GUI.DrawTexture(r, vignette); GUI.color = o;
        }
        /// A gradient from clear at the bottom edge to the colour at the top (flip: the other way).
        public static void Fade(Rect r, Color c, bool flip = false)
        {
            var o = GUI.color; GUI.color = Tint(c);
            GUI.DrawTextureWithTexCoords(r, fade, flip ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1)); GUI.color = o;
        }

        /// A soft round light, stretched to the rect.
        public static void Glow(Rect r, Color c)
        {
            if (Linear) c.a = Mathf.Pow(c.a, 2.2f);   // a light over dark: linear blending would make it far brighter than written
            var o = GUI.color; GUI.color = Tint(c); GUI.DrawTexture(r, glow); GUI.color = o;
        }

        /// A tinted rounded block (colour swatches, team colours, rows).
        public static void Card(Rect r, Color c)
        {
            if (c == Panel) { Shape(r, Look.Panel); return; }
            var o = GUI.color; GUI.color = Tint(c); Shape(r, Look.Tint, 14f); GUI.color = o;
        }
        public static void Card(Rect r) => Shape(r, Look.Panel);
        public static void Highlight(Rect r) => Shape(r, Look.Selected);

        public static void Text(Rect r, string s, int size = 18, Color? c = null, TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false, bool shadow = false)
        {
            label.font = bold ? head : body; label.fontSize = size; label.alignment = anchor;
            if (shadow) { label.normal.textColor = new Color(0, 0, 0, 0.6f); GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), s, label); }
            label.normal.textColor = c ?? Color.white;
            GUI.Label(r, s, label);
        }

        public static bool Pressed(Rect r) => Input.GetMouseButton(0) && r.Contains(Event.current.mousePosition);

        public static bool Button(Rect r, string s, int size = 20, bool accent = false, bool enabled = true) =>
            Button(r, s, size, !enabled ? Look.Disabled : accent ? Look.Primary : Look.Button, enabled);
        public static bool DangerButton(Rect r, string s, int size = 20) => Button(r, s, size, Look.Danger, true);

        static bool Button(Rect r, string s, int size, Look look, bool enabled)
        {
            var draw = enabled && Pressed(r) ? new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4) : r;   // press in
            Shape(draw, look);
            if (look == Look.Primary && !InterfaceMotion.Reduced && Event.current.type == EventType.Repaint)
            {
                float pass = Mathf.Repeat(InterfaceMotion.Age + r.y * .0006f, 4.6f);
                if (pass < 1.3f)
                {
                    float u = pass / 1.3f;
                    var old = GUI.color;
                    GUI.color = new Color(1,1,1,old.a * .21f * Mathf.Sin(u * Mathf.PI));
                    GUI.DrawTexture(new Rect(draw.x + (draw.width - draw.height)*u,draw.y+3,draw.height,draw.height-6),shine);
                    GUI.color = old;
                }
            }
            Text(new Rect(draw.x + 8, draw.y, draw.width - 16, draw.height), s, size,
                look == Look.Primary ? Ink : look == Look.Disabled ? new Color(0.45f, 0.49f, 0.6f) : look == Look.Selected ? Gold : Color.white, bold: true);
            if (!enabled) return false;
            bool hit = GUI.Button(r, GUIContent.none, blank);
            if (hit) { InterfaceMotion.Touch(Event.current.mousePosition); Sfx.Play("tick", 0.5f); }
            return hit;
        }

        public static string Field(Rect r, string s, int max) { Shape(r, Look.Button); return GUI.TextField(r, s, max, field); }

        public static void Bar(Rect r, float v, Color c)
        {
            Fill(r, new Color(0, 0, 0, 0.55f)); var f = new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4);
            Fill(f, c); Fade(new Rect(f.x, f.y, f.width, f.height * 0.55f), new Color(1, 1, 1, 0.35f));
        }

        /// A slanted fighting-game bar. ghost is the health just lost, draining behind; right anchors the fill at the right edge.
        public static void SlantBar(Rect r, float v, float ghost, Color top, Color bottom, bool right, int segments = 0)
        {
            var saved = GUI.matrix;
            var centre = new Vector3(r.center.x, r.center.y, 0);
            var shear = Matrix4x4.identity; shear.m01 = right ? 0.55f : -0.55f;
            GUI.matrix = saved * Matrix4x4.Translate(centre) * shear * Matrix4x4.Translate(-centre);
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0.75f, 0.82f, 1f, 0.3f));
            Fill(r, new Color(0.03f, 0.04f, 0.08f, 0.92f));
            float gw = r.width * Mathf.Clamp01(ghost), fw = r.width * Mathf.Clamp01(v);
            if (gw > fw) Fill(new Rect(right ? r.xMax - gw : r.x, r.y, gw, r.height), new Color(1f, 0.93f, 0.8f, 0.85f));
            var f = new Rect(right ? r.xMax - fw : r.x, r.y, fw, r.height);
            Fill(f, bottom); Fade(f, top);
            Fill(new Rect(f.x, f.y, f.width, Mathf.Max(1.5f, r.height * 0.12f)), new Color(1, 1, 1, 0.45f));
            for (int i = 1; i < segments; i++) Fill(new Rect(r.x + r.width * i / segments - 1, r.y, 2, r.height), new Color(0, 0, 0, 0.45f));
            GUI.matrix = saved;
        }

        public static float Slider(Rect r, float v)
        {
            var track = new Rect(r.x, r.center.y - 5, r.width, 10);
            Card(track, new Color(0.17f, 0.2f, 0.3f));
            Card(new Rect(track.x, track.y, Mathf.Max(10, track.width * v), track.height), Gold);
            Disc(new Vector2(r.x + 14 + (r.width - 28) * v, r.center.y), 14, Color.white);
            var e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && new Rect(r.x, r.y - 12, r.width, r.height + 24).Contains(e.mousePosition))
            { v = Mathf.Clamp01((e.mousePosition.x - r.x - 14) / (r.width - 28)); e.Use(); }
            return v;
        }

        /// Row of mutually exclusive choices; returns the selected index.
        public static int Choice(Rect r, int selected, params string[] options)
        {
            int before = selected;
            float w = (r.width - 10 * (options.Length - 1)) / options.Length;
            for (int i = 0; i < options.Length; i++)
                if (Button(new Rect(r.x + i * (w + 10), r.y, w, r.height), options[i], w < 100 ? 15 : 18, i == selected ? Look.Selected : Look.Button, true)) selected = i;   // small buttons, small text
            if (selected != before) InterfaceMotion.Pick(r,before,selected);
            InterfaceMotion.Underline(r,selected,w);
            return selected;
        }

        // ---- circles and icons ----
        static Texture2D Circle(float thickness)
        {
            int key = 100 + Mathf.RoundToInt(thickness * 100);
            if (icons.TryGetValue(key, out var t)) return t;
            const int n = 256; float outer = n * 0.5f - 1, inner = thickness >= 1 ? -10 : outer * (1 - thickness);
            t = Make(n, n, (x, y) => { float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude; return new Color(1, 1, 1, Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner)); });
            t.filterMode = FilterMode.Bilinear; icons[key] = t; return t;
        }
        public static void Disc(Vector2 centre, float radius, Color c) => Ring(centre, radius, 1f, c);
        public static void Ring(Vector2 centre, float radius, float thickness, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var o = GUI.color; GUI.color = Tint(c); GUI.DrawTexture(new Rect(centre.x - radius, centre.y - radius, radius * 2, radius * 2), Circle(thickness)); GUI.color = o;
        }

        static readonly Dictionary<Icon, Vector2[][]> Outlines = new Dictionary<Icon, Vector2[][]>
        {
            { Icon.Shield, new[] { P(.5f,.04f, .9f,.18f, .86f,.6f, .68f,.82f, .5f,.96f, .32f,.82f, .14f,.6f, .1f,.18f) } },
            { Icon.Left, new[] { P(.62f,.08f, .76f,.22f, .48f,.5f, .76f,.78f, .62f,.92f, .2f,.5f) } },
            { Icon.Right, new[] { P(.38f,.08f, .8f,.5f, .38f,.92f, .24f,.78f, .52f,.5f, .24f,.22f) } },
            { Icon.Down, new[] { P(.08f,.38f, .22f,.24f, .5f,.52f, .78f,.24f, .92f,.38f, .5f,.8f) } },
            { Icon.Glove, new[] { P(.3f,.08f, .62f,.06f, .82f,.18f, .88f,.42f, .78f,.66f, .32f,.68f, .26f,.56f, .12f,.5f, .12f,.34f, .24f,.3f, .22f,.2f), P(.33f,.74f, .76f,.74f, .76f,.94f, .33f,.94f) } },
            { Icon.Pause, new[] { P(.22f,.12f, .42f,.12f, .42f,.88f, .22f,.88f), P(.58f,.12f, .78f,.12f, .78f,.88f, .58f,.88f) } },
            { Icon.Eye, new[] { P(.04f,.5f, .26f,.28f, .5f,.2f, .74f,.28f, .96f,.5f, .74f,.72f, .5f,.8f, .26f,.72f), P(.5f,.36f, .64f,.5f, .5f,.64f, .36f,.5f) } },
            { Icon.Clinch, new[] { P(.06f,.2f, .7f,.2f, .86f,.36f, .86f,.55f, .72f,.55f, .72f,.42f, .64f,.34f, .06f,.34f), P(.94f,.8f, .3f,.8f, .14f,.64f, .14f,.45f, .28f,.45f, .28f,.58f, .36f,.66f, .94f,.66f) } },
            { Icon.Burst, new[] { P(.5f,0, .6f,.3f, .9f,.14f, .74f,.42f, 1,.55f, .7f,.62f, .8f,.95f, .55f,.74f, .36f,1, .34f,.7f, .04f,.76f, .24f,.52f, 0,.3f, .34f,.34f, .24f,.04f) } },
        };
        static Vector2[] P(params float[] v) { var r = new Vector2[v.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return r; }

        /// Even-odd fill of the outlines, smoothed by 4x supersampling.
        public static void Draw(Rect r, Icon icon, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!icons.TryGetValue((int)icon, out var t))
            {
                const int n = 128; var shapesOf = Outlines[icon];
                bool In(float x, float y)
                {
                    bool inside = false;
                    foreach (var poly in shapesOf)
                        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                            if ((poly[i].y > y) != (poly[j].y > y) && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
                    return inside;
                }
                t = Make(n, n, (x, y) =>
                {
                    int hits = 0; for (int sx = 0; sx < 4; sx++) for (int sy = 0; sy < 4; sy++) if (In((x + (sx + 0.5f) / 4f) / n, 1f - (y + (sy + 0.5f) / 4f) / n)) hits++;
                    return new Color(1, 1, 1, hits / 16f);
                });
                icons[(int)icon] = t;
            }
            var o = GUI.color; GUI.color = Tint(c); GUI.DrawTexture(r, t); GUI.color = o;
        }
    }
}
