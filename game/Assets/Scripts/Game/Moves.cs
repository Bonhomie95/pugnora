using UnityEngine;

namespace Pugnora.Game
{
    /// Knockdowns and get-ups as key poses for a fighter 0.97 m at the hips: the game puts hands and feet
    /// on these spots with IK, so the same moves fit every body. Forward is +z, towards the opponent.
    public static class Moves
    {
        // indices into a key's points; Twist is each of hips, spine and head turned about its own length (rolling over on the canvas)
        public const int Hips = 0, HipsRot = 1, SpineRot = 2, HeadRot = 3, FootL = 4, FootR = 5, SoleL = 6, SoleR = 7, HandL = 8, HandR = 9, KneeL = 10, KneeR = 11, ElbowL = 12, ElbowR = 13, Twist = 14, Count = 15;

        public readonly struct Key
        {
            public readonly float T; public readonly Vector3[] P;
            public Key(float t, params Vector3[] p) { T = t; P = new Vector3[Count]; p.CopyTo(P, 0); }   // no twist given: none
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static readonly Vector3 KneeFwdL = V(-0.3f, 0, 1), KneeFwdR = V(0.4f, 0, 1), KneeUpL = V(-0.2f, 1, 0.2f), KneeUpR = V(0.3f, 1, 0.2f), KneeDownR = V(0.2f, -0.6f, 1),
            ElbowDownL = V(-0.6f, -1, 0), ElbowDownR = V(0.6f, -1, 0), ElbowUpL = V(-1, 0.6f, 0), ElbowUpR = V(1, 0.6f, 0), MatL = V(-1, 0, -0.3f), MatR = V(1, 0, -0.3f), ElbowBackL = V(-0.3f, 0.2f, -1), ElbowBackR = V(0.3f, 0.2f, -1);

        /// Flat on the back.
        static readonly Vector3[] Flat = {
            V(0, 0.13f, -0.6f), V(-90, 0, 0), V(-90, 0, 0), V(-92, 12, 0),
            V(-0.2f, 0.085f, -0.02f), V(0.3f, 0.09f, 0.26f), V(0, -12, 0), V(-55, 28, 0),
            V(-0.51f, 0.106f, -0.51f), V(0.45f, 0.106f, -0.48f), KneeUpL, KneeFwdR, MatL, MatR };

        /// The stance, as the get-up ends in it.
        static readonly Vector3[] Stance = {
            V(0, 0.9f, 0), V(0, 14, 0), V(11, 24, 0), V(6, 4, 0),
            V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 42, 0),
            V(-0.1f, 1.45f, 0.3f), V(0.13f, 1.43f, 0.2f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR };

        /// Seconds since the punch that did it. The legs go first and the arms drop, then the seat hits, the back, the head, and it bounces.
        public static readonly Key[] Fall = {
            new Key(0f,    V(0, 0.9f, -0.02f), V(0, 0, 0), V(2, -5, 0), V(-28, 0, 8), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 40, 0), V(-0.22f, 1.25f, 0.28f), V(0.24f, 1.22f, 0.2f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(0.16f, V(0, 0.78f, -0.08f), V(-4, 0, 0), V(-8, -10, 5), V(-40, 14, 14), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 40, 0), V(-0.34f, 0.94f, 0.18f), V(0.38f, 0.9f, 0.08f), V(-0.6f, 0, 1), V(0.7f, 0, 1), ElbowDownL, ElbowDownR),
            new Key(0.36f, V(0, 0.52f, -0.33f), V(-26, 0, 0), V(-30, -8, 8), V(-14, 8, 10), V(-0.17f, 0.08f, 0.18f), V(0.2f, 0.08f, -0.18f), V(0, 12, 0), V(0, 40, 0), V(-0.47f, 0.77f, -0.04f), V(0.47f, 0.71f, -0.07f), KneeUpL, KneeUpR, ElbowDownL, ElbowDownR),
            new Key(0.56f, V(0, 0.17f, -0.52f), V(-48, 0, 0), V(-44, 0, 3), V(8, 0, 0), V(-0.18f, 0.09f, 0.14f), V(0.22f, 0.11f, -0.1f), V(0, 0, 0), V(0, 35, 0), V(-0.53f, 0.34f, -0.28f), V(0.5f, 0.28f, -0.32f), KneeUpL, KneeUpR, MatL, MatR),
            new Key(0.76f, V(0, 0.12f, -0.6f), V(-86, 0, 0), V(-92, 0, 0), V(-72, 0, 0), V(-0.2f, 0.34f, 0.1f), V(0.25f, 0.42f, 0.02f), V(-35, -10, 0), V(-35, 30, 0), V(-0.55f, 0.11f, -0.52f), V(0.49f, 0.115f, -0.5f), KneeUpL, KneeUpR, MatL, MatR),
            new Key(0.92f, V(0, 0.18f, -0.6f), V(-84, 0, 0), V(-80, 0, 0), V(-54, 0, 0), V(-0.22f, 0.16f, 0.12f), V(0.28f, 0.13f, 0.2f), V(-10, -12, 0), V(-40, 28, 0), V(-0.53f, 0.14f, -0.49f), V(0.46f, 0.13f, -0.47f), KneeUpL, KneeFwdR, MatL, MatR),
            new Key(1.08f, V(0, 0.125f, -0.6f), V(-90, 0, 0), V(-91, 0, 0), V(-98, 6, 0), V(-0.21f, 0.09f, 0.04f), V(0.3f, 0.09f, 0.24f), V(0, -12, 0), V(-52, 28, 0), V(-0.51f, 0.106f, -0.51f), V(0.45f, 0.106f, -0.48f), KneeUpL, KneeFwdR, MatL, MatR),
            new Key(1.3f, Flat) };

        /// 0 = flat, 1 = standing: lift the head, roll onto the right hip and elbow, push up, onto a knee with both gloves down,
        /// head hanging, then look at the referee, and drive up off the knee.
        public static readonly Key[] Rise = {
            new Key(0f, Flat),
            new Key(0.11f, V(0, 0.13f, -0.6f), V(-90, 0, 0), V(-74, 0, 0), V(-32, 8, 0), V(-0.2f, 0.09f, -0.14f), V(0.26f, 0.09f, -0.04f), V(0, -8, 0), V(0, 30, 0), V(-0.39f, 0.18f, -0.46f), V(0.48f, 0.11f, -0.54f), KneeUpL, KneeUpR, MatL, MatR),
            new Key(0.25f, V(0.03f, 0.15f, -0.6f), V(-72, 0, 0), V(-52, 12, 0), V(-6, 12, 0), V(-0.02f, 0.1f, -0.14f), V(0.32f, 0.09f, -0.1f), V(0, 20, 0), V(0, 45, 0), V(0.3f, 0.32f, -0.66f), V(0.54f, 0.09f, -0.82f), V(0.3f, 1, 0.3f), V(1, 0.2f, 0.4f), ElbowUpL, V(0.5f, -0.6f, -1), V(40, 52, 28)),
            new Key(0.39f, V(0.05f, 0.22f, -0.56f), V(-18, 30, -16), V(20, 42, -12), V(24, 22, 0), V(-0.12f, 0.09f, -0.08f), V(0.36f, 0.12f, -0.6f), V(0, 18, 0), V(30, 70, 0), V(0.14f, 0.13f, -0.18f), V(0.54f, 0.09f, -0.66f), KneeUpL, V(1, 0, 0.5f), ElbowBackL, ElbowUpR),
            new Key(0.53f, V(0.02f, 0.43f, -0.46f), V(28, 10, -2), V(60, 10, 0), V(46, 4, 0), V(-0.15f, 0.085f, -0.02f), V(0.2f, 0.14f, -0.86f), V(0, 8, 0), V(62, 28, 0), V(-0.08f, 0.09f, 0.14f), V(0.26f, 0.09f, -0.04f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(0.66f, V(0, 0.5f, -0.46f), V(0, 4, 0), V(18, 6, 0), V(20, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.86f), V(0, 8, 0), V(62, 25, 0), V(-0.15f, 0.62f, -0.04f), V(0.28f, 0.12f, -0.24f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(0.79f, V(0, 0.52f, -0.45f), V(0, 4, 0), V(13, 4, 0), V(-8, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.84f), V(0, 8, 0), V(62, 25, 0), V(-0.15f, 0.64f, -0.04f), V(0.06f, 0.61f, -0.08f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(0.9f, V(0, 0.73f, -0.24f), V(8, 8, 0), V(30, 6, 0), V(2, 0, 0), V(-0.15f, 0.085f, 0.03f), V(0.18f, 0.12f, -0.44f), V(0, 10, 0), V(24, 34, 0), V(-0.19f, 0.84f, 0.1f), V(0.2f, 0.8f, 0.04f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(1f, Stance) };

        /// Curled on the right knee, a glove on the canvas, the other arm across the body.
        static readonly Vector3[] Curled = {
            V(0, 0.49f, -0.45f), V(12, 6, 0), V(46, 8, 3), V(30, 0, 0),
            V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.85f), V(0, 8, 0), V(62, 25, 0),
            V(0.04f, 0.72f, -0.18f), V(0.3f, 0.09f, -0.12f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR };

        /// Seconds since a shot to the body took their legs: fold round it, sink onto a knee, stay down holding it.
        public static readonly Key[] KneeFall = {
            new Key(0f,    V(0, 0.87f, 0), V(5, 0, 0), V(26, 0, 0), V(16, 0, 0), V(-0.15f, 0.08f, 0.2f), V(0.17f, 0.08f, -0.2f), V(0, 12, 0), V(0, 40, 0), V(-0.08f, 1.08f, 0.22f), V(0.1f, 1.04f, 0.2f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(0.24f, V(0, 0.75f, -0.08f), V(10, 0, 0), V(44, -6, 0), V(24, 0, 0), V(-0.15f, 0.08f, 0.14f), V(0.18f, 0.1f, -0.4f), V(0, 10, 0), V(20, 34, 0), V(0.02f, 0.88f, 0.14f), V(0.06f, 0.86f, 0.1f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(0.48f, V(0, 0.55f, -0.34f), V(12, 4, 0), V(38, 4, 0), V(14, 0, 0), V(-0.15f, 0.085f, -0.02f), V(0.18f, 0.13f, -0.8f), V(0, 8, 0), V(58, 28, 0), V(0.02f, 0.82f, -0.04f), V(0.24f, 0.5f, -0.1f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(0.64f, V(0, 0.45f, -0.45f), V(18, 6, 0), V(58, 8, 4), V(42, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.85f), V(0, 8, 0), V(62, 25, 0), V(0.04f, 0.66f, -0.14f), V(0.3f, 0.09f, -0.1f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(1.1f, Curled) };

        /// 0 = curled on the knee, 1 = standing.
        public static readonly Key[] KneeRise = {
            new Key(0f, Curled),
            new Key(0.45f, V(0, 0.52f, -0.45f), V(0, 4, 0), V(14, 4, 0), V(-8, 0, 0), V(-0.15f, 0.085f, -0.05f), V(0.18f, 0.13f, -0.84f), V(0, 8, 0), V(62, 25, 0), V(-0.15f, 0.64f, -0.04f), V(0.1f, 0.66f, -0.12f), KneeFwdL, KneeDownR, ElbowDownL, ElbowDownR),
            new Key(0.75f, V(0, 0.73f, -0.24f), V(8, 8, 0), V(28, 6, 0), V(2, 0, 0), V(-0.15f, 0.085f, 0.03f), V(0.18f, 0.12f, -0.44f), V(0, 10, 0), V(24, 34, 0), V(-0.19f, 0.84f, 0.1f), V(0.2f, 0.8f, 0.04f), KneeFwdL, KneeFwdR, ElbowDownL, ElbowDownR),
            new Key(1f, Stance) };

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
