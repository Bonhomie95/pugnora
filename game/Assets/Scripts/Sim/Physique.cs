using System;

namespace Pugnora.Sim
{
    /// A boxer's frame: height and reach in centimetres, weight in kilograms as they step into the ring.
    /// How a body looks and what it changes in a fight are both worked out from these three numbers,
    /// and For() gives the same frame for the same name every time, so saves and the Wi-Fi guest never disagree.
    [Serializable]
    public struct Physique : IEquatable<Physique>
    {
        public int HeightCm, ReachCm; public float WeightKg;

        /// The frame the engine's distances were tuned on, and roughly the one the models are built at.
        public const int BaseHeightCm = 178, BaseReachCm = 182; public const float BaseWeightKg = 76f;
        public static readonly Physique Average = new Physique { HeightCm = BaseHeightCm, ReachCm = BaseReachCm, WeightKg = BaseWeightKg };

        public bool Known => HeightCm > 0;
        public float Bmi => Known ? WeightKg / (HeightCm * HeightCm * 0.0001f) : 0f;
        /// How much farther the arms reach than the base frame's: scales every punch's range.
        public float ReachK => Known ? ReachCm / (float)BaseReachCm : 1f;
        /// Size against the base frame.
        public float Tall => Known ? HeightCm / (float)BaseHeightCm : 1f;
        /// Arm length for a body of this height: over 1 is long-armed.
        public float Arms => Known ? ReachCm / (float)HeightCm / (BaseReachCm / (float)BaseHeightCm) : 1f;
        /// Thickness against an athlete of this height: under 1 lean, over 1 thick-set. Weight goes with height cubed.
        public float Girth { get { if (!Known) return 1f; float t = Tall; return (float)Math.Sqrt(WeightKg / (BaseWeightKg * t * t * t)); } }

        // flyweight, bantam, feather, light, welter, middle, light heavy, cruiser; heavyweight has no limit
        static readonly float[] LimitKg = { 50.8f, 53.5f, 57.2f, 61.2f, 66.7f, 72.6f, 79.4f, 90.7f, 0f };
        public static float LimitKgOf(int weightClass) => LimitKg[Math.Max(0, Math.Min(LimitKg.Length - 1, weightClass))];

        /// The usual height in a class: about 165 cm at flyweight up to the mid 190s among the heavyweights; women some 6 cm less.
        public static float TypicalHeight(int weightClass, bool female)
        {
            float limit = LimitKgOf(weightClass);
            return 8.7f + 39.8f * (float)Math.Log(limit > 0 ? limit : female ? 80f : 106f) - (female ? 6f : 0f);
        }

        /// What most of a class weigh on the night: the limit plus what they put back on after the scales.
        public static float TypicalWeight(int weightClass, bool female)
        {
            float limit = LimitKgOf(weightClass);
            return limit > 0 ? limit * 1.04f : female ? 86f : 108f;
        }

        /// A believable frame for a boxer in this class. Out-boxers run tall and long, swarmers short and thick.
        public static Physique For(string name, int weightClass, bool female, Style style)
        {
            int h = 23; foreach (char c in name ?? "") h = (h * 37 + char.ToUpperInvariant(c)) & 0x7fffffff;   // the card prints names in capitals; same boxer
            var r = new Random(h ^ (weightClass * 7919) ^ (female ? 104729 : 0));
            float N() => (float)((r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) / 1.5);   // -1..1, mostly near the middle
            float limit = LimitKgOf(weightClass);
            float ring = limit > 0 ? limit * (1.04f + 0.02f * N()) : TypicalWeight(weightClass, female) + (female ? 8f : 11f) * N();
            float pull = style == Style.Boxer ? 2.2f : style == Style.Swarmer ? -2.6f : style == Style.Puncher ? -0.6f : 0.8f;
            int height = (int)Math.Round(TypicalHeight(weightClass, female) + pull + 4.6f * N());
            float ape = 1.022f + (style == Style.Boxer ? 0.012f : style == Style.Swarmer ? -0.012f : 0f) + 0.022f * N();   // a boxer's arms run a little longer than they are tall
            return new Physique { HeightCm = height, ReachCm = (int)Math.Round(height * ape), WeightKg = (float)Math.Round(ring * 10f) / 10f };
        }

        /// Rangy, Athletic or Stocky: how this frame compares with the usual one in its class.
        public string Build(int weightClass, bool female)
        {
            var usual = new Physique { HeightCm = (int)Math.Round(TypicalHeight(weightClass, female)), ReachCm = 1, WeightKg = TypicalWeight(weightClass, female) };
            float k = Girth / usual.Girth;
            return k < 0.975f ? "Rangy" : k > 1.025f ? "Stocky" : "Athletic";
        }

        public string HeightText { get { if (!Known) return ""; int inches = (int)Math.Round(HeightCm / 2.54f); return HeightCm + " cm  (" + inches / 12 + "'" + inches % 12 + "\")"; } }

        public bool Equals(Physique o) => HeightCm == o.HeightCm && ReachCm == o.ReachCm && WeightKg == o.WeightKg;
        public override bool Equals(object o) => o is Physique p && Equals(p);
        public override int GetHashCode() => HeightCm * 397 ^ ReachCm * 31 ^ (int)(WeightKg * 10f);
    }
}
