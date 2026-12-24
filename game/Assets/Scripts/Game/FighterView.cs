using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Drives one boxer from engine state. Everything is posed here with IK, so feet stay where they are planted,
    /// hands go exactly where they should and every body size works; only the victory celebration is a baked clip.
    public sealed class FighterView
    {
        enum Mode { Stand, Walk, Floor, Win, Sit }
        /// How a knockdown takes them: over backwards, spun to one side by a hook, or down on a knee from a shot to the body.
        enum Drop { Back, Left, Right, Knee }

        public readonly Transform Root;
        public bool Down, FirstPerson; public readonly bool IsPlayer; bool ownHidden;
        readonly FootShadows shadows;
        readonly BoxerRig rig; readonly Gait gait = new Gait();
        readonly Transform hips, head, spine; readonly Transform[] glove = new Transform[2];

        float guard, duck, slip, yaw, lunge, fold, flash, flinchUntil, hold, blend = 1f, blendRate = 6f, rhythm, beat; int flinchSide;
        readonly float K;                 // this body's size against the model as built
        float hop, taunt, tauntT; int tauntKind;   // the bounce on the toes; showboating: how far into it, and which piece of business
        Vector2 snap;                     // head knocked back / sideways, degrees
        Vector3 kick, lastPos, velocity;
        bool victory, hasPos, planted; Mode mode = Mode.Stand;
        public bool Idle, Saluting; float ease, salute;   // before the bell: guard down, and a glove up when named
        public Vector3 Seat; public float Drink, Swallow; float sit, lungs, recoil;   // between rounds: their stool, and the head going back for the bottle
        float fallT, riseT, riseTime; bool floored, rising, impact; Vector3 fallSpot, fallShift;
        Drop drop; float dropTurn; Quaternion dropFrom; Intent lastHit; bool lastBody;   // the punch that lands decides the fall
        float tryU, gaveUp; bool judged, struggles;   // an effort to get up that fails: how far it has got
        readonly Vector3[] effort = new Vector3[Moves.Count];
        readonly Vector3[] key = new Vector3[Moves.Count];
        struct Swing { public bool on, body; public Intent intent; public float t, windup, recover, tempo; public Vector3 target; public Vector2 aim; }
        Swing swing;

        public Vector3 HeadPoint => OnFace(0, rig.Eye.y + .012f, .042f);
        public Vector3 ChestPoint => spine.position + Vector3.up * rig.ChestUp;
        public bool Seated => mode == Mode.Sit && sit >= 1f;
        // the face as the head is turned now, from points on the standing model (x to their right, z out)
        Quaternion Turned => head.rotation * Quaternion.Inverse(rig.ModelRest("Head"));
        Vector3 OnFace(float x, float y, float z) => head.TransformPoint(Quaternion.Inverse(rig.ModelRest("Head")) * new Vector3(x, y, z));
        public Vector3 FaceOut => Turned * Vector3.forward;
        public Vector3 Mouth => OnFace(0f, rig.Mouth.y - .002f, rig.Mouth.z + Drink * .005f);
        public Vector3 Eye(bool left) => OnFace(left ? -rig.Eye.x : rig.Eye.x, rig.Eye.y, rig.Eye.z);
        public Vector3 Brow(bool left) => OnFace(left ? -.044f : .044f, rig.Eye.y + .021f, rig.Eye.z + .004f);
        /// Up again, waiting out the count.
        public bool Waiting => floored && rising && riseT >= riseTime;
        /// Across the body as it will lie, which a hook leaves turned from the way they stood.
        public Vector3 LieRight => dropFrom * Quaternion.Euler(0, dropTurn, 0) * Vector3.right;
        /// True once, the moment a falling body meets the canvas.
        public bool TakeImpact() { bool i = impact; impact = false; return i; }

        public FighterView(string name, Look look, bool player)
        {
            IsPlayer = player;
            rig = new BoxerRig(look, name);
            shadows = new FootShadows(rig);
            Root = rig.Holder.transform;
            hips = rig.Joint("Hips"); spine = rig.Joint("Spine"); head = rig.Joint("Head");
            glove[0] = rig.Joint("GloveL"); glove[1] = rig.Joint("GloveR");
            rhythm = player ? 0f : 1.7f; K = rig.Scale;
        }

        public void Dispose() => rig.Dispose();
        public void Reset() { SetFirstPerson(false); flinchUntil = 0; victory = Idle = Saluting = false; ease = salute = sit = Drink = Swallow = recoil = lungs = flash = yaw = beat = hop = taunt = tauntT = 0; floored = rising = impact = false; lastBody = false; lastHit = Intent.Jab; swing.on = false; guard = duck = slip = lunge = fold = hold = 0; snap = Vector2.zero; kick = velocity = Vector3.zero; Down = false; hasPos = planted = false; mode = Mode.Stand; blend = 1f; }
        /// The engine moved the fighters by itself (a new round): no walking there.
        public void Snap() { hasPos = planted = false; }

        /// windup: seconds until the engine resolves the punch; the glove lands exactly then. tempo: how quick this fighter is (1 = average, less is faster).
        public void StartPunch(Intent i, float windup, float recover, bool body, Vector2 aim, FighterView target, float tempo)
        {
            var point = body ? target.ChestPoint : target.HeadPoint;
            var to = target.Root.position - Root.position; to.y = 0; to.Normalize();
            var side = Vector3.Cross(Vector3.up, to);
            point += side * (aim.x * 0.08f) + Vector3.up * (aim.y * 0.06f) - to * (body ? 0.13f : 0.1f);
            swing = new Swing { on = true, body = body, intent = i, t = 0, windup = windup, recover = Mathf.Max(0.14f, recover), tempo = tempo, target = point, aim = aim };
        }

        public void BagPunch(Intent i, Vector3 target, float windup, bool body)
        {
            swing = new Swing { on = true, intent = i, windup = windup, recover = .235f, tempo = 1, target = target, body = body };
        }

        public void AimAtBag(Vector3 target)
        {
            if (swing.on && swing.t < swing.windup) swing.target = target;
        }

        public void HitReact(Vector3 dir, float strength, bool isHead, Intent from)
        {
            kick += dir * Mathf.Min(0.3f, strength * 0.022f); flash = 0.1f; recoil = Mathf.Clamp(strength / 9f, .4f, 1f);
            lastHit = from; lastBody = !isHead;
            float power = Mathf.Clamp(strength * 2.6f, 10f, 40f);
            if (isHead) snap = new Vector2(from == Intent.Uppercut ? -power * 1.2f : -power * 0.7f, from == Intent.HookLeft ? -power * 0.8f : from == Intent.HookRight ? power * 0.8f : 0f);
            else fold = Mathf.Clamp01(strength / 9f);
        }

        /// Head movement when the computer makes a punch miss.
        public void Flinch(Intent from) { flinchUntil = Time.time + 0.22f; flinchSide = from == Intent.HookLeft ? 1 : -1; }
        public Vector3 GlovePoint(Intent i) => glove[Hand(i)].TransformPoint(rig.GloveCentre[Hand(i)]);
        public Vector3 Fist(int s) => glove[s].TransformPoint(rig.GloveCentre[s]);
        public void BlockReact() { kick += -Root.forward * 0.05f; snap = new Vector2(-6f, 0f); }
        public void Victory() { victory = true; }
        public void SetFirstPerson(bool fp)
        {
            bool blind = fp && (floored || hold > 0);   // on the canvas or wrapping up, your own arms only loom over the lens
            if (fp == FirstPerson && blind == ownHidden) return;
            FirstPerson = fp; ownHidden = blind; rig.SetFirstPerson(fp, !blind);
        }

        /// Legs gone: fall from here the way the punch sends them, moving in off the ropes if they would end up outside them.
        public void OnKnockdown()
        {
            swing.on = false; floored = true; rising = false; fallT = 0; tryU = gaveUp = 0; judged = struggles = false;
            drop = lastBody ? Drop.Knee : lastHit == Intent.HookLeft ? Drop.Left : lastHit == Intent.HookRight ? Drop.Right : Drop.Back;
            dropTurn = drop == Drop.Left ? 75f : drop == Drop.Right ? -75f : 0f; dropFrom = Root.rotation;   // a left hook comes from their right and throws them left
            fallSpot = Root.position;
            var end = Root.position + dropFrom * Quaternion.Euler(0, dropTurn, 0) * new Vector3(0, 0, drop == Drop.Knee ? -0.95f : -1.5f);
            fallShift = new Vector3(Mathf.Clamp(end.x, -3.15f, 3.15f) - end.x, 0, Mathf.Clamp(end.z, -3.15f, 3.15f) - end.z);
            Change(Mode.Floor, 14f);
        }

        /// Climb to the feet over this many seconds.
        public void OnRise(float seconds) { if (!floored) return; rising = true; riseTime = Mathf.Max(0.8f, seconds); riseT = tryU * riseTime; Change(Mode.Floor, 7f); }

        void Change(Mode to, float rate) { rig.Capture(); blend = 0; blendRate = rate; mode = to; }

        /// Where this fighter should stand and face this frame.
        public void Tick(FightEngine e, int who, FighterView foe, Vector3 enginePos, Vector3 facing, float step = -1f)
        {
            var f = e.F[who]; Down = f.Down; float dt = step >= 0 ? step : Time.deltaTime;
            kick = Vector3.Lerp(kick, Vector3.zero, dt * 9f);
            flash = Mathf.Max(0, flash - dt);
            hold = Mathf.MoveTowards(hold, e.Phase == Phase.Fighting && e.Time < f.ClinchUntil ? 1f : 0f, dt * 5f);

            if (floored && rising && riseT >= riseTime && !f.Down) { floored = rising = false; planted = false; }
            var want = floored ? Mode.Floor : victory ? Mode.Win : e.Phase == Phase.Fighting ? Mode.Stand : Corners.Resting(e) ? Mode.Sit : Mode.Walk;
            if (want != mode)
            {
                if (want == Mode.Sit)
                {   // the cut to the corner hides the walk: there they are, by the stool, about to sit
                    sit = 0; planted = false; velocity = Vector3.zero; lastPos = Seat;
                    Root.SetPositionAndRotation(Seat, Quaternion.LookRotation(-Seat));
                }
                Change(want, mode == Mode.Sit ? 2.5f : 6f);
                if (want == Mode.Win) rig.Play("Win", 1.4f, 0.25f);
            }
            if (mode != Mode.Stand) swing.on = false;   // a punch cut off by a knockdown or the bell is over, red glove and all

            if (!hasPos) { Root.position = enginePos; Root.rotation = Quaternion.LookRotation(facing); lastPos = enginePos; hasPos = true; }
            else if (mode == Mode.Floor)
            {   // a downed fighter does not drift: they spin as they go down and turn back to face the other one as they rise
                Root.position = fallSpot + fallShift * Ease(fallT / 0.7f);
                var fallen = dropFrom * Quaternion.Euler(0, dropTurn * Ease(fallT / .55f), 0);
                // The other fighter walks to a neutral corner during the count.
                // Reacquire that line as the knee comes up, including any shift away from the ropes.
                float pivot = rising ? Ease(((riseT + dt) / riseTime - .64f) / .35f) : 0;
                var opponent = Vector3.ProjectOnPlane(foe.Root.position - Root.position, Vector3.up);
                Root.rotation = Quaternion.Slerp(fallen, Quaternion.LookRotation(opponent.sqrMagnitude > .01f ? opponent : facing), pivot);
            }
            else if (mode != Mode.Sit)
            {
                var goal = enginePos + kick + facing * (0.07f * hold);   // chest to chest without passing through each other
                var gap = goal - Root.position;
                Root.position = gap.magnitude > 0.7f ? Root.position + gap.normalized * Mathf.Min(gap.magnitude, 2.2f * dt) : Vector3.Lerp(Root.position, goal, dt * 14f);   // walk, don't teleport
                var look = mode == Mode.Walk && velocity.sqrMagnitude > 0.2f ? new Vector3(velocity.x, 0, velocity.z) : facing;
                Root.rotation = Quaternion.Slerp(Root.rotation, Quaternion.LookRotation(look), dt * (mode == Mode.Walk ? 7f : 12f));
            }
            if (dt > 0) velocity = Vector3.Lerp(velocity, (Root.position - lastPos) / dt, dt * 12f);
            lastPos = Root.position;
            if (!planted && mode != Mode.Floor && mode != Mode.Sit) { gait.Plant(Root, Lead(0.2f), Rear(0.2f), 12f, 42f); planted = true; }

            switch (mode)
            {
                case Mode.Floor: FloorPose(f, dt); break;
                case Mode.Win: rig.Update(dt); planted = false; break;
                case Mode.Walk: WalkPose(e, who, f, dt); break;
                case Mode.Sit: SitPose(f, dt); break;
                default: StandPose(e, who, f, foe, dt); break;
            }
            if (mode != Mode.Win && blend < 1f) { blend = Mathf.Min(1f, blend + dt * blendRate); rig.BlendFromCapture(blend); }
            shadows.Pose();
            float fatigue = 1 - f.Stamina / 100f;
            lungs += dt * (2.55f + fatigue * 2.2f);
            recoil = Mathf.MoveTowards(recoil, 0, dt * 4.1f);
            float inhale = .5f + .5f * Mathf.Sin(lungs + rhythm);
            float breath = (mode == Mode.Sit || mode == Mode.Floor ? .31f : .045f) + fatigue * .48f;
            float tension = Mathf.Clamp01(guard * .42f + recoil + (swing.on ? .38f : .08f));
            var gaze = mode == Mode.Sit ? Seat + Root.forward * .58f + Root.right * .3f + Vector3.up * 1.15f : foe != null ? foe.HeadPoint : Root.position + Root.forward + Vector3.up * 1.54f;
            rig.Express(dt, Mathf.Lerp(breath * (.45f + inhale * .55f), .25f, Drink), tension, Drink,
                Mathf.Max(recoil, Swallow * .85f, Down && !rising && fallT < 1.35f ? 1f : 0), gaze);
            rig.Tint(new Color(.65f,.27f,.13f), flash * .24f);
            rig.ShowDamage(f, Mathf.Lerp(0.40f, 1f, (e.Round - 1 + e.RoundTime / e.Config.RoundSeconds) / 3f));   // the sheen builds over the rounds
            if (Hud.Warnings && swing.on && !IsPlayer && swing.t < swing.windup) rig.TintGlove(Hand(swing.intent), new Color(1f, 0.15f, 0.05f), 0.035f + 0.14f * swing.t / swing.windup);   // the tell
        }

        static int Hand(Intent i) => i == Intent.Jab || i == Intent.HookLeft ? 0 : 1;
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        float wide;   // extra width in the stance: a puncher plants the feet apart
        Vector3 Lead(float z) => new Vector3((-0.15f - wide) * K, rig.AnkleHeight, z * K);   // orthodox: left foot leads
        Vector3 Rear(float z) => new Vector3((0.17f + wide) * K, rig.AnkleHeight, -z * K);

        /// How a boxer carries themselves. Style and schooling set it; tiredness and punishment wear it away.
        struct Carriage { public float Toes, Bounce, Rate, Crouch, Lean, Back, Weave, Blade, Wide, Light; }

        static Carriage Carry(Fighter f, float tired, bool hurt)
        {
            float schooled = Mathf.InverseLerp(35f, 85f, f.Stats.Technique);
            Carriage c;
            switch (f.Stats.Style)
            {   // the out-boxer dances; the swarmer crouches, bobs and walks them down; the puncher plants; the counter-puncher sits back behind a shoulder
                case Style.Boxer:   c = new Carriage { Toes = 0.9f,  Bounce = 0.030f, Rate = 2.4f, Crouch = 0f,     Lean = -2f, Back = -0.012f, Weave = 0.35f, Blade = 29f, Wide = 0f,     Light = 1f }; break;
                case Style.Swarmer: c = new Carriage { Toes = 0.45f, Bounce = 0.012f, Rate = 2.0f, Crouch = 0.055f, Lean = 8f,  Back = 0.02f,   Weave = 1f,    Blade = 15f, Wide = 0.01f,  Light = 0.45f }; break;
                case Style.Puncher: c = new Carriage { Toes = 0.15f, Bounce = 0.007f, Rate = 1.3f, Crouch = 0.03f,  Lean = 3f,  Back = 0f,      Weave = 0.2f,  Blade = 21f, Wide = 0.035f, Light = 0.1f }; break;
                default:            c = new Carriage { Toes = 0.55f, Bounce = 0.013f, Rate = 1.6f, Crouch = 0.02f,  Lean = -1f, Back = -0.03f,  Weave = 0.5f,  Blade = 33f, Wide = 0f,     Light = 0.6f }; break;
            }
            // schooling shows in the feet, and nobody dances when they are spent or hurt: the heels come down
            float fresh = (1f - tired * 0.8f) * (hurt ? 0.25f : 1f);
            c.Toes *= Mathf.Lerp(0.55f, 1.1f, schooled) * fresh; c.Bounce *= Mathf.Lerp(0.6f, 1.15f, schooled) * fresh; c.Light *= fresh;
            return c;
        }

        enum Show { HandsDown, Shuffle, Bolo, ComeOn, Bang, Chin }
        static readonly Show[][] Business = {   // by style, in the order they do them
            new[] { Show.HandsDown, Show.Shuffle, Show.Bolo }, new[] { Show.ComeOn, Show.Bang, Show.HandsDown },
            new[] { Show.ComeOn, Show.Bolo, Show.Chin }, new[] { Show.HandsDown, Show.Chin, Show.Shuffle } };

        // ---------------------------------------------------------------- on the canvas
        void FloorPose(Fighter f, float dt)
        {
            float now = Time.time + rhythm;
            bool knee = drop == Drop.Knee, hopeless = f.GetUpAt >= 10f;
            if (rising)
            {
                riseT += dt; Moves.Sample(knee ? Moves.KneeRise : Moves.Rise, riseT / riseTime, key);
                if (riseT > riseTime && f.Down) Unsteady(riseT - riseTime);
            }
            else
            {
                float before = fallT, lands = knee ? 0.62f : 0.76f;
                fallT += dt;
                if (before < lands && fallT >= lands) impact = true;
                Moves.Sample(knee ? Moves.KneeFall : Moves.Fall, fallT, key);
                if (!judged && f.DownCount >= 1.8f) { judged = true; struggles = f.GetUpAt >= 7.5f; }
                // tapping changes the odds mid-count, so everything that hangs on them eases across: nothing may jump
                gaveUp = Mathf.MoveTowards(gaveUp, hopeless ? 1f : 0f, dt * 2f);
                // two kinds of failure: the slow riser's first effort, early in the count, and the last one of someone who will not make it
                float p = fallT <= 1.3f ? 0f : hopeless ? (f.DownCount - 5.5f) / 3.5f : struggles ? (f.DownCount - 1.8f) / 1.8f : 0f;
                float aim = p <= 0f || p >= 1f ? 0f : Mathf.Lerp(knee ? 0.55f : 0.33f, knee ? 0.7f : 0.55f, gaveUp) * (p < 0.65f ? Mathf.SmoothStep(0, 1, p / 0.65f) : 1f - Mathf.Pow((p - 0.65f) / 0.35f, 2f));
                tryU = Mathf.MoveTowards(tryU, aim, dt * (aim > tryU ? 0.5f : 0.7f));   // no faster than a real effort, or a real slump
                if (fallT > 1.3f && knee)
                {   // holding the body, blowing; a look up at the referee; or sinking lower when it will not come
                    float heave = Mathf.Sin(now * 5f), look = Mathf.Clamp01((f.DownCount - 3f) / 2f), sink = Mathf.Clamp01((f.DownCount - 8f) / 1.5f) * gaveUp;
                    key[Moves.SpineRot].x += heave * 4f + sink * 26f; key[Moves.HeadRot].x += -look * 34f * (1f - sink) + sink * 20f;
                    key[Moves.Hips].y -= sink * 0.08f; key[Moves.Hips].z += sink * 0.04f;
                }
                else if (fallT > 1.3f)
                {   // lying there: breathing, then lifting the head to find the referee
                    float look = Mathf.Clamp01((f.DownCount - 3f) / 2f) * Mathf.Lerp(1f, 0.3f, gaveUp);
                    key[Moves.SpineRot].x += Mathf.Sin(now * 2.2f) * 1.6f;
                    key[Moves.HeadRot] += new Vector3(look * 34f, Mathf.Sin(now * 0.9f) * 9f, 0);
                    key[Moves.HandR].x += Mathf.Sin(now * 0.7f) * 0.03f;
                }
                if (tryU > 0f)
                {   // up it goes, and back down it falls
                    Moves.Sample(knee ? Moves.KneeRise : Moves.Rise, tryU, effort);
                    float w = Mathf.Clamp01(tryU / 0.12f);
                    for (int i = 0; i < Moves.Count; i++) key[i] = Vector3.Lerp(key[i], effort[i], w);
                }
            }
            float k = rig.HipHeight / 0.97f;
            rig.ResetPose();
            hips.position = Root.TransformPoint(key[Moves.Hips] * k);
            var twist = key[Moves.Twist];
            Turn("Hips", key[Moves.HipsRot], twist.x); Turn("Spine", key[Moves.SpineRot], twist.y); Turn("Head", key[Moves.HeadRot], twist.z);
            for (int s = 0; s < 2; s++)
            {
                var foot = key[Moves.FootL + s]; foot.x *= k; foot.z *= k; foot.y = Mathf.Max(rig.AnkleHeight, rig.AnkleHeight + (foot.y - 0.08f) * k);
                rig.Leg(s, Root.TransformPoint(foot), key[Moves.KneeL + s]);
                var sole = key[Moves.SoleL + s];
                rig.Sole(s, sole.x, Root.eulerAngles.y + sole.y);
                var hand = key[Moves.HandL + s] * k;
                hand.y = Mathf.Max(.102f, hand.y);
                float side = s == 0 ? -1 : 1;
                var pole = key[Moves.ElbowL + s];
                // Keep the bend plane almost parallel to the mat as the back lands.
                // The elbows can rest on the canvas without the wrists rolling over.
                float flat = knee ? 0 : Ease((fallT - .32f) / .32f) * (1 - Ease(((rising ? riseT / riseTime : tryU) - .09f) / .16f));
                pole = Vector3.Lerp(pole, new Vector3(side, -.035f, -.3f), flat);
                float guardUp = rising ? Ease((riseT / riseTime - (knee ? .74f : .88f)) / (knee ? .26f : .12f)) : 0;
                var protect = HeadPoint + Root.forward * (s == 0 ? .235f : .19f) + Root.right * (side * .106f) - Vector3.up * .08f;
                var goal = Vector3.Lerp(Root.TransformPoint(hand), protect, guardUp);
                rig.Arm(s, goal, Vector3.Lerp(pole, new Vector3(side * .22f, -1, .1f), guardUp));
            }
        }

        /// Just up: the legs are not to be trusted yet, keep a compact guard relative to the moving head.
        void Unsteady(float since)
        {
            float sway = Mathf.Sin(since * 4.4f) * Mathf.Exp(-since * 0.85f);
            float bounce = Ease((since - 2.6f) / 0.8f) * Mathf.Abs(Mathf.Sin(since * 6.5f));   // ready again: up on the toes
            key[Moves.Hips] += new Vector3(sway * 0.075f, -0.035f - Mathf.Abs(sway) * 0.035f + bounce * 0.028f, -Mathf.Abs(sway) * 0.03f);
            key[Moves.HipsRot].z += sway * 5f; key[Moves.SpineRot].z -= sway * 7f; key[Moves.SpineRot].x += Mathf.Abs(sway) * 8f;
            key[Moves.HeadRot] += new Vector3(Mathf.Sin(since * 2.1f) * 3f, -sway * 8f, sway * 12f);
        }

        void Turn(string joint, Vector3 r, float twist) => rig.Turn(joint, r.x, r.y, r.z, twist);

        // ---------------------------------------------------------------- walking to a corner
        void WalkPose(FightEngine e, int who, Fighter f, float dt)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude, tempo = f.SpeedFactor;
            bool beaten = e.Phase == Phase.Over && e.Result != null && e.Result.Winner == 1 - who;
            gait.Update(dt, Root, new Vector3(-0.11f, rig.AnkleHeight, 0.02f), new Vector3(0.11f, rig.AnkleHeight, -0.02f), -4f, 8f, velocity,
                Mathf.Clamp(0.42f - 0.08f * speed, 0.28f, 0.42f) * Mathf.Sqrt(tempo), 0.07f);
            float t = Time.time + rhythm, breathe = Mathf.Sin(t * 2.6f);
            rig.ResetPose();
            hips.position = Root.TransformPoint(new Vector3(-gait.SwingSide * 0.02f * gait.Swing, rig.HipHeight - 0.045f + gait.Swing * 0.022f - 0.008f, 0));
            rig.Turn("Hips", 0, -gait.SwingSide * gait.Swing * 5f, 0);
            rig.Turn("Spine", (beaten ? 16f : 5f) + breathe * 1.5f, gait.SwingSide * gait.Swing * 5f, 0);
            rig.Turn("Head", beaten ? 30f : 3f, 0, 0);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                rig.Leg(s, gait.Feet[s].pos, new Vector3(side * 0.12f, 0, 1));
                rig.Sole(s, 0, gait.Feet[s].yaw);
                float ahead = gait.SwingSide == 0 ? 0 : (gait.SwingSide == (int)side ? -0.11f : 0.2f) * gait.Swing;   // arms swing against the legs
                rig.Arm(s, Root.TransformPoint(new Vector3(side * 0.27f, rig.HipHeight - 0.03f + breathe * 0.008f, 0.07f + ahead)), new Vector3(side * 0.4f, -0.2f, -1));
            }
        }

        // ---------------------------------------------------------------- on the stool
        void SitPose(Fighter f, float dt)
        {
            sit = Mathf.MoveTowards(sit, 1f, dt * 1.3f);
            float u = Ease(sit), tired = 1f - f.Stamina / 100f, hurt = Mathf.Clamp01((60f - f.Health) / 40f), t = Time.time + rhythm;
            float heave = Mathf.Sin(lungs + rhythm) * (1.45f + tired * 2.5f) * (1 - .8f * Drink);   // blowing hard after a tough round
            float lean = Mathf.Sin(u * Mathf.PI) * 20f + u * (9f + hurt * 14f) - Drink * 9f;   // forward over the feet to sit, then as upright as they can manage
            rig.ResetPose();
            hips.position = Root.TransformPoint(new Vector3(0, Mathf.Lerp(rig.HipHeight - 0.045f, Corners.StoolTop + 0.11f, u), -0.04f * u));
            rig.Turn("Hips", -3f * u, 0, 0); rig.Turn("Spine", lean + heave, 0, 0);
            rig.Turn("Head", 3f + u * hurt * 20f - Drink * 24f + Swallow * 6f, (IsPlayer ? 1 : -1) * (11f + Mathf.Sin(t * 0.7f) * 5f) * (1f - Drink * .65f), -Swallow * 2f);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                rig.Leg(s, Root.TransformPoint(new Vector3(side * Mathf.Lerp(0.14f, 0.24f, u), rig.AnkleHeight, Mathf.Lerp(-side * 0.08f, 0.4f, u))), new Vector3(side * 0.45f, 0.3f, 1f));
                rig.Sole(s, 0, Root.eulerAngles.y + side * 14f);
                var glove = Vector3.Lerp(new Vector3(side * 0.28f, rig.HipHeight - 0.03f, 0.08f), new Vector3(side * 0.17f, Corners.StoolTop + 0.25f, 0.27f), u);   // to rest on their thighs
                rig.Arm(s, Root.TransformPoint(glove), new Vector3(side * 0.8f, -0.3f, -0.6f));
            }
        }

        // ---------------------------------------------------------------- fighting
        void StandPose(FightEngine e, int who, Fighter f, FighterView foe, float dt)
        {
            bool hurt = f.Daze > 65f; float tired = 1f - f.Stamina / 100f, tempo = f.SpeedFactor;
            guard = Mathf.MoveTowards(guard, e.GuardActive(who) ? 1f : 0f, dt * 12f);
            ease = Mathf.MoveTowards(ease, Idle ? 1f : 0f, dt * 2.5f); salute = Mathf.MoveTowards(salute, Saluting ? 1f : 0f, dt * 2.5f);
            duck = Mathf.MoveTowards(duck, e.Time < f.DuckUntil ? 1f : 0f, dt * 9f);
            slip = Mathf.MoveTowards(slip, e.Time < f.SlipUntil ? f.SlipSide : Time.time < flinchUntil ? flinchSide * 0.6f : 0f, dt * 10f);
            snap = Vector2.Lerp(snap, Vector2.zero, dt * 7f); fold = Mathf.MoveTowards(fold, 0, dt * 2.4f);

            // ---- the punch being thrown: how far wound up (load) and how far out (strike) ----
            float load = 0, strike = 0, retract = 0; int hand = -1; float twist = 0;
            if (swing.on)
            {
                swing.t += dt; hand = Hand(swing.intent);
                float go = Mathf.Min(swing.windup, (swing.intent == Intent.Jab ? 0.09f : swing.intent == Intent.Cross ? 0.12f : 0.15f) * swing.tempo);
                float stay = 0.028f * swing.tempo, back = swing.t - swing.windup - stay;
                if (swing.t < swing.windup - go) load = Ease(swing.t / Mathf.Max(0.01f, swing.windup - go));
                else if (swing.t < swing.windup) { load = 1; strike = (swing.t - (swing.windup - go)) / go; strike = 1f - (1f - strike) * (1f - strike); }
                else if (back <= 0) strike = 1;
                else if (back < swing.recover) { retract = Ease(back / swing.recover); strike = 1f - retract; }
                else swing.on = false;
                float amount = Mathf.SmoothStep(0, 1, strike * 1.18f), coil = load * (1f - amount);
                switch (swing.intent)
                {
                    case Intent.Jab: twist = amount * 16f - coil * 6f; break;
                    case Intent.Cross: twist = amount * -55f + coil * 8f; break;
                    case Intent.HookLeft: twist = amount * 40f - coil * 28f; break;
                    case Intent.HookRight: twist = amount * -60f + coil * 25f; break;
                    case Intent.Uppercut: twist = amount * -38f + coil * 12f; break;
                }
            }
            float gapNow = foe != null ? Vector3.Distance(Root.position, foe.Root.position)
                : swing.on ? Vector3.Dot(swing.target - Root.position, Root.forward) + .38f : .96f;
            lunge = hand >= 0 ? Mathf.Clamp(gapNow - 0.98f * f.Body.ReachK, 0f, 0.42f) * strike : Mathf.MoveTowards(lunge, 0, dt * 2f);   // shorter arms have to go with the punch sooner
            float dip = swing.on && swing.intent == Intent.Uppercut ? load * (1f - strike) * 0.45f : 0f;
            // the rear foot pivots on its ball behind a right hand, the lead foot behind a left hook
            float pivotR = swing.on && (swing.intent == Intent.Cross || swing.intent == Intent.HookRight) ? strike : 0f;
            float pivotL = swing.on && swing.intent == Intent.HookLeft ? strike : 0f;

            // ---- feet first: the rest of the body rides on them ----
            var c = Carry(f, tired, hurt); wide = c.Wide;
            bool showing = e.Time < f.TauntUntil;
            if (showing && taunt <= 0f) { tauntT = 0; tauntKind = f.TauntKind; }
            taunt = Mathf.MoveTowards(taunt, showing ? 1f : 0f, dt * (showing ? 6f : 5f)); if (taunt > 0f) tauntT += dt;
            var show = Business[(int)f.Stats.Style][Mathf.Abs(tauntKind) % 3]; float act = Ease(taunt);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float spread = Mathf.Lerp(0.2f, 0.14f, speed / 2f) - 0.05f * hold;
            gait.Update(dt, Root, Lead(spread) + new Vector3(0, 0, lunge * 0.8f), Rear(spread), 12f, 42f, velocity,
                Mathf.Clamp(0.2f - 0.03f * speed, 0.14f, 0.2f) * tempo * Mathf.Lerp(1.2f, 0.85f, c.Light), Mathf.Lerp(0.055f, 0.03f, c.Light) * K);   // light feet skim; heavy ones are picked up and put down

            // ---- body ----
            float t = Time.time + rhythm;
            beat += dt / tempo;   // the bounce quickens and slows with the fighter: counted up, so a change of pace never jumps
            // up on the toes: out of range and unhurried a dancer bounces, and it dies away in the pocket, in a clinch and behind a punch
            hop += dt / tempo * c.Rate * 6.2832f;
            float spring = Mathf.Sin(hop + rhythm), rise = Mathf.Max(0f, spring);
            float alive = (1f - hold) * (1f - ease) * (1f - Mathf.Max(strike, load) * 0.7f) * Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(0.95f, 1.45f, gapNow));
            float bounce = c.Bounce * spring * alive + (speed > 0.4f ? gait.Swing * 0.018f - 0.008f : 0f) + Mathf.Clamp01((speed - 1.6f) / 1.2f) * 0.02f;   // and a quick step is a little hop
            float rock = c.Light * alive * Mathf.Sin(hop * 0.5f + rhythm) * 0.018f;   // weight rocking from the front foot to the back
            float heave = Mathf.Sin(lungs + rhythm) * (.37f + .85f * tired);
            float near = 1f - Mathf.InverseLerp(1.3f, 2.2f, gapNow);   // the closer they are, the more a head has to move
            float sway = Mathf.Sin(beat * 3.8f + rhythm) * (1 - hold) * (1 - strike) * (1 - guard) * (1 - ease) * (0.6f + c.Weave * (0.5f + 1.7f * near));
            float under = c.Weave > 0.8f ? (1f - Mathf.Abs(Mathf.Sin(beat * 3.8f + rhythm))) * near * (1 - hold) * (1 - guard) * (1 - ease) * 0.035f : 0f;   // a swarmer's head goes under as it crosses, in a U
            float drive = (hand == 1 ? -.05f : .035f) * strike;   // blowing hard
            var wobble = hurt ? new Vector3(Mathf.Sin(t * 3.1f) * 0.07f, 0, Mathf.Sin(t * 2.3f) * 0.05f) : Vector3.zero;
            float down = duck + dip, struggle = Mathf.Sin(t * 5.3f) * hold;
            float room = Mathf.InverseLerp(FightEngine.MinGap, FightEngine.MinGap + 0.5f, gapNow);   // chest to chest there is nowhere to bend forward: sink on the knees, hips back
            // showboating moves the whole body: a shimmy with the hands down, a lean back to call them on, a nod behind a tapped chin
            float shimmy = 0, showLean = 0, showNod = 0, showHip = 0;
            if (taunt > 0f) switch (show)
            {
                case Show.HandsDown: shimmy = Mathf.Sin(tauntT * 13f) * 9f; showLean = 5f; showNod = -9f; showHip = Mathf.Sin(tauntT * 6.5f) * 0.03f; break;
                case Show.Shuffle: showNod = -4f; break;
                case Show.Bolo: shimmy = Mathf.Sin(tauntT * 9.7f) * 11f; showLean = -3f; break;
                case Show.ComeOn: showLean = -7f; showNod = -6f + Mathf.Sin(tauntT * 12.6f) * 4f; break;
                case Show.Bang: showLean = 4f; showNod = -10f * Mathf.SmoothStep(0, 1, (tauntT - 0.55f) / 0.3f); break;
                default: showLean = 6f; showNod = -7f; break;
            }
            var hipLocal = new Vector3(0, rig.HipHeight, 0) + K * new Vector3(drive + sway * .024f + slip * 0.11f - gait.SwingSide * 0.025f * gait.Swing + struggle * 0.02f + showHip * act, -0.065f + bounce - under - c.Crouch * (1f - 0.8f * act) + c.Toes * 0.018f - down * Mathf.Lerp(0.31f, 0.27f, room) - Mathf.Abs(slip) * 0.05f - (hurt ? 0.05f : 0f) - speed * 0.012f - 0.035f * hold, -down * Mathf.Lerp(0.16f, 0.06f, room) + lunge + .032f * strike + 0.02f * hold - load * (1 - strike) * .026f + (c.Back + rock) * (1f - hold) * (1f - ease)) + wobble;
            yaw = Mathf.Lerp(yaw, Mathf.Lerp(c.Blade + twist, 8f, hold) * (1f - 0.8f * ease), dt * 30f);

            rig.ResetPose();
            hips.position = Root.TransformPoint(hipLocal);
            rig.Turn("Hips", down * 8f, yaw * 0.64f, -slip * 7f - sway * 1.8f);
            rig.Turn("Spine", Mathf.Lerp(11f + c.Lean * (1f - ease) * (1f - act) + showLean * act + down * Mathf.Lerp(15f, 30f, room) + fold * 26f + heave * 2.5f + strike * (swing.body && swing.on ? 22f : 6f), 21f + struggle * 3f, hold), yaw + shimmy * act, Mathf.Lerp(-slip * 24f + sway * 1.65f + (hurt ? Mathf.Sin(t * 2.3f) * 8f : 0f), -9f + struggle * 2f, hold));
            rig.Turn("Head", 8f + showNod * act + snap.x + heave * 1.8f + down * 4f + fold * 8f + strike * 6f + (hurt ? -8f : 0f) - hold * 2f - salute * 8f, yaw * 0.12f - hold * 14f - sway * 2.5f - shimmy * act * 0.5f, -slip * 12f + snap.y);

            // ---- legs ----
            for (int s = 0; s < 2; s++)
            {
                float heel = s == 0 ? pivotL : pivotR;
                float footYaw = gait.Feet[s].yaw;
                float pivotYaw = footYaw + heel * (s == 0 ? 26f : -31f);
                // nobody boxes flat-footed: the rear heel rides off the canvas, both come up with the bounce, and a stepping foot trails its toes
                float raise = ((s == 1 ? 15f : 5f) + rise * alive * 9f) * c.Toes * (1f - ease);
                if (gait.Feet[s].moving) raise += Mathf.Sin(Mathf.PI * gait.Feet[s].t) * 12f * (0.4f + c.Light);
                float pitch = Mathf.Max(heel * 22f, raise);
                var planted = gait.Feet[s].pos;
                planted.y += c.Light * alive * Mathf.Max(0f, Mathf.Sin(hop + rhythm + s * Mathf.PI)) * 0.012f * K;   // dancing: each foot in turn just clears the canvas
                if (taunt > 0f && show == Show.Shuffle)
                {   // the shuffle: the feet scissor past each other, faster than anyone can punch
                    float go = Mathf.Cos(tauntT * 26f) * (s == 0 ? 1f : -1f) * Mathf.SmoothStep(1f, 0f, (tauntT - 1.05f) / 0.25f);
                    var dance = Root.TransformPoint(new Vector3((s == 0 ? -0.15f : 0.17f) * K, 0, go * 0.17f * K)); dance.y = rig.AnkleHeight + Mathf.Abs(Mathf.Sin(tauntT * 26f)) * 0.035f * K;
                    planted = Vector3.Lerp(planted, dance, act); footYaw = Mathf.LerpAngle(footYaw, Root.eulerAngles.y + (s == 0 ? 8f : 24f), act); pivotYaw = footYaw; pitch = Mathf.Lerp(pitch, 14f, act);
                }
                var toe = new Vector3(0, -rig.AnkleHeight, .14f * K);
                var pivot = Quaternion.Euler(0, footYaw, 0) * toe - Quaternion.Euler(pitch, pivotYaw, 0) * toe;
                rig.Leg(s, planted + pivot, new Vector3(s == 0 ? -0.25f : 0.35f, 0, 1));
                rig.Sole(s, pitch, pivotYaw);
            }

            // ---- hands ----
            var fwd = Root.forward; var right = Root.right; var up = Vector3.up; var face = HeadPoint;
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                // each style holds its hands its own way; out of range a schooled out-boxer lets the lead hand hang and brings it up as they close
                float schooled = Mathf.InverseLerp(35f, 85f, f.Stats.Technique), far = Mathf.InverseLerp(1.25f, 1.75f, gapNow) * (1f - tired);
                Vector3 g;   // forward, out to the side, below the eyes
                switch (f.Stats.Style)
                {
                    case Style.Boxer: g = s == 0 ? new Vector3(.27f, .13f, .197f + .13f * far * schooled) : new Vector3(.12f, .126f, .11f + .04f * far * schooled); break;
                    case Style.Swarmer: g = s == 0 ? new Vector3(.18f, .1f, .105f) : new Vector3(.125f, .1f, .085f); break;   // peek-a-boo: both gloves high by the cheeks
                    case Style.Puncher: g = s == 0 ? new Vector3(.23f, .16f, .19f) : new Vector3(.11f, .15f, .135f); break;   // wider and lower, ready to swing
                    default: g = s == 0 ? new Vector3(.17f, -.03f, .36f - .12f * near) : new Vector3(.1f, .1f, .075f); break;   // behind the shoulder: lead arm across the body, rear glove on the chin
                }
                var relaxed = face + K * (fwd * g.x + right * side * g.y - up * g.z);
                if (hand >= 0 && hand != s) relaxed += up * (.055f * strike) - fwd * (.024f * strike);
                if (FirstPerson) relaxed = face + fwd * .36f + right * side * .21f - up * .185f;
                var tight = face + K * (fwd * (s == 0 ? 0.19f : 0.16f) + right * side * 0.07f - up * 0.015f);
                if (FirstPerson) tight = face + fwd * 0.27f + right * side * 0.1f - up * 0.06f;
                float closed = Mathf.Max(guard, duck);   // the hands come home with a duck
                var rest = Vector3.Lerp(relaxed, tight, closed);
                rest += up * (Mathf.Sin((beat + rhythm) * 5f + s) * 0.012f - tired * 0.09f * (1f - closed)) + right * Mathf.Sin(t * 3.3f + s * 2f) * 0.008f;   // tired hands drop
                if (hurt) rest -= up * 0.16f - right * side * 0.05f;
                var pole = new Vector3(side * (0.35f - 0.25f * closed), -1f, 0.1f);

                var goal = rest;
                if (hand == s && swing.on)
                {
                    var target = swing.target;
                    Vector3 cocked;
                    switch (swing.intent)
                    {
                        case Intent.Jab: case Intent.Cross:
                            cocked = rest - fwd * (IsPlayer ? 0.03f : 0.11f) + up * 0.01f;
                            goal = strike > 0 ? Vector3.Lerp(cocked, target, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = new Vector3(side * 0.45f, -1f, 0);
                            break;
                        case Intent.HookLeft: case Intent.HookRight:
                            cocked = rest + right * side * (IsPlayer ? 0.08f : 0.24f) - fwd * 0.04f;
                            goal = strike > 0 ? Bezier(cocked, target + right * side * 0.5f - fwd * 0.12f, target, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = Vector3.Lerp(pole, new Vector3(side, 0.25f, 0), Mathf.Max(load, strike));
                            break;
                        default:
                            cocked = rest - up * (IsPlayer ? 0.18f : 0.34f) - fwd * 0.02f;
                            goal = strike > 0 ? Bezier(cocked, target - up * 0.42f - fwd * 0.18f, target - up * 0.02f, strike) : Vector3.Lerp(rest, cocked, load);
                            pole = new Vector3(side * 0.3f, -1f, -0.3f);
                            break;
                    }
                }
                if (hand == s && retract > 0)
                {
                    // Return along the inside line. In particular, never wind a hook up a second time.
                    goal = Vector3.Lerp(swing.target, rest, retract) - up * (.025f * Mathf.Sin(retract * Mathf.PI));
                    pole = Vector3.Lerp(pole, new Vector3(side * .35f, -1, .1f), retract);
                }
                if (ease > 0)
                {   // no fight yet: hands by their sides, and a boxer being introduced lifts a glove to the house
                    var low = Root.position + up * (rig.HipHeight - 0.08f + heave * .018f) + fwd * .18f + right * side * .285f;
                    var elbow = new Vector3(side * 0.3f, 0f, -1f);
                    if (s == 1) { low = Vector3.Lerp(low, face + up * 0.17f + right * 0.36f + fwd * 0.12f, Ease(salute)); elbow = Vector3.Lerp(elbow, new Vector3(0.6f, -1f, 0f), salute); }   // elbow bent and low: an arm straight up folds the armpit in
                    goal = Vector3.Lerp(goal, low, Ease(ease)); pole = Vector3.Lerp(pole, elbow, ease);
                }
                if (hold > 0.01f && foe != null)
                {   // wrapped round the other fighter: one arm over theirs, one under, gloves at their back, elbows out and bent
                    var wrap = foe.ChestPoint + right * side * 0.15f + fwd * 0.04f + up * (s == 0 ? 0.08f : -0.17f) + right * struggle * 0.02f;
                    goal = Vector3.Lerp(goal, wrap, hold); pole = Vector3.Lerp(pole, new Vector3(side, s == 0 ? 0.15f : -0.45f, -0.25f), hold);
                }
                if (taunt > 0f)
                {   // the business itself
                    Vector3 to, bend; var chest = ChestPoint; float turns = tauntT * 6.2832f;
                    var low = Root.position + up * (rig.HipHeight - 0.1f * K) + K * (right * side * 0.29f + fwd * 0.17f);   // hanging beside the thigh
                    switch (show)
                    {
                        case Show.Shuffle: to = chest + K * (fwd * .22f + right * side * .21f - up * (.1f - Mathf.Sin(turns * 2.1f + s * 3.1f) * 0.03f)); bend = new Vector3(side * .7f, -.8f, -.2f); break;
                        case Show.Bolo:   // the rear glove windmills while the lead one measures them
                            if (s == 1) { float a = tauntT * 11.5f; to = Root.position + up * (rig.HipHeight + 0.4f * K) + K * (right * 0.34f + (fwd * Mathf.Cos(a) + up * Mathf.Sin(a)) * 0.3f); bend = new Vector3(1f, -.2f, -.3f); }
                            else { to = face + K * (fwd * .42f - right * .08f - up * .12f); bend = new Vector3(-.5f, -1f, 0); }
                            break;
                        case Show.ComeOn: to = chest + K * (right * side * .36f + fwd * (.27f - .11f * Mathf.Max(0f, Mathf.Sin(turns * 2f))) + up * .03f); bend = new Vector3(side * .8f, -.6f, 0); break;
                        case Show.Bang: to = chest + K * (fwd * .3f + right * side * (.06f + .13f * Mathf.Max(0f, Mathf.Cos(turns * 2.2f))) + up * .02f); bend = new Vector3(side, -.4f, 0); break;
                        case Show.Chin:   // "hit me here"
                            if (s == 0) { to = face + K * (fwd * (.1f + .035f * Mathf.Max(0f, Mathf.Sin(turns * 2.4f))) - up * .095f - right * .015f); bend = new Vector3(-.9f, -.5f, 0); }
                            else { to = low; bend = new Vector3(.5f, -.3f, -.8f); }
                            break;
                        default: to = low + right * (side * Mathf.Sin(turns * 1.1f) * 0.02f); bend = new Vector3(side * .5f, -.3f, -.8f); break;   // hands down, chin out
                    }
                    goal = Vector3.Lerp(goal, to, act); pole = Vector3.Lerp(pole, bend, act);
                }
                if (foe != null && foe.FirstPerson)
                {   // hold the glove off their lens, or they see inside it
                    var back = Root.position - foe.Root.position; back.y = 0; back.Normalize();
                    var eye = foe.HeadPoint + back * 0.08f; var off = goal - eye; float ahead = Vector3.Dot(off, back); var across = off - back * ahead;
                    float inside = 0.23f * 0.23f - across.sqrMagnitude;
                    if (inside > 0 && ahead < Mathf.Sqrt(inside)) goal = eye + across + back * Mathf.Sqrt(inside);
                }
                rig.Arm(s, goal, pole);
            }
        }
    }
}
