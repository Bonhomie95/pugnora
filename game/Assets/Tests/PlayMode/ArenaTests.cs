using System.Collections;
using System.Collections.Generic;
using System.IO;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// The pictures a player really gets, at a phone's shape, for judging the crowd, the ring and the boxers.
/// Only runs when PUGNORA_SHOTS points at a folder.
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
        void Shot(string name, Camera lens)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            lens.aspect = (float)W / H; lens.targetTexture = rt; lens.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; lens.targetTexture = null; lens.ResetAspect(); Object.Destroy(rt); Object.Destroy(tex);
        }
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

    string shot;
}
