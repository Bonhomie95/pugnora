using NUnit.Framework;
using UnityEngine;
using Pugnora.Game;

/// The human bodies must keep the joint contract the clips and IK rely on, and skin to their own shape at rest.
public class ModelProbe
{
    static readonly string[] Joints = { "Root", "Hips", "Spine", "Head", "UpperArmL", "ForearmL", "GloveL", "UpperArmR", "ForearmR", "GloveR", "ThighL", "ShinL", "FootL", "ThighR", "ShinR", "FootR" };
    static readonly string[] Parents = { null, "Root", "Hips", "Spine", "Spine", "UpperArmL", "ForearmL", "Spine", "UpperArmR", "ForearmR", "Hips", "ThighL", "ShinL", "Hips", "ThighR", "ShinR" };

    [Test] public void HumanBodiesKeepTheJointContract()
    {
        foreach (var look in new[] { new Look { Skin = 2 } })
        {
            var r = new BoxerRig(look, "probe");
            r.ResetPose();
            for (int i = 0; i < Joints.Length; i++)
            {
                var j = r.Joint(Joints[i]);
                Assert.IsNotNull(j, Joints[i]);
                if (i > 0) { Assert.AreEqual(Parents[i], j.parent.name, Joints[i]); Assert.Less(Quaternion.Angle(Quaternion.identity, j.localRotation), 0.1f, Joints[i]); }
                Assert.AreEqual(1f, j.lossyScale.x, 0.1f, Joints[i]);
            }
            Assert.Less(Quaternion.Angle(Quaternion.Euler(-90, 0, 0), r.Joint("Root").localRotation), 0.1f);
            foreach (var smr in r.Go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh(); smr.BakeMesh(baked, true);
                var src = smr.sharedMesh.vertices; var now = baked.vertices; float worst = 0;
                for (int i = 0; i < src.Length; i++) worst = Mathf.Max(worst, (smr.transform.TransformPoint(now[i]) - src[i]).magnitude);
                Assert.Less(worst, 0.002f, smr.name + " moved at rest");
            }
            var b = new Bounds(r.Joint("Hips").position, Vector3.zero);
            foreach (var rd in r.Go.GetComponentsInChildren<Renderer>()) b.Encapsulate(rd.bounds);
            Debug.Log($"PROBE bounds={b.size.ToString("F2")} hips={r.HipHeight:F3} ankle={r.AnkleHeight:F3} headUp={r.HeadUp:F3} chestUp={r.ChestUp:F3} gloveL={r.GloveCentre[0].ToString("F3")}");
            r.Dispose();
        }
    }
}
