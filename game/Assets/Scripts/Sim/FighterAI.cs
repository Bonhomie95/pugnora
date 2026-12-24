using System;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    /// Skill 0..1 sets guard discipline, reactions (parry/slip), tempo, shot selection, footwork and counters. Style sets distance and combos.
    public sealed class FighterAI
    {
        readonly FightEngine e; readonly int me; readonly Random rng;
        float skill; public float Skill { get => skill; set => skill = Math.Max(0f, Math.Min(1f, value)); }
        // the showman's tricks draw from their own dice, so fights without them replay exactly as before
        readonly Random flair; readonly float showman; float bowUntil; bool hadIncoming, punish; int punishSeen = -1;
        float thinkIn, comboGap, guardIn, moveIn, holdIn; bool hold; int footwork, side = 1; int comboIdx, lastSeen = -1, corneredRound; Intent[] combo; bool comboBody, willReact, willParry;

        public FighterAI(FightEngine engine, int who, float skill, int seed)
        {
            e = engine; me = who; Skill = skill; rng = new Random(seed); flair = new Random(seed + 7919);
            int h = 17; foreach (char c in engine.F[who].Name ?? "") h = (h * 31 + c) & 0x7fffffff;
            var s = engine.F[who].Stats.Style;
            showman = Math.Min(1f, h % 1000 / 1000f * 0.6f + (s == Style.Boxer ? 0.25f : s == Style.Counter ? 0.15f : s == Style.Puncher ? 0.05f : 0f));
        }

        double R() => rng.NextDouble();

        public void Update(float dt)
        {
            var f = e.F[me];
            if (e.Phase == Phase.Break && corneredRound != e.Round)
            {
                corneredRound = e.Round;
                e.CornerWork(me, f.Cuts >= 2 ? Corner.Cutman : f.Health < 60f ? Corner.Ice : Corner.Water);
            }
            if (e.Phase != Phase.Fighting) { combo = null; return; }
            var style = f.Stats.Style;
            bool versusHuman = e.F[1 - me].Human;
            var foe = e.F[1 - me]; bool modern = f.Body.Known, rattled = e.Time < f.RattledUntil;   // steps and showing off belong to fighters with a known frame
            bool incoming = e.TryGetIncoming(me, out _);
            // a showman who has just made the other one miss, or has them hurt, may decide to take a bow
            bool missed = hadIncoming && !incoming && e.Time - f.LastHitAt > 0.05f;
            if (modern && e.Time >= bowUntil && (missed && flair.NextDouble() < showman * 0.1 * (0.4 + 0.6 * skill) || foe.Daze > 50f && flair.NextDouble() < dt * 0.15 * showman)) bowUntil = e.Time + 1.5f;
            hadIncoming = incoming;
            if (f.TauntLive && !incoming) { f.Advance = f.Strafe = 0; return; }   // enjoying the moment
            if (versusHuman) { f.Tell = 0.42f - 0.22f * skill; f.Sting = Math.Min(1f, 0.5f + skill); }   // a human has to see it coming, and survive learning
            // hurt or out of breath: now and then decide to grab hold, and stop throwing until it is done
            holdIn -= dt;
            if (f.Daze <= 45f && f.Stamina >= 4f) hold = false;
            else if (holdIn <= 0) { holdIn = 0.8f; hold = R() < 0.1 + 0.4 * skill; }
            bool holding = hold && f.Daze < 80f && e.Time >= f.ClinchReadyAt && e.Gap < 1.6f;   // out on your feet, you cannot find the hold
            Footwork(dt, f, style);
            if (holding) { combo = null; if (e.CanClinch(me)) { e.Act(me, Intent.Clinch); hold = false; return; } }

            // guard discipline: weak fighters leave it down for long stretches
            guardIn -= dt;
            if (guardIn <= 0) { guardIn = 0.35f + 0.5f * (float)R(); bool up = R() < 0.2 + 0.75 * skill - (rattled ? 0.2 : 0); if (!f.TauntLive) e.SetGuard(me, up); }

            if (e.TryGetIncoming(me, out var fl))
            {
                if (fl.Id != lastSeen) { lastSeen = fl.Id; willReact = R() < 0.05 + 0.75 * skill * skill; willParry = R() < skill * 0.55; }
                if (willReact && fl.Elapsed >= 0.04f + (1f - skill) * 0.14f)
                {
                    combo = null;
                    if (willParry && !fl.Body)
                    {   // drop, then raise just before impact
                        if (fl.Remaining <= FightEngine.ParryWindow * 0.8f) { e.SetGuard(me, true); willReact = false; }
                        else if (f.GuardInput && e.Time - f.GuardSince > FightEngine.ParryWindow && fl.Remaining > 0.18f) e.SetGuard(me, false);
                        else if (fl.Remaining < 0.16f) e.SetGuard(me, true);
                    }
                    else
                    {
                        willReact = false;
                        if (modern && (style == Style.Boxer || style == Style.Counter) && e.CanStep(me) && flair.NextDouble() < 0.2 + 0.4 * skill)
                            e.Act(me, flair.NextDouble() < 0.5 ? Intent.StepOut : side > 0 ? Intent.StepRight : Intent.StepLeft);   // off the line, not standing to block
                        else if ((style == Style.Counter || R() < 0.3) && e.CanDodge(me)) e.Act(me, R() < 0.25 ? Intent.Duck : R() < 0.5 ? Intent.SlipLeft : Intent.SlipRight);
                        else if (style == Style.Boxer && e.Distance < 0.55f && e.CanAct(me) && R() < 0.4) e.Act(me, Intent.StepOut);
                        else e.SetGuard(me, true);
                    }
                    guardIn = Math.Max(guardIn, 0.25f);
                }
            }

            thinkIn -= dt; comboGap -= dt;
            if (holding || !e.CanAct(me)) return;
            if (versusHuman && e.Round == 1 && e.RoundTime < 8f * (1f - skill)) return;   // let them find the controls first

            if (foe.TauntLive)
            {   // a showboat within reach gets hit; otherwise go and get them
                if (foe.Taunts != punishSeen) { punishSeen = foe.Taunts; punish = flair.NextDouble() < 0.3 + 0.6 * skill; }
                if (punish && e.Gap <= e.ReachMetres(me, Intent.Cross) + 0.2f) { punish = false; combo = null; e.Act(me, flair.NextDouble() < 0.6 ? Intent.Cross : Intent.HookLeft, 0.7f + 0.3f * skill); return; }
                if (punish) { footwork = 1; moveIn = 0.3f; }
            }
            if (e.Time < bowUntil && f.Stamina > 35f && f.Daze < 30f && e.Time >= f.TauntReadyAt)
            {   // make room first: never within their reach
                if (e.Gap < e.ReachMetres(1 - me, Intent.Jab) + 0.25f) { combo = null; footwork = 2; moveIn = 0.3f; if (e.CanStep(me)) e.Act(me, Intent.StepOut); return; }
                if (!incoming && e.CanTaunt(me)) { combo = null; bowUntil = 0; e.Act(me, Intent.Taunt); return; }
            }

            if (e.Time < f.CounterUntil && R() < dt * (3f + 22f * skill))
            { e.Act(me, R() < 0.6 ? Intent.Cross : Intent.HookLeft, 0.6f + 0.4f * skill); f.CounterUntil = 0; return; }

            if (combo != null && comboIdx < combo.Length)
            {
                if (comboGap > 0) return;
                e.Act(me, combo[comboIdx++], 0.4f + 0.4f * skill + 0.2f * (float)R(), comboBody);
                comboGap = (1f - skill) * 0.3f;
                if (comboIdx >= combo.Length) { combo = null; if (style != Style.Swarmer && R() < 0.2) { footwork = 2; moveIn = 0.4f; } }   // now and then, hit and move
                return;
            }
            if (thinkIn > 0) return;
            thinkIn = (1.05f - 0.7f * skill + 1.6f * Math.Max(0f, 0.3f - skill)) * (0.8f + 0.4f * (float)R());   // beginners get breathing room
            if (versusHuman) thinkIn *= 1f + Math.Max(0f, 0.55f - skill);
            if (rattled) thinkIn *= 0.75f;   // stung into rushing

            if (f.Stamina < 8f + 22f * skill && R() < 0.3 + 0.6 * skill)   // skilled fighters manage the tank
            { footwork = 2; moveIn = 1.2f; return; }

            bool misjudge = R() > 0.45 + 0.55 * skill;                        // unskilled fighters punch from too far
            if (e.Gap > e.ReachMetres(me, Intent.Jab) + (misjudge ? 0.35f : 0f)) { footwork = 1; moveIn = 0.4f; return; }

            float aggr = style == Style.Swarmer ? 0.95f : style == Style.Puncher ? 0.75f : style == Style.Boxer ? 0.8f : 0.55f;
            aggr *= 0.5f + 0.5f * f.Stamina / 100f;
            if (e.F[1 - me].Daze > 60f) aggr *= 1f + skill;
            if (rattled) aggr *= 1.3f;
            if (R() > aggr) return;

            switch (style)
            {
                case Style.Swarmer: combo = new[] { Intent.Jab, Intent.HookLeft, Intent.HookRight, Intent.Uppercut }; break;
                case Style.Puncher: combo = new[] { Intent.Jab, Intent.Cross, Intent.HookLeft }; break;
                case Style.Counter: combo = new[] { Intent.Jab, Intent.Cross }; break;
                default: combo = new[] { Intent.Jab, Intent.Jab, Intent.Cross }; break;
            }
            // go downstairs when they are shelling up
            comboBody = R() < (e.F[1 - me].GuardInput ? 0.1 + 0.3 * skill : 0.12);
            if (skill < 0.35f && combo.Length > 2) combo = new[] { combo[0], combo[1] };
            comboIdx = 0; comboGap = 0;
        }

        /// Never stand still: close the distance, circle, draw back, bounce, and get off the ropes.
        void Footwork(float dt, Fighter f, Style style)
        {
            float want = (style == Style.Swarmer ? 0.92f : style == Style.Puncher ? 1.0f : 1.1f) * f.Body.ReachK;   // metres, inside their own punches
            moveIn -= dt;
            if (moveIn <= 0)
            {
                moveIn = 0.6f + (float)R() * (1.2f - 0.5f * skill);
                double r = R(); footwork = r < 0.55 ? 0 : r < 0.75 ? 1 : r < 0.85 ? 2 : 3;
                if (R() < 0.3) side = -side;   // mostly keep circling the same way, sometimes switch
                if (e.Time < f.RattledUntil) footwork = 1;
            }
            float gap = e.Gap, adv = 0, str = 0;
            var own = Intent.None; foreach (var fl in e.Flights) if (fl.Who == me) own = fl.Intent;   // don't step away from your own punch
            var next = combo != null && comboIdx < combo.Length ? combo[comboIdx] : own;
            if (next != Intent.None) { adv = gap > e.ReachMetres(me, next) - 0.1f ? 1f : 0f; str = side * 0.4f; }   // feet follow the hands
            else if (hold && f.Daze < 80f && e.Time >= f.ClinchReadyAt && gap < 1.6f) { adv = 1f; str = 0; }   // walking in to hold
            else if (f.Daze > 55f) { adv = -0.7f; str = side; }
            else if (gap > want + 0.45f) { adv = 1f; str = side * 0.35f; }
            else if (footwork == 0) { str = side; adv = gap > want ? 0.4f : gap < want - 0.2f ? -0.4f : 0f; }
            else if (footwork == 1) { adv = gap > want - 0.08f ? 0.8f : 0f; str = side * 0.35f; }
            else if (footwork == 2) { adv = gap < want + 0.35f ? -0.8f : 0f; str = side * 0.5f; }
            else { adv = (float)Math.Sin(e.Time * 5f) * 0.8f; str = side * 0.6f; }   // in and out
            if (Math.Abs(f.X) > 2.2f || Math.Abs(f.Z) > 2.2f)
            {   // circle off the ropes towards the middle of the ring
                var (fx, fz) = e.Facing(me);
                side = fz * -f.X - fx * -f.Z >= 0 ? 1 : -1; str = side;
            }
            // the dancer: in, out and round on quick steps when there is room
            if (f.Body.Known && style == Style.Boxer && next == Intent.None && gap > want - 0.1f && e.CanStep(me) && flair.NextDouble() < dt * (0.3 + 0.7 * skill))
                e.Act(me, gap > want + 0.3f ? Intent.StepIn : flair.NextDouble() < 0.5 ? (side > 0 ? Intent.StepRight : Intent.StepLeft) : Intent.StepOut);
            float vigour = 0.7f + 0.2f * skill;
            f.Advance = adv * vigour; f.Strafe = str * vigour;
        }
    }
}
