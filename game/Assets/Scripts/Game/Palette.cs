using UnityEngine;

namespace Pugnora.Game
{
    public struct Look
    {
        public bool Female; public int Skin, Trunks, Gloves;
        public Look(bool female, int skin, int trunks, int gloves = 0) { Female = female; Skin = skin; Trunks = trunks; Gloves = gloves; }
        /// Stable appearance for an AI boxer, derived from the name.
        public static Look For(string name, bool female)
        {
            int h = 17; foreach (var c in name) h = (h * 31 + c) & 0x7fffffff;
            return new Look(female, h % Palette.Skins.Length, (h / 7) % Palette.Trunks.Length);
        }
    }

    public static class Palette
    {
        public static readonly Color[] Skins = { new Color(0.95f, 0.78f, 0.65f), new Color(0.78f, 0.55f, 0.42f), new Color(0.62f, 0.42f, 0.3f), new Color(0.45f, 0.3f, 0.22f), new Color(0.3f, 0.2f, 0.15f), new Color(0.86f, 0.68f, 0.5f) };
        public static readonly Color[] Trunks = { new Color(0.8f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.8f), new Color(0.1f, 0.6f, 0.3f), new Color(0.9f, 0.7f, 0.1f), new Color(0.5f, 0.15f, 0.7f), new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.1f, 0.12f), new Color(0.9f, 0.4f, 0.1f) };
    }
}
