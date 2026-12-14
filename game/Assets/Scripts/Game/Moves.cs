using UnityEngine;

namespace Pugnora.Game
{
    /// The knockdown and the get-up, as key poses for a fighter 0.97 m at the hips: the game puts hands and feet
    /// on these spots with IK, so the same moves fit every body. Forward is +z, towards the opponent.
    public static class Moves
    {
        // indices into a key's points
        public const int Hips = 0, HipsRot = 1, SpineRot = 2, HeadRot = 3, FootL = 4, FootR = 5, SoleL = 6, SoleR = 7, HandL = 8, HandR = 9, KneeL = 10, KneeR = 11, ElbowL = 12, ElbowR = 13, Count = 14;

        public readonly struct Key { public readonly float T; public readonly Vector3[] P; public Key(float t, params Vector3[] p) { T = t; P = p; } }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3 KneeFwdL = V(-0.3f, 0, 1), KneeFwdR = V(0.4f, 0, 1), KneeUpL = V(-0.2f, 1, 0.2f), KneeUpR = V(0.3f, 1, 0.2f),
            ElbowDownL = V(-0.6f, -1, 0), ElbowDownR = V(0.6f, -1, 0), ElbowUpL = V(-1, 0.6f, 0), ElbowUpR = V(1, 0.6f, 0), ElbowBackL = V(-0.3f, 0.2f, -1), ElbowBackR = V(0.3f, 0.2f, -1);

        /// Flat on the back.
        static readonly Vector3[] Flat = {
            V(0, 0.13f, -0.6f), V(-90, 0, 0), V(-90, 0, 0), V(-92, 12, 0),
            V(-0.2f, 0.085f, -0.02f), V(0.3f, 0.09f, 0.26f), V(0, -12, 0), V(-55, 28, 0),
            V(-0.68f, 0.08f, -0.86f), V(0.62f, 0.08f, -1.02f), KneeUpL, KneeFwdR, ElbowUpL, ElbowUpR };

        /// Seconds since the punch that did it. Legs go, the seat hits, then the back, and the head bounces.
        public static readonly Key[] Fall = {
            new Key(0f,    V(0, 0.9f, -0.02f), V(0, 0, 0), V(2, -5, 0), V(-28, 0, 8), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 40, 0), V(-0.22f, 1.25f, 0.28f), V(0.24f, 1.22f, 0.2f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(0.16f, V(0, 0.8f, -0.12f), V(-8, 0, 0), V(-16, -8, 4), V(-34, 10, 10), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 40, 0), V(-0.45f, 1.2f, 0.12f), V(0.48f, 1.12f, 0.02f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(0.38f, V(0, 0.52f, -0.34f), V(-26, 0, 0), V(-30, -6, 6), V(-10, 5, 6), V(-0.17f, 0.08f, 0.18f), V(0.2f, 0.08f, -0.18f), V(0, 12, 0), V(0, 40, 0), V(-0.62f, 0.95f, -0.1f), V(0.64f, 0.9f, -0.15f), KneeUpL, KneeUpR, ElbowDownL, ElbowDownR),
            new Key(0.56f, V(0, 0.17f, -0.52f), V(-48, 0, 0), V(-44, 0, 3), V(2, 0, 0), V(-0.18f, 0.09f, 0.14f), V(0.22f, 0.11f, -0.1f), V(0, 0, 0), V(0, 35, 0), V(-0.62f, 0.45f, -0.68f), V(0.64f, 0.4f, -0.72f), KneeUpL, KneeUpR, ElbowUpL, ElbowUpR),
            new Key(0.78f, V(0, 0.13f, -0.6f), V(-84, 0, 0), V(-90, 0, 0), V(-76, 0, 0), V(-0.2f, 0.3f, 0.1f), V(0.25f, 0.38f, 0.02f), V(-30, -10, 0), V(-30, 30, 0), V(-0.68f, 0.09f, -0.9f), V(0.68f, 0.09f, -0.94f), KneeUpL, KneeUpR, ElbowUpL, ElbowUpR),
            new Key(0.95f, V(0, 0.16f, -0.6f), V(-86, 0, 0), V(-80, 0, 0), V(-60, 0, 0), V(-0.22f, 0.09f, 0.1f), V(0.28f, 0.1f, 0.22f), V(0, -12, 0), V(-40, 28, 0), V(-0.68f, 0.09f, -0.88f), V(0.64f, 0.09f, -0.98f), KneeUpL, KneeFwdR, ElbowUpL, ElbowUpR),
            new Key(1.2f, Flat) };

        /// 0 = flat, 1 = standing in the stance: sit up, turn onto a glove, one knee, wait, drive up.
        public static readonly Key[] Rise = {
            new Key(0f, Flat),
            new Key(0.17f, V(0, 0.14f, -0.6f), V(-64, 0, 0), V(-46, 0, 0), V(-8, 0, 0), V(-0.2f, 0.09f, -0.1f), V(0.27f, 0.09f, -0.02f), V(0, -8, 0), V(0, 30, 0), V(-0.4f, 0.09f, -0.95f), V(0.4f, 0.09f, -0.95f), KneeUpL, KneeUpR, ElbowBackL, ElbowBackR),
            new Key(0.34f, V(0.04f, 0.18f, -0.58f), V(-18, 28, -16), V(8, 42, -10), V(10, 18, 0), V(-0.1f, 0.09f, -0.08f), V(0.38f, 0.12f, -0.6f), V(0, 18, 0), V(30, 70, 0), V(0.12f, 0.12f, -0.2f), V(0.54f, 0.09f, -0.7f), KneeUpL, V(1, 0, 0.5f), ElbowBackL, ElbowUpR),
            new Key(0.52f, V(0.02f, 0.42f, -0.5f), V(10, 14, -4), V(34, 18, 0), V(-2, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.2f, 0.14f, -0.86f), V(0, 8, 0), V(62, 28, 0), V(-0.16f, 0.58f, -0.08f), V(0.3f, 0.14f, -0.24f), KneeFwdL, V(0.2f, -0.6f, 1), ElbowDownL, ElbowDownR),
            new Key(0.66f, V(0, 0.5f, -0.46f), V(0, 4, 0), V(12, 6, 0), V(-10, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.86f), V(0, 8, 0), V(62, 25, 0), V(-0.15f, 0.62f, -0.04f), V(0.06f, 0.6f, -0.08f), KneeFwdL, V(0.2f, -0.6f, 1), ElbowDownL, ElbowDownR),
            new Key(0.8f, V(0, 0.52f, -0.45f), V(0, 4, 0), V(14, 4, 0), V(-4, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.84f), V(0, 8, 0), V(62, 25, 0), V(-0.15f, 0.63f, -0.04f), V(0.06f, 0.61f, -0.08f), KneeFwdL, V(0.2f, -0.6f, 1), ElbowDownL, ElbowDownR),
            new Key(0.9f, V(0, 0.74f, -0.24f), V(6, 8, 0), V(24, 6, 0), V(4, 0, 0), V(-0.15f, 0.085f, 0.03f), V(0.18f, 0.12f, -0.44f), V(0, 10, 0), V(24, 34, 0), V(-0.17f, 0.9f, 0.08f), V(0.15f, 0.86f, 0.02f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(1f, V(0, 0.9f, 0), V(0, 14, 0), V(11, 24, 0), V(6, 4, 0), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 42, 0), V(-0.1f, 1.45f, 0.3f), V(0.13f, 1.43f, 0.2f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR) };

        /// The pose at time t, curving smoothly through the keys.
        public static void Sample(Key[] keys, float t, Vector3[] into)
        {
            int i = 0; while (i < keys.Length - 2 && t > keys[i + 1].T) i++;
            float u = Mathf.Clamp01((t - keys[i].T) / (keys[i + 1].T - keys[i].T));
            var a = keys[Mathf.Max(0, i - 1)].P; var b = keys[i].P; var c = keys[i + 1].P; var d = keys[Mathf.Min(keys.Length - 1, i + 2)].P;
            for (int k = 0; k < Count; k++)
                into[k] = 0.5f * (2f * b[k] + (c[k] - a[k]) * u + (2f * a[k] - 5f * b[k] + 4f * c[k] - d[k]) * u * u + (3f * b[k] - a[k] - 3f * c[k] + d[k]) * u * u * u);
        }
    }
}
