using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pugnora.Game
{
    /// The people at ringside: MakeHuman spectators baked by tools/blender/crowd.py, sat on chairs on risers round the ring
    /// and drawn as a few combined meshes. They stir in their seats, get to their feet when somebody is hurt, and their cameras flash.
    public sealed class Crowd : MonoBehaviour
    {
        sealed class Figure { public Vector3[] At, Normal; public Color32[] Colour; public int[] Tris; }

        const int Sit = 0, Clap = 1, Cheer = 2, Poses = 3, Details = 2;
        const int Skin = 0, Shirt = 1, Trousers = 2, Hair = 3, Shoes = 4, Eyes = 5;
        const float Ground = -0.25f, First = 5.9f, Depth = 0.92f, Rise = 0.36f;
        const int Rows = 4, Sections = 8;

        static readonly Color[] Shirts =
        {
            new Color(0.82f, 0.82f, 0.8f), new Color(0.1f, 0.1f, 0.11f), new Color(0.12f, 0.17f, 0.34f), new Color(0.62f, 0.1f, 0.1f), new Color(0.42f, 0.43f, 0.46f),
            new Color(0.26f, 0.38f, 0.57f), new Color(0.16f, 0.34f, 0.22f), new Color(0.74f, 0.56f, 0.16f), new Color(0.4f, 0.1f, 0.15f), new Color(0.56f, 0.7f, 0.88f),
            new Color(0.85f, 0.78f, 0.64f), new Color(0.36f, 0.2f, 0.5f), new Color(0.86f, 0.45f, 0.12f),
        };
        static readonly Color[] Legs = { new Color(0.22f, 0.3f, 0.47f), new Color(0.09f, 0.09f, 0.1f), new Color(0.23f, 0.23f, 0.25f), new Color(0.5f, 0.43f, 0.3f), new Color(0.28f, 0.18f, 0.12f), new Color(0.45f, 0.45f, 0.48f) };
        static readonly Color[] Manes = { new Color(0.07f, 0.05f, 0.045f), new Color(0.17f, 0.1f, 0.06f), new Color(0.33f, 0.2f, 0.1f), new Color(0.42f, 0.18f, 0.08f), new Color(0.72f, 0.55f, 0.28f), new Color(0.55f, 0.55f, 0.57f) };
        static readonly Color[] Soles = { new Color(0.07f, 0.06f, 0.06f), new Color(0.75f, 0.74f, 0.72f), new Color(0.3f, 0.17f, 0.09f) };

        static Crowd it;
        Material lettering; Font typeface;
        static Figure[][,] people;   // [person][pose, detail]
        readonly GameObject[] calm = new GameObject[Sections], up = new GameObject[Sections];
        readonly float[] from = new float[Sections], to = new float[Sections];
        float level, peak, until;

        public static void Build()
        {
            it = new GameObject("Crowd").AddComponent<Crowd>();
            it.Make();
        }

        /// Something happened worth getting up for: 1 is a knockdown or the end, about 0.4 a big shot.
        public static void React(float strength) { if (Venue.Training) return; Sfx.Roar(strength); if (it != null) it.Stir(strength); }

        void Stir(float strength)
        {
            if (Time.time >= until) peak = 0;
            peak = Mathf.Max(peak, strength); until = Mathf.Max(until, Time.time + 1f + 2.5f * strength);
            if (strength < 0.7f) return;
            for (int i = 0; i < Sections; i++)
            {
                if (Time.time < to[i]) { to[i] = Mathf.Max(to[i], Time.time + 2f); continue; }   // already standing
                from[i] = Time.time + Random.value * 0.6f; to[i] = from[i] + 2.2f + Random.value * 2f * strength;
            }
        }

        void Update()
        {
            float aim = Time.time < until ? peak : 0f;
            level = Mathf.MoveTowards(level, aim, Time.deltaTime * (aim > level ? 4f : 0.7f));
            Shader.SetGlobalFloat("_CrowdExcite", level);
            for (int i = 0; i < Sections; i++)
            {
                bool standing = Time.time >= from[i] && Time.time < to[i];
                if (up[i].activeSelf == standing) continue;
                up[i].SetActive(standing); calm[i].SetActive(!standing);
            }
        }

        static void Load()
        {
            if (people != null) return;
            var r = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Crowd/people").bytes));
            if (new string(r.ReadChars(4)) != "PCR1") throw new InvalidDataException("crowd");
            people = new Figure[r.ReadByte()][,];
            for (int p = 0; p < people.Length; p++)
            {
                r.ReadByte();   // woman or man: the baked figure already shows it
                people[p] = new Figure[Poses, Details];
                for (int pose = 0; pose < Poses; pose++)
                    for (int detail = 0; detail < Details; detail++)
                    {
                        int n = r.ReadUInt16(); var f = people[p][pose, detail] = new Figure { At = new Vector3[n], Normal = new Vector3[n], Colour = new Color32[n] };
                        for (int i = 0; i < n; i++) f.At[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * 0.001f;
                        for (int i = 0; i < n; i++) f.Normal[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
                        for (int i = 0; i < n; i++) f.Colour[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                        f.Tris = new int[r.ReadUInt32()];
                        for (int i = 0; i < f.Tris.Length; i++) f.Tris[i] = r.ReadUInt16();
                    }
            }
        }

        /// One combined mesh in the making. uv = (the person's own beat, height above their floor) for the stirring.
        sealed class Pile
        {
            readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
            readonly List<Color32> colour = new List<Color32>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public void Add(Figure f, Vector3 pos, Quaternion turn, float size, Color[] wear, float shade, float beat)
            {
                int start = at.Count;
                for (int i = 0; i < f.At.Length; i++)
                {
                    var v = f.At[i] * size; at.Add(pos + turn * v); normal.Add(turn * f.Normal[i]); uv.Add(new Vector2(beat, v.y));
                    var c = f.Colour[i];
                    if (c.a == Skin || c.a == Eyes) colour.Add(new Color(c.r / 255f * shade, c.g / 255f * shade, c.b / 255f * shade, 1f));
                    else { var w = wear[c.a] * (c.r / 128f); w.a = 1f; colour.Add(w); }
                }
                foreach (var t in f.Tris) tris.Add(start + t);
            }

            public void Box(Vector3 centre, Vector3 size, Quaternion turn, Color c)
            {
                for (int face = 0; face < 6; face++)
                {
                    int axis = face / 2; float sign = face % 2 == 0 ? 1 : -1;
                    var n = Vector3.zero; n[axis] = sign;
                    var a = Vector3.zero; a[(axis + 1) % 3] = 1; var b = Vector3.Cross(n, a);
                    int start = at.Count;
                    foreach (var (s, t) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                    {
                        var p = Vector3.Scale(n + a * s + b * t, size * 0.5f);
                        at.Add(centre + turn * p); normal.Add(turn * n); colour.Add(c); uv.Add(Vector2.zero);
                    }
                    tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                }
            }

            public GameObject Finish(string name, Transform parent, Material m)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(at); mesh.SetNormals(normal); mesh.SetColors(colour); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
                mesh.UploadMeshData(true);
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                return go;
            }
        }

        void Make()
        {
            Load();
            var mat = new Material(Resources.Load<Shader>("Shaders/Crowd")) { hideFlags = HideFlags.HideAndDontSave };
            var sit = new Pile[Sections]; var stand = new Pile[Sections]; var hall = new Pile(); var lenses = new List<Vector3>();
            for (int i = 0; i < Sections; i++) { sit[i] = new Pile(); stand[i] = new Pile(); }
            var rnd = new System.Random(3);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int last = -1;
            for (int side = 0; side < 4; side++)
            {
                var round = Quaternion.Euler(0, side * 90f, 0);   // side 0 sits at -z, looking at the ring
                for (int row = 0; row < Rows; row++)
                {
                    float dist = First + row * Depth, floor = Ground + row * Rise, half = dist - 0.55f;
                    int across = Mathf.FloorToInt(half * 2f / 0.66f);
                    for (int s = 0; s <= across + 1; s++)
                    {
                        bool corner = s > across;
                        float along = corner ? dist - 0.1f : -half + half * 2f * s / across + R(-0.05f, 0.05f);
                        var seat = round * new Vector3(along, floor, -(corner ? dist - 0.1f : dist + R(-0.05f, 0.05f)));
                        var turn = round * Quaternion.Euler(0, corner ? -45f : R(-9f, 9f), 0);
                        var chair = row == 0 ? new Color(0.3f, 0.05f, 0.06f) : new Color(0.09f, 0.09f, 0.11f);
                        hall.Box(seat + turn * new Vector3(0, 0.43f, 0), new Vector3(0.46f, 0.05f, 0.42f), turn, chair);
                        hall.Box(seat + turn * new Vector3(0, 0.7f, -0.22f), new Vector3(0.46f, 0.46f, 0.045f), turn, chair);
                        foreach (var x in new[] { -0.2f, 0.2f }) hall.Box(seat + turn * new Vector3(x, 0.215f, -0.02f), new Vector3(0.035f, 0.43f, 0.36f), turn, new Color(0.12f, 0.12f, 0.13f));
                        if (rnd.Next(30) == 0) continue;   // the odd empty seat

                        int who = rnd.Next(people.Length); if (who == last) who = (who + 1) % people.Length; last = who;
                        bool old = who == 3;
                        var shirt = Shirts[rnd.Next(Shirts.Length)];
                        var wear = new[]
                        {
                            Color.white, Color.Lerp(shirt, Color.grey * shirt.grayscale * 2f, 0.3f) * 0.85f, Legs[rnd.Next(Legs.Length)],
                            old ? Manes[5] : who == 1 || who == 4 || who == 7 ? Manes[rnd.Next(2)] : Manes[rnd.Next(5)], Soles[rnd.Next(Soles.Length)],
                        };
                        float size = R(0.95f, 1.04f), shade = R(0.9f, 1.08f), beat = R(0f, 6.28f);
                        int detail = row < 2 ? 0 : 1, section = side * 2 + (along > 0 ? 1 : 0);
                        bool claps = rnd.Next(5) == 0;
                        sit[section].Add(people[who][claps ? Clap : Sit, detail], seat, turn, size, wear, shade, beat);
                        // on their feet they stand clear of the chair; a few stay sat and clap
                        if (rnd.Next(5) == 0) stand[section].Add(people[who][Clap, detail], seat, turn, size, wear, shade, beat);
                        else stand[section].Add(people[who][Cheer, detail], seat + turn * new Vector3(0, 0, 0.22f), turn, size, wear, shade, beat);
                        if (row > 0 && rnd.Next(5) == 0) lenses.Add(seat + turn * new Vector3(R(-0.15f, 0.15f), 1.05f, 0.25f));
                    }
                    if (row > 0)   // the riser under this row
                        hall.Box(round * new Vector3(0, (Ground + floor) / 2f - 0.01f, -dist), new Vector3(dist * 2f + 0.9f, floor - Ground, Depth), round, new Color(0.1f, 0.1f, 0.13f));
                }
                float back = First + Rows * Depth;
                hall.Box(round * new Vector3(0, Ground + 1.4f, -back), new Vector3(back * 2f + 0.9f, 2.8f, 0.2f), round, new Color(0.07f, 0.07f, 0.1f));
                // the press barrier between ring and seats, trimmed in gold
                hall.Box(round * new Vector3(0, Ground + 0.3f, -5.15f), new Vector3(10.3f, 0.6f, 0.08f), round, new Color(0.08f, 0.08f, 0.1f));
                hall.Box(round * new Vector3(0, Ground + 0.615f, -5.15f), new Vector3(10.3f, 0.035f, 0.1f), round, new Color(0.72f, 0.56f, 0.2f));
            }
            hall.Finish("Hall", transform, mat);
            for (int i = 0; i < Sections; i++)
            {
                calm[i] = sit[i].Finish("Seated" + i, transform, mat); up[i] = stand[i].Finish("Standing" + i, transform, mat); up[i].SetActive(false);
            }
            Flashes(lenses);
            Banners();
        }

        /// Camera flashes: one small card per camera, lit for an instant now and then by the shader alone.
        void Flashes(List<Vector3> at)
        {
            var v = new List<Vector3>(); var corner = new List<Vector2>(); var seed = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < at.Count; i++)
            {
                int start = v.Count;
                foreach (var c in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }) { v.Add(at[i]); corner.Add(c); seed.Add(new Vector2(i * 0.6180339f % 1f, 0)); }
                t.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            var mesh = new Mesh { name = "Flashes", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v); mesh.SetUVs(0, corner); mesh.SetUVs(1, seed); mesh.SetTriangles(t, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 30f);
            var go = new GameObject("Flashes"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/Flash")) { hideFlags = HideFlags.HideAndDontSave };
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        void Banners()
        {
            var font = Resources.Load<Font>("Fonts/Head");
            var paint = new Material(Resources.Load<Shader>("Shaders/Sign")) { mainTexture = font.material.mainTexture, hideFlags = HideFlags.HideAndDontSave };
            typeface = font; lettering = paint; Font.textureRebuilt += FontChanged;
            var gold = new Color(0.9f, 0.7f, 0.24f); var white = new Color(0.68f, 0.7f, 0.78f);
            for (int side = 0; side < 4; side++)
            {
                var round = Quaternion.Euler(0, side * 90f, 0);
                for (int k = -1; k <= 1; k++)   // text reads from the side it faces away from
                    Sign(font, paint, k == 0 ? "PUGNORA" : "FIGHT NIGHT", round * new Vector3(k * 3.3f, Ground + 0.3f, -5.1f), round * Quaternion.Euler(0, 180f, 0), 0.032f, k == 0 ? gold : white);
            }
            // the name on the canvas, faint, inside the ring of the logo
            Sign(font, paint, "PUGNORA", new Vector3(0, 0.006f, 0), Quaternion.Euler(90f, 0, 0), 0.038f, new Color(.91f,.8f,.59f,.65f));
        }

        void FontChanged(Font f)
        {
            if (f == typeface && lettering != null) lettering.mainTexture = f.material.mainTexture;
        }

        void OnDestroy() => Font.textureRebuilt -= FontChanged;

        void Sign(Font font, Material paint, string text, Vector3 at, Quaternion turn, float size, Color colour)
        {
            var t = new GameObject("Sign").AddComponent<TextMesh>(); t.transform.SetParent(transform, false);
            t.transform.SetPositionAndRotation(at, turn);
            var r = t.GetComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            t.font = font; t.fontSize = 96; t.characterSize = size; t.anchor = TextAnchor.MiddleCenter; t.color = colour; t.text = text;
        }
    }
}
