using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Drives a Blender-authored boxer from engine state. Standing and fighting is posed here with IK
    /// (planted feet that step, gloves that go exactly where the punch goes); falls, get-ups and wins use baked clips.
    public sealed class FighterView
    {
        public readonly Transform Root;
        public bool Down, FirstPerson; public readonly bool IsPlayer;
        readonly BoxerRig rig;
        readonly Transform hips, spine, head; readonly Transform[] thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2], arm = new Transform[2], fore = new Transform[2], glove = new Transform[2];

        float guard, duck, slip, yaw, lunge, fold, blend = 1f, flash, clipUntil, flinchUntil; int flinchSide;
        Vector2 snap;                     // head knocked back / sideways, degrees
        Vector3 kick, lastPos, velocity;
        bool victory, posing, hasPos; string clip;
        struct Step { public Vector3 pos, from; public float t; public bool moving; }
        readonly Step[] step = new Step[2];
        struct Swing { public bool on, body; public Intent intent; public float t, windup, recover; public Vector3 target; public Vector2 aim; }
        Swing swing;

        public Vector3 HeadPoint => head.position + Vector3.up * rig.HeadUp;
        public Vector3 ChestPoint => spine.position + Vector3.up * rig.ChestUp;

        public FighterView(string name, Look look, bool player)
        {
            IsPlayer = player;
            rig = new BoxerRig(look, name);
            Root = rig.Holder.transform;
            hips = rig.Joint("Hips"); spine = rig.Joint("Spine"); head = rig.Joint("Head");
            for (int s = 0; s < 2; s++)
            {
                string n = s == 0 ? "L" : "R";
                thigh[s] = rig.Joint("Thigh" + n); shin[s] = rig.Joint("Shin" + n); foot[s] = rig.Joint("Foot" + n);
                arm[s] = rig.Joint("UpperArm" + n); fore[s] = rig.Joint("Forearm" + n); glove[s] = rig.Joint("Glove" + n);
            }
        }

        public void Dispose() => rig.Dispose();
        public void Reset() { victory = false; clip = null; clipUntil = 0; swing.on = false; guard = duck = slip = lunge = fold = 0; snap = Vector2.zero; kick = Vector3.zero; Down = false; hasPos = false; posing = false; blend = 1f; }

        void Play(string name, float secs, float fade = 0.08f) { rig.Play(name, secs, fade); clip = name; posing = false; }

        /// windup: seconds until the engine resolves the punch; the glove lands exactly then.
        public void StartPunch(Intent i, float windup, float recover, bool body, Vector2 aim, FighterView target)
        {
            var point = body ? target.ChestPoint : target.HeadPoint;
            var to = target.Root.position - Root.position; to.y = 0; to.Normalize();
            var side = Vector3.Cross(Vector3.up, to);
            point += side * (aim.x * 0.08f) + Vector3.up * (aim.y * 0.06f) - to * (body ? 0.13f : 0.1f);
            swing = new Swing { on = true, body = body, intent = i, t = 0, windup = windup, recover = Mathf.Max(0.14f, recover), target = point, aim = aim };
        }

        public void HitReact(Vector3 dir, float strength, bool isHead, Intent from)
        {
            kick += dir * Mathf.Min(0.3f, strength * 0.022f); flash = 0.1f;
            float power = Mathf.Clamp(strength * 2.6f, 10f, 40f);
            if (isHead) snap = new Vector2(from == Intent.Uppercut ? -power * 1.2f : -power * 0.7f, from == Intent.HookLeft ? -power * 0.8f : from == Intent.HookRight ? power * 0.8f : 0f);
            else fold = Mathf.Clamp01(strength / 9f);
        }

        /// Head movement when the computer makes a punch miss.
        public void Flinch(Intent from) { flinchUntil = Time.time + 0.22f; flinchSide = from == Intent.HookLeft ? 1 : -1; }
        public Vector3 GlovePoint(Intent i) => glove[Hand(i)].TransformPoint(rig.GloveCentre[Hand(i)]);
        public void BlockReact() { kick += -Root.forward * 0.05f; snap = new Vector2(-6f, 0f); }
        public void OnKnockdown() { swing.on = false; Play("Knockdown", 1.2f, 0.05f); clipUntil = Time.time + 1.2f; }
        public void OnGotUp() { Play("GetUp", 1.3f, 0.05f); clipUntil = Time.time + 1.3f; }
        public void Victory() { victory = true; }
        public void SetFirstPerson(bool fp) { if (fp != FirstPerson) { FirstPerson = fp; rig.SetFirstPerson(fp); } }

        /// Where this fighter should stand and face this frame.
        public void Tick(FightEngine e, int who, FighterView foe, Vector3 enginePos, Vector3 facing)
        {
            var f = e.F[who]; Down = f.Down; float dt = Time.deltaTime;
            kick = Vector3.Lerp(kick, Vector3.zero, dt * 9f);
            flash = Mathf.Max(0, flash - dt);
            var goal = enginePos + kick;
            if (!hasPos) { Root.position = goal; Root.rotation = Quaternion.LookRotation(facing); lastPos = goal; hasPos = true; PlantFeet(); }
            else
            {
                var gap = goal - Root.position;
                Root.position = gap.magnitude > 0.7f ? Root.position + gap.normalized * Mathf.Min(gap.magnitude, 3f * dt) : Vector3.Lerp(Root.position, goal, dt * 18f);   // walk, don't teleport
                Root.rotation = Quaternion.Slerp(Root.rotation, Quaternion.LookRotation(facing), dt * 12f);
            }
            if (dt > 0) velocity = Vector3.Lerp(velocity, (Root.position - lastPos) / dt, dt * 12f);
            lastPos = Root.position;

            string want = f.Down ? "Down" : victory ? "Win" : e.Time < f.ClinchUntil && e.Phase == Phase.Fighting ? "Clinch" : null;
            if (Time.time < clipUntil && clip != null) rig.Update(dt);
            else if (want != null)
            {
                if (clip != want) Play(want, want == "Down" ? 3f : want == "Win" ? 1.4f : 1f, 0.12f);
                rig.Update(dt);
            }
            else
            {
                if (!posing) { rig.Capture(); posing = true; blend = 0f; clip = null; PlantFeet(); }
                blend = Mathf.Min(1f, blend + dt * 6f);
                Pose(e, who, foe, dt);
                rig.BlendFromCapture(blend);
            }
            rig.Tint(Color.white, flash * 3f);
            if (swing.on && !IsPlayer && swing.t < swing.windup) rig.TintGlove(Hand(swing.intent), new Color(1f, 0.15f, 0.05f), 0.3f + 1.2f * swing.t / swing.windup);   // the tell
        }

        static int Hand(Intent i) => i == Intent.Jab || i == Intent.HookLeft ? 0 : 1;
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        Vector3 Stance(int s) => s == 0 ? new Vector3(-0.15f, rig.AnkleHeight, 0.2f) : new Vector3(0.17f, rig.AnkleHeight, -0.2f);   // orthodox: left foot leads

        void PlantFeet() { for (int s = 0; s < 2; s++) { step[s].pos = Root.TransformPoint(Stance(s)); step[s].moving = false; } }

        void Feet(float dt)
        {
            for (int s = 0; s < 2; s++)
            {
                ref var st = ref step[s];
                var want = Root.TransformPoint(Stance(s) + new Vector3(0, 0, s == 0 ? lunge * 0.8f : 0)) + Vector3.ClampMagnitude(velocity, 2.5f) * 0.12f;
                want.y = rig.AnkleHeight;
                if (!st.moving)
                {
                    float off = Vector3.Distance(new Vector3(st.pos.x, 0, st.pos.z), new Vector3(want.x, 0, want.z));
                    if (off > 0.7f) st.pos = want;
                    else if (off > 0.13f && (!step[1 - s].moving || step[1 - s].t > 0.6f)) { st.moving = true; st.t = 0; st.from = st.pos; }
                }
                if (st.moving)
                {
                    st.t += dt / 0.14f;
                    var p = Vector3.Lerp(st.from, want, Ease(st.t)); p.y = rig.AnkleHeight + Mathf.Sin(Mathf.PI * Mathf.Clamp01(st.t)) * 0.07f;
                    st.pos = p;
                    if (st.t >= 1f) { st.moving = false; st.pos = want; }
                }
            }
        }

        void Set(Transform joint, string name, float pitch, float turn, float roll) => joint.rotation = Root.rotation * Quaternion.Euler(pitch, turn, roll) * rig.ModelRest(name);

        void Pose(FightEngine e, int who, FighterView foe, float dt)
        {
            var f = e.F[who]; bool resting = e.Phase == Phase.Break || e.Phase == Phase.Over;
            bool hurt = f.Daze > 65f;
            guard = Mathf.MoveTowards(guard, e.GuardActive(who) ? 1f : 0f, dt * 12f);
            duck = Mathf.MoveTowards(duck, e.Time < f.DuckUntil ? 1f : 0f, dt * 9f);
            slip = Mathf.MoveTowards(slip, e.Time < f.SlipUntil ? f.SlipSide : Time.time < flinchUntil ? flinchSide * 0.6f : 0f, dt * 10f);
            snap = Vector2.Lerp(snap, Vector2.zero, dt * 7f); fold = Mathf.MoveTowards(fold, 0, dt * 2.4f);

            // ---- the punch being thrown: how far wound up (load) and how far out (strike) ----
            float load = 0, strike = 0; int hand = -1; float twist = 0;
            if (swing.on)
            {
                swing.t += dt; hand = Hand(swing.intent);
                float go = Mathf.Min(swing.windup, swing.intent == Intent.Jab ? 0.09f : swing.intent == Intent.Cross ? 0.12f : 0.15f);
                float hold = 0.06f, back = swing.t - swing.windup - hold;
                if (swing.t < swing.windup - go) load = Ease(swing.t / Mathf.Max(0.01f, swing.windup - go));
                else if (swing.t < swing.windup) { load = 1; strike = (swing.t - (swing.windup - go)) / go; strike = 1f - (1f - strike) * (1f - strike); }
                else if (back <= 0) strike = 1;
                else if (back < swing.recover) strike = 1f - Ease(back / swing.recover);
                else swing.on = false;
                float amount = strike, coil = load * (1f - strike);
                switch (swing.intent)
                {
                    case Intent.Jab: twist = amount * 16f - coil * 6f; break;
                    case Intent.Cross: twist = amount * -55f + coil * 8f; break;
                    case Intent.HookLeft: twist = amount * 40f - coil * 28f; break;
                    case Intent.HookRight: twist = amount * -60f + coil * 25f; break;
                    case Intent.Uppercut: twist = amount * -38f + coil * 12f; break;
                }
            }
            float gapNow = Vector3.Distance(Root.position, foe.Root.position);
            lunge = hand >= 0 ? Mathf.Clamp(gapNow - 0.98f, 0f, 0.42f) * strike : Mathf.MoveTowards(lunge, 0, dt * 2f);
            float dip = swing.on && swing.intent == Intent.Uppercut ? load * (1f - strike) * 0.45f : 0f;

            // ---- body ----
            float t = Time.time + (who == 0 ? 0f : 1.7f);
            float speed = velocity.magnitude;
            float bounce = resting ? Mathf.Sin(t * 2.4f) * 0.006f : Mathf.Sin(t * 7.5f) * (speed > 0.4f ? 0.008f : 0.017f);
            var wobble = hurt ? new Vector3(Mathf.Sin(t * 3.1f) * 0.07f, 0, Mathf.Sin(t * 2.3f) * 0.05f) : Vector3.zero;
            float down = duck + dip;
            var hipLocal = new Vector3(slip * 0.11f, rig.HipHeight - 0.065f + bounce - down * 0.27f - Mathf.Abs(slip) * 0.05f - (hurt ? 0.05f : 0f), -down * 0.06f + lunge) + wobble;
            float stanceYaw = resting ? 0f : 24f;
            yaw = Mathf.Lerp(yaw, stanceYaw + twist, dt * 30f);

            rig.ResetPose();
            hips.position = Root.TransformPoint(hipLocal);
            Set(hips, "Hips", down * 8f, yaw * 0.6f, -slip * 7f);
            Set(spine, "Spine", (resting ? 4f : 11f) + down * 30f + fold * 26f + strike * (swing.body && swing.on ? 22f : 6f), yaw, -slip * 24f + (hurt ? Mathf.Sin(t * 2.3f) * 8f : 0f));
            Set(head, "Head", 6f + snap.x + down * 4f + fold * 8f + (hurt ? -8f : 0f), yaw * 0.15f, -slip * 12f + snap.y);

            // ---- legs ----
            Feet(dt);
            var fwd = Root.forward; var right = Root.right;
            for (int s = 0; s < 2; s++)
            {
                rig.Reach(thigh[s], shin[s], shin[s].InverseTransformPoint(foot[s].position), step[s].pos, fwd + right * (s == 0 ? -0.25f : 0.35f), Vector3.forward);
                foot[s].rotation = Root.rotation * Quaternion.Euler(0, s == 0 ? 12f : 42f, 0) * rig.ModelRest(s == 0 ? "FootL" : "FootR");
            }

            // ---- hands ----
            var face = HeadPoint; var up = Vector3.up;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                var relaxed = face + fwd * (s == 0 ? 0.27f : 0.19f) + right * side * 0.11f - up * 0.1f;
                if (FirstPerson) relaxed = face + fwd * 0.4f + right * side * 0.19f - up * 0.2f;
                var tight = face + fwd * (s == 0 ? 0.19f : 0.16f) + right * side * 0.07f - up * 0.015f;
                if (FirstPerson) tight = face + fwd * 0.27f + right * side * 0.1f - up * 0.06f;
                var rest = Vector3.Lerp(relaxed, tight, guard);
                rest += up * Mathf.Sin(t * 5f + s) * 0.012f + right * Mathf.Sin(t * 3.3f + s * 2f) * 0.008f;
                if (hurt) rest -= up * 0.16f - right * side * 0.05f;
                if (resting) rest = Root.TransformPoint(new Vector3(side * 0.27f, 0.82f, 0.12f));
                var pole = -up + right * side * (0.35f - 0.25f * guard) + fwd * 0.1f;

                var goal = rest;
                if (hand == s && swing.on)
                {
                    var target = swing.target;
                    var cocked = rest;
                    switch (swing.intent)
                    {
                        case Intent.Jab: case Intent.Cross:
                            cocked = rest - fwd * (IsPlayer ? 0.03f : 0.11f) + up * 0.01f;
                            goal = strike > 0 ? Vector3.Lerp(cocked, target, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = -up + right * side * 0.45f;
                            break;
                        case Intent.HookLeft: case Intent.HookRight:
                            cocked = rest + right * side * (IsPlayer ? 0.08f : 0.24f) - fwd * 0.04f;
                            goal = strike > 0 ? Bezier(cocked, target + right * side * 0.5f - fwd * 0.12f, target, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = Vector3.Lerp(pole, right * side + up * 0.25f, Mathf.Max(load, strike));
                            break;
                        default:
                            cocked = rest - up * (IsPlayer ? 0.18f : 0.34f) - fwd * 0.02f;
                            goal = strike > 0 ? Bezier(cocked, target - up * 0.42f - fwd * 0.18f, target - up * 0.02f, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = -up - fwd * 0.3f + right * side * 0.3f;
                            break;
                    }
                }
                rig.Reach(arm[s], fore[s], fore[s].InverseTransformPoint(glove[s].TransformPoint(rig.GloveCentre[s])), goal, pole, Vector3.back);
            }
        }
    }
}
