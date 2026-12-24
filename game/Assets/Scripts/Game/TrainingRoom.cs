using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    // This presentation owns an isolated fighter and clock. Campaign state is changed
    // only by CareerGame.Train/Camp once the drill finishes or the player fast-forwards.
    public sealed class TrainingRoom
    {
        struct Rep
        {
            public Intent Move;
            public bool Body;
            public Rep(Intent move, bool body = false) { Move = move; Body = body; }
        }

        static readonly Rep Jab = new(Intent.Jab), Cross = new(Intent.Cross), Hook = new(Intent.HookLeft),
            Right = new(Intent.HookRight), Dig = new(Intent.HookLeft, true), Upper = new(Intent.Uppercut),
            Duck = new(Intent.Duck), Slip = new(Intent.SlipLeft), Roll = new(Intent.SlipRight), Block = new(Intent.Block);
        static readonly Rep[][] sets =
        {
            new[] { Cross, Dig, Right, Hook, Cross, Upper },
            new[] { Jab, Jab, Cross, Jab, Hook, Cross },
            new[] { Jab, Cross, Dig, Jab, Cross, Roll, Jab, Cross },
            new[] { Block, Roll, Cross, Block, Duck, Hook },
            new[] { Slip, Roll, Hook, Duck, Block, Cross },
            new[] { Jab, Slip, Cross, Dig, Hook, Upper },
            new[] { Dig, Hook, Cross, Block, Right, Dig, Upper, Cross },
            new[] { Jab, Cross, Duck, Dig, Block, Roll, Hook, Cross }
        };
        static readonly string[] drills = { "POWER SHOTS", "FAST HANDS", "VOLUME ROUND", "HIGH GUARD", "SLIP & ROLL", "COMBINATIONS", "FINAL FLURRY", "BALANCED CAMP" };
        public readonly Look Look;
        public Attr? Skill { get; private set; }
        public bool Active { get; private set; }
        public bool Complete => Active && Done == Total && delay <= 0;
        public int Done { get; private set; }
        int Set => Skill.HasValue ? (int)Skill.Value : 7;
        public int Total => sets[Set].Length;
        public string Name => drills[Set];
        public bool Ready => Active && Done < Total && delay <= 0;
        public string Cue
        {
            get
            {
                if (Done == Total) return "RECOVER";
                var step = sets[Set][Done];
                if (step.Body) return "BODY HOOK";
                return step.Move switch
                {
                    Intent.HookLeft => "LEFT HOOK", Intent.HookRight => "RIGHT HOOK",
                    Intent.SlipLeft => "SLIP LEFT", Intent.SlipRight => "SLIP RIGHT",
                    Intent.Block => "GUARD", _ => step.Move.ToString().ToUpperInvariant()
                };
            }
        }

        readonly FighterView boxer;
        readonly FightEngine clock;
        readonly Transform pivot;
        readonly Material leather;
        readonly Camera cam;
        readonly RingsideLens lens;
        readonly Vector3 anchor = new Vector3(.45f, 2.92f, 0);
        float elapsed, delay, impact, guard, swing, speed, twist, spin, flash, push;
        int hookSide;
        public int Contacts { get; private set; }
        public float LastSeparation { get; private set; }
        Vector3 Target(bool body)
        {
            // Work on the near side of the swinging cylinder. A hook wraps around it.
            var centre = pivot.TransformPoint(Vector3.up * ((body ? 1.11f : 1.53f) - anchor.y));
            return centre - pivot.up * (.29f * pivot.up.x) + new Vector3(hookSide == 0 ? -.291f : -.266f,0,hookSide * .11f);
        }

        public TrainingRoom(Look look, FighterStats stats, Camera camera)
        {
            Look = look;
            cam = camera;
            lens = cam.GetComponent<RingsideLens>();
            Venue.UseGym(true);
            boxer = new FighterView("Trainee", look, true);
            clock = new FightEngine(new Fighter { Name = "Trainee", Stats = stats }, new Fighter { Name = "Bag", Stats = FighterStats.Uniform(0) }, new FightConfig());
            pivot = new GameObject("Bag suspension").transform;
            pivot.position = anchor;
            leather = new Material(Resources.Load<Shader>("Shaders/HeavyBag"));
            leather.SetTexture("_Detail", SurfaceDetail.Tile);
            void Make(PrimitiveType kind, Vector3 centre, Vector3 scale, Quaternion rotation)
            {
                var go = GameObject.CreatePrimitive(kind);
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(pivot, false);
                go.transform.localPosition = centre; go.transform.localScale = scale; go.transform.localRotation = rotation;
                go.GetComponent<Renderer>().sharedMaterial = leather;
            }
            Make(PrimitiveType.Cylinder, Vector3.down * 1.67f, new Vector3(.422f,.726f,.422f), Quaternion.identity);
            foreach (float y in new[] { -.945f, -2.395f })
                Make(PrimitiveType.Sphere, Vector3.up * y, new Vector3(.421f,.123f,.421f), Quaternion.identity);
            for (int j = 0; j < 4; j++)
            {
                var q = Quaternion.Euler(0,j*90,0);
                Make(PrimitiveType.Cube, q * new Vector3(0,-.48f,.102f), new Vector3(.042f,1,.016f), q * Quaternion.Euler(-12,0,0));
            }
            Make(PrimitiveType.Cylinder, Vector3.up * 1.9f, new Vector3(.033f,1.91f,.033f),Quaternion.identity);
        }

        public void Start(Attr? skill)
        {
            Active = true; Skill = skill; Done = Contacts = 0; delay = .25f; impact = 0;
            Sfx.Play("bell", .42f);
        }

        public void Finish() { Active = false; Done = 0; delay = impact = guard = 0; clock.F[0].DuckUntil = clock.F[0].SlipUntil = 0; }

        public void Perform()
        {
            if (!Ready) return;
            var rep = sets[Set][Done++];
            var f = clock.F[0];
            delay = Skill == Attr.Speed ? .39f : .51f;
            if (rep.Move == Intent.Duck) f.DuckUntil = .29f;
            else if (rep.Move == Intent.Block) guard = .32f;
            else if (rep.Move == Intent.SlipLeft || rep.Move == Intent.SlipRight)
            {
                f.SlipSide = rep.Move == Intent.SlipLeft ? -1 : 1;
                f.SlipUntil = .26f;
            }
            else
            {
                hookSide = rep.Move == Intent.HookLeft ? 1 : rep.Move == Intent.HookRight ? -1 : 0;
                impact = Skill == Attr.Speed ? .138f : rep.Move == Intent.Jab ? .17f : .226f;
                boxer.BagPunch(rep.Move, Target(rep.Body), impact, rep.Body);
                push = rep.Move == Intent.Jab ? .17f : Skill == Attr.Power ? .37f : .28f;
                Sfx.Play("whoosh", .49f);
            }
        }

        public void Tick(float dt, float fatigue)
        {
            dt = Mathf.Min(dt, .05f);
            elapsed += dt;
            delay -= dt; guard -= dt;
            // Damped pendulum. Short substeps keep the bag stable across a pause.
            for (float left = Mathf.Min(dt,.1f); left > 0; left -= .01f)
            {
                float h = Mathf.Min(.01f,left);
                speed -= (6.2f * Mathf.Sin(swing) + 1.94f * speed) * h;
                swing += speed * h;
                spin -= (twist * 5f + spin * 2.8f) * h;
                twist += spin * h;
            }
            pivot.localRotation = Quaternion.Euler(0,0,swing * Mathf.Rad2Deg) * Quaternion.Euler(0,twist,0);
            flash = Mathf.Max(0, flash - dt);
            pivot.localScale = new Vector3(1 - flash * .55f, 1, 1 + flash * .23f);
            var f = clock.F[0];
            f.DuckUntil -= dt; f.SlipUntil -= dt; f.GuardInput = guard > 0;
            f.Stamina = Mathf.Clamp(100 - fatigue * .5f - Done * 4, 22, 100);
            if (impact > 0) boxer.AimAtBag(Target(sets[Set][Done-1].Body));
            float step = Mathf.Clamp(swing * .83f, -.055f, .16f);
            boxer.Tick(clock, 0, null, new Vector3(-.50f + step,0,.03f * Mathf.Sin(elapsed*1.6f)),Active ? Vector3.right : new Vector3(.8f,0,-.6f),dt);   // between drills they turn from the bag to whoever is watching
            if (impact > 0 && (impact -= dt) <= 0)
            {
                var rep = sets[Set][Done-1];
                var glove = boxer.GlovePoint(rep.Move);
                LastSeparation = Vector3.ProjectOnPlane(glove-anchor,pivot.up).magnitude - .211f - .091f;
                if (LastSeparation < .032f)
                {
                    Contacts++;
                    speed += push; spin += hookSide * 43; flash = .082f;
                    Sfx.Play("body", .86f, 1.08f - push * .46f);
                }
            }
            // The quiet hub keeps the athlete and bag in the clear centre strip.
            float move = InterfaceMotion.Reduced ? 0 : .075f * Mathf.Sin(elapsed * .53f);
            // Seen from the front quarter, and the boxer turned to meet it: side on, the glove by the cheek hides the face the player has just chosen.
            var at = new Vector3(Active ? -.065f : -.18f, Active ? 1.21f : 1.05f, 0);
            var from = Active ? new Vector3(.94f+move,1.56f,-2.01f) : new Vector3(1.7f+move,1.4f,-2.2f);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at-from));
            cam.fieldOfView = Active ? 38 : 46; cam.nearClipPlane = .05f;
            if (lens != null) lens.Focus = Vector3.Distance(from,at) + .28f;
        }

        public void Dispose()
        {
            boxer.Dispose();
            if (pivot != null) { pivot.gameObject.SetActive(false); Object.Destroy(pivot.gameObject); }
            Object.Destroy(leather);
            Venue.UseGym(false);
        }
    }
}
