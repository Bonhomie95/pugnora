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
            public float HeadUp, ChestUp; public string Skin; public Color Tone;
        }

        static readonly Dictionary<string, Body> bodies = new Dictionary<string, Body>();
        static readonly Dictionary<string, Material> names = new Dictionary<string, Material>();
        static readonly Quaternion ZUp = Quaternion.Euler(-90f, 0f, 0f);   // joints are Z-up like the animation data

        public static Body Load(string tag)
        {
            if (bodies.TryGetValue(tag, out var b)) return b;
            var ta = Resources.Load<TextAsset>("Humans/" + tag);
            if (ta == null) return null;
            var r = new BinaryReader(new MemoryStream(ta.bytes));
            if (new string(r.ReadChars(4)) != "PHM1") throw new InvalidDataException(tag);
            b = new Body();
            int n = r.ReadByte();
            b.Joints = new string[n]; b.Parents = new int[n]; b.At = new Vector3[n];
            for (int i = 0; i < n; i++) { b.Joints[i] = r.ReadString(); b.Parents[i] = r.ReadSByte(); b.At[i] = V3(r); }
            b.HeadUp = r.ReadSingle(); b.ChestUp = r.ReadSingle();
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
                if (part.Material == "Skin") mesh.RecalculateTangents();   // for the muscle relief
                if (part.Name == "Body") parts.Add(SplitHead(part, System.Array.IndexOf(b.Joints, "Head")));
            }
            b.Parts = parts.ToArray();
            return bodies[tag] = b;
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
            m.boneWeights = used.ConvertAll(i => w[i]).ToArray(); m.bindposes = from.bindposes; m.triangles = to; m.RecalculateBounds();
            return m;
        }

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
