using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;

public class RecoveryTests
{
    [TestCase(false, Intent.HookLeft)]
    [TestCase(true, Intent.HookRight)]
    [TestCase(false, Intent.Cross)]
    public void RecoverFacingTheMovingOpponent(bool female, Intent punch)
    {
        var v = new FighterView("Recovering",Look.For("Fighter",female),true);
        var other = new FighterView("Partner",Look.For("Partner",female),false);
        try
        {
            var a = new Fighter { Stats = FighterStats.Uniform(62) };
            var b = new Fighter { Stats = FighterStats.Uniform(62) };
            var e = new FightEngine(a,b,new FightConfig());
            void Step() => v.Tick(e,0,other,Vector3.zero,other.Root.position.normalized,1f/60);
            other.Root.position = Vector3.forward;
            v.Reset(); Step();
            a.Down = true; a.GetUpAt = 5;
            v.HitReact(Vector3.back,12,true,punch); v.OnKnockdown();
            for (int j=0; j<90; j++) Step();
            for (int i=0;i<2;i++)
            {
                var glove = v.Root.InverseTransformPoint(v.Fist(i));
                Assert.That(glove.y,Is.InRange(.075f,.155f));
                Assert.Greater(glove.z,-.70f,"glove folded back toward head");
            }
            other.Root.position = new Vector3(-2,0,-1);
            v.OnRise(2);
            for (int j=0;j<164;j++) Step();
            var toward = (other.Root.position-v.Root.position).normalized;
            Assert.Greater(Vector3.Dot(v.Root.forward,toward),.99f);
            for(int i=0;i<2;i++)
            {
                var offset = v.Fist(i)-v.HeadPoint;
                Assert.Greater(Vector3.Dot(offset,toward),.11f);
                Assert.Less(Mathf.Abs(Vector3.Dot(offset,v.Root.right)),.15f);
            }
        }
        finally { v.Dispose(); other.Dispose(); }
    }
}
