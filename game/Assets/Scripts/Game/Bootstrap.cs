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
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            Box("Floor", new Vector3(0, -0.75f, 0), new Vector3(60, 1, 60), new Color(0.06f, 0.055f, 0.07f), gloss: 0f);
            Box("Canvas", new Vector3(0, -0.05f, 0), new Vector3(7.2f, 0.1f, 7.2f), new Color(0.17f, 0.25f, 0.4f));
            Box("Apron", new Vector3(0, -0.12f, 0), new Vector3(8.4f, 0.1f, 8.4f), new Color(0.6f, 0.1f, 0.1f));
            var dark = new Color(0.15f, 0.15f, 0.2f);
            foreach (var (x, z, pad) in new[] { (-3.4f, -3.4f, new Color(0.1f, 0.25f, 0.8f)), (3.4f, -3.4f, dark), (-3.4f, 3.4f, dark), (3.4f, 3.4f, new Color(0.8f, 0.1f, 0.1f)) })
            {
                Box("Post", new Vector3(x, 0.7f, z), new Vector3(0.12f, 0.7f, 0.12f), dark, PrimitiveType.Cylinder);   // cylinders are 2 units tall
                Box("Pad", new Vector3(x * 0.985f, 0.85f, z * 0.985f), new Vector3(0.24f, 0.42f, 0.24f), pad, PrimitiveType.Capsule);
            }
            Box("Logo", new Vector3(0, 0.001f, 0), new Vector3(2.2f, 0.002f, 2.2f), new Color(0.75f, 0.55f, 0.15f), PrimitiveType.Cylinder);
            Box("LogoCore", new Vector3(0, 0.003f, 0), new Vector3(1.9f, 0.002f, 1.9f), new Color(0.19f, 0.27f, 0.42f), PrimitiveType.Cylinder);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.5f + i * 0.35f; var col = i == 1 ? Color.white : new Color(0.85f, 0.1f, 0.1f);
                Box("RopeN", new Vector3(0, y, -3.4f), new Vector3(6.8f, 0.04f, 0.04f), col);
                Box("RopeS", new Vector3(0, y, 3.4f), new Vector3(6.8f, 0.04f, 0.04f), col);
                Box("RopeE", new Vector3(3.4f, y, 0), new Vector3(0.04f, 0.04f, 6.8f), col);
                Box("RopeW", new Vector3(-3.4f, y, 0), new Vector3(0.04f, 0.04f, 6.8f), col);
            }
            Crowd.Build();
            QualitySettings.pixelLightCount = 4; QualitySettings.antiAliasing = 4; QualitySettings.skinWeights = SkinWeights.FourBones;   // phone tiers cap at two
            var spot = new GameObject("RingSpot").AddComponent<Light>(); spot.type = LightType.Spot; spot.range = 22; spot.spotAngle = 82; spot.intensity = 1.5f;
            spot.color = new Color(1f, 0.96f, 0.9f); spot.transform.position = new Vector3(0, 6.5f, 0); spot.transform.rotation = Quaternion.Euler(90, 0, 0);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;   // lamps above, a dark floor below: bodies get a light and a shaded side
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.43f, 0.5f); RenderSettings.ambientEquatorColor = new Color(0.3f, 0.27f, 0.3f); RenderSettings.ambientGroundColor = new Color(0.2f, 0.16f, 0.15f);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Hall(); RenderSettings.reflectionIntensity = 1f;
            // the key light grounds the boxers with soft shadows; phone quality tiers have them off, so set them here
            var key = Sun("Key", new Color(1f, 0.93f, 0.85f), 0.95f, 50, -28);   // steep, like the lights over a ring
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.7f; key.shadowBias = 0.03f; key.shadowNormalBias = 0.35f;
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.shadowDistance = 9f;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit; QualitySettings.shadowCascades = 1;
            Sun("Rim", new Color(0.6f, 0.68f, 1f), 0.8f, 22, 152);
        }
    }
}
