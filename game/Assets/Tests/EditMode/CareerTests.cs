using System;
using System.Linq;
using NUnit.Framework;
using Pugnora.Career;
using Pugnora.Sim;

public class CareerRuleTests
{
    static CareerGame New() => CareerGame.New("Ada Test", Gender.Female, WeightClass.Middleweight, Style.Counter, 2, 3, 9);

    [Test] public void SaveRoundTripsEverything()
    {
        var g = New(); g.Train(Attr.Power); g.P.Money = 1234; g.P.Gems = 7;
        for (int i = 0; i < 5; i++) g.NextMonth();
        g.Train(Attr.Speed);
        var back = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(SaveData.From(g))).ToGame();
        Assert.AreEqual("Ada Test", back.P.Name); Assert.AreEqual(1234, back.P.Money); Assert.AreEqual(2, back.P.Slots, "training slots must persist");
        Assert.AreEqual(g.P.Stats.Power, back.P.Stats.Power, 0.01f); Assert.AreEqual(Style.Counter, back.P.Stats.Style);
        Assert.AreEqual(g.Rank, back.Rank);
        CollectionAssert.AreEqual(g.Division.Belts.Values.Select(b => b.Name).ToList(), back.Division.Belts.Values.Select(b => b.Name).ToList());
    }

    [Test] public void FirstOpponentsAreBeginners()
    {
        var g = New(); var am = g.Start(FightKind.Amateur);
        Assert.Less(am.Foe.Stats.Overall, 36f);
        g.P.AmateurWins = 5; g.TurnPro(); var pro = g.Start(FightKind.Pro);
        Assert.Less(pro.Foe.Stats.Overall, 50f); Assert.IsFalse(g.Division.Belts.ContainsValue(pro.Opponent));
    }

    [Test] public void ResultMessageSurvivesTheMonthPassing()
    {
        var g = New(); var b = g.Start(FightKind.Amateur);
        g.Finish(b, 0, Method.UD, 20f, 0, 10, 20);
        StringAssert.Contains("Amateur win", g.Message); Assert.AreEqual(1, g.P.AmateurWins); Assert.AreEqual(1, g.P.Month);
    }

    [Test] public void WomensDivisionsGetWomensNames()
    {
        var w = new World(5);
        foreach (var b in w.Get(Gender.Female, WeightClass.Welterweight).Roster)
            StringAssert.IsMatch("(na|ya|ra|lia|ri|sha|mi|la|nka|elle|ssa|di|via|ne|ta) ", b.Name);
    }

    [Test] public void NoFamilyFillsADivision()
    {
        foreach (int seed in new[] { 2026, 1, 77, 4242 })   // the exhibition cast, and worlds a career might draw
        foreach (var d in new World(seed).Divisions)
        {
            Assert.AreEqual(d.Roster.Count, d.Roster.Select(b => b.Name).Distinct().Count(), "two boxers share a name");
            Assert.LessOrEqual(d.Roster.GroupBy(b => b.Name.Substring(b.Name.IndexOf(' ') + 1)).Max(f => f.Count()), 2, "a family fills the table");
        }
    }

    [Test] public void ShopIsGatedByLevelAndGearIsCapped()
    {
        var g = New(); g.P.Money = 100_000_000;
        Assert.AreEqual(BuyResult.LevelTooLow, Shop.Buy(g.P, Shop.Find("gl_elite")));
        g.P.Fame = 2000; Assert.AreEqual(BuyResult.Ok, Shop.Buy(g.P, Shop.Find("gl_elite")));
        Assert.LessOrEqual(Shop.GearBonus(g.P, Attr.Power), 2f + 0.3f * g.P.Level);
        Assert.AreEqual(g.P.Stats.Power, Shop.EffectiveStats(g.P, true).Power, 0.001f);
    }

    [Test] public void IdleSkillsFade()
    {
        var g = New(); float before = g.P.Stats.Speed;
        for (int i = 0; i < 12; i++) g.NextMonth();
        Assert.Less(g.P.Stats.Speed, before);
    }

    [Test] public void UndefendedTitleIsStripped()
    {
        var g = New(); g.P.Amateur = false; var body = World.Bodies[0]; g.Division.Belts[body] = g.Me; g.P.Belts.Add(body);
        for (int i = 0; i < 14; i++) g.NextMonth();
        Assert.IsEmpty(g.P.Belts); Assert.IsFalse(g.Division.Belts[body].IsPlayer);
    }

    [Test] public void WeightMoveVacatesAndRelocates()
    {
        var g = New(); g.P.Amateur = false; g.P.Fame = 500; g.MoveWeight(1);
        Assert.AreEqual(WeightClass.LightHeavyweight, g.P.Class); Assert.IsTrue(g.Division.Roster.Contains(g.Me));
        Assert.IsFalse(g.World.Get(Gender.Female, WeightClass.Middleweight).Roster.Any(b => b.IsPlayer));
    }

    [Test] public void RetiringPassesTheLegacyOn()
    {
        foreach (var coach in new[] { false, true })
        {
            var g = New(); g.P.Money = 1000; g.P.Wins = 30; g.P.Owned.Add("car_sedan");
            g.Retire(coach, Gender.Male, 4);
            Assert.AreEqual(2, g.P.Generation); Assert.AreEqual(1, g.P.HallOfFame.Count); Assert.IsTrue(g.P.Owned.Contains("car_sedan"));
            Assert.AreEqual(coach ? 1000 : 500, g.P.Money); Assert.AreEqual(Gender.Male, g.P.Gender); Assert.AreEqual(1, g.Division.Roster.Count(b => b.IsPlayer));
        }
    }
}

/// Plays whole careers with a simulated person of fixed skill, through the real fight engine.
public class CareerPlaythroughTests
{
    public sealed class Summary { public CareerGame G; public int Fights, ProAt = -1, FirstTitleFights = -1, MaxLevel; public float Age; }

    public static Summary Play(float playerSkill, int seed, int maxFights)
    {
        var g = CareerGame.New("Sim " + seed, Gender.Male, WeightClass.Welterweight, Style.Boxer, 0, 0, seed);
        var s = new Summary { G = g }; int guard = 0;
        while (s.Fights < maxFights && !Training.ShouldRetire(g.P) && guard++ < 3000)
        {
            while (g.CanTrain && g.P.Fatigue < 45f)
            {
                var weakest = (Attr)Enumerable.Range(0, 7).OrderBy(i => AttrUtil.Get(g.P.Stats, (Attr)i)).First();
                if (g.P.Slots == 3) g.Camp(); else g.Train(weakest);
            }
            if (g.CanTurnPro) { g.TurnPro(); s.ProAt = s.Fights; }
            foreach (var it in Shop.Catalog) if (it.Bonus != null || it.Id == "gym_up" && g.P.GymLevel < 5) { if (g.P.Money > it.Price * 3) Shop.Buy(g.P, it); }
            FightKind? k = null;
            foreach (var c in new[] { FightKind.Tournament, FightKind.Defence, FightKind.Title, FightKind.Pro, FightKind.Amateur })
                if (g.CanFight(c, out _)) { if (c == FightKind.Defence && g.P.Month - g.P.LastDefence < 5) continue; k = c; break; }
            if (k == null || g.P.Fatigue > 60f) { g.NextMonth(); continue; }
            var b = g.Start(k.Value);
            var e = new FightEngine(b.Mine, b.Foe, b.Config);
            var me = new FighterAI(e, 0, playerSkill, b.Config.Seed + 1); var foe = new FighterAI(e, 1, b.AiSkill, b.Config.Seed + 2);
            for (int t = 0; t < 400000 && e.Phase != Phase.Over; t++) { me.Update(0.025f); foe.Update(0.025f); e.Update(0.025f); }
            var r = e.Result;
            g.Finish(b, r.Winner, r.Method, 100f - b.Mine.Health, b.Mine.KnockdownsFight, b.Mine.Landed, b.Mine.Thrown);
            s.Fights++; if (s.FirstTitleFights < 0 && g.P.Belts.Count > 0) s.FirstTitleFights = s.Fights;
            s.MaxLevel = Math.Max(s.MaxLevel, g.P.Level);
        }
        s.Age = g.P.Age; return s;
    }

    static string Line(float skill, Summary s)
    {
        var p = s.G.P;
        return $"SIM skill {skill} fights {s.Fights} am {p.AmateurWins}-{p.AmateurLosses} medals {p.Medals} pro {p.Wins}-{p.Losses}-{p.Draws} ko {p.Kos} proAt {s.ProAt} title@ {s.FirstTitleFights} belts {p.Belts.Count} level {s.MaxLevel} ovr {p.Stats.Overall:0} money {p.Money} dmg {p.Damage:0} age {s.Age:0.0} rank {s.G.Rank}";
    }

    [Test] public void AGoodPlayerClimbsToATitle()
    {
        var s = Play(0.85f, 11, 90); TestContext.WriteLine(Line(0.85f, s));
        Assert.Greater(s.ProAt, 0); Assert.Greater(s.FirstTitleFights, 10, "title should take work"); Assert.Greater(s.MaxLevel, 20);
    }

    [Test] public void AnAverageCareerProgresses()
    {
        var s = Play(0.55f, 23, 80); TestContext.WriteLine(Line(0.55f, s));
        Assert.Greater(s.ProAt, 0); Assert.Greater(s.G.P.Wins, 5); Assert.Less(s.Age, 38.5f);
    }

    [Test] public void APoorPlayerIsNotStuck()
    {
        var s = Play(0.2f, 37, 40); TestContext.WriteLine(Line(0.2f, s));
        Assert.Greater(s.G.P.AmateurWins + s.G.P.Wins, 2);
    }
}
