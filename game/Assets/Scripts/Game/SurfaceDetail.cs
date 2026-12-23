using UnityEngine;

namespace Pugnora.Game
{
    // A single seamless tile shared by all fighters. RG = surface slope, B = grain,
    // A = larger beads. Mip filtering keeps fine highlights stable as the lens pulls back.
    static class SurfaceDetail
    {
        static Texture2D tile;
        public static Texture2D Tile
        {
            get
            {
                if (tile != null) return tile;
                const int n = 256;
                var noise = new float[n * n];
                var wet = new float[n * n];
                var random = new System.Random(147);
                int At(int x, int y) => (x & (n - 1)) + (y & (n - 1)) * n;
                for (int i = 0; i < noise.Length; i++) noise[i] = (float)random.NextDouble();
                for (int i = 0; i < 150; i++)
                {
                    int cx = random.Next(n), cy = random.Next(n);
                    float radius = 1.25f + 3.2f * Mathf.Pow((float)random.NextDouble(), 3f);
                    for (int y = -5; y <= 5; y++)
                        for (int x = -5; x <= 5; x++)
                        {
                            int j = At(cx + x, cy + y);
                            wet[j] = Mathf.Max(wet[j], Mathf.Clamp01(1f - (x*x + y*y) / (radius * radius)));
                        }
                }
                var pixels = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int i = At(x, y);
                        pixels[i] = new Color(.5f + .5f * (noise[At(x-1,y)] - noise[At(x+1,y)]),
                            .5f + .5f * (noise[At(x,y-1)] - noise[At(x,y+1)]), noise[i], wet[i]);
                    }
                tile = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
                {
                    name = "Surface grain", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat,
                    hideFlags = HideFlags.HideAndDontSave
                };
                tile.SetPixels32(pixels);
                tile.Apply(true, true);
                return tile;
            }
        }
    }
}
