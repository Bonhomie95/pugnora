using NUnit.Framework;
using UnityEngine;
using Pugnora.Game;

public class TurntableTests
{
    const int Places = 7;

    [Test]
    public void HoweverItIsLetGoItComesToRestOnAPlace()
    {
        foreach (float from in new[] { 0f, 3f, -11f })
            foreach (float pulled in new[] { 0f, .1f, .17f, .49f, -.3f, 1.4f, -2.6f })
                foreach (float speed in new[] { 0f, .4f, -2f, 9f, -40f })
                {
                    float spin = from + pulled, pace = speed; int rest = Turntable.Land(spin, speed, from);
                    Assert.LessOrEqual(Mathf.Abs(rest - spin), 3.5f, "a flick carries three places at most");
                    for (int i = 0; i < 120; i++) Turntable.Step(ref spin, ref pace, rest, 1f / 60f);
                    Assert.AreEqual(rest, spin, .002f, "from " + from + " pulled " + pulled + " at " + speed);
                    Assert.AreEqual(0f, pace, .02f);
                }
    }

    [Test]
    public void AClearSlowPullMovesOnOnePlaceAndATwitchGoesBack()
    {
        Assert.AreEqual(1, Turntable.Land(.2f, 0f, 0f));
        Assert.AreEqual(-1, Turntable.Land(-.2f, 0f, 0f));
        Assert.AreEqual(0, Turntable.Land(.1f, 0f, 0f));
        Assert.AreEqual(0, Turntable.Land(.3f, -1f, 0f), "flicked back, it goes back");
        Assert.AreEqual(5, Turntable.Land(4.8f, 0f, 4f), "past halfway it is already the next place: no second one is added");
    }

    [Test]
    public void EveryPlaceComesRoundByTheShorterWay()
    {
        foreach (float spin in new[] { 0f, 2f, -9f, 1000f })
            for (int i = 0; i < Places; i++)
            {
                int rest = Turntable.Toward(spin, i, Places);
                Assert.AreEqual(i, Turntable.Front(rest, Places));
                Assert.LessOrEqual(Mathf.Abs(rest - spin), Places / 2);
            }
        Assert.AreEqual(Places - 1, Turntable.Front(-1f, Places), "turned backwards past the first place it is the last");
    }

    [Test]
    public void ASlowFrameDoesNotThrowTheTable()
    {
        float spin = -1.5f, pace = 30f;
        Turntable.Step(ref spin, ref pace, 2f, 1f);
        Assert.AreEqual(2f, spin, .01f);
    }

    [Test]
    public void TheFrontPlaceIsNearestAndInTheMiddle()
    {
        Turntable.Place(3f, 3, Places, out float across, out float near);
        Assert.AreEqual(0f, across, 1e-4f); Assert.AreEqual(1f, near, 1e-4f);
        Turntable.Place(3f, 4, Places, out across, out near);
        Assert.Greater(across, 0f, "the next place waits on the right");
    }
}
