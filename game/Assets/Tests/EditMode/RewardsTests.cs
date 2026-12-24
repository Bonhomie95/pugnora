using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pugnora.Career;

/// The rules behind Fight Week, missions, packs and the album: what a day pays, and what cannot be had twice.
public class RewardsTests
{
    static readonly DateTime Evening = new DateTime(2027, 1, 10, 20, 0, 0, DateTimeKind.Utc);
    static Rewards At(Rewards r, double days, double zone = 0) { r.Tick(Evening.AddDays(days), TimeSpan.FromHours(zone)); return r; }

    [Test]
    public void TheCardPaysOnceADayAndAStreakForgivesTwoMissedDays()
    {
        var r = At(new Rewards(), 0); int coins = 0;
        Assert.IsTrue(r.CardReady);
        coins += r.ClaimCard(); Assert.AreEqual(60, coins); Assert.AreEqual(0, r.ClaimCard(), "one step a day");
        for (int d = 1; d < 7; d++) coins += At(r, d).ClaimCard();
        Assert.AreEqual(560, coins); Assert.AreEqual(3, r.Packs); Assert.AreEqual(1, r.BigPacks); Assert.AreEqual(7, r.Streak);

        At(r, 8);                                   // day 7 missed: a freeze covers it
        Assert.AreEqual(7, r.Standing); r.ClaimCard(); Assert.AreEqual(8, r.Streak); Assert.AreEqual(1, r.Freezes);
        At(r, 11);                                  // two more missed with one freeze left: the streak is gone, the card is not
        Assert.AreEqual(0, r.Standing); r.ClaimCard(); Assert.AreEqual(1, r.Streak); Assert.AreEqual(8, r.BestStreak);
        Assert.AreEqual(9, r.CardStep, "the card itself never goes back");
        for (int d = 12; d < 18; d++) At(r, d).ClaimCard();
        Assert.AreEqual(2, r.Freezes, "a week kept earns a freeze back");
    }

    [Test]
    public void AClockSetBackOrAChangeOfTimeZoneOpensNothingTwice()
    {
        var r = At(new Rewards(), 0); int claims = r.ClaimCard() > 0 ? 1 : 0;
        At(r, -3); Assert.IsFalse(r.CardReady); Assert.IsTrue(r.ClockBehind); Assert.AreEqual(0, r.ClaimCard());
        At(r, 0); Assert.IsFalse(r.ClockBehind);
        for (int i = 0; i < 6; i++)                 // flying east and west all evening: the far side's tomorrow may open once, never again
        {
            At(r, 0, 12); if (r.CardReady) { r.ClaimCard(); claims++; }
            At(r, 0, -12); if (r.CardReady) { r.ClaimCard(); claims++; }
        }
        Assert.AreEqual(2, claims);

        r.TakeAdPack(); Assert.IsFalse(r.AdPackReady);
        r.Tick(Evening.AddDays(-1), TimeSpan.Zero); Assert.IsFalse(r.AdPackReady, "an earlier clock does not shorten the wait");
        r.Tick(Evening.AddHours(3.9), TimeSpan.Zero); Assert.IsFalse(r.AdPackReady);
        r.Tick(Evening.AddHours(4.01), TimeSpan.Zero); Assert.IsTrue(r.AdPackReady);
    }

    [Test]
    public void ThreeDifferentMissionsADayAndTheThirdPaysAPack()
    {
        var r = new Rewards(); int winDay = -1;
        for (int d = 0; d < 400; d++)
        {
            var three = At(r, d).Today();
            Assert.AreEqual(3, three.Length); Assert.AreEqual(3, three.Select(m => m.Goal).Distinct().Count(), "day " + d);
            if (winDay < 0 && three.Any(m => m.Goal == Goal.Win)) winDay = d;
        }
        r = At(new Rewards(), winDay); var today = r.Today(); int win = Array.FindIndex(today, m => m.Goal == Goal.Win);
        r.Fought(new Tally { Won = true, Sparring = true, Landed = 5 });
        Assert.AreEqual(0, r.Progress[win], "a sparring win is not a win");
        Assert.AreEqual(0, r.ClaimMission(win));
        for (int i = 0; i < 3; i++) r.Fought(new Tally { Won = true, Stoppage = true, Daily = true, Landed = 70, Knockdowns = 1, Bows = 1 });
        Assert.AreEqual(3, r.Waiting - 2, "three missions waiting, beside the card and the free pack");
        int coins = 0; for (int i = 0; i < 3; i++) { Assert.IsTrue(r.Done(i)); coins += r.ClaimMission(i); }
        Assert.AreEqual(today.Sum(m => m.Coins), coins); Assert.AreEqual(1, r.Packs); Assert.AreEqual(0, r.ClaimMission(0));
        At(r, winDay + 1); Assert.AreEqual(0, r.Progress.Sum()); Assert.IsFalse(r.Paid.Any(p => p));
    }

    [Test]
    public void PacksHoldEveryCardAndKeepTheirPromises()
    {
        Assert.AreEqual(1f, Rewards.Odds.Sum(), 1e-5f);
        Assert.AreEqual(Rewards.Catalogue.Length, Rewards.Catalogue.Select(c => c.Id).Distinct().Count());
        foreach (Rarity rarity in Enum.GetValues(typeof(Rarity))) Assert.IsTrue(Rewards.Catalogue.Any(c => c.Rarity == rarity), "no rarity is an empty promise");

        var r = At(new Rewards(), 0); var dice = new Random(7); var pulls = new List<Pull>();
        r.BigPacks = 1; r.Open(dice, pulls);
        Assert.AreEqual(3, pulls.Count); Assert.GreaterOrEqual(pulls[0].Item.Rarity, Rarity.Rare);
        Assert.AreEqual(0, r.Open(dice, pulls), "nothing to open"); Assert.AreEqual(3, pulls.Count);

        r.Packs = 20000; int sinceRare = 0, sinceEpic = 0; var seen = new HashSet<string>();
        for (int i = 0; i < 20000; i++)
        {
            pulls.Clear(); r.Open(dice, pulls); Assert.AreEqual(2, pulls.Count);
            sinceRare++; sinceEpic++;
            if (pulls.Any(p => p.Item.Rarity >= Rarity.Rare)) sinceRare = 0;
            if (pulls.Any(p => p.Item.Rarity >= Rarity.Epic)) sinceEpic = 0;
            Assert.Less(sinceRare, 5, "a Rare or better at least every fifth pack"); Assert.Less(sinceEpic, 20);
            foreach (var p in pulls) seen.Add(p.Item.Id);
        }
        Assert.AreEqual(Rewards.Catalogue.Length, seen.Count); Assert.AreEqual(Rewards.Catalogue.Length, r.Owned.Count); Assert.AreEqual(4, r.Pages);

        r.Packs = 5000; long back = 0; for (int i = 0; i < 5000; i++) { pulls.Clear(); back += r.Open(dice, pulls); }
        Assert.Less(back / 5000.0, Rewards.CoinPackPrice / 2.0, "a full album gets back well under what a pack costs");
    }

    [Test]
    public void CoinPacksFreePacksAndAdsAreCappedByTheDay()
    {
        var r = At(new Rewards(), 0); int coins = 299;
        Assert.IsFalse(r.BuyPack(ref coins)); coins = 1500;
        for (int i = 0; i < Rewards.CoinPacksADay; i++) Assert.IsTrue(r.BuyPack(ref coins));
        Assert.IsFalse(r.BuyPack(ref coins)); Assert.AreEqual(600, coins); Assert.AreEqual(3, r.Packs);
        Assert.IsTrue(r.FreePackReady); r.TakeFreePack(); r.TakeFreePack(); Assert.AreEqual(4, r.Packs);

        for (int i = 0; i < Rewards.AdPacksADay; i++) { r.Tick(Evening.AddHours(4.1 * i), TimeSpan.FromHours(-10)); Assert.IsTrue(r.AdPackReady); r.TakeAdPack(); }
        r.Tick(Evening.AddHours(13), TimeSpan.FromHours(-10)); Assert.IsFalse(r.AdPackReady, "three ad packs a day");
        for (int i = 0; i < Rewards.DoublesADay; i++) { Assert.IsTrue(r.CanDouble); r.Doubled(); }
        Assert.IsFalse(r.CanDouble); Assert.AreEqual(6, r.AdsToday);
        r.AdsToday = Rewards.AdsADay; Assert.IsFalse(r.CanWatch);

        At(r, 2); Assert.IsTrue(r.AdPackReady); Assert.IsTrue(r.CanDouble); Assert.IsTrue(r.FreePackReady); Assert.IsTrue(r.BuyPack(ref coins));
    }

    [Test]
    public void LegendsBoxInTheirOwnClassAndKitIsWornOnlyWhenOwned()
    {
        var r = new Rewards(); var arlon = Rewards.Catalogue.Single(c => c.Rarity == Rarity.Legendary && c.Kind == 2);
        Assert.IsEmpty(r.Legends(arlon.Value, false));
        r.Owned.Add(arlon.Id);
        Assert.AreEqual(arlon.Name, r.Legends(arlon.Value, false).Single().Name); Assert.AreEqual(94f, arlon.Fighter.Rating);
        Assert.IsEmpty(r.Legends(arlon.Value, true), "never among the other gender"); Assert.IsEmpty(r.Legends(arlon.Value - 1, false));
        foreach (var c in Rewards.Catalogue.Where(c => c.Kind == 2)) { Assert.NotNull(c.Fighter); Assert.GreaterOrEqual(c.Fighter.Losses, 0); }

        var gold = Rewards.Catalogue.Single(c => c.Id == "gloves_gold"); var red = Rewards.Catalogue.Single(c => c.Id == "trunks_red");
        r.Wear(gold); Assert.AreEqual(0, r.Gloves, "not owned, not worn");
        r.Owned.Add(gold.Id); r.Owned.Add(red.Id);
        r.Wear(gold); r.Wear(red); Assert.AreEqual(3, r.Gloves); Assert.AreEqual(0, r.Trunks); Assert.IsTrue(r.Wearing(red));
        r.Wear(gold); r.Wear(red); Assert.AreEqual(0, r.Gloves); Assert.AreEqual(1, r.Trunks);
    }
}
