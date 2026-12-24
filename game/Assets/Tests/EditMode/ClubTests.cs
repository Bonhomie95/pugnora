using System;
using System.Threading;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;

public class ClubTests
{
    static FightEngine Bout(int rounds = 3) => new FightEngine(
        new Fighter { Stats=FighterStats.Uniform(73), Human=true },
        new Fighter { Stats=FighterStats.Uniform(73), Human=true },
        new FightConfig { Rounds=rounds, RoundSeconds=1f });

    [Test]
    public void CoachNeedsAReasonAndCannotChangeAResult()
    {
        var e=Bout();
        Assert.IsFalse(e.ThrowTowel(0));
        e.F[0].Health=23;
        e.Update(1);
        Assert.IsTrue(e.ThrowTowel(0));
        Assert.AreEqual(Method.TKO,e.Result.Method);
        Assert.IsTrue(e.Result.Towel);
        Assert.AreEqual(1,e.Result.Winner);
        Assert.IsFalse(e.ThrowTowel(1));
        StringAssert.Contains("towel",Calls.Result(e.Result,default,"A","B")[0]);
    }

    [Test]
    public void CoinBalanceAndDailyBonusSurviveReload()
    {
        var club=new ClubRecord();
        Assert.IsFalse(club.Buy(0));
        var win=new FightResult { Winner=0,Method=Method.KO };
        Assert.AreEqual(125,club.Record(win,day:2));
        Assert.AreEqual(50,club.Record(win,day:2));
        Assert.AreEqual(150,club.Record(win,true));
        Assert.AreEqual(1,club.Cups);
        var initial=club.Build().Power;
        Assert.IsTrue(club.Buy(0));
        var restored=JsonUtility.FromJson<ClubRecord>(JsonUtility.ToJson(club));
        Assert.AreEqual(275,restored.Coins);
        Assert.AreEqual(initial+3,restored.Build().Power);
        restored.Coins=2000;
        for (int i=1;i<5;i++) Assert.IsTrue(restored.Buy(0));
        Assert.IsFalse(restored.Buy(0));
        Assert.AreEqual(50,restored.Record(win,day:1));
    }

    [Test]
    public void ASaveFromBeforeRewardsLoadsWithAFreshCardAndTheAlbumSurvivesReload()
    {
        var old=JsonUtility.FromJson<ClubRecord>("{\"Coins\":120,\"Wins\":3,\"LastDaily\":355,\"Levels\":[1,0,0,0,0,0,0],\"Female\":true}");
        Assert.AreEqual(120,old.Coins); Assert.IsTrue(old.Female);
        Assert.NotNull(old.Rewards);
        Assert.AreEqual(2,old.Rewards.Freezes); Assert.AreEqual(1,old.Rewards.Trunks); Assert.AreEqual(-1,old.Rewards.CardDay); Assert.AreEqual(-1,old.Rewards.Day);
        old.Rewards.Mend();
        old.Rewards.Tick(new DateTime(2027,1,10,12,0,0,DateTimeKind.Utc),TimeSpan.Zero);
        Assert.IsTrue(old.Rewards.CardReady); Assert.Greater(old.Rewards.Day,old.LastDaily,"the daily bonus is open again on the new day count");
        old.Coins+=old.Rewards.ClaimCard(); old.Rewards.TakeFreePack();
        var pulls=new System.Collections.Generic.List<Pugnora.Career.Pull>();
        old.Coins+=old.Rewards.Open(new System.Random(3),pulls);
        var back=JsonUtility.FromJson<ClubRecord>(JsonUtility.ToJson(old));
        Assert.AreEqual(old.Coins,back.Coins); Assert.AreEqual(1,back.Rewards.Streak); Assert.IsFalse(back.Rewards.CardReady);
        CollectionAssert.AreEqual(old.Rewards.Owned,back.Rewards.Owned); Assert.AreEqual(old.Rewards.Floor,back.Rewards.Floor);
        Assert.AreEqual(3,back.Rewards.Today().Length);
    }

    static void Pump(ClubLink host,ClubLink guest,Func<bool> done)
    {
        for(int i=0;i<1000 && !done();i++)
        {
            host.Poll(.003f); guest.Poll(.003f);
            Assert.IsNull(host.Error); Assert.IsNull(guest.Error);
            Thread.Sleep(1);
        }
        Assert.IsTrue(done(),"Peers did not converge.");
    }

    [Test]
    public void TwoPlayersExchangeInputsScoreAndFinishTheSeries()
    {
        using var host=new ClubLink(); using var guest=new ClubLink();
        host.Create(true,true,2384);
        guest.Join("127.0.0.1",2384);
        Pump(host,guest,()=>host.Connected && guest.Connected);
        Assert.IsTrue(guest.Series && guest.Female);
        for(int bout=0;bout<2;bout++)
        {
            host.Confirm(); guest.Confirm();
            Pump(host,guest,()=>host.Start && guest.Start);
            var a=Bout(); var b=Bout();
            host.Attach(a); guest.Attach(b);
            b.F[0].Advance=.5f;
            guest.Control(Intent.Jab,.85f,true);
            Pump(host,guest,()=>a.Flights.Count!=0);
            Assert.AreEqual(.5f,a.F[1].Advance);
            a.Update(.02f); host.Publish(); a.Events.Clear();
            Pump(host,guest,()=>b.Flights.Count!=0);
            Assert.AreEqual(0,b.Flights[0].Who);
            Assert.IsTrue(b.Flights[0].Body);
            Assert.AreEqual(a.Time,b.Time);
            Assert.AreEqual(-a.F[1].X,b.F[0].X);
            a.F[1].Health=18; a.F[1].CutLeft.Add(true);
            a.Update(1); host.Publish(); a.Events.Clear();
            Pump(host,guest,()=>b.Phase==Phase.Break);
            Assert.AreEqual(a.RoundCards[0][0],b.RoundCards[0][1]);
            guest.Control(care:(int)Corner.Cutman);
            Pump(host,guest,()=>a.F[1].Cuts==0);
            guest.Control(towel:true);
            Pump(host,guest,()=>a.Result!=null);
            host.Publish();
            Pump(host,guest,()=>b.Result!=null);
            Assert.IsTrue(b.Result.Towel);
            Assert.AreEqual(1,b.Result.Winner);
            Assert.AreEqual(0,a.Result.Winner);
            host.Complete(); guest.Complete();
        }
        Assert.IsTrue(host.Finished && guest.Finished);
        Assert.AreEqual(2,guest.Losses);
        Assert.AreEqual(2,host.Wins);
    }

    [Test]
    public void WrongCodeDoesNotStartAConnection()
    {
        using var host=new ClubLink(); using var guest=new ClubLink();
        host.Create(false,false,1245); guest.Join("127.0.0.1",5432);
        for (int i=0;i<500 && host.Error==null;i++) { guest.Poll(.01f); host.Poll(.01f); Thread.Sleep(1); }
        StringAssert.Contains("code",host.Error);
        Assert.IsFalse(host.Connected);
        Assert.IsFalse(guest.Start);
    }

    [Test]
    public void CompleteVoiceBank()
    {
        var lines=Resources.Load<TextAsset>("Broadcast").text;
        foreach(string row in lines.Trim().Split('\n'))
        {
            string id=row.Split('|')[0];
            var clip=Resources.Load<AudioClip>("Commentary/"+id);
            Assert.IsNotNull(clip,id);
            Assert.Greater(clip.length,.15f,id);
        }
    }
}
