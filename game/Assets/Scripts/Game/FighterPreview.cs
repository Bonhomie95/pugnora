using UnityEngine;

namespace Pugnora.Game
{
    /// A turntable in the fighter editor. The live pose reuses one render target
    /// throughout a visit, including when the player changes the model.
    public sealed class FighterPreview
    {
        const int Layer = 30;
        readonly Camera camera;
        readonly Camera main;
        readonly bool restore;
        readonly RenderTexture frame;
        BoxerRig rig;
        Look last;
        bool whole, dragging;
        float angle, zoom, yaw, elapsed, previous, changed;

        public FighterPreview(Camera source)
        {
            main = source;
            restore = (source.cullingMask & (1 << Layer)) != 0;
            source.cullingMask &= ~(1 << Layer);
            camera = new GameObject("Fitting room").AddComponent<Camera>();
            // Render after Unity updates the skin. Rendering inside Update puts
            // rigid gloves one pose ahead of the forearms during a fast turn.
            camera.depth = source.depth - 1;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 8f;
            camera.fieldOfView = 29;
            int width = Quality.Tier == 2 ? 336 : 480;
            frame = new RenderTexture(width,width * 7 / 6,24,RenderTextureFormat.ARGB32)
                { antiAliasing = Quality.Tier == 0 ? 4 : 1, name = "Fighter preview" };
            // In headless tests Unity's null device cannot draw offscreen shadow batches.
            camera.enabled = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (camera.enabled) camera.targetTexture = frame;
        }

        public void Tick(Look look, float dt)
        {
            if (rig == null || !last.Equals(look))
            {
                rig?.Dispose();
                rig = new BoxerRig(look,"Fitting");
                foreach (var t in rig.Holder.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
                last = look;
                changed = 0;
            }
            changed += dt;
            elapsed += dt;
            float k = InterfaceMotion.Reduced ? 1 : 1 - Mathf.Exp(-dt * 10);
            angle = Mathf.Lerp(angle,yaw,k);
            zoom = Mathf.Lerp(zoom,whole ? 1f : 0f,k);
            float time = InterfaceMotion.Reduced ? 0 : elapsed;
            var basePos = Vector3.down * 24;
            rig.Holder.transform.SetPositionAndRotation(basePos,Quaternion.Euler(0,164 + angle + Mathf.Sin(time * .8f) * 4,0));
            var eyes = FaceOff.Pose(rig,time,5);
            for (int side=0; side<2; side++)
            {
                float sign = side == 0 ? -1 : 1;
                rig.Leg(side,rig.Holder.transform.TransformPoint(new Vector3(.18f * sign,rig.AnkleHeight,-.12f * sign)),new Vector3(.17f * sign,0,1));
                rig.Sole(side,0,rig.Holder.transform.eulerAngles.y + sign * 11);
            }
            var at = Vector3.Lerp(eyes - Vector3.up*.092f,basePos + Vector3.up*.94f,zoom);
            at.x = 0;
            camera.transform.position = at + Vector3.back * Mathf.Lerp(1.29f,4.23f,zoom);
            rig.Express(dt,.11f,.18f,0,0,eyes + rig.Holder.transform.forward);
        }

        public void Draw(Rect r)
        {
            var bounds = new Rect(r.x+6,r.y+5,r.width-12,r.height-68);
            var e = Event.current;
            if (e.type == EventType.MouseDown && bounds.Contains(e.mousePosition))
            { dragging = true; previous = e.mousePosition.x; e.Use(); }
            else if (e.type == EventType.MouseDrag && dragging)
            {
                yaw -= (e.mousePosition.x - previous) * 255 / r.width;
                previous = e.mousePosition.x;
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp) dragging = false;
            float t = InterfaceMotion.Ease(changed,.34f);
            Ui.Glow(bounds,new Color(.25f,.61f,1,.60f+.36f*(1-t)));
            using (new InterfaceMotion.Layer(.72f+t*.28f,0,14,1.08f,r.center.x,r.center.y))
                GUI.DrawTexture(bounds,frame,ScaleMode.ScaleToFit,true);
            Ui.Text(new Rect(r.x+5,r.yMax-91,r.width-10,26),"DRAG TO ROTATE",14,Color.white,bold:true,shadow:true);
            if (Ui.Button(new Rect(r.x+12,r.yMax-57,r.width*.59f-14,46),whole ? "FACE" : "FULL KIT",16)) whole = !whole;
            if (Ui.Button(new Rect(r.x+r.width*.59f+6,r.yMax-57,r.width*.41f-18,46),"RESET",16))
            { yaw = angle - Mathf.DeltaAngle(0,angle); whole = false; }
        }

        public void Dispose()
        {
            if (main != null && restore) main.cullingMask |= 1 << Layer;
            rig?.Dispose();
            if (camera != null) { camera.enabled = false; camera.targetTexture = null; Object.Destroy(camera.gameObject); }
            if (frame != null) { frame.Release(); Object.Destroy(frame); }
        }
    }
}
