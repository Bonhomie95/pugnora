using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// The pictures a player really gets, at a phone's shape, for judging the crowd, the ring and the boxers:
/// taken only when PUGNORA_SHOTS points at a folder.
public class ArenaTests
{
    const int W = 1280, H = 590;

    [UnityTest]
    public IEnumerator ArenaViews()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Time.captureDeltaTime = 1f / 30f;
        yield return null;
        var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        var fight = new GameObject("arena").AddComponent<FightPresenter>();
        var mine = new GameObject("ArenaCamera").AddComponent<Camera>(); mine.enabled = false; mine.clearFlags = CameraClearFlags.SolidColor; mine.backgroundColor = new Color(0.03f, 0.03f, 0.06f); mine.nearClipPlane = 0.05f;
        FightEngine e = null;

        void Begin(CamMode view)
        {
            var me = new Look { Skin = 0, Trunks = 0, Hair = 3, Beard = 1 }; var them = new Look { Skin = 3, Trunks = 1, Gloves = 1, Hair = 6, Beard = 3 };
            fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 4 }, 0.5f, me, them);
            fight.Cam = view; fight.Scripted = true; e = fight.Engine;
        }
        IEnumerator Run(float secs) { for (float t = 0; t < secs; t += 1f / 30f) yield return null; }
        void Place(float ax, float az, float bx, float bz) { e.F[0].X = ax; e.F[0].Z = az; e.F[1].X = bx; e.F[1].Z = bz; }
        void Shot(string name, Camera lens) => Picture(Path.Combine(dir, name + ".png"), lens);
        void Look(Vector3 from, Vector3 at, float fov) { mine.fieldOfView = fov; mine.transform.position = from; mine.transform.LookAt(at); Shot(shot, mine); }

        Begin(CamMode.ThirdPerson); yield return Run(2.5f);
        Shot("arena_third", Camera.main);
        Place(1.7f, 1.7f, 2.4f, 2.4f); yield return Run(1.5f);
        Shot("arena_third_corner", Camera.main);
        Begin(CamMode.FirstPerson); Place(-0.3f, -0.3f, 0.3f, 0.3f); yield return Run(2.5f);
        Shot("arena_first", Camera.main);
        Place(-2.4f, -2.4f, -1.8f, -1.8f); yield return Run(1.5f);
        Shot("arena_first_corner", Camera.main);

        Begin(CamMode.ThirdPerson); yield return Run(1f);
        shot = "arena_wide"; Look(new Vector3(-2.6f, 3.0f, -5.6f), new Vector3(0.4f, 0.7f, 1.2f), 52f);
        shot = "arena_crowd"; Look(new Vector3(0.6f, 1.6f, -3.0f), new Vector3(-0.4f, 0.9f, -7f), 46f);
        Crowd.React(1f); yield return Run(1f);
        shot = "arena_cheer"; Look(new Vector3(0.6f, 1.7f, -2.6f), new Vector3(-0.6f, 1.1f, -7f), 52f);
        yield return Run(8f);   // and back to their seats
        var foe = GameObject.Find("Foe").transform; var head = foe.position + Vector3.up * 1.62f;
        var front = GameObject.Find("Player").transform.position - foe.position; front.y = 0; front.Normalize();
        var side = Vector3.Cross(Vector3.up, front);
        var player = GameObject.Find("Player"); player.SetActive(false); var referee = GameObject.Find("Referee"); referee.SetActive(false);
        shot = "arena_torso"; Look(head + front * 1.5f + side * 0.7f, head - Vector3.up * 0.42f, 38f);
        shot = "arena_face"; Look(head + front * 0.65f + side * 0.35f, head - Vector3.up * 0.06f, 30f);
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (!before.Contains(go)) Object.DestroyImmediate(go);   // this bout's people and camera: the next test starts its own
        Time.captureDeltaTime = 0;
    }

    /// On the ropes the fight lens backs out of the ring. The side it has left steps aside, and so does a corner post
    /// standing between the lens and a boxer; a post that is in nobody's way stays, and everything is back once the lens is inside again.
    [UnityTest]
    public IEnumerator TheNearRopesStepAside()
    {
        Time.captureDeltaTime = 0;   // the lens eases by the wall clock, so this bout runs on it too
        yield return null;
        var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
        var fight = new GameObject("ropes").AddComponent<FightPresenter>();
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        try
        {
            fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 4 }, 0.5f,
                new Look { Skin = 0, Trunks = 0, Hair = 3 }, new Look { Skin = 3, Trunks = 1, Gloves = 1, Hair = 6 });
            fight.Scripted = true; fight.SkipIntro(); var e = fight.Engine;
            var ringside = GameObject.Find("Ringside").transform;   // each side's ropes, then the post where that side meets the next
            bool Side(int side) => ringside.GetChild(side * 2).gameObject.activeSelf;
            bool Post(int side) => ringside.GetChild(side * 2 + 1).gameObject.activeSelf;
            Vector3 Lens() => Camera.main.transform.position;
            IEnumerator Stand(float ax, float az, float bx, float bz, System.Func<bool> there, string picture)
            {   // the boxers walk to where they are put and the lens follows by the wall clock: wait for it to arrive, then to settle
                e.F[0].X = ax; e.F[0].Z = az; e.F[1].X = bx; e.F[1].Z = bz;
                for (float until = Time.realtimeSinceStartup + 10f; !there() && Time.realtimeSinceStartup < until;) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                if (!string.IsNullOrEmpty(dir)) Picture(Path.Combine(dir, picture + ".png"), Camera.main);
            }

            // along the near ropes, the opponent to your right: the lens swings out behind you
            yield return Stand(1.8f, -2.6f, 2.4f, -2.6f, () => Lens().z < -3.6f, "ropes_side");
            Assert.IsTrue(Lens().z < -3.4f && Mathf.Abs(Lens().x) < 3.3f, "the lens is not out past the near side alone: nothing was tested");
            Assert.IsFalse(Side(0), "the near ropes are across the picture");
            Assert.IsTrue(Side(1) && Side(2) && Side(3), "more of the ropes went than the side the lens left");
            for (int side = 0; side < 4; side++) Assert.IsTrue(Post(side), "a post in nobody's way has gone, and its ropes end in the air");

            // backed into the corner: the lens is out past two sides, their post straight in front of you
            yield return Stand(2.9f, -2.9f, 2.9f, -1.9f, () => Lens().z < -3.6f && Lens().x > 3.6f, "ropes_corner");
            Assert.IsTrue(Lens().z < -3.4f && Lens().x > 3.4f, "the lens is not out behind the corner: nothing was tested");
            Assert.IsFalse(Side(0) || Side(3), "the ropes of the corner are across the picture");
            Assert.IsFalse(Post(3), "the corner post stands between the lens and the boxer in the corner");
            Assert.IsTrue(Side(1) && Side(2) && Post(0) && Post(1) && Post(2), "more of the ring went than was in the way");

            yield return Stand(-0.3f, 0, 0.3f, 0, () => Mathf.Abs(Lens().x) < 3f && Mathf.Abs(Lens().z) < 3f, "ropes_back");
            Assert.IsTrue(Mathf.Abs(Lens().x) < 3.1f && Mathf.Abs(Lens().z) < 3.1f, "the lens never came back inside: nothing was tested");
            for (int side = 0; side < 4; side++) Assert.IsTrue(Side(side) && Post(side), "back in mid-ring a part of the ring is still missing");
        }
        finally
        {
            Venue.Open(default, default, default, false);
            foreach (var made in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(made)) Object.DestroyImmediate(made);
            Time.captureDeltaTime = 0;
        }
    }

    static void Picture(string path, Camera lens)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        lens.aspect = (float)W / H; lens.targetTexture = rt; lens.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null; lens.targetTexture = null; lens.ResetAspect(); Object.Destroy(rt); Object.Destroy(tex);
    }

    string shot;
}
