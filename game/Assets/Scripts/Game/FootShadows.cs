using UnityEngine;
using UnityEngine.Rendering;

namespace Pugnora.Game
{
    // Broad pool under the body, tighter under each boot. Follows the leg IK
    // even on devices that have stepped down to a tier without shadow maps.
    sealed class FootShadows
    {
        static Material contact;
        static Mesh plane;
        readonly Transform[] shapes = new Transform[3];
        readonly Transform[] joints;

        public FootShadows(BoxerRig rig)
        {
            if (contact == null) contact = new Material(Resources.Load<Shader>("Shaders/Contact")) { hideFlags = HideFlags.HideAndDontSave };
            if (plane == null)
            {
                plane = new Mesh { name = "Contact", hideFlags = HideFlags.HideAndDontSave };
                plane.vertices = new[] { new Vector3(-.5f,0,-.5f), new Vector3(-.5f,0,.5f), new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f) };
                plane.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                plane.triangles = new[] { 0,1,2,0,2,3 };
            }
            joints = new[] { rig.Joint("Hips"), rig.Joint("FootL"), rig.Joint("FootR") };
            for (int i = 0; i < shapes.Length; i++)
            {
                var go = new GameObject("Contact");
                shapes[i] = go.transform;
                go.transform.SetParent(rig.Holder.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = plane;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.sharedMaterial = contact;
            }
        }

        public void Pose()
        {
            for (int i = 0; i < shapes.Length; i++)
            {
                var p = joints[i].position;
                var rot = i == 0 ? shapes[i].parent.rotation : Quaternion.Euler(0, joints[i].eulerAngles.y, 0);
                float contactWeight = Mathf.Clamp01(1.4f - p.y * 5.5f);
                if (i != 0) p += rot * Vector3.forward * .066f;
                shapes[i].SetPositionAndRotation(new Vector3(p.x,.004f,p.z), rot);
                shapes[i].localScale = i == 0 ? new Vector3(1.62f,.88f - .43f * p.y,1.95f) : new Vector3(.41f,contactWeight,.76f);
            }
        }
    }
}
