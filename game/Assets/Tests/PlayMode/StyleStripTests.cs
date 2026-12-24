using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.TestTools;

/// How each style stands, bounces, moves and shows off, filmed from the side. One sheet per style:
/// the stance over a second, a walk and circle, then the three pieces of showboating. Runs only with PUGNORA_SHOTS.
public class StyleStripTests
{
    FightPresenter fight; FightEngine e; Camera cam; string dir;
    readonly List<Renderer> hidden = new();

    [TearDown]
    public void ResetScene()
    {
        foreach (var r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
        if (fight != null) { fight.End(); fight.Scripted = false; }
        if (cam != null) UnityEngine.Object.DestroyImmediate(cam.gameObject);
        Time.captureDeltaTime = 0;
    }

    /// Four frames side by side: a flyweight, a tall lean welter, a short thick one, a heavyweight.
    [UnityTest]
    public IEnumerator Frames()
    {
        dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) { Assert.Ignore("set PUGNORA_SHOTS to film the frames"); yield break; }
        Bootstrap.BuildArena(); yield return null;
        var frames = new[] { new Physique { HeightCm = 164, ReachCm = 165, WeightKg = 53 }, new Physique { HeightCm = 185, ReachCm = 196, WeightKg = 69 }, new Physique { HeightCm = 168, ReachCm = 166, WeightKg = 70 }, new Physique { HeightCm = 197, ReachCm = 205, WeightKg = 119 } };
        var rigs = new List<BoxerRig>();
        for (int i = 0; i < frames.Length; i++)
        {
            var rig = new BoxerRig(new Look { Skin = i, Trunks = i, Hair = 2 + i, Body = frames[i] }, "Frame" + i); rigs.Add(rig);
            rig.Holder.transform.SetPositionAndRotation(new Vector3((i - 1.5f) * 0.95f, -70f, 0), Quaternion.Euler(0, 180f, 0));
            FaceOff.Pose(rig, .4f, 0f);
            for (int s = 0; s < 2; s++) { float side = s == 0 ? -1 : 1; rig.Leg(s, rig.Holder.transform.TransformPoint(new Vector3(.17f * side, rig.AnkleHeight, -.1f * side)), new Vector3(.2f * side, 0, 1)); rig.Sole(s, 0, 180f + side * 12); }
        }
        cam = new GameObject("FrameCamera").AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.06f, 0.1f);
        cam.fieldOfView = 30; cam.transform.position = new Vector3(0, -69f, -4.6f); cam.transform.LookAt(new Vector3(0, -69f, 0));
        yield return null;
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var shot = new Texture2D(1600, 900, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); shot.Apply(); RenderTexture.active = null; cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, "frames.png"), shot.EncodeToPNG());
        UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(shot);
        foreach (var rig in rigs) rig.Dispose();
    }

    [UnityTest]
    public IEnumerator Styles()
    {
        dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) { Assert.Ignore("set PUGNORA_SHOTS to film the styles"); yield break; }
        Time.captureDeltaTime = 1f / 30f;
        fight = UnityEngine.Object.FindFirstObjectByType<FightPresenter>();
        cam = new GameObject("StyleCamera").AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
        cam.nearClipPlane = 0.05f; cam.fieldOfView = 35;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.name.StartsWith("Rope")) { hidden.Add(r); r.enabled = false; }

        string only = Environment.GetEnvironmentVariable("PUGNORA_STYLE");
        foreach (Style style in Enum.GetValues(typeof(Style)))
        {
            if (!string.IsNullOrEmpty(only) && only != style.ToString()) continue;
            const int W = 480, H = 400, Cols = 5, Rows = 5;
            var sheet = new Texture2D(W * Cols, H * Rows, TextureFormat.RGB24, false);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
            var stats = FighterStats.Styled(74, style);
            fight.Begin(new Fighter { Name = "A", Stats = stats }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 4 }, 0.5f,
                new Look { Skin = 1, Trunks = (int)style, Hair = 3, Beard = 1 }, new Look { Skin = 3, Trunks = 6, Gloves = 2, Hair = 6 });
            fight.Cam = CamMode.ThirdPerson; fight.Scripted = true; e = fight.Engine;
            e.Distance = 1.05f;
            for (int i = 0; i < 45; i++) yield return null;   // the intro stance eases into the fighting one

            IEnumerator Row(int row, float every, Action<float> drive)
            {
                float t = 0, next = 0; int n = 0;
                while (n < Cols)
                {
                    drive?.Invoke(t);
                    bool capture = t + 1f / 30f >= next;
                    if (capture)
                    {
                        var me = GameObject.Find("Player").transform; var foe = GameObject.Find("Foe").transform;
                        var line = foe.position - me.position; line.y = 0; var across = Vector3.Cross(Vector3.up, line.normalized);
                        cam.transform.position = me.position + across * 3.5f + line.normalized * 0.3f + Vector3.up * 0.95f; cam.transform.LookAt(me.position + line.normalized * 0.12f + Vector3.up * 0.86f);
                        foreach (var r in GameObject.Find("Referee").GetComponentsInChildren<Renderer>()) r.enabled = false;
                        foreach (var r in foe.GetComponentsInChildren<Renderer>()) r.enabled = false;
                        cam.enabled = true; cam.targetTexture = rt;
                    }
                    yield return null; t += 1f / 30f;
                    if (!capture) continue;
                    next += every;
                    RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, W, H), 0, 0); shot.Apply(); RenderTexture.active = null; cam.targetTexture = null; cam.enabled = false;
                    foreach (var r in GameObject.Find("Referee").GetComponentsInChildren<Renderer>()) r.enabled = true;
                    foreach (var r in GameObject.Find("Foe").GetComponentsInChildren<Renderer>()) r.enabled = true;
                    sheet.SetPixels(n * W, sheet.height - (row + 1) * H, W, H, shot.GetPixels()); n++;
                }
            }

            var f = e.F[0];
            yield return Row(0, 0.09f, null);                                                            // standing: the bounce through one beat
            yield return Row(1, 0.2f, t => { f.Advance = t < 0.5f ? 1f : -1f; f.Strafe = 0; });         // in and out
            f.Advance = 0;
            for (int kind = 0; kind < 3; kind++)
            {
                for (int i = 0; i < 20; i++) yield return null;
                int k = kind; bool started = false;
                yield return Row(2 + kind, 0.26f, t => { if (!started) { started = true; f.TauntKind = k; f.TauntUntil = e.Time + 1.3f; } });
                for (int i = 0; i < 12; i++) yield return null;
            }
            File.WriteAllBytes(Path.Combine(dir, "style_" + style + ".png"), sheet.EncodeToPNG());
            UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(shot); UnityEngine.Object.Destroy(sheet);
        }
    }
}
