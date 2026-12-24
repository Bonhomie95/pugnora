using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pugnora.Game
{
    // Both venues use the regulation-sized playable area. Only the room and
    // lighting change, so ropes, corners and cameras keep their coordinates.
    public sealed class Venue : MonoBehaviour
    {
        static Venue current;
        GameObject hall, gym, stands;
        Light key, rim, spot;
        readonly Dictionary<Color, Material> surfaces = new();
        readonly List<Mesh> combined = new();
        readonly List<Material> special = new();
        readonly GameObject[] sides = new GameObject[4], posts = new GameObject[4];   // the ropes of each side, and the post where it meets the next
        public static bool Training { get; private set; }

        Material Paint(Color color)
        {
            if (!surfaces.TryGetValue(color, out var m))
            {
                m = Bootstrap.M(color);
                m.SetFloat("_Glossiness", .33f);
                surfaces.Add(color, m);
            }
            return m;
        }

        Material Fabric(string shader)
        {
            var m = new Material(Resources.Load<Shader>("Shaders/" + shader));
            m.SetTexture("_Detail", SurfaceDetail.Tile);
            special.Add(m);
            return m;
        }

        static GameObject Part(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion turn, Material m, PrimitiveType shape = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(centre, turn);
            t.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // Static trim of the same material is one draw, regardless of the number of straps or buckles.
        void Batch(GameObject root, string name)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = f.GetComponent<Renderer>().sharedMaterial;
                if (!groups.ContainsKey(m)) groups.Add(m, new List<CombineInstance>());
                groups[m].Add(new CombineInstance { mesh = f.sharedMesh, transform = root.transform.worldToLocalMatrix * f.transform.localToWorldMatrix });
                f.gameObject.SetActive(false); Destroy(f.gameObject);
            }
            foreach (var pair in groups)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var mesh = new Mesh { name = name };
                mesh.CombineMeshes(pair.Value.ToArray());
                mesh.UploadMeshData(true);
                combined.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = pair.Key; r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public static void Build(Light key, Light rim, Light spot)
        {
            var v = current = new GameObject("Venue").AddComponent<Venue>();
            v.key = key; v.rim = rim; v.spot = spot;
            v.stands = GameObject.Find("Crowd");
            v.Make();
            UseGym(false);
        }

        /// With the boxers on the ropes the fight lens backs out through them, and the side it has left would only be bars across the picture.
        /// That side steps aside; a post at its end goes too, but only while it stands between the lens and a boxer.
        /// Every other lens stays inside the ropes and sees the whole ring.
        public static void Open(Vector3 lens, Vector3 a, Vector3 b, bool fight)
        {
            if (current == null) return;
            var v = current; lens.y = a.y = b.y = 0;
            void Show(GameObject part, bool on) { if (part.activeSelf != on) part.SetActive(on); }
            bool Across(Vector3 post, Vector3 who, float width)
            {
                var sight = who - lens; float far = sight.magnitude; if (far < .01f) return false;
                sight /= far; float along = Vector3.Dot(post - lens, sight);
                return along > 0 && along < far && (post - lens - sight * along).magnitude < width;
            }
            // what is gone stays gone a little longer than it took to go: a lens resting on the line must not make it blink
            for (int side = 0; side < 4; side++)
                Show(v.sides[side], !(fight && Vector3.Dot(lens, Quaternion.Euler(0, 90 * side, 0) * Vector3.back) > (v.sides[side].activeSelf ? 3.3f : 3.1f)));
            for (int side = 0; side < 4; side++)
            {
                var post = Quaternion.Euler(0, 90 * side, 0) * new Vector3(-3.4f, 0, -3.4f); float width = v.posts[side].activeSelf ? .6f : .75f;
                bool outside = !v.sides[side].activeSelf || !v.sides[(side + 1) % 4].activeSelf;
                Show(v.posts[side], !(outside && (Across(post, a, width) || Across(post, b, width))));
            }
        }

        public static void UseGym(bool active)
        {
            if (current == null) return;
            Training = active;
            var v = current;
            v.gym.SetActive(active);
            v.stands.SetActive(!active);
            v.hall.SetActive(!active);
            Shader.SetGlobalFloat("_Gym", active ? 1 : 0);
            v.key.color = active ? new Color(1,.86f,.7f) : new Color(1,.916f,.824f);
            v.key.intensity = active ? .94f : 1.08f;
            v.key.transform.rotation = active ? Quaternion.Euler(34,-38,0) : Quaternion.Euler(52,-38,0);
            v.rim.color = active ? new Color(.83f,.91f,1) : new Color(.56f,.77f,1);
            v.rim.intensity = active ? .73f : .89f;
            v.spot.intensity = active ? .93f : 1.04f;
            Sfx.Gym(active);
        }

        void Make()
        {
            var wall = Fabric("Hall");
            hall = Part(transform, "Upper bowl", Vector3.up*2.5f, new Vector3(20,8,20), Quaternion.identity, wall);
            gym = Part(transform, "Club", Vector3.up*2.5f, new Vector3(14,8,14), Quaternion.identity, wall);
            Part(transform, "Canvas", Vector3.down*.05f, new Vector3(7.21f,.10f,7.21f), Quaternion.identity, Fabric("Canvas"));
            var ropes = new GameObject("Ringside");
            ropes.transform.SetParent(transform, false);
            var iron = Paint(new Color(.11f,.126f,.15f));
            var red = Paint(new Color(.61f,.045f,.066f));
            var blue = Paint(new Color(.035f,.166f,.46f));
            var ivory = Paint(new Color(.8f,.80f,.75f));
            var charcoal = Paint(new Color(.065f,.08f,.114f));
            var rope = new[] { blue, ivory, ivory, red };
            for (int side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0,90*side,0);
                sides[side] = new GameObject("Side"); posts[side] = new GameObject("Post");
                sides[side].transform.SetParent(ropes.transform, false); posts[side].transform.SetParent(ropes.transform, false);
                var into = sides[side].transform;
                Vector3 At(float x, float y) => q * new Vector3(x,y,-3.4f);
                void Trim(Vector3 at, Vector3 size, Material m, Quaternion r, PrimitiveType t = PrimitiveType.Cube) =>
                    Part(into,"Trim",at,size,r,m,t);
                for (int k = 0; k < 4; k++)
                {
                    float y = .39f + .285f*k;
                    var horizontal = q * Quaternion.Euler(0,0,90);
                    Trim(At(0,y),new Vector3(.044f,3.35f,.044f),rope[k],horizontal,PrimitiveType.Cylinder);
                    foreach (float x in new[] { -3.03f,3.03f })
                    {
                        Trim(At(x,y),new Vector3(.066f,.17f,.066f),charcoal,horizontal,PrimitiveType.Cylinder);
                        Trim(At(x*.95f,y),new Vector3(.069f,.014f,.069f),ivory,horizontal,PrimitiveType.Cylinder);
                    }
                }
                foreach (float x in new[] {-1.14f,1.14f})
                    Trim(At(x,.816f),new Vector3(.042f,.906f,.052f),charcoal,q);
                into = posts[side].transform;
                var pad = side == 0 ? blue : side == 2 ? red : charcoal;
                Trim(At(-3.4f,.71f),new Vector3(.12f,.76f,.12f),iron,q,PrimitiveType.Cylinder);
                var corner = q * Quaternion.Euler(0,45,0);
                var centre = At(-3.4f,.825f) + corner * Vector3.forward * .238f;
                Trim(centre,new Vector3(.32f,1.06f,.14f),pad,corner);
                foreach (float x in new[] {-.156f,.156f})
                    Trim(centre + corner*Vector3.right*x,new Vector3(.131f,.53f,.132f),pad,corner,PrimitiveType.Cylinder);
                foreach (float h in new[] {-.455f,.455f})
                    Trim(centre+Vector3.up*h,new Vector3(.338f,.015f,.144f),ivory,corner);
                Batch(sides[side], "Rope assembly"); Batch(posts[side], "Rope assembly");
            }
            // The bag rail and far bags are outside the ropes in the smaller room.
            var rack = new GameObject("Bag rail");
            for (int side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0,side*90,0);
                void Fitting(float x, float y, Vector3 size, Material finish, PrimitiveType shape = PrimitiveType.Cylinder) =>
                    Part(rack.transform,"Gym fitting",q * new Vector3(x,y,5.72f),size,q,finish,shape);
                Fitting(0,3.12f,new Vector3(11.5f,.115f,.12f),iron,PrimitiveType.Cube);
                foreach (float x in new[] {-4.2f,-1.7f,1.7f,4.2f})
                {
                    Fitting(x,2.6f,new Vector3(.024f,.5f,.024f),iron);
                    Fitting(x,1.34f,new Vector3(.43f,.75f,.43f),x < 0 ? charcoal : red);
                    Fitting(x,1.85f,new Vector3(.435f,.069f,.435f),ivory);
                    Fitting(x,.65f,new Vector3(.435f,.058f,.435f),iron);
                }
            }
            Batch(rack,"Hanging bags");
            rack.transform.SetParent(gym.transform, true);
        }

        void OnDestroy()
        {
            foreach (var m in surfaces.Values) Destroy(m);
            foreach (var m in special) Destroy(m);
            foreach (var mesh in combined) Destroy(mesh);
            if (current == this) current = null;
        }
    }
}
