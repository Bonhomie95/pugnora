using System;
using System.Collections.Generic;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    public enum Style { Boxer, Swarmer, Puncher, Counter }
    public enum Phase { Fighting, Counting, Break, Over }
    public enum FightEventType { RoundStart, Thrown, Hit, Blocked, Evaded, Parried, Whiff, Knockdown, CountTick, GotUp, Cut, RoundEnd, FightEnd, Rising, ClinchStart, ClinchBreak, Taunt, Step }
    public enum Corner { Water, Ice, Cutman }
    public enum Method { None, KO, TKO, UD, SD, MD, Draw }

    [System.Serializable]
    public sealed class FighterStats
    {
        public float Power = 50, Speed = 50, Stamina = 50, Chin = 50, Defense = 50, Technique = 50, Heart = 50;
        public Style Style;
        public float Overall => (Power + Speed + Stamina + Chin + Defense + Technique + Heart) / 7f;
        public static FighterStats Uniform(float v, Style s = Style.Boxer) =>
            new FighterStats { Power = v, Speed = v, Stamina = v, Chin = v, Defense = v, Technique = v, Heart = v, Style = s };

        /// The same overall as the rating, spread the way the style fights.
        public static FighterStats Styled(float v, Style s)
        {
            // power, speed, stamina, chin, defence, technique, heart: each row sums to zero
            float[] o = s == Style.Boxer ? new[] { -6f, 5, 1, -3, 2, 5, -4 } : s == Style.Swarmer ? new[] { -2f, 2, 7, 3, -6, -5, 1 }
                      : s == Style.Puncher ? new[] { 9f, -4, -6, 4, -3, -2, 2 } : new[] { -2f, 3, -4, -3, 7, 3, -4 };
            float C(int i) => Math.Max(15f, Math.Min(100f, v + o[i]));
            return new FighterStats { Power = C(0), Speed = C(1), Stamina = C(2), Chin = C(3), Defense = C(4), Technique = C(5), Heart = C(6), Style = s };
        }
    }

    public struct FightEvent
    {
        public FightEventType Type;
        public int Who;        // attacker for punch events; subject otherwise
        public Intent Intent;
        public float Value;    // damage, count, round number...
        public bool Flag;      // counter-punch / critical
        public bool Body;
    }

    public sealed class FightConfig
    {
        public int Rounds = 6;
        public float RoundSeconds = 90f;
        public float BreakSeconds = 10f;
        public float SecondsPerCount = 1f;
        public int Seed = 1;
        public bool ThreeKnockdownRule = true;
        public float StartDistance = 0.6f;   // where each round starts, in reach units
    }

    public sealed class FightResult
    {
        public int Winner = -1;          // -1 = draw
        public Method Method;
        public int Round;
        public float RoundTime;
        public bool Towel;
        public bool OnCuts;             // the doctor stopped it
        public List<int[]> Cards = new List<int[]>(); // per judge: {total0, total1}
        public override string ToString() =>
            Winner < 0 ? "Draw" : $"{Method} round {Round}";
    }

    public sealed class Fighter
    {
        public string Name;
        public FighterStats Stats;
        public Physique Body;               // unknown (all zero) fights as the average frame
        // showboating: hands down until TauntUntil; Value of the Taunt event says which kind, Flag that it was carried off
        public float TauntUntil, TauntReadyAt, SwaggerUntil, RattledUntil; public int TauntKind;
        public bool TauntLive; public int Taunts, RoundTaunts;   // one under way; how many started this fight, and carried off this round
        public float DashSide;              // a quick step off the line still to travel, in metres: positive is this fighter's own right
        public float Health = 100, Stamina = 100, Daze;
        public float Wind = 100;           // stamina ceiling; body shots lower it
        public float GuardSince = -99, GuardDroppedAt = -99, ClinchReadyAt, MashedCounts;
        public bool CornerUsed; public Corner? CornerChoice;
        public bool GuardInput;
        public float SlipUntil, RecoverUntil, StepReadyAt, CounterUntil, ClinchUntil, LastHitAt = -99;
        public int SlipSide;
        public int KnockdownsFight, KnockdownsRound, Thrown, Landed;
        // what the punches leave behind for the eye, by the fighter's own left and right: puffing round each eye, reddened ribs, open cuts
        public float EyeL, EyeR, RibL, RibR;
        public readonly List<bool> CutLeft = new List<bool>();   // one per open cut, in the order they opened: true = on the left
        public int Cuts => CutLeft.Count;
        public int RoundLanded, RoundThrown; public float RoundDamage;
        public bool Down; public float DownCount, GetUpAt;
        public bool Rising; public float UpAt;   // getting to their feet, and the count at which they are on them
        public float RiseSeconds => 1.4f + (1f - Stats.Heart / 100f) * 0.5f + (1f - Math.Max(0f, Health) / 100f) * 0.7f;
        public bool Human;                  // timing and range decide for a human: no dice against their dodges or guard
        public float X, Z;                  // ring position in metres
        public float Advance, Strafe;       // footwork input -1..1, relative to the line to the opponent
        public float Dash, DashRate;        // quick step or lunge still to travel
        public float DuckUntil, DodgeReadyAt;
        public float Tell;                  // extra wind-up so a human can read the punch coming
        public float Sting = 1f;            // how hard the computer's shots land on a human: softer at the lower levels
        /// How long this fighter's movements take (1 is average, less is quicker): Speed sets it; tired or dazed arms are slow.
        public float SpeedFactor
        {
            get
            {
                float tired = 1f - Math.Max(0f, Math.Min(100f, Stamina)) / 100f;
                return (1.4f - Stats.Speed / 125f) * (1f + 0.35f * tired * tired) * (Daze > 65f ? 1.12f : 1f);
            }
        }
    }

    public sealed class Flight
    {
        public int Id, Who; public bool Body; public Intent Intent; public float Power, Total, Remaining;
        public float Elapsed => Total - Remaining;
    }
}
