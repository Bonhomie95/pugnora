using UnityEngine;

namespace Pugnora.Game
{
    /// Sweat, and blood once they are cut, thrown off a head by a hard punch: short bright streaks that fall as they fly.
    /// One mesh for all of them, on the fight's clock, so they hang in the air when a big shot freezes it.
    public sealed class Spray : MonoBehaviour
    {
        const int Max = 240;
        struct Drop { public Vector3 at, speed; public float left, life, size; public bool blood; }
        readonly Drop[] drops = new Drop[Max]; int next, alive;
        readonly Vector3[] corners = new Vector3[Max * 4]; readonly Color32[] colours = new Color32[Max * 4];
        Mesh mesh; MeshRenderer draw;

        public static Spray Make()
        {
            var go = new GameObject("Spray"); var s = go.AddComponent<Spray>();
            var uv = new Vector2[Max * 4]; var tris = new int[Max * 6];
            var square = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
            for (int i = 0; i < Max; i++)
            {
                for (int k = 0; k < 4; k++) uv[i * 4 + k] = square[k];
                int v = i * 4;
                new[] { v, v + 1, v + 2, v, v + 2, v + 3 }.CopyTo(tris, i * 6);
            }
            s.mesh = new Mesh { name = "Spray", hideFlags = HideFlags.HideAndDontSave };
            s.mesh.MarkDynamic(); s.mesh.vertices = s.corners; s.mesh.uv = uv; s.mesh.colors32 = s.colours; s.mesh.triangles = tris;
            s.mesh.bounds = new Bounds(Vector3.up, Vector3.one * 40f);
            go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            s.draw = go.AddComponent<MeshRenderer>();
            s.draw.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/Spray")) { hideFlags = HideFlags.HideAndDontSave };
            s.draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.draw.receiveShadows = false; s.draw.enabled = false;
            return s;
        }

        public int Flying => alive;

        public void Clear() { System.Array.Clear(drops, 0, Max); alive = 0; draw.enabled = false; }

        /// count droplets off this point, mostly along the way the punch was going.
        public void Burst(Vector3 at, Vector3 along, int count, bool blood)
        {
            for (int n = 0; n < count; n++)
            {
                bool red = blood && Random.value < 0.4f;
                drops[next] = new Drop
                {
                    at = at + Random.insideUnitSphere * 0.05f,
                    speed = along * Random.Range(0.3f, 2.4f) + Random.insideUnitSphere * 1.1f + Vector3.up * Random.Range(0.1f, 1.3f),
                    life = Random.Range(0.3f, 0.65f), size = Random.Range(0.003f, red ? 0.008f : 0.0065f), blood = red,
                };
                drops[next].left = drops[next].life;
                next = (next + 1) % Max;
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            float dt = Time.deltaTime; var eye = cam.transform.position;
            alive = 0;
            for (int i = 0; i < Max; i++)
            {
                var d = drops[i]; int v = i * 4;
                if (d.left <= 0f) { corners[v] = corners[v + 1] = corners[v + 2] = corners[v + 3] = Vector3.zero; continue; }
                d.left -= dt; d.speed += Physics.gravity * (0.6f * dt); d.speed *= 1f - 1.6f * dt; d.at += d.speed * dt;
                drops[i] = d; alive++;
                // a streak along its flight, turned to face the camera
                float size = d.size * Mathf.Clamp(Vector3.Distance(d.at, eye) / 2f, 0.7f, 1.8f);   // still seen from the third-person lens
                var run = d.speed * 0.011f; if (run.magnitude < size) run = Vector3.up * size;
                var side = Vector3.Cross(run, d.at - eye).normalized * (size * 0.65f);
                var end = run + run.normalized * (size * 0.5f);
                corners[v] = d.at - end - side; corners[v + 1] = d.at + end - side; corners[v + 2] = d.at + end + side; corners[v + 3] = d.at - end + side;
                var c = d.blood ? new Color32(85, 0, 0, 235) : new Color32(215, 225, 240, 165);
                c.a = (byte)(c.a * Mathf.Clamp01(d.left / d.life * 2f));
                colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c;
            }
            draw.enabled = alive > 0;
            if (alive > 0) { mesh.vertices = corners; mesh.colors32 = colours; }
        }
    }
}
