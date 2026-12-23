using System.Collections.Generic;
using System.Linq;

namespace Pugnora.Sim
{
    /// What the fight is for. Index 0 is the player, in the blue corner.
    public struct Billing
    {
        public string Class;      // "welterweight", or null
        public string Belt;       // "World Crown", or null for no title
        public int Holder;        // who holds it coming in: 0 or 1
        public bool Sparring;     // no announcer in the gym
    }

    /// The words of the ring announcer and the referee. Only words: nothing here plays or draws.
    public static class Calls
    {
        static readonly string[] Words = { "zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen" };
        public static string Number(int n) => n >= 0 && n < Words.Length ? Words[n] : n.ToString();

        /// Names arrive in capitals, which some voices spell out letter by letter.
        public static string Name(string s) => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase((s ?? "").ToLowerInvariant());

        public static string Count(int n) => n >= 10 ? "Ten! Out!" : Number(n) + "!";

        public static List<string> Intro(Billing b, int rounds, string blue, string red)
        {
            var lines = new List<string>();
            string what = Number(rounds) + (rounds == 1 ? " round" : " rounds") + (b.Class != null ? " of " + b.Class + " boxing" : "");
            lines.Add("Ladies and gentlemen! " + what + "!");
            if (b.Belt != null) lines.Add("For the " + b.Belt + " championship of the world!");
            lines.Add("In the blue corner" + (b.Belt != null && b.Holder == 0 ? ", the champion" : "") + ", " + Name(blue) + "!");
            lines.Add("And in the red corner" + (b.Belt != null && b.Holder == 1 ? ", the champion" : "") + ", " + Name(red) + "!");
            return lines;
        }

        public static string Round(int round, int rounds) =>
            round >= rounds ? "The final round!" : rounds >= 6 && round == rounds / 2 + 1 ? "Round " + Number(round).ToLowerInvariant() + ". We are into the second half!" : "Round " + Number(round).ToLowerInvariant() + "!";

        /// What your coach says as you sit down: the most pressing thing first. Read once the engine has given the
        /// break's first recovery (+30 stamina, +5 health), with the judges' cards so far.
        public static string CornerTip(Fighter me, Fighter foe, List<int[]> cards)
        {
            int behind = 0;   // judges who have them ahead, less those who have you ahead
            for (int j = 0; j < 3; j++) { int d = 0; foreach (var c in cards) d += c[j * 2 + 1] - c[j * 2]; behind += System.Math.Sign(d); }
            if (me.Cuts >= 2) return "That cut's getting worse. Keep your hands up!";
            if (me.Health < 50f) return "You're hurt. Tie them up and move your feet!";
            if (foe.Health < 50f) return "You've got them hurt. Go and finish it!";
            if (me.KnockdownsRound > 0) return "Forget the knockdown. Stay tight and win this round.";
            if (foe.Cuts > 0) return "They're cut. Work that eye!";
            if (me.Stamina < 55f) return "Breathe. Stop wasting punches.";
            if (me.Wind < 75f) return "Elbows in! They're killing you downstairs.";
            if (behind >= 1) return "You're behind on the cards. You need this round.";
            if (me.RoundThrown > 8 && me.RoundLanded * 4 < me.RoundThrown) return "Jab first. Stop loading up.";
            return cards.Count % 2 == 1 ? "Good work. Keep that jab busy." : "Go to the body, bring those hands down.";
        }

        public static readonly string[] Questions = { "How am I doing?", "I'm tired.", "What's the plan?", "I'm ready." };
        public static string Answer(FightEngine e, int question)
        {
            if (question == 1) return "Take a breath. Give yourself some room next round.";
            if (question == 2) return CornerTip(e.F[0], e.F[1], e.RoundCards);
            if (question == 3) return e.CanThrowTowel(0) ? "Stay with me. I'll stop it if I need to." : "Good. Now listen for the bell.";
            int lead = 0;
            for (int j = 0; j < 6; j += 2)
                lead += System.Math.Sign(e.RoundCards.Sum(c => c[j] - c[j+1]));
            return lead > 0 ? "We're ahead on the cards. Stay composed." : lead < 0 ? "We're down on the cards. Make this round count." : "It's tight. Every point matters.";
        }

        public static string CornerAction(Corner c) => c == Corner.Water ? "Small sips. Breathe." : c == Corner.Ice ? "Ice on that. Hold still." : "Let me close that cut.";

        public static List<string> Result(FightResult r, Billing b, string blue, string red)
        {
            var lines = new List<string>(); var names = new[] { Name(blue), Name(red) };
            string winner = r.Winner < 0 ? null : names[r.Winner];
            string in_ = " in round " + Number(r.Round).ToLowerInvariant();
            switch (r.Method)
            {
                case Method.KO: lines.Add("The winner by knockout" + in_ + ", " + winner + "!"); break;
                case Method.TKO:
                    lines.Add(r.Towel ? "The corner has thrown in the towel." : r.OnCuts ? "The doctor has stopped the fight on cuts" + in_ + "." : "The referee stops the contest" + in_ + ".");
                    lines.Add("The winner by technical knockout, " + winner + "!"); break;
                default:
                    var read = r.Cards.Select(c => c[0] == c[1] ? c[0] + " all" : System.Math.Max(c[0], c[1]) + " to " + System.Math.Min(c[0], c[1]) + ", " + names[c[0] > c[1] ? 0 : 1]).ToList();
                    if (read.Count > 0) lines.Add("We go to the scorecards. " + (read.Count == 3 && read.Distinct().Count() == 1 ? "All three judges score it " + read[0] : string.Join(". ", read)) + ".");
                    lines.Add(winner == null ? "This contest is a draw!" : "The winner by " + (r.Method == Method.SD ? "split" : r.Method == Method.MD ? "majority" : "unanimous") + " decision, " + winner + "!");
                    break;
            }
            if (b.Belt != null)
            {
                if (winner == null || r.Winner == b.Holder) lines.Add(names[b.Holder] + " is still the " + b.Belt + " champion!");
                else lines.Add("And we have a new " + b.Belt + " champion of the world, " + winner + "!");
            }
            return lines;
        }
    }
}
