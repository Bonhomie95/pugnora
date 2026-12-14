using System.Collections.Generic;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Sim;

/// A scripted human: reacts 0.25 s after seeing a punch start (tap latency included), or just holds guard.
public class DefenceTests
{
    const float React = 0.25f;

    static (int thrown, int hit, float damage) Run(bool dodge, bool guard, int seed, float react = React, float skill = 0.5f)
    {
        var e = new FightEngine(new Fighter { Name = "you", Stats = FighterStats.Uniform(55), Human = true },
                                new Fighter { Name = "cpu", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 1, RoundSeconds = 60f, Seed = seed });
        var ai = new FighterAI(e, 1, skill, seed + 3);
        var ev = new List<FightEvent>(); var due = new List<(float at, Intent punch)>(); int thrown = 0, hit = 0; float damage = 0;
        for (int i = 0; i < 4000 && e.Phase != Phase.Over; i++)
        {
            ai.Update(0.02f);
            if (guard) e.SetGuard(0, true);
            for (int k = due.Count - 1; k >= 0; k--)
                if (e.Time >= due[k].at) { e.Act(0, due[k].punch == Intent.Uppercut ? Intent.StepOut : due[k].punch == Intent.HookLeft || due[k].punch == Intent.HookRight ? Intent.Duck : Intent.SlipLeft); due.RemoveAt(k); }
            e.Update(0.02f);
            ev.Clear(); e.DrainEvents(ev);
            foreach (var x in ev)
            {
                if (x.Who != 1) continue;
                if (x.Type == FightEventType.Thrown) { thrown++; if (dodge) due.Add((e.Time + react, x.Intent)); }
                if (x.Type == FightEventType.Hit) hit++;
            }
        }
        return (thrown, hit, 100f - e.F[0].Health);
    }

    static (float hitRate, float damage, int thrown) Many(bool dodge, bool guard)
    {
        int t = 0, h = 0; float d = 0;
        for (int s = 0; s < 20; s++) { var r = Run(dodge, guard, 100 + s); t += r.thrown; h += r.hit; d += r.damage; }
        return (h / (float)System.Math.Max(1, t), d / System.Math.Max(1, t), t);   // damage per punch thrown: a floored player stops being punched
    }

    [Test] public void ReactingInTimeBeatsMostPunches()
    {
        var idle = Many(false, false); var bot = Many(true, false);
        TestContext.WriteLine($"SIM dodge: idle hit rate {idle.hitRate:0.00} per punch {idle.damage:0.00}, dodging hit rate {bot.hitRate:0.00} per punch {bot.damage:0.00}, punches {bot.thrown}");
        Assert.Greater(idle.hitRate, 0.5f, "standing still must be punished");
        Assert.Less(bot.hitRate, 0.15f, "a dodge made in time must work");
    }

    [Test] public void DodgingTheMomentTheRingAppearsStillCounts()
    {   // beginners' punches wind up for longest: an instant press must not run out before they land
        int thrown = 0, hit = 0;
        for (int s = 0; s < 20; s++) { var r = Run(true, false, 100 + s, 0.02f, 0.2f); thrown += r.thrown; hit += r.hit; }
        TestContext.WriteLine($"SIM early dodge: hit rate {hit / (float)thrown:0.00}, punches {thrown}");
        Assert.Less(hit / (float)thrown, 0.15f);
    }

    [Test] public void AFighterWhoOnlyShellsUpLosesOnPoints()
    {
        for (int s = 0; s < 20; s++)
        {
            var e = new FightEngine(new Fighter { Name = "you", Stats = FighterStats.Uniform(55), Human = true },
                                    new Fighter { Name = "cpu", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 1, RoundSeconds = 60f, Seed = s });
            var ai = new FighterAI(e, 1, 0.3f, s + 3);
            for (int i = 0; i < 4000 && e.Phase != Phase.Over; i++) { ai.Update(0.02f); e.SetGuard(0, true); e.Update(0.02f); }
            Assert.AreEqual(1, e.Result.Winner, "seed " + s);
        }
    }

    [Test] public void HoldingGuardStopsMostDamage()
    {
        var idle = Many(false, false); var g = Many(false, true);
        TestContext.WriteLine($"SIM guard: idle per punch {idle.damage:0.00}, guarding hit rate {g.hitRate:0.00} per punch {g.damage:0.00}");
        Assert.AreEqual(0f, g.hitRate, 0.001f, "guard must stop every punch from landing clean");
        Assert.Less(g.damage, idle.damage * 0.35f);
    }
}
