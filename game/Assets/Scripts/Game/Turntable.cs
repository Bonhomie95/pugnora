using UnityEngine;

namespace Pugnora.Game
{
    /// The home screen's lazy Susan as arithmetic: where a turn comes to rest, which way round is shorter, where each place stands.
    /// `spin` counts places turned and is never wrapped, so the table can go round and round. Nothing here draws.
    public static class Turntable
    {
        /// The place in front, 0 to n-1.
        public static int Front(float spin, int n) => ((Mathf.RoundToInt(spin) % n) + n) % n;

        /// Where a table let go comes to rest: always on a place. A flick (places a second) carries three at most;
        /// a clear pull, however slow, moves on one from where the hand took hold, unless it was flicked back.
        public static int Land(float spin, float speed, float from)
        {
            int rest = Mathf.RoundToInt(spin + Mathf.Clamp(speed * .22f, -3f, 3f));
            if (rest == Mathf.RoundToInt(from) && Mathf.Abs(spin - from) > .16f && speed * (spin - from) >= 0) rest += spin > from ? 1 : -1;
            return rest;
        }

        /// The rest that brings place i to the front by the shorter way round.
        public static int Toward(float spin, int i, int n)
        {
            int at = Mathf.RoundToInt(spin), turn = ((i - at) % n + n) % n;
            return at + (turn > n / 2 ? turn - n : turn);
        }

        /// One step of a critically damped spring toward the rest: it keeps the speed it was let go with and does not rock.
        /// Exact for any step, so a slow frame cannot throw the table.
        public static void Step(ref float spin, ref float speed, float rest, float dt)
        {
            const float pull = 12f;
            float off = spin - rest, carry = (speed + pull * off) * dt, fade = Mathf.Exp(-pull * dt);
            speed = (speed - pull * carry) * fade;
            spin = rest + (off + carry) * fade;
        }

        /// Where place i stands: across the table (-1 left, 1 right) and toward the player (1 in front, -1 at the back).
        public static void Place(float spin, int i, int n, out float across, out float near)
        {
            float a = (i - spin) * 2f * Mathf.PI / n;
            across = Mathf.Sin(a); near = Mathf.Cos(a);
        }
    }
}
