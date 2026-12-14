using System.Collections.Generic;
using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public enum CamMode { ThirdPerson, FirstPerson }

    /// Owns one fight: engine + AI + views + camera + feedback.
    public sealed class FightPresenter : MonoBehaviour
    {
        public FightEngine Engine; public FighterAI Ai; public PlayerInput Input = new PlayerInput();
        public CamMode Cam = CamMode.ThirdPerson; public bool Active;
        public string Banner = ""; public float BannerUntil; public int CountShown = -1;
        static AdaptiveDifficulty adaptive; public static AdaptiveDifficulty Adaptive => adaptive ?? (adaptive = Load());
        public static bool AutoLevel = true; float baseSkill, nextAdapt; bool recorded, learn;
        static AdaptiveDifficulty Load() => new AdaptiveDifficulty { Rating = PlayerPrefs.GetFloat("skillRating", 0.25f), Fights = PlayerPrefs.GetInt("skillFights", 0) };
        public bool UiBlocks, Paused; public static bool Haptics = true; float nextBuzz;
        FighterView[] views; Look meLook, foeLook; Camera cam; float shake, camBlend; float slowUntil, hitstopUntil;
        readonly List<FightEvent> ev = new List<FightEvent>();
        Vector3 camPos; Quaternion camRot; bool camInit;

        /// learnSkill: only evenly-matched exhibition-style bouts update the player's skill rating.
        public void Begin(Fighter player, Fighter foe, FightConfig cfg, float aiSkill, Look me = default, Look them = default, bool learnSkill = false)
        {
            Engine = new FightEngine(player, foe, cfg);
            Ai = new FighterAI(Engine, 1, aiSkill, cfg.Seed + 99); baseSkill = aiSkill; recorded = false; nextAdapt = 0; learn = learnSkill;
            if (views == null || !meLook.Equals(me) || !foeLook.Equals(them))
            {
                if (views != null) { views[0].Dispose(); views[1].Dispose(); }
                meLook = me; foeLook = them;
                views = new[] { new FighterView("Player", me, true), new FighterView("Foe", them, false) };
            }
            views[0].Reset(); views[1].Reset();
            Input.AimBody = false; cam = Camera.main; Active = true; Paused = false; Time.timeScale = 1f; camInit = false; CountShown = -1;
            SetBanner("ROUND 1", 1.5f); Sfx.Play("bell");
        }

        void RecordResult()
        {
            var r = Engine.Result; var a = Engine.F[0]; var b = Engine.F[1];
            float gap = (b.Stats.Overall - a.Stats.Overall) / 45f;
            Adaptive.Record(Mathf.Clamp01(baseSkill + gap), r.Winner == 0, r.Winner < 0, a.Landed, a.Thrown, 100f - a.Health, b.KnockdownsFight, a.KnockdownsFight);
            PlayerPrefs.SetFloat("skillRating", Adaptive.Rating); PlayerPrefs.SetInt("skillFights", Adaptive.Fights); PlayerPrefs.Save();
        }

        public void SetBanner(string s, float secs) { Banner = s; BannerUntil = Time.unscaledTime + secs; }

        void Update()
        {
            if (!Active || Engine == null || Paused) return;
            if (UnityEngine.Input.GetKeyDown(KeyCode.V)) Cam = Cam == CamMode.ThirdPerson ? CamMode.FirstPerson : CamMode.ThirdPerson;
            Time.timeScale = Time.unscaledTime < slowUntil ? 0.3f : (Time.unscaledTime < hitstopUntil ? 0.05f : 1f);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Input.Tick(Engine, UiBlocks);
            if (AutoLevel && Engine.Phase != Phase.Over && Time.unscaledTime >= nextAdapt) { nextAdapt = Time.unscaledTime + 1.5f; Ai.Skill = baseSkill + AdaptiveDifficulty.LiveOffset(Engine); }
            if (Engine.Phase == Phase.Over && !recorded) { recorded = true; if (learn) RecordResult(); }
            Ai.Update(dt);
            Engine.Update(dt);
            ev.Clear(); Engine.DrainEvents(ev);
            foreach (var e in ev) Handle(e);
            Layout();
        }

        float WorldDist => 0.9f + Engine.Distance * 1.5f;

        void Handle(FightEvent e)
        {
            switch (e.Type)
            {
                case FightEventType.Thrown:
                    {
                        var f = Engine.F[e.Who]; float w = 0.2f * f.SpeedFactor; float tot = w + 0.4f * f.SpeedFactor;
                        views[e.Who].StartPunch(e.Intent, w, tot, Mathf.Clamp(WorldDist - 0.5f, 0.3f, 1.45f));
                        Sfx.Play("whoosh", 0.6f, Random.Range(0.9f, 1.2f)); break;
                    }
                case FightEventType.Hit:
                    {
                        int t = 1 - e.Who; var dir = (views[t].Root.position - views[e.Who].Root.position).normalized;
                        views[t].HitReact(dir, e.Value, !e.Body);
                        Sfx.Play("thud", Mathf.Clamp01(0.5f + e.Value / 20f), Mathf.Lerp(1.2f, 0.8f, e.Value / 20f));
                        shake = Mathf.Max(shake, Mathf.Clamp(e.Value * 0.012f, 0.03f, 0.25f) * (t == 0 ? 1.6f : 1f));
                        if (e.Value > 11f) hitstopUntil = Time.unscaledTime + 0.06f;
                        if (t == 0 && e.Value > 8f) Buzz(this);
                        if (e.Flag) SetBanner("COUNTER!", 0.6f);
                        Sfx.CrowdLevel(0.25f + Mathf.Min(0.5f, e.Value * 0.03f)); break;
                    }
                case FightEventType.Blocked: views[1 - e.Who].BlockReact(); Sfx.Play("block", 0.7f); shake = Mathf.Max(shake, 0.04f); break;
                case FightEventType.Parried:
                    views[1 - e.Who].BlockReact(); Sfx.Play("block", 1f, 1.3f); hitstopUntil = Time.unscaledTime + 0.08f;
                    if (e.Who == 1) SetBanner("PARRY!", 0.6f); break;
                case FightEventType.Evaded: case FightEventType.Whiff: Sfx.Play("whoosh", 0.35f, 0.8f); break;
                case FightEventType.Knockdown:
                    SetBanner(e.Who == 1 ? "KNOCKDOWN!" : "YOU'RE DOWN!", 1.6f); slowUntil = Time.unscaledTime + 0.7f; shake = 0.35f; Buzz(this); Sfx.Play("thud", 1f, 0.7f); CountShown = 0; views[e.Who].OnKnockdown(); break;
                case FightEventType.CountTick: CountShown = (int)e.Value; Sfx.Play("tick"); break;
                case FightEventType.GotUp: CountShown = -1; views[e.Who].OnGotUp(); SetBanner("FIGHT ON", 0.8f); break;
                case FightEventType.RoundStart: CountShown = -1; if (e.Value > 1) { SetBanner("ROUND " + (int)e.Value, 1.5f); Sfx.Play("bell"); } break;
                case FightEventType.RoundEnd: Sfx.Play("bell"); SetBanner("END OF ROUND", 1.5f); break;
                case FightEventType.FightEnd: if (e.Who >= 0) views[e.Who].Victory(); Sfx.Play("bell"); Sfx.CrowdLevel(0.7f); CountShown = -1; break;
            }
        }

        void Layout()
        {
            float d = WorldDist;
            if (Engine.Phase == Phase.Break) d = 4.4f;   // back to their corners
            var p0 = new Vector3(-d * 0.5f, 0, 0); var p1 = new Vector3(d * 0.5f, 0, 0);
            views[0].Tick(Engine, 0, p0, Vector3.right); views[1].Tick(Engine, 1, p1, Vector3.left);
            if (cam == null) return;
            shake = Mathf.MoveTowards(shake, 0, Time.unscaledDeltaTime * 0.8f);
            camBlend = Mathf.MoveTowards(camBlend, Cam == CamMode.FirstPerson ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            var h0 = views[0].Root.position; var h1 = views[1].Root.position;
            Vector3 tpPos = h0 + new Vector3(-3.0f, 2.2f, -1.7f), tpLook = Vector3.Lerp(h0, h1, 0.6f) + Vector3.up * 1.4f;
            Vector3 fpPos = h0 + new Vector3(-0.08f, 1.74f, 0f), fpLook = h1 + Vector3.up * 1.5f;
            if (Engine.F[0].Down) { fpPos = h0 + new Vector3(-0.3f, 0.3f, 0f); fpLook = h1 + Vector3.up * 1.6f; }   // flat on the canvas, looking up
            var pos = Vector3.Lerp(tpPos, fpPos, camBlend); var look = Vector3.Lerp(tpLook, fpLook, camBlend);
            if (Engine.F[0].Down && camBlend < 0.5f) { pos += new Vector3(-0.5f, 0.6f, 0); }
            pos += Random.insideUnitSphere * shake;
            var rot = Quaternion.LookRotation(look - pos, Vector3.up);
            if (!camInit) { camPos = pos; camRot = rot; camInit = true; }
            camPos = Vector3.Lerp(camPos, pos, Time.unscaledDeltaTime * 14f); camRot = Quaternion.Slerp(camRot, rot, Time.unscaledDeltaTime * 14f);
            cam.transform.SetPositionAndRotation(camPos, camRot);
            cam.nearClipPlane = 0.05f; cam.fieldOfView = Mathf.Lerp(50f, 72f, camBlend);
            views[0].SetFirstPerson(camBlend > 0.7f);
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
