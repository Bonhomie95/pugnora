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
            string what = Number(rounds) + " rounds" + (b.Class != null ? " of " + b.Class + " boxing" : "");
            lines.Add("Ladies and gentlemen! " + what + "!");
            if (b.Belt != null) lines.Add("For the " + b.Belt + " championship of the world!");
            lines.Add("In the blue corner" + (b.Belt != null && b.Holder == 0 ? ", the champion" : "") + ", " + Name(blue) + "!");
            lines.Add("And in the red corner" + (b.Belt != null && b.Holder == 1 ? ", the champion" : "") + ", " + Name(red) + "!");
            return lines;
        }

        public static string Round(int round, int rounds) =>
            round >= rounds ? "The final round!" : rounds >= 6 && round == rounds / 2 + 1 ? "Round " + Number(round).ToLowerInvariant() + ". We are into the second half!" : "Round " + Number(round).ToLowerInvariant() + "!";

        public static List<string> Result(FightResult r, Billing b, string blue, string red)
        {
            var lines = new List<string>(); var names = new[] { Name(blue), Name(red) };
            string winner = r.Winner < 0 ? null : names[r.Winner];
            string in_ = " in round " + Number(r.Round).ToLowerInvariant();
            switch (r.Method)
            {
                case Method.KO: lines.Add("The winner by knockout" + in_ + ", " + winner + "!"); break;
                case Method.TKO:
                    lines.Add(r.OnCuts ? "The doctor has stopped the fight on cuts" + in_ + "." : "The referee stops the contest" + in_ + ".");
                    lines.Add("The winner by technical knockout, " + winner + "!"); break;
                default:
                    if (r.Cards.Count > 0) lines.Add("We go to the scorecards. " + string.Join(". ", r.Cards.Select(c => c[0] == c[1] ? c[0] + " all" : System.Math.Max(c[0], c[1]) + " to " + System.Math.Min(c[0], c[1]) + ", " + names[c[0] > c[1] ? 0 : 1])) + ".");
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
