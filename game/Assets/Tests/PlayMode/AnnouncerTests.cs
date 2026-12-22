using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// A title fight from the introductions to the result: what is said, in what order, and that the bell waits.
public class AnnouncerTests
{
    [UnityTest]
    public IEnumerator TheNightIsAnnounced()
    {
        Time.captureDeltaTime = 1f / 30f;
        yield return null;
        var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        var fight = new GameObject("announced").AddComponent<FightPresenter>();
        var dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        var said = new List<string>(); var shots = new List<Texture2D>();
        void Listen()
        {
            var line = fight.Speaker + ": " + fight.Caption;
            if (said.Count > 0 && said[said.Count - 1] == line) return;
            said.Add(line);
        }
        fight.Begin(new Fighter { Name = "KAI MERCER", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "DAYO FERRAN", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 3, Seed = 4 }, 0.5f, new Look { Skin = 1 }, new Look { Skin = 3, Trunks = 1, Gloves = 1 }, false,
            new Billing { Class = "welterweight", Belt = "Atlas", Holder = 1 });

        int frames = 0, since = 0; string heard = "";
        while (fight.Introducing && frames++ < 900)
        {
            Assert.AreEqual(0f, fight.Engine.Time, "the bell waits for the announcer");
            yield return null; Listen(); since++;
            if (fight.Caption != heard) { heard = fight.Caption; since = 0; }
            if (since == 40 && !string.IsNullOrEmpty(dir)) shots.Add(Shot());   // the camera has had time to get there
        }
        Assert.IsFalse(fight.Introducing, "the introductions never ended");
        for (int i = 0; i < 15; i++) { yield return null; Listen(); }
        Assert.Greater(fight.Engine.Time, 0f, "and then the fight starts");
        InOrder(said, "ANNOUNCER: Ladies and gentlemen! Three rounds of welterweight boxing!", "ANNOUNCER: For the Atlas championship of the world!",
            "ANNOUNCER: In the blue corner, Kai Mercer!", "ANNOUNCER: And in the red corner, the champion, Dayo Ferran!", "REFEREE: Box!");
        if (shots.Count > 0) Sheet(shots, Path.Combine(dir, "intro.png"));

        // floored and counted out: the referee counts every number, then the announcer gives it
        fight.Scripted = true; var e = fight.Engine;
        for (int tries = 0; tries < 40 && e.Phase == Phase.Fighting; tries++)
        {
            e.F[1].Daze = 99.9f; e.F[0].Stamina = 100; e.Distance = 0.45f; e.Act(0, Intent.Cross);
            for (int i = 0; i < 21; i++) { yield return null; Listen(); }
        }
        Assert.AreEqual(Phase.Counting, e.Phase, "no knockdown");
        e.F[1].GetUpAt = 20f;
        // slow motion after a knockdown runs on the real clock, and headless frames are tiny: allow plenty of them
        for (int i = 0; i < 20000 && !said.Contains("ANNOUNCER: And we have a new Atlas champion of the world, Kai Mercer!"); i++) { yield return null; Listen(); }
        InOrder(said, "REFEREE: One!", "REFEREE: Five!", "REFEREE: Nine!", "REFEREE: Ten! Out!",
            "ANNOUNCER: The winner by knockout in round one, Kai Mercer!", "ANNOUNCER: And we have a new Atlas champion of the world, Kai Mercer!");

        // between rounds: time, the next round called before the bell, box, and at the end the cards
        fight.Begin(new Fighter { Name = "KAI MERCER", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "DAYO FERRAN", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 2, RoundSeconds = 3f, Seed = 4 }, 0.5f);
        fight.SkipIntro(); said.Clear();
        for (int i = 0; i < 20000 && !said.Exists(l => l.StartsWith("ANNOUNCER: We go to the scorecards.")); i++) { yield return null; Listen(); }
        InOrder(said, "REFEREE: Box!", "REFEREE: Time!", "ANNOUNCER: The final round!", "REFEREE: Box!", "REFEREE: Time!");
        Assert.IsTrue(said.Exists(l => l.StartsWith("COACH: ")), "the corner said nothing:\n" + string.Join("\n", said));
        Assert.IsTrue(said.Exists(l => l.StartsWith("ANNOUNCER: We go to the scorecards.")), "no scorecards:\n" + string.Join("\n", said));

        // up at eight: the number is heard before "Box!"
        fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 2, Seed = 4 }, 0.5f, billing: new Billing { Sparring = true });
        fight.Scripted = true; e = fight.Engine; said.Clear();
        for (int tries = 0; tries < 40 && e.Phase == Phase.Fighting; tries++)
        {
            e.F[1].Daze = 99.9f; e.F[0].Stamina = 100; e.Distance = 0.45f; e.Act(0, Intent.Cross);
            for (int i = 0; i < 21; i++) yield return null;
        }
        e.F[1].GetUpAt = 5f; float eight = -1, box = -1;
        for (int i = 0; i < 20000 && box < 0; i++)
        {
            yield return null; Listen();
            if (eight < 0 && fight.Caption == "Eight!") eight = Time.time;
            if (eight >= 0 && fight.Caption == "Box!") box = Time.time;
        }
        Assert.Greater(box - eight, 0.5f, "\"Box!\" talked over the count:\n" + string.Join("\n", said));

        // a tap skips: gym sparring has no announcer at all
        fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 2, Seed = 4 }, 0.5f, billing: new Billing { Sparring = true });
        Assert.IsFalse(fight.Introducing); Assert.AreEqual("Box!", fight.Caption);
        fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 2, Seed = 4 }, 0.5f);
        Assert.IsTrue(fight.Introducing); fight.SkipIntro(); Assert.IsFalse(fight.Introducing); Assert.AreEqual("Box!", fight.Caption);
        fight.End();
        foreach (var made in SceneManager.GetActiveScene().GetRootGameObjects())
            if (!before.Contains(made)) UnityEngine.Object.DestroyImmediate(made);   // or its people stand about in the next test
        Time.captureDeltaTime = 0;
    }

    static void InOrder(List<string> said, params string[] lines)
    {
        int at = -1;
        foreach (var line in lines)
        {
            int next = said.IndexOf(line, at + 1);
            Assert.Greater(next, at, $"missing or out of order: {line}\nheard:\n{string.Join("\n", said)}");
            at = next;
        }
    }

    static Texture2D Shot()
    {
        const int W = 640, H = 296;
        var lens = Camera.main; var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        lens.aspect = (float)W / H; lens.targetTexture = rt; lens.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        RenderTexture.active = null; lens.targetTexture = null; lens.ResetAspect(); UnityEngine.Object.Destroy(rt);
        return tex;
    }

    static void Sheet(List<Texture2D> shots, string path)
    {
        int w = shots[0].width, h = shots[0].height, rows = (shots.Count + 1) / 2;
        var sheet = new Texture2D(w * 2, h * rows, TextureFormat.RGB24, false);
        for (int i = 0; i < shots.Count; i++) sheet.SetPixels(i % 2 * w, (rows - 1 - i / 2) * h, w, h, shots[i].GetPixels());
        File.WriteAllBytes(path, sheet.EncodeToPNG());
    }
}
