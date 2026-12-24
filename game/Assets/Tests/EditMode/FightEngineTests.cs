using System;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Sim;

public class FightEngineTests
{
    static FightEngine Make(float a = 50, float b = 50, int seed = 1, int rounds = 3)
    {
        var fa = new Fighter { Name = "A", Stats = FighterStats.Uniform(a) };
        var fb = new Fighter { Name = "B", Stats = FighterStats.Uniform(b) };
        return new FightEngine(fa, fb, new FightConfig { Rounds = rounds, Seed = seed });
    }
    static void Step(FightEngine e, float secs) { for (float t = 0; t < secs; t += 0.02f) e.Update(0.02f); }

    static FightResult Sim(float a, float b, int seed, Style sa = Style.Boxer, Style sb = Style.Boxer, int rounds = 6)
    {
        var e = Make(a, b, seed, rounds); e.F[0].Stats.Style = sa; e.F[1].Stats.Style = sb;
        var ai0 = new FighterAI(e, 0, 0.6f, seed * 2 + 1); var ai1 = new FighterAI(e, 1, 0.6f, seed * 2 + 2);
        for (int i = 0; i < 200000 && e.Phase != Phase.Over; i++) { ai0.Update(0.02f); ai1.Update(0.02f); e.Update(0.02f); }
        Assert.AreEqual(Phase.Over, e.Phase, "fight must finish");
        return e.Result;
    }

    [Test] public void UnguardedJabLands()
    {
        var e = Make(); e.F[1].Stats.Defense = 0; e.F[0].Stats.Technique = 100;
        e.F[1].GuardInput = false; float h = e.F[1].Health;
        for (int i = 0; i < 6; i++) { e.Act(0, Intent.Jab, 1f); Step(e, 0.6f); }
        Assert.Less(e.F[1].Health, h);
    }

    [Test] public void GuardReducesDamage()
    {
        float Run(bool guard)
        {
            var e = Make(60, 50, 7); e.F[1].GuardInput = guard; e.Distance = 0.3f;
            for (int i = 0; i < 6; i++) { e.Act(0, Intent.Cross, 1f); Step(e, 0.7f); }
            return 100f - e.F[1].Health;
        }
        Assert.Less(Run(true), Run(false) * 0.6f);
    }

    [Test] public void OutOfRangeWhiffs()
    {
        var e = Make(); e.Distance = 0.95f; float h = e.F[1].Health;
        e.Act(0, Intent.Jab); Step(e, 0.5f);
        Assert.AreEqual(h, e.F[1].Health);
    }

    [Test] public void SlipEvadesAndOpensCounter()
    {
        var e = Make(); e.F[0].Stats.Technique = 0; e.F[1].Stats.Defense = 100;
        e.Act(0, Intent.Cross, 1f); Step(e, 0.05f);
        Assert.IsTrue(e.Act(1, Intent.SlipLeft));
        Step(e, 0.5f);
        Assert.AreEqual(100f, e.F[1].Health);
        Assert.Greater(e.F[1].CounterUntil, 0f);
    }

    [Test] public void FightsAlwaysFinishAndAreDeterministic()
    {
        for (int s = 1; s <= 20; s++)
        {
            var r1 = Sim(50, 50, s); var r2 = Sim(50, 50, s);
            Assert.AreEqual(r1.ToString(), r2.ToString());
        }
    }

    [Test] public void StrongerFighterWinsMost()
    {
        int wins = 0, n = 60;
        for (int s = 1; s <= n; s++) if (Sim(70, 45, s).Winner == 0) wins++;
        Assert.Greater(wins, n * 0.7, "wins " + wins);
    }

    [Test] public void FinishRateIsHealthy()
    {
        int finish = 0, n = 80, kd = 0;
        for (int s = 1; s <= n; s++) { var r = Sim(50, 50, 100 + s); if (r.Method == Method.KO || r.Method == Method.TKO) finish++; }
        TestContext.WriteLine($"finish rate {finish}/{n}");
        Assert.That(finish, Is.InRange(n * 0.08, n * 0.6), "finish " + finish);
    }
}
public class FightDiag
{
    [Test] public void Diag()
    {
        float thrown = 0, landed = 0, kds = 0, minH = 0, daze = 0; int n = 40;
        for (int s = 1; s <= n; s++)
        {
            var fa = new Fighter { Name = "A", Stats = FighterStats.Uniform(50) };
            var fb = new Fighter { Name = "B", Stats = FighterStats.Uniform(50) };
            var e = new FightEngine(fa, fb, new FightConfig { Rounds = 6, Seed = s });
            var a0 = new FighterAI(e, 0, 0.6f, s * 2); var a1 = new FighterAI(e, 1, 0.6f, s * 2 + 1);
            for (int i = 0; i < 200000 && e.Phase != Phase.Over; i++) { a0.Update(0.02f); a1.Update(0.02f); e.Update(0.02f); }
            thrown += fa.Thrown + fb.Thrown; landed += fa.Landed + fb.Landed; kds += fa.KnockdownsFight + fb.KnockdownsFight;
            minH += Math.Min(fa.Health, fb.Health);
        }
        TestContext.WriteLine($"DIAG thrown {thrown / n} landed {landed / n} kd {kds / n} minHealth {minH / n}");
    }
}

public class AdaptiveTests
{
    // A scripted "player" is an AI of fixed skill; the adaptive system picks opponent skill each fight.
    static (float rating, float winRate) Run(float playerSkill, int fights, int seedBase)
    {
        var ad = new AdaptiveDifficulty(); int wins = 0, counted = 0;
        for (int i = 0; i < fights; i++)
        {
            float opp = ad.OpponentSkill();
            var a = new Fighter { Name = "P", Stats = FighterStats.Uniform(40 + 45 * playerSkill) }; var b = new Fighter { Name = "O", Stats = FighterStats.Uniform(AdaptiveDifficulty.StatsFor(opp)) };
            var e = new FightEngine(a, b, new FightConfig { Rounds = 4, Seed = seedBase + i });
            var pa = new FighterAI(e, 0, playerSkill, seedBase + i * 2); var oa = new FighterAI(e, 1, opp, seedBase + i * 2 + 1);
            for (int t = 0; t < 200000 && e.Phase != Phase.Over; t++) { pa.Update(0.02f); oa.Skill = opp + AdaptiveDifficulty.LiveOffset(e); oa.Update(0.02f); e.Update(0.02f); }
            bool won = e.Result.Winner == 0; bool draw = e.Result.Winner < 0;
            ad.Record(opp, won, draw, a.Landed, a.Thrown, 100f - a.Health, b.KnockdownsFight, a.KnockdownsFight);
            if (i >= fights / 2) { counted++; if (won) wins++; }
        }
        return (ad.Rating, (float)wins / counted);
    }

    [Test] public void BetterPlayersGetHarderOpponents()
    {
        var lo = Run(0.2f, 24, 100); var hi = Run(0.85f, 24, 500);
        TestContext.WriteLine($"low rating {lo.rating} win {lo.winRate}; high rating {hi.rating} win {hi.winRate}");
        Assert.Greater(hi.rating, lo.rating + 0.15f);
    }

    [Test] public void WinRateStaysCompetitive()
    {
        foreach (var s in new[] { 0.2f, 0.5f, 0.85f })
        {
            var r = Run(s, 30, 900 + (int)(s * 100));
            Assert.That(r.winRate, Is.InRange(0.3f, 0.8f), $"skill {s} winRate {r.winRate}");
        }
    }

    [Test] public void LiveOffsetSignsAreRight()
    {
        var e = new FightEngine(new Fighter { Name = "a", Stats = FighterStats.Uniform(50) }, new Fighter { Name = "b", Stats = FighterStats.Uniform(50) }, new FightConfig());
        e.F[1].Health = 20; Assert.Greater(AdaptiveDifficulty.LiveOffset(e), 0f);
        e.F[1].Health = 100; e.F[0].Health = 20; Assert.Less(AdaptiveDifficulty.LiveOffset(e), 0f);
    }
}

public class LossNeverRaisesRatingTests
{
    [Test] public void ANewcomersFirstTwoOpponentsAreSlowerStill()
    {
        var a = new AdaptiveDifficulty();
        Assert.Less(a.OpponentSkill(), 0.2f);
        a.Fights = 1; Assert.Less(a.OpponentSkill(), a.Rating);
        a.Fights = 2; Assert.AreEqual(a.Rating, a.OpponentSkill(), 1e-6f);
    }

    [Test] public void LosingToAStrongerFighterDoesNotRaiseIt()
    {
        var a = new AdaptiveDifficulty { Rating = 0.35f };
        a.Record(0.62f, false, false, 0, 0, 30f, 0, 2);
        Assert.LessOrEqual(a.Rating, 0.35f);
    }
}

public class AiSkillTests
{
    public static float WinRate(float s0, float s1, int fights = 200, int rounds = 6)
    {
        int w = 0, l = 0;
        for (int i = 0; i < fights; i++)
        {
            var e = new FightEngine(new Fighter { Name = "a", Stats = FighterStats.Uniform(55) }, new Fighter { Name = "b", Stats = FighterStats.Uniform(55) }, new FightConfig { Rounds = rounds, Seed = 3000 + i });
            var a = new FighterAI(e, 0, s0, i * 7 + 1); var b = new FighterAI(e, 1, s1, i * 7 + 2);
            for (int t = 0; t < 200000 && e.Phase != Phase.Over; t++) { a.Update(0.02f); b.Update(0.02f); e.Update(0.02f); }
            if (e.Result.Winner == 0) w++; else if (e.Result.Winner == 1) l++;
        }
        return w / (float)(w + l);
    }

    [Test] public void BeginnerOpponentGivesBreathingRoom()
    {
        float sum = 0;
        for (int i = 0; i < 100; i++)
        {
            var e = new FightEngine(new Fighter { Name = "a", Stats = FighterStats.Uniform(55) }, new Fighter { Name = "b", Stats = FighterStats.Uniform(55) }, new FightConfig { Rounds = 3, Seed = i });
            var ai = new FighterAI(e, 1, 0.2f, i + 2); float t = 0;
            for (; !e.F[0].Down && t < 120; t += 0.02f) { ai.Update(0.02f); e.Update(0.02f); }
            sum += t;
        }
        TestContext.WriteLine("SIM idle player is floored after " + sum / 100);
        Assert.Greater(sum / 100, 16f);
    }

    [Test] public void SkillBeatsNoSkill()
    {
        float r = WinRate(0.9f, 0.1f); TestContext.WriteLine("SKILLRATE " + r + " even " + WinRate(0.5f, 0.5f));
        Assert.Greater(r, 0.72f);
    }
}

public class MechanicTests
{
    static FightEngine New(FightConfig c = null) => new FightEngine(new Fighter { Name = "a", Stats = FighterStats.Uniform(55) }, new Fighter { Name = "b", Stats = FighterStats.Uniform(55) }, c ?? new FightConfig { Seed = 5 });
    static void Run(FightEngine e, float secs) { for (float t = 0; t < secs; t += 0.01f) e.Update(0.01f); }

    [Test] public void LateGuardParries()
    {
        var e = New(); Run(e, 0.5f);
        e.Act(0, Intent.Cross); Run(e, 0.15f); e.SetGuard(1, true); Run(e, 0.2f);
        Assert.AreEqual(100f, e.F[1].Health); Assert.IsTrue(e.Events.Exists(x => x.Type == FightEventType.Parried));
    }

    [Test] public void GuardSpamDoesNotParry()
    {
        var e = New(); Run(e, 0.5f); e.SetGuard(1, true); Run(e, 0.05f);
        e.Act(0, Intent.Cross); Run(e, 0.15f); e.SetGuard(1, false); e.SetGuard(1, true); Run(e, 0.2f);
        Assert.IsFalse(e.Events.Exists(x => x.Type == FightEventType.Parried));
    }

    [Test] public void BodyShotsLowerTheTank()
    {
        var e = New(); Run(e, 0.5f);
        for (int i = 0; i < 12; i++) { e.Distance = 0.3f; e.Act(0, Intent.HookLeft, 1f, true); Run(e, 1f); }
        Assert.Less(e.F[1].Wind, 95f);
    }

    [Test] public void ClinchHasCooldown()
    {
        var e = New(); e.Distance = 0.3f; Assert.IsTrue(e.Act(0, Intent.Clinch)); Run(e, 2f); e.Distance = 0.3f;
        Assert.IsFalse(e.Act(0, Intent.Clinch));
    }

    [Test] public void ClinchHoldsThenBreaksApart()
    {
        var e = New(); e.Distance = 0.3f; e.F[0].Daze = 70; e.F[0].LastHitAt = e.Time;
        Assert.IsTrue(e.Act(0, Intent.Clinch));
        Assert.IsFalse(e.Act(0, Intent.Jab)); Assert.IsFalse(e.Act(1, Intent.Cross)); Assert.IsFalse(e.Act(1, Intent.Clinch));
        var apart = New(); apart.F[0].Daze = 70; apart.F[0].LastHitAt = apart.Time; Run(apart, 2f);
        Run(e, 2f); Assert.Less(e.Gap, 0.8f); Assert.Less(e.F[0].Daze, apart.F[0].Daze - 4f, "holding on clears the head faster than standing off");
        Run(e, 1f);
        Assert.IsTrue(e.Events.Exists(x => x.Type == FightEventType.ClinchStart) && e.Events.Exists(x => x.Type == FightEventType.ClinchBreak));
        Assert.Greater(e.Gap, 1.3f, "pulled apart"); Assert.IsTrue(e.CanAct(0));
    }

    [Test] public void AHurtComputerGrabsHold()
    {
        var e = New(); e.Distance = 0.3f; var ai = new FighterAI(e, 1, 0.8f, 3); bool held = false;
        for (int i = 0; i < 300 && !held; i++) { e.F[1].Daze = 70; e.Distance = 0.3f; ai.Update(0.02f); e.Update(0.02f); held = e.Events.Exists(x => x.Type == FightEventType.ClinchStart && x.Who == 1); }
        Assert.IsTrue(held);
    }

    [Test] public void SpeedAndFreshnessShowInThePunches()
    {
        float Busy(float speed, float stamina)
        {
            var e = New(); e.F[1].Stats.Speed = speed; e.F[1].Stamina = stamina; e.Distance = 0.3f;
            Assert.IsTrue(e.Act(1, Intent.Cross)); return e.F[1].RecoverUntil - e.Time;
        }
        Assert.Less(Busy(90, 100), Busy(50, 100) * 0.8f, "a quick fighter is much quicker");
        Assert.Greater(Busy(20, 100), Busy(50, 100) * 1.15f, "a slow one much slower");
        Assert.Greater(Busy(50, 10), Busy(50, 100) * 1.2f, "tired arms are slow");
    }

    [Test] public void CornerWorksOncePerBreak()
    {
        var e = New(new FightConfig { Seed = 5, RoundSeconds = 1f }); Run(e, 1.1f); e.F[0].Health = 50;
        Assert.IsTrue(e.CornerWork(0, Corner.Ice)); Assert.IsFalse(e.CornerWork(0, Corner.Ice)); Assert.Greater(e.F[0].Health, 50f);
    }

    [Test] public void PunchesMarkTheSideTheyLandOn()
    {
        var e = New(); e.F[1].Stats.Defense = 0; e.F[0].Stats.Technique = 100;
        void Throw(Intent i) { e.Distance = 0.3f; e.Act(0, i); Run(e, 0.9f); e.F[1].Health = 100; e.F[1].Daze = 0; e.F[0].Stamina = 100; }
        for (int n = 0; n < 20 && e.F[1].EyeR == 0; n++) Throw(Intent.Jab);
        Assert.Greater(e.F[1].EyeR, 0f, "a left hand marks their right eye"); Assert.AreEqual(0f, e.F[1].EyeL);
        for (int n = 0; n < 20 && e.F[1].EyeL == 0; n++) Throw(Intent.Cross);
        Assert.Greater(e.F[1].EyeL, 0f, "and a right hand their left");
    }

    [Test] public void CornerTakesDownSwellingAndClosesTheLatestCut()
    {
        var e = New(new FightConfig { Seed = 5, Rounds = 3, RoundSeconds = 1f }); Run(e, 1.1f);
        e.F[0].EyeL = 40; e.F[1].CutLeft.Add(true); e.F[1].CutLeft.Add(false);
        e.CornerWork(0, Corner.Ice); Assert.Less(e.F[0].EyeL, 30f);
        e.CornerWork(1, Corner.Cutman); Assert.AreEqual(1, e.F[1].Cuts); Assert.IsTrue(e.F[1].CutLeft[0]);
    }

    [Test] public void TooManyCutsStopTheFightAtTheBell()
    {
        var e = New(new FightConfig { Seed = 5, Rounds = 3, RoundSeconds = 1f });
        for (int i = 0; i < FightEngine.MaxCuts; i++) e.F[1].CutLeft.Add(true);
        Run(e, 1.1f);
        Assert.AreEqual(Phase.Over, e.Phase); Assert.IsTrue(e.Result.OnCuts); Assert.AreEqual(0, e.Result.Winner);
    }
}
