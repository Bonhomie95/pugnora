using UnityEngine;

namespace Pugnora.Game
{
    /// Animations share one unscaled clock. Only repaint moves the artwork, so
    /// layout, drag coordinates and button hit targets stay fixed during entry.
    public static class InterfaceMotion
    {
        public static bool Reduced;
        static int route = -1;
        static float entered, pickedAt = -1, touchedAt = -1;
        static Rect choiceRect;
        static int from, to;
        static Vector2 touch;
        public static float Age => Time.unscaledTime - entered;
        public static float TimeAtRest => Reduced ? 0 : Time.unscaledTime;

        public static void Begin(int page)
        {
            if (route == page) return;
            route = page;
            entered = Time.unscaledTime;
            pickedAt = -1;
        }

        public static float Ease(float age, float length)
        {
            if (Reduced) return 1;
            float u = 1 - Mathf.Clamp01(age / length);
            return 1 - u*u*u;
        }

        public static float Progress(float delay = 0, float duration = .34f) => Ease(Age - delay,duration);

        public readonly struct Layer : System.IDisposable
        {
            readonly Matrix4x4 matrix;
            readonly Color colour;
            public Layer(float amount, float x, float y, float scale = 1, float px = 0, float py = 0)
            {
                matrix = GUI.matrix;
                colour = GUI.color;
                if (Reduced || amount >= 1 || Event.current.type != EventType.Repaint) return;
                float t = 1 - amount;
                float k = Mathf.Lerp(1,scale,t);
                GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(x*t+px*(1-k),y*t+py*(1-k),0),
                    Quaternion.identity,new Vector3(k,k,1));
                GUI.color = new Color(colour.r,colour.g,colour.b,colour.a * (.14f + amount*.86f));
            }
            public void Dispose() { GUI.matrix = matrix; GUI.color = colour; }
        }

        public static Layer Reveal(float delay, float x = 0, float y = 16, float duration = .34f)
            => new Layer(Progress(delay,duration),x,y);

        public static void Pick(Rect rect, int previous, int selected)
        {
            choiceRect = rect; from = previous; to = selected;
            pickedAt = Time.unscaledTime;
        }

        public static void Underline(Rect rect, int selected, float width)
        {
            float current = selected;
            if (choiceRect == rect && to == selected)
                current = Mathf.Lerp(from,to,Ease(Time.unscaledTime - pickedAt,.26f));
            float x = rect.x + current * (width + 10);
            Ui.Fill(new Rect(x + width*.26f,rect.yMax - 5,width * .48f,2),Ui.Gold);
        }

        public static void Touch(Vector2 at) { touch = at; touchedAt = Time.unscaledTime; }

        public static void Feedback()
        {
            float t = (Time.unscaledTime - touchedAt) / .27f;
            if (Reduced || t >= 1 || Event.current.type != EventType.Repaint) return;
            Ui.Ring(touch,9 + 36 * Ease(t,.96f),.048f,new Color(1,.91f,.68f,.58f * (1-t)));
        }

        public static void Lights(float w, bool home)
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = TimeAtRest, size = home ? 1 : .56f;
            float drift = 134 * Mathf.Sin(t * .46f);
            Ui.Glow(new Rect(-252+drift,-337,790,820),new Color(.19f,.52f,1,.6f*size));
            Ui.Glow(new Rect(w-436+drift*.68f,-294,724,840),new Color(1,.28f,.09f,.54f*size));
            if (!home || Reduced) return;
            // Isolated flecks of dust catch the light near the two sides of the ring.
            for (int i = 0; i < 32; i++)
            {
                float phase = Mathf.Repeat(i*.618f + t * (.047f + (i%6)*.011f),1);
                float x = 42 + Mathf.Repeat(i*.317f,1)*w*.3f + 18 * Mathf.Sin(t*.84f+i);
                if ((i & 1) == 0) x = w-x;
                float r = 1 + (i%3)*.62f;
                Ui.Disc(new Vector2(x,674-635*phase),r,new Color(1,.9f,.71f,Mathf.Sin(phase*Mathf.PI)*.34f));
            }
        }
    }
}
