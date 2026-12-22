using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Pugnora.Game;
using Pugnora.Sim;

public class SmokeTests
{
    [UnityTest]
    public IEnumerator FightRunsWithoutErrors()
    {
        var go = new GameObject("t"); Sfx.Init(go);
        if (Camera.main == null) { var c = new GameObject("cam"); c.AddComponent<Camera>().tag = "MainCamera"; }
        var fp = go.AddComponent<FightPresenter>();
        fp.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(50) },
                 new FightConfig { Rounds = 1, RoundSeconds = 6f, Seed = 3 }, 0.5f);
        fp.SkipIntro();
        var ai0 = new FighterAI(fp.Engine, 0, 0.5f, 1);
        for (int i = 0; i < 400 && fp.Engine.Phase != Phase.Over; i++) { ai0.Update(0.02f); yield return null; }
        Assert.IsNotNull(fp.Engine);
        fp.Cam = CamMode.FirstPerson; yield return null; yield return null;
    }
}
