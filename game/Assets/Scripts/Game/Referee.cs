using Pugnora.Sim;
using UnityEngine;

namespace Pugnora.Game
{
    /// The third man. He keeps out of the way and out of the picture, counts over a fallen boxer, parts clinches,
    /// calls box and waves it off, and holds up the winner's arm. View only: he reads the fight every frame and never touches it.
    public sealed class Referee
    {
        const float Edge = 3.1f, Watch = 1.75f, Speed = 2.7f;   // how near the ropes; metres from the boxers' midpoint; top speed
        public readonly Transform Root;
        readonly FootShadows shadows;
        readonly BoxerRig rig; readonly Gait gait = new Gait();
        readonly Transform hips, spine, head;
        public Vector3 HeadPoint => head.position;
        Vector3 away = Vector3.back, offset, lastPos, velocity;
        float reach, boxT, waveT, bend, lift; bool placed; Phase was;

        public Referee()
        {
            rig = new BoxerRig(new Look { Skin = 1, Hair = 2, HairColor = 7 }, "Referee", "REF");
            shadows = new FootShadows(rig);
            Root = rig.Holder.transform; hips = rig.Joint("Hips"); spine = rig.Joint("Spine"); head = rig.Joint("Head");
        }

        public void Dispose() => rig.Dispose();
        /// A new bout or round: he starts where he belongs.
        public void Snap() { placed = false; boxT = waveT = reach = lift = 0; away = Vector3.back; }   // nor does he remember last bout's side

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static Vector3 Inside(Vector3 p) => new Vector3(Mathf.Clamp(p.x, -Edge, Edge), 0, Mathf.Clamp(p.z, -Edge, Edge));
        static float Outside(Vector3 p) => Mathf.Max(0, Mathf.Abs(p.x) - Edge) + Mathf.Max(0, Mathf.Abs(p.z) - Edge);

        /// Of two mirrored directions from a point: the one with ring room and not between the lens and the action, keeping to the last one.
        Vector3 Pick(Vector3 from, Vector3 dir, float dist, Vector3 lens)
        {
            var toLens = Flat(lens - from).normalized;
            float Cost(Vector3 d) => Outside(from + d * dist) * 4f + Mathf.Max(0, Vector3.Dot(d, toLens)) * 2.5f - 0.5f * Vector3.Dot(d, away);
            return Cost(dir) <= Cost(-dir) ? dir : -dir;
        }

        /// How far a spot is from a boxer, standing or stretched out between their feet and their head.
        static float Off(Vector3 p, FighterView v)
        {
            var feet = Flat(v.Root.position); var body = Flat(v.HeadPoint) - feet; p = Flat(p) - feet;
            return (p - body * (body.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p, body) / body.sqrMagnitude) : 0f)).magnitude;
        }

        Vector3 KeepClear(Vector3 p, Vector3 boxer, float room)
        {
            var d = Flat(p - boxer);
            return d.magnitude >= room ? p : Flat(boxer) + (d.sqrMagnitude > 1e-4f ? d.normalized : away) * room;
        }

        /// podium: once the result page is up, the way the winner is being looked at from; zero until then.
        public void Tick(FightEngine e, FighterView a, FighterView b, Vector3 lens, float dt, Vector3 podium = default)
        {
            var pa = a.Root.position; var pb = b.Root.position; var mid = Flat(pa + pb) * 0.5f;
            var line = Flat(pb - pa); line = line.sqrMagnitude > 1e-4f ? line.normalized : Vector3.right;
            var across = Vector3.Cross(Vector3.up, line);

            bool stopped = e.Phase == Phase.Over && e.Result != null && (e.Result.Method == Method.KO || e.Result.Method == Method.TKO);
            int down = e.F[0].Down ? 0 : e.F[1].Down ? 1 : -1;
            int won = podium.sqrMagnitude > 0.5f && e.Result != null ? e.Result.Winner : -1;   // the cards are up: his place is at the winner's shoulder
            var star = won < 0 ? null : won == 0 ? a : b; var beaten = won == 0 ? b : a;
            var fallen = star != null || down < 0 || !(e.Phase == Phase.Counting || stopped) ? null : down == 0 ? a : b;
            float clinch = e.Phase == Phase.Fighting ? e.F[0].ClinchUntil - e.Time : 0f;
            if ((was == Phase.Counting && e.Phase == Phase.Fighting) || (clinch <= 0 && reach > 0.5f && e.Phase == Phase.Fighting)) boxT = 0.9f;
            if (stopped && was != Phase.Over) waveT = 2.8f;
            was = e.Phase;
            boxT = Mathf.Max(0, boxT - dt); waveT = star != null ? 0 : Mathf.Max(0, waveT - dt);
            reach = Mathf.MoveTowards(reach, clinch > 0 && clinch < 1.1f ? 1f : 0f, dt * 4f);

            // where to be
            Vector3 focus = mid, look = mid, want; bool close;
            if (star != null)
            {   // beside the winner and a touch behind, facing the lens: on the right of the picture where there is most room, unless the ropes or the loser have that spot
                focus = Flat(star.Root.position); close = true;
                var open = Vector3.Cross(Vector3.up, -podium); var here = Flat(Root.position - focus).normalized;
                Vector3 Spot(Vector3 d) => focus + d * 0.72f - podium * 0.12f;
                float Cost(Vector3 d) => Outside(Spot(d)) * 4f + Mathf.Max(0, 0.8f - Off(Spot(d), beaten)) * 3f - 0.4f * Vector3.Dot(d, open) - (placed ? 0.5f * Vector3.Dot(d, here) : 0f);
                want = Spot(Cost(open) <= Cost(-open) ? open : -open);
                look = (Inside(want) - Flat(Root.position)).magnitude > 0.35f && placed ? want : focus + podium * 4f;   // he looks where he is going, then at the cameras
            }
            else if (fallen != null)
            {   // beside the fallen boxer's chest, looking them in the eye
                focus = Flat(fallen.ChestPoint); look = Flat(fallen.HeadPoint); close = true;
                var aside = Vector3.Dot(fallen.Root.right, Flat(lens - focus)) > 0 ? -fallen.Root.right : fallen.Root.right;   // off the sightline
                var front = focus + fallen.Root.forward * 0.95f + aside * (fallen.Waiting ? 0.2f : 0.45f);   // square to them once they are up, to look at them
                want = e.F[down].Rising && Outside(front) <= 0 ? front   // as they climb, he steps round in front to look them over, ropes allowing
                    : focus + Pick(focus, fallen.Root.right, 0.95f, lens) * 0.95f + fallen.Root.forward * 0.45f;   // a step toward the feet, so he can be seen from the canvas
            }
            else
            {
                float dist = clinch > 0 ? 0.62f : boxT > 0 ? 0.95f : Watch; close = dist < 1f;
                want = focus + Pick(focus, across, dist, lens) * dist;
                if (!close && a.FirstPerson) want -= line * 0.7f;   // level with your shoulder: out of your own eyes until he is needed
            }
            var off = want - focus;
            if (!placed || (off - offset).magnitude > (close ? 0.1f : 0.35f)) offset = off;   // no fidgeting over small moves
            away = offset.normalized;
            var goal = Inside(focus + offset);

            // walk there, round the boxers and never through them
            float room = close ? 0.45f : 0.95f;
            if (!placed) Root.position = goal;
            else if (star != null)
            {   // over to the winner at a walk and in a straight line, stepping round whoever lies or stands in the way: circling as he does in a fight would pin him against them
                var body = Flat(beaten.Root.position + beaten.HeadPoint) * 0.5f; var at = Flat(Root.position); var path = goal - at; float left = path.magnitude; var aim = goal;
                float girth = Mathf.Min(Flat(beaten.HeadPoint - beaten.Root.position).magnitude * 0.5f + 0.45f, (goal - body).magnitude - 0.05f);   // never so wide that his own place is inside it
                if (left > 1e-3f && girth > 0.1f)
                {
                    path /= left; float along = Vector3.Dot(body - at, path); var gap = body - at - path * along;
                    var round = (gap.sqrMagnitude > 1e-6f ? gap.normalized : Vector3.Cross(Vector3.up, path)) * (girth * 1.1f);
                    if (along > 0 && along < left && gap.magnitude < girth) aim = Outside(body - round) > 0 ? body + round : body - round;   // round the side his path already favours, unless the ropes are there
                }
                Root.position = KeepClear(Vector3.MoveTowards(at, Inside(aim), 1.6f * dt), focus, 0.5f);
            }
            else
            {
                var now = Flat(Root.position - focus); var to = Flat(goal - focus);
                float r = now.magnitude, step = Speed * dt;
                float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(now.z, now.x) * Mathf.Rad2Deg, Mathf.Atan2(to.z, to.x) * Mathf.Rad2Deg, step / Mathf.Max(0.8f, r) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                var p = focus + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Mathf.MoveTowards(r, to.magnitude, step);
                if (fallen == null) p = KeepClear(KeepClear(p, pa, room), pb, room);
                if (fallen != null) p = KeepClear(p, Flat(fallen.HeadPoint), fallen.Waiting ? 0.95f : 1.15f);   // gives way to someone coming up off the canvas, and stays where they can see him
                Root.position = Vector3.MoveTowards(Root.position, Inside(p), Speed * 1.4f * dt);
            }
            var face = Flat(look - Root.position);
            if (face.sqrMagnitude > 0.01f) Root.rotation = placed ? Quaternion.Slerp(Root.rotation, Quaternion.LookRotation(face), dt * 8f) : Quaternion.LookRotation(face);
            if (!placed) { lastPos = Root.position; velocity = Vector3.zero; bend = 0.25f; gait.Plant(Root, Ankle(-1), Ankle(1), -10f, 10f); placed = true; }
            if (dt > 0) velocity = Vector3.Lerp(velocity, (Root.position - lastPos) / dt, dt * 12f);
            lastPos = Root.position;
            float speed = Flat(velocity).magnitude;
            gait.Update(dt, Root, Ankle(-1), Ankle(1), -10f, 10f, velocity, Mathf.Clamp(0.34f - 0.05f * speed, 0.2f, 0.34f), 0.06f);

            // body
            bend = Mathf.MoveTowards(bend, fallen != null && !stopped ? 1f : clinch > 0 ? 0.6f : 0.25f, dt * 3f);
            float breathe = Mathf.Sin(Time.time * 2.1f);
            rig.ResetPose();
            hips.position = Root.TransformPoint(new Vector3(-gait.SwingSide * 0.02f * gait.Swing, rig.HipHeight - 0.03f - bend * 0.14f + gait.Swing * 0.018f, -bend * 0.06f));
            rig.Turn("Hips", bend * 6f, 0, 0);
            rig.Turn("Spine", 3f + bend * 24f + breathe, 0, 0);
            float nod = 2f + bend * 8f;
            if (fallen != null && !stopped)
            {   // counting over someone, his eyes are on them
                var to = fallen.HeadPoint - (Root.position + Vector3.up * (rig.HipHeight + 0.6f));
                nod = Mathf.Lerp(nod, Mathf.Clamp(Mathf.Atan2(-to.y, Flat(to).magnitude) * Mathf.Rad2Deg, 0f, 45f), bend);
            }
            float beat = fallen == null ? 0 : fallen.Down ? e.F[down].DownCount % 1f : 0;
            float call = fallen != null && e.F[down].DownCount >= 1 ? Mathf.Exp(-beat * 5f) : Mathf.Clamp01(boxT * 1.4f);
            rig.Turn("Head", nod + call * 4f, 0, 0);
            rig.Express(dt, .06f + .82f * call, bend * .35f, 0, 0, star != null ? lens : fallen?.HeadPoint ?? (a.HeadPoint + b.HeadPoint) / 2);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                rig.Leg(s, gait.Feet[s].pos, new Vector3(side * 0.18f, 0, 1));
                rig.Sole(s, 0, gait.Feet[s].yaw);
            }

            shadows.Pose();
            // hands
            var fwd = Root.forward; var right = Root.right; var up = Vector3.up;
            var chest = Root.position + up * (rig.HipHeight + 0.32f - bend * 0.2f);
            var leftOne = Vector3.Dot(pa - pb, right) < 0 ? a : b;
            lift = Mathf.MoveTowards(lift, star != null && Flat(goal - Root.position).magnitude < 0.2f ? 1f : 0f, dt * 2.2f);
            int holding = lift <= 0 ? -1 : Vector3.Dot(focus - Root.position, right) > 0 ? 1 : 0;   // the hand on the winner's side
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                var hand = Root.TransformPoint(new Vector3(side * 0.25f, rig.HipHeight - bend * 0.12f, 0.12f + bend * 0.14f));
                var pole = new Vector3(side * 0.5f, -0.25f, -1f);
                if (fallen != null && !stopped && s == 1)
                {   // the count: the arm swings up and out, clear of his face, and chops down over the boxer on every number
                    float high = Mathf.SmoothStep(0, 1, (beat - .1f) / .57f) * Mathf.SmoothStep(1, 0, (beat - .71f) / .29f);
                    hand = chest + Vector3.Lerp(fwd * 0.55f + right * 0.1f - up * 0.2f, fwd * 0.2f + right * 0.55f + up * 0.45f, high);
                    pole = new Vector3(0.7f, -0.5f, 0);
                }
                if (fallen != null && !stopped && s == 0 && fallen.Waiting)
                {   // the other hand takes a glove to see they can still hold it up
                    var glove = fallen.Fist(Vector3.Dot(fallen.Fist(0) - fallen.Fist(1), right) < 0 ? 0 : 1);
                    hand = glove - (glove - chest).normalized * 0.09f; pole = new Vector3(-0.7f, -0.6f, 0);
                }
                if (reach > 0)
                {   // hands in between, on each boxer's shoulder
                    var boxer = (s == 0) == (leftOne == a) ? a : b;
                    var shoulder = boxer.ChestPoint + up * 0.1f + Flat(Root.position - boxer.Root.position).normalized * 0.2f;
                    hand = Vector3.Lerp(hand, shoulder, reach); pole = Vector3.Lerp(pole, new Vector3(side, -0.3f, 0), reach);
                }
                if (boxT > 0)
                {   // "box": open hands brought together
                    float w = Mathf.Clamp01(Mathf.Min(boxT, 0.9f - boxT) * 6f);
                    hand = Vector3.Lerp(hand, chest + fwd * 0.34f - up * 0.08f + right * side * Mathf.Lerp(0.04f, 0.4f, boxT / 0.9f), w);
                }
                if (s == holding)
                {   // the winner's arm, held up by the wrist for the hall to see
                    var glove = star.Fist(Vector3.Dot(star.Fist(0) - star.Fist(1), Root.position - focus) > 0 ? 0 : 1);
                    var wrist = glove + (star.ChestPoint + up * 0.15f - glove).normalized * 0.13f; float w = Mathf.SmoothStep(0, 1, lift);
                    hand = Vector3.Lerp(hand, wrist - (wrist - chest).normalized * 0.07f, w); pole = Vector3.Lerp(pole, new Vector3(side * 0.5f, -1f, 0.25f), w);
                }
                if (waveT > 0)
                {   // waved off: arms crossing overhead
                    float w = Mathf.Clamp01(waveT * 4f);
                    hand = Vector3.Lerp(hand, chest + up * 0.5f + fwd * 0.16f + right * (side * 0.34f * Mathf.Cos(waveT * 9f)), w);
                    pole = Vector3.Lerp(pole, new Vector3(side, -0.2f, 0), w);
                }
                int count = fallen == null ? 0 : Mathf.FloorToInt(e.F[down].DownCount);
                bool counting = count > 0 && !stopped && (s == 1 || count > 5 && !fallen.Waiting);
                if (s == 0 && counting)
                {
                    hand = chest + fwd * .38f - right * .32f + up * .09f;
                    pole = new Vector3(-.6f,-1,0);
                }
                rig.Arm(s, hand, pole);
                rig.Fingers(s, counting ? Mathf.Clamp(count - (s == 1 ? 0 : 5), 0, 5) : s == holding && lift > 0.6f ? 0 : 5, 1f);
                if (counting)
                {
                    var wrist = rig.Joint(s == 0 ? "GloveL" : "GloveR");
                    var turn = Root.rotation * Quaternion.Euler(-151, s == 0 ? 76 : -76, 0) * rig.ModelRest(wrist.name);
                    wrist.rotation = Quaternion.Slerp(wrist.rotation, turn, s == 0 ? .95f : Mathf.SmoothStep(0, .92f, beat / .45f) * (1 - Mathf.SmoothStep(0, 1, (beat - .72f) / .25f)));
                }
            }
        }

        Vector3 Ankle(int side) => new Vector3(side * 0.14f, rig.AnkleHeight, -side * 0.04f);
    }
}
