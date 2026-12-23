using UnityEngine;

namespace Pugnora.Game
{
    [RequireComponent(typeof(Camera))]
    public sealed class RingsideLens : MonoBehaviour
    {
        public float Focus = 3.5f;
        Material lens;
        Camera eye;

        void OnEnable()
        {
            eye = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("Shaders/Lens");
            if (shader == null || !shader.isSupported || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth))
            { enabled = false; return; }
            lens = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnPreCull()
        {
            if (Quality.Tier == 2) eye.depthTextureMode &= ~DepthTextureMode.Depth;
            else eye.depthTextureMode |= DepthTextureMode.Depth;
        }

        // Filter only the distant part of the image. Premultiplying by depth coverage
        // stops a red glove bleeding into the stands. No processing of the touch UI.
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (Quality.Tier == 2 || lens == null) { Graphics.Blit(source, destination); return; }
            int w = Mathf.Max(1, source.width / 3), h = Mathf.Max(1, source.height / 3);
            var a = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var b = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            a.filterMode = b.filterMode = FilterMode.Bilinear;
            lens.SetFloat("_Focus", Focus);
            lens.SetFloat("_Strength", Quality.Tier == 0 ? .87f : .69f);
            Graphics.Blit(source, a, lens, 0);
            Graphics.Blit(a, b, lens, 1);
            lens.SetTexture("_Soft", b);
            Graphics.Blit(source, destination, lens, 2);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }

        void OnDisable()
        {
            if (lens != null) Destroy(lens);
            if (eye != null) eye.depthTextureMode &= ~DepthTextureMode.Depth;
        }
    }
}
