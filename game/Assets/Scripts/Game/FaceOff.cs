using UnityEngine;

namespace Pugnora.Game
{
    // A live pre-fight pose for the title screen. The same pose, lit for the
    // camera and held still, makes the headshots on the fight card.
    public sealed class FaceOff
    {
        readonly BoxerRig left, right;
        readonly Camera camera;
        readonly RingsideLens lens;
        float age;

        public FaceOff(Look me, Look rival, Camera cam)
        {
            camera = cam;
            lens = cam.GetComponent<RingsideLens>();
            left = new BoxerRig(me, "Blue corner");
            right = new BoxerRig(rival, "Red corner");
        }

        public static Vector3 Pose(BoxerRig rig, float t, float turn)
        {
            float air = Mathf.Sin(t * 2.2f);
            float shift = Mathf.Sin(t * 1.1f);
            rig.ResetPose();
            rig.Turn("Hips", 1, 12, 0);
            rig.Turn("Spine", 5 + air * .9f, 20 + shift * 2, -.9f * shift);
            rig.Turn("Head", 5 + air * .45f, turn + shift * 2, -2);
            var head = rig.Joint("Head");
            var axis = head.rotation * Quaternion.Inverse(rig.ModelRest("Head"));
            var eyes = head.position + axis * new Vector3(0,rig.Eye.y,rig.Eye.z);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1 : 1;
                var fist = eyes + rig.Holder.transform.TransformDirection(
                    new Vector3(side * .136f, -.206f + .012f * Mathf.Sin(2*t+s) + side * .035f, s == 0 ? .19f : .087f));
                rig.Arm(s,fist,new Vector3(side * .58f,-1,-.48f));
            }
            return eyes;
        }

        public void Tick(float dt)
        {
            age += dt;
            float pan = InterfaceMotion.Reduced ? 0 : .038f * Mathf.Sin(age * .54f);
            float distance = 1.42f + pan + .34f * (1 - InterfaceMotion.Ease(age,1.26f));
            // Compose around the safe-area centre on phones with a notch.
            float span = distance * .61f * camera.aspect;
            float centre = span * (Ui.Safe.center.x / Mathf.Max(1,Screen.width) - .5f);
            float dx = span * .35f * Ui.Safe.width / Mathf.Max(1,Screen.width);
            left.Holder.transform.SetPositionAndRotation(new Vector3(centre-dx,0,0), Quaternion.Euler(0,129,0));
            right.Holder.transform.SetPositionAndRotation(new Vector3(centre+dx,0,0), Quaternion.Euler(0,-129,0));
            float t = InterfaceMotion.Reduced ? 0 : age;
            var a = Pose(left, t, -17);
            var b = Pose(right, t * .92f + 2, 17);
            left.Express(dt,.11f,.25f,0,0,b);
            right.Express(dt,.14f,.21f,0,0,a);
            camera.transform.SetPositionAndRotation(new Vector3(0,(a.y + b.y) * .5f - .19f,-distance),Quaternion.identity);   // the faces in the upper half: the table of ways to play stands below them
            camera.nearClipPlane = .05f;
            camera.fieldOfView = 34;
            if (lens != null) lens.Focus = distance + .1f;
        }

        public void Dispose()
        {
            left.Dispose(); right.Dispose();
        }
    }
}
