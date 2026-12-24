using System;
using System.Collections.Generic;
using System.Linq;
using Pugnora.Sim;

namespace Pugnora.Career
{
    public enum Rarity { Common, Rare, Epic, Legendary }
    public enum Goal { Play, Win, Land, Knockdown, Stoppage, Bow, Daily, Upright }

    /// One thing a pack can hold: kit for the club boxer, or the card of one of the game's legends.
    public sealed class Collectible
    {
        public string Id, Name, Note; public Rarity Rarity;
        public int Kind, Value;                    // 0 trunks (Value: colour), 1 gloves (Value: glove style), 2 legend (Value: weight class)
        public bool Female; public Style Style;    // legends only
        public Boxer Fighter;                      // a legend you own can be picked in Exhibition, among their own class and gender only
    }

    public sealed class Mission { public Goal Goal; public int Count, Coins; public string Text; }

    /// What one finished fight counts towards.
    public struct Tally { public bool Won, Stoppage, Daily, Sparring; public int Landed, Knockdowns, Bows, TimesDown; }

    public sealed class Pull { public Collectible Item; public bool New; public int Coins; }

    /// What a player earns outside any one fight or career: the Fight Week card and its streak, three missions a day, packs and the album.
    /// The rules are all here and the screens only call them. Plain fields, so it saves inside the club record. Coins live in the club
    /// record too: methods here hand back what to add. Packs are never sold for money or for anything money buys: they come from playing,
    /// from earned coins and (once ads are in) from a rewarded ad, so no store counts them as loot boxes. The odds are shown all the same.
    [Serializable]
    public sealed class Rewards
    {
        public long Floor;                      // the latest moment this save has seen: a clock set back stands still until it catches up
        public int Day = -1;                    // the day the daily fields below belong to
        public int CardDay = -1, CardStep, Streak, BestStreak, Freezes = 2;
        public int[] Progress = new int[3]; public bool[] Paid = new bool[3]; public bool AllPaid;
        public int Packs, BigPacks, FreePackDay = -1, CoinPacks, Opened, SinceRare, SinceEpic;
        public long AdPackAt; public int AdPacks, AdsToday, DoublesToday;
        public List<string> Owned = new List<string>(); public int Pages;
        public int Trunks = 1, Gloves;          // what the club boxer wears: blue trunks and matching gloves to start
        [NonSerialized] public bool ClockBehind;   // the device clock reads well before a moment this save has already seen
        [NonSerialized] Mission[] today; [NonSerialized] int todayOf = -1;

        /// A save from an older build, or a damaged one, comes back whole.
        public void Mend()
        {
            if (Progress == null || Progress.Length != 3) Progress = new int[3];
            if (Paid == null || Paid.Length != 3) Paid = new bool[3];
            if (Owned == null) Owned = new List<string>();
        }

        // ---------------------------------------------------------------- days
        /// Call on every screen that shows any of this, and before a fight is counted. Moves the record to today: the day turns at four
        /// in the morning, local time, and only ever forwards, so neither a clock set back nor a change of time zone opens a day twice.
        public int Tick(DateTime utc, TimeSpan offset)
        {
            ClockBehind = utc.Ticks < Floor - TimeSpan.TicksPerHour * 2;
            if (utc.Ticks > Floor) Floor = utc.Ticks;
            int now = (int)((Floor + offset.Ticks - TimeSpan.TicksPerHour * 4) / TimeSpan.TicksPerDay);
            if (now > Day) { Day = now; Progress = new int[3]; Paid = new bool[3]; AllPaid = false; AdsToday = DoublesToday = CoinPacks = AdPacks = 0; }
            return Day;
        }

        // ---------------------------------------------------------------- Fight Week
        /// Coins, packs, and whether the pack is the big one, for each of the seven steps.
        public static readonly (int coins, int packs, bool big)[] Week = { (60, 0, false), (0, 1, false), (100, 0, false), (0, 1, false), (150, 0, false), (0, 1, false), (250, 1, true) };
        public bool CardReady => CardDay != Day;
        /// How long until the next day of rewards begins.
        public TimeSpan DayLeft(TimeSpan offset) => new TimeSpan(Math.Max(0, (Day + 1L) * TimeSpan.TicksPerDay - (Floor + offset.Ticks - TimeSpan.TicksPerHour * 4)));
        int Missed => CardDay < 0 ? 0 : Math.Max(0, Day - CardDay - 1);
        /// The streak as it stands today: what the next claim builds on.
        public int Standing => Missed > Freezes ? 0 : Streak;

        /// Take today's step; returns the coins to add. A missed day spends a freeze if one is left; otherwise the streak starts again.
        /// The card itself never goes backwards: it is the streak that is at stake.
        public int ClaimCard()
        {
            if (!CardReady) return 0;
            if (Missed > Freezes) Streak = 0; else Freezes -= Missed;
            Streak++; BestStreak = Math.Max(BestStreak, Streak); CardDay = Day;
            var step = Week[CardStep++ % 7];
            if (step.big) BigPacks += step.packs; else Packs += step.packs;
            if (Streak % 7 == 0 && Freezes < 2) Freezes++;   // a week kept earns one back
            return step.coins;
        }

        // ---------------------------------------------------------------- missions
        public static readonly Mission[] Pool =
        {
            new Mission { Goal = Goal.Play, Count = 3, Coins = 40, Text = "Fight three times" },
            new Mission { Goal = Goal.Win, Count = 1, Coins = 40, Text = "Win a fight" },
            new Mission { Goal = Goal.Win, Count = 2, Coins = 70, Text = "Win two fights" },
            new Mission { Goal = Goal.Land, Count = 60, Coins = 50, Text = "Land 60 punches" },
            new Mission { Goal = Goal.Land, Count = 120, Coins = 80, Text = "Land 120 punches" },
            new Mission { Goal = Goal.Knockdown, Count = 1, Coins = 50, Text = "Score a knockdown" },
            new Mission { Goal = Goal.Stoppage, Count = 1, Coins = 60, Text = "Win inside the distance" },
            new Mission { Goal = Goal.Bow, Count = 1, Coins = 40, Text = "Get away with a taunt" },
            new Mission { Goal = Goal.Daily, Count = 1, Coins = 50, Text = "Win the Daily Challenge" },
            new Mission { Goal = Goal.Upright, Count = 1, Coins = 50, Text = "Win without going down" },
        };

        /// Today's three, the same for everyone on the same day and never two alike.
        public Mission[] Today()
        {
            if (today != null && todayOf == Day) return today;
            var dice = new Random(Day * 7919 + 17);
            todayOf = Day;
            return today = Pool.OrderBy(m => dice.Next()).GroupBy(m => m.Goal).Select(g => g.First()).Take(3).ToArray();
        }

        public void Fought(Tally t)
        {
            var today = Today();
            for (int i = 0; i < 3; i++)
            {
                var m = today[i]; int add;
                switch (m.Goal)
                {
                    case Goal.Play: add = 1; break;
                    case Goal.Win: add = t.Won && !t.Sparring ? 1 : 0; break;
                    case Goal.Land: add = t.Landed; break;
                    case Goal.Knockdown: add = t.Knockdowns; break;
                    case Goal.Stoppage: add = t.Won && t.Stoppage && !t.Sparring ? 1 : 0; break;
                    case Goal.Bow: add = t.Bows; break;
                    case Goal.Daily: add = t.Won && t.Daily ? 1 : 0; break;
                    default: add = t.Won && !t.Sparring && t.TimesDown == 0 ? 1 : 0; break;
                }
                Progress[i] = Math.Min(m.Count, Progress[i] + add);
            }
        }

        public bool Done(int i) => Progress[i] >= Today()[i].Count;
        /// Coins for a finished mission; the third one paid adds a pack.
        public int ClaimMission(int i)
        {
            if (Paid[i] || !Done(i)) return 0;
            Paid[i] = true;
            if (!AllPaid && Paid[0] && Paid[1] && Paid[2]) { AllPaid = true; Packs++; }
            return Today()[i].Coins;
        }

        /// How many things are waiting to be collected: the badge on the home screen.
        public int Waiting => (CardReady ? 1 : 0) + (FreePackReady ? 1 : 0) + Packs + BigPacks + Enumerable.Range(0, 3).Count(i => !Paid[i] && Done(i));

        // ---------------------------------------------------------------- packs
        public const int CoinPackPrice = 300, CoinPacksADay = 3, AdsADay = 10, DoublesADay = 3;
        public static readonly float[] Odds = { 0.70f, 0.24f, 0.05f, 0.01f };
        public static readonly int[] DuplicateCoins = { 15, 40, 120, 400 };
        public const string OddsText = "A pack holds 2 cards and 20 to 40 coins; a Fight Week pack holds 3 cards, one of them Rare or better.\nEach card: Common 70%, Rare 24%, Epic 5%, Legendary 1%. Every 5th pack holds a Rare or better, every 20th an Epic or better.\nA card you already own pays coins instead: 15, 40, 120 or 400 by rarity. Every six cards fill an album page: 200 coins.";
        public bool FreePackReady => FreePackDay != Day;
        public void TakeFreePack() { if (FreePackReady) { FreePackDay = Day; Packs++; } }
        public bool BuyPack(ref int coins)
        {
            if (CoinPacks >= CoinPacksADay || coins < CoinPackPrice) return false;
            coins -= CoinPackPrice; CoinPacks++; Packs++; return true;
        }

        /// Open one waiting pack: two cards, or three with a Rare or better in the big one. Returns the coins to add (duplicates, a few loose coins, album pages).
        public int Open(Random dice, List<Pull> into)
        {
            bool big = BigPacks > 0;
            if (!big && Packs <= 0) return 0;
            if (big) BigPacks--; else Packs--;
            Opened++; SinceRare++; SinceEpic++;
            int coins = 20 + dice.Next(21);
            for (int i = 0, n = big ? 3 : 2; i < n; i++)
            {
                double roll = dice.NextDouble();
                var rarity = roll < Odds[3] ? Rarity.Legendary : roll < Odds[3] + Odds[2] ? Rarity.Epic : roll < Odds[3] + Odds[2] + Odds[1] ? Rarity.Rare : Rarity.Common;
                if (i == 0 && rarity < Rarity.Epic && SinceEpic >= 20) rarity = Rarity.Epic;
                if (i == 0 && rarity < Rarity.Rare && (big || SinceRare >= 5)) rarity = Rarity.Rare;
                if (rarity >= Rarity.Rare) SinceRare = 0;
                if (rarity >= Rarity.Epic) SinceEpic = 0;
                var shelf = Catalogue.Where(c => c.Rarity == rarity).ToList(); var item = shelf[dice.Next(shelf.Count)];
                bool fresh = !Owned.Contains(item.Id);
                if (fresh) Owned.Add(item.Id); else coins += DuplicateCoins[(int)rarity];
                into.Add(new Pull { Item = item, New = fresh, Coins = fresh ? 0 : DuplicateCoins[(int)rarity] });
            }
            int pages = Owned.Count / 6 - Pages;   // every six cards fill an album page
            if (pages > 0) { Pages += pages; coins += pages * 200; }
            return coins;
        }

        // ---------------------------------------------------------------- rewarded ads (the caps; showing them is the game's side)
        public bool CanWatch => AdsToday < AdsADay;
        public bool CanDouble => CanWatch && DoublesToday < DoublesADay;
        /// A purse doubled by an ad: counts against both caps.
        public void Doubled() { AdsToday++; DoublesToday++; }
        /// The ad pack: one every four hours, three a day at most. The wait runs on the latest moment this save has seen, so setting the clock back gains nothing.
        public const int AdPacksADay = 3;
        public bool AdPackReady => CanWatch && AdPacks < AdPacksADay && Floor >= AdPackAt;
        public TimeSpan AdPackWait => new TimeSpan(Math.Max(0, AdPackAt - Floor));
        public void TakeAdPack() { if (!AdPackReady) return; Packs++; AdPacks++; AdsToday++; AdPackAt = Floor + TimeSpan.TicksPerHour * 4; }

        // ---------------------------------------------------------------- the album
        public bool Has(string id) => Owned.Contains(id);
        /// Wear a kit card you own. Trunks swap back to the club's blue and gloves to matching when the card worn is tapped again.
        public void Wear(Collectible c)
        {
            if (!Has(c.Id)) return;
            if (c.Kind == 0) Trunks = Trunks == c.Value ? 1 : c.Value; else if (c.Kind == 1) Gloves = Gloves == c.Value ? 0 : c.Value;
        }
        public bool Wearing(Collectible c) => c.Kind == 0 ? Trunks == c.Value : c.Kind == 1 && Gloves == c.Value;

        /// The legends in this album who box in one class, men or women, never both.
        public IEnumerable<Boxer> Legends(int weightClass, bool female)
        {
            foreach (var c in Catalogue) if (c.Kind == 2 && c.Value == weightClass && c.Female == female && Has(c.Id)) yield return c.Fighter;
        }
        public static readonly float[] LegendRating = { 84, 87, 90, 94 };   // the best of the ranked boxers is about 82
        public static bool IsLegend(Boxer b) { foreach (var c in Catalogue) if (c.Fighter == b) return true; return false; }

        static Collectible Kit(string id, string name, Rarity r, int kind, int value) => new Collectible { Id = id, Name = name, Rarity = r, Kind = kind, Value = value };
        static Collectible Legend(string name, string note, Rarity r, int weightClass, Style s, bool female = false) =>
            new Collectible
            {
                Id = "legend_" + name.ToLowerInvariant().Replace(' ', '_'), Name = name, Note = note, Rarity = r, Kind = 2, Value = weightClass, Style = s, Female = female,
                Fighter = new Boxer { Name = name, Rating = LegendRating[(int)r], Style = s, Wins = 28 + 6 * (int)r + name.Length % 5, Losses = 3 - (int)r + name.Length % 2 }
            };

        /// Twenty-four cards: nine pieces of kit and fifteen legends of the game's own world.
        public static readonly Collectible[] Catalogue =
        {
            Kit("trunks_red", "Red trunks", Rarity.Common, 0, 0), Kit("trunks_green", "Green trunks", Rarity.Common, 0, 2),
            Kit("trunks_purple", "Purple trunks", Rarity.Common, 0, 4), Kit("trunks_orange", "Orange trunks", Rarity.Common, 0, 7),
            Kit("trunks_white", "White trunks", Rarity.Rare, 0, 5), Kit("trunks_black", "Black trunks", Rarity.Rare, 0, 6),
            Kit("trunks_gold", "Gold trunks", Rarity.Epic, 0, 3),
            Kit("gloves_black", "Black gloves", Rarity.Rare, 1, 2), Kit("gloves_gold", "Gold gloves", Rarity.Legendary, 1, 3),
            Legend("Teo Halvorsen", "Flyweight who never took a backward step", Rarity.Common, 0, Style.Swarmer),
            Legend("Nasir Quiroga", "Bantamweight with a jab like a metronome", Rarity.Common, 1, Style.Boxer),
            Legend("Mira Tanabe", "Featherweight counter-puncher, cool under fire", Rarity.Common, 2, Style.Counter, true),
            Legend("Jonas Brandt", "Lightweight banger from the old gyms", Rarity.Common, 3, Style.Puncher),
            Legend("Lena Ferreira", "Welterweight who boxed on her toes all night", Rarity.Common, 4, Style.Boxer, true),
            Legend("Kofi Stroud", "Middleweight pressure, round after round", Rarity.Common, 5, Style.Swarmer),
            Legend("Ravi Dellmar", "Cruiserweight with a granite chin", Rarity.Common, 7, Style.Puncher),
            Legend("Zuri Okoye", "Unified lightweight champion", Rarity.Rare, 3, Style.Boxer, true),
            Legend("Dante Marchetti", "Three-time welterweight champion", Rarity.Rare, 4, Style.Counter),
            Legend("Ilya Nakamura", "Middleweight champion who was never down", Rarity.Rare, 5, Style.Boxer),
            Legend("Baako Mbeki", "Light heavyweight champion, twenty knockouts", Rarity.Rare, 6, Style.Puncher),
            Legend("Vera Adara", "Featherweight champion, ten defences", Rarity.Rare, 2, Style.Swarmer, true),
            Legend("Mateo Rin", "Undefeated in two divisions", Rarity.Epic, 4, Style.Boxer),
            Legend("Sorara Quill", "The best pound for pound of her time", Rarity.Epic, 3, Style.Counter, true),
            Legend("Arlon Kessler", "Heavyweight champion of the world, never beaten", Rarity.Legendary, 8, Style.Boxer),
        };
    }
}
