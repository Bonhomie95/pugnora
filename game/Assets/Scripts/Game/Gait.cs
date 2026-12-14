using UnityEngine;

namespace Pugnora.Game
{
    /// Two feet that stay exactly where they are put until they step. Used by the boxers and the referee.
    public sealed class Gait
    {
        public struct Foot { public Vector3 pos, from; public float yaw, fromYaw, t, dur; public bool moving; }
        public readonly Foot[] Feet = new Foot[2];
        int last = 1;

        /// How far through its swing the airborne foot is (0 when both are down), and which side it is (-1 left, 1 right).
        public float Swing { get; private set; }
        public int SwingSide { get; private set; }

        public void Plant(Transform root, Vector3 left, Vector3 right, float yawL, float yawR)
        {
            for (int s = 0; s < 2; s++)
            {
                var p = root.TransformPoint(s == 0 ? left : right); p.y = s == 0 ? left.y : right.y;
                Feet[s] = new Foot { pos = p, yaw = root.eulerAngles.y + (s == 0 ? yawL : yawR) };
            }
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// left/right: where each ankle belongs in the root's space. stepTime: seconds a step takes; lift: how high it goes.
        public void Update(float dt, Transform root, Vector3 left, Vector3 right, float yawL, float yawR, Vector3 velocity, float stepTime, float lift)
        {
            var v = Flat(velocity); float speed = v.magnitude; var dir = speed > 0.3f ? v / speed : Vector3.zero;
            Swing = 0; SwingSide = 0;
            for (int s = 0; s < 2; s++)
            {
                var ideal = root.TransformPoint(s == 0 ? left : right); float ankle = s == 0 ? left.y : right.y;
                if (Flat(ideal - Feet[s].pos).magnitude > 1.2f) { Plant(root, left, right, yawL, yawR); return; }   // moved by the engine, not by walking
                ref var f = ref Feet[s];
                if (!f.moving) { f.pos.y = ankle; continue; }
                f.t += dt / f.dur;
                if (f.t > 0.97f) f.t = 1f;   // or a step that ends a hair short lands a frame late, sliding along the floor
                var land = ideal + v * (f.dur * 0.5f);   // ahead of where it belongs, so the body passes over it
                f.pos = Vector3.Lerp(f.from, land, Ease(f.t)); f.pos.y = ankle + Mathf.Sin(Mathf.PI * Mathf.Clamp01(f.t)) * lift;
                f.yaw = Mathf.LerpAngle(f.fromYaw, root.eulerAngles.y + (s == 0 ? yawL : yawR), Ease(f.t));
                if (f.t >= 1f) { f.moving = false; f.pos.y = ankle; }
                else { Swing = Mathf.Sin(Mathf.PI * f.t); SwingSide = s == 0 ? -1 : 1; }
            }

            int pick = -1; float best = 0;
            for (int s = 0; s < 2; s++)
            {
                if (Feet[s].moving) continue;
                var ideal = root.TransformPoint(s == 0 ? left : right);
                var off = Flat(ideal - Feet[s].pos); float far = off.magnitude;
                float lag = speed > 0.3f ? Vector3.Dot(off, dir) : far;
                float turn = Mathf.Abs(Mathf.DeltaAngle(Feet[s].yaw, root.eulerAngles.y + (s == 0 ? yawL : yawR)));
                var other = Feet[1 - s];
                if (other.moving && other.t < 0.55f && far < 0.3f) continue;   // one foot at a time, unless this one is being left behind
                if (lag < (speed > 0.3f ? 0.05f : 0.11f) && far < 0.27f && turn < 45f) continue;
                bool leads = Vector3.Dot(Flat(ideal - root.position), dir) > 0;   // the foot nearer where you are going moves first
                float score = Mathf.Max(lag, far * 0.7f) + (leads ? 0.06f : 0) + (s != last ? 0.04f : 0) + turn * 0.001f;
                if (score > best) { best = score; pick = s; }
            }
            if (pick < 0) return;
            ref var step = ref Feet[pick];
            step.moving = true; step.t = 0; step.dur = stepTime; step.from = step.pos; step.fromYaw = step.yaw; last = pick;
        }
    }
}
