using System;
using System.Collections.Generic;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    /// Deterministic, UnityEngine-free fight simulation. Drive with Act()/SetGuard() and Update(dt).
    public sealed class FightEngine
    {
        public readonly Fighter[] F = new Fighter[2];
        public readonly FightConfig Config;
        public Phase Phase { get; private set; }
        public int Round { get; private set; }
        public float Time { get; private set; }
        public float RoundTime { get; private set; }
        public float BreakLeft { get; private set; }
        public float Distance = 0.6f; // 0 = clinch range, 1 = far
        public FightResult Result { get; private set; }
        public readonly List<FightEvent> Events = new List<FightEvent>();
        public readonly List<Flight> Flights = new List<Flight>();
        public readonly List<int[]> RoundCards = new List<int[]>(); // per round: {j0a,j0b,j1a,j1b,j2a,j2b}

        readonly Random rng;
        int flightId;
        int downWho = -1;

        public FightEngine(Fighter a, Fighter b, FightConfig cfg)
        {
            F[0] = a; F[1] = b; Config = cfg; rng = new Random(cfg.Seed);
            StartRound();
        }

        // ---- tuning tables ----
        public static bool IsPunch(Intent i) => i == Intent.Jab || i == Intent.Cross || i == Intent.HookLeft || i == Intent.HookRight || i == Intent.Uppercut;
        static bool IsHook(Intent i) => i == Intent.HookLeft || i == Intent.HookRight;
        static float Base(Intent i) => i == Intent.Jab ? 4f : i == Intent.Cross ? 9f : IsHook(i) ? 11f : i == Intent.Uppercut ? 12f : 0f;
        static float Windup(Intent i) => i == Intent.Jab ? .12f : i == Intent.Cross ? .22f : IsHook(i) ? .28f : .30f;
        static float Recover(Intent i) => i == Intent.Jab ? .15f : i == Intent.Cross ? .30f : IsHook(i) ? .35f : .38f;
        static float Cost(Intent i) => i == Intent.Jab ? 2f : i == Intent.Cross ? 5f : IsHook(i) ? 6f : 7f;
        static float Reach(Intent i) => i == Intent.Jab ? .7f : i == Intent.Cross ? .6f : IsHook(i) ? .5f : .4f;

        public bool CanAct(int who)
        {
            var f = F[who];
            return Phase == Phase.Fighting && !f.Down && Time >= f.RecoverUntil && Time >= f.ClinchUntil;
        }

        public bool GuardActive(int who)
        {
            var f = F[who];
            return f.GuardInput && !f.Down && Time >= f.RecoverUntil && Time >= f.ClinchUntil && f.Stamina > 0;
        }

        public bool TryGetIncoming(int defender, out Flight flight)
        {
            foreach (var fl in Flights) if (fl.Who != defender) { flight = fl; return true; }
            flight = null; return false;
        }

        public const float ParryWindow = 0.14f, ParryRearm = 0.35f;

        public void SetGuard(int who, bool up)
        {
            var f = F[who];
            if (up && !f.GuardInput) f.GuardSince = Time - f.GuardDroppedAt >= ParryRearm ? Time : -99f;   // tapping guard cannot spam parries
            if (!up && f.GuardInput) f.GuardDroppedAt = Time;
            f.GuardInput = up;
        }

        /// One choice per break.
        public bool CornerWork(int who, Corner c)
        {
            var f = F[who];
            if (Phase != Phase.Break || f.CornerUsed) return false;
            f.CornerUsed = true;
            if (c == Corner.Water) f.Stamina = Math.Min(f.Wind, f.Stamina + 30f);
            else if (c == Corner.Ice) f.Health = Math.Min(100f, f.Health + 8f);
            else f.Cuts = Math.Max(0, f.Cuts - 1);
            return true;
        }

        public bool Act(int who, Intent intent, float power = 1f, bool body = false)
        {
            if (!CanAct(who)) return false;
            var f = F[who];
            power = Math.Max(0.15f, Math.Min(1f, power));
            if (IsPunch(intent))
            {
                f.Stamina = Math.Max(0, f.Stamina - Cost(intent) * (0.6f + 0.8f * power));
                float w = Windup(intent) * f.SpeedFactor;
                f.RecoverUntil = Time + w + Recover(intent) * f.SpeedFactor;
                f.Thrown++; f.RoundThrown++;
                Flights.Add(new Flight { Id = ++flightId, Who = who, Intent = intent, Power = power, Total = w, Remaining = w, Body = body });
                Emit(FightEventType.Thrown, who, intent, power, false, body);
                return true;
            }
            switch (intent)
            {
                case Intent.SlipLeft:
                case Intent.SlipRight:
                    if (f.Stamina < 3) return false;
                    f.SlipSide = intent == Intent.SlipLeft ? -1 : 1; f.Stamina -= 3; f.SlipUntil = Time + 0.35f; f.RecoverUntil = Time + 0.2f; return true;
                case Intent.StepIn:
                case Intent.StepOut:
                    if (Time < f.StepReadyAt || f.Stamina < 2) return false;
                    f.Stamina -= 2; f.StepReadyAt = Time + 0.45f * f.SpeedFactor;
                    Distance = Math.Max(0f, Math.Min(1f, Distance + (intent == Intent.StepIn ? -0.22f : 0.22f)));
                    return true;
                case Intent.Clinch:
                    if (Distance > 0.45f || Time < f.ClinchReadyAt) return false;
                    f.ClinchReadyAt = Time + 9f; Distance = 0.1f;
                    F[0].ClinchUntil = F[1].ClinchUntil = Time + 1.2f;
                    Flights.Clear();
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
                float regen = (4f + f.Stats.Stamina * 0.08f);
                if (Time < f.ClinchUntil) regen *= 1.5f;
                else if (GuardActive(i)) { regen *= 0.4f; f.Stamina = Math.Max(0, f.Stamina - 0.6f * dt); }
                else if (Time < f.RecoverUntil) regen *= 0.6f;
                f.Stamina = Math.Min(f.Wind, f.Stamina + regen * 0.35f * dt);
                if (Time - f.LastHitAt > 1f) f.Daze = Math.Max(0, f.Daze - 3f * (0.6f + f.Stats.Heart / 100f) * dt);
            }

            for (int k = Flights.Count - 1; k >= 0; k--)
            {
                var fl = Flights[k];
                fl.Remaining -= dt;
                if (fl.Remaining <= 0) { Flights.RemoveAt(k); Resolve(fl); if (Phase != Phase.Fighting) break; }
            }
            if (Phase == Phase.Fighting && RoundTime >= Config.RoundSeconds) EndRound();
        }

        void Resolve(Flight fl)
        {
            var a = F[fl.Who]; var d = F[1 - fl.Who]; var i = fl.Intent;
            if (d.Down) return;
            if (Distance > Reach(i)) { a.Stamina = Math.Max(0, a.Stamina - 2f); Emit(FightEventType.Whiff, fl.Who, i); return; }

            if (Time < d.SlipUntil)
            {
                float p = Clamp(0.8f + (d.Stats.Defense - a.Stats.Technique) / 400f, 0.55f, 0.95f);
                if (i == Intent.Uppercut) p *= 0.4f;
                if (fl.Body) p *= 0.5f;
                if (rng.NextDouble() < p)
                {
                    d.CounterUntil = Time + 0.9f; a.RecoverUntil += 0.15f;
                    Emit(FightEventType.Evaded, fl.Who, i); return;
                }
            }

            float acc = Clamp(0.55f + (a.Stats.Technique - d.Stats.Defense) / 250f + (a.Stats.Speed - d.Stats.Speed) / 500f, 0.2f, 0.95f);
            if (rng.NextDouble() > acc) { Emit(FightEventType.Evaded, fl.Who, i); return; }

            float stamF = 0.55f + 0.45f * a.Stamina / 100f;
            float raw = Base(i) * (0.4f + 0.6f * fl.Power) * (0.6f + 0.009f * a.Stats.Power) * stamF;
            bool counter = Time < a.CounterUntil;
            if (counter) raw *= 1.5f;

            if (GuardActive(1 - fl.Who) && !fl.Body && Time - d.GuardSince <= ParryWindow)
            {
                d.CounterUntil = Time + 0.9f; a.RecoverUntil += 0.35f; a.Stamina = Math.Max(0, a.Stamina - 3f);
                Emit(FightEventType.Parried, fl.Who, i); return;
            }

            if (GuardActive(1 - fl.Who))
            {
                float mult = 0.12f + 0.3f * (1f - d.Stats.Defense / 100f);
                if (IsHook(i)) mult *= 1.3f; else if (i == Intent.Uppercut) mult *= 1.6f;
                if (fl.Body) { mult *= 1.6f; d.Wind = Math.Max(50f, d.Wind - raw * 0.04f); }
                d.Stamina = Math.Max(0, d.Stamina - raw * 0.35f);
                d.Health -= raw * mult * 0.55f; if (!fl.Body) d.Daze += raw * mult;
                d.LastHitAt = Time;
                Emit(FightEventType.Blocked, fl.Who, i, raw * mult, false, fl.Body);
                if (d.Health <= 0) End(fl.Who, Method.TKO);
                return;
            }

            float dazeGain = raw * (3.15f - 0.01f * d.Stats.Chin) * (IsHook(i) || i == Intent.Uppercut ? 1.15f : 1f);
            if (fl.Body)
            {   // body work: less damage and daze, drains the tank
                d.Health -= raw * 0.3f; d.Daze += dazeGain * 0.45f;
                d.Stamina = Math.Max(0, d.Stamina - raw * 1.1f); d.Wind = Math.Max(50f, d.Wind - raw * 0.22f);
            }
            else { d.Health -= raw * 0.4f; d.Daze += dazeGain; }
            d.LastHitAt = Time;
            a.Landed++; a.RoundLanded++; a.RoundDamage += raw;
            Emit(FightEventType.Hit, fl.Who, i, raw, counter, fl.Body);
            if (!fl.Body && raw > 9f && rng.NextDouble() < 0.06) { d.Cuts++; Emit(FightEventType.Cut, 1 - fl.Who); }

            if (d.Daze >= 100f) { Knockdown(1 - fl.Who); return; }
            if (d.Health <= 0) End(fl.Who, Method.TKO);
        }

        void Knockdown(int who)
        {
            var f = F[who];
            f.Down = true; f.Daze = 55f; f.Health = Math.Max(1f, f.Health - 8f);
            f.KnockdownsFight++; f.KnockdownsRound++;
            f.DownCount = 0; downWho = who;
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
            int before = (int)f.DownCount;
            f.DownCount += dt / Config.SecondsPerCount;
            if ((int)f.DownCount != before) Emit(FightEventType.CountTick, downWho, Intent.None, (int)f.DownCount);
            if (f.DownCount >= f.GetUpAt && f.GetUpAt < 10f && f.DownCount < 10f)
            {
                f.Down = false; f.Stamina = Math.Max(5f, f.Stamina - 10f);
                f.RecoverUntil = Time + 0.6f; Phase = Phase.Fighting; Distance = 0.6f;
                Emit(FightEventType.GotUp, downWho); downWho = -1;
            }
            else if (f.DownCount >= 10f) End(1 - downWho, Method.KO);
        }

        void StartRound()
        {
            Round++; RoundTime = 0; Phase = Phase.Fighting; Distance = 0.6f; Flights.Clear();
            foreach (var f in F) { f.RoundLanded = f.RoundThrown = 0; f.RoundDamage = 0; f.KnockdownsRound = 0; f.Down = false; }
            Emit(FightEventType.RoundStart, 0, Intent.None, Round);
        }

        void EndRound()
        {
            ScoreRound();
            Emit(FightEventType.RoundEnd, 0, Intent.None, Round);
            Flights.Clear();
            if (F[0].Cuts >= 3 || F[1].Cuts >= 3) { End(F[0].Cuts >= 3 ? 1 : 0, Method.TKO); return; }
            if (Round >= Config.Rounds) { Decide(); return; }
            Phase = Phase.Break; BreakLeft = Config.BreakSeconds;
            foreach (var f in F)
            {
                f.Stamina = Math.Min(f.Wind, f.Stamina + 30f); f.Wind = Math.Min(100f, f.Wind + 8f); f.CornerUsed = false; f.Health = Math.Min(100f, f.Health + 5f);
                f.Daze = Math.Max(0f, f.Daze - 40f);
            }
        }

        void ScoreRound()
        {
            var card = new int[6];
            float m0 = F[0].RoundDamage + 0.5f * F[0].RoundLanded, m1 = F[1].RoundDamage + 0.5f * F[1].RoundLanded;
            for (int j = 0; j < 3; j++)
            {
                float d = (m0 - m1) / Math.Max(m0 + m1, 1f) + ((float)rng.NextDouble() - 0.5f) * 0.3f;
                int s0 = 10, s1 = 10;
                if (Math.Abs(d) >= 0.04f || F[0].KnockdownsRound + F[1].KnockdownsRound > 0 || rng.NextDouble() < 0.5)
                {
                    int loser = Math.Abs(d) > 0.6f ? 8 : 9;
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
            Emit(FightEventType.FightEnd, r.Winner, Intent.None, (float)r.Method);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
