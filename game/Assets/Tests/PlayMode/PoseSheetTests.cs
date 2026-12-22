using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Pugnora.Game;
using Pugnora.Sim;
using Pugnora.Controls;

/// Photographs a boxer in every pose that stretches the skin. Only runs when PUGNORA_SHOTS points at a folder.
public class PoseSheetTests
{
    /// Portraits of every body, skin tone and many hair and beard styles, on one sheet.
    [UnityTest]
    public IEnumerator FaceSheet()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Bootstrap.BuildArena();
        if (Camera.main == null) new GameObject("cam").AddComponent<Camera>().tag = "MainCamera";
        new GameObject("portraits").AddComponent<Portraits>();
        var looks = new System.Collections.Generic.List<Look>();
        for (int i = 0; i < 24; i++)
        {
            bool female = i >= 12; var hair = female ? Look.WomenHair : Look.MenHair;
            looks.Add(new Look { Female = female, Skin = i % 6, Trunks = i % 8, Hair = hair[(i * 5 + i / 6) % hair.Length], HairColor = i % 3 == 0 ? (i / 3) % 8 : i % 2, Beard = female ? 0 : (i / 2 + 1) % 5, Face = i % 5, Eyes = i % 6 >= 2 ? 0 : i % 3 });   // as in the game: darker skins have brown eyes
        }
        var sheet = new Texture2D(Portraits.Width * 6, Portraits.Height * 4, TextureFormat.RGB24, false);
        foreach (var look in looks) Portraits.Get(look);
        for (int frame = 0; frame < 30; frame++) yield return null;
        for (int i = 0; i < looks.Count; i++)
        {
            var tex = Portraits.Get(looks[i]); Assert.IsNotNull(tex, "portrait " + i);
            var px = Pixels(tex);
            for (int k = 0; k < px.Length; k++) px[k] = Color.Lerp(new Color(0.1f, 0.13f, 0.22f), px[k], px[k].a);
            sheet.SetPixels(i % 6 * Portraits.Width, (3 - i / 6) * Portraits.Height, Portraits.Width, Portraits.Height, px);
        }
        File.WriteAllBytes(Path.Combine(dir, "faces.png"), sheet.EncodeToPNG());
    }

    /// The portraits live on the graphics card only, so copy them back through it.
    static Color[] Pixels(Texture2D tex)
    {
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(tex, rt);
        var old = RenderTexture.active; RenderTexture.active = rt;
        var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        var px = copy.GetPixels();
        Object.Destroy(copy);
        return px;
    }

    /// What a long, bad night does to each body: a fresh face beside a marked one, and the ribs.
    [UnityTest]
    public IEnumerator DamageSheet()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Time.captureDeltaTime = 1f / 30f;
        Bootstrap.BuildArena();
        if (Camera.main == null) new GameObject("cam").AddComponent<Camera>().tag = "MainCamera";
        var cam = Camera.main;
        void Shot(string name, Vector3 from, Vector3 at, float fov)
        {
            cam.transform.position = from; cam.transform.LookAt(at); cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(480, 480, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(480, 480, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 480, 480), 0, 0); t.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"damage_{name}.png"), t.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
        }
        foreach (var female in new[] { false, true })
            foreach (var (tag, skin) in new[] { ("C", 0), ("A", 2), ("S", 5) })
            {
                var e = new FightEngine(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 1, RoundSeconds = 0.5f });
                while (e.Phase != Phase.Break) e.Update(0.02f);   // arms down, face clear
                var a = new FighterView("a", new Look { Female = female, Skin = skin, Hair = female ? 7 : 3 }, true);
                var b = new FighterView("b", new Look { Female = female }, false);
                string body = (female ? "F" : "M") + tag;
                for (int hurt = 0; hurt < 2; hurt++)
                {
                    if (hurt == 1) { var f = e.F[0]; f.EyeL = 70; f.EyeR = 32; f.RibL = 60; f.RibR = 35; f.CutLeft.AddRange(new[] { true, false, true }); }
                    for (int i = 0; i < 20; i++) { a.Tick(e, 0, b, Vector3.zero, Vector3.back); yield return null; }
                    var look = a.HeadPoint - Vector3.up * 0.05f;
                    Shot(body + (hurt == 1 ? "_hurt" : "_fresh"), look + a.Root.forward * 0.8f + Vector3.up * 0.04f, look, 21f);
                }
                Shot(body + "_ribs", a.ChestPoint + a.Root.forward * 1.5f, a.ChestPoint - Vector3.up * 0.12f, 30f);
                a.Dispose(); b.Dispose();
            }
        Time.captureDeltaTime = 0;
    }

    [UnityTest]
    public IEnumerator PoseSheet()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Time.captureDeltaTime = 1f / 30f;
        Bootstrap.BuildArena();
        if (Camera.main == null) new GameObject("cam").AddComponent<Camera>().tag = "MainCamera";
        var e = new FightEngine(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 1 });
        bool women = System.Environment.GetEnvironmentVariable("PUGNORA_WOMEN") == "1";
        var a = new FighterView("a", new Look { Female = women, Skin = women ? 3 : 0, Trunks = 0, Hair = women ? 9 : 3, Beard = women ? 0 : 1 }, true);
        var b = new FighterView("b", new Look { Female = women, Skin = women ? 0 : 3, Trunks = 1, Gloves = 1, Hair = women ? 7 : 6 }, false);
        var pa = new Vector3(-0.55f, 0, 0); var pb = new Vector3(0.55f, 0, 0);
        var cam = Camera.main; int n = 0;

        IEnumerator Run(float secs) { for (float t = 0; t < secs; t += 1f / 30f) { a.Tick(e, 0, b, pa, Vector3.right); b.Tick(e, 1, a, pb, Vector3.left); yield return null; } }
        void Shot(string name, Vector3 from, Vector3 at, float fov = 34f)
        {
            cam.transform.position = from; cam.transform.LookAt(at); cam.fieldOfView = fov; cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(640, 640, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); t.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"pose{n++:00}_{name}.png"), t.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
        }
        var side = new Vector3(-0.2f, 1.45f, -2.6f); var mid = new Vector3(-0.2f, 1.05f, 0);
        var front = new Vector3(1.6f, 1.6f, -1.6f); var chest = new Vector3(-0.5f, 1.2f, 0);

        yield return Run(1.0f);
        Shot("stance_side", side, mid); Shot("stance_front", front, chest);
        Shot("feet", new Vector3(-0.2f, 0.5f, -1.0f), new Vector3(-0.55f, 0.15f, 0), 30f);
        Shot("face", a.HeadPoint + new Vector3(0.75f, 0.05f, -0.35f), a.HeadPoint - Vector3.up * 0.08f, 26f);
        foreach (var i in new[] { Intent.Jab, Intent.Cross, Intent.HookLeft, Intent.HookRight, Intent.Uppercut })
        {
            a.StartPunch(i, 0.25f, 0.5f, false, Vector2.zero, b, 1f);
            yield return Run(0.28f);
            Shot(i + "_side", side, mid); Shot(i + "_front", front, chest);
            yield return Run(0.8f);
        }
        a.Victory(); yield return Run(1.2f);
        Shot("win", front, chest, 40f);
        a.Reset(); yield return Run(0.5f);
        e.F[0].Down = true; e.F[0].GetUpAt = 4f; a.OnKnockdown(); yield return Run(0.35f); Shot("falling", side, mid);
        yield return Run(0.9f); Shot("floor", side + Vector3.up * 0.8f, new Vector3(-0.8f, 0.2f, 0));
        var foot = a.Root.GetComponentsInChildren<Transform>();
        var fl = System.Array.Find(foot, x => x.name == "FootL"); var fr = System.Array.Find(foot, x => x.name == "FootR");
        Shot("floor_feet", (fl.position + fr.position) / 2 + new Vector3(0.1f, 0.6f, -0.6f), (fl.position + fr.position) / 2, 40f);
        a.OnRise(1.8f); yield return Run(0.9f); Shot("getup", side, mid);
        e.F[0].Down = false;
        yield return Run(1.2f);
        a.SetFirstPerson(true); yield return Run(0.4f);
        Shot("first_person", a.HeadPoint + Vector3.right * 0.04f + Vector3.up * 0.03f, b.HeadPoint - Vector3.up * 0.18f, 68f);
        a.SetFirstPerson(false); a.Dispose(); b.Dispose();
        Time.captureDeltaTime = 0;
    }
}
