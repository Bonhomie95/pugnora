using System.Collections.Generic;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;

public class HighlightsTests
{
    /// Four moments for three places: the least goes, the finish never does; the replay shows the fall as it was seen, and
    /// everyone is back where they really are afterwards.
    [Test]
    public void TheFinishIsKeptAndPlaysBackAsItWasSeen()
    {
        var v = new FighterView("Falling", Look.For("Fighter", false), true);
        var other = new FighterView("Partner", Look.For("Partner", false), false);
        try
        {
            var a = new Fighter { Stats = FighterStats.Uniform(62) }; var b = new Fighter { Stats = FighterStats.Uniform(62) };
            var e = new FightEngine(a, b, new FightConfig());
            other.Root.position = Vector3.forward; v.Reset(); other.Reset();
            var reel = new Highlights(v.Root, other.Root);
            var seen = new List<(float t, Vector3 head)>(); float clock = 0;
            void Step(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    v.Tick(e, 0, other, Vector3.zero, Vector3.forward, 1f / 60); other.Tick(e, 1, v, Vector3.forward, Vector3.back, 1f / 60);
                    clock += 1f / 60; reel.Record(1f / 60); seen.Add((clock, v.HeadPoint));
                }
            }
            Step(150);
            reel.Mark(20, "FIRST", "ROUND 1", "Partner"); Step(260);
            reel.Mark(21, "SECOND", "ROUND 1", "Partner"); Step(260);
            reel.Mark(22, "THIRD", "ROUND 1", "Partner"); Step(260);
            a.Down = true; a.GetUpAt = 99;
            v.HitReact(Vector3.back, 12, true, Intent.Cross); v.OnKnockdown();
            reel.Mark(Highlights.Knockdown, "KNOCKDOWN", "ROUND 1", "Partner");
            reel.Crown("KNOCKOUT"); Assert.IsTrue(reel.Crowned);
            Assert.Greater(reel.Owed, 2f, "the fall is still to be filmed");
            Step(150);
            Assert.AreEqual(0f, reel.Owed);
            Assert.AreEqual(Highlights.Keep, reel.Kept.Count);
            Assert.AreEqual("KNOCKOUT", reel.Kept[reel.Kept.Count - 1].Title);
            Assert.IsFalse(reel.Kept.Exists(m => m.Title == "FIRST"), "the least of the four makes way");

            var real = v.HeadPoint;
            Assert.IsTrue(reel.PlayFinish()); Assert.AreEqual(1, reel.Showing);
            var now = reel.Now; float t = now.From;
            while (t < now.At + 0.4f) { Assert.IsTrue(reel.Step(1f / 120, null, null)); t = Mathf.Lerp(now.From, now.To, reel.Through); }
            Assert.Less(reel.Speed, 0.5f, "slowed for the punch");
            int k = seen.FindIndex(s => s.t >= t);
            var was = Vector3.Lerp(seen[k - 1].head, seen[k].head, Mathf.InverseLerp(seen[k - 1].t, seen[k].t, t));
            Assert.Greater(Vector3.Distance(was, real), 0.3f, "the head had further to fall");
            Assert.Less(Vector3.Distance(was, v.HeadPoint), 0.015f, "the replay shows what was seen");
            reel.Stop();
            Assert.Less(Vector3.Distance(real, v.HeadPoint), 1e-4f, "and everyone is back where they are");
            Assert.IsFalse(reel.Step(1f / 60, null, null));
        }
        finally { v.Dispose(); other.Dispose(); }
    }

    /// The lens takes the side of the pair the referee is not on. Hard against the ropes only his side has room to stand back,
    /// so it takes that one and the ring is shown without him, and he is back where he was when the reel stops.
    [Test]
    public void TheLensKeepsTheRefereeOutOfTheWay()
    {
        var made = new List<GameObject>();
        Transform Make(string name, Vector3 at) { var g = new GameObject(name); g.transform.position = at; made.Add(g); return g.transform; }
        var cam = new GameObject("Lens").AddComponent<Camera>(); made.Add(cam.gameObject);
        try
        {
            foreach (var (x, alone) in new[] { (0f, false), (2.9f, true) })
            {
                Transform a = Make("A", new Vector3(x, 0, -0.5f)), b = Make("B", new Vector3(x, 0, 0.5f)), referee = Make("Referee", new Vector3(x - 1.2f, 0, 0));
                var reel = new Highlights(a, b, referee);
                for (int i = 0; i < 150; i++) reel.Record(1f / 60);
                reel.Mark(10, "PUNCH", "ROUND 1", "A");
                for (int i = 0; i < 150; i++) reel.Record(1f / 60);
                reel.Play(); Assert.IsTrue(reel.Step(1f / 60, cam, null));
                if (alone)
                {
                    Assert.Less(cam.transform.position.x, x - 1f, "against the ropes the lens stands inside the ring");
                    Assert.Less(referee.position.y, -10f, "and the referee, who stood there, is not in the picture");
                }
                else
                {
                    Assert.Greater(cam.transform.position.x, x + 1f, "the lens is across the pair from the referee");
                    Assert.AreEqual(0f, referee.position.y, 1e-4f, "who stays in the picture, behind them");
                }
                reel.Stop();
                Assert.AreEqual(0f, referee.position.y, 1e-4f, "everyone is back where they are");
                reel.Release();
            }
        }
        finally { foreach (var g in made) if (g) Object.DestroyImmediate(g); }
    }

    /// One flat on the canvas and one standing nearer the lens, as a boxer walking to a neutral corner is: both heads are inside the picture
    /// between the black bars, in mid-ring and against the ropes.
    [Test]
    public void TheLensKeepsBothHeadsWhenOneIsDown()
    {
        var made = new List<GameObject>();
        Transform Make(string name, Vector3 at, Transform under = null) { var g = new GameObject(name); g.transform.position = at; g.transform.SetParent(under, true); made.Add(g); return g.transform; }
        var cam = new GameObject("Lens").AddComponent<Camera>(); made.Add(cam.gameObject); cam.aspect = 2.17f;
        try
        {
            foreach (float x in new[] { 0f, 2.9f })
            {
                float toward = x > 1f ? -1f : 1f;   // the lens takes the side with room
                Transform a = Make("A", new Vector3(x, 0, -0.7f)), b = Make("B", new Vector3(x, 0, 0.7f));
                Transform down = Make("Head", new Vector3(x - toward * 0.3f, 0.15f, -1.1f), a), up = Make("Head", new Vector3(x + toward * 1.2f, 1.68f, 0.7f), b);
                var reel = new Highlights(a, b);
                for (int i = 0; i < 150; i++) reel.Record(1f / 60);
                reel.Mark(Highlights.Knockdown, "KNOCKDOWN", "ROUND 1", "B");
                for (int i = 0; i < 150; i++) reel.Record(1f / 60);
                reel.Play(); for (int i = 0; i < 90; i++) Assert.IsTrue(reel.Step(1f / 60, cam, null));
                Assert.Greater((cam.transform.position.x - x) * toward, 1f, "the lens is on the side the test expects at x=" + x);
                foreach (var (head, room) in new[] { (up, 0.2f), (down, 0f) })
                {
                    var seen = cam.WorldToViewportPoint(head.position + Vector3.up * room);
                    Assert.Less(seen.y, 0.93f, head.parent.name + " keeps their head under the top bar at x=" + x);   // the bar ends 48 of 720 down
                    Assert.Greater(seen.y, 0.175f, head.parent.name + " is above the bottom bar at x=" + x);   // and the other starts at 598 of 722 on a phone with a home bar
                    Assert.IsTrue(seen.x > 0.03f && seen.x < 0.97f && seen.z > 0, head.parent.name + " is in the picture at x=" + x);
                }
                reel.Stop(); reel.Release();
            }
        }
        finally { foreach (var g in made) if (g) Object.DestroyImmediate(g); }
    }
}
