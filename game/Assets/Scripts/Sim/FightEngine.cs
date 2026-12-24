using System;
using System.Collections.Generic;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    /// Deterministic, UnityEngine-free fight simulation. Drive with Act()/SetGuard()/Fighter.Advance+Strafe and Update(dt).
    public sealed partial class FightEngine
    {
        public const float RingHalf = 2.95f;              // how far a fighter's centre can get from the middle
        public const float MinGap = 0.75f, Span = 0.8f;   // metres; Distance 0..1 maps to MinGap..MinGap+Span
        public readonly Fighter[] F = new Fighter[2];
        public readonly FightConfig Config;
        public Phase Phase { get; private set; }
        public int Round { get; private set; }
        public float Time { get; private set; }
        public float RoundTime { get; private set; }
        public float BreakLeft { get; private set; }
        public FightResult Result { get; private set; }
        public readonly List<FightEvent> Events = new List<FightEvent>();
        public readonly List<Flight> Flights = new List<Flight>();
        public readonly List<int[]> RoundCards = new List<int[]>(); // per round: {j0a,j0b,j1a,j1b,j2a,j2b}

        readonly Random rng;
        int flightId;
        int downWho = -1, holder = -1;   // who started the clinch now running

        public FightEngine(Fighter a, Fighter b, FightConfig cfg)
        {
            F[0] = a; F[1] = b; Config = cfg; rng = new Random(cfg.Seed);
            StartRound();
        }

        // ---- ring geometry ----
        public float Gap { get { float dx = F[1].X - F[0].X, dz = F[1].Z - F[0].Z; return (float)Math.Sqrt(dx * dx + dz * dz); } }

        /// Range in reach units (0 = chest to chest, 0.7 = jab range). Setting it moves both fighters along the line between them.
        public float Distance
        {
            get => (Gap - MinGap) / Span;
            set
            {
                float g = MinGap + Math.Max(0f, value) * Span; var (fx, fz) = Facing(0);
                float lx = RingHalf - Math.Abs(fx) * g * .5f, lz = RingHalf - Math.Abs(fz) * g * .5f;
                float mx = Clamp((F[0].X + F[1].X) * .5f, -lx, lx), mz = Clamp((F[0].Z + F[1].Z) * .5f, -lz, lz);
                F[0].X = mx - fx * g * .5f; F[0].Z = mz - fz * g * .5f; F[1].X = mx + fx * g * .5f; F[1].Z = mz + fz * g * .5f;
            }
        }

        /// Unit vector from a fighter to the opponent.
        public (float x, float z) Facing(int who)
        {
            float dx = F[1 - who].X - F[who].X, dz = F[1 - who].Z - F[who].Z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            return d < 1e-4f ? (who == 0 ? 1f : -1f, 0f) : (dx / d, dz / d);
        }

        void PlaceCentre()
        {
            float g = MinGap + Config.StartDistance * Span;
            F[0].X = -g * .5f; F[1].X = g * .5f; F[0].Z = F[1].Z = 0f;
            foreach (var f in F) { f.Dash = f.DashSide = 0; f.Advance = f.Strafe = 0; }
        }

        void Keep(Fighter f) { f.X = Clamp(f.X, -RingHalf, RingHalf); f.Z = Clamp(f.Z, -RingHalf, RingHalf); }

        float MoveSpeed(int who)
        {
            var f = F[who];
            float v = (0.9f + 1.7f * f.Stats.Speed / 100f) * (0.65f + 0.35f * f.Stamina / 100f);
            v *= Clamp(1f + (1f - f.Body.Girth) * 0.6f, 0.94f, 1.06f);   // lean frames are quicker on their feet
            if (f.Body.Known && f.Stats.Style == Style.Puncher) v *= 0.94f;   // a puncher plants
            if (GuardActive(who)) v *= 0.7f;
            if (Time < f.RecoverUntil) v *= 0.7f;   // feet keep working while the hands do
            if (Time < f.DuckUntil) v *= 0.35f;
            if (f.Daze > 65f) v *= 0.6f;
            return v;
        }

        void Move(int who, float dt)
        {
            var f = F[who];
            if (f.Down || Time < f.ClinchUntil) { f.Dash = f.DashSide = 0; return; }
            var (fx, fz) = Facing(who);
            if (f.DashSide != 0)
            {   // a step off the line goes round the opponent, the way circling does
                float s = Math.Sign(f.DashSide) * Math.Min(Math.Abs(f.DashSide), f.DashRate * dt);
                f.DashSide -= s; var o = F[1 - who]; float rx = f.X - o.X, rz = f.Z - o.Z, th = -s / Math.Max(Gap, 0.9f);
                float c = (float)Math.Cos(th), sn = (float)Math.Sin(th);
                f.X = o.X + rx * c + rz * sn; f.Z = o.Z - rx * sn + rz * c; (fx, fz) = Facing(who);
            }
            if (f.Dash != 0)
            {
                float s = Math.Sign(f.Dash) * Math.Min(Math.Abs(f.Dash), f.DashRate * dt);
                f.Dash -= s; f.X += fx * s; f.Z += fz * s;
            }
            float a = f.Advance, side = f.Strafe, len = (float)Math.Sqrt(a * a + side * side);
            if (f.TauntLive)
            {   // rooted while they commit to it; walking off afterwards gives it up
                if (Time < f.TauntUntil - (TauntSeconds - TauntCommit)) len = 0; else if (len > 0.5f) CancelTaunt(f);
            }
            if (len > 0.01f)
            {
                if (len > 1f) { a /= len; side /= len; len = 1f; }
                float v = MoveSpeed(who) * dt;
                // styles only count for a fighter with a known frame, so older fights replay exactly: the out-boxer backs up and circles freely,
                // the swarmer comes forward faster, the counter-puncher gives ground more easily than most
                var style = f.Stats.Style; bool own = f.Body.Known;
                if (a < 0) a *= own && style == Style.Boxer ? 1f : own && style == Style.Counter ? 0.92f : 0.8f;
                else if (own && style == Style.Swarmer) a *= 1.12f;
                if (own && style == Style.Boxer) side *= 1.15f;
                f.X += fx * a * v; f.Z += fz * a * v;
                if (side != 0)
                {   // circle the opponent: positive strafe goes to this fighter's right
                    var o = F[1 - who]; float rx = f.X - o.X, rz = f.Z - o.Z, th = -side * v * 0.9f / Math.Max(Gap, 0.9f);
                    float c = (float)Math.Cos(th), sn = (float)Math.Sin(th);
                    f.X = o.X + rx * c + rz * sn; f.Z = o.Z - rx * sn + rz * c;
                }
                f.Stamina = Math.Max(0, f.Stamina - 0.5f * len * dt);
            }
            Keep(f);
        }

        /// Bodies cannot overlap; whoever is on the ropes stays and the other gives way.
        void Separate()
        {
            if (Gap >= MinGap) return;
            var (fx, fz) = Facing(0); float push = (MinGap - Gap) * .5f;
            F[0].X -= fx * push; F[0].Z -= fz * push; F[1].X += fx * push; F[1].Z += fz * push;
            Keep(F[0]); Keep(F[1]);
            float rest = MinGap - Gap; if (rest <= 0.001f) return;
            bool aStuck = Math.Abs(F[0].X) >= RingHalf - .001f || Math.Abs(F[0].Z) >= RingHalf - .001f;
            var g = F[aStuck ? 1 : 0]; float sg = aStuck ? 1f : -1f;
            g.X += fx * rest * sg; g.Z += fz * rest * sg; Keep(g);
        }

        // ---- tuning tables ----
        public static bool IsPunch(Intent i) => i == Intent.Jab || i == Intent.Cross || i == Intent.HookLeft || i == Intent.HookRight || i == Intent.Uppercut;
        static bool IsHook(Intent i) => i == Intent.HookLeft || i == Intent.HookRight;
        static float Base(Intent i) => i == Intent.Jab ? 4f : i == Intent.Cross ? 9f : IsHook(i) ? 11f : i == Intent.Uppercut ? 12f : 0f;
        static float Windup(Intent i) => i == Intent.Jab ? .12f : i == Intent.Cross ? .22f : IsHook(i) ? .28f : .30f;
        static float Recover(Intent i) => i == Intent.Jab ? .15f : i == Intent.Cross ? .30f : IsHook(i) ? .35f : .38f;
        static float Cost(Intent i) => i == Intent.Jab ? 2f : i == Intent.Cross ? 5f : IsHook(i) ? 6f : 7f;
        static float Reach(Intent i) => i == Intent.Jab ? .7f : i == Intent.Cross ? .62f : IsHook(i) ? .52f : .42f;
        public static float ReachMetres(Intent i) => MinGap + Reach(i) * Span;
        /// How far this fighter's punch carries: longer arms, longer range.
        public float ReachMetres(int who, Intent i) => MinGap + Reach(i) * Span * F[who].Body.ReachK;
        static float Lunge(Intent i) => i == Intent.Jab ? .55f : i == Intent.Cross ? .5f : IsHook(i) ? .4f : .3f;

        public const float ClinchRange = 0.5f, ClinchSeconds = 2.4f;   // range in reach units
        public bool CanClinch(int who) => CanAct(who) && holder < 0 && !F[1 - who].Down && Time >= F[who].ClinchReadyAt && Distance <= ClinchRange;

        public bool CanAct(int who)
        {
            var f = F[who];
            return Phase == Phase.Fighting && !f.Down && Time >= f.RecoverUntil && Time >= f.ClinchUntil;
        }

        /// Slips and ducks: any time your own punch is not still on its way.
        public bool CanDodge(int who)
        {
            var f = F[who];
            if (Phase != Phase.Fighting || f.Down || Time < f.ClinchUntil || Time < f.DodgeReadyAt || f.Stamina < 3 || Committed(f)) return false;
            foreach (var fl in Flights) if (fl.Who == who) return false;
            return true;
        }

        public bool GuardActive(int who)
        {
            var f = F[who];
            return f.GuardInput && !f.TauntLive && !f.Down && Time >= f.RecoverUntil && Time >= f.ClinchUntil && (f.Stamina > 0 || f.Human);
        }

        public bool TryGetIncoming(int defender, out Flight flight)
        {
            foreach (var fl in Flights) if (fl.Who != defender) { flight = fl; return true; }
            flight = null; return false;
        }

        public const float ParryWindow = 0.14f, ParryRearm = 0.35f;
        /// The doctor stops a fight, at the end of the round, when a fighter carries this many open cuts.
        public const int MaxCuts = 3;

        public void SetGuard(int who, bool up)
        {
            var f = F[who];
            if (up && f.TauntLive) { if (Committed(f)) return; CancelTaunt(f); }   // hands up again: the show is over
            if (up && !f.GuardInput) f.GuardSince = Time - f.GuardDroppedAt >= ParryRearm ? Time : -99f;   // tapping guard cannot spam parries
            if (!up && f.GuardInput) f.GuardDroppedAt = Time;
            f.GuardInput = up;
        }

        /// The corner is done early: just time for the round to be called.
        public void SkipBreak() { if (Phase == Phase.Break) BreakLeft = Math.Min(BreakLeft, 3.2f); }

        public bool CanThrowTowel(int who)
        {
            if ((uint)who > 1 || (Phase != Phase.Fighting && Phase != Phase.Break)) return false;
            var f = F[who];
            return f.Health <= 30 || f.KnockdownsFight >= 2 || f.Cuts >= 2;
        }

        public bool ThrowTowel(int who)
        {
            if (!CanThrowTowel(who)) return false;
            Finish(new FightResult { Winner = 1 - who, Method = Method.TKO, Towel = true, Round = Round, RoundTime = RoundTime });
            return true;
        }

        /// One choice per break.
        public bool CornerWork(int who, Corner c)
        {
            var f = F[who];
            if (Phase != Phase.Break || f.CornerUsed) return false;
            f.CornerUsed = true; f.CornerChoice = c;
            if (c == Corner.Water) f.Stamina = Math.Min(f.Wind, f.Stamina + 30f);
            else if (c == Corner.Ice) { f.Health = Math.Min(100f, f.Health + 8f); f.EyeL *= 0.6f; f.EyeR *= 0.6f; }
            else if (f.Cuts > 0) f.CutLeft.RemoveAt(f.Cuts - 1);
            return true;
        }

        public bool Act(int who, Intent intent, float power = 1f, bool body = false)
        {
            var f = F[who];
            if (intent == Intent.SlipLeft || intent == Intent.SlipRight || intent == Intent.Duck)
            {
                if (!CanDodge(who)) return false;
                CancelTaunt(f);
                f.Stamina -= 3; f.RecoverUntil = Math.Max(f.RecoverUntil, Time + 0.15f);
                float hold = intent == Intent.Duck ? 0.5f : 0.45f;
                // a human who answers a punch they can see is covered until it arrives, however early they press
                if (f.Human && TryGetIncoming(who, out var inc)) hold = Math.Max(hold, inc.Remaining + 0.08f);
                if (intent == Intent.Duck) { f.DuckUntil = Time + hold; f.DodgeReadyAt = Time + Math.Max(0.7f, hold); }
                else { f.SlipSide = intent == Intent.SlipLeft ? -1 : 1; f.SlipUntil = Time + hold; f.DodgeReadyAt = Time + Math.Max(0.65f, hold); }
                return true;
            }
            if (intent == Intent.StepIn || intent == Intent.StepOut || intent == Intent.StepLeft || intent == Intent.StepRight) return Step(who, intent);
            if (!CanAct(who)) return false;
            power = Math.Max(0.15f, Math.Min(1f, power));
            if (IsPunch(intent))
            {
                CancelTaunt(f);
                f.Stamina = Math.Max(0, f.Stamina - Cost(intent) * (0.6f + 0.8f * power));
                // a slow player's punch still starts the moment it is tapped: their slowness shows in the hands coming back
                float quick = f.SpeedFactor, w = Windup(intent) * (f.Human ? Math.Min(1f, quick) : quick) + f.Tell;
                f.RecoverUntil = Time + w + Recover(intent) * quick;
                f.Thrown++; f.RoundThrown++;
                float excess = Gap - ReachMetres(who, intent);
                // step in with it, a little past just-in-range, so a small back-step does not make a tapped punch fall short
                if (f.Human && excess > -0.15f && excess <= Lunge(intent) * f.Body.ReachK) { f.Dash = excess + 0.17f; f.DashRate = f.Dash / Math.Max(0.06f, w * 0.7f); }
                Flights.Add(new Flight { Id = ++flightId, Who = who, Intent = intent, Power = power, Total = w, Remaining = w, Body = body });
                Emit(FightEventType.Thrown, who, intent, power, false, body);
                return true;
            }
            switch (intent)
            {
                case Intent.Taunt:
                    if (!CanTaunt(who)) return false;
                    f.TauntLive = true; f.TauntUntil = Time + TauntSeconds; f.TauntReadyAt = Time + 10f; f.TauntKind = f.Taunts++ % 3;
                    f.GuardInput = false; f.GuardDroppedAt = Time; f.RecoverUntil = Time + TauntCommit;
                    Emit(FightEventType.Taunt, who, Intent.Taunt, f.TauntKind);
                    return true;
                case Intent.Clinch:
                    if (!CanClinch(who)) return false;
                    holder = who; f.ClinchReadyAt = Time + (f.Human ? 10f : 18f); Distance = 0f;
                    F[0].ClinchUntil = F[1].ClinchUntil = Time + ClinchSeconds;
                    foreach (var x in F) { x.Dash = x.DashSide = 0; x.GuardDroppedAt = Time; CancelTaunt(x); }
                    Flights.Clear(); Emit(FightEventType.ClinchStart, who);
                    return true;
                case Intent.Block:
                    SetGuard(who, true); return true;
            }
            return false;
        }

        public const float MaxMash = 3.5f;
        public void Mash(int who)
        {
            var f = F[who];
            if (!f.Down || f.MashedCounts >= MaxMash) return;
            f.MashedCounts += 0.12f; f.GetUpAt = Math.Max(3.5f, f.GetUpAt - 0.12f);
        }

        public void DrainEvents(List<FightEvent> into) { into.AddRange(Events); Events.Clear(); }

        // ---- quick steps: the dance ----
        /// Feet are free even while the hands come back, but not while their own punch is still on its way.
        public bool CanStep(int who)
        {
            var f = F[who];
            if (Phase != Phase.Fighting || f.Down || Time < f.ClinchUntil || Time < f.StepReadyAt || f.Stamina < 2 || Committed(f)) return false;
            foreach (var fl in Flights) if (fl.Who == who) return false;
            return true;
        }

        bool Step(int who, Intent intent)
        {
            if (!CanStep(who)) return false;
            var f = F[who]; var style = f.Stats.Style; bool own = f.Body.Known;
            CancelTaunt(f);
            f.Stamina -= own && style == Style.Boxer ? 1.4f : 2f;
            f.StepReadyAt = Time + 0.45f * f.SpeedFactor * (own && style == Style.Boxer ? 0.8f : own && style == Style.Puncher ? 1.15f : 1f);
            float far = 0.4f * (!own ? 1f : style == Style.Boxer ? 1.15f : style == Style.Puncher ? 0.9f : style == Style.Swarmer && intent == Intent.StepIn ? 1.1f : 1f);
            f.DashRate = 3f;
            if (intent == Intent.StepIn) f.Dash = far;
            else if (intent == Intent.StepOut) f.Dash = -far;
            else
            {
                f.DashSide = intent == Intent.StepRight ? far : -far;
                // stepping off the line is a slip that goes somewhere
                if (CanDodge(who)) { f.SlipSide = intent == Intent.StepRight ? 1 : -1; f.SlipUntil = Time + 0.24f; f.DodgeReadyAt = Time + 0.5f; }
            }
            Emit(FightEventType.Step, who, intent, intent == Intent.StepIn ? 0 : intent == Intent.StepOut ? 1 : intent == Intent.StepLeft ? 2 : 3);
            return true;
        }

        // ---- showboating ----
        public const float TauntSeconds = 1.3f, TauntCommit = 0.45f;
        /// In the first part of a taunt there is no taking it back.
        bool Committed(Fighter f) => f.TauntLive && Time < f.TauntUntil - (TauntSeconds - TauntCommit);

        public bool CanTaunt(int who)
        {
            var f = F[who];
            if (!CanAct(who) || f.TauntLive || F[1 - who].Down || Time < f.TauntReadyAt) return false;
            foreach (var fl in Flights) if (fl.Who == who) return false;
            return true;
        }

        void CancelTaunt(Fighter f) { if (f.TauntLive) { f.TauntLive = false; f.TauntUntil = Time; } }

        /// Carried off: a breather, a swagger in the next punch, the crowd and the judges on their side, and an opponent with something to prove.
        void CompleteTaunt(int who)
        {
            var f = F[who]; f.TauntLive = false;
            f.Stamina = Math.Min(Math.Max(f.Wind, f.Stamina), f.Stamina + 8f); f.SwaggerUntil = Time + 6f; F[1 - who].RattledUntil = Time + 5f;
            if (f.RoundTaunts < 2) f.RoundTaunts++;
            Emit(FightEventType.Taunt, who, Intent.Taunt, f.TauntKind, true);
        }

        /// What two frames do to one punch. Crowded straights lose their snap; a puncher with the feet set hits harder; the shorter one digs
        /// to the body and comes up under the chin, the taller one punches down the pipe; and weight tells. 1 for an unknown frame.
        float Frame(Fighter a, Fighter d, Intent i, bool body)
        {
            if (!a.Body.Known) return 1f;
            float k = 1f; bool straight = i == Intent.Jab || i == Intent.Cross;
            if (straight && Gap < MinGap + 0.55f * Reach(i) * Span * a.Body.ReachK) k *= 0.75f;
            if (a.Stats.Style == Style.Puncher && Math.Abs(a.Advance) + Math.Abs(a.Strafe) < 0.2f && a.Dash == 0 && a.DashSide == 0) k *= 1.06f;
            if (!d.Body.Known) return k;
            int taller = a.Body.HeightCm - d.Body.HeightCm;
            if (taller < 0 && body) k *= 1f + Math.Min(0.10f, -taller * 0.01f);
            else if (taller < 0 && i == Intent.Uppercut) k *= 1f + Math.Min(0.08f, -taller * 0.008f);
            else if (taller > 0 && straight && !body) k *= 1f + Math.Min(0.05f, taller * 0.005f);
            return k * Clamp((float)Math.Sqrt(a.Body.WeightKg / d.Body.WeightKg), 0.9f, 1.12f);
        }

        void Emit(FightEventType t, int who, Intent i = Intent.None, float v = 0, bool flag = false, bool body = false) =>
            Events.Add(new FightEvent { Type = t, Who = who, Intent = i, Value = v, Flag = flag, Body = body });

        // ---- main loop ----
        public void Update(float dt)
        {
            if (Phase == Phase.Over) return;
            Time += dt;
            if (Phase == Phase.Break) { BreakLeft -= dt; if (BreakLeft <= 0) StartRound(); return; }
            if (Phase == Phase.Counting) { UpdateCount(dt); return; }

            RoundTime += dt;
            for (int i = 0; i < 2; i++)
            {
                var f = F[i];
                if (f.TauntLive && Time >= f.TauntUntil) CompleteTaunt(i);
                float regen = (4f + f.Stats.Stamina * 0.08f) * Clamp(1f + (1f - f.Body.Girth) * 0.5f, 0.95f, 1.05f);   // thick-set frames blow sooner
                if (Time < f.ClinchUntil) { }   // tied up: breath comes back as usual
                else if (GuardActive(i)) { regen *= 0.4f; f.Stamina = Math.Max(0, f.Stamina - 0.6f * dt); }
                else if (Time < f.RecoverUntil) regen *= 0.6f;
                f.Stamina = Math.Min(f.Wind, f.Stamina + regen * 0.35f * dt);
                if (Time - f.LastHitAt > 1f) f.Daze = Math.Max(0, f.Daze - 3f * (0.6f + f.Stats.Heart / 100f) * dt);
                Move(i, dt);
            }
            Separate();
            if (holder >= 0) Hold(dt);

            for (int k = Flights.Count - 1; k >= 0; k--)
            {
                var fl = Flights[k];
                fl.Remaining -= dt;
                if (fl.Remaining <= 0) { Flights.RemoveAt(k); Resolve(fl); if (Phase != Phase.Fighting) break; }
            }
            if (Phase == Phase.Fighting && RoundTime >= Config.RoundSeconds) EndRound();
        }

        /// Holding on clears the head of whoever grabbed; then the referee pulls them apart, both stepping back.
        void Hold(float dt)
        {
            var h = F[holder];
            h.Daze = Math.Max(0, h.Daze - 3f * dt);
            if (Time < h.ClinchUntil) return;
            foreach (var f in F) { f.Dash = -0.8f * Span * 0.5f; f.DashRate = 1.1f; f.RecoverUntil = Math.Max(f.RecoverUntil, Time + 0.35f); }
            Emit(FightEventType.ClinchBreak, holder); holder = -1;
        }

        void Resolve(Flight fl)
        {
            var a = F[fl.Who]; var d = F[1 - fl.Who]; var i = fl.Intent;
            if (d.Down) return;
            if (Gap > ReachMetres(fl.Who, i) + 0.001f) { a.Stamina = Math.Max(0, a.Stamina - 2f); Emit(FightEventType.Whiff, fl.Who, i); return; }

            // a slip beats everything but an uppercut; a duck beats anything aimed at the head but an uppercut
            bool slipping = Time < d.SlipUntil, ducking = Time < d.DuckUntil;
            if ((slipping || ducking) && i != Intent.Uppercut)
            {
                bool evaded;
                if (d.Human) evaded = slipping || !fl.Body;
                else
                {
                    float p = Clamp(0.8f + (d.Stats.Defense - a.Stats.Technique) / 400f, 0.55f, 0.95f);
                    if (fl.Body) p *= 0.5f;
                    evaded = rng.NextDouble() < p;
                }
                if (evaded)
                {
                    d.CounterUntil = Time + CounterWindow(d); a.RecoverUntil += 0.15f;
                    Emit(FightEventType.Evaded, fl.Who, i, 0, true, fl.Body); return;
                }
            }

            if (!d.Human)
            {   // the computer's head movement; a human defends with their own thumbs instead
                float acc = Clamp((a.Human ? 0.82f : 0.55f) + (a.Stats.Technique - d.Stats.Defense) / 250f + (a.Stats.Speed - d.Stats.Speed) / 500f, a.Human ? 0.45f : 0.2f, 0.97f);
                if (rng.NextDouble() > acc) { Emit(FightEventType.Evaded, fl.Who, i, 0, false, fl.Body); return; }
            }

            float stamF = 0.55f + 0.45f * a.Stamina / 100f;
            float raw = Base(i) * (0.4f + 0.6f * fl.Power) * (0.6f + 0.009f * a.Stats.Power) * stamF * a.Sting * Frame(a, d, i, fl.Body);
            bool counter = Time < a.CounterUntil;
            if (counter) raw *= 1.5f;

            if (GuardActive(1 - fl.Who) && !fl.Body && Time - d.GuardSince <= ParryWindow)
            {
                d.CounterUntil = Time + CounterWindow(d); a.RecoverUntil += 0.35f; a.Stamina = Math.Max(0, a.Stamina - 3f);
                Emit(FightEventType.Parried, fl.Who, i); return;
            }

            if (GuardActive(1 - fl.Who))
            {
                float mult = 0.12f + 0.3f * (1f - d.Stats.Defense / 100f);
                if (IsHook(i)) mult *= 1.3f; else if (i == Intent.Uppercut) mult *= 1.6f;
                if (fl.Body) { mult *= d.Human ? 1.3f : 1.6f; d.Wind = Math.Max(50f, d.Wind - raw * 0.04f); }
                d.Stamina = Math.Max(0, d.Stamina - raw * 0.35f);
                d.Health -= raw * mult * (d.Human ? 0.35f : 0.55f); if (!fl.Body) d.Daze += raw * mult;
                d.LastHitAt = Time;
                Emit(FightEventType.Blocked, fl.Who, i, raw * mult, false, fl.Body);
                if (d.Health <= 0) End(fl.Who, Method.TKO);
                return;
            }

            // clean. Caught showing off costs what a counter costs; a swagger is spent on the first punch that lands
            bool caught = d.TauntLive; if (caught) { CancelTaunt(d); if (!counter) raw *= 1.5f; }
            if (Time < a.SwaggerUntil) { raw *= 1.15f; a.SwaggerUntil = 0; }
            float dazeGain = raw * (3.75f - 0.01f * d.Stats.Chin) * (IsHook(i) || i == Intent.Uppercut ? 1.15f : 1f) * a.Sting * Clamp(1f - (d.Body.Girth - 1f) * 0.5f, 0.95f, 1.05f);   // beginners' opponents daze less too; thick-set frames soak it up
            if (fl.Body)
            {   // body work: less damage and daze, drains the tank
                d.Health -= raw * 0.3f; d.Daze += dazeGain * 0.45f;
                d.Stamina = Math.Max(0, d.Stamina - raw * 1.1f); d.Wind = Math.Max(50f, d.Wind - raw * 0.22f);
            }
            else { d.Health -= raw * 0.45f; d.Daze += dazeGain; }
            d.LastHitAt = Time;
            a.Landed++; a.RoundLanded++; a.RoundDamage += raw;
            bool left = i != Intent.Jab && i != Intent.HookLeft;   // a left hand reaches the right side of the one facing it
            if (fl.Body) { if (left) d.RibL += raw; else d.RibR += raw; }
            else if (left) d.EyeL += raw; else d.EyeR += raw;
            Emit(FightEventType.Hit, fl.Who, i, raw, counter || caught, fl.Body);
            if (!fl.Body && raw > 9f && rng.NextDouble() < 0.06) { d.CutLeft.Add(left); Emit(FightEventType.Cut, 1 - fl.Who); }

            if (d.Daze >= 100f) { Knockdown(1 - fl.Who); return; }
            if (d.Health <= 0) End(fl.Who, Method.TKO);
        }

        void Knockdown(int who)
        {
            var f = F[who];
            f.Down = true; f.Daze = 55f; f.Health = Math.Max(1f, f.Health - 8f); CancelTaunt(F[0]); CancelTaunt(F[1]);
            f.KnockdownsFight++; f.KnockdownsRound++;
            f.DownCount = 0; downWho = who; f.Rising = false;
            Flights.Clear();
            float pUp = Clamp(0.3f + f.Stats.Heart / 200f + f.Health / 250f - 0.1f * (f.KnockdownsFight - 1), 0.05f, 0.95f);
            // a failed roll lands just past 10, so frantic tapping can still beat the count
            f.GetUpAt = rng.NextDouble() < pUp ? 4f + (float)rng.NextDouble() * 4.5f : 10.5f + (float)rng.NextDouble() * 5f;
            f.MashedCounts = 0;
            Phase = Phase.Counting;
            Emit(FightEventType.Knockdown, who, Intent.None, f.KnockdownsFight);
            if (Config.ThreeKnockdownRule && f.KnockdownsRound >= 3) End(1 - who, Method.TKO);
        }

        void UpdateCount(float dt)
        {
            var f = F[downWho];
            // the fighter still standing walks to the neutral corner farther away
            var s = F[1 - downWho];
            float cx = (s.X - f.X) * -1f + (s.Z - f.Z) * 1f >= 0 ? -2.4f : 2.4f, cz = -cx;
            float dx = cx - s.X, dz = cz - s.Z, dist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (dist > 0.05f) { float v = Math.Min(dist, 1.35f * dt); s.X += dx / dist * v; s.Z += dz / dist * v; }

            int before = (int)f.DownCount;
            f.DownCount += dt / Config.SecondsPerCount;
            if ((int)f.DownCount != before) Emit(FightEventType.CountTick, downWho, Intent.None, (int)f.DownCount);
            // GetUpAt is the count at which they are back on their feet, so the climb starts before it
            if (!f.Rising && f.GetUpAt < 10f && f.DownCount < 10f && f.DownCount >= Math.Max(1.5f, f.GetUpAt - f.RiseSeconds / Config.SecondsPerCount))
            {
                f.Rising = true; f.UpAt = Math.Min(9.9f, Math.Max(f.GetUpAt, f.DownCount + 1.4f));
                Emit(FightEventType.Rising, downWho, Intent.None, (f.UpAt - f.DownCount) * Config.SecondsPerCount);
            }
            // the referee takes them to at least eight before letting it go on, from wherever the two of them are
            if (f.Rising && f.DownCount >= Math.Max(8f, f.UpAt))
            {
                f.Down = f.Rising = false; f.Stamina = Math.Max(5f, f.Stamina - 10f);
                f.RecoverUntil = Time + 0.6f; Phase = Phase.Fighting;
                Emit(FightEventType.GotUp, downWho); downWho = -1;
            }
            else if (!f.Rising && f.DownCount >= 10f) End(1 - downWho, Method.KO);
        }

        void StartRound()
        {
            Round++; RoundTime = 0; Phase = Phase.Fighting; Flights.Clear(); PlaceCentre(); holder = -1; F[0].ClinchUntil = F[1].ClinchUntil = 0;
            foreach (var f in F) { f.RoundLanded = f.RoundThrown = 0; f.RoundDamage = 0; f.KnockdownsRound = 0; f.Down = f.Rising = false; f.RoundTaunts = 0; }
            Emit(FightEventType.RoundStart, 0, Intent.None, Round);
        }

        void EndRound()
        {
            ScoreRound(); CancelTaunt(F[0]); CancelTaunt(F[1]);
            Emit(FightEventType.RoundEnd, 0, Intent.None, Round);
            Flights.Clear();
            if (F[0].Cuts >= MaxCuts || F[1].Cuts >= MaxCuts) { End(F[0].Cuts >= MaxCuts ? 1 : 0, Method.TKO); Result.OnCuts = true; return; }
            if (Round >= Config.Rounds) { Decide(); return; }
            Phase = Phase.Break; BreakLeft = Config.BreakSeconds;
            F[0].X = F[0].Z = -2.5f; F[1].X = F[1].Z = 2.5f;   // blue and red corners
            foreach (var f in F)
            {
                f.Stamina = Math.Min(f.Wind, f.Stamina + 30f); f.Wind = Math.Min(100f, f.Wind + 8f); f.CornerUsed = false; f.CornerChoice = null; f.Health = Math.Min(100f, f.Health + 5f);
                f.Daze = Math.Max(0f, f.Daze - 40f); f.Advance = f.Strafe = f.Dash = f.DashSide = 0;
            }
        }

        void ScoreRound()
        {
            var card = new int[6];
            // clean punches decide a round; when neither lands, the fighter doing the work takes it, so shelling up never wins
            float m0 = F[0].RoundDamage + 0.5f * F[0].RoundLanded + 0.02f * F[0].RoundThrown, m1 = F[1].RoundDamage + 0.5f * F[1].RoundLanded + 0.02f * F[1].RoundThrown;
            m0 += 1.5f * F[0].RoundTaunts; m1 += 1.5f * F[1].RoundTaunts;   // judges notice who is running the show
            for (int j = 0; j < 3; j++)
            {
                float d = (m0 - m1) / Math.Max(m0 + m1, 1f) + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                int s0 = 10, s1 = 10;
                if (Math.Abs(d) >= 0.04f || F[0].KnockdownsRound + F[1].KnockdownsRound > 0 || rng.NextDouble() < 0.5)
                {
                    int loser = Math.Abs(d) > 0.6f && Math.Abs(F[0].RoundDamage - F[1].RoundDamage) > 25f ? 8 : 9;   // 10-8 needs real punishment
                    if (d >= 0) s1 = loser; else s0 = loser;
                }
                s0 -= F[0].KnockdownsRound; s1 -= F[1].KnockdownsRound;
                card[j * 2] = s0; card[j * 2 + 1] = s1;
            }
            RoundCards.Add(card);
        }

        void Decide()
        {
            var r = new FightResult { Round = Round, RoundTime = RoundTime };
            int w0 = 0, w1 = 0;
            for (int j = 0; j < 3; j++)
            {
                int t0 = 0, t1 = 0;
                foreach (var c in RoundCards) { t0 += c[j * 2]; t1 += c[j * 2 + 1]; }
                r.Cards.Add(new[] { t0, t1 });
                if (t0 > t1) w0++; else if (t1 > t0) w1++;
            }
            if (w0 == w1) { r.Winner = -1; r.Method = Method.Draw; }
            else
            {
                r.Winner = w0 > w1 ? 0 : 1;
                int hi = Math.Max(w0, w1), lo = Math.Min(w0, w1);
                r.Method = hi == 3 ? Method.UD : (lo == 0 ? Method.MD : Method.SD);
            }
            Finish(r);
        }

        void End(int winner, Method m)
        {
            Finish(new FightResult { Winner = winner, Method = m, Round = Round, RoundTime = RoundTime });
        }

        void Finish(FightResult r)
        {
            if (Phase == Phase.Over) return;
            Result = r; Phase = Phase.Over; Flights.Clear();
            foreach (var f in F) { f.Advance = f.Strafe = f.Dash = f.DashSide = 0; CancelTaunt(f); }
            Emit(FightEventType.FightEnd, r.Winner, Intent.None, (float)r.Method);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
        static float CounterWindow(Fighter d) => d.Body.Known && d.Stats.Style == Style.Counter ? 1.1f : 0.9f;   // the counter-puncher's living
    }
}
