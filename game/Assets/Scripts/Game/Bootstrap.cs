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

        static void Box(string n, Vector3 pos, Vector3 scale, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; Object.Destroy(g.GetComponent<Collider>());
            g.transform.position = pos; g.transform.localScale = scale; var r = g.GetComponent<Renderer>(); r.sharedMaterial = M(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // only the people in the ring throw shadows
        }

        static Light Sun(string n, Color c, float intensity, float pitch, float yaw)
        {
            var l = new GameObject(n).AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = intensity;
            l.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            return l;
        }

        static void Crowd()
        {
            var root = new GameObject("Crowd"); var rnd = new System.Random(3);
            var shirts = new[] { new Color(0.15f, 0.15f, 0.2f), new Color(0.25f, 0.1f, 0.1f), new Color(0.1f, 0.18f, 0.25f), new Color(0.2f, 0.2f, 0.12f), new Color(0.3f, 0.3f, 0.32f), new Color(0.12f, 0.12f, 0.12f) };
            var skins = new[] { new Color(0.45f, 0.3f, 0.22f), new Color(0.7f, 0.5f, 0.4f), new Color(0.3f, 0.2f, 0.15f), new Color(0.85f, 0.65f, 0.5f) };
            var sm = new Material[shirts.Length]; for (int i = 0; i < sm.Length; i++) sm[i] = M(shirts[i] * 0.6f);   // the crowd sits back in the dark
            var km = new Material[skins.Length]; for (int i = 0; i < km.Length; i++) km[i] = M(skins[i] * 0.55f);
            for (int side = 0; side < 4; side++)
                for (int row = 0; row < 4; row++)
                    for (int i = -7; i <= 7; i++)
                    {
                        float along = i * 0.85f + (float)rnd.NextDouble() * 0.3f, r = 6.2f + row * 1.2f, y = 0.35f + row * 0.55f + (float)rnd.NextDouble() * 0.12f;
                        Vector3 p = side == 0 ? new Vector3(along, y, -r) : side == 1 ? new Vector3(along, y, r) : side == 2 ? new Vector3(-r, y, along) : new Vector3(r, y, along);
                        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(body.GetComponent<Collider>());
                        body.transform.SetParent(root.transform); body.transform.position = p; body.transform.localScale = new Vector3(0.55f, 0.42f, 0.36f);
                        body.GetComponent<Renderer>().sharedMaterial = sm[rnd.Next(sm.Length)]; body.transform.LookAt(new Vector3(0, y, 0));
                        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(head.GetComponent<Collider>());
                        head.transform.SetParent(root.transform); head.transform.position = p + Vector3.up * 0.55f; head.transform.localScale = new Vector3(0.24f, 0.29f, 0.24f);
                        head.GetComponent<Renderer>().sharedMaterial = km[rnd.Next(km.Length)];
                    }
            foreach (var r in root.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            StaticBatchingUtility.Combine(root);
        }

        public static void BuildArena()
        {
            if (GameObject.Find("RingSpot") != null) return;   // a second arena would double every light
            var cam = Camera.main;
            if (cam == null) { var c = new GameObject("Main Camera"); cam = c.AddComponent<Camera>(); c.tag = "MainCamera"; c.AddComponent<AudioListener>(); }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
            Box("Floor", new Vector3(0, -0.75f, 0), new Vector3(60, 1, 60), new Color(0.05f, 0.05f, 0.07f));
            Box("Canvas", new Vector3(0, -0.05f, 0), new Vector3(7.2f, 0.1f, 7.2f), new Color(0.17f, 0.25f, 0.4f));
            Box("Apron", new Vector3(0, -0.12f, 0), new Vector3(8.4f, 0.1f, 8.4f), new Color(0.6f, 0.1f, 0.1f));
            var dark = new Color(0.15f, 0.15f, 0.2f);
            foreach (var (x, z, pad) in new[] { (-3.4f, -3.4f, new Color(0.8f, 0.1f, 0.1f)), (3.4f, -3.4f, dark), (-3.4f, 3.4f, dark), (3.4f, 3.4f, new Color(0.1f, 0.25f, 0.8f)) })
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
            Crowd();
            QualitySettings.pixelLightCount = 4; QualitySettings.antiAliasing = 4; QualitySettings.skinWeights = SkinWeights.FourBones;   // phone tiers cap at two
            var spot = new GameObject("RingSpot").AddComponent<Light>(); spot.type = LightType.Spot; spot.range = 22; spot.spotAngle = 75; spot.intensity = 1.1f;
            spot.color = new Color(1f, 0.96f, 0.9f); spot.transform.position = new Vector3(0, 7, 0); spot.transform.rotation = Quaternion.Euler(90, 0, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.27f, 0.27f, 0.34f);
            // the key light grounds the boxers with soft shadows; phone quality tiers have them off, so set them here
            var key = Sun("Key", new Color(1f, 0.93f, 0.85f), 0.68f, 56, -25);   // steep, like the lights over a ring
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.62f; key.shadowBias = 0.02f; key.shadowNormalBias = 0.25f;
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.shadowDistance = 10f;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit; QualitySettings.shadowCascades = 1;
            Sun("Rim", new Color(0.55f, 0.65f, 1f), 0.45f, 25, 150);
        }
    }
}
