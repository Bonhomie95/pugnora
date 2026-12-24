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

    /// The result is in. The referee comes to the winner's shoulder and holds their arm up: never between the lens and the winner
    /// wherever the drift has the lens, never through the ropes and never standing on the one who lost.
    [UnityTest]
    public IEnumerator TheRefereeStandsByTheWinner()
    {
        Time.captureDeltaTime = 1f / 30f;
        yield return null;
        var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        var fight = new GameObject("podium").AddComponent<FightPresenter>();
        var dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS"); var shots = new List<Texture2D>();
        Transform Made(string name) => SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.activeSelf && g.name == name && !before.Contains(g)).transform;
        Transform Joint(string who, string joint) => Made(who).GetComponentsInChildren<Transform>().First(t => t.name == joint);
        Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        try
        {
            foreach (var (counted, won, view) in new[] { (true, 0, CamMode.ThirdPerson), (true, 1, CamMode.FirstPerson), (false, 0, CamMode.ThirdPerson), (false, 1, CamMode.ThirdPerson) })
            {
                string how = (counted ? "counted out" : "on the cards") + (won == 0 ? ", you win" : ", you lose"), star = won == 0 ? "Player" : "Foe", beaten = won == 0 ? "Foe" : "Player";
                fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) },
                    counted ? new FightConfig { Rounds = 3, Seed = 4 } : new FightConfig { Rounds = 1, RoundSeconds = 2f, Seed = 4 }, 0.5f, new Look { Skin = 1 }, new Look { Skin = 3, Trunks = 1, Gloves = 1 });
                fight.Cam = view; fight.Scripted = true; fight.SkipIntro(); var e = fight.Engine;
                for (int tries = 0; counted && tries < 40 && e.Phase != Phase.Counting; tries++)
                {   // put down in mid-ring and not getting up: the other goes to a neutral corner, and that is where the cards find them
                    e.F[1 - won].Daze = 99.9f; e.F[won].Stamina = 100; e.Distance = 0.45f; e.Act(won, Intent.Cross, 1f, false);
                    yield return Frames(21);
                }
                if (counted) { Assert.AreEqual(Phase.Counting, e.Phase, "no knockdown"); e.F[1 - won].GetUpAt = 99f; }
                for (int i = 0; i < 2000 && e.Phase != Phase.Over; i++)
                {
                    if (!counted) { e.F[won].RoundDamage = 30; e.F[won].RoundLanded = 10; }   // every judge gives it to them, and the other is still on their feet
                    yield return null;
                }
                Assert.AreEqual(Phase.Over, e.Phase, how); Assert.AreEqual(won, e.Result.Winner, how);
                Camera.main.aspect = 2.17f;   // the phone's shape: how far left the winner is put depends on it
                bool reel = counted && won == 0;   // as the game does it after a stoppage: the punch that ended it once more, then the page
                if (reel)
                {
                    Assert.IsTrue(fight.Reel.PlayFinish(), how + ": nothing was kept of the finish"); yield return Frames(3);
                    fight.Reel.Skip(); yield return Frames(2);
                    Assert.IsTrue(fight.Podium, how + ": the replay did not end on the winner");
                }
                else fight.Podium = true;
                float walk = 0; for (int i = 0; i < 1500 && Flat(Made("Referee").position - Made(star).position).magnitude > 0.9f; i++) { walk += Time.deltaTime; yield return null; }   // in the fight's own time: a stoppage is followed by slow motion
                yield return new WaitForSecondsRealtime(3f);   // the lens comes round in real time, however fast the frames; he has long since walked over

                var from = fight.PodiumFrom; Assert.Greater(from.sqrMagnitude, 0.5f, how + ": the winner's camera never started");
                int blocked = 0; float nearest = 9, farthest = 0, onThem = 9, gap = 0, edge = 0;
                for (int i = 0; i < 60; i++)
                {
                    yield return null;
                    var w = Flat(Made(star).position); var r = Flat(Made("Referee").position);
                    foreach (float swing in new[] { -22f, -11f, 0f, 11f, 22f })
                    {   // blocked: nearer the lens than the winner and in the picture, which at a phone's shape runs from 18 degrees left of the winner to 48 right
                        var lens = FightPresenter.InsideRopes(w + Quaternion.Euler(0, swing, 0) * from * 4f) - w; float far = lens.magnitude; lens /= far;
                        float along = Vector3.Dot(r - w, lens), deep = Mathf.Max(0.05f, far - along);
                        float at = Mathf.Atan2(Vector3.Dot(r - w, Vector3.Cross(Vector3.up, -lens)), deep) * Mathf.Rad2Deg, wide = Mathf.Atan2(0.25f, deep) * Mathf.Rad2Deg;
                        if (along > 0.35f && along < far && at + wide > -18f && at - wide < 48f) blocked++;
                    }
                    float d = (r - w).magnitude; nearest = Mathf.Min(nearest, d); farthest = Mathf.Max(farthest, d);
                    edge = Mathf.Max(edge, Mathf.Abs(r.x), Mathf.Abs(r.z));
                    foreach (var part in new[] { "Hips", "Spine", "Head" }) onThem = Mathf.Min(onThem, Flat(Joint(beaten, part).position - r).magnitude);
                    float hold = 9;
                    foreach (var his in new[] { "GloveL", "GloveR" }) foreach (var theirs in new[] { "GloveL", "GloveR" })
                        hold = Mathf.Min(hold, (Joint("Referee", his).position - Joint(star, theirs).position).magnitude);
                    gap = Mathf.Max(gap, hold);
                }
                var cam = Camera.main; var seen = cam.WorldToViewportPoint(Joint(star, "Spine").position); var him = cam.WorldToViewportPoint(Joint("Referee", "Head").position);
                float yaw = Vector3.SignedAngle(from, Flat(cam.transform.position - Made(star).position), Vector3.up);
                Debug.Log($"PODIUM {how}: he took {walk:0.0} s to walk over; winner at {Made(star).position.x:0.0},{Made(star).position.z:0.0}, in the picture at {seen.x:0.00},{seen.y:0.00}; referee {nearest:0.00} to {farthest:0.00} m from them, at {him.x:0.00},{him.y:0.00}, "
                    + $"{edge:0.00} from the middle, {onThem:0.00} m from the loser, hand {gap:0.00} m from a glove; blocked {blocked} of 300; lens {yaw:0} degrees round");
                if (!string.IsNullOrEmpty(dir)) shots.Add(Shot());
                Assert.Less(walk, reel ? 0.01f : 4f, how + ": he took too long to reach the winner");
                Assert.IsTrue(seen.z > 0 && seen.x > 0.1f && seen.x < 0.5f && seen.y > 0.2f && seen.y < 0.9f, how + ": the lens is not on the winner");
                Assert.AreEqual(0, blocked, how + ": the referee stood between the lens and the winner");
                Assert.Greater(nearest, 0.4f, how + ": he is on top of the winner"); Assert.Less(farthest, 1f, how + ": he is not at the winner's side");
                Assert.IsTrue(him.z > 0 && him.x > 0.02f && him.x < 0.98f, how + ": he is out of the picture");
                Assert.Less(edge, 3.15f, how + ": he is through the ropes"); Assert.Greater(onThem, 0.3f, how + ": he is standing on the loser");
                Assert.Less(gap, 0.3f, how + ": he let go of the winner's arm");
            }
            if (shots.Count > 0) Sheet(shots, Path.Combine(dir, "podium.png"));
        }
        finally
        {
            fight.End(); if (Camera.main != null) Camera.main.ResetAspect();
            foreach (var made in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(made)) UnityEngine.Object.DestroyImmediate(made);
            Time.captureDeltaTime = 0;
        }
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
