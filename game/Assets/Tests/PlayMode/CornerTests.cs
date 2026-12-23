using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// Between rounds: the stool, sitting down, and each of the three things the coach can do.
public class CornerTests
{
    [UnityTest]
    public IEnumerator TheCornerWorks()
    {
        Time.captureDeltaTime = 1f / 30f;
        yield return null;
        var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        var fight = new GameObject("cornered").AddComponent<FightPresenter>();
        var dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        var shots = new List<Texture2D>();
        fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) },
            new FightConfig { Rounds = 3, RoundSeconds = 2f, Seed = 4 }, 0.5f, new Look { Skin = 1 }, new Look { Skin = 3, Trunks = 1, Gloves = 1 }, false,
            new Billing { Sparring = true });
        fight.Scripted = true; var e = fight.Engine;
        GameObject Made(string name) => SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.activeSelf && g.name == name && !before.Contains(g));
        float Hips() => Made("Player").GetComponentsInChildren<Transform>().First(t => t.name == "Hips").position.y;
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        void Look(string what) { if (!string.IsNullOrEmpty(dir)) shots.Add(Shot()); }

        Assert.IsNull(Made("Coach0")); Assert.IsNull(Made("Coach1"));
        for (int i = 0; i < 2000 && e.Phase != Phase.Break; i++) yield return null;
        Assert.AreEqual(Phase.Break, e.Phase);
        Assert.IsNull(Made("Stool0"), "the stool is not in yet: they are still walking back");
        yield return Frames(70);   // past the cut, sat down, the first sip on its way up
        Assert.IsNotNull(Made("Coach0")); Assert.IsNotNull(Made("Coach1"));
        Assert.IsNotNull(Made("Stool0")); Assert.IsNotNull(Made("Bottle0"), "water is what you get if you do not ask");
        Assert.Less(Hips(), 0.7f, "they are standing"); Look("water");
        yield return Frames(45); Look("water, lowered");
        Assert.Greater(Made("Bottle0").transform.up.y, 0.9f, "between sips the bottle comes down, cap up");

        fight.Ask(1);
        Assert.AreEqual("YOU",fight.Speaker);
        Assert.AreEqual(Calls.Questions[1],fight.Caption);
        yield return Frames(40);
        Assert.AreEqual("COACH",fight.Speaker);
        Assert.AreEqual(Calls.Answer(e,1),fight.Caption);
        fight.Choose(Corner.Ice);
        yield return Frames(20);
        Assert.IsNotNull(Made("Ice0")); Assert.IsNull(Made("Bottle0")); Look("ice");
        Assert.IsNotNull(Made("Coach0")); Assert.IsNotNull(Made("Coach1"));
        for (int i = 0; i < 2000 && e.Phase == Phase.Break; i++) yield return null;
        yield return Frames(3);
        Assert.IsNull(Made("Stool0")); Assert.IsNull(Made("Ice0")); Assert.Greater(Hips(), 0.8f, "up for the next round");

        Assert.IsNull(Made("Coach0")); Assert.IsNull(Made("Coach1"));
        for (int i = 0; i < 2000 && e.Phase != Phase.Break; i++) yield return null;
        e.F[0].CutLeft.Add(true); e.F[0].CutLeft.Add(false);
        yield return Frames(40);
        fight.Choose(Corner.Cutman);
        yield return Frames(30);
        Assert.IsNotNull(Made("Swab0")); Look("cutman");

        e.SkipBreak(); Assert.LessOrEqual(e.BreakLeft, 3.2f);
        yield return Frames(66);   // 2.2s on: the stool is out, they are on their feet, the corner is still in shot
        Assert.AreEqual(Phase.Break, e.Phase); Assert.IsNull(Made("Stool0")); Assert.Greater(Hips(), 0.8f); Look("seconds out");

        e.F[0].Health = 20;
        fight.Retire();
        yield return Frames(18);
        Assert.IsTrue(e.Result.Towel);
        Assert.AreEqual(1,e.Result.Winner);
        Assert.IsNull(Made("Coach0"));
        var towel = Made("Corner towel");
        Assert.IsNotNull(towel);
        var mesh = towel.GetComponent<MeshFilter>().sharedMesh;
        Assert.Greater(mesh.bounds.center.y,.5f);
        Look("towel in flight");
        yield return Frames(26);
        Assert.Less(mesh.bounds.max.y,.08f);
        Assert.Greater(mesh.bounds.min.y,0);
        Look("towel landed");
        if (shots.Count > 0) Sheet(shots, Path.Combine(dir, "corner.png"));
        fight.End();
        foreach (var made in SceneManager.GetActiveScene().GetRootGameObjects())
            if (!before.Contains(made)) UnityEngine.Object.DestroyImmediate(made);
        Time.captureDeltaTime = 0;
    }

    static Texture2D Shot()
    {
        const int W = 960, H = 443;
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
