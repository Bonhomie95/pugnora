using System.Collections.Generic;
using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public enum CamMode { ThirdPerson, FirstPerson }

    public struct Popup { public Vector3 At; public string Text; public Color Color; public float T0; public int Size; public bool Burst; }

    /// Owns one fight: engine + AI + views + camera + feedback.
    public sealed class FightPresenter : MonoBehaviour
    {
        public FightEngine Engine; public FighterAI Ai; public PlayerInput Input = new PlayerInput();
        public CamMode Cam = CamMode.ThirdPerson; public bool Active;
        public string Banner = ""; public float BannerUntil; public int CountShown = -1;
        public readonly List<Popup> Popups = new List<Popup>();
        static AdaptiveDifficulty adaptive; public static AdaptiveDifficulty Adaptive => adaptive ?? (adaptive = Load());
        public static bool AutoLevel = true; float baseSkill, nextAdapt; bool recorded, learn;
        static AdaptiveDifficulty Load() => new AdaptiveDifficulty { Rating = PlayerPrefs.GetFloat("skillRating", 0.25f), Fights = PlayerPrefs.GetInt("skillFights", 0) };
        public bool Scripted;   // a test drives the engine itself: no touches, no computer
        public bool UiBlocks, Paused; public static bool Haptics = true; float nextBuzz;
        FighterView[] views; Referee referee; Spray spray; Look meLook, foeLook; Camera cam; float shake, camBlend; float slowUntil, hitstopUntil;
        readonly List<FightEvent> ev = new List<FightEvent>();
        Vector3 camPos, camLook, camDir = Vector3.right, countDir; bool camInit, wasCounting;

        /// learnSkill: only evenly-matched exhibition-style bouts update the player's skill rating.
        public void Begin(Fighter player, Fighter foe, FightConfig cfg, float aiSkill, Look me = default, Look them = default, bool learnSkill = false)
        {
            Debug.Assert(me.Female == them.Female, "bouts are men against men and women against women");
            them.Female = me.Female;   // release builds drop the assert, and a mixed bout must never show
            player.Human = true; cfg.StartDistance = 1.7f;   // start apart and walk in
            Engine = new FightEngine(player, foe, cfg);
            Ai = new FighterAI(Engine, 1, aiSkill, cfg.Seed + 99); baseSkill = aiSkill; recorded = false; nextAdapt = 0; learn = learnSkill;
            if (views == null || !meLook.Equals(me) || !foeLook.Equals(them))
            {
                if (views != null) { views[0].Dispose(); views[1].Dispose(); }
                meLook = me; foeLook = them;
                views = new[] { new FighterView("Player", me, true), new FighterView("Foe", them, false) };
            }
            if (referee == null || referee.Root == null) referee = new Referee();
            views[0].Reset(); views[1].Reset(); referee.Snap(); Popups.Clear(); Input.Reset();
            if (spray == null) spray = Spray.Make(); else spray.Clear();
            cam = Camera.main; Active = true; Paused = false; Time.timeScale = 1f; camInit = false; CountShown = -1;
            SetBanner("ROUND 1", 1.5f); Sfx.Play("bell");
            Layout();
        }

        void RecordResult()
        {
            var r = Engine.Result; var a = Engine.F[0]; var b = Engine.F[1];
            float gap = (b.Stats.Overall - a.Stats.Overall) / 45f;
            Adaptive.Record(Mathf.Clamp01(baseSkill + gap), r.Winner == 0, r.Winner < 0, a.Landed, a.Thrown, 100f - a.Health, b.KnockdownsFight, a.KnockdownsFight);
            PlayerPrefs.SetFloat("skillRating", Adaptive.Rating); PlayerPrefs.SetInt("skillFights", Adaptive.Fights); PlayerPrefs.Save();
        }

        public void SetBanner(string s, float secs) { Banner = s; BannerUntil = Time.unscaledTime + secs; }
        void Pop(Vector3 at, string text, Color color, int size = 26, bool burst = false) { Popups.Add(new Popup { At = at, Text = text, Color = color, T0 = Time.unscaledTime, Size = size, Burst = burst }); if (Popups.Count > 8) Popups.RemoveAt(0); }

        /// World point of a fighter's glove, for the incoming-punch ring.
        public Vector3 GloveWorld(int who, Intent i) => views[who].GlovePoint(i);

        void Update()
        {
            if (!Active || Engine == null || Paused) return;
            if (UnityEngine.Input.GetKeyDown(KeyCode.V)) Cam = Cam == CamMode.ThirdPerson ? CamMode.FirstPerson : CamMode.ThirdPerson;
            Time.timeScale = Time.unscaledTime < hitstopUntil ? 0.05f : Time.unscaledTime < slowUntil ? 0.35f : 1f;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!Scripted) Input.Tick(Engine, UiBlocks);
            if (AutoLevel && Engine.Phase != Phase.Over && Time.unscaledTime >= nextAdapt) { nextAdapt = Time.unscaledTime + 1.5f; Ai.Skill = baseSkill + AdaptiveDifficulty.LiveOffset(Engine); }
            if (Engine.Phase == Phase.Over && !recorded) { recorded = true; if (learn) RecordResult(); }
            if (!Scripted) Ai.Update(dt);
            Engine.Update(dt);
            ev.Clear(); Engine.DrainEvents(ev);
            foreach (var e in ev) Handle(e);
            Layout();
            Popups.RemoveAll(p => Time.unscaledTime - p.T0 > 0.9f);
        }

        void Handle(FightEvent e)
        {
            var mine = e.Who == 0;
            switch (e.Type)
            {
                case FightEventType.Thrown:
                    {
                        Flight fl = null; foreach (var x in Engine.Flights) if (x.Who == e.Who) fl = x;
                        if (fl == null) break;
                        float recover = Engine.F[e.Who].RecoverUntil - Engine.Time - fl.Remaining;
                        var aim = mine ? Input.AimOffset : new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-0.4f, 0.4f));
                        views[e.Who].StartPunch(e.Intent, fl.Total, recover, e.Body, aim, views[1 - e.Who], Engine.F[e.Who].SpeedFactor);
                        Sfx.Play("whoosh", 0.6f, Random.Range(0.9f, 1.2f)); break;
                    }
                case FightEventType.Hit:
                    {
                        int t = 1 - e.Who; var dir = (views[t].Root.position - views[e.Who].Root.position).normalized;
                        views[t].HitReact(dir, e.Value, !e.Body, e.Intent);
                        if (!e.Body && e.Value > 5f)
                        {   // a hook throws it across, an uppercut up
                            var thrown = e.Intent == Intent.Uppercut ? Vector3.up * 1.2f : e.Intent == Intent.HookLeft ? Vector3.Cross(Vector3.up, dir) : e.Intent == Intent.HookRight ? Vector3.Cross(dir, Vector3.up) : dir;
                            spray.Burst(views[t].HeadPoint - dir * 0.09f, (thrown + dir * 0.6f).normalized, Mathf.RoundToInt(e.Value * (e.Flag ? 3.5f : 2.6f)), Engine.F[t].Cuts > 0);
                        }
                        Sfx.Play("thud", Mathf.Clamp01(0.5f + e.Value / 20f), Mathf.Lerp(1.2f, 0.8f, e.Value / 20f));
                        shake = Mathf.Max(shake, Mathf.Clamp(e.Value * 0.01f, 0.02f, 0.2f) * (t == 0 ? 1.6f : 1f));
                        if (e.Value > 9f) { hitstopUntil = Time.unscaledTime + 0.06f; Crowd.React(0.4f); }
                        if (t == 0 && e.Value > 6f) Buzz(this);
                        var at = (e.Body ? views[t].ChestPoint : views[t].HeadPoint) - dir * 0.15f;
                        Pop(at, e.Flag ? "COUNTER " + Mathf.CeilToInt(e.Value) : Mathf.CeilToInt(e.Value).ToString(), mine ? Ui.Gold : Ui.Red, e.Value > 9f || e.Flag ? 34 : 24, true);
                        Sfx.CrowdLevel(0.25f + Mathf.Min(0.5f, e.Value * 0.03f)); break;
                    }
                case FightEventType.Blocked:
                    views[1 - e.Who].BlockReact(); Sfx.Play("block", 0.7f); shake = Mathf.Max(shake, 0.03f);
                    Pop(views[1 - e.Who].HeadPoint, "BLOCKED", new Color(0.55f, 0.8f, 1f), mine ? 18 : 26); if (!mine) Buzz(this); break;
                case FightEventType.Parried:
                    views[1 - e.Who].BlockReact(); Sfx.Play("block", 1f, 1.3f); hitstopUntil = Time.unscaledTime + 0.08f;
                    if (!mine) SetBanner("PARRY!", 0.7f); else Pop(views[1].HeadPoint, "PARRIED", Color.white, 20); break;
                case FightEventType.Evaded:
                    Sfx.Play("whoosh", 0.35f, 0.8f);
                    if (!mine && e.Flag) { SetBanner("DODGED!", 0.6f); slowUntil = Time.unscaledTime + 0.35f; }
                    else { if (mine && !e.Flag) views[1].Flinch(e.Intent); Pop(views[1 - e.Who].HeadPoint, mine ? "SLIPPED" : "MISSED", Color.white, 20); }
                    break;
                case FightEventType.Whiff:
                    Sfx.Play("whoosh", 0.35f, 0.8f); if (mine) Pop(views[1].HeadPoint, "OUT OF RANGE", new Color(0.8f, 0.8f, 0.85f), 18); break;
                case FightEventType.Knockdown:
                    SetBanner(e.Who == 1 ? "KNOCKDOWN!" : "YOU'RE DOWN!", 1.6f); slowUntil = Time.unscaledTime + 0.7f; shake = 0.35f; Buzz(this); Sfx.Play("thud", 1f, 0.7f); CountShown = 0; views[e.Who].OnKnockdown(); Crowd.React(1f); break;
                case FightEventType.Cut:
                    SetBanner(mine ? "YOU'RE CUT!" : "CUT!", 1.1f); Crowd.React(0.4f); spray.Burst(views[e.Who].HeadPoint, (views[e.Who].Root.position - views[1 - e.Who].Root.position).normalized, 30, true); break;
                case FightEventType.CountTick: CountShown = (int)e.Value; Sfx.Play("tick"); break;
                case FightEventType.Rising: views[e.Who].OnRise(e.Value); break;
                case FightEventType.GotUp: CountShown = -1; SetBanner("BOX!", 0.8f); Crowd.React(0.7f); break;
                case FightEventType.RoundStart: CountShown = -1; views[0].Snap(); views[1].Snap(); referee.Snap(); if (e.Value > 1) { SetBanner("ROUND " + (int)e.Value, 1.5f); Sfx.Play("bell"); } break;
                case FightEventType.ClinchStart: SetBanner("CLINCH", 0.8f); Sfx.Play("block", 0.8f, 0.7f); break;
                case FightEventType.ClinchBreak: SetBanner("BREAK!", 0.8f); break;
                case FightEventType.RoundEnd: Sfx.Play("bell"); SetBanner("END OF ROUND", 1.5f); break;
                case FightEventType.FightEnd: if (e.Who >= 0) views[e.Who].Victory(); Sfx.Play("bell"); Sfx.CrowdLevel(0.7f); Crowd.React(1f); CountShown = -1; break;
            }
        }

        static Vector3 Pos(Fighter f) => new Vector3(f.X, 0, f.Z);

        void Layout()
        {
            for (int i = 0; i < 2; i++)
            {
                var (fx, fz) = Engine.Facing(i);
                views[i].Tick(Engine, i, views[1 - i], Pos(Engine.F[i]), new Vector3(fx, 0, fz));
                if (views[i].TakeImpact()) { shake = Mathf.Max(shake, 0.16f); Sfx.Play("thud", 0.8f, 0.45f); }   // the canvas takes the fall
            }
            if (cam == null) { referee.Tick(Engine, views[0], views[1], new Vector3(3f, 2f, -3f), Time.deltaTime); return; }
            shake = Mathf.MoveTowards(shake, 0, Time.unscaledDeltaTime * 0.8f);
            // a first-person lens has nowhere to go in a clinch, so the view steps outside until the break
            bool clinched = Engine.Phase == Phase.Fighting && Engine.Time < Engine.F[0].ClinchUntil;
            camBlend = Mathf.MoveTowards(camBlend, Cam == CamMode.FirstPerson && !clinched ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            var h0 = views[0].Root.position; var h1 = views[1].Root.position;
            var line = h1 - h0; line.y = 0; float gap = line.magnitude;
            if (gap > 0.05f) camDir = camInit ? Vector3.Slerp(camDir, line / gap, Time.unscaledDeltaTime * 5f) : line / gap;   // the view swings round as you circle
            var right = Vector3.Cross(Vector3.up, camDir);

            // three-quarter view from behind your shoulder: you left of centre, the opponent clear on the punching side
            var mid = (h0 + h1) * 0.5f; float back = 2.75f + Mathf.Max(0, gap - 0.9f) * 0.55f;
            var tpPos = mid + (right * 0.68f - camDir * 0.74f) * back + Vector3.up * 2.05f;
            var tpLook = mid - camDir * 0.2f + Vector3.up * 1.2f;   // headroom for the health bars
            var fpPos = views[0].HeadPoint + camDir * 0.08f + Vector3.up * 0.03f; var fpLook = views[1].HeadPoint - Vector3.up * 0.18f;
            var away = fpPos - views[1].HeadPoint; away.y = 0;
            if (!Engine.F[1].Down && away.magnitude < 0.7f) fpPos += away.normalized * Mathf.Min(0.7f - away.magnitude, 0.12f);   // ease off their gloves, but never back behind your own neck, where you would see into it
            fpLook.y = Mathf.Min(fpLook.y, fpPos.y + 0.05f * Vector2.Distance(new Vector2(fpPos.x, fpPos.z), new Vector2(fpLook.x, fpLook.z)));   // ducking, you watch their body: barely any upward tilt, or you stare up under their elbows
            if (Engine.F[0].Down) { fpPos = views[0].HeadPoint + Vector3.up * 0.1f; fpLook = referee.HeadPoint - Vector3.up * 0.04f; tpPos += Vector3.up * 0.5f - camDir * 0.5f; }   // on the canvas, your eyes follow the man counting, wherever the other one has gone
            // the count is theirs: come in side-on to whoever is on the canvas and stay with them until they stand
            int down = Engine.F[0].Down ? 0 : Engine.F[1].Down ? 1 : -1;
            bool counting = down >= 0 && (Engine.Phase == Phase.Counting || Engine.Phase == Phase.Over && down == 0);
            if (counting)
            {
                var focus = views[down].ChestPoint; focus.y = 0;
                if (!wasCounting)
                {   // chosen once, as they fall: side-on to them, from the side you were watching, leaning to mid-ring
                    var from = camPos - focus; from.y = 0; from.Normalize();
                    var side = (views[down].LieRight + views[down].Root.right).normalized;   // between how they lie and how they will stand if (Vector3.Dot(side, from - focus * 0.6f) < 0) side = -side;
                    countDir = (side * 0.9f + from * 0.25f - focus * 0.35f).normalized;
                }
                tpPos = focus + countDir * 3f + Vector3.up * 1.9f;
                tpPos.x = Mathf.Clamp(tpPos.x, -3.2f, 3.2f); tpPos.z = Mathf.Clamp(tpPos.z, -3.2f, 3.2f);   // never through the ropes
                tpLook = focus + Vector3.up * 0.85f;
            }
            wasCounting = counting;
            var pos = Vector3.Lerp(tpPos, fpPos, camBlend); var look = Vector3.Lerp(tpLook, fpLook, camBlend);
            var jolt = Random.insideUnitSphere * shake;
            pos += jolt * (1f - camBlend); look += jolt * camBlend;   // at your own eyes it is your sight that jars: the lens stays in your head
            if (!camInit) { camPos = pos; camLook = look; camInit = true; }
            float k = Mathf.Lerp(counting ? 3.5f : 10f, 30f, camBlend);   // an easy swing in for a knockdown
            bool floored = Engine.F[0].Down && camBlend >= 1f; var gaze = camLook - camPos;
            camPos = camBlend >= 1f ? pos : Vector3.Lerp(camPos, pos, Time.unscaledDeltaTime * k);
            camLook = floored ? camPos + Vector3.Slerp(gaze, look - camPos, Time.unscaledDeltaTime * 10f)   // the gaze rides with your head, or it lags behind and loses him
                : Vector3.Lerp(camLook, look, Time.unscaledDeltaTime * (Engine.F[0].Down ? Mathf.Min(k, 6f) : k));
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(camLook - camPos, Vector3.up));   // aimed from where the lens is, so a swing keeps its subject
            referee.Tick(Engine, views[0], views[1], camPos, Time.deltaTime);   // after the lens has moved: he must know which side not to stand on
            cam.nearClipPlane = 0.05f; cam.fieldOfView = Mathf.Lerp(48f, 68f, camBlend);
            // arms alone only while the lens is at your eyes: further out it would film your own head, or arms with no body
            views[0].SetFirstPerson(Vector3.Distance(camPos, views[0].HeadPoint) < 0.3f);
            Input.FoeHead = cam.WorldToScreenPoint(views[1].HeadPoint); Input.FoeChest = cam.WorldToScreenPoint(views[1].ChestPoint);
            // the stick is screen-relative: express "screen up" and "screen right" as (strafe, advance) for the engine
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized; var across = Vector3.Cross(Vector3.up, forward);
            var (tx, tz) = Engine.Facing(0); var toFoe = new Vector3(tx, 0, tz); var foeRight = Vector3.Cross(Vector3.up, toFoe);
            Input.UpAxis = new Vector2(Vector3.Dot(forward, foeRight), Vector3.Dot(forward, toFoe));
            Input.RightAxis = new Vector2(Vector3.Dot(across, foeRight), Vector3.Dot(across, toFoe));
        }

        void OnApplicationPause(bool p) { if (p && Active) Paused = true; }
        static void Buzz(FightPresenter fp) { if (!Haptics || Time.unscaledTime < fp.nextBuzz) return; fp.nextBuzz = Time.unscaledTime + 0.15f;
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        public void End() { Active = false; Paused = false; Time.timeScale = 1f; }
    }
}
