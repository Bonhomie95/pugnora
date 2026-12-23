using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    /// Head-and-shoulders shots of any Look, taken from the real in-fight model, one per frame, then cached.
    /// Kept uncompressed (600 KB each): phone compression turns dark hair into colour blocks.
    /// ponytail: past 80 faces the lot is dropped and the ones on screen are retaken; an LRU if that pop-in ever shows.
    public sealed class Portraits : MonoBehaviour
    {
        public const int Width = 360, Height = 420;
        const int Layer = 31;
        static readonly Dictionary<Look, Texture2D> cache = new Dictionary<Look, Texture2D>();
        static readonly List<Look> queue = new List<Look>();
        Camera cam;

        /// The portrait if it is ready, otherwise null (it is queued).
        public static Texture2D Get(Look look)
        {
            look = look.Bust;   // a face is the same face at any height: one shot, and the model as built
            if (cache.TryGetValue(look, out var t) && t != null) return t;
            if (!queue.Contains(look)) queue.Add(look);
            return null;
        }

        /// Drops every shot; the ones on screen are retaken.
        public static void Forget() { foreach (var old in cache.Values) Destroy(old); cache.Clear(); }

        void LateUpdate()
        {
            for (int n = 0; n < 2 && queue.Count > 0; n++)
            {
                var look = queue[0]; queue.RemoveAt(0);
                if (cache.Count >= 80) Forget();
                cache[look] = Shoot(look);
            }
        }

        Texture2D Shoot(Look look)
        {
            if (cam == null)
            {
                cam = new GameObject("PortraitCamera").AddComponent<Camera>(); cam.transform.SetParent(transform, false);
                cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.fieldOfView = 24f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 6f;
                if (Camera.main != null) Camera.main.cullingMask &= ~(1 << Layer);
                var fill = new GameObject("PortraitLight").AddComponent<Light>(); fill.transform.SetParent(transform, false);
                fill.type = LightType.Directional; fill.color = new Color(1f, 0.95f, 0.9f); fill.intensity = 0.2f; fill.cullingMask = 1 << Layer;
                fill.transform.rotation = Quaternion.Euler(20f, 30f, 0);
            }
            var rig = new BoxerRig(look, "PortraitModel");
            rig.ResetPose();
            foreach (var tr in rig.Holder.GetComponentsInChildren<Transform>()) tr.gameObject.layer = Layer;
            foreach (var r in rig.Holder.GetComponentsInChildren<Renderer>()) r.receiveShadows = false;   // a studio portrait: no chin shadow drawn across the chest
            rig.Holder.transform.SetPositionAndRotation(new Vector3(0, -40f, 0), Quaternion.Euler(0, 180f, 0));   // face the key light, out of the arena's way
            var face = FaceOff.Pose(rig, .4f, -10f);
            cam.transform.position = face + new Vector3(0.26f, 0.014f, -1.29f);
            cam.transform.rotation = Quaternion.LookRotation(face + Vector3.down * 0.062f - cam.transform.position, Vector3.up);
            rig.Express(.25f,.03f,.18f,0,0,cam.transform.position);
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            var px = tex.GetPixels32();   // melt the shoulders into whatever is behind instead of a hard crop
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float k = Mathf.Clamp01(Mathf.Min(x, Width - 1 - x) / (Width * 0.15f)) * Mathf.Clamp01(y / (Height * 0.157f));
                    if (px[y * Width + x].a > 150) px[y * Width + x].a = 255;   // blended brows and lashes must not turn the face see-through
                    if (k < 1f) px[y * Width + x].a = (byte)(px[y * Width + x].a * k);
                }
            Destroy(tex);
            var shot = Ui.Picture(Width, Height, px); shot.Apply(false, true);   // drop the copy in main memory
            RenderTexture.active = old; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            rig.Dispose();
            return shot;
        }
    }
}
