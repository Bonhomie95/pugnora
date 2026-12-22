using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    /// What a face shows after the punches: flushed and bruised round the eyes, cuts that bleed, then the nose and lip.
    /// Painted into a small texture laid over the face's corner of the skin (MakeHuman's layout, the same on all six bodies),
    /// where u runs down from the forehead to the chin and v towards the fighter's own left.
    /// Red = bruise (the skin shader swells it too), green = blood, blue = angry red.
    public sealed class Marks
    {
        const int Size = 256;
        const float U0 = 0.76f, V0 = 0.36f, Span = 0.25f, Mid = 0.4835f;   // the patch of the skin texture covered, and the line of the nose
        const int Bruise = 0, Blood = 1, Red = 2;

        readonly Color32[] px = new Color32[Size * Size];
        readonly Texture2D texture;
        string shown = "";

        public Marks()
        {
            texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(px); texture.Apply();
        }

        public void Dispose() => Object.Destroy(texture);

        /// Give a skin material these marks.
        public void Wear(Material skin)
        {
            skin.SetTexture("_Marks", texture);
            skin.SetTextureScale("_Marks", Vector2.one / Span);
            skin.SetTextureOffset("_Marks", new Vector2(-U0, -V0) / Span);
        }

        /// Repaints only when what there is to see has changed.
        public void Show(float eyeL, float eyeR, IReadOnlyList<bool> cutLeft)
        {
            float Level(float hurt, float from, float full) => Mathf.Round(Mathf.Clamp01((hurt - from) / full) * 8f) / 8f;
            float bl = Level(eyeL, 8f, 55f), br = Level(eyeR, 8f, 55f), fl = Level(eyeL, 0f, 28f), fr = Level(eyeR, 0f, 28f);
            float nose = Level(eyeL + eyeR, 70f, 60f), lip = Level(eyeL + eyeR, 110f, 60f);
            string now = bl + " " + br + " " + fl + " " + fr + " " + nose + " " + lip;
            foreach (var left in cutLeft) now += left ? "L" : "R";
            if (now == shown) return;
            shown = now;

            System.Array.Clear(px, 0, px.Length);
            Eye(true, bl, fl); Eye(false, br, fr);
            int onLeft = 0, onRight = 0;
            foreach (var left in cutLeft) Cut(left, left ? onLeft++ : onRight++);
            if (nose > 0f) Streak(Blood, 0.0030f, 0.0016f, 0.65f + 0.35f * nose, P(0.880f, 0.008f), P(0.893f, 0.011f), P(0.905f, 0.0095f), P(0.916f, 0.013f));
            if (nose > 0.4f) Streak(Blood, 0.0022f, 0.0010f, 0.6f, P(0.881f, -0.009f), P(0.891f, -0.008f), P(0.901f, -0.011f));
            if (lip > 0f)
            {
                Blob(Blood, P(0.920f, 0.009f), 0.005f, 0.008f, 0.5f + 0.5f * lip, 0.6f);
                Streak(Blood, 0.0022f, 0.0012f, lip, P(0.922f, 0.010f), P(0.942f, 0.014f), P(0.962f, 0.012f));
            }
            texture.SetPixels32(px); texture.Apply();
        }

        static Vector2 P(float u, float aside) => new Vector2(u, Mid + aside);

        void Eye(bool left, float bruise, float flush)
        {
            float s = left ? 1f : -1f;
            if (flush > 0f)
            {
                Blob(Red, P(0.855f, s * 0.047f), 0.026f, 0.032f, flush, 0.5f);
                Blob(Red, P(0.822f, s * 0.044f), 0.014f, 0.024f, flush * 0.8f, 0.5f);
            }
            if (bruise <= 0f) return;
            Blob(Bruise, P(0.850f, s * 0.038f), 0.012f, 0.023f, bruise, 0.35f);         // under the eye
            Blob(Bruise, P(0.861f, s * 0.056f), 0.019f, 0.016f, bruise * 0.75f, 0.5f);  // cheekbone
            Blob(Bruise, P(0.826f, s * 0.055f), 0.010f, 0.016f, bruise * 0.45f, 0.25f);  // end of the brow
            Blob(Bruise, P(0.828f, s * 0.034f), 0.008f, 0.019f, bruise * 0.6f, 0.3f);   // the lid
        }

        /// One cut and what runs from it: over the brow first, then on the cheekbone, then high on the forehead.
        void Cut(bool left, int nth)
        {
            float s = left ? 1f : -1f;
            Vector2 A(float u, float aside) => P(u, s * aside);
            Vector2 a, b; Vector2[] run;
            if (nth == 0)
            {
                a = A(0.8185f, 0.034f); b = A(0.8225f, 0.060f);
                run = new[] { A(0.822f, 0.057f), A(0.833f, 0.063f), A(0.846f, 0.061f), A(0.860f, 0.066f), A(0.877f, 0.059f) };
            }
            else if (nth == 1)
            {
                a = A(0.859f, 0.042f); b = A(0.866f, 0.063f);
                run = new[] { A(0.865f, 0.056f), A(0.878f, 0.053f), A(0.892f, 0.047f) };
            }
            else
            {
                a = A(0.787f, 0.016f); b = A(0.795f, 0.042f);
                run = new[] { A(0.793f, 0.035f), A(0.804f, 0.039f), A(0.813f, 0.031f), A(0.824f, 0.027f) };
            }
            var mid = (a + b) / 2f;
            Blob(Red, mid, 0.009f, 0.019f, 0.9f, 0.5f);
            Blob(Bruise, mid, 0.007f, 0.016f, 0.25f, 0.3f);
            Blob(Blood, mid + new Vector2(0.004f, 0f), 0.007f, 0.012f, 0.4f, 1.4f);   // smeared by the gloves
            Streak(Blood, 0.0022f, 0.0022f, 1f, a, mid, b);
            Streak(Blood, 0.0034f, 0.0011f, 0.9f, run);
            Blob(Blood, run[run.Length - 1], 0.0035f, 0.0028f, 0.8f, 0.5f);   // the bead it ends in
        }

        /// A soft ragged patch: radii in texture units, along u and v.
        void Blob(int channel, Vector2 at, float ru, float rv, float strength, float ragged)
        {
            Box(at - new Vector2(ru, rv) * 1.6f, at + new Vector2(ru, rv) * 1.6f, out int x0, out int y0, out int x1, out int y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = Uv(x, y);
                    float du = (p.x - at.x) / ru, dv = (p.y - at.y) / rv;
                    float d = Mathf.Sqrt(du * du + dv * dv) + (Mathf.PerlinNoise(p.x * 230f, p.y * 230f) - 0.5f) * ragged;
                    Put(y * Size + x, channel, Mathf.Clamp01((1f - d) / 0.65f) * strength);
                }
        }

        /// A wet line through these points, thinning from one width to the other.
        void Streak(int channel, float w0, float w1, float strength, params Vector2[] path)
        {
            for (int k = 0; k + 1 < path.Length; k++)
            {
                Vector2 a = path[k], b = path[k + 1], ab = b - a;
                float reach = Mathf.Max(w0, w1) * 1.6f;
                Box(Vector2.Min(a, b) - Vector2.one * reach, Vector2.Max(a, b) + Vector2.one * reach, out int x0, out int y0, out int x1, out int y1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = Uv(x, y);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float w = Mathf.Lerp(w0, w1, (k + t) / (path.Length - 1)) * (0.5f + 1f * Mathf.PerlinNoise(p.x * 190f, p.y * 190f));
                        float thin = Mathf.Clamp01(0.45f + 1.3f * Mathf.PerlinNoise(p.x * 120f + 7f, p.y * 120f));   // it runs thick here, thin there
                        Put(y * Size + x, channel, Mathf.Clamp01((w - (p - a - ab * t).magnitude) / (w * 0.5f)) * strength * thin);
                    }
            }
        }

        static Vector2 Uv(int x, int y) => new Vector2(U0 + (x + 0.5f) / Size * Span, V0 + (y + 0.5f) / Size * Span);

        /// The pixels between two corners, keeping the patch's own rim clear so nothing smears outside it.
        static void Box(Vector2 lo, Vector2 hi, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Mathf.Clamp((int)((lo.x - U0) / Span * Size), 4, Size - 5); x1 = Mathf.Clamp((int)((hi.x - U0) / Span * Size) + 1, 4, Size - 5);
            y0 = Mathf.Clamp((int)((lo.y - V0) / Span * Size), 4, Size - 5); y1 = Mathf.Clamp((int)((hi.y - V0) / Span * Size) + 1, 4, Size - 5);
        }

        void Put(int i, int channel, float a)
        {
            var v = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
            if (channel == Bruise) px[i].r = System.Math.Max(px[i].r, v);
            else if (channel == Blood) px[i].g = System.Math.Max(px[i].g, v);
            else px[i].b = System.Math.Max(px[i].b, v);
        }
    }
}
