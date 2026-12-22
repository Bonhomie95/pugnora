using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Pugnora.Game;
using Pugnora.Sim;

public class CaptureTests
{
    static void Shot(string path)
    {
        var cam = Camera.main; var rt = new RenderTexture(1280, 720, 24); var old = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG()); cam.targetTexture = old; RenderTexture.active = null;
    }

    [UnityTest]
    public IEnumerator CaptureFight()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Bootstrap.BuildArena();
        var before = new System.Collections.Generic.HashSet<GameObject>(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects());
        var go = new GameObject("p"); Sfx.Init(go); var fp = go.AddComponent<FightPresenter>();
        fp.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(65, Style.Puncher) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(55, Style.Swarmer) },
                 new FightConfig { Rounds = 2, RoundSeconds = 40f, Seed = 11 }, 0.7f, Look.For("Capture One", false), Look.For("Capture Two", false));
        fp.SkipIntro();
        var ai0 = new FighterAI(fp.Engine, 0, 0.7f, 5);
        float next = 1.5f; int n = 0; float t0 = Time.realtimeSinceStartup;
        while (n < 6 && fp.Engine.Phase != Phase.Over)
        {
            ai0.Update(Time.deltaTime);
            if (Time.realtimeSinceStartup - t0 > next)
            {
                if (n == 3) fp.Cam = CamMode.FirstPerson;
                yield return null; Shot(Path.Combine(dir, "shot" + n + ".png")); n++; next += 1.7f;
            }
            yield return null;
        }
        foreach (var made in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (!before.Contains(made)) Object.DestroyImmediate(made);   // or its referee stands about in the next test
    }
}
