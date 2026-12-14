using System;
using System.Collections.Generic;
using System.Linq;
using Pugnora.Sim;

namespace Pugnora.Career
{
    public sealed class Boxer { public string Name; public float Rating; public int Points, Wins, Losses; public bool IsPlayer; public Style Style; }

    public sealed class Division
    {
        public Gender Gender; public WeightClass Class; public readonly List<Boxer> Roster = new List<Boxer>();
        public readonly Dictionary<string, Boxer> Belts = new Dictionary<string, Boxer>();
        public IEnumerable<Boxer> Rankings => Roster.OrderByDescending(b => b.Points);
    }

    /// Fictional sanctioning bodies; names deliberately unlike real ones.
    public sealed class World
    {
        public static readonly string[] Bodies = { "Atlas Boxing Authority", "Meridian Boxing Union", "Corona Boxing Federation" };
        public readonly List<Division> Divisions = new List<Division>();
        public readonly Random Rng; public readonly int Seed; public int Weeks;
        static readonly string[] A = { "Da", "Ko", "Ma", "Il", "So", "Ra", "Jo", "Le", "Ti", "Ni", "Ve", "Ba", "Mi", "Zu", "Ar" };
        static readonly string[] B = { "nte", "fi", "teo", "ya", "ra", "fa", "nas", "on", "mur", "ko", "lan", "rek", "dro", "wen", "sul" };
        static readonly string[] C = { "Voss", "Adara", "Rin", "Brandt", "Tanabe", "Dellmar", "Okoye", "Marchetti", "Halvorsen", "Quiroga", "Nakamura", "Ferreira", "Stroud", "Mbeki" };

        public World(int seed, int perDivision = 24)
        {
            Rng = new Random(seed); Seed = seed;
            foreach (Gender g in Enum.GetValues(typeof(Gender)))
                foreach (WeightClass c in Enum.GetValues(typeof(WeightClass)))
                {
                    var d = new Division { Gender = g, Class = c };
                    for (int i = 0; i < perDivision; i++)
                        d.Roster.Add(new Boxer { Name = Name(), Rating = 35f + (float)Rng.NextDouble() * 45f, Points = Rng.Next(0, 300), Style = (Style)Rng.Next(4) });
                    foreach (var body in Bodies) d.Belts[body] = d.Rankings.Skip(Array.IndexOf(Bodies, body)).First();
                    Divisions.Add(d);
                }
        }

        string Name() => A[Rng.Next(A.Length)] + B[Rng.Next(B.Length)] + " " + C[Rng.Next(C.Length)];
        public Division Get(Gender g, WeightClass c) => Divisions.First(d => d.Gender == g && d.Class == c);

        public static double WinProb(float ra, float rb) => 1.0 / (1.0 + Math.Exp(-(ra - rb) / 8.0));

        /// One simulated week: every division stages a few fights between near-ranked boxers; belts follow results.
        public void Week()
        {
            Weeks++;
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
                {   // champion defends against the top non-champion
                    var champ = d.Belts[body]; if (champ.IsPlayer) continue;
                    if (Rng.NextDouble() < 0.08)
                    {
                        var challenger = d.Rankings.First(x => x != champ && !d.Belts.ContainsValue(x) || x != champ && Rng.NextDouble() < 0.1);
                        if (challenger.IsPlayer) continue;
                        var w = Rng.NextDouble() < WinProb(champ.Rating, challenger.Rating) ? champ : challenger; var l = w == champ ? challenger : champ;
                        Result(d, w, l); d.Belts[body] = w;
                    }
                }
            }
        }

        public void Result(Division d, Boxer w, Boxer l)
        {
            w.Wins++; l.Losses++; w.Points += 12 + (int)Math.Max(0, (l.Points - w.Points) / 20); l.Points = Math.Max(0, l.Points - 8);
        }

        public Boxer AddPlayer(CareerProfile p)
        {
            var d = Get(p.Gender, p.Class);
            var b = new Boxer { Name = p.Name, Rating = p.Stats.Overall, IsPlayer = true, Points = 0 };
            d.Roster.Add(b); return b;
        }

        /// Opponents near the player's rank, scaled to their rating.
        public Boxer PickOpponent(Division d, Boxer player, int rankOffset)
        {
            var r = d.Rankings.ToList(); int idx = r.IndexOf(player);
            int k = Math.Max(0, Math.Min(r.Count - 1, idx - rankOffset));
            if (r[k] == player) k = Math.Min(r.Count - 1, k + 1);
            return r[k];
        }
    }
}
