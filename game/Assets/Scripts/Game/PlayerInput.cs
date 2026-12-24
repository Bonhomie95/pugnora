using System.Collections.Generic;
using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public enum Scheme { Swipe, Buttons, Tactical }

    /// Turns touches/mouse/keyboard into engine actions. Screen coords are bottom-left origin.
    /// Left side: a move stick. Bottom right: guard, dodge, duck. Everywhere else on the right: punch where you touch.
    public sealed class PlayerInput
    {
        public Scheme Scheme = Scheme.Swipe;

        // fed by the presenter / HUD
        public Vector2 FoeHead, FoeChest;                       // where the opponent is on screen
        public Vector2 UpAxis = Vector2.up, RightAxis = Vector2.right;   // stick directions as (strafe, advance), from the camera
        public readonly List<Rect> HudRects = new List<Rect>(); // touches here belong to HUD buttons

        // read by the HUD and the presenter
        public bool StickActive; public Vector2 StickOrigin, StickValue;
        public bool GuardHeld;
        public Vector2 AimOffset;                               // -1..1 from the middle of the targeted zone
        public Vector2 TapAt; public float TapTime = -9f; public bool TapBody;
        public readonly float[] PadHit = new float[11];         // last press time per pad, for the flash

        enum Role { Stick, Guard, Pad, Strike }
        struct Track { public Role role; public Vector2 start; public float t0; public int pad; public bool fired; }
        readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
        readonly List<(int id, Vector2 pos, int ph)> ptrs = new List<(int, Vector2, int)>();
        readonly HashSet<int> seen = new HashSet<int>(); readonly List<int> gone = new List<int>();
        int combo;
        Intent queued; float queuedPower, queuedAt; bool queuedBody;   // a press that arrived while you were still recovering
        const float BufferSeconds = 0.4f;

        public static float StickRadius => Screen.height * 0.13f;
        public static Vector2 StickHome { get { var a = Screen.safeArea; float h = Screen.height; return new Vector2(a.x + h * 0.22f, a.y + h * 0.23f); } }

        /// 0 guard, 1 dodge left, 2 dodge right, 3 duck; then (Buttons scheme) 4 jab, 5 cross, 6 left hook, 7 right hook, 8 uppercut; 9 clinch, offered in close; 10 taunt, up the left side.
        public static Rect[] Pads()
        {
            var a = Screen.safeArea; float h = Screen.height, m = h * 0.035f, R = h * 0.11f, r = h * 0.078f, p = h * 0.072f;
            var slipR = new Vector2(a.xMax - m - r, a.y + m + r);
            var guard = new Vector2(slipR.x - r - m * 0.5f - R, a.y + m + R);
            var slipL = new Vector2(guard.x - R - m * 0.5f - r, a.y + m + r);
            var duck = new Vector2(guard.x, guard.y + R + m * 0.5f + r);
            float colA = a.xMax - m - p, colB = colA - p * 2f - m * 0.5f;
            return new[] { Circle(guard, R), Circle(slipL, r), Circle(slipR, r), Circle(duck, r),
                Circle(new Vector2(colA, a.y + h * 0.30f), p), Circle(new Vector2(colA, a.y + h * 0.465f), p),
                Circle(new Vector2(colB, a.y + h * 0.545f), p), Circle(new Vector2(colA, a.y + h * 0.63f), p), Circle(new Vector2(colB, a.y + h * 0.71f), p),
                Circle(new Vector2(slipL.x, duck.y), r), Circle(new Vector2(a.x + h * 0.115f, a.y + h * 0.6f), r * 0.82f) };
        }
        static bool Near(Rect pad, Vector2 pos) => (pos - pad.center).sqrMagnitude <= pad.width * pad.width * 0.3f;   // a slightly generous circle
        static Rect Circle(Vector2 c, float radius) => new Rect(c.x - radius, c.y - radius, radius * 2, radius * 2);

        public void Reset() { tracks.Clear(); StickActive = false; StickValue = Vector2.zero; GuardHeld = false; TapTime = -9f; queued = Intent.None; }

        public ClubLink Remote;
        bool Act(FightEngine e, Intent action, float power = 1, bool body = false)
        {
            if (Remote == null) return e.Act(0, action, power, body);
            bool evade = action == Intent.Duck || action == Intent.SlipLeft || action == Intent.SlipRight;
            bool step = action == Intent.StepIn || action == Intent.StepOut || action == Intent.StepLeft || action == Intent.StepRight;   // the host decides whether the feet are free
            if (step ? e.Phase != Phase.Fighting || e.Time < e.F[0].StepReadyAt : evade ? !e.CanDodge(0) : !e.CanAct(0)) return false;
            Remote.Control(action, power, body);
            return true;
        }

        public void Tick(FightEngine e, bool uiBlocksInput)
        {
            var me = e.F[0];
            if (e.Phase == Phase.Counting && me.Down) { if (AnyTapDown()) { if (Remote == null) e.Mash(0); else Remote.Control(mash:true); } Reset(); me.Advance = me.Strafe = 0; return; }
            if (e.Phase != Phase.Fighting) { e.SetGuard(0, false); Reset(); me.Advance = me.Strafe = 0; return; }
            bool keyGuard = false; Vector2 keys = Vector2.zero;
            KeyboardTick(e, ref keys, ref keyGuard);
            if (queued != Intent.None && (Time.unscaledTime - queuedAt > BufferSeconds || Act(e, queued, queuedPower, queuedBody))) queued = Intent.None;
            if (uiBlocksInput) return;

            ptrs.Clear();
            if (Input.touchCount > 0) foreach (var t in Input.touches) ptrs.Add((t.fingerId, t.position, t.phase == TouchPhase.Began ? 0 : (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) ? 2 : 1));
            else { Vector2 p = Input.mousePosition; if (Input.GetMouseButtonDown(0)) ptrs.Add((-1, p, 0)); else if (Input.GetMouseButtonUp(0)) ptrs.Add((-1, p, 2)); else if (Input.GetMouseButton(0)) ptrs.Add((-1, p, 1)); }

            float H = Screen.height; var pads = Pads(); bool guard = false; seen.Clear(); Vector2 stick = Vector2.zero; bool stickOn = false;
            foreach (var (id, pos, ph) in ptrs)
            {
                seen.Add(id);
                if (ph == 0) Began(e, id, pos, pads);
                if (!tracks.TryGetValue(id, out var tr)) continue;
                var d = (pos - tr.start) / H;
                switch (tr.role)
                {
                    case Role.Stick:
                        stickOn = true; var v = (pos - tr.start) / StickRadius; stick = v.magnitude > 1f ? v.normalized : v.magnitude < 0.18f ? Vector2.zero : v;
                        // a flick, thumb down and off again in a blink, is a quick step that way: in, out, or dancing round them
                        if (ph == 2 && Time.unscaledTime - tr.t0 < 0.24f && v.magnitude > 0.45f) { Step(e, v.normalized); stickOn = false; stick = Vector2.zero; }
                        break;
                    case Role.Guard: guard = ph != 2; break;
                    case Role.Pad:   // punch buttons fire on release; drag down first to go to the body
                        if (!tr.fired && (d.y < -0.05f || ph == 2)) { PadPunch(e, tr.pad, d.y < -0.05f); tr.fired = true; }
                        break;
                    case Role.Strike:
                        if (!tr.fired && d.magnitude > 0.06f) { Swipe(e, tr.start, d); tr.fired = true; }
                        else if (!tr.fired && ph == 2 && Time.unscaledTime - tr.t0 < 0.6f) { Tap(e, tr.start); tr.fired = true; }
                        break;
                }
                if (ph == 2) tracks.Remove(id); else tracks[id] = tr;
            }
            // a finger that vanished without an Ended event must not stay held
            gone.Clear(); foreach (var k in tracks.Keys) if (!seen.Contains(k)) gone.Add(k);
            foreach (var k in gone) tracks.Remove(k);

            StickActive = stickOn; StickValue = stickOn ? stick : keys;
            foreach (var t in tracks.Values) if (t.role == Role.Stick) StickOrigin = t.start;
            var move = Vector2.ClampMagnitude(RightAxis * StickValue.x + UpAxis * StickValue.y, 1f);
            me.Strafe = move.x; me.Advance = move.y;
            GuardHeld = guard || keyGuard;
            bool auto = Scheme == Scheme.Tactical && !e.TryGetIncoming(1, out _) && !me.TauntLive;   // Tactical keeps the hands up between punches, but lets you show off
            e.SetGuard(0, GuardHeld || auto);
        }

        void Began(FightEngine e, int id, Vector2 pos, Rect[] pads)
        {
            foreach (var r in HudRects) if (r.Contains(pos)) return;
            var tr = new Track { start = pos, t0 = Time.unscaledTime, pad = -1, role = Role.Strike };
            if (e.CanClinch(0) && Near(pads[9], pos)) { PadHit[9] = Time.unscaledTime; Act(e, Intent.Clinch); return; }
            if (Near(pads[10], pos)) { PadHit[10] = Time.unscaledTime; Act(e, Intent.Taunt); return; }
            int count = Scheme == Scheme.Buttons ? 9 : 4;
            for (int i = 0; i < count; i++)
            {
                if (!Near(pads[i], pos)) continue;
                tr.pad = i; PadHit[i] = Time.unscaledTime;
                if (i == 0) tr.role = Role.Guard;
                else if (i < 4) { Do(e, i == 1 ? Intent.SlipLeft : i == 2 ? Intent.SlipRight : Intent.Duck); return; }
                else tr.role = Role.Pad;
                break;
            }
            if (tr.pad < 0)
            {
                var a = Screen.safeArea;
                if (pos.x < a.x + a.width * 0.42f) { if (pos.y > Screen.height * 0.8f) return; foreach (var t in tracks.Values) if (t.role == Role.Stick) return; tr.role = Role.Stick; StickOrigin = pos; }
            }
            tracks[id] = tr;
        }

        void Step(FightEngine e, Vector2 dir)
        {
            var m = RightAxis * dir.x + UpAxis * dir.y;   // the same turn of the stick that walking uses
            Do(e, Mathf.Abs(m.y) >= Mathf.Abs(m.x) ? (m.y > 0 ? Intent.StepIn : Intent.StepOut) : m.x > 0 ? Intent.StepRight : Intent.StepLeft);
        }

        /// Above the line between the opponent's head and chest is a head shot; below it goes to the body.
        public bool IsBody(Vector2 p) => p.y < (FoeHead.y + FoeChest.y) * 0.5f;

        void Aim(Vector2 p, bool body)
        {
            var target = body ? FoeChest : FoeHead; float unit = Mathf.Max(20f, Mathf.Abs(FoeHead.y - FoeChest.y));
            AimOffset = new Vector2(Mathf.Clamp((p.x - target.x) / unit, -1f, 1f), Mathf.Clamp((p.y - target.y) / unit, -1f, 1f));
            TapAt = p; TapTime = Time.unscaledTime; TapBody = body;
        }

        /// Act now, or remember it for a moment so a quick follow-up or a dodge is never swallowed.
        void Do(FightEngine e, Intent i, float power = 1f, bool body = false)
        {
            if (Act(e, i, power, body)) { queued = Intent.None; return; }
            queued = i; queuedPower = power; queuedBody = body; queuedAt = Time.unscaledTime;
        }

        void Tap(FightEngine e, Vector2 p)
        {
            bool body = IsBody(p); Aim(p, body);
            if (Scheme == Scheme.Tactical) { Smart(e, body); return; }
            Do(e, p.x <= FoeHead.x ? Intent.Jab : Intent.Cross, p.x <= FoeHead.x ? 0.7f : 0.9f, body);   // lead hand on their left side, rear hand on their right
        }

        void Swipe(FightEngine e, Vector2 from, Vector2 d)
        {
            var a = SwipeClassifier.Classify(d.x, d.y);
            if (a.Intent == Intent.Duck) { Do(e, Intent.Duck); PadHit[3] = Time.unscaledTime; return; }
            if (a.Intent == Intent.None) return;
            bool body = IsBody(from); Aim(from, body);
            if (Scheme == Scheme.Tactical) Smart(e, body); else Do(e, a.Intent, a.Power, body);
        }

        /// Tactical scheme: the best punch for the range.
        void Smart(FightEngine e, bool body)
        {
            float g = e.Gap;
            var i = g > e.ReachMetres(0, Intent.Cross) ? Intent.Jab : g > e.ReachMetres(0, Intent.HookLeft) ? Intent.Cross
                  : (combo++ % 3) == 0 ? Intent.Uppercut : (combo % 2) == 0 ? Intent.HookLeft : Intent.HookRight;
            Do(e, i, 0.9f, body);
        }

        void PadPunch(FightEngine e, int pad, bool body)
        {
            var i = pad == 4 ? Intent.Jab : pad == 5 ? Intent.Cross : pad == 6 ? Intent.HookLeft : pad == 7 ? Intent.HookRight : Intent.Uppercut;
            Aim(body ? FoeChest : FoeHead, body); Do(e, i, pad == 4 ? 0.7f : 0.9f, body);
        }

        static bool AnyTapDown() => Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || System.Array.Exists(Input.touches, t => t.phase == TouchPhase.Began);   // either thumb

        void KeyboardTick(FightEngine e, ref Vector2 move, ref bool guard)
        {
            try
            {
                guard = Input.GetKey(KeyCode.Space);
                bool body = Input.GetKey(KeyCode.LeftShift);
                void Key(KeyCode k, Intent i, float power) { if (Input.GetKeyDown(k)) { Aim(body ? FoeChest : FoeHead, body); Do(e, i, power, body); } }
                Key(KeyCode.J, Intent.Jab, 0.8f); Key(KeyCode.K, Intent.Cross, 1f); Key(KeyCode.H, Intent.HookLeft, 1f); Key(KeyCode.L, Intent.HookRight, 1f); Key(KeyCode.I, Intent.Uppercut, 1f);
                if (Input.GetKeyDown(KeyCode.Q)) Do(e, Intent.SlipLeft);
                if (Input.GetKeyDown(KeyCode.E)) Do(e, Intent.SlipRight);
                if (Input.GetKeyDown(KeyCode.C)) Do(e, Intent.Duck);
                if (Input.GetKeyDown(KeyCode.F)) Act(e, Intent.Clinch);
                if (Input.GetKeyDown(KeyCode.T)) Act(e, Intent.Taunt);
                if (Input.GetKeyDown(KeyCode.UpArrow)) Do(e, Intent.StepIn); if (Input.GetKeyDown(KeyCode.DownArrow)) Do(e, Intent.StepOut);
                if (Input.GetKeyDown(KeyCode.LeftArrow)) Do(e, Intent.StepLeft); if (Input.GetKeyDown(KeyCode.RightArrow)) Do(e, Intent.StepRight);
                move = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            }
            catch (System.InvalidOperationException) { guard = false; } // new Input System only: keyboard unavailable
        }
    }
}
