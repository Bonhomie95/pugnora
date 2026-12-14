using System;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    /// Skill 0..1 sets guard discipline, reactions (parry/slip), tempo, shot selection and counters. Style sets distance and combos.
    public sealed class FighterAI
    {
        readonly FightEngine e; readonly int me; readonly Random rng;
        float skill; public float Skill { get => skill; set => skill = Math.Max(0f, Math.Min(1f, value)); }
        float thinkIn, comboGap, guardIn; int comboIdx, lastSeen = -1, corneredRound; Intent[] combo; bool comboBody, willReact, willParry;

        public FighterAI(FightEngine engine, int who, float skill, int seed)
        {
            e = engine; me = who; Skill = skill; rng = new Random(seed);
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

            // guard discipline: weak fighters leave it down for long stretches
            guardIn -= dt;
            if (guardIn <= 0) { guardIn = 0.35f + 0.5f * (float)R(); e.SetGuard(me, R() < 0.2 + 0.75 * skill); }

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
                        if ((style == Style.Counter || R() < 0.3) && e.CanAct(me)) e.Act(me, R() < 0.5 ? Intent.SlipLeft : Intent.SlipRight);
                        else if (style == Style.Boxer && e.Distance < 0.55f && e.CanAct(me) && R() < 0.4) e.Act(me, Intent.StepOut);
                        else e.SetGuard(me, true);
                    }
                    guardIn = Math.Max(guardIn, 0.25f);
                }
            }

            thinkIn -= dt; comboGap -= dt;
            if (!e.CanAct(me)) return;

            if (e.Time < f.CounterUntil && R() < dt * (3f + 22f * skill))
            { e.Act(me, R() < 0.6 ? Intent.Cross : Intent.HookLeft, 0.6f + 0.4f * skill); f.CounterUntil = 0; return; }

            if (combo != null && comboIdx < combo.Length)
            {
                if (comboGap > 0) return;
                e.Act(me, combo[comboIdx++], 0.4f + 0.4f * skill + 0.2f * (float)R(), comboBody);
                comboGap = (1f - skill) * 0.3f;
                if (comboIdx >= combo.Length) combo = null;
                return;
            }
            if (thinkIn > 0) return;
            thinkIn = (0.75f - 0.6f * skill + 3f * Math.Max(0f, 0.3f - skill)) * (0.8f + 0.4f * (float)R());   // beginners get breathing room

            if (f.Stamina < 8f + 22f * skill && R() < 0.3 + 0.6 * skill)   // skilled fighters manage the tank
            { if (!(e.Distance < 0.45f && R() < 0.3 && e.Act(me, Intent.Clinch))) e.Act(me, Intent.StepOut); return; }

            float want = style == Style.Swarmer ? 0.3f : style == Style.Puncher ? 0.4f : 0.5f;
            bool misjudge = R() > 0.45 + 0.55 * skill;                        // unskilled fighters punch from too far
            if (!misjudge)
            {
                if (e.Distance > want + 0.1f) { e.Act(me, Intent.StepIn); return; }
                if (e.Distance < want - 0.2f && style == Style.Boxer) { e.Act(me, Intent.StepOut); return; }
            }

            float aggr = style == Style.Swarmer ? 0.95f : style == Style.Puncher ? 0.75f : style == Style.Boxer ? 0.8f : 0.55f;
            aggr *= 0.5f + 0.5f * f.Stamina / 100f;
            if (e.F[1 - me].Daze > 60f) aggr *= 1f + skill;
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
    }
}
