using System;
using System.Collections.Generic;
using System.Linq;
using Pugnora.Sim;

namespace Pugnora.Career
{
    [Serializable]
    public sealed class Boxer { public string Name; public float Rating; public int Points, Wins, Losses; public bool IsPlayer; public Style Style; }

    public sealed class Division
    {
        public Gender Gender; public WeightClass Class; public readonly List<Boxer> Roster = new List<Boxer>();
        public readonly Dictionary<string, Boxer> Belts = new Dictionary<string, Boxer>();
        public IEnumerable<Boxer> Rankings => Roster.OrderByDescending(b => b.Points);
    }

    [Serializable] public sealed class DivisionData { public List<Boxer> roster; public int[] belts; }

    /// Fictional sanctioning bodies; names deliberately unlike real ones.
    public sealed class World
    {
        public static readonly string[] Bodies = { "Atlas Boxing Authority", "Meridian Boxing Union", "Corona Boxing Federation" };
        public static string Short(string body) => body.Split(' ')[0];
        public readonly List<Division> Divisions = new List<Division>();
        public readonly Random Rng;
        static readonly string[] A = { "Da", "Ko", "Ma", "Il", "So", "Ra", "Jo", "Le", "Ti", "Ni", "Ve", "Ba", "Mi", "Zu", "Ar" };
        static readonly string[] B = { "nte", "fi", "teo", "ya", "ra", "fa", "nas", "on", "mur", "ko", "lan", "rek", "dro", "wen", "sul" };
        static readonly string[] F = { "na", "ya", "ra", "lia", "ri", "sha", "mi", "la", "nka", "elle", "ssa", "di", "via", "ne", "ta" };   // women's name endings
        static readonly string[] C = { "Voss", "Adara", "Rin", "Brandt", "Tanabe", "Dellmar", "Okoye", "Marchetti", "Halvorsen", "Quiroga", "Nakamura", "Ferreira", "Stroud", "Mbeki" };

        public World(int seed, int perDivision = 24)
        {
            Rng = new Random(seed);
            foreach (Gender g in Enum.GetValues(typeof(Gender)))
                foreach (WeightClass c in Enum.GetValues(typeof(WeightClass)))
                {
                    var d = new Division { Gender = g, Class = c };
                    for (int i = 0; i < perDivision; i++)
                    {   // standing follows ability, so the bottom of the table is where newcomers belong
                        float rating = 40f + 42f * i / (perDivision - 1f) + (float)Rng.NextDouble() * 4f - 2f;
                        d.Roster.Add(new Boxer { Name = Name(g), Rating = rating, Points = 10 + (int)((rating - 38f) * 6f) + Rng.Next(20), Style = (Style)Rng.Next(4) });
                    }
                    var settled = new List<Boxer>();   // the best keep the names they drew; those below make room
                    foreach (var boxer in d.Roster.OrderByDescending(b => b.Rating).ToList()) { boxer.Name = Spread(boxer.Name, settled); settled.Add(boxer); }
                    foreach (var boxer in d.Roster)
                    {
                        int h = 0; foreach (var ch in boxer.Name) h = (h * 31 + ch) & 0x7fffffff;   // a career so far, without disturbing the random sequence
                        boxer.Wins = Math.Max(1, (int)((boxer.Rating - 36f) * 0.55f) + h % 5); boxer.Losses = Math.Max(0, (int)((84f - boxer.Rating) * 0.16f) + h / 7 % 3);
                    }
                    var top = d.Rankings.ToList();
                    for (int i = 0; i < Bodies.Length; i++) d.Belts[Bodies[i]] = top[i];
                    Divisions.Add(d);
                }
        }

        public World(List<DivisionData> data, int seed)
        {
            Rng = new Random(seed); int n = 0;
            foreach (Gender g in Enum.GetValues(typeof(Gender)))
                foreach (WeightClass c in Enum.GetValues(typeof(WeightClass)))
                {
                    var d = new Division { Gender = g, Class = c }; var s = data[n++];
                    d.Roster.AddRange(s.roster);
                    for (int i = 0; i < Bodies.Length; i++) d.Belts[Bodies[i]] = d.Roster[s.belts[i]];
                    Divisions.Add(d);
                }
        }

        public List<DivisionData> Export() => Divisions.Select(d => new DivisionData { roster = d.Roster, belts = Bodies.Select(b => d.Roster.IndexOf(d.Belts[b])).ToArray() }).ToList();

        public string Name(Gender g) => NameFor(Rng, g);
        /// Fourteen families among two dozen boxers bunch up: no more than two of a family in a division, and no two boxers with one name.
        static string Spread(string name, List<Boxer> roster)
        {
            int cut = name.IndexOf(' '); string first = name.Substring(0, cut);
            int Kin(string family) => roster.Count(b => b.Name.EndsWith(" " + family));
            if (Kin(name.Substring(cut + 1)) < 2 && roster.All(b => b.Name != name)) return name;
            return first + " " + C.OrderBy(Kin).First(f => roster.All(b => b.Name != first + " " + f));
        }
        public static string NameFor(Random r, Gender g) => A[r.Next(A.Length)] + (g == Gender.Female ? F[r.Next(F.Length)] : B[r.Next(B.Length)]) + " " + C[r.Next(C.Length)];
        public Division Get(Gender g, WeightClass c) => Divisions.First(d => d.Gender == g && d.Class == c);

        public static double WinProb(float ra, float rb) => 1.0 / (1.0 + Math.Exp(-(ra - rb) / 8.0));

        /// One simulated month: every division stages a few fights between near-ranked boxers; belts follow results.
        public void Month()
        {
            foreach (var d in Divisions)
            {
                var ranked = d.Rankings.ToList();
                for (int n = 0; n < 3; n++)
                {
                    int i = Rng.Next(ranked.Count - 1); int j = Math.Min(ranked.Count - 1, i + 1 + Rng.Next(3));
                    var a = ranked[i]; var b = ranked[j];
                    if (a.IsPlayer || b.IsPlayer) continue;
                    var w = Rng.NextDouble() < WinProb(a.Rating, b.Rating) ? a : b; var l = w == a ? b : a;
                    Result(d, w, l);
                }
                foreach (var body in Bodies)
                {   // champion defends against the best contender
                    var champ = d.Belts[body];
                    if (champ.IsPlayer || Rng.NextDouble() >= 0.1) continue;
                    var challenger = d.Rankings.FirstOrDefault(x => x != champ && !x.IsPlayer && !d.Belts.ContainsValue(x));
                    if (challenger == null) continue;
                    var w = Rng.NextDouble() < WinProb(champ.Rating, challenger.Rating) ? champ : challenger;
                    Result(d, w, w == champ ? challenger : champ); d.Belts[body] = w;
                }
            }
        }

        public void Result(Division d, Boxer w, Boxer l)
        {
            w.Wins++; l.Losses++;
            w.Points += 14 + Math.Max(0, (l.Points - w.Points) / 3); l.Points = Math.Max(0, l.Points - 8);
        }

        /// Hand a belt the player gave up to the best contender.
        public void Vacate(Division d, string body) => d.Belts[body] = d.Rankings.First(x => !x.IsPlayer && !d.Belts.ContainsValue(x));

        public Boxer AddPlayer(CareerProfile p, int points = 0)
        {
            var b = new Boxer { Name = p.Name, Rating = p.Stats.Overall, IsPlayer = true, Points = points };
            Get(p.Gender, p.Class).Roster.Add(b); return b;
        }

        /// A boxer a few places above the player whose level is closest to theirs (slightly better).
        public Boxer PickOpponent(Division d, Boxer player)
        {
            var r = d.Rankings.ToList(); int idx = r.IndexOf(player);
            var above = r.Take(idx).Reverse().Where(b => !d.Belts.ContainsValue(b)).Take(6).ToList();
            if (above.Count == 0) above = r.Where(b => b != player && !d.Belts.ContainsValue(b)).Take(3).ToList();
            return above.OrderBy(b => Math.Abs(b.Rating - (player.Rating - 1f))).First();
        }
    }
}
