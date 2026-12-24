using System.IO;
using System.Linq;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Sim;

/// Body frames (height, reach, weight), quick steps and showboating: the rules, not the pictures.
public class FrameAndShowTests
{
    static Fighter Of(Style s, int height = 178, int reach = 182, float kg = 70, bool human = false, string name = "T") =>
        new Fighter { Name = name, Stats = FighterStats.Uniform(60, s), Body = new Physique { HeightCm = height, ReachCm = reach, WeightKg = kg }, Human = human };
    static Fighter Dummy(int height = 178, float kg = 70) => Of(Style.Counter, height, 182, kg, human: true, name: "bag");   // a person who does nothing: no dice decide for them
    static FightEngine Ring(Fighter a, Fighter b, int seed = 3) => new FightEngine(a, b, new FightConfig { Rounds = 3, Seed = seed });
    static void Run(FightEngine e, float secs) { for (float t = 0; t < secs; t += 0.01f) e.Update(0.01f); }
    static void At(FightEngine e, float metres) { e.Distance = (metres - FightEngine.MinGap) / FightEngine.Span; }

    /// One punch from a fighter the computer plays (no lunge) at a person who stands there: its damage, or 0 if it fell short.
    static float Punch(FightEngine e, Intent i, bool body = false)
    {
        e.Events.Clear(); e.F[0].Stamina = 100;
        Assert.IsTrue(e.Act(0, i, 1f, body), i.ToString());
        Run(e, 0.6f);
        var hit = e.Events.FirstOrDefault(x => x.Type == FightEventType.Hit);
        return hit.Type == FightEventType.Hit ? hit.Value : 0f;
    }

    [Test]
    public void TheSameNameAlwaysHasTheSameFrameAndClassesGrow()
    {
        Assert.AreEqual(Physique.For("Dante Voss", 4, false, Style.Boxer), Physique.For("Dante Voss", 4, false, Style.Boxer));
        Assert.AreNotEqual(Physique.For("Dante Voss", 4, false, Style.Boxer), Physique.For("Kofi Adara", 4, false, Style.Boxer));
        float last = 0;
        for (int c = 0; c < 9; c++)
        {
            float sum = 0;
            foreach (bool female in new[] { false, true })
                for (int i = 0; i < 200; i++)
                {
                    var p = Physique.For("Boxer " + i + (female ? "a" : "o"), c, female, (Style)(i % 4));
                    string who = $"class {c} {(female ? "f" : "m")} {p.HeightCm} cm {p.ReachCm} cm {p.WeightKg} kg";
                    Assert.That(p.HeightCm, Is.InRange(Physique.TypicalHeight(c, female) - 12f, Physique.TypicalHeight(c, female) + 12f), who);
                    Assert.That(p.ReachCm / (float)p.HeightCm, Is.InRange(0.96f, 1.10f), who);
                    Assert.That(p.Bmi, Is.InRange(17f, 35f), who);
                    if (!female) sum += p.HeightCm;
                }
            Assert.Greater(sum / 200f, last, "heavier classes are taller on average"); last = sum / 200f;
        }
        Assert.AreEqual(1f, default(Physique).ReachK); Assert.AreEqual(1f, default(Physique).Girth);   // unknown fights as the average
    }

    [Test]
    public void LongArmsLandFromFartherOut()
    {
        // an average jab carries 1.31 m; eighteen more centimetres of reach carry it past 1.36
        foreach (var (reach, lands) in new[] { (182, false), (200, true) })
        {
            var e = Ring(Of(Style.Boxer, 180, reach), Dummy()); At(e, 1.34f);
            Assert.AreEqual(lands, Punch(e, Intent.Jab) > 0, reach + " cm of reach at 1.34 m");
        }
    }

    [Test]
    public void FramesChangeWhatAPunchDoes()
    {
        float Cross(float metres, bool body = false, int mine = 178, int theirs = 178, float kg = 70, float theirKg = 70, Style s = Style.Boxer)
        { var e = Ring(Of(s, mine, 182, kg), Dummy(theirs, theirKg)); At(e, metres); return Punch(e, Intent.Cross, body); }

        float clean = Cross(1.15f);
        Assert.Greater(clean, 0);
        Assert.AreEqual(0.75f, Cross(0.9f) / clean, 0.01f, "a cross thrown chest to chest is smothered");
        Assert.AreEqual(1.10f, Cross(1.15f, true, 170, 180) / Cross(1.15f, true, 180, 170), 0.01f, "the shorter one digs to the body");
        Assert.AreEqual(1.05f, Cross(1.15f, false, 190, 178) / clean, 0.01f, "the taller one punches down the pipe");
        Assert.AreEqual(1.12f, Cross(1.15f, false, 178, 178, 100, 60) / clean, 0.01f, "weight tells, up to a point");
        Assert.AreEqual(1.06f, Cross(1.15f, s: Style.Puncher) / clean, 0.01f, "a puncher with the feet set");

        // and none of it touches a fighter whose frame is unknown
        var old = Ring(new Fighter { Name = "T", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "bag", Stats = FighterStats.Uniform(60, Style.Counter), Human = true }); At(old, 1.15f);
        Assert.AreEqual(clean, Punch(old, Intent.Cross), 0.01f);   // not exactly: a lean frame has a breath more left when the punch lands
    }

    [Test]
    public void QuickStepsGoWhereTheyArePointed()
    {
        var e = Ring(Of(Style.Counter, human: true), Dummy()); At(e, 1.4f);
        float gap = e.Gap;
        Assert.IsTrue(e.Act(0, Intent.StepIn)); Run(e, 0.3f); Assert.Less(e.Gap, gap - 0.3f, "in");
        Assert.IsFalse(e.Act(0, Intent.StepIn), "not again at once"); Run(e, 0.6f);
        gap = e.Gap; float tank = e.F[0].Stamina;
        Assert.IsTrue(e.Act(0, Intent.StepOut)); Assert.AreEqual(tank - 2f, e.F[0].Stamina, 1e-3f); Run(e, 0.3f); Assert.Greater(e.Gap, gap + 0.3f, "out");
        foreach (var (step, sign) in new[] { (Intent.StepRight, 1f), (Intent.StepLeft, -1f) })
        {
            Run(e, 0.6f);
            gap = e.Gap; var (fx, fz) = e.Facing(0); float x = e.F[0].X, z = e.F[0].Z;
            Assert.IsTrue(e.Act(0, step)); Run(e, 0.3f);
            Assert.AreEqual(gap, e.Gap, 0.03f, "round them, not at them");
            float across = (e.F[0].X - x) * fz + (e.F[0].Z - z) * -fx;   // along their own right
            Assert.Greater(across * sign, 0.3f, step.ToString());
        }
    }

    [Test]
    public void TheFeetAreFreeWhileTheHandsComeBack()
    {
        var e = Ring(Of(Style.Counter, human: true), Dummy()); At(e, 1.2f);
        Assert.IsTrue(e.Act(0, Intent.Cross));
        Assert.IsFalse(e.Act(0, Intent.StepOut), "not while the punch is on its way");
        Run(e, 0.3f);
        Assert.IsFalse(e.CanAct(0), "still recovering"); Assert.IsTrue(e.Act(0, Intent.StepOut), "stick and move");
    }

    [Test]
    public void ASideStepMakesThemMiss()
    {
        var e = Ring(Of(Style.Boxer), Dummy()); At(e, 1.2f);
        e.Events.Clear(); Assert.IsTrue(e.Act(0, Intent.Jab)); Assert.IsTrue(e.Act(1, Intent.StepLeft));
        Run(e, 0.5f);
        Assert.IsTrue(e.Events.Any(x => x.Type == FightEventType.Evaded), "stepped off the line"); Assert.IsFalse(e.Events.Any(x => x.Type == FightEventType.Hit));
        Assert.IsTrue(e.Events.Any(x => x.Type == FightEventType.Step && x.Who == 1 && x.Value == 2f));
    }

    [Test]
    public void AnOutBoxerCirclesFasterThanAPuncher()
    {
        float Arc(Style s)
        {
            var e = Ring(Of(s, human: true), Dummy()); At(e, 1.5f); float x = e.F[0].X, z = e.F[0].Z;
            e.F[0].Strafe = 1f; Run(e, 1f);
            return (float)System.Math.Sqrt((e.F[0].X - x) * (e.F[0].X - x) + (e.F[0].Z - z) * (e.F[0].Z - z));
        }
        Assert.Greater(Arc(Style.Boxer), Arc(Style.Puncher) * 1.15f);
    }

    [Test]
    public void ATauntCarriedOffPays()
    {
        var e = Ring(Of(Style.Boxer, human: true), Dummy()); At(e, 2.2f);
        e.F[0].Stamina = 50; e.Events.Clear();
        Assert.IsTrue(e.Act(0, Intent.Taunt)); Assert.IsTrue(e.F[0].TauntLive);
        e.SetGuard(0, true); Assert.IsFalse(e.GuardActive(0), "hands stay down"); Assert.IsFalse(e.Act(0, Intent.Jab), "committed");
        Assert.IsFalse(e.Act(0, Intent.StepOut), "committed"); Assert.IsTrue(e.F[0].TauntLive);
        e.SetGuard(0, false); Run(e, 1.4f);
        Assert.IsFalse(e.F[0].TauntLive); Assert.Greater(e.F[0].Stamina, 57f, "a breather");
        Assert.Greater(e.F[1].RattledUntil, e.Time, "and an opponent with something to prove");
        Assert.AreEqual(1, e.Events.Count(x => x.Type == FightEventType.Taunt && x.Flag), "the bow");
        Assert.IsFalse(e.Act(0, Intent.Taunt), "not again for a while");

        // the swagger is in the next punch that lands, and only that one
        At(e, 1.15f); e.F[0].Human = false;
        float first = Punch(e, Intent.Cross), second = Punch(e, Intent.Cross);
        Assert.AreEqual(1.15f, first / second, 0.01f);
        Run(e, 10f); At(e, 2.2f); Assert.IsTrue(e.Act(0, Intent.Taunt), "ten seconds on");
    }

    [Test]
    public void CaughtShowingOffCostsWhatACounterCosts()
    {
        var plain = Ring(Of(Style.Boxer), Dummy()); At(plain, 1.15f); float usual = Punch(plain, Intent.Cross);
        var e = Ring(Of(Style.Boxer), Dummy()); At(e, 1.15f);
        Assert.IsTrue(e.Act(1, Intent.Taunt));
        float caught = Punch(e, Intent.Cross);
        Assert.AreEqual(1.5f, caught / usual, 0.01f);
        Assert.IsTrue(e.Events.First(x => x.Type == FightEventType.Hit).Flag); Assert.IsFalse(e.F[1].TauntLive);
        Run(e, 2f);
        Assert.AreEqual(0f, e.F[0].RattledUntil, "no bow, no reward"); Assert.IsFalse(e.Events.Any(x => x.Type == FightEventType.Taunt && x.Flag));
    }

    [Test]
    public void WalkingAwayOrPunchingGivesTheTauntUp()
    {
        foreach (bool punch in new[] { true, false })
        {
            var e = Ring(Of(Style.Boxer, human: true), Dummy()); At(e, 2.2f); e.Events.Clear();
            Assert.IsTrue(e.Act(0, Intent.Taunt)); Run(e, 0.5f);
            if (punch) Assert.IsTrue(e.Act(0, Intent.Jab)); else { e.F[0].Advance = -1f; Run(e, 0.05f); }
            Assert.IsFalse(e.F[0].TauntLive); Run(e, 1.5f);
            Assert.IsFalse(e.Events.Any(x => x.Type == FightEventType.Taunt && x.Flag));
        }
    }

    [Test]
    public void TheWifiGuestSeesStepsAndTaunts()
    {
        var host = Ring(Of(Style.Boxer, human: true), Of(Style.Counter, 172, 170, 68, human: true)); At(host, 2.2f);
        Assert.IsTrue(host.Act(0, Intent.Taunt)); Assert.IsTrue(host.Act(1, Intent.StepRight)); host.Update(0.02f);
        var bytes = new MemoryStream(); host.WriteFrame(new BinaryWriter(bytes)); bytes.Position = 0;
        var guest = Ring(Of(Style.Counter, 172, 170, 68, human: true), Of(Style.Boxer, human: true));   // the guest is always in the blue corner
        guest.ReadFrame(new BinaryReader(bytes));
        Assert.AreEqual(bytes.Length, bytes.Position, "every byte written is read");
        Assert.IsTrue(guest.F[1].TauntLive); Assert.AreEqual(host.F[0].TauntUntil, guest.F[1].TauntUntil); Assert.AreEqual(host.F[0].TauntReadyAt, guest.F[1].TauntReadyAt);
        Assert.AreEqual(host.F[0].Taunts, guest.F[1].Taunts); Assert.AreEqual(host.F[0].TauntKind, guest.F[1].TauntKind);
        Assert.AreEqual(host.F[1].DashSide, guest.F[0].DashSide, "their own right is still their own right"); Assert.Greater(guest.F[0].DashSide, 0f);
        Assert.AreEqual(host.F[1].SlipSide, guest.F[0].SlipSide);
        Assert.IsTrue(guest.Events.Any(x => x.Type == FightEventType.Taunt && x.Who == 1)); Assert.IsTrue(guest.Events.Any(x => x.Type == FightEventType.Step && x.Who == 0));
    }

    [Test]
    public void ShowmenShowOffAndFightsStillEnd()
    {
        int taunts = 0, bows = 0, caught = 0, stoppages = 0, steps = 0; const int Fights = 60;
        for (int seed = 1; seed <= Fights; seed++)
        {
            var a = Of((Style)(seed % 4), 176 + seed % 9, 180 + seed % 13, 68 + seed % 5, name: "Dante Voss " + seed);
            var b = Of((Style)(seed / 4 % 4), 174 + seed % 11, 178 + seed % 7, 68 + seed % 4, name: "Kofi Adara " + seed);
            var e = new FightEngine(a, b, new FightConfig { Rounds = 4, Seed = seed });
            var ai0 = new FighterAI(e, 0, 0.6f, seed * 2 + 1); var ai1 = new FighterAI(e, 1, 0.6f, seed * 2 + 2);
            for (int i = 0; i < 200000 && e.Phase != Phase.Over; i++)
            {
                ai0.Update(0.02f); ai1.Update(0.02f); e.Update(0.02f);
                foreach (var x in e.Events)
                {
                    if (x.Type == FightEventType.Taunt) { if (x.Flag) bows++; else taunts++; }
                    if (x.Type == FightEventType.Step) steps++;
                    if (x.Type == FightEventType.Hit && x.Flag && e.F[1 - x.Who].TauntUntil == e.Time) caught++;
                }
                e.Events.Clear();
            }
            Assert.AreEqual(Phase.Over, e.Phase, "fight " + seed + " never ended");
            if (e.Result.Method == Method.KO || e.Result.Method == Method.TKO) stoppages++;
        }
        System.Console.WriteLine($"SHOW {Fights} fights: {taunts} taunts, {bows} carried off, {caught} caught, {steps} quick steps, {stoppages} stoppages");
        Assert.Greater(taunts, Fights / 6, "showmen should show off now and then"); Assert.Less(taunts, Fights * 12, "but not all night");
        Assert.Greater(bows, 0); Assert.Greater(steps, Fights);
        Assert.That(stoppages, Is.InRange(Fights * 15 / 100, Fights * 85 / 100), "the new rules must not turn every fight into a knockout or a waltz");
    }

    [Test]
    public void TheComputerNeverShowsOffWithinAPersonsReach()
    {
        for (int seed = 1; seed <= 12; seed++)
        {
            var e = new FightEngine(Dummy(), Of(Style.Boxer, name: "Dante Voss " + seed), new FightConfig { Rounds = 2, Seed = seed });
            var ai = new FighterAI(e, 1, 0.7f, seed); bool was = false;
            for (int i = 0; i < 20000 && e.Phase != Phase.Over; i++)
            {
                e.F[0].Advance = i / 300 % 2 == 0 ? 1f : -1f;   // a person wandering in and out, throwing the odd jab that falls short
                if (i % 90 == 0) e.Act(0, Intent.Jab);
                ai.Update(0.02f); e.Update(0.02f);
                if (e.F[1].TauntLive && !was) Assert.GreaterOrEqual(e.Gap, e.ReachMetres(0, Intent.Jab) + 0.2f, "seed " + seed);
                was = e.F[1].TauntLive; e.Events.Clear();
            }
        }
    }
}
