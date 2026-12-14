using System;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    /// Skill 0..1 sets reaction speed and defensive discipline. Style sets distance + combos.
    public sealed class FighterAI
    {
        readonly FightEngine e; readonly int me; readonly Random rng; float skill; public float Skill { get => skill; set => skill = Math.Max(0f, Math.Min(1f, value)); }
        float thinkIn; int comboIdx; Intent[] combo; int lastReacted = -1;

        public FighterAI(FightEngine engine, int who, float skill, int seed)
        {
            e = engine; me = who; this.skill = Math.Max(0f, Math.Min(1f, skill)); rng = new Random(seed);
        }

        public void Update(float dt)
        {
            if (e.Phase != Phase.Fighting) { combo = null; return; }
            var f = e.F[me]; var style = f.Stats.Style;
            if (e.Phase == Phase.Fighting && !f.GuardInput) e.SetGuard(me, true);

            if (e.TryGetIncoming(me, out var fl) && fl.Id != lastReacted && fl.Elapsed >= 0.05f + (1f - skill) * 0.1f)
            {
                lastReacted = fl.Id;
                if (rng.NextDouble() < 0.1f + 0.55f * skill)
                {
                    if (style == Style.Counter && e.CanAct(me)) e.Act(me, rng.Next(2) == 0 ? Intent.SlipLeft : Intent.SlipRight);
                    else if (style == Style.Boxer && e.Distance < 0.55f && e.CanAct(me)) e.Act(me, Intent.StepOut);
                    else e.SetGuard(me, true);
                    combo = null;
                }
                else e.SetGuard(me, false); // got caught reaching
            }

            thinkIn -= dt;
            if (!e.CanAct(me)) return;

            if (e.Time < f.CounterUntil && rng.NextDouble() < 0.5 + 0.4 * skill)
            { e.Act(me, Intent.Cross, 0.9f); return; }

            if (combo != null && comboIdx < combo.Length)
            {
                e.Act(me, combo[comboIdx++], 0.6f + 0.4f * (float)rng.NextDouble());
                if (comboIdx >= combo.Length) combo = null;
                return;
            }
            if (thinkIn > 0) return;
            thinkIn = (0.28f - 0.15f * skill) * (0.8f + 0.4f * (float)rng.NextDouble());

            if (f.Stamina < 22f && rng.NextDouble() < 0.7)
            { if (e.Distance < 0.4f && rng.NextDouble() < 0.4) e.Act(me, Intent.Clinch); else e.Act(me, Intent.StepOut); return; }

            float want = style == Style.Swarmer ? 0.3f : style == Style.Puncher ? 0.4f : 0.55f;
            if (e.Distance > want + 0.15f) { e.Act(me, Intent.StepIn); return; }
            if (e.Distance < want - 0.2f && style == Style.Boxer) { e.Act(me, Intent.StepOut); return; }

            float aggr = style == Style.Swarmer ? 0.95f : style == Style.Puncher ? 0.75f : style == Style.Boxer ? 0.8f : 0.5f;
            aggr *= 0.5f + 0.5f * f.Stamina / 100f;
            if (e.F[1 - me].Daze > 60f) aggr *= 1.6f;
            if (rng.NextDouble() > aggr) return;

            switch (style)
            {
                case Style.Swarmer: combo = new[] { Intent.Jab, Intent.HookLeft, Intent.HookRight, Intent.Uppercut }; break;
                case Style.Puncher: combo = new[] { Intent.Jab, Intent.Cross, Intent.HookLeft }; break;
                case Style.Counter: combo = new[] { Intent.Jab, Intent.Cross }; break;
                default: combo = new[] { Intent.Jab, Intent.Jab, Intent.Cross }; break;
            }
            comboIdx = 0;
        }
    }
}
