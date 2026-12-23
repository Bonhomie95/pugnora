using System.Collections.Generic;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Sim;

public class CountTests
{
    static FightEngine Floor(int victim, out List<FightEvent> log)
    {
        var e = new FightEngine(new Fighter { Name = "a", Stats = FighterStats.Uniform(55) }, new Fighter { Name = "b", Stats = FighterStats.Uniform(55) }, new FightConfig { Seed = 11 });
        log = new List<FightEvent>();
        for (int i = 0; i < 400 && e.Phase == Phase.Fighting; i++)
        {
            e.F[victim].Daze = 99.9f; e.F[1 - victim].Stamina = 100; e.Distance = 0.3f; e.Act(1 - victim, Intent.Cross);
            for (int k = 0; k < 40 && e.Phase == Phase.Fighting; k++) e.Update(0.02f);
        }
        Assert.AreEqual(Phase.Counting, e.Phase);
        e.Events.Clear();
        return e;
    }

    [Test] public void GettingUpTakesTimeAndAStandingEight()
    {
        var e = Floor(1, out var log);
        var down = e.F[1]; down.GetUpAt = 4f; float x = down.X, z = down.Z;
        float risingAt = -1, rise = 0;
        for (int i = 0; i < 2000 && e.Phase == Phase.Counting; i++)
        {
            e.Update(0.02f);
            foreach (var ev in e.Events) if (ev.Type == FightEventType.Rising) { risingAt = down.DownCount; rise = ev.Value; }
            log.AddRange(e.Events); e.Events.Clear();
        }
        Assert.AreEqual(Phase.Fighting, e.Phase);
        Assert.That(risingAt, Is.InRange(1.5f, 4f), "the climb starts before the count they are up at");
        Assert.That(rise, Is.InRange(0.9f, 2.8f));
        Assert.GreaterOrEqual(down.DownCount, 8f, "mandatory eight");
        Assert.AreEqual(x, down.X); Assert.AreEqual(z, down.Z, "they get up where they fell");
        Assert.AreEqual(1, log.FindAll(v => v.Type == FightEventType.GotUp).Count);
        Assert.IsFalse(down.Down);
    }

    [Test] public void CountBeatsFollowTheClock()
    {
        var e = Floor(0, out _);
        e.F[0].GetUpAt = 12f;
        int beats = 0;
        for (int i = 1; i <= 510 && e.Phase == Phase.Counting; i++)
        {
            e.Update(.02f);
            foreach (var ev in e.Events)
            {
                if (ev.Type != FightEventType.CountTick) continue;
                beats++;
                Assert.AreEqual(beats, ev.Value);
                Assert.AreEqual(beats, i * .02f, .021f);
            }
            e.Events.Clear();
        }
        Assert.AreEqual(10, beats);
    }

    [Test] public void TooHurtToRiseIsCountedOut()
    {
        var e = Floor(1, out _);
        e.F[1].GetUpAt = 12f;
        for (int i = 0; i < 2000 && e.Phase == Phase.Counting; i++) e.Update(0.02f);
        Assert.AreEqual(Phase.Over, e.Phase); Assert.AreEqual(Method.KO, e.Result.Method); Assert.AreEqual(0, e.Result.Winner);
    }
}
