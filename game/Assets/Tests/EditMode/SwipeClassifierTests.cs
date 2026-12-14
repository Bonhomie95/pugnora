using NUnit.Framework;
using Pugnora.Controls;

public class SwipeClassifierTests
{
    [Test] public void TinyMovementIsATap() => Assert.AreEqual(Intent.None, SwipeClassifier.Classify(0.01f, 0.01f).Intent);
    [Test] public void UpIsUppercut() => Assert.AreEqual(Intent.Uppercut, SwipeClassifier.Classify(0.02f, 0.2f).Intent);
    [Test] public void DownIsDuck() => Assert.AreEqual(Intent.Duck, SwipeClassifier.Classify(0f, -0.15f).Intent);
    [Test] public void SidewaysIsTheHandThatTravelsThatWay()
    {
        Assert.AreEqual(Intent.HookLeft, SwipeClassifier.Classify(0.2f, 0.02f).Intent);
        Assert.AreEqual(Intent.HookRight, SwipeClassifier.Classify(-0.2f, 0.02f).Intent);
    }
    [Test] public void LongerSwipeIsHarder()
    {
        Assert.Greater(SwipeClassifier.Classify(0.25f, 0f).Power, SwipeClassifier.Classify(0.08f, 0f).Power);
        Assert.AreEqual(1f, SwipeClassifier.Classify(0.9f, 0f).Power);
    }
}
