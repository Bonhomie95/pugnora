using Pugnora.Sim;
using UnityEngine;

namespace Pugnora.Game
{
    /// The two corners. During a round each coach watches from the apron, forearms on the ropes. Between rounds there
    /// is a stool, and the coach gets down in front of their boxer with the water bottle, the ice bag or the swab.
    /// View only, like the referee: what the corner does for a fighter is the engine's business.
    public sealed class Corners
    {
        public static readonly Vector3[] Seat = { new Vector3(-2.75f, 0, -2.75f), new Vector3(2.75f, 0, 2.75f) };   // blue (you) and red
        public const float StandAt = 1.5f, CutAfter = 1f, StoolTop = 0.47f;   // stand this long before the bell; the walk back this long after it
        static readonly Color[] Team = { new Color(0.1f, 0.28f, 0.72f), new Color(0.72f, 0.1f, 0.12f) };

        /// The pictures have gone to the corner.
        public static bool Shot(FightEngine e) => e.Phase == Phase.Break && e.BreakLeft < e.Config.BreakSeconds - CutAfter;
        /// The stools are in.
        public static bool Resting(FightEngine e) => Shot(e) && e.BreakLeft > StandAt;

        sealed class Side
        {
            public BoxerRig rig; public Transform hips; public GameObject stool, bottle, ice, swab; public float t; public Vector3 reach;
        }
        readonly Side[] sides = new Side[2];

        public Corners()
        {
            var looks = new[] { new Look { Skin = 4, Hair = 0 }, new Look { Skin = 0, Hair = 2, HairColor = 1, Face = 2 } };
            for (int i = 0; i < 2; i++)
            {
                var s = sides[i] = new Side { rig = new BoxerRig(looks[i], "Coach" + i, "REF", Team[i]) };
                s.hips = s.rig.Joint("Hips");
                s.stool = Stool(i);
                s.bottle = Prop("Bottle" + i, new Color(0.82f, 0.9f, 1f), 0.7f, PrimitiveType.Cylinder, new Vector3(0.065f, 0.1f, 0.065f));
                Part(s.bottle, "Cap", Team[i], PrimitiveType.Cylinder, new Vector3(0, 1.15f, 0), new Vector3(0.6f, 0.16f, 0.6f));
                s.ice = Prop("Ice" + i, new Color(0.72f, 0.84f, 1f), 0.8f, PrimitiveType.Sphere, new Vector3(0.11f, 0.085f, 0.075f));
                s.swab = Prop("Swab" + i, Color.white, 0.1f, PrimitiveType.Cylinder, new Vector3(0.012f, 0.06f, 0.012f));
                Part(s.swab, "Tip", new Color(0.55f, 0.05f, 0.05f), PrimitiveType.Sphere, new Vector3(0, 1f, 0), new Vector3(1.7f, 0.2f, 1.7f));
            }
        }

        public bool Gone => sides[0].rig.Holder == null;

        static GameObject Prop(string name, Color c, float gloss, PrimitiveType type, Vector3 scale)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; Object.Destroy(g.GetComponent<Collider>());
            g.transform.localScale = scale; var m = Bootstrap.M(c); m.SetFloat("_Glossiness", gloss); g.GetComponent<Renderer>().sharedMaterial = m;
            g.SetActive(false); return g;
        }

        static void Part(GameObject of, string name, Color c, PrimitiveType type, Vector3 at, Vector3 scale)
        {
            var g = Prop(name, c, 0.3f, type, Vector3.one); g.SetActive(true);
            g.transform.SetParent(of.transform, false); g.transform.localPosition = at; g.transform.localScale = scale;
        }

        static GameObject Stool(int i)
        {
            var root = new GameObject("Stool" + i); root.transform.position = Seat[i];
            Part(root, "Top", Team[i], PrimitiveType.Cylinder, new Vector3(0, StoolTop - 0.03f, 0), new Vector3(0.36f, 0.03f, 0.36f));
            float half = (StoolTop - 0.05f) / 2f;
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                Part(root, "Leg", new Color(0.18f, 0.19f, 0.22f), PrimitiveType.Cylinder, new Vector3(x * 0.11f, half, z * 0.11f), new Vector3(0.035f, half, 0.035f));
            root.SetActive(false); return root;
        }

        public void Tick(FightEngine e, FighterView[] views, Vector3 lens, float dt)
        {
            bool resting = Resting(e);
            for (int i = 0; i < 2; i++)
            {
                var s = sides[i]; var view = views[i];
                s.stool.SetActive(resting);
                s.bottle.SetActive(false); s.ice.SetActive(false); s.swab.SetActive(false); view.Drink = 0;
                if (resting) Work(s, i, view, e.F[i], dt); else { s.t = 0; Watch(s, i, lens); }
            }
        }

        /// On the apron behind their corner, leaning on the top rope.
        void Watch(Side s, int i, Vector3 lens)
        {
            float x = i == 0 ? -1f : 1f;
            var at = new Vector3(x * 3.72f, -0.07f, x * 2.8f);
            var flat = lens - at; flat.y = 0;
            s.rig.Holder.SetActive(flat.magnitude > 1.5f);   // never a coach's back filling the screen
            var root = s.rig.Holder.transform; root.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-x, 0, 0)));
            float breathe = Mathf.Sin(Time.time * 1.7f + i * 2f);
            s.rig.ResetPose();
            s.hips.position = root.TransformPoint(new Vector3(0, s.rig.HipHeight - 0.05f, -0.05f));
            s.rig.Turn("Hips", 6f, 0, 0); s.rig.Turn("Spine", 17f + breathe, 0, 0); s.rig.Turn("Head", -8f, Mathf.Sin(Time.time * 0.6f + i) * 14f, 0);
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                s.rig.Leg(k, root.TransformPoint(new Vector3(side * 0.17f, s.rig.AnkleHeight, side * 0.06f - 0.05f)), new Vector3(side * 0.2f, 0, 1));
                s.rig.Sole(k, 0, root.eulerAngles.y + side * 12f);
                s.rig.Arm(k, new Vector3(x * 3.4f, 1.26f, at.z) + root.right * side * 0.2f, new Vector3(side * 0.8f, -0.6f, -0.3f));
            }
        }

        /// Down in front of the stool: water unless something else was asked for.
        void Work(Side s, int i, FighterView view, Fighter f, float dt)
        {
            s.rig.Holder.SetActive(true);
            var toRing = -Seat[i]; toRing.y = 0; toRing.Normalize();
            float mirror = i == 0 ? 1f : -1f;
            var lat = Vector3.Cross(Vector3.up, toRing) * mirror;   // to one side, so the lens sees their face
            var at = Seat[i] + toRing * 0.62f + lat * 0.4f;
            var face = Seat[i] - at; face.y = 0; face.Normalize();
            var root = s.rig.Holder.transform; root.SetPositionAndRotation(at, Quaternion.LookRotation(face));
            bool there = view.Seated;
            s.t = there ? s.t + dt : 0f;   // the first sip starts once they are down
            var choice = f.CornerChoice ?? Corner.Water;
            int hand = i == 0 ? 1 : 0;   // the inner hand does the work, the outer one rests on a knee

            s.rig.ResetPose();
            s.hips.position = root.TransformPoint(new Vector3(0, s.rig.HipHeight - 0.42f, -0.1f));   // down on one knee
            s.rig.Turn("Hips", 14f, 0, 0); s.rig.Turn("Spine", 24f + Mathf.Sin(s.t * 2.1f), 0, 0); s.rig.Turn("Head", -6f, 0, 0);
            s.rig.Leg(0, root.TransformPoint(new Vector3(-0.2f, s.rig.AnkleHeight, 0.16f)), new Vector3(-0.4f, 0.2f, 1));
            s.rig.Leg(1, root.TransformPoint(new Vector3(0.22f, s.rig.AnkleHeight + 0.05f, -0.52f)), new Vector3(0.2f, -1f, 0.5f));
            s.rig.Sole(0, 0, root.eulerAngles.y - 14f); s.rig.Sole(1, 70f, root.eulerAngles.y + 10f);

            var chest = root.TransformPoint(new Vector3(0.14f * mirror, s.rig.HipHeight - 0.02f, 0.26f));
            var work = chest + face * 0.08f + root.right * 0.06f * Mathf.Sin(s.t * 5f) + Vector3.up * 0.07f * Mathf.Sin(s.t * 3.3f);   // talking with their hands
            GameObject held = null;
            if (there && choice == Corner.Water)
            {   // tip the bottle to the lips, let them swallow, take it away, again
                float cycle = s.t % 2.6f, up = Mathf.SmoothStep(0, 1, cycle / 0.5f) * Mathf.SmoothStep(0, 1, (1.9f - cycle) / 0.4f);
                view.Drink = up;
                var axis = (Vector3.up * 0.55f - face).normalized;   // from the lips back towards the coach, bottom raised
                var neck = Vector3.Lerp(chest - Vector3.up * 0.06f, view.Mouth + axis * 0.02f, up);   // held low and upright between sips
                var lie = Vector3.Lerp(Vector3.up, -axis, up).normalized;
                held = s.bottle; held.transform.SetPositionAndRotation(neck - lie * 0.115f, Quaternion.FromToRotation(Vector3.up, lie));
                work = neck - lie * 0.16f - Vector3.up * 0.03f;
            }
            else if (there && choice == Corner.Ice)
            {   // the bag held to whichever eye has taken more
                var bag = view.Eye(f.EyeL >= f.EyeR) + view.FaceOut * (0.045f + 0.006f * Mathf.Sin(s.t * 4f));
                held = s.ice; held.transform.SetPositionAndRotation(bag, Quaternion.LookRotation(view.FaceOut));
                work = bag + view.FaceOut * 0.03f - Vector3.up * 0.08f;
            }
            else if (there)
            {   // small quick dabs on the brow
                bool left = f.Cuts > 0 ? f.CutLeft[f.Cuts - 1] : f.EyeL >= f.EyeR;
                var tip = view.Brow(left) + view.FaceOut * (0.012f + 0.012f * Mathf.Abs(Mathf.Sin(s.t * 9f)));
                var stick = (view.FaceOut + Vector3.down * 0.3f).normalized;
                held = s.swab; held.transform.SetPositionAndRotation(tip + stick * 0.06f, Quaternion.FromToRotation(Vector3.up, -stick));
                work = tip + stick * 0.13f;
            }
            // the hand and what is in it move together, and never jump when the job changes
            s.reach = s.t <= dt ? work : Vector3.Lerp(s.reach, work, dt * 12f);
            if (held != null) { held.SetActive(true); held.transform.position += s.reach - work; }
            s.rig.Arm(hand, s.reach, new Vector3(hand == 1 ? 0.7f : -0.7f, -0.7f, -0.2f));
            var knee = Seat[i] + toRing * 0.3f + lat * 0.17f + Vector3.up * 0.68f;
            s.rig.Arm(1 - hand, there ? knee : chest - root.right * 0.3f * mirror, new Vector3(hand == 1 ? -0.8f : 0.8f, -0.5f, -0.3f));
        }
    }
}
