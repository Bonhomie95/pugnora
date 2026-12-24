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
}
