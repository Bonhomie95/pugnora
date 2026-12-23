using System.Collections;
using System.IO;
using NUnit.Framework;
using Pugnora.Game;
using UnityEngine;
using UnityEngine.TestTools;

/// Store artwork taken from the real models, so the icon is the game. Runs only when PUGNORA_SHOTS names a folder;
/// tools/release/icons.py turns icon_raw.png into the store and launcher icons.
public class StoreArt
{
    [UnityTest]
    public IEnumerator Icon()
    {
        string dir = System.Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) { Assert.Ignore("set PUGNORA_SHOTS to render store art"); yield break; }
        Bootstrap.BuildArena();
        yield return null;
        const int layer = 29, size = 1024;
        var rig = new BoxerRig(new Look { Skin = 3, Hair = 3, Beard = 1, Trunks = 1, Face = 2, Gloves = 3 }, "IconModel");
        foreach (var t in rig.Holder.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
        foreach (var r in rig.Holder.GetComponentsInChildren<Renderer>()) r.receiveShadows = false;
        rig.Holder.transform.SetPositionAndRotation(new Vector3(0, -60f, 0), Quaternion.Euler(0, 180f, 0));
        var eyes = FaceOff.Pose(rig, .4f, 0f);
        rig.Turn("Spine", 9, 6, 0); rig.Turn("Head", 9, 0, 0);   // chin down behind the gloves, eyes up at the lens
        var head = rig.Joint("Head");
        eyes = head.position + head.rotation * Quaternion.Inverse(rig.ModelRest("Head")) * new Vector3(0, rig.Eye.y, rig.Eye.z);
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1 : 1;
            var fist = eyes + rig.Holder.transform.TransformDirection(new Vector3(side * .125f, s == 0 ? -.168f : -.15f, s == 0 ? .235f : .16f));
            rig.Arm(s, fist, new Vector3(side * .5f, -1, -.35f));
        }

        var cam = new GameObject("IconCamera").AddComponent<Camera>();
        cam.enabled = false; cam.cullingMask = 1 << layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.fieldOfView = 21f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 6f;
        cam.transform.position = eyes + new Vector3(.06f, -.1f, -1.32f);
        cam.transform.rotation = Quaternion.LookRotation(eyes + Vector3.down * .07f - cam.transform.position, Vector3.up);
        rig.Express(.25f, .05f, .22f, 0, 0, cam.transform.position);

        Light Rim(string name, Color c, Vector3 from, float power)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.type = LightType.Spot; l.color = c; l.intensity = power; l.range = 6f; l.spotAngle = 50f;
            l.cullingMask = 1 << layer; l.shadows = LightShadows.None;
            l.transform.position = eyes + from; l.transform.rotation = Quaternion.LookRotation(eyes + Vector3.down * .1f - l.transform.position);
            return l;
        }
        var blue = Rim("IconBlue", new Color(.75f, .85f, 1f), new Vector3(-1.1f, .35f, 1.5f), 1.6f);
        var red = Rim("IconRed", new Color(1f, .8f, .7f), new Vector3(1.1f, .35f, 1.5f), 1.6f);
        var key = Rim("IconKey", new Color(1f, .93f, .82f), new Vector3(.45f, .7f, -1.7f), 1.1f);
        yield return null;   // let the skin catch up with the pose

        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt; cam.Render();
        var old = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(dir, "icon_raw.png"), tex.EncodeToPNG());
        RenderTexture.active = old; cam.targetTexture = null;
        Object.Destroy(rt); Object.Destroy(tex); Object.Destroy(cam.gameObject);
        Object.Destroy(blue.gameObject); Object.Destroy(red.gameObject); Object.Destroy(key.gameObject);
        rig.Dispose();
    }
}
