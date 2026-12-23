using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pugnora.Career;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PresentationTests
{
    static void Shot(string name)
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) return;
        const int w = 1600, h = 900;
        var cam = Camera.main;
        var rt = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var previous = RenderTexture.active;
        var target = cam.targetTexture;
        cam.targetTexture = rt; cam.aspect = (float)w/h;
        cam.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(w,h,TextureFormat.RGB24,false);
        t.ReadPixels(new Rect(0,0,w,h),0,0); t.Apply();
        File.WriteAllBytes(Path.Combine(dir,name + ".png"), t.EncodeToPNG());
        cam.targetTexture = target; cam.ResetAspect(); RenderTexture.active = previous;
        Object.Destroy(rt); Object.Destroy(t);
    }

    [UnityTest]
    public IEnumerator PreviewReplacesItsRigAndReleasesTheCamera()
    {
        Bootstrap.BuildArena();
        var cam = Camera.main;
        int mask = cam.cullingMask;
        var preview = new FighterPreview(cam);
        try
        {
            preview.Tick(new Look { Hair=3, Skin=1 },.02f);
            var first = GameObject.Find("Fitting");
            Assert.IsNotNull(first);
            preview.Tick(new Look { Female=true, Hair=9, Skin=3 },.02f);
            var second = GameObject.Find("Fitting");
            Assert.IsNotNull(second);
            Assert.AreNotEqual(first,second);
            yield return null;
            Assert.IsTrue(first == null);
        }
        finally { preview.Dispose(); }
        yield return null;
        Assert.IsNull(GameObject.Find("Fitting room"));
        Assert.IsNull(GameObject.Find("Fitting"));
        Assert.AreEqual(mask,cam.cullingMask);
    }

    [Test]
    public void ReducedMotionSkipsEntrances()
    {
        bool was = InterfaceMotion.Reduced;
        try
        {
            InterfaceMotion.Reduced = false;
            Assert.AreEqual(0,InterfaceMotion.Ease(-.1f,.2f));
            Assert.That(InterfaceMotion.Ease(.1f,.2f), Is.InRange(.5f,.99f));
            Assert.AreEqual(1,InterfaceMotion.Ease(.2f,.2f));
            InterfaceMotion.Reduced = true;
            Assert.AreEqual(1,InterfaceMotion.Ease(-.1f,.2f));
        }
        finally { InterfaceMotion.Reduced = was; }
    }

    [UnityTest]
    public IEnumerator TitleMatchUsesLiveRigs()
    {
        Bootstrap.BuildArena();
        var cam = Camera.main;
        var menu = new FaceOff(new Look { Skin=3, Hair=3, Beard=1, Trunks=1, Face=2 },
            new Look { Skin=1, Hair=3, HairColor=2, Beard=3, Face=1 }, cam);
        try
        {
            cam.aspect = 16f/9;
            menu.Tick(.03f);
            yield return null;
            var head = GameObject.Find("Blue corner").GetComponentsInChildren<Transform>();
            var skull = System.Array.Find(head,t=>t.name=="Head");
            var first = skull.position;
            menu.Tick(.61f);
            yield return null;
            Assert.Greater((first-skull.position).magnitude,.001f);
            Assert.That(cam.WorldToViewportPoint(skull.position).x, Is.InRange(.045f,.29f));
            Shot("faceoff");
        }
        finally { menu.Dispose(); cam.ResetAspect(); }
        Assert.IsNull(GameObject.Find("Red corner"));
    }

    [UnityTest]
    public IEnumerator EveryRigCanBlinkDrinkAndBreathe()
    {
        foreach (string body in new[] {"MC","MA","MS","FC","FA","FS","REF"})
        {
            var rig = new BoxerRig(new Look { Female = body[0] == 'F', Face = 2 }, "Test model", body);
            var face = rig.Joint("HeadSkin").GetComponent<SkinnedMeshRenderer>();
            Assert.GreaterOrEqual(face.sharedMesh.GetBlendShapeIndex("Face2"),0, body);
            rig.Express(.01f,.55f,.15f,1,1,Vector3.forward);
            foreach (string move in new[] {"Blink","Breath","Sip","Strain"})
            {
                int slot = face.sharedMesh.GetBlendShapeIndex(move);
                Assert.GreaterOrEqual(slot,0,body + " " + move);
                Assert.Greater(face.GetBlendShapeWeight(slot),0,body + " " + move);
            }
            if (body == "REF")
            {
                rig.Fingers(1,2,1);
                var hand = rig.Joint("Arms").GetComponent<SkinnedMeshRenderer>();
                Assert.AreEqual(0,hand.GetBlendShapeWeight(hand.sharedMesh.GetBlendShapeIndex("CurlR1")));
                Assert.AreEqual(100,hand.GetBlendShapeWeight(hand.sharedMesh.GetBlendShapeIndex("CurlR2")));
            }
            rig.Dispose();
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator GymSessionsUseTheCareerFighter()
    {
        Bootstrap.BuildArena();
        var profile = CareerGame.New("Nova Vale", Gender.Female, WeightClass.Welterweight, Style.Boxer, 2, 6, 37).P;
        var gym = new TrainingRoom(new Look { Female = true, Skin = profile.Skin, Trunks = profile.Trunks, Hair = 9 },profile.Stats,Camera.main);
        Time.captureDeltaTime = 1f/30;
        try
        {
            Assert.IsTrue(Venue.Training);
            Assert.IsNull(GameObject.Find("Crowd"));
            for (int i=0; i<24; i++) { gym.Tick(1f/30,15); yield return null; }
            Shot("club");
            for (int skill=0; skill<8; skill++)
            {
                gym.Start(skill == 7 ? (Attr?)null : (Attr)skill);
                for (int frame=0; frame<360 && !gym.Complete; frame++)
                {
                    gym.Tick(1f/30,15);
                    if (gym.Ready)
                    {
                        int before = gym.Done;
                        gym.Perform(); gym.Perform();
                        Assert.AreEqual(before+1,gym.Done);
                    }
                    if (skill == 0 && frame == 14) Shot("training");
                    if (skill == 0 && frame == 27) Shot("training_return");
                    if (skill == 0) yield return null;
                }
                Assert.IsTrue(gym.Complete, gym.Name);
                Assert.AreEqual(gym.Total,gym.Done);
                int[] punches = { 6, 6, 7, 2, 2, 5, 7, 5 };
                Assert.AreEqual(punches[skill],gym.Contacts,gym.Name + " should make contact with the moving bag");
                gym.Finish();
            }
        }
        finally { gym.Dispose(); Time.captureDeltaTime = 0; }
        Assert.IsFalse(Venue.Training);
        Assert.IsNotNull(GameObject.Find("Crowd"));
        Assert.IsNull(GameObject.Find("Trainee"));
    }

    [UnityTest]
    public IEnumerator ARematchRestoresTheArena()
    {
        Bootstrap.BuildArena();
        var scene = SceneManager.GetActiveScene();
        var existing = new HashSet<GameObject>(scene.GetRootGameObjects());
        var game = new GameObject("Venue test").AddComponent<FightPresenter>();
        Time.captureDeltaTime = 1f/30;
        try
        {
            foreach (bool spar in new[] { true,false })
            {
                game.Begin(new Fighter { Name="Nova Vale", Stats=FighterStats.Uniform(64) }, new Fighter { Name="Ivy Lake", Stats=FighterStats.Uniform(61) },
                    new FightConfig { Seed=19 }, .6f, new Look { Female=true, Skin=3, Hair=9, Trunks=6 }, new Look { Female=true, Skin=0, Face=1, Hair=8, HairColor=2 }, billing:new Billing{ Sparring=spar });
                game.Scripted = true; game.SkipIntro(); game.Engine.Distance = .64f;
                for (int i=0;i<34;i++) yield return null;
                Assert.AreEqual(spar, Venue.Training);
                Assert.IsNotNull(GameObject.Find("Player"));
                Shot(spar ? "sparring" : "match");
                game.End();
                Assert.IsNull(GameObject.Find("Player"));
                Assert.IsNull(GameObject.Find("Referee"));
            }
        }
        finally
        {
            foreach (var go in scene.GetRootGameObjects())
                if (!existing.Contains(go)) Object.DestroyImmediate(go);
            Time.captureDeltaTime = 0;
        }
    }
}
