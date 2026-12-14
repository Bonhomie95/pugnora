using System.Collections.Generic;
using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public enum Scheme { Swipe, Buttons, Tactical }

    /// Turns touches/mouse/keyboard into engine actions. Screen coords are bottom-left origin.
    public sealed class PlayerInput
    {
        public Scheme Scheme = Scheme.Swipe;
        public bool AimBody;
        /// HEAD/BODY toggle, shared by every scheme (screen coords).
        public static Rect AimRect()
        {
            var a = Screen.safeArea; float s = Screen.height * 0.17f, m = Screen.height * 0.03f;
            return new Rect(a.xMax - m - s * 1.3f, Screen.height * 0.6f, s * 1.3f, s * 0.6f);
        }
        void Punch(FightEngine e, Intent i, float power) => e.Act(0, i, power, AimBody || Input.GetKey(KeyCode.LeftShift));
        struct Track { public Vector2 start, cur; public float t0; public bool left, fired; }
        readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
        bool guardHeld; int tacticalCombo;

        public static Rect[] ButtonRects(float w, float h)
        {   // 0 guard,1 slipL,2 slipR,3 stepIn,4 stepOut | 5 jab,6 cross,7 hookL,8 hookR,9 uppercut (bottom-left origin)
            float s = h * 0.17f, m = h * 0.03f; var r = new Rect[10];
            r[0] = new Rect(m, m, s * 1.3f, s); r[1] = new Rect(m, m * 2 + s, s * 0.62f, s * 0.8f); r[2] = new Rect(m + s * 0.68f, m * 2 + s, s * 0.62f, s * 0.8f);
            r[3] = new Rect(m + s * 1.4f, m, s * 0.9f, s * 0.9f); r[4] = new Rect(m + s * 1.4f, m * 2 + s, s * 0.9f, s * 0.8f);
            r[5] = new Rect(w - m - s * 2.4f, m, s, s); r[6] = new Rect(w - m - s * 1.3f, m, s, s);
            r[7] = new Rect(w - m - s * 2.4f, m * 2 + s, s, s); r[8] = new Rect(w - m - s * 1.3f, m * 2 + s, s, s);
            r[9] = new Rect(w - m - s * 1.85f, m * 3 + s * 2, s, s);
            var safe = Screen.safeArea;
            for (int i = 0; i < r.Length; i++) r[i].x += i < 5 ? safe.x : -(w - safe.xMax);
            return r;
        }

        public void Tick(FightEngine e, bool uiBlocksInput)
        {
            if (e.Phase == Phase.Counting && e.F[0].Down) { if (AnyTapDown()) e.Mash(0); return; }
            if (e.Phase != Phase.Fighting) { e.SetGuard(0, false); return; }
            KeyboardTick(e);
            if (uiBlocksInput) return;
            float W = Screen.width, H = Screen.height; bool g = guardHeld;
            var ptrs = new List<(int id, Vector2 pos, int ph)>();
            if (Input.touchCount > 0) foreach (var t in Input.touches) ptrs.Add((t.fingerId, t.position, t.phase == TouchPhase.Began ? 0 : (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) ? 2 : 1));
            else { Vector2 p = Input.mousePosition; if (Input.GetMouseButtonDown(0)) ptrs.Add((-1, p, 0)); else if (Input.GetMouseButtonUp(0)) ptrs.Add((-1, p, 2)); else if (Input.GetMouseButton(0)) ptrs.Add((-1, p, 1)); }

            bool leftHeld = false; var rects = ButtonRects(W, H);
            foreach (var (id, pos, ph) in ptrs)
            {
                if (ph == 0)
                {
                    if (pos.y > H * 0.82f) continue; // HUD strip
                    if (AimRect().Contains(pos)) { AimBody = !AimBody; continue; }
                    tracks[id] = new Track { start = pos, cur = pos, t0 = Time.time, left = pos.x < W * 0.5f };
                    if (Scheme == Scheme.Buttons) ButtonPress(e, rects, pos);
                    if (Scheme == Scheme.Tactical) { if (pos.x < W * 0.5f) e.Act(0, Random.value < 0.5f ? Intent.SlipLeft : Intent.SlipRight); else TacticalPunch(e); }
                }
                if (!tracks.TryGetValue(id, out var tr)) continue;
                tr.cur = pos;
                if (Scheme == Scheme.Swipe)
                {
                    var d = (pos - tr.start) / H; float age = Time.time - tr.t0;
                    if (tr.left)
                    {
                        if (!tr.fired && d.magnitude > 0.05f)
                        {
                            tr.fired = true;
                            if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) e.Act(0, d.x < 0 ? Intent.SlipLeft : Intent.SlipRight);
                            else e.Act(0, d.y > 0 ? Intent.StepIn : Intent.StepOut);
                        }
                        if (ph != 2 && !tr.fired) leftHeld = true;
                    }
                    else if (!tr.fired && (ph == 2 || age > 0.28f))
                    {
                        var a = SwipeClassifier.Classify(d.x, d.y);
                        if (a.Intent != Intent.None) { Punch(e, a.Intent, a.Power); tr.fired = true; }
                        else if (ph == 2 && age < 0.2f) { Punch(e, Intent.Jab, 0.6f); tr.fired = true; } // tap = quick jab
                    }
                }
                else if (Scheme == Scheme.Buttons && ph != 2 && rects[0].Contains(pos)) leftHeld = true;
                else if (Scheme == Scheme.Tactical) leftHeld = true;
                if (ph == 2) tracks.Remove(id); else tracks[id] = tr;
            }
            if (ptrs.Count == 0) tracks.Clear();
            if (Scheme == Scheme.Tactical) leftHeld = true;
            e.SetGuard(0, leftHeld || guardHeld);
        }

        void ButtonPress(FightEngine e, Rect[] r, Vector2 p)
        {
            if (r[1].Contains(p)) e.Act(0, Intent.SlipLeft); else if (r[2].Contains(p)) e.Act(0, Intent.SlipRight);
            else if (r[3].Contains(p)) e.Act(0, Intent.StepIn); else if (r[4].Contains(p)) e.Act(0, Intent.StepOut);
            else if (r[5].Contains(p)) Punch(e, Intent.Jab, 0.7f); else if (r[6].Contains(p)) Punch(e, Intent.Cross, 0.9f);
            else if (r[7].Contains(p)) Punch(e, Intent.HookLeft, 0.9f); else if (r[8].Contains(p)) Punch(e, Intent.HookRight, 0.9f);
            else if (r[9].Contains(p)) Punch(e, Intent.Uppercut, 0.9f);
        }

        void TacticalPunch(FightEngine e)
        {
            float d = e.Distance; Intent i;
            if (d > 0.55f) i = Intent.Jab; else if (d > 0.42f) i = Intent.Cross; else i = (tacticalCombo++ % 3) == 0 ? Intent.Uppercut : ((tacticalCombo % 2) == 0 ? Intent.HookLeft : Intent.HookRight);
            Punch(e, i, 0.9f);
        }

        static bool AnyTapDown() => Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);

        void KeyboardTick(FightEngine e)
        {
            try
            {
                guardHeld = Input.GetKey(KeyCode.Space);
                if (Input.GetKeyDown(KeyCode.J)) Punch(e, Intent.Jab, 0.8f);
                if (Input.GetKeyDown(KeyCode.K)) Punch(e, Intent.Cross, 1f);
                if (Input.GetKeyDown(KeyCode.H)) Punch(e, Intent.HookLeft, 1f);
                if (Input.GetKeyDown(KeyCode.L)) Punch(e, Intent.HookRight, 1f);
                if (Input.GetKeyDown(KeyCode.I)) Punch(e, Intent.Uppercut, 1f);
                if (Input.GetKeyDown(KeyCode.A)) e.Act(0, Intent.SlipLeft);
                if (Input.GetKeyDown(KeyCode.D)) e.Act(0, Intent.SlipRight);
                if (Input.GetKeyDown(KeyCode.W)) e.Act(0, Intent.StepIn);
                if (Input.GetKeyDown(KeyCode.S)) e.Act(0, Intent.StepOut);
                if (Input.GetKeyDown(KeyCode.C)) e.Act(0, Intent.Clinch);
            }
            catch (System.InvalidOperationException) { guardHeld = false; } // new Input System only: keyboard unavailable
        }
    }
}
