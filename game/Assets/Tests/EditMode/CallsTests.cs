using System.Linq;
using NUnit.Framework;
using Pugnora.Sim;

public class CallsTests
{
    static string Said(FightResult r, Billing b = default) => string.Join(" ", Calls.Result(r, b, "KAI MERCER", "DAYO FERRAN"));

    [Test]
    public void EveryEndingNamesTheRightFighter()
    {
        var cards = new System.Collections.Generic.List<int[]> { new[] { 58, 56 }, new[] { 57, 57 }, new[] { 55, 59 } };
        foreach (Method m in new[] { Method.KO, Method.TKO, Method.UD, Method.SD, Method.MD })
            foreach (int winner in new[] { 0, 1 })
            {
                string s = Said(new FightResult { Winner = winner, Method = m, Round = 3, Cards = cards });
                string name = winner == 0 ? "Kai Mercer" : "Dayo Ferran";
                StringAssert.EndsWith(name + "!", s, m.ToString());
            }
        string draw = Said(new FightResult { Method = Method.Draw, Round = 4, Cards = cards });
        StringAssert.EndsWith("draw!", draw); StringAssert.DoesNotContain("winner", draw);
        StringAssert.Contains("58 to 56, Kai Mercer. 57 all. 59 to 55, Dayo Ferran.", draw);
        var swept = new System.Collections.Generic.List<int[]> { new[] { 25, 30 }, new[] { 25, 30 }, new[] { 25, 30 } };
        StringAssert.Contains("All three judges score it 30 to 25, Dayo Ferran.", Said(new FightResult { Winner = 1, Method = Method.UD, Round = 3, Cards = swept }));
        StringAssert.Contains("doctor", Said(new FightResult { Winner = 1, Method = Method.TKO, OnCuts = true, Round = 2 }));
    }

    [Test]
    public void TheCoachSpeaksToTheMostPressingThing()
    {
        Fighter Me() => new Fighter { Name = "A", Stats = FighterStats.Uniform(60) };
        var level = new System.Collections.Generic.List<int[]> { new[] { 10, 9, 9, 10, 10, 10 } };
        var losing = new System.Collections.Generic.List<int[]> { new[] { 9, 10, 9, 10, 10, 9 } };
        string Tip(System.Action<Fighter, Fighter> then, System.Collections.Generic.List<int[]> cards = null) { var me = Me(); var them = Me(); then(me, them); return Calls.CornerTip(me, them, cards ?? level); }

        StringAssert.Contains("cut", Tip((me, them) => { me.CutLeft.Add(true); me.CutLeft.Add(false); me.Health = 20; }));
        StringAssert.Contains("hurt. Tie", Tip((me, them) => { me.Health = 45; them.Health = 45; }));
        StringAssert.Contains("finish", Tip((me, them) => them.Health = 45));
        StringAssert.Contains("knockdown", Tip((me, them) => me.KnockdownsRound = 1));
        StringAssert.Contains("Breathe", Tip((me, them) => me.Stamina = 40));
        StringAssert.Contains("downstairs", Tip((me, them) => me.Wind = 60));
        StringAssert.Contains("behind on the cards", Tip((me, them) => { }, losing));
        StringAssert.DoesNotContain("behind", Tip((me, them) => { }));
    }

    [Test]
    public void TitlesStayOrChangeHands()
    {
        var belt = new Billing { Belt = "World Crown", Holder = 1 };
        StringAssert.EndsWith("new World Crown champion of the world, Kai Mercer!", Said(new FightResult { Winner = 0, Method = Method.KO, Round = 1 }, belt));
        StringAssert.EndsWith("Dayo Ferran is still the World Crown champion!", Said(new FightResult { Winner = 1, Method = Method.KO, Round = 1 }, belt));
        StringAssert.EndsWith("Dayo Ferran is still the World Crown champion!", Said(new FightResult { Method = Method.Draw, Round = 1 }, belt));
        var intro = Calls.Intro(belt, 12, "KAI MERCER", "DAYO FERRAN");
        Assert.IsTrue(intro.Any(l => l.Contains("red corner, the champion, Dayo Ferran")), string.Join(" ", intro));
        Assert.IsTrue(intro.Any(l => l.Contains("blue corner, Kai Mercer")));
    }

    [Test]
    public void RoundsAndCountsReadAloud()
    {
        Assert.AreEqual("Ten! Out!", Calls.Count(10));
        Assert.AreEqual("Three!", Calls.Count(3));
        Assert.AreEqual("The final round!", Calls.Round(6, 6));
        StringAssert.Contains("second half", Calls.Round(4, 6));
        Assert.AreEqual("Round two!", Calls.Round(2, 6));
        Assert.AreEqual("Round two!", Calls.Round(2, 3));
    }
}
