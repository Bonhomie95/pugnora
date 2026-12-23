using UnityEngine;

namespace Pugnora.Game
{
    /// Builds the whole playable game at startup; no scene assets required.
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindFirstObjectByType<Hud>() != null) return;
            Application.targetFrameRate = 60; Screen.orientation = ScreenOrientation.LandscapeLeft;
            BuildArena();
            var go = new GameObject("Pugnora"); Sfx.Init(go);
            go.AddComponent<FightPresenter>(); go.AddComponent<Portraits>(); go.AddComponent<Hud>();
        }

        /// Copies a material kept in Resources so its shader survives the player build.
        public static Material M(Color c) { var m = new Material(Resources.Load<Material>("Base")); m.color = c; return m; }

        static void Box(string n, Vector3 pos, Vector3 scale, Color c, PrimitiveType t = PrimitiveType.Cube, float gloss = 0.08f)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; Object.Destroy(g.GetComponent<Collider>());
            g.transform.position = pos; g.transform.localScale = scale; var r = g.GetComponent<Renderer>(); r.sharedMaterial = M(c);
            r.sharedMaterial.SetFloat("_Glossiness", gloss);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // only the people in the ring throw shadows
        }

        /// What glossy things mirror: a dark hall with the ring lamps overhead, instead of the editor's bright sky.
        static Cubemap Hall()
        {
            const int N = 32; var cube = new Cubemap(N, TextureFormat.RGBA32, true) { name = "Hall", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[N * N];
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                        Vector3 d = face == CubemapFace.PositiveX ? new Vector3(1, -v, -u) : face == CubemapFace.NegativeX ? new Vector3(-1, -v, u)
                            : face == CubemapFace.PositiveY ? new Vector3(u, 1, v) : face == CubemapFace.NegativeY ? new Vector3(u, -1, -v)
                            : face == CubemapFace.PositiveZ ? new Vector3(u, -v, 1) : new Vector3(-u, -v, -1);
                        d.Normalize();
                        float level = d.y > 0 ? Mathf.Lerp(0.14f, 0.05f, d.y) : Mathf.Lerp(0.14f, 0.1f, -d.y);
                        var c = new Color(level, level, level * 1.2f);
                        if (d.y > 0.55f)
                        {   // the lamp rig: four bright banks round the top
                            var at = new Vector2(Mathf.Abs(d.x / d.y), Mathf.Abs(d.z / d.y));
                            float lamp = Mathf.Clamp01(1f - (at - new Vector2(0.55f, 0.55f)).magnitude * 3.2f);
                            c += new Color(1f, 0.97f, 0.9f) * lamp;
                        }
                        px[y * N + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true, true);
            return cube;
        }

        static Light Sun(string n, Color c, float intensity, float pitch, float yaw)
        {
            var l = new GameObject(n).AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = intensity;
            l.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            return l;
        }

        public static void BuildArena()
        {
            if (GameObject.Find("RingSpot") != null) return;   // a second arena would double every light
            var cam = Camera.main;
            if (cam == null) { var c = new GameObject("Main Camera"); cam = c.AddComponent<Camera>(); c.tag = "MainCamera"; c.AddComponent<AudioListener>(); }
            if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            Box("Floor", new Vector3(0, -0.75f, 0), new Vector3(60, 1, 60), new Color(0.06f, 0.055f, 0.07f), gloss: 0f);
            Box("Apron", new Vector3(0, -.17f, 0), new Vector3(8.4f, .2f, 8.4f), new Color(.058f,.067f,.105f));
            cam.gameObject.AddComponent<RingsideLens>();
            Crowd.Build();
            var spot = new GameObject("RingSpot").AddComponent<Light>(); spot.type = LightType.Spot; spot.range = 22; spot.spotAngle = 82; spot.intensity = 1.5f;
            spot.color = new Color(1f, 0.96f, 0.9f); spot.transform.position = new Vector3(0, 6.5f, 0); spot.transform.rotation = Quaternion.Euler(90, 0, 0);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;   // lamps above, a dark floor below: bodies get a light and a shaded side
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.43f, 0.5f); RenderSettings.ambientEquatorColor = new Color(0.3f, 0.27f, 0.3f); RenderSettings.ambientGroundColor = new Color(0.2f, 0.16f, 0.15f);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Hall(); RenderSettings.reflectionIntensity = 1f;
            // the key light grounds the boxers with soft shadows; phone quality tiers have them off, so set them here
            var key = Sun("Key", new Color(1f, 0.93f, 0.85f), 0.95f, 50, -28);   // steep, like the lights over a ring
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.81f; key.shadowBias = 0.03f; key.shadowNormalBias = 0.35f;
            QualitySettings.shadowDistance = 9f;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit; QualitySettings.shadowCascades = 1;
            var rim = Sun("Rim", new Color(.6f,.68f,1f), .8f, 26, 142);
            Venue.Build(key, rim, spot);
        }
    }
}
