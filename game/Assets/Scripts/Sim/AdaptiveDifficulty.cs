using System;

namespace Pugnora.Sim
{
    /// Estimates how good the player is (0..1) from fight results and nudges AI skill so fights stay competitive.
    public sealed class AdaptiveDifficulty
    {
        public float Rating = 0.35f;     // player's estimated skill
        public int Fights;

        /// Opponent AI skill to use for a fight in "auto" mode. A newcomer's first two are slower still: they are finding the buttons.
        public float OpponentSkill(float bias = 0f) => Clamp(Rating + bias - (Fights == 0 ? 0.17f : Fights == 1 ? 0.08f : 0f), 0.1f, 0.95f);

        /// Opponent stat level (same 0..1 scale as player skill: 40 + 45 * skill).
        public static float StatsFor(float skill) => 40f + 45f * skill;

        /// Update after a fight. perf is 0..1 (0.5 = even). Moves quickly early, slowly later.
        public void Record(float opponentSkill, bool won, bool draw, float landed, float thrown, float healthLost, int kdFor, int kdAgainst)
        {
            float acc = thrown > 0 ? Clamp(landed / thrown, 0f, 1f) : 0.3f;
            // the result sets the direction; how one-sided it was only nudges, so the estimate settles near an even fight
            float detail = Clamp((acc - 0.25f) * 0.2f + (0.5f - Clamp(healthLost / 100f, 0f, 1f)) * 0.1f + 0.02f * (kdFor - kdAgainst), -0.05f, 0.05f);
            float target = opponentSkill + (draw ? 0f : won ? 0.12f : -0.12f) + detail;
            // losing to a much stronger fighter must not read as improvement, nor winning as decline
            if (!draw) target = won ? Math.Max(target, Rating) : Math.Min(target, Rating);
            float rate = Fights < 5 ? 0.45f : 0.25f;
            Rating = Clamp(Rating + (target - Rating) * rate, 0.05f, 1f); Fights++;
        }

        /// Live rubber band: harder when the player is cruising, easier when they are getting stopped. Small by design.
        public static float LiveOffset(FightEngine e)
        {
            var p = e.F[0]; var f = e.F[1];
            float lead = (p.Health - f.Health) / 100f + 0.12f * (f.KnockdownsFight - p.KnockdownsFight);
            return Clamp(lead * 0.4f, -0.12f, 0.12f);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
