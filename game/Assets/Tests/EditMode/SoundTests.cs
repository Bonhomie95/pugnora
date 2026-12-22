using System.Linq;
using NUnit.Framework;
using Pugnora.Game;
using UnityEngine;

public class SoundTests
{
    [Test]
    public void EverySoundCanBeHeardAndNoneClips()
    {
        foreach (var name in Sfx.Names)
        {
            var d = Sfx.Synth(name);
            Assert.That(d.Max(v => Mathf.Abs(v)), Is.InRange(0.25f, 0.95f), name);
            Assert.IsFalse(d.Any(float.IsNaN), name);
        }
    }

    [Test]
    public void TheCrowdLoopsWithoutAClick()
    {
        var d = Sfx.Synth("crowd");
        Assert.Less(Mathf.Abs(d[0] - d[d.Length - 1]), 0.05f);
    }

    [Test]
    public void OnlyASlowSpellStepsTheGraphicsDown()
    {
        var watch = new FrameWatch();
        for (int i = 0; i < 1200; i++) Assert.IsFalse(watch.Slow(1f / 60f));
        Assert.IsFalse(watch.Slow(2f), "back from a pause is not a slow phone");
        bool slow = false;
        for (int i = 0; i < 300 && !slow; i++) slow = watch.Slow(1f / 30f);
        Assert.IsTrue(slow);

        var stall = new FrameWatch();
        for (int i = 0; i < 240; i++) stall.Slow(1f / 60f);
        for (int i = 0; i < 75; i++) Assert.IsFalse(stall.Slow(1f / 20f), "a passing stall");
        for (int i = 0; i < 900; i++) Assert.IsFalse(stall.Slow(1f / 60f));
    }
}
