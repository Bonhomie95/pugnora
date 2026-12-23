using UnityEngine;

namespace Pugnora.Game
{
    /// Everything that makes one fighter look different from another.
    public struct Look : System.IEquatable<Look>
    {
        public bool Female; public int Skin, Trunks, Gloves, Hair, HairColor, Beard, Face, Eyes;
        public Pugnora.Sim.Physique Body;   // height, reach and weight; unknown draws the model as built
        /// The same face without the frame: what a head-and-shoulders portrait needs.
        public Look Bust { get { var l = this; l.Body = default; return l; } }

        // index into the model's "Hair_X" objects ("Bald" has none) and the beard sets
        public static readonly string[] HairNames = { "Bald", "Buzz", "Short", "Fade", "Afro", "Mohawk", "Braids", "Long", "Bun", "Pony" };
        public static readonly string[] BeardNames = { "Clean", "Stubble", "Goatee", "Full beard", "Moustache" };
        public static readonly int[] MenHair = { 0, 1, 2, 3, 4, 5, 6 }, WomenHair = { 1, 2, 3, 4, 6, 7, 8, 9 };
        public static readonly Vector3[] Faces = { new Vector3(1, 1, 1), new Vector3(0.93f, 1, 1.035f), new Vector3(1.075f, 1.02f, 0.975f), new Vector3(0.97f, 0.98f, 1.055f), new Vector3(1.05f, 1, 0.955f) };

        /// Stable appearance for an AI boxer, derived from the name.
        public static Look For(string name, bool female)
        {
            int h = 17; foreach (var c in name) h = (h * 31 + c) & 0x7fffffff;
            var r = new System.Random(h);
            var l = new Look { Female = female, Skin = r.Next(Palette.Skins.Length), Trunks = r.Next(Palette.Trunks.Length) };
            var hair = female ? WomenHair : MenHair; l.Hair = hair[r.Next(hair.Length)];
            bool dark = l.Skin >= 2;
            l.HairColor = r.Next(10) < 8 ? r.Next(dark ? 2 : 3) : 3 + r.Next(4);   // mostly natural, a few dyed; no greys among the young
            l.Beard = female || r.Next(100) < 45 ? 0 : 1 + r.Next(BeardNames.Length - 1);
            l.Face = r.Next(Faces.Length); l.Eyes = dark ? 0 : r.Next(Palette.Eyes.Length);
            return l;
        }

        public bool Equals(Look o) => Female == o.Female && Skin == o.Skin && Trunks == o.Trunks && Gloves == o.Gloves && Hair == o.Hair && HairColor == o.HairColor && Beard == o.Beard && Face == o.Face && Eyes == o.Eyes && Body.Equals(o.Body);
        public override bool Equals(object o) => o is Look l && Equals(l);
        public override int GetHashCode() => (Female ? 1 : 0) + 2 * (Skin + 8 * (Trunks + 16 * (Gloves + 4 * (Hair + 16 * (HairColor + 16 * (Beard + 8 * (Face + 8 * Eyes))))))) ^ Body.GetHashCode() * 7919;

        public Color GloveColor => Gloves == 2 ? new Color(0.06f, 0.06f, 0.07f) : Gloves == 3 ? new Color(0.95f, 0.72f, 0.15f) : Color.Lerp(Palette.Trunks[Trunks % Palette.Trunks.Length], Color.black, 0.15f);
    }

    public static class Palette
    {
        public static readonly Color[] Skins = { new Color(0.95f, 0.78f, 0.65f), new Color(0.78f, 0.55f, 0.42f), new Color(0.62f, 0.42f, 0.3f), new Color(0.45f, 0.3f, 0.22f), new Color(0.3f, 0.2f, 0.15f), new Color(0.86f, 0.68f, 0.5f) };
        // the same six tones as texture colours for the human skin, which the lights then shade
        public static readonly Color[] Flesh = { new Color(0.8f, 0.57f, 0.46f), new Color(0.71f, 0.48f, 0.36f), new Color(0.58f, 0.39f, 0.28f), new Color(0.43f, 0.28f, 0.2f), new Color(0.31f, 0.2f, 0.14f), new Color(0.77f, 0.55f, 0.41f) };
        public static readonly Color[] Trunks = { new Color(0.8f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.8f), new Color(0.1f, 0.6f, 0.3f), new Color(0.9f, 0.7f, 0.1f), new Color(0.5f, 0.15f, 0.7f), new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.1f, 0.12f), new Color(0.9f, 0.4f, 0.1f) };
        // black, dark brown, brown, auburn, blond, platinum, dyed red, grey
        public static readonly Color[] HairColors = { new Color(0.04f, 0.028f, 0.025f), new Color(0.12f, 0.065f, 0.04f), new Color(0.27f, 0.15f, 0.07f), new Color(0.42f, 0.15f, 0.06f), new Color(0.75f, 0.56f, 0.26f), new Color(0.88f, 0.82f, 0.68f), new Color(0.66f, 0.07f, 0.09f), new Color(0.45f, 0.45f, 0.48f) };
        public static readonly Color[] Eyes = { new Color(0.16f, 0.08f, 0.04f), new Color(0.12f, 0.32f, 0.55f), new Color(0.12f, 0.36f, 0.2f) };
    }
}
