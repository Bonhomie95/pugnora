using System;
using System.Collections.Generic;
using System.Linq;
using Pugnora.Sim;

namespace Pugnora.Career
{
    public enum FightKind { Amateur, Tournament, Pro, Title, Defence, Sparring }
    public enum GemBoost { Recover, Heal, ExtraSlot }

    public sealed class Bout
    {
        public FightKind Kind; public Fighter Mine, Foe; public FightConfig Config; public float AiSkill;
        public Boxer Opponent; public string Body; public int OpponentLevel; public WeightClass Class;
    }

    /// All career rules. The UI only calls this; tests play it through headless.
    public sealed class CareerGame
    {
        public CareerProfile P; public World World; public Boxer Me; public string Message = "";

        public static CareerGame New(string name, Gender g, WeightClass c, Style style, int skin, int trunks, int seed)
        {
            var p = new CareerProfile { Name = string.IsNullOrWhiteSpace(name) ? "Kai Mercer" : name.Trim(), Gender = g, Class = c, Skin = skin, Trunks = trunks };
            p.Stats.Style = style; p.Owned.Add("gl_basic");
            var game = new CareerGame { P = p, World = new World(seed) };
            game.Me = game.World.AddPlayer(p);
            game.Message = "You are 16. Win amateur bouts, then turn professional. Train every month or your skills fade.";
            return game;
        }

        public Division Division => World.Get(P.Gender, P.Class);
        public int Rank => Division.Rankings.ToList().IndexOf(Me) + 1;
        Random Dice(int salt) => new Random(P.Month * 1009 + P.Wins * 31 + P.Losses * 7 + P.AmateurWins * 3 + salt);

        // ---- training and time ----
        public bool CanTrain => P.Slots > 0 && P.InjuredMonths == 0;

        public void Train(Attr a)
        {
            if (!CanTrain) return;
            float before = AttrUtil.Get(P.Stats, a), g = Training.Train(P, a, 1f); P.Slots--;
            Message = "+" + g.ToString("0.00") + " " + a + (before >= Training.Ceiling(P) ? " (at your level's limit: win fights to raise it)" : "");
        }

        public void Camp() { if (!CanTrain) return; float g = Training.Camp(P); P.Slots--; Message = "Balanced camp: +" + g.ToString("0.0") + " across all skills."; }

        public void NextMonth()
        {
            Training.AdvanceMonth(P, Dice(1));
            World.Month(); Me.Rating = P.Stats.Overall;
            long sponsor = Sponsors.Monthly(P); P.Money += sponsor;
            var note = sponsor > 0 ? Sponsors.Name(P) + " paid $" + sponsor.ToString("N0") + ". " : "";
            if (P.Belts.Count > 0 && P.Month - P.LastDefence > 12)
            {
                foreach (var body in P.Belts) World.Vacate(Division, body);
                P.Belts.Clear(); note += "You were stripped of your title for not defending it. ";
            }
            if (P.InjuredMonths > 0) note += "Injured: " + P.InjuredMonths + " month(s) out. ";
            if (Training.ShouldRetire(P)) note += "Your body says it is time to retire. ";
            Message = note.Length > 0 ? note : "A month passes.";
        }

        // ---- fighting ----
        public bool CanFight(FightKind k, out string why)
        {
            why = null;
            if (P.InjuredMonths > 0) why = "Injured";
            else if (Training.ShouldRetire(P) && k != FightKind.Sparring) why = "Time to retire";
            else if (P.TournamentStage > 0 && k != FightKind.Tournament) why = "Finish the tournament first";
            else switch (k)
            {
                case FightKind.Sparring: if (P.Slots <= 0) why = "No training slots left"; break;
                case FightKind.Amateur: if (!P.Amateur) why = "You are a professional"; break;
                case FightKind.Tournament:
                    if (!P.Amateur) why = "Amateurs only";
                    else if (P.TournamentStage == 0 && P.AmateurWins < 2) why = "Win 2 amateur bouts first";
                    else if (P.TournamentStage == 0 && P.Month - P.LastTournament < 6) why = "Next tournament in " + (6 - (P.Month - P.LastTournament)) + " month(s)";
                    break;
                case FightKind.Pro: if (P.Amateur) why = "Turn professional first"; break;
                case FightKind.Title:
                    if (P.Amateur) why = "Turn professional first";
                    else if (P.Belts.Count >= World.Bodies.Length) why = "You hold every belt";
                    else if (Rank > 5) why = "Reach the top 5 (you are #" + Rank + ")";
                    break;
                case FightKind.Defence: if (P.Belts.Count == 0) why = "You hold no title"; break;
            }
            return why == null;
        }

        public bool CanTurnPro => P.Amateur && P.TournamentStage == 0 && (P.AmateurWins >= 5 || P.Age >= 19f);

        public void TurnPro()
        {
            if (!CanTurnPro) return;
            P.Amateur = false; P.Gems += 20; P.Fame += 10; Me.Points = 0;
            Message = "You are a professional! You start at the bottom of the rankings. (+20 gems)";
        }

        /// adaptive: opponent skill suggested by how well the person plays, or negative to ignore.
        public Bout Start(FightKind k, float adaptive = -1f)
        {
            if (!CanFight(k, out var why)) { Message = why; return null; }
            var rng = Dice((int)k * 17 + P.TournamentStage);
            var b = new Bout { Kind = k, Class = P.Class, Mine = new Fighter { Name = P.Name.ToUpper(), Stats = Shop.EffectiveStats(P, false) } };
            var d = Division; float rating; Style style = (Style)rng.Next(4); string name;
            int rounds = 3; float secs = 60f;
            switch (k)
            {
                case FightKind.Sparring:
                    rating = P.Stats.Overall + 1f; name = "Sparring Partner"; rounds = 2; break;
                case FightKind.Amateur:
                    rating = Math.Min(46f, 30f + 1.6f * P.AmateurWins) + (float)rng.NextDouble() * 4f - 2f; name = World.NameFor(rng, P.Gender); break;
                case FightKind.Tournament:
                    rating = Math.Min(52f, 32f + 1.4f * P.AmateurWins + 2.5f * Math.Max(1, P.TournamentStage)); name = World.NameFor(rng, P.Gender); break;
                case FightKind.Pro:
                    b.Opponent = World.PickOpponent(d, Me); rounds = P.Level < 8 ? 4 : P.Level < 18 ? 6 : 8; secs = 75f;
                    rating = b.Opponent.Rating; name = b.Opponent.Name; style = b.Opponent.Style; break;
                case FightKind.Title:
                    b.Body = World.Bodies.First(x => !P.Belts.Contains(x)); b.Opponent = d.Belts[b.Body]; rounds = 12; secs = 75f;
                    rating = b.Opponent.Rating; name = b.Opponent.Name; style = b.Opponent.Style; break;
                default:
                    b.Body = P.Belts[rng.Next(P.Belts.Count)]; b.Opponent = d.Rankings.First(x => x != Me && !d.Belts.ContainsValue(x)); rounds = 12; secs = 75f;
                    rating = b.Opponent.Rating; name = b.Opponent.Name; style = b.Opponent.Style; break;
            }
            rating = Math.Max(28f, Math.Min(96f, rating));
            b.Foe = new Fighter { Name = name.ToUpper(), Stats = FighterStats.Styled(rating, style) };
            b.OpponentLevel = Math.Max(1, (int)((rating - 38f) / 1.3f) + 1);
            float skill = Math.Max(0.05f, Math.Min(0.9f, (rating - 34f) / 68f));
            b.AiSkill = adaptive < 0 ? skill : skill * 0.65f + adaptive * 0.35f;
            b.Config = new FightConfig { Rounds = rounds, RoundSeconds = secs, Seed = rng.Next(1, int.MaxValue) };
            return b;
        }

        /// Apply the outcome. winner: 0 player, 1 opponent, -1 draw.
        public void Finish(Bout b, int winner, Method method, float healthLost, int knockdowns, int landed, int thrown)
        {
            bool won = winner == 0, ko = won && (method == Method.KO || method == Method.TKO);
            if (b.Kind == FightKind.Sparring)
            {
                P.Slots = Math.Max(0, P.Slots - 1);
                float acc = thrown > 0 ? (float)landed / thrown : 0f;
                float g = Training.Train(P, Attr.Technique, 0.5f + acc) + Training.Train(P, Attr.Defense, 0.6f, false);
                Message = "Sparring done: technique and defence +" + g.ToString("0.00") + ". No record, no purse.";
                return;
            }
            if (b.Kind == FightKind.Tournament && P.TournamentStage == 0) { P.TournamentStage = 1; P.LastTournament = P.Month; }
            Training.ApplyFightDamage(P, healthLost, knockdowns);
            var rng = Dice(99);
            if (ko && P.Kos == 0) P.Gems += 10;
            if (b.Kind == FightKind.Amateur || b.Kind == FightKind.Tournament)
            {
                if (won) { P.AmateurWins++; P.Fame += 14; P.Money += 250; if (ko) P.Kos++; }
                else { if (winner == 1) P.AmateurLosses++; P.Money += 100; }
                Message = won ? "Amateur win by " + method + "." : winner == 1 ? "Beaten by " + method + ". Train and come back." : "Draw.";
                if (b.Kind == FightKind.Tournament)
                {
                    if (won && P.TournamentStage < 3) { P.TournamentStage++; Message += P.TournamentStage == 2 ? " On to the semi-final." : " On to the final!"; return; }
                    if (won) { P.Medals++; P.Gems += 50; P.Fame += 30; P.Money += 1500; Message = "Tournament champion! Gold medal, $1,500 and 50 gems."; }
                    else Message += " You are out of the tournament.";
                    P.TournamentStage = 0;
                }
                var result = Message; Month(); Message = result + (P.InjuredMonths > 0 ? " You picked up an injury." : "");
                return;
            }

            var d = Division;
            long gross = Purse.For(b.OpponentLevel, P.Fame, won) * (b.Kind == FightKind.Title ? 4 : b.Kind == FightKind.Defence ? 3 : 1);
            long take = Manager.Take(P.Manager, gross, rng, out bool skimmed); P.Money += take;
            string head;
            if (won)
            {
                P.Wins++; if (ko) P.Kos++; P.Fame += 10 + b.OpponentLevel / 3 + (b.Kind == FightKind.Title ? 40 : b.Kind == FightKind.Defence ? 25 : 0);
                World.Result(d, Me, b.Opponent);
                if (b.Kind == FightKind.Title)
                {
                    d.Belts[b.Body] = Me; P.Belts.Add(b.Body); P.Gems += 100; P.LastDefence = P.Month; Me.Points = Math.Max(Me.Points, b.Opponent.Points + 10);
                    head = "NEW " + World.Short(b.Body).ToUpper() + " CHAMPION! (+100 gems)";
                }
                else if (b.Kind == FightKind.Defence) { P.LastDefence = P.Month; P.Gems += 40; head = "Title defended! (+40 gems)"; }
                else head = "Win by " + method + ".";
            }
            else if (winner == 1)
            {
                P.Losses++; World.Result(d, b.Opponent, Me);
                if (b.Kind == FightKind.Defence) { d.Belts[b.Body] = b.Opponent; P.Belts.Remove(b.Body); head = "You lost your " + World.Short(b.Body) + " title."; }
                else head = "Defeat by " + method + ".";
            }
            else { P.Draws++; if (b.Kind == FightKind.Defence) P.LastDefence = P.Month; head = "Draw."; }
            var msg = head + " Purse $" + take.ToString("N0") + (skimmed ? " (your manager skimmed it!)" : "") + ".";
            // a pro bout is a three-month cycle: recovery and a maintenance camp run by your trainer, then your own camp
            for (int i = 0; i < 2; i++) { Month(); if (P.Fatigue < 40f) Training.Camp(P); }
            Month(); Message = msg + " " + (Training.ShouldRetire(P) ? "Your body says it is time to retire." : "");

            void Month() => NextMonth();
        }

        // ---- moving weight, retiring, boosts ----
        public bool CanMoveWeight(int dir) => !P.Amateur && P.Level >= 5 && P.TournamentStage == 0 && P.Month - P.LastWeightMove >= 6 && (int)P.Class + dir >= 0 && (int)P.Class + dir <= (int)WeightClass.Heavyweight;

        public void MoveWeight(int dir)
        {
            if (!CanMoveWeight(dir)) return;
            var old = Division;
            foreach (var body in P.Belts) World.Vacate(old, body);
            P.Belts.Clear(); old.Roster.Remove(Me);
            P.Class = (WeightClass)((int)P.Class + dir); P.LastWeightMove = P.Month;
            void Shift(Attr a, float v) => AttrUtil.Set(P.Stats, a, AttrUtil.Get(P.Stats, a) + v);
            Shift(Attr.Power, 2f * dir); Shift(Attr.Chin, dir > 0 ? 1.5f : -1.5f); Shift(Attr.Speed, -1.5f * dir);
            Me = World.AddPlayer(P, Me.Points / 2);
            Message = "You now campaign at " + P.Class + ". Any titles were vacated.";
        }

        public void Retire(bool coach, Gender gender, int seed)
        {
            var n = Legacy.Retire(P, coach, gender);
            foreach (var body in P.Belts) World.Vacate(Division, body);
            Division.Roster.Remove(Me);
            P = n; P.Owned.Add("gl_basic"); Me = World.AddPlayer(P);
            Message = coach ? "You hang up the gloves and take a young prospect under your wing." : "A new generation steps into the gym with your name and half your fortune.";
        }

        public static int Cost(GemBoost g) => g == GemBoost.Recover ? 20 : g == GemBoost.Heal ? 60 : 30;

        public bool Boost(GemBoost g)
        {
            if (P.Gems < Cost(g)) { Message = "Not enough gems."; return false; }
            if (g == GemBoost.Heal && P.InjuredMonths == 0 && P.Damage < 1f) { Message = "Nothing to heal."; return false; }
            P.Gems -= Cost(g);
            if (g == GemBoost.Recover) { P.Fatigue = 0; Message = "Fully rested."; }
            else if (g == GemBoost.Heal) { P.InjuredMonths = 0; P.Damage = Math.Max(0, P.Damage - 40); Message = "Patched up by the best."; }
            else { P.Slots++; Message = "One extra training session this month."; }
            return true;
        }

        public void Buy(Item it)
        {
            var r = Shop.Buy(P, it);
            Message = r == BuyResult.Ok ? "Bought " + it.Name + "." : r == BuyResult.LevelTooLow ? "Reach level " + it.MinLevel + " first." : r == BuyResult.NotEnough ? "Not enough funds." : "Already owned.";
        }
    }
}
