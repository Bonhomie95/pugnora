using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Pugnora.Game
{
    /// Skinned boxers made by tools/blender/human_boxer.py from MakeHuman bodies (CC0).
    /// They use the same 16 joints (and the same joint axes) as the old models, so the clips and the IK drive them unchanged.
    public static class Humans
    {
        internal sealed class Part { public string Name, Material; public int Joint; public Mesh Mesh; }
        public sealed class Body
        {
            internal string[] Joints; internal int[] Parents; internal Vector3[] At; internal Part[] Parts;
            public Vector3 Mouth, Eye; public float HeadUp, ChestUp; public string Skin; public Color Tone;
            public float Stature;   // metres from the floor to the crown as built
        }

        static readonly Dictionary<string, Body> bodies = new Dictionary<string, Body>();
        static readonly Dictionary<string, Material> names = new Dictionary<string, Material>();
        static readonly Quaternion ZUp = Quaternion.Euler(-90f, 0f, 0f);   // joints are Z-up like the animation data

        public static Body Load(string tag)
        {
            if (bodies.TryGetValue(tag, out var b)) return b;
            var ta = Resources.Load<TextAsset>("Humans/" + tag);
            if (ta == null) return null;
            using var r = new BinaryReader(new MemoryStream(ta.bytes));
            if (new string(r.ReadChars(4)) != "PHM2") throw new InvalidDataException(tag);
            b = new Body();
            int n = r.ReadByte();
            b.Joints = new string[n]; b.Parents = new int[n]; b.At = new Vector3[n];
            for (int i = 0; i < n; i++) { b.Joints[i] = r.ReadString(); b.Parents[i] = r.ReadSByte(); b.At[i] = V3(r); }
            b.HeadUp = r.ReadSingle(); b.ChestUp = r.ReadSingle(); b.Mouth = V3(r) + Vector3.forward * 0.016f;
            b.Skin = r.ReadString(); b.Tone = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var binds = new Matrix4x4[n];
            for (int i = 0; i < n; i++) binds[i] = Matrix4x4.TRS(b.At[i], ZUp, Vector3.one).inverse;
            var parts = new List<Part>(); int total = r.ReadUInt16();
            for (int p = 0; p < total; p++)
            {
                var part = new Part { Name = r.ReadString(), Material = r.ReadString(), Joint = r.ReadSByte() }; parts.Add(part);
                int count = r.ReadUInt16();
                var pos = new Vector3[count]; var nor = new Vector3[count]; var uv = new Vector2[count];
                for (int i = 0; i < count; i++) pos[i] = V3(r);
                for (int i = 0; i < count; i++) nor[i] = V3(r);
                for (int i = 0; i < count; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                var mesh = part.Mesh = new Mesh { name = part.Name, hideFlags = HideFlags.HideAndDontSave };
                mesh.vertices = pos; mesh.normals = nor; mesh.uv = uv;
                if (part.Material == "Hair" || part.Material == "Stubble")
                {   // how far inside its edge each point of a hairline or beard is
                    var edge = new Vector2[count];
                    for (int i = 0; i < count; i++) edge[i] = new Vector2(r.ReadSingle(), 0f);
                    mesh.uv2 = edge;
                }
                if (part.Joint < 0)
                {
                    var w = new BoneWeight[count];
                    for (int i = 0; i < count; i++)
                    {
                        var k = r.ReadBytes(8); float sum = Mathf.Max(1, k[4] + k[5] + k[6] + k[7]);
                        w[i] = new BoneWeight { boneIndex0 = k[0], boneIndex1 = k[1], boneIndex2 = k[2], boneIndex3 = k[3], weight0 = k[4] / sum, weight1 = k[5] / sum, weight2 = k[6] / sum, weight3 = k[7] / sum };
                    }
                    mesh.boneWeights = w; mesh.bindposes = binds;
                }
                var tris = new int[r.ReadUInt32()];
                for (int i = 0; i < tris.Length; i++) tris[i] = r.ReadUInt16();
                mesh.triangles = tris; mesh.RecalculateBounds();
                if (part.Material == "Skin")
                {
                    var colours = new Color32[count];
                    for (int i = 0; i < count; i++) colours[i] = new Color32(r.ReadByte(), 255, 255, 255);
                    mesh.colors32 = colours;
                    mesh.RecalculateTangents();
                }
                if (part.Name == "Eyes") b.Eye = new Vector3(mesh.bounds.extents.x * 0.69f, mesh.bounds.center.y, mesh.bounds.max.z);
                ReadExpressions(r, mesh, pos, tris);
                if (part.Name == "Body") parts.Add(SplitHead(part, System.Array.IndexOf(b.Joints, "Head")));
            }
            b.Parts = parts.ToArray();
            foreach (var part in b.Parts) if (part.Name == "HeadSkin") b.Stature = part.Mesh.bounds.max.y;
            return bodies[tag] = b;
        }

        // PHM2 stores sparse offsets in hundredths of a millimetre. Expand only once per
        // model. Move the normals too so the highlights travel with the cheeks and lids.
        static void ReadExpressions(BinaryReader r, Mesh mesh, Vector3[] pos, int[] tris)
        {
            int frames = r.ReadByte();
            if (frames == 0) return;
            var delta = new Vector3[pos.Length];
            var dn = new Vector3[pos.Length];
            var rest = new Vector3[pos.Length];
            void Normals(Vector3[] sum)
            {
                for (int j = 0; j < tris.Length; j += 3)
                {
                    int a = tris[j], b = tris[j + 1], c = tris[j + 2];
                    var p = pos[a] + delta[a];
                    var n = Vector3.Cross(pos[b] + delta[b] - p, pos[c] + delta[c] - p);
                    sum[a] += n; sum[b] += n; sum[c] += n;
                }
                for (int j = 0; j < sum.Length; j++) sum[j] = (sum[j] * 100000f).normalized;
            }
            Normals(rest);
            for (int i = 0; i < frames; i++)
            {
                string label = r.ReadString();
                int changes = r.ReadUInt16();
                System.Array.Clear(delta, 0, pos.Length);
                System.Array.Clear(dn, 0, pos.Length);
                for (int j = 0; j < changes; j++)
                    delta[r.ReadUInt16()] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * 0.00001f;
                Normals(dn);
                for (int j = 0; j < dn.Length; j++) dn[j] -= rest[j];
                mesh.AddBlendShapeFrame(label, 100f, delta, dn, null);
            }
        }

        /// The head's share of the skin becomes its own piece, so your own eyes can be spared it while your chest and shoulders stay.
        static Part SplitHead(Part body, int head)
        {
            var full = body.Mesh; var w = full.boneWeights; var tris = full.triangles; var mine = new List<int>(); var rest = new List<int>();
            bool Of(int v) => (w[v].boneIndex0 == head ? w[v].weight0 : 0) + (w[v].boneIndex1 == head ? w[v].weight1 : 0) + (w[v].boneIndex2 == head ? w[v].weight2 : 0) + (w[v].boneIndex3 == head ? w[v].weight3 : 0) >= 0.5f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                var into = Of(tris[i]) || Of(tris[i + 1]) || Of(tris[i + 2]) ? mine : rest;
                into.Add(tris[i]); into.Add(tris[i + 1]); into.Add(tris[i + 2]);
            }
            body.Mesh = Piece(full, rest, full.name);
            var part = new Part { Name = "HeadSkin", Material = body.Material, Joint = -1, Mesh = Piece(full, mine, "HeadSkin") };
            Object.DestroyImmediate(full);
            return part;
        }

        /// Just these triangles and the vertices they use, so no vertex is skinned twice.
        static Mesh Piece(Mesh from, List<int> tris, string name)
        {
            var p = from.vertices; var n = from.normals; var uv = from.uv; var w = from.boneWeights;
            var slot = new Dictionary<int, int>(); var used = new List<int>(); var to = new int[tris.Count];
            for (int i = 0; i < to.Length; i++)
                if (!slot.TryGetValue(tris[i], out to[i])) { to[i] = slot[tris[i]] = used.Count; used.Add(tris[i]); }
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            m.vertices = used.ConvertAll(i => p[i]).ToArray(); m.normals = used.ConvertAll(i => n[i]).ToArray(); m.uv = used.ConvertAll(i => uv[i]).ToArray();
            var tg = from.tangents; if (tg.Length > 0) m.tangents = used.ConvertAll(i => tg[i]).ToArray();
            var colours = from.colors32;
            m.colors32 = used.ConvertAll(i => colours[i]).ToArray();
            if (name == "HeadSkin")
            {
                var delta = new Vector3[p.Length]; var dn = new Vector3[p.Length];
                for (int i = 0; i < from.blendShapeCount; i++)
                {
                    from.GetBlendShapeFrameVertices(i, 0, delta, dn, null);
                    m.AddBlendShapeFrame(from.GetBlendShapeName(i), 100f, used.ConvertAll(j => delta[j]).ToArray(), used.ConvertAll(j => dn[j]).ToArray(), null);
                }
            }
            m.boneWeights = used.ConvertAll(i => w[i]).ToArray(); m.bindposes = from.bindposes; m.triangles = to; m.RecalculateBounds();
            return m;
        }

        /// The same body re-cut for a frame: thicker or leaner through the trunk and limbs. Height and arm length are scales on the rig.
        /// ponytail: returns the body as built until the girth warp lands (WP-B).
        public static Body Shaped(Body b, float girth) => b;

        /// Which body plays a given fighter: the race that matches the skin tone, so faces vary with it.
        public static string Tag(Look l) => (l.Female ? "F" : "M") + (l.Skin % Palette.Skins.Length <= 1 ? "C" : l.Skin % Palette.Skins.Length == 5 ? "S" : "A");

        static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        /// The joint hierarchy with its meshes. Each renderer starts with a plain material named after what it is made of.
        public static GameObject Spawn(Body b)
        {
            var go = new GameObject("Model");
            var t = new Transform[b.Joints.Length];
            for (int i = 0; i < t.Length; i++)
            {
                t[i] = new GameObject(b.Joints[i]).transform;
                t[i].SetParent(b.Parents[i] < 0 ? go.transform : t[b.Parents[i]], false);
                if (b.Parents[i] < 0) t[i].localRotation = ZUp;
                t[i].position = b.At[i];
            }
            foreach (var part in b.Parts)
            {
                var o = new GameObject(part.Name);
                Renderer rend;
                if (part.Joint < 0)
                {
                    o.transform.SetParent(go.transform, false);
                    var s = o.AddComponent<SkinnedMeshRenderer>();
                    s.sharedMesh = part.Mesh; s.bones = t; s.rootBone = t[1]; s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = true;
                    rend = s;
                }
                else
                {
                    o.transform.SetParent(t[part.Joint], false);
                    o.transform.rotation = Quaternion.identity;
                    o.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                    rend = o.AddComponent<MeshRenderer>();
                }
                if (!names.TryGetValue(part.Material, out var m) || m == null) names[part.Material] = m = new Material(Resources.Load<Material>("Base")) { name = part.Material, hideFlags = HideFlags.HideAndDontSave };
                rend.sharedMaterial = m;
            }
            return go;
        }
    }
}
