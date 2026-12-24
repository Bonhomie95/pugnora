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
        Towel towel;
        public ClubLink Link;
        public FightEngine Engine; public FighterAI Ai; public PlayerInput Input = new PlayerInput();
        public CamMode Cam = CamMode.ThirdPerson; public bool Active;
        public string Banner = ""; public float BannerUntil; public int CountShown = -1;
        public float ResultAt { get; private set; }
        public Billing Billing;
        public string Caption = "", Speaker = ""; public float CaptionUntil;   // every word the announcer and referee say
        public bool Introducing => intro;
        public bool CornerShot => cornerShot;
        // The last two lines introduce the blue and red boxers, even when names coincide.
        public int Announced => intro && cardLeft > 0 && card.Count < 2 ? 1 - card.Count : -1;
        /// The next round has been called: too late to ask the corner for anything.
        public bool SecondsOut => Engine.Phase == Phase.Break && secondsOut == Engine.Round;
        readonly Queue<(string who, string line)> card = new Queue<(string, string)>();   // what the announcer and the coach have still to say
        float cardLeft, introAge, boxAt; bool intro, wasPaused, cornerShot; int secondsOut;
        public readonly List<Popup> Popups = new List<Popup>();
        static AdaptiveDifficulty adaptive; public static AdaptiveDifficulty Adaptive => adaptive ?? (adaptive = Load());
        public static bool AutoLevel = true; float baseSkill, nextAdapt; bool recorded, learn;
        static AdaptiveDifficulty Load() => new AdaptiveDifficulty { Rating = PlayerPrefs.GetFloat("skillRating", 0.25f), Fights = PlayerPrefs.GetInt("skillFights", 0) };
        public bool Scripted;   // a test drives the engine itself: no touches, no computer
        public bool UiBlocks, Paused; public static bool Haptics = true; float nextBuzz;
        public int Bows;   // taunts the player got away with in this fight
        public Highlights Reel;   // the moments of this fight worth seeing again
        public readonly float[] Best = new float[2];   // the hardest punch each of them landed
        /// The result page is up: the lens leaves the fight for whoever won, kept left of centre by PodiumShift of the half-width.
        public bool Podium; public float PodiumShift = 0.42f;
        bool finishSeen, reeling; float podiumAt; Vector3 podiumFrom;
        /// Which way the winner is being looked at from, once the result page is up; zero before that. The drift swings 22 degrees either side of it.
        public Vector3 PodiumFrom => Podium && podiumAt > 0 ? podiumFrom : default;
        public bool Replaying => Reel != null && Reel.Playing;
        /// A stoppage is still falling to the canvas: the cards wait until the camera has all of it.
        public bool Filming => !Application.isBatchMode && !Scripted && Reel != null && Reel.Crowned && Reel.Owed > 0f;
        /// The punch that ended it, once more, before the cards. False when there is nothing to show, or nobody to show it to.
        public bool ReplayFinish()
        {
            if (finishSeen || Application.isBatchMode || Scripted || Reel == null) return false;
            finishSeen = true; return Reel.PlayFinish();
        }
        FighterView[] views; Referee referee; Corners corners; Spray spray; Look meLook, foeLook; Camera cam; RingsideLens lens; float shake, camBlend; float slowUntil, hitstopUntil;
        readonly List<FightEvent> ev = new List<FightEvent>();
        Vector3 camPos, camLook, camDir = Vector3.right, countDir; bool camInit, wasCounting;

        /// learnSkill: only evenly-matched exhibition-style bouts update the player's skill rating.
        public void Begin(Fighter player, Fighter foe, FightConfig cfg, float aiSkill, Look me = default, Look them = default, bool learnSkill = false, Billing billing = default)
        {
            Debug.Assert(me.Female == them.Female, "bouts are men against men and women against women");
            them.Female = me.Female;   // release builds drop the assert, and a mixed bout must never show
            ClearTowel(); Bows = 0;
            if (Link != null) foe.Human = true;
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
            if (corners == null || corners.Gone) corners = new Corners();
            views[0].Root.gameObject.SetActive(true);
            views[1].Root.gameObject.SetActive(true);
            referee.Root.gameObject.SetActive(true);
            views[0].Reset(); views[1].Reset(); referee.Snap(); Popups.Clear(); Input.Reset();
            Reel?.Release(); Reel = new Highlights(views[0].Root, views[1].Root, referee.Root); finishSeen = reeling = Podium = false; podiumAt = Best[0] = Best[1] = 0;
            if (spray == null) spray = Spray.Make(); else spray.Clear();
            Venue.UseGym(billing.Sparring);
            cam = Camera.main; lens = cam != null ? cam.GetComponent<RingsideLens>() : null; Active = true; Paused = false; Time.timeScale = 1f; camInit = wasCounting = false; camBlend = shake = hitstopUntil = slowUntil = 0; CountShown = -1; BannerUntil = ResultAt = 0;
            nextComment = 1.9f; recoveryCall = 0; warnedRound = -1; lastComment = ""; exchanges = 0; ChatUsed = false;
            Billing = billing; card.Clear(); cardLeft = introAge = boxAt = secondsOut = 0; Caption = ""; wasPaused = cornerShot = false; Broadcast.Stop();
            Input.Remote = Link != null && !Link.Host ? Link : null;
            Link?.Attach(Engine);
            intro = !billing.Sparring && Link == null;   // no announcer in the gym
            if (intro) foreach (var line in Calls.Intro(billing, cfg.Rounds, player.Name, foe.Name)) card.Enqueue(("ANNOUNCER", line));
            else Open();
            corners.Tick(Engine, views, new Vector3(3f, 2f, -3f), 0f);
            Layout();
        }

        static float Reading(string s) => 0.9f + s.Length / 16f;   // about how long a line takes to say
        void Show(string who, string line) { Speaker = who; Caption = line; CaptionUntil = Time.unscaledTime + Reading(line); }
        /// The referee talks over everyone.
        void Call(string line) { card.Clear(); cardLeft = 0; Show("REFEREE", line); Broadcast.Play("REFEREE", line); }
        void Open() { SetBanner("ROUND 1", 1.5f); Sfx.Play("bell"); Call("Box!"); }
        public void SkipIntro() { if (!intro) return; intro = false; Broadcast.Stop(); Input.Reset(); Open(); }

        void Narrate()
        {   // the announcer's or coach's next line, once the last has had its time. Timers, not the speech engine, set the pace
            cardLeft -= Time.deltaTime;
            if (cardLeft > 0 || card.Count == 0) return;
            var (who, line) = card.Dequeue(); cardLeft = Reading(line);
            Show(who, line);
            cardLeft = Mathf.Max(cardLeft, Broadcast.Play(who, line) + .1f);
            if (intro) Crowd.React(0.35f);
        }

        /// Your choice in the corner between rounds.
        public void Choose(Corner c)
        {
            if (SecondsOut || Engine.F[0].CornerUsed) return;
            if (Input.Remote != null) Input.Remote.Control(care:(int)c);
            else if (!Engine.CornerWork(0, c)) return;
            card.Enqueue(("COACH", Calls.CornerAction(c)));
        }

        public static bool AutoTowel;
        public bool ChatUsed { get; private set; }
        public void Ask(int topic)
        {
            if (Engine.Phase != Phase.Break || SecondsOut || ChatUsed || (uint)topic >= Calls.Questions.Length) return;
            ChatUsed = true;
            card.Clear();
            Broadcast.Stop();
            Show("YOU", Calls.Questions[topic]);
            cardLeft = 1.25f;
            card.Enqueue(("COACH", Calls.Answer(Engine, topic)));
        }

        float nextComment, recoveryCall;
        int warnedRound, exchanges;
        string lastComment;
        void Comment(string id, bool urgent = false)
        {
            if (Billing.Sparring || !Broadcast.Talk || Broadcast.Commentary <= 0 || intro || Engine.Phase == Phase.Over ||
                (!urgent && (Engine.Time < nextComment || Engine.Phase != Phase.Fighting || card.Count != 0 || boxAt > 0))) return;
            if (lastComment == id && !urgent) return;
            var line = Broadcast.Line("mic_" + id);
            if (line.Length == 0) return;
            lastComment = id;
            nextComment = Engine.Time + 5.6f;
            Show("RINGSIDE", line);
            Broadcast.Play("RINGSIDE", line);
        }

        void Analysis()
        {
            if (Engine.Phase != Phase.Fighting || Scripted || Billing.Sparring || boxAt > 0) return;
            float left = Engine.Config.RoundSeconds - Engine.RoundTime;
            if (recoveryCall > 0 && Engine.Time >= recoveryCall)
            {
                recoveryCall = 0;
                Comment("recover",true);
            }
            else if (Engine.Config.RoundSeconds > 15 && left <= 10 && warnedRound != Engine.Round)
            {
                warnedRound = Engine.Round;
                Comment("late", true);
            }
            else if (Engine.RoundTime > 1.85f && Engine.RoundTime < 2.5f)
                Comment(Engine.Round == 1 ? "open" : Engine.Round == Engine.Config.Rounds ? "last" : "exchange");
            else if (Engine.F[0].Stamina < 15 || Engine.F[1].Stamina < 15) Comment("tired");
        }

        public void Retire()
        {
            if (!Engine.CanThrowTowel(0)) return;
            if (Input.Remote == null) Engine.ThrowTowel(0);
            else Input.Remote.Control(towel:true);
            Paused = false;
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

        readonly FrameWatch frames = new FrameWatch();

        void Update()
        {
            Sfx.Tick(Time.unscaledDeltaTime);
            if (!Active || Engine == null) return;
            if (Paused != wasPaused) { wasPaused = Paused; if (Paused) Broadcast.Stop(); }
            if (Paused && Link == null) return;
            if (!Application.isEditor && frames.Slow(Time.unscaledDeltaTime)) Quality.StepDown();
            if (UnityEngine.Input.GetKeyDown(KeyCode.V)) Cam = Cam == CamMode.ThirdPerson ? CamMode.FirstPerson : CamMode.ThirdPerson;
            if (Replaying)
            {   // the fight stands still while its best moments run again; sweat and the hall slow with the picture
                reeling = true; views[0].SetFirstPerson(false); Popups.Clear(); Venue.Open(default, default, default, false);
                if (Reel.Step(Time.unscaledDeltaTime, cam, spray)) { Time.timeScale = Reel.Speed; if (lens != null) lens.Focus = Reel.Focus; return; }
            }
            if (reeling)
            {   // the finish has been shown, or a reel asked for from the result page: cut straight to the winner, the referee already at their side
                reeling = false; camInit = false; spray.Clear();
                if (Engine.Phase == Phase.Over) { Podium = true; referee.Snap(); }
            }
            Time.timeScale = Link != null ? 1f : Time.unscaledTime < hitstopUntil ? 0.05f : Time.unscaledTime < slowUntil ? 0.35f : 1f;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Narrate();
            if (intro)
            {   // the announcer has the ring until the last name, or a tap anywhere but a button
                introAge += Time.deltaTime;
                bool tapped = introAge > 0.6f && UnityEngine.Input.GetMouseButtonDown(0) && !Input.HudRects.Exists(r => r.Contains(UnityEngine.Input.mousePosition));
                if (!Scripted && !tapped && (card.Count > 0 || cardLeft > 0)) { Layout(); return; }
                SkipIntro();
            }
            if (Paused) { Input.Reset(); Engine.SetGuard(0,false); Engine.F[0].Advance = Engine.F[0].Strafe = 0; }
            else if (!Scripted && Engine.Phase != Phase.Over) Input.Tick(Engine, UiBlocks);
            if (Input.Remote != null) Input.Remote.Control();
            if (Link == null && AutoLevel && Engine.Phase != Phase.Over && Time.unscaledTime >= nextAdapt) { nextAdapt = Time.unscaledTime + 1.5f; Ai.Skill = baseSkill + AdaptiveDifficulty.LiveOffset(Engine); }
            if (Engine.Phase == Phase.Over && !recorded) { recorded = true; if (learn) RecordResult(); }
            if (!Scripted && Link == null) Ai.Update(dt);
            if (!Scripted && Engine.Phase == Phase.Break && Engine.Config.BreakSeconds - Engine.BreakLeft >= 3)
            {
                if (AutoTowel && Engine.F[0].Health <= 20) Retire();
                if (Link == null && Engine.F[1].Health <= 15) Engine.ThrowTowel(1);
            }
            if (Input.Remote == null) Engine.Update(dt);
            Link?.Publish();
            ev.Clear(); Engine.DrainEvents(ev);
            foreach (var e in ev) Handle(e);
            Analysis();
            if (boxAt > 0 && Time.time >= boxAt)
            {
                boxAt = 0;
                if (Engine.Phase == Phase.Fighting) { CountShown = -1; SetBanner("BOX!",.6f); Call("Box!"); }
            }
            // "seconds out": the next round is called while the stools are still being cleared, and the referee has the bell
            if (Engine.Phase == Phase.Break && Engine.BreakLeft < 3f && secondsOut != Engine.Round)
            {
                secondsOut = Engine.Round; card.Clear(); Broadcast.Stop();   // whatever the coach was saying, they are out of the ring now
                card.Enqueue(("ANNOUNCER", Calls.Round(Engine.Round + 1, Engine.Config.Rounds))); cardLeft = 0;
            }
            Layout();
            Reel.Record(dt);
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
                        exchanges++;
                        Comment(e.Flag ? "counter" : e.Body && exchanges > 1 ? "body" :
                            e.Intent == Intent.HookLeft || e.Intent == Intent.HookRight ? "hook" :
                            exchanges % 2 == 0 ? "clean" : "cross");
                        int t = 1 - e.Who; var dir = (views[t].Root.position - views[e.Who].Root.position).normalized;
                        views[t].HitReact(dir, e.Value, !e.Body, e.Intent);
                        Vector3 wet = default, flung = default; int drops = 0;
                        if (!e.Body && e.Value > 5f)
                        {   // a hook throws it across, an uppercut up
                            var thrown = e.Intent == Intent.Uppercut ? Vector3.up * 1.2f : e.Intent == Intent.HookLeft ? Vector3.Cross(Vector3.up, dir) : e.Intent == Intent.HookRight ? Vector3.Cross(dir, Vector3.up) : dir;
                            wet = views[t].HeadPoint - dir * 0.09f; flung = (thrown + dir * 0.6f).normalized; drops = Mathf.RoundToInt(e.Value * (e.Flag ? 3.5f : 2.6f));
                            spray.Burst(wet, flung, drops, Engine.F[t].Cuts > 0);
                        }
                        Reel.Landed(wet, flung, drops, Engine.F[t].Cuts > 0, e.Body, e.Value); Best[e.Who] = Mathf.Max(Best[e.Who], e.Value);
                        if (e.Value > 6.5f || (e.Flag && e.Value > 4.5f))   // your own good work first, where there is a choice
                            Reel.Mark(e.Value + (e.Flag ? 4f : 0f) + (mine ? 3f : 0f), (e.Flag ? "COUNTER " : e.Value > 10f ? "BIG " : "") + Punch(e.Intent, e.Body), Stamp(), Engine.F[e.Who].Name, mine);
                        Sfx.Play(e.Body ? "body" : e.Value > 10f ? "heavy" : "head", Mathf.Clamp01(0.55f + e.Value / 22f), Random.Range(0.92f, 1.08f));
                        shake = Mathf.Max(shake, Mathf.Clamp(e.Value * 0.01f, 0.02f, 0.2f) * (t == 0 ? 1.6f : 1f));
                        if (e.Value > 9f) { hitstopUntil = Time.unscaledTime + 0.06f; Crowd.React(0.4f); }
                        if (t == 0 && e.Value > 3f) Buzz(this, e.Value > 10f ? 2 : 1); else if (t == 1 && e.Value > 9f) Buzz(this, 0);
                        var at = (e.Body ? views[t].ChestPoint : views[t].HeadPoint) - dir * 0.15f;
                        Pop(at, e.Flag ? "COUNTER " + Mathf.CeilToInt(e.Value) : Mathf.CeilToInt(e.Value).ToString(), mine ? Ui.Gold : Ui.Red, e.Value > 9f || e.Flag ? 34 : 24, true);
                        Sfx.CrowdLevel(0.25f + Mathf.Min(0.5f, e.Value * 0.03f)); break;
                    }
                case FightEventType.Blocked:
                    Comment("block");
                    views[1 - e.Who].BlockReact(); Sfx.Play("block", 0.7f, Random.Range(0.9f, 1.1f)); shake = Mathf.Max(shake, 0.03f);
                    Pop(views[1 - e.Who].HeadPoint, "BLOCKED", new Color(0.55f, 0.8f, 1f), mine ? 18 : 26); if (!mine) Buzz(this, 0); break;
                case FightEventType.Parried:
                    views[1 - e.Who].BlockReact(); Sfx.Play("block", 1f, 1.3f); hitstopUntil = Time.unscaledTime + 0.08f;
                    if (!mine) SetBanner("PARRY!", 0.7f); else Pop(views[1].HeadPoint, "PARRIED", Color.white, 20); break;
                case FightEventType.Evaded:
                    Comment("slip");
                    Sfx.Play("whoosh", 0.35f, Random.Range(0.75f, 0.9f));
                    if (!mine && e.Flag) { SetBanner("DODGED!", 0.6f); slowUntil = Time.unscaledTime + 0.35f; }
                    else { if (mine && !e.Flag) views[1].Flinch(e.Intent); Pop(views[1 - e.Who].HeadPoint, mine ? "SLIPPED" : "MISSED", Color.white, 20); }
                    break;
                case FightEventType.Whiff:
                    Comment("miss");
                    Sfx.Play("whoosh", 0.35f, Random.Range(0.75f, 0.9f)); if (mine) Pop(views[1].HeadPoint, "OUT OF RANGE", new Color(0.8f, 0.8f, 0.85f), 18); break;
                case FightEventType.Knockdown:
                    Comment("down",true);
                    Reel.Mark(Highlights.Knockdown, "KNOCKDOWN", Stamp(), Engine.F[1 - e.Who].Name, e.Who == 1);
                    SetBanner(e.Who == 1 ? "KNOCKDOWN!" : "YOU'RE DOWN!", 1.6f); slowUntil = Time.unscaledTime + 0.7f; shake = 0.35f; Buzz(this, 2); Sfx.Play("heavy", 1f, 0.85f); CountShown = 0; views[e.Who].OnKnockdown(); Crowd.React(1f); break;
                case FightEventType.Cut:
                    Comment("cut");
                    SetBanner(mine ? "YOU'RE CUT!" : "CUT!", 1.1f); Crowd.React(0.4f); spray.Burst(views[e.Who].HeadPoint, (views[e.Who].Root.position - views[1 - e.Who].Root.position).normalized, 30, true); break;
                case FightEventType.CountTick: CountShown = (int)e.Value; Sfx.Play("pulse", mine ? .6f : .26f); Call(Calls.Count((int)e.Value)); break;
                case FightEventType.Rising: views[e.Who].OnRise(e.Value); break;
                case FightEventType.GotUp: recoveryCall = Engine.Time + 1.6f; Crowd.React(0.7f); boxAt = Time.time + 0.7f; break;   // the last number gets said first
                case FightEventType.RoundStart: nextComment = Engine.Time + 1.9f; CountShown = -1; views[0].Snap(); views[1].Snap(); referee.Snap(); if (e.Value > 1) { SetBanner("ROUND " + (int)e.Value, 1.5f); Sfx.Play("bell"); Call("Box!"); } break;
                case FightEventType.ClinchStart: SetBanner("CLINCH", 0.8f); Sfx.Play("block", 0.8f, 0.7f); break;
                case FightEventType.Step: Sfx.Play("whoosh", 0.16f, 1.6f); break;   // boots on canvas
                case FightEventType.Taunt:
                    if (!e.Flag) { Sfx.Shout("ooh", 0.3f); break; }   // the hall sees what they are doing
                    Crowd.React(0.75f); Sfx.Shout("applause", 0.45f);   // and loves it when they get away with it
                    if (mine) { Bows++; Pop(views[0].HeadPoint + Vector3.up * 0.2f, "SHOWTIME", Ui.Gold, 28, true); Buzz(this, 0); Reel.Mark(5f, "SHOWBOATING", Stamp(), Engine.F[0].Name, true, false); }
                    break;
                case FightEventType.ClinchBreak: SetBanner("BREAK!", 0.8f); Call("Break!"); break;
                case FightEventType.RoundEnd:
                    recoveryCall = 0;
                    ChatUsed = false;
                    Sfx.Play("bell"); SetBanner("END OF ROUND", 1.5f); Call("Time!");
                    if (Engine.Phase == Phase.Break) { card.Enqueue(("COACH", Engine.CanThrowTowel(0) ? Broadcast.Line("coach_stop") : Calls.CornerTip(Engine.F[0], Engine.F[1], Engine.RoundCards))); cardLeft = 1.4f; }
                    break;
                case FightEventType.FightEnd:
                    {
                        if (e.Who >= 0) views[e.Who].Victory(); Sfx.Play("bells"); Sfx.CrowdLevel(0.7f); Crowd.React(1f);
                        Paused = false;
                        var r = Engine.Result;
                        if ((r.Method == Method.KO || r.Method == Method.TKO) && !r.Towel && !r.OnCuts) Reel.Crown(r.Method == Method.KO ? "KNOCKOUT" : "THE STOPPAGE");
                        // Give the referee time to finish the count and wave off the fight.
                        if (r.Towel)
                        {
                            camBlend = 0;
                            var middle = (Pos(Engine.F[0]) + Pos(Engine.F[1])) * .5f;
                            var landing = middle + Vector3.Cross(Vector3.up,camDir) * .45f;
                            towel = Towel.Toss(1-r.Winner, Vector3.ClampMagnitude(landing,2.55f));
                            SetBanner("TOWEL IN",1.6f);
                        }
                        ResultAt = Time.unscaledTime + (r.Towel ? 1.9f : r.Method == Method.KO ? 1.38f : .72f);
                        if (r.Method != Method.KO) CountShown = -1;
                        if (r.Method == Method.TKO) Call(r.Towel ? "The towel is in. It's over!" : r.OnCuts ? "That's enough! The doctor says no more." : "That's it! Stop the fight!");
                        if (Billing.Sparring) break;
                        foreach (var line in Calls.Result(r, Billing, Engine.F[0].Name, Engine.F[1].Name)) card.Enqueue(("ANNOUNCER", line));
                        cardLeft = 1.5f;   // the referee finishes first
                        break;
                    }
            }
        }

        static Vector3 Pos(Fighter f) => new Vector3(f.X, 0, f.Z);
        /// Where a lens asked to stand at p can stand: never through the ropes.
        public static Vector3 InsideRopes(Vector3 p) { p.x = Mathf.Clamp(p.x, -3.25f, 3.25f); p.z = Mathf.Clamp(p.z, -3.25f, 3.25f); return p; }
        string Stamp() => "ROUND " + Engine.Round + "  •  " + (int)(Engine.RoundTime / 60f) + ":" + ((int)Engine.RoundTime % 60).ToString("00");
        static string Punch(Intent i, bool body) =>
            (i == Intent.Jab ? "JAB" : i == Intent.Cross ? "CROSS" : i == Intent.HookLeft ? "LEFT HOOK" : i == Intent.HookRight ? "RIGHT HOOK" : i == Intent.Uppercut ? "UPPERCUT" : "PUNCH") + (body ? " TO THE BODY" : "");

        void Layout()
        {
            // who the announcer is naming: the camera finds them and they lift a glove
            int named = Announced;
            for (int i = 0; i < 2; i++)
            {
                var (fx, fz) = Engine.Facing(i);
                views[i].Idle = intro; views[i].Saluting = named == i; views[i].Seat = Corners.Seat[i];
                corners.Prepare(Engine, views[i], i, Time.deltaTime);
                var facing = new Vector3(fx, 0, fz);
                if (Podium && podiumAt > 0 && Engine.Result != null && Engine.Result.Winner == i) facing = podiumFrom;   // the winner turns to the cameras
                views[i].Tick(Engine, i, views[1 - i], Pos(Engine.F[i]), facing);
                if (views[i].TakeImpact()) { shake = Mathf.Max(shake, 0.16f); Sfx.Play("thud", 0.9f); }   // the canvas takes the fall
            }
            if (cam == null) { referee.Tick(Engine, views[0], views[1], new Vector3(3f, 2f, -3f), Time.deltaTime); corners.Tick(Engine, views, new Vector3(3f, 2f, -3f), Time.deltaTime); return; }
            shake = Mathf.MoveTowards(shake, 0, Time.unscaledDeltaTime * 0.8f);
            // between rounds the pictures cut to your corner, and back again, as they would on television
            bool wanted = Corners.Shot(Engine);
            if (wanted != cornerShot) { cornerShot = wanted; camInit = false; }
            // a first-person lens has nowhere to go in a clinch, so the view steps outside until the break
            bool clinched = Engine.Phase == Phase.Fighting && Engine.Time < Engine.F[0].ClinchUntil;
            camBlend = Mathf.MoveTowards(camBlend, Cam == CamMode.FirstPerson && towel == null && !clinched && !intro && !cornerShot && !Podium ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (cornerShot) camBlend = 0;
            var h0 = views[0].Root.position; var h1 = views[1].Root.position;
            var line = h1 - h0; line.y = 0; float gap = line.magnitude;
            if (gap > 0.05f) camDir = camInit ? Vector3.Slerp(camDir, line / gap, Time.unscaledDeltaTime * 5f) : line / gap;   // the view swings round as you circle
            var right = Vector3.Cross(Vector3.up, camDir);

            // three-quarter view from behind your shoulder: you left of centre, the opponent clear on the punching side
            var mid = (h0 + h1) * 0.5f; float back = 2.94f + Mathf.Max(0, gap - 0.9f) * 0.49f;
            var tpPos = mid + (right * .83f - camDir * .56f) * back + Vector3.up * 1.57f;
            var tpLook = mid - camDir * .08f + Vector3.up * 1.05f;   // headroom for the health bars
            var fpPos = views[0].HeadPoint + camDir * 0.08f + Vector3.up * 0.03f; var fpLook = views[1].HeadPoint - Vector3.up * 0.18f;
            var away = fpPos - views[1].HeadPoint; away.y = 0;
            if (!Engine.F[1].Down && away.magnitude < 0.7f) fpPos += away.normalized * Mathf.Min(0.7f - away.magnitude, 0.12f);   // ease off their gloves, but never back behind your own neck, where you would see into it
            fpLook.y = Mathf.Min(fpLook.y, fpPos.y + 0.05f * Vector2.Distance(new Vector2(fpPos.x, fpPos.z), new Vector2(fpLook.x, fpLook.z)));   // ducking, you watch their body: barely any upward tilt, or you stare up under their elbows
            if (Engine.F[0].Down) { fpPos = views[0].HeadPoint + Vector3.up * 0.1f; fpLook = referee.HeadPoint - Vector3.up * 0.04f; tpPos += Vector3.up * 0.5f - camDir * 0.5f; }   // on the canvas, your eyes follow the man counting, wherever the other one has gone
            // the count is theirs: come in side-on to whoever is on the canvas and stay with them until they stand
            int down = Engine.F[0].Down ? 0 : Engine.F[1].Down ? 1 : -1;
            bool counting = down >= 0 && (Engine.Phase == Phase.Counting || Engine.Phase == Phase.Over);
            if (counting)
            {
                var focus = views[down].ChestPoint; focus.y = 0;
                if (!wasCounting)
                {   // chosen once, as they fall: side-on to them, from the side you were watching, leaning to mid-ring
                    var from = camPos - focus; from.y = 0; from.Normalize();
                    var side = (views[down].LieRight + views[down].Root.right).normalized;   // between how they lie and how they will stand
                    if (Vector3.Dot(side, from - focus * 0.6f) < 0) side = -side;
                    countDir = (side * 0.9f + from * 0.25f - focus * 0.35f).normalized;
                }
                tpPos = focus + countDir * 3f + Vector3.up * 1.9f;
                tpPos.x = Mathf.Clamp(tpPos.x, -3.2f, 3.2f); tpPos.z = Mathf.Clamp(tpPos.z, -3.2f, 3.2f);   // never through the ropes
                tpLook = focus + Vector3.up * 0.85f;
            }
            wasCounting = counting;
            if (intro)
            {   // the tour: round the ring, then each boxer as they are named
                if (named < 0) { float turn = introAge * 0.22f - 0.6f; tpPos = mid + new Vector3(Mathf.Sin(turn), 0, -Mathf.Cos(turn)) * 5f + Vector3.up * 2.9f; tpLook = mid + Vector3.up * 0.9f; }
                else { var man = views[named].Root; tpPos = man.position + man.forward * 1.5f + man.right * (named == 0 ? 0.9f : -0.9f) + Vector3.up * 1.75f; tpLook = man.position + Vector3.up * 1.4f; }
            }
            float close = cornerShot && Corners.Resting(Engine) ? Mathf.SmoothStep(0, 1, (Engine.Config.BreakSeconds - Engine.BreakLeft - 1.22f) / .85f)
                * Mathf.SmoothStep(0, 1, (Engine.BreakLeft - Corners.StandAt) / .7f) : 0;
            if (cornerShot)
            {   // from inside the ring, on the other side from your coach
                var seat = Corners.Seat[0]; var toRing = -seat.normalized; var aside = Vector3.Cross(Vector3.up, toRing);
                tpPos = seat + toRing * 2.15f - aside * 1.05f + Vector3.up * 1.6f; tpLook = seat + Vector3.up * .88f;
                tpPos = Vector3.Lerp(tpPos, seat + toRing * 1.38f - aside * .83f + Vector3.up * 1.29f, close);
                tpLook = Vector3.Lerp(tpLook, views[0].HeadPoint - Vector3.up * .135f + aside * .10f, close);
            }
            if (Podium)
            {   // the cards have the right of the screen: whoever won stands in the left of it, seen from the middle of the ring as the lens drifts
                int w = Engine.Result != null ? Engine.Result.Winner : -1;
                var who = w >= 0 ? views[w].Root.position : mid; who.y = 0;
                if (podiumAt <= 0)
                {   // from the side the fight was being watched from, leaning to mid-ring so there is always room to stand back
                    podiumAt = Time.unscaledTime; var seenFrom = camPos - who; seenFrom.y = 0; float off = who.magnitude;
                    var wish = (seenFrom.normalized - (off > 0.01f ? who / off : Vector3.zero) * (Mathf.Clamp01(off / 1.2f) * 1.6f)).normalized;
                    if (wish.sqrMagnitude < 0.5f) wish = -camDir;
                    podiumFrom = wish;
                    if (w >= 0 && !Engine.F[1 - w].Down)
                    {   // but never over the beaten one's shoulder: of the ways round, the nearest to that which keeps them out of the picture through the whole drift
                        var them = views[1 - w].Root.position - who; them.y = 0; float best = float.MinValue;
                        for (int n = 0; n < 16; n++)
                        {
                            var dir = Quaternion.Euler(0, n * 22.5f, 0) * wish; float score = Vector3.Dot(dir, wish);
                            for (int s = -1; s <= 1; s++)
                            {
                                var lens = InsideRopes(who + Quaternion.Euler(0, s * 22f, 0) * dir * 4f) - who; float far = Mathf.Max(lens.magnitude, 0.01f); lens /= far;
                                float along = Vector3.Dot(them, lens), aside = (them - lens * along).magnitude;
                                score += far * 0.5f - Mathf.Max(0f, along) * 0.2f - (along > -0.3f && along < far ? Mathf.Clamp01(1.5f - aside) * 6f : Mathf.Clamp01(0.8f - aside) * 1.2f);   // not in front, and better beside than straight behind   // room to stand back; them behind the winner sooner than beside
                            }
                            if (score > best) { best = score; podiumFrom = dir; }
                        }
                    }
                }
                var from = Quaternion.Euler(0, Mathf.Sin((Time.unscaledTime - podiumAt) * 0.21f) * 22f, 0) * podiumFrom;
                tpPos = InsideRopes(who + from * (w >= 0 ? 4f : 4.7f)) + Vector3.up * 1.5f;
                var subject = who + Vector3.up * 1.18f; var seen = subject - tpPos; var past = Vector3.Cross(Vector3.up, seen).normalized;
                tpLook = subject + past * (seen.magnitude * Mathf.Tan(16.5f * Mathf.Deg2Rad) * cam.aspect * PodiumShift);   // looking past them puts them left of centre
            }
            var pos = Vector3.Lerp(tpPos, fpPos, camBlend); var look = Vector3.Lerp(tpLook, fpLook, camBlend);
            float clock = Time.unscaledTime * 36f;
            var jolt = new Vector3(Mathf.Sin(clock), Mathf.Cos(clock * .73f) * .72f, Mathf.Sin(clock * 1.13f) * .4f) * (shake * .42f);
            pos += jolt * (1f - camBlend); look += jolt * camBlend;   // at your own eyes it is your sight that jars: the lens stays in your head
            if (!camInit) { camPos = pos; camLook = look; camInit = true; }
            float k = Mathf.Lerp(Podium ? 2.4f : counting ? 3.5f : intro ? 4f : 10f, 30f, camBlend);   // an easy swing in for a knockdown, and for the winner
            bool floored = Engine.F[0].Down && camBlend >= 1f; var gaze = camLook - camPos;
            camPos = camBlend >= 1f ? pos : Vector3.Lerp(camPos, pos, Time.unscaledDeltaTime * k);
            camLook = floored ? camPos + Vector3.Slerp(gaze, look - camPos, Time.unscaledDeltaTime * 10f)   // the gaze rides with your head, or it lags behind and loses him
                : Vector3.Lerp(camLook, look, Time.unscaledDeltaTime * (Engine.F[0].Down ? Mathf.Min(k, 6f) : k));
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(camLook - camPos, Vector3.up));   // aimed from where the lens is, so a swing keeps its subject
            Venue.Open(camPos, h0, h1, !intro);
            referee.Tick(Engine, views[0], views[1], camPos, Time.deltaTime, PodiumFrom);   // after the lens has moved: he must know which side not to stand on
            corners.Tick(Engine, views, camPos, Time.deltaTime);
            if (lens != null) lens.Focus = camBlend > .85f ? 1f : Vector3.Distance(camPos, camLook) + (intro && named < 0 ? 1 : .48f);
            cam.nearClipPlane = 0.05f; float field = Podium ? 33f : cornerShot ? Mathf.Lerp(48f, 32f, close) : counting ? 42f : intro ? named >= 0 ? 34f : 47f : 41f;
            cam.fieldOfView = Mathf.Lerp(field, 68f, camBlend);
            // arms alone only while the lens is at your eyes: further out it would film your own head, or arms with no body
            views[0].SetFirstPerson(Vector3.Distance(camPos, views[0].HeadPoint) < 0.3f);
            Input.FoeHead = cam.WorldToScreenPoint(views[1].HeadPoint); Input.FoeChest = cam.WorldToScreenPoint(views[1].ChestPoint);
            // the stick is screen-relative: express "screen up" and "screen right" as (strafe, advance) for the engine
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized; var across = Vector3.Cross(Vector3.up, forward);
            var (tx, tz) = Engine.Facing(0); var toFoe = new Vector3(tx, 0, tz); var foeRight = Vector3.Cross(Vector3.up, toFoe);
            Input.UpAxis = new Vector2(Vector3.Dot(forward, foeRight), Vector3.Dot(forward, toFoe));
            Input.RightAxis = new Vector2(Vector3.Dot(across, foeRight), Vector3.Dot(across, toFoe));
        }

        void OnApplicationPause(bool p) { if (p && Active) { Paused = Engine.Phase != Phase.Over; Broadcast.Stop(); } }
        static void Buzz(FightPresenter fp, int strength)
        {   // a knockdown is never swallowed by the gap kept between taps
            if (!Haptics || strength < 2 && Time.unscaledTime < fp.nextBuzz) return;
            fp.nextBuzz = Time.unscaledTime + 0.1f; Haptic.Tap(strength);
        }

        void ClearTowel()
        {
            if (towel != null) Destroy(towel.gameObject);
            towel = null;
        }
        void OnDestroy() => ClearTowel();

        public void End()
        {
            ClearTowel(); Reel?.Stop(); Podium = false;
            Link = Input.Remote = null;
            Active = Paused = false;
            Time.timeScale = 1f; card.Clear(); Broadcast.Stop();
            if (views != null) foreach (var view in views) view.Root.gameObject.SetActive(false);
            if (referee != null) referee.Root.gameObject.SetActive(false);
            corners?.Hide();
            spray?.Clear();
            Venue.UseGym(false); Venue.Open(default, default, default, false);
        }
    }
}
