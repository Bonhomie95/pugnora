using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    [System.Serializable] sealed class ClipJson { public int n; public bool loop; public float[] rot; public float[] loc; }

    /// Plays Blender-authored clips (baked to JSON) on the boxer's joint hierarchy.
    /// The joints keep Blender-space (Z-up) local axes under a root that carries the axis conversion, so clip values are used raw.
    public sealed class BoxerRig
    {
        sealed class Clip { public int n; public bool loop; public Quaternion[] rot; public Vector3[] loc; }
        static Dictionary<string, Clip> clips; static string[] jointNames; static float fps = 30f;

        readonly Dictionary<string, Transform> joints = new Dictionary<string, Transform>();
        public readonly GameObject Go, Holder; readonly Quaternion[] rest;
        public readonly float HeadUp = 0.17f, ChestUp = 0.24f, HipHeight = 0.95f, AnkleHeight = 0.045f;   // where things are on this body
        public readonly float Scale = 1f;   // this body against the model as built: stances and guards are measured in it
        static readonly Vector3 ClipHips = new Vector3(0, 0, 0.95f);   // the hip height the clips were made on
        Clip cur; string curName; float t, dur = 1f; float fade, fadeT; Quaternion[] snapRot; Vector3[] snapLoc;
        public string Current => curName; public bool Finished => cur != null && !cur.loop && t >= dur;
        readonly List<Renderer> rends = new List<Renderer>();

        static void Load()
        {
            if (clips != null) return;
            clips = new Dictionary<string, Clip>();
            var ta = Resources.Load<TextAsset>("BoxerClips");
            var root = JsonUtility.FromJson<Wrapper>(Fix(ta.text));
            fps = root.fps; jointNames = root.joints;
            foreach (var e in root.clips)
            {
                var c = new Clip { n = e.data.n, loop = e.data.loop, rot = new Quaternion[e.data.n * jointNames.Length], loc = new Vector3[e.data.n * 2] };
                for (int i = 0; i < c.rot.Length; i++) { var r = e.data.rot; int k = i * 4; c.rot[i] = new Quaternion(r[k], r[k + 1], r[k + 2], r[k + 3]); }
                for (int i = 0; i < c.loc.Length; i++) { var l = e.data.loc; int k = i * 3; c.loc[i] = new Vector3(l[k], l[k + 1], l[k + 2]); }
                clips[e.name] = c;
            }
        }

        // JsonUtility can't read dictionaries: turn {"clips":{"Jab":{...}}} into a list of {name,data}.
        [System.Serializable] sealed class Entry { public string name; public ClipJson data; }
        [System.Serializable] sealed class Wrapper { public float fps; public string[] joints; public List<Entry> clips; }
        static string Fix(string json)
        {
            var o = (Dictionary<string, object>)MiniJson.Parse(json);
            var sb = new System.Text.StringBuilder("{\"fps\":" + System.Convert.ToString(o["fps"], System.Globalization.CultureInfo.InvariantCulture) + ",\"joints\":[");
            var js = (List<object>)o["joints"]; for (int i = 0; i < js.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(js[i]).Append('"');
            sb.Append("],\"clips\":[");
            bool first = true;
            foreach (var kv in (Dictionary<string, object>)o["clips"])
            {
                var c = (Dictionary<string, object>)kv.Value;
                sb.Append(first ? "" : ",").Append("{\"name\":\"").Append(kv.Key).Append("\",\"data\":{\"n\":").Append(c["n"]).Append(",\"loop\":").Append((bool)c["loop"] ? "true" : "false")
                  .Append(",\"rot\":").Append(Arr((List<object>)c["rot"])).Append(",\"loc\":").Append(Arr((List<object>)c["loc"])).Append("}}");
                first = false;
            }
            return sb.Append("]}").ToString();
        }
        static string Arr(List<object> l)
        {
            var sb = new System.Text.StringBuilder("[");
            for (int i = 0; i < l.Count; i++) sb.Append(i > 0 ? "," : "").Append(System.Convert.ToString(l[i], System.Globalization.CultureInfo.InvariantCulture));
            return sb.Append("]").ToString();
        }

        // model-space rest pose, for posing joints directly (holder at identity when captured)
        Quaternion[] modelRest; Vector3 rootRest, hipsRest;
        public readonly Vector3[] GloveCentre = new Vector3[2];   // glove middle in glove-joint space: 0 left, 1 right
        readonly Renderer[][] gloveRends = new Renderer[2][];
        readonly List<Material> skins = new List<Material>();   // the bare skin, which is what a fight marks
        Marks marks;
        public readonly Vector3 Mouth, Eye;
        readonly List<(SkinnedMeshRenderer skin, int blink, int breath, int sip, int strain)> expressions = new();
        Material eyes;
        SkinnedMeshRenderer hands;
        readonly int[,] curl = new int[2,5];
        float nextBlink, blinkAge = 1f;
        int blinks;
        Vector2 gaze;

        // A brief involuntary closure after contact, staggered blinks, and independent
        // eye tracking. The same rig is used by the corner teams and the official.
        public void Express(float dt, float breath, float strain, float sip, float squint, Vector3 focus)
        {
            nextBlink -= dt;
            if (nextBlink <= 0f)
            {
                blinkAge = 0f;
                nextBlink = 2.1f + Mathf.Repeat(++blinks * 1.832f + HipHeight * 74f, 3.1f);
            }
            blinkAge += dt;
            float close = Mathf.Min(Mathf.SmoothStep(0, 1, blinkAge / 0.058f), Mathf.SmoothStep(1, 0, (blinkAge - 0.075f) / 0.105f));
            foreach (var e in expressions)
            {
                if (e.blink >= 0) e.skin.SetBlendShapeWeight(e.blink, Mathf.Max(close, squint) * 98f);
                if (e.breath >= 0) e.skin.SetBlendShapeWeight(e.breath, Mathf.Clamp01(breath) * 39f);
                if (e.sip >= 0) e.skin.SetBlendShapeWeight(e.sip, sip * 56f);
                if (e.strain >= 0) e.skin.SetBlendShapeWeight(e.strain, strain * 63f);
            }
            if (eyes == null) return;
            var h = Joint("Head");
            var dir = Quaternion.Inverse(h.rotation * Quaternion.Inverse(ModelRest("Head"))) * (focus - h.position).normalized;
            var aim = Vector2.ClampMagnitude(new Vector2(dir.x, dir.y), 0.27f);
            gaze = Vector2.Lerp(gaze, aim, 1f - Mathf.Exp(-dt * 20f));
            eyes.SetVector("_Gaze", new Vector4(gaze.x, gaze.y, 0, 0));
        }


        public BoxerRig(Look look, string name, string body = null, Color? shirt = null)   // body: a named one, else by skin tone; shirt: a corner team's, with no bow tie
        {
            Load();
            var human = Humans.Load(body ?? Humans.Tag(look));
            // a frame: size from height, arm length from reach, and thickness from weight (the model as built is an athlete of its own height)
            var frame = look.Body; float tall = 1f, arms = 1f, girth = 1f;
            if (human != null && frame.Known && human.Stature > 0.5f)
            {
                tall = Mathf.Clamp(frame.HeightCm * 0.01f / human.Stature, 0.8f, 1.25f); arms = Mathf.Clamp(frame.Arms, 0.92f, 1.1f);
                float athlete = (look.Female ? 21.8f : 23.6f) * frame.HeightCm * frame.HeightCm * 0.0001f;   // what the model's own build would weigh at this height
                // ponytail: thickness is a squeeze of the whole model sideways and front to back, which bends limbs a touch as they turn
                // (Reach solves twice to stay on target). Past about one part in ten it shows: re-cut the mesh per build if frames ever need more.
                girth = Mathf.Clamp(Mathf.Sqrt(frame.WeightKg / athlete), 0.92f, 1.1f);
            }
            skew = girth != 1f;
            Go = human != null ? Humans.Spawn(human) : Object.Instantiate(Resources.Load<GameObject>("Boxers/" + (look.Female ? "Boxer_F" : "Boxer_M")));
            Go.name = name;
            foreach (var a in Go.GetComponentsInChildren<Animator>()) Object.Destroy(a);
            Holder = new GameObject(name); Go.transform.SetParent(Holder.transform, false);
            foreach (var tr in Go.GetComponentsInChildren<Transform>()) joints[tr.name] = tr;
            if (!joints.ContainsKey("Root")) joints["Root"] = Go.transform;   // importer merged the single top node into the model root
            Go.transform.localScale = new Vector3(tall * girth, tall, tall * girth); Scale = tall;
            rest = new Quaternion[jointNames.Length];
            for (int i = 0; i < jointNames.Length; i++) rest[i] = joints[jointNames[i]].localRotation;

            var skin = Palette.Skins[look.Skin % Palette.Skins.Length]; var trunks = Palette.Trunks[look.Trunks % Palette.Trunks.Length];
            var hair = Palette.HairColors[look.HairColor % Palette.HairColors.Length];
            var natural = look.HairColor == 4 ? Palette.HairColors[2] : look.HairColor == 5 ? Palette.HairColors[4] : look.HairColor == 6 ? Palette.HairColors[1] : hair;   // brows and beards aren't dyed
            string style = "Hair_" + Look.HairNames[look.Hair % Look.HairNames.Length];
            string[] beard = look.Beard == 1 ? new[] { "Beard_Stubble" } : look.Beard == 2 ? new[] { "Beard_Goatee", "Beard_Mustache" } : look.Beard == 3 ? new[] { "Beard_Full", "Beard_Mustache" } : look.Beard == 4 ? new[] { "Beard_Mustache" } : new string[0];
            foreach (var r in Go.GetComponentsInChildren<Renderer>())
            {
                if ((r.name.StartsWith("Hair_") && r.name != style) || (r.name.StartsWith("Beard_") && System.Array.IndexOf(beard, r.name) < 0)) { r.enabled = false; Object.Destroy(r.gameObject); continue; }
                if (shirt != null && r.name == "BowTie") { r.enabled = false; Object.Destroy(r.gameObject); continue; }
                var src = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                Color c = src.Contains("Skin") ? skin : src.Contains("Trunks") ? trunks : src.Contains("Gloves") ? look.GloveColor
                        : src == "Eyes" ? (human != null ? new Color(1f, 0.97f, 0.96f) : Color.white) : src.Contains("Hair") ? (r.name.StartsWith("Hair_") ? hair : r.name == "Brows" ? Color.Lerp(natural, skin, 0.25f) : natural) : src.Contains("Stubble") ? natural
                        : src.Contains("Lips") ? Color.Lerp(skin, new Color(0.62f, 0.2f, 0.24f), 0.45f) : src.Contains("EyeW") ? new Color(0.76f, 0.73f, 0.71f)
                        : src.Contains("Iris") ? Palette.Eyes[look.Eyes % Palette.Eyes.Length] : src.Contains("Dark") ? new Color(0.055f, 0.04f, 0.035f) : src == "Shirt" ? shirt ?? new Color(0.62f, 0.76f, 0.95f) : src == "Trousers" ? new Color(0.06f, 0.065f, 0.085f) : Color.white;
                bool card = src.StartsWith("hair_"), strand = card || src.StartsWith("brow_") || src.StartsWith("lash_");   // textured strands from MakeHuman
                if (strand) c = card ? hair : src.StartsWith("brow_") ? natural : natural * 0.45f;
                if (human != null && (r.name == "Boot" || r.name.StartsWith("Shoe")))   // boxing boots: dark leather, white on dark trunks
                    c = trunks.grayscale < 0.2f ? new Color(0.86f, 0.86f, 0.84f) : new Color(0.07f, 0.07f, 0.08f);
                var m = strand ? new Material(Resources.Load<Material>(card ? "Cutout" : "Fade")) { color = c, mainTexture = Resources.Load<Texture2D>("Humans/" + src) }
                        : human != null ? Made(human, src, r.name, c, trunks) : Bootstrap.M(c);
                if (strand && !card) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!strand && m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", src.Contains("Gloves") ? 0.51f : src == "Trunks" ? 0.41f : src.Contains("Eye") || src.Contains("Iris") ? 0.7f : src == "Skin" && human != null ? 0.2f : src == "Hair" || src == "Stubble" ? 0.08f : src == "Shirt" || src == "Trousers" ? 0.1f : 0.22f);
                if (human != null && src == "Skin") { m.SetFloat("_Sweat", body == "REF" ? 0.15f : 0.7f); var flesh = Palette.Flesh[look.Skin % Palette.Flesh.Length]; m.color = new Color(flesh.r / human.Tone.r, flesh.g / human.Tone.g, flesh.b / human.Tone.b); }   // one texture, any skin tone
                if (human != null && (r.name == "Hair_Buzz" || r.name == "Hair_Fade")) { m.SetColor("_Skin", Palette.Flesh[look.Skin % Palette.Flesh.Length]); m.SetFloat("_Through", r.name == "Hair_Buzz" ? 0.40f : 0.10f); }
                if (human != null && src == "Eyes") m.mainTexture = Resources.Load<Texture2D>("Humans/eyes" + look.Eyes % Palette.Eyes.Length);
                if (m.HasProperty("_Detail")) m.SetTexture("_Detail", SurfaceDetail.Tile);
                r.sharedMaterial = m; rends.Add(r);
                if (human != null && src == "Skin") skins.Add(m);
            }
            if (human != null)
            {
                Mouth = human.Mouth; Eye = human.Eye;
                foreach (var rend in rends)
                {
                    if (rend.name == "Eyes") eyes = rend.sharedMaterial;
                    if (!(rend is SkinnedMeshRenderer sk) || sk.sharedMesh.blendShapeCount == 0) continue;
                    var mesh = sk.sharedMesh;
                    if (rend.name == "Arms")
                    {
                        hands = sk;
                        for (int s = 0; s < 2; s++)
                            for (int j = 0; j < 5; j++)
                                curl[s,j] = mesh.GetBlendShapeIndex((s == 0 ? "CurlL" : "CurlR") + j);
                        continue;
                    }
                    int identity = mesh.GetBlendShapeIndex("Face" + look.Face);
                    if (identity >= 0) sk.SetBlendShapeWeight(identity, 90f);
                    expressions.Add((sk, mesh.GetBlendShapeIndex("Blink"), mesh.GetBlendShapeIndex("Breath"), mesh.GetBlendShapeIndex("Sip"), mesh.GetBlendShapeIndex("Strain")));
                }
            }
            else { Mouth = new Vector3(0, -0.036f, 0.118f); Eye = new Vector3(0.031f, 0.042f, 0.092f); }
            nextBlink = 1.5f + Mathf.Repeat(look.Skin * 0.727f + (name == "Player" ? 0f : 1.18f), 2.3f);
            // heads grow less than bodies do, and do not widen with the waist (the joints lie on their backs: across and front-to-back are x and y)
            var headJoint = joints["Head"]; headJoint.localScale = Vector3.Scale(Look.Faces[look.Face % Look.Faces.Length] * Mathf.Pow(tall, -0.45f), new Vector3(1f / girth, 1f / girth, 1f));
            if (arms != 1f) for (int side = 0; side < 2; side++)
            {   // a uniform scale down the arm never shears; the glove keeps its size
                joints[Upper[side]].localScale = Vector3.one * arms; joints[Glove[side]].localScale = Vector3.one / arms;
            }
            snapRot = new Quaternion[jointNames.Length]; snapLoc = new Vector3[2];
            modelRest = new Quaternion[jointNames.Length];
            for (int i = 0; i < jointNames.Length; i++) modelRest[i] = joints[jointNames[i]].rotation;
            rootRest = Joint("Root").localPosition; hipsRest = Joint("Hips").localPosition;
            if (human != null) { HeadUp = human.HeadUp * tall; ChestUp = human.ChestUp * tall; HipHeight = Joint("Hips").position.y - Holder.transform.position.y; AnkleHeight = Joint("FootL").position.y - Holder.transform.position.y; }
            for (int side = 0; side < 2; side++)
            {
                string n = side == 0 ? "GloveMeshL" : "GloveMeshR";
                var mesh = rends.Find(r => r.name == n);
                GloveCentre[side] = Joint(side == 0 ? "GloveL" : "GloveR").InverseTransformPoint(mesh != null ? mesh.bounds.center : Joint(side == 0 ? "GloveL" : "GloveR").position);
                gloveRends[side] = rends.FindAll(r => r.name.StartsWith("GloveMesh") && r.name.EndsWith(side == 0 ? "L" : "R")).ToArray();
            }
            Play("Guard", 1f, 0f);
        }

        /// The material for one piece of a human body: skin, kit, leather and cropped hair each have their own shader.
        static Material Made(Humans.Body human, string src, string piece, Color c, Color trunks)
        {
            var who = human.Skin.Substring("skin_".Length);
            if (src == "Eyes") return new Material(Resources.Load<Shader>("Shaders/Eyes")) { color = c };
            if (src == "Skin")
            {
                var skin = new Material(Resources.Load<Shader>("Shaders/Skin")) { color = c, mainTexture = Resources.Load<Texture2D>("Humans/" + human.Skin) };
                skin.SetTexture("_BumpMap", Resources.Load<Texture2D>("Humans/nrm_" + who));
                return skin;
            }
            var marks = src == "Trunks" || src == "Shoes" ? Resources.Load<Texture2D>("Humans/kit_" + who) : null;
            if (marks != null)
            {   // white trim takes the fighter's colour; coloured cloth takes white, or black on pale cloth
                var kit = new Material(Resources.Load<Shader>("Shaders/Kit")) { color = c, mainTexture = marks };
                Color white = new Color(0.93f, 0.93f, 0.9f), dark = new Color(0.08f, 0.08f, 0.1f), onPale = trunks.grayscale > 0.6f ? dark : white;
                kit.SetColor("_Accent", src == "Trunks" ? onPale : c.grayscale < 0.3f ? white : trunks.grayscale > 0.6f ? dark : trunks);
                return kit;
            }
            if (src == "Gloves")
            {
                var glove = new Material(Resources.Load<Shader>("Shaders/Glove")) { color = c };
                glove.SetFloat("_Side", piece.EndsWith("L") ? -1f : 1f);
                return glove;
            }
            if (src == "Stubble") return new Material(Resources.Load<Shader>("Shaders/Stubble")) { color = c };
            if (src == "Hair")
            {
                var hair = new Material(Resources.Load<Shader>("Shaders/Hair")) { color = c };
                hair.SetFloat("_Curl", piece == "Hair_Afro" ? 1f : 0f);
                if (piece.StartsWith("Beard")) { hair.SetFloat("_Fill", 0.92f); hair.SetFloat("_Fray", .012f); hair.SetFloat("_Through", .14f);
                    hair.SetColor("_Skin", human.Tone); }        // small shapes need a narrow soft edge
                return hair;
            }
            return Bootstrap.M(c);
        }

        public Quaternion ModelRest(string joint) => modelRest[System.Array.IndexOf(jointNames, joint)];

        public void ResetPose()
        {
            for (int i = 0; i < jointNames.Length; i++) { var j = Joint(jointNames[i]); if (j != null) j.localRotation = rest[i]; }
            Joint("Root").localPosition = rootRest; Joint("Hips").localPosition = hipsRest;
        }

        /// Remember the pose on screen so the next one can ease in from it.
        public void Capture()
        {
            for (int i = 0; i < jointNames.Length; i++) { var j = Joint(jointNames[i]); if (j != null) snapRot[i] = j.localRotation; }
            snapLoc[0] = Joint("Root").localPosition; snapLoc[1] = Joint("Hips").localPosition;
        }

        public void BlendFromCapture(float w)
        {
            if (w >= 1f) return;
            for (int i = 0; i < jointNames.Length; i++) { var j = Joint(jointNames[i]); if (j != null) j.localRotation = Quaternion.Slerp(snapRot[i], j.localRotation, w); }
            var r = Joint("Root"); var h = Joint("Hips");
            r.localPosition = Vector3.Lerp(snapLoc[0], r.localPosition, w); h.localPosition = Vector3.Lerp(snapLoc[1], h.localPosition, w);
        }

        /// Two-bone IK: bend upper and mid so that the point endLocal (in mid's space) lands on target, elbow or knee towards pole.
        /// restPole: where that elbow or knee points when the limb hangs straight. It fixes the limb's twist, which skin needs.
        public void Reach(Transform upper, Transform mid, Vector3 endLocal, Vector3 target, Vector3 pole, Vector3 restPole)
        {
            Solve(upper, mid, endLocal, target, pole, restPole);
            if (skew) Solve(upper, mid, endLocal, target, pole, restPole);   // in a squeezed body a limb's length changes as it turns: measure again where it ended up
        }
        readonly bool skew;

        void Solve(Transform upper, Transform mid, Vector3 endLocal, Vector3 target, Vector3 pole, Vector3 restPole)
        {
            Vector3 s = upper.position, e = mid.position, h = mid.TransformPoint(endLocal);
            float a = (e - s).magnitude, b = (h - e).magnitude;
            var st = target - s; float d = Mathf.Clamp(st.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
            var dir = st.normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            var perp = Vector3.ProjectOnPlane(pole, dir).normalized;
            if (perp == Vector3.zero) perp = Vector3.ProjectOnPlane(Vector3.right, dir).normalized;
            var elbow = s + (dir * cos + perp * sin) * a;
            var bend = Vector3.Cross(perp, dir); var restBend = Vector3.Cross(restPole, Vector3.down);
            var ur = ModelRest(upper.name); var mr = ModelRest(mid.name);
            upper.rotation = Quaternion.LookRotation(elbow - s, bend) * Quaternion.Inverse(Quaternion.LookRotation(ur * mid.localPosition, restBend)) * ur;
            mid.rotation = Quaternion.LookRotation(s + dir * d - mid.position, bend) * Quaternion.Inverse(Quaternion.LookRotation(mr * endLocal, restBend)) * mr;
        }

        /// What the fight has done to them so far, and how much they are sweating.
        public void ShowDamage(Pugnora.Sim.Fighter f, float sweat)
        {
            float ribL = Mathf.Clamp01((f.RibL - 8f) / 45f), ribR = Mathf.Clamp01((f.RibR - 8f) / 45f);
            if (marks == null && skins.Count > 0 && (f.EyeL + f.EyeR > 0f || f.Cuts > 0)) { marks = new Marks(); foreach (var m in skins) marks.Wear(m); }
            marks?.Show(f.EyeL, f.EyeR, f.CutLeft);
            foreach (var m in skins)
            {
                m.SetFloat("_Sweat", sweat);
                m.SetVector("_WeltL", new Vector4(0.455f, 0.61f, 0.048f, ribL));   // the lower ribs in the skin texture, their left and right
                m.SetVector("_WeltR", new Vector4(0.306f, 0.61f, 0.048f, ribR));
            }
        }

        public void TintGlove(int side, Color c, float amt)
        {
            foreach (var r in gloveRends[side]) { var m = r.sharedMaterial; if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * amt); } }
        }

        public Transform Joint(string n) => joints.TryGetValue(n, out var t) ? t : null;

        // ---- posing by body part, in the holder's space: side 0 is the left ----
        static readonly string[] Thigh = { "ThighL", "ThighR" }, Shin = { "ShinL", "ShinR" }, Foot = { "FootL", "FootR" }, Upper = { "UpperArmL", "UpperArmR" }, Fore = { "ForearmL", "ForearmR" }, Glove = { "GloveL", "GloveR" };

        /// Turn a joint from its standing position: pitch leans forward, turn faces right, roll tips left; twist turns it about its own length.
        public void Turn(string joint, float pitch, float turn, float roll, float twist = 0f) => Joint(joint).rotation = Holder.transform.rotation * Quaternion.Euler(pitch, turn, roll) * Quaternion.Euler(0, twist, 0) * ModelRest(joint);

        /// Put an ankle on a world point, knee towards pole (holder space).
        public void Leg(int s, Vector3 ankle, Vector3 pole)
        {
            var shin = Joint(Shin[s]);
            Reach(Joint(Thigh[s]), shin, shin.InverseTransformPoint(Joint(Foot[s]).position), ankle, Holder.transform.TransformDirection(pole), Vector3.forward);
        }

        /// Set a foot's direction: pitch points the toe down, yaw is a world heading.
        public void Sole(int s, float pitch, float yaw) => Joint(Foot[s]).rotation = Quaternion.Euler(pitch, yaw, 0) * ModelRest(Foot[s]);

        /// Put a fist (glove centre, or the wrist of a bare hand) on a world point, elbow towards pole (holder space).
        public void Arm(int s, Vector3 fist, Vector3 pole)
        {
            var fore = Joint(Fore[s]);
            Reach(Joint(Upper[s]), fore, fore.InverseTransformPoint(Joint(Glove[s]).TransformPoint(GloveCentre[s])), fist, Holder.transform.TransformDirection(pole), Vector3.back);
        }

        public void Fingers(int hand, int extended, float grip)
        {
            if (hands == null) return;
            for (int j = 0; j < 5; j++)
            {
                int slot = curl[hand,j];
                if (slot >= 0) hands.SetBlendShapeWeight(slot, j < extended ? 0 : grip * 100f);
            }
        }

        public void Dispose()
        {
            foreach (var r in rends) if (r != null) Object.Destroy(r.sharedMaterial);
            marks?.Dispose();
            if (Holder != null) { Holder.SetActive(false); Object.Destroy(Holder); }
        }

        public void SetFirstPerson(bool fp, bool arms = true)
        {
            foreach (var r in rends)
            {
                string n = r.name; bool head = n.StartsWith("Head") || n.StartsWith("Hair_") || n.StartsWith("Beard_") || n == "Eyes" || n == "Brows" || n == "Lashes";
                bool seen = !fp || (arms && !head && !n.StartsWith("CuffTape"));   // from your own eyes your arms grow out of your shoulders; what is hidden still casts its shadow
                r.shadowCastingMode = seen ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                if (n.StartsWith("GloveMesh") || n.StartsWith("Cuff")) r.transform.localScale = Vector3.one * (fp ? 0.78f : 1f);
            }
        }

        public void Tint(Color c, float amt)
        {
            foreach (var r in rends) { var m = r.sharedMaterial; if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * amt); } }
        }

        /// seconds = how long the whole clip should take to play.
        public void Play(string name, float seconds, float fadeSecs = 0.08f)
        {
            if (!clips.TryGetValue(name, out var c)) return;
            for (int i = 0; i < jointNames.Length; i++) { var j = Joint(jointNames[i]); if (j != null) snapRot[i] = j.localRotation; }
            snapLoc[0] = Joint("Root").localPosition; snapLoc[1] = Joint("Hips").localPosition;
            cur = c; curName = name; t = 0; dur = Mathf.Max(0.05f, seconds); fade = fadeSecs; fadeT = 0f;
        }

        public void Update(float dt)
        {
            if (cur == null) return;
            t += dt; fadeT += dt;
            float ft = cur.loop ? (t % dur) : Mathf.Min(t, dur);
            float fi = ft / dur * (cur.n - 1); int f0 = Mathf.Min((int)fi, cur.n - 1), f1 = Mathf.Min(f0 + 1, cur.n - 1); float u = fi - f0;
            float w = fade <= 0f ? 1f : Mathf.Clamp01(fadeT / fade);
            for (int i = 0; i < jointNames.Length; i++)
            {
                var j = Joint(jointNames[i]); if (j == null) continue;
                var q = Quaternion.Slerp(cur.rot[f0 * jointNames.Length + i], cur.rot[f1 * jointNames.Length + i], u);
                q = rest[i] * q; j.localRotation = w >= 1f ? q : Quaternion.Slerp(snapRot[i], q, w);
            }
            for (int k = 0; k < 2; k++)
            {
                var j = Joint(k == 0 ? "Root" : "Hips"); var p = Vector3.Lerp(cur.loc[f0 * 2 + k], cur.loc[f1 * 2 + k], u); if (k == 0) { var tip = cur.rot[f0 * jointNames.Length]; p.z += 0.09f * Mathf.Abs(2f * tip.x * tip.w); }   // lift a lying body clear of the canvas
                p = k == 0 ? rest[0] * p : p + hipsRest - ClipHips;
                j.localPosition = w >= 1f ? p : Vector3.Lerp(snapLoc[k], p, w);
            }
        }
    }

    /// Tiny JSON reader (JsonUtility cannot parse dictionaries).
    static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i); char c = s[i];
            if (c == '{') { i++; var d = new Dictionary<string, object>(); Ws(s, ref i); if (s[i] == '}') { i++; return d; } while (true) { Ws(s, ref i); var k = (string)Val(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i++] == '}') return d; } }
            if (c == '[') { i++; var l = new List<object>(); Ws(s, ref i); if (s[i] == ']') { i++; return l; } while (true) { l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; } }
            if (c == '"') { int st = ++i; while (s[i] != '"') i++; return s.Substring(st, i++ - st); }
            if (s.Substring(i, 4) == "true") { i += 4; return true; }
            if (s.Substring(i, 5) == "false") { i += 5; return false; }
            int b = i; while (i < s.Length && "+-.0123456789eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(b, i - b), System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
