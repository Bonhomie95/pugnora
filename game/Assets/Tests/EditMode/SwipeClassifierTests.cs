using NUnit.Framework;
using Pugnora.Controls;

public class SwipeClassifierTests
{
    [Test] public void TinyMovementIsIgnored() => Assert.AreEqual(Intent.None, SwipeClassifier.Classify(0.01f, 0.01f).Intent);
    [Test] public void ShortUpIsJab() => Assert.AreEqual(Intent.Jab, SwipeClassifier.Classify(0f, 0.08f).Intent);
    [Test] public void LongUpIsCross() => Assert.AreEqual(Intent.Cross, SwipeClassifier.Classify(0f, 0.25f).Intent);
    [Test] public void SidewaysIsHook()
    {
        Assert.AreEqual(Intent.HookLeft, SwipeClassifier.Classify(-0.2f, 0.02f).Intent);
        Assert.AreEqual(Intent.HookRight, SwipeClassifier.Classify(0.2f, 0.02f).Intent);
    }
    [Test] public void DownIsUppercut() => Assert.AreEqual(Intent.Uppercut, SwipeClassifier.Classify(0f, -0.15f).Intent);
    [Test] public void PowerIsClamped() => Assert.AreEqual(1f, SwipeClassifier.Classify(0f, 0.9f).Power);
}
