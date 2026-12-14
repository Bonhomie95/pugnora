using System;
using System.Linq;
using NUnit.Framework;
using Pugnora.Career;
using Pugnora.Sim;

public class CareerTests
{
    [Test] public void TrainingHasDiminishingReturns()
    {
        var p = new CareerProfile(); float g0 = Training.Train(p, Attr.Power, 1f);
        p.Stats.Power = 60f; p.Fame = 5000; float g1 = Training.Train(p, Attr.Power, 1f);
        Assert.Greater(g0, g1);
    }

    [Test] public void LevelCeilingSlowsGrinding()
    {
        var p = new CareerProfile { Fame = 0 }; p.Stats.Speed = Training.Ceiling(p) + 1f;
        float slow = Training.Train(p, Attr.Speed, 1f);
        var q = new CareerProfile { Fame = 2000 }; q.Stats.Speed = Training.Ceiling(p) + 1f;
        Assert.Greater(Training.Train(q, Attr.Speed, 1f), slow * 3f);
    }

    [Test] public void IdleStatsDecay()
    {
        var p = new CareerProfile(); p.Stats.Chin = 60f; var rng = new Random(1);
        for (int i = 0; i < 12; i++) Training.AdvanceWeek(p, rng);
        Assert.Less(p.Stats.Chin, 58f);
    }

    [Test] public void RegularTrainingKeepsStat()
    {
        var p = new CareerProfile(); p.Stats.Chin = 50f; var rng = new Random(1);
        for (int i = 0; i < 12; i++) { Training.Train(p, Attr.Chin, 0.5f); Training.AdvanceWeek(p, rng); }
        Assert.GreaterOrEqual(p.Stats.Chin, 50f);
    }

    [Test] public void ShopIsLevelGatedEvenWithMoney()
    {
        var p = new CareerProfile { Money = 10_000_000, Gems = 5000 };
        var elite = Shop.Catalog.First(i => i.Id == "gl_elite");
        Assert.AreEqual(BuyResult.LevelTooLow, Shop.Buy(p, elite));
        p.Fame = 50 * 25; Assert.AreEqual(BuyResult.Ok, Shop.Buy(p, elite));
        Assert.AreEqual(BuyResult.AlreadyOwned, Shop.Buy(p, elite));
    }

    [Test] public void RankedIgnoresGear()
    {
        var p = new CareerProfile { Fame = 50 * 25, Money = 1_000_000 }; Shop.Buy(p, Shop.Catalog.First(i => i.Id == "gl_elite"));
        Assert.Greater(Shop.EffectiveStats(p, false).Power, Shop.EffectiveStats(p, true).Power);
        Assert.AreEqual(p.Stats.Power, Shop.EffectiveStats(p, true).Power, 0.001f);
    }

    [Test] public void GearBonusIsCappedByLevel()
    {
        var p = new CareerProfile { Fame = 50 * 40, Money = long.MaxValue / 4, Gems = 100000 };
        foreach (var it in Shop.Catalog) Shop.Buy(p, it);
        Assert.LessOrEqual(Shop.GearBonus(p, Attr.Power), 2f + 0.3f * p.Level + 0.001f);
    }

    [Test] public void PurseGrowsWithOpponentLevel() =>
        Assert.Greater(Purse.For(new CareerProfile(), 20, true), Purse.For(new CareerProfile(), 5, true));

    [Test] public void WorldRunsAndRankingsMove()
    {
        var w = new World(42); var d = w.Get(Gender.Female, WeightClass.Lightweight); int before = d.Rankings.First().Points;
        for (int i = 0; i < 100; i++) w.Week();
        Assert.AreEqual(18, w.Divisions.Count); Assert.AreEqual(3, d.Belts.Count);
        Assert.AreNotEqual(before, d.Rankings.First().Points);
        foreach (var dv in w.Divisions) foreach (var b in dv.Belts.Values) Assert.IsTrue(dv.Roster.Contains(b));
    }

    [Test] public void PlayerCanEnterWorldAndFindOpponent()
    {
        var w = new World(1); var p = new CareerProfile { Gender = Gender.Female, Class = WeightClass.Heavyweight };
        var me = w.AddPlayer(p); var opp = w.PickOpponent(w.Get(p.Gender, p.Class), me, 3);
        Assert.IsNotNull(opp); Assert.AreNotSame(me, opp);
    }

    [Test] public void LegacyPassesHalfWealth()
    {
        var p = new CareerProfile { Money = 1000 }; var h = Legacy.Pass(p, Gender.Male);
        Assert.AreEqual(500, h.Money);
    }
}

public class SaveTests
{
    [Test] public void SaveRoundTrips()
    {
        var w = new World(9); var p = new CareerProfile { Name = "Ada", Gender = Gender.Female, Class = WeightClass.Middleweight, Money = 1234, Fame = 77, Wins = 3 };
        p.Stats.Power = 61.5f; p.Stats.Style = Style.Counter; p.Owned.Add("gl_basic"); p.Belts.Add("Atlas"); var me = w.AddPlayer(p); me.Points = 55;
        for (int i = 0; i < 5; i++) w.Week();
        var json = UnityEngine.JsonUtility.ToJson(SaveData.From(p, w, me));
        var q = UnityEngine.JsonUtility.FromJson<SaveData>(json).ToProfile(out var w2, out var me2);
        Assert.AreEqual("Ada", q.Name); Assert.AreEqual(Gender.Female, q.Gender); Assert.AreEqual(61.5f, q.Stats.Power, 0.01f);
        Assert.AreEqual(Style.Counter, q.Stats.Style); Assert.IsTrue(q.Owned.Contains("gl_basic")); Assert.AreEqual(1, q.Belts.Count);
        Assert.AreEqual(5, w2.Weeks); Assert.AreEqual(55, me2.Points);
    }
}
