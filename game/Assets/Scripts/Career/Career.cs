using System;
using System.Collections.Generic;
using Pugnora.Sim;

namespace Pugnora.Career
{
    public enum Gender { Male, Female }
    public enum WeightClass { Flyweight, Bantamweight, Featherweight, Lightweight, Welterweight, Middleweight, LightHeavyweight, Cruiserweight, Heavyweight }
    public enum Attr { Power, Speed, Stamina, Chin, Defense, Technique, Heart }

    public static class AttrUtil
    {
        public static float Get(FighterStats s, Attr a) => a == Attr.Power ? s.Power : a == Attr.Speed ? s.Speed : a == Attr.Stamina ? s.Stamina : a == Attr.Chin ? s.Chin : a == Attr.Defense ? s.Defense : a == Attr.Technique ? s.Technique : s.Heart;
        public static void Set(FighterStats s, Attr a, float v)
        {
            v = Math.Max(15f, Math.Min(100f, v));
            switch (a) { case Attr.Power: s.Power = v; break; case Attr.Speed: s.Speed = v; break; case Attr.Stamina: s.Stamina = v; break; case Attr.Chin: s.Chin = v; break; case Attr.Defense: s.Defense = v; break; case Attr.Technique: s.Technique = v; break; default: s.Heart = v; break; }
        }
    }

    [Serializable]
    public sealed class CareerProfile
    {
        public string Name = "Rookie"; public Gender Gender; public WeightClass Class = WeightClass.Welterweight;
        public float Age = 16f; public FighterStats Stats = FighterStats.Uniform(34f);
        public long Money = 500; public int Gems; public int Fame; public int Wins, Losses, Draws, Kos;
        public bool Amateur = true; public int AmateurWins, AmateurLosses, Medals;
        public int Month, GymLevel = 1, InjuredMonths, Slots = 3; public float Fatigue, Damage;
        public int Manager, LastDefence, LastTournament = -99, LastWeightMove = -99, TournamentStage, Generation = 1;
        public int[] Idle = new int[7]; public List<string> Owned = new List<string>(); public List<string> Belts = new List<string>(); public List<string> HallOfFame = new List<string>();
        public int Skin, Trunks;
        public int Hair = 2, HairColor, Beard, Face, Eyes;   // appearance (indexes into the game's palettes)
        public int Level => Math.Min(50, 1 + Fame / 25);
    }

    public static class Training
    {
        public const int SlotsPerMonth = 3;

        /// Gains shrink as a stat nears the level ceiling: rising needs fights won (Fame), not only grinding.
        public static float Ceiling(CareerProfile p) => 45f + 1.1f * p.Level;

        public static float Train(CareerProfile p, Attr a, float intensity, bool tiring = true)
        {
            if (p.InjuredMonths > 0) return 0f;
            intensity = Math.Max(0.2f, Math.Min(1f, intensity));
            float cur = AttrUtil.Get(p.Stats, a);
            float ageF = p.Age < 24 ? 1.2f : p.Age < 30 ? 1f : p.Age < 34 ? 0.6f : 0.3f;
            float gym = 1f + 0.08f * (p.GymLevel - 1);
            float wall = cur >= Ceiling(p) ? 0.1f : 1f;
            float gain = 3f * (float)Math.Pow(Math.Max(0f, 1f - cur / 100f), 1.2) * ageF * gym * intensity * wall;
            AttrUtil.Set(p.Stats, a, cur + gain);
            p.Idle[(int)a] = 0; if (tiring) p.Fatigue += intensity * 18f;
            return gain;
        }

        /// A balanced camp: a smaller dose of everything, tiring once.
        public static float Camp(CareerProfile p)
        {
            float total = 0f;
            for (int i = 0; i < 7; i++) total += Train(p, (Attr)i, 0.35f, false);
            if (p.InjuredMonths == 0) p.Fatigue += 18f;
            return total;
        }

        public static void AdvanceMonth(CareerProfile p, Random rng)
        {
            p.Month++; p.Age += 1f / 12f; p.Slots = SlotsPerMonth;
            for (int i = 0; i < 7; i++)
            {
                p.Idle[i]++;
                var a = (Attr)i; float cur = AttrUtil.Get(p.Stats, a);
                if (p.Idle[i] > 3) AttrUtil.Set(p.Stats, a, cur - (0.25f + 0.08f * Math.Min(p.Idle[i] - 3, 8)));
                if (p.Age > 33f && (a == Attr.Speed || a == Attr.Stamina)) AttrUtil.Set(p.Stats, a, AttrUtil.Get(p.Stats, a) - 0.25f);
            }
            float injuryChance = Math.Max(0f, p.Fatigue - 70f) / 250f;
            if (p.InjuredMonths > 0) p.InjuredMonths--;
            else if (rng.NextDouble() < injuryChance) p.InjuredMonths = 1 + rng.Next(3);
            p.Fatigue = Math.Max(0f, p.Fatigue - 35f); p.Damage = Math.Max(0f, p.Damage - 1f);
        }

        public static void ApplyFightDamage(CareerProfile p, float healthLost, int knockdowns)
        {
            p.Damage += healthLost * 0.042f + knockdowns * 1.2f; p.Fatigue += 10f;
            AttrUtil.Set(p.Stats, Attr.Chin, p.Stats.Chin - (healthLost * 0.0014f + knockdowns * 0.22f));
        }

        public static bool ShouldRetire(CareerProfile p) => p.Age >= 38f || p.Damage > 200f;
    }

    public static class Purse
    {
        /// Gross pro purse before the manager's share.
        public static long For(int opponentLevel, int fame, bool win)
        {
            double pay = 400 * Math.Pow(1.12, Math.Max(0, opponentLevel - 1)) * (1 + fame / 250.0);
            return (long)(win ? pay * 1.5 : pay);
        }
    }

    public static class Manager
    {
        public static readonly string[] Names = { "Self-managed", "Honest Manager (+20% purses, 10% cut)", "Shark (+50% purses, 25% cut, may skim)" };
        public static long Take(int manager, long gross, Random rng, out bool skimmed)
        {
            skimmed = false;
            if (manager == 1) return (long)(gross * 1.2 * 0.9);
            if (manager == 2) { skimmed = rng.NextDouble() < 0.12; return (long)(gross * 1.5 * (skimmed ? 0.45 : 0.75)); }
            return gross;
        }
    }

    public static class Sponsors
    {
        static readonly (int level, string name)[] Tiers = { (35, "Aurum Watches"), (22, "Volta Motors"), (12, "Ferro Energy"), (5, "Corner Store Sports") };
        public static string Name(CareerProfile p) { if (p.Amateur) return null; foreach (var t in Tiers) if (p.Level >= t.level) return t.name; return null; }
        public static long Monthly(CareerProfile p) => Name(p) == null ? 0 : (long)p.Level * p.Level * 8;
    }

    public enum Currency { Coins, Gems }
    public enum Category { Gloves, Headgear, Shorts, Trainer, GymUpgrade, Car, House, Charity }
    public enum BuyResult { Ok, LevelTooLow, NotEnough, AlreadyOwned }

    public sealed class Item
    {
        public string Id, Name; public Category Category; public int MinLevel; public long Price; public Currency Currency;
        public Attr? Bonus; public float BonusAmount; public bool Repeatable;
    }

    public static class Shop
    {
        public static readonly List<Item> Catalog = new List<Item>
        {
            new Item{Id="gl_basic",Name="Gym Gloves",Category=Category.Gloves,MinLevel=1,Price=0,Currency=Currency.Coins,Bonus=Attr.Defense,BonusAmount=1},
            new Item{Id="gl_pro",Name="Pro Gloves",Category=Category.Gloves,MinLevel=8,Price=4000,Currency=Currency.Coins,Bonus=Attr.Power,BonusAmount=2},
            new Item{Id="gl_elite",Name="Elite Gloves",Category=Category.Gloves,MinLevel=20,Price=60000,Currency=Currency.Coins,Bonus=Attr.Power,BonusAmount=4},
            new Item{Id="gl_gold",Name="Gold Series Gloves",Category=Category.Gloves,MinLevel=35,Price=900,Currency=Currency.Gems,Bonus=Attr.Power,BonusAmount=6},
            new Item{Id="hd_pro",Name="Pro Headgear",Category=Category.Headgear,MinLevel=5,Price=2500,Currency=Currency.Coins,Bonus=Attr.Chin,BonusAmount=2},
            new Item{Id="hd_elite",Name="Carbon Headgear",Category=Category.Headgear,MinLevel=25,Price=700,Currency=Currency.Gems,Bonus=Attr.Chin,BonusAmount=5},
            new Item{Id="sh_speed",Name="Featherweight Trunks",Category=Category.Shorts,MinLevel=10,Price=6000,Currency=Currency.Coins,Bonus=Attr.Speed,BonusAmount=2},
            new Item{Id="tr_coach",Name="Veteran Trainer",Category=Category.Trainer,MinLevel=12,Price=15000,Currency=Currency.Coins,Bonus=Attr.Technique,BonusAmount=3},
            new Item{Id="gym_up",Name="Gym Upgrade",Category=Category.GymUpgrade,MinLevel=3,Price=8000,Currency=Currency.Coins,Repeatable=true},
            new Item{Id="car_sedan",Name="Sedan",Category=Category.Car,MinLevel=10,Price=40000,Currency=Currency.Coins},
            new Item{Id="car_super",Name="Supercar",Category=Category.Car,MinLevel=30,Price=900000,Currency=Currency.Coins},
            new Item{Id="house_apt",Name="City Apartment",Category=Category.House,MinLevel=15,Price=250000,Currency=Currency.Coins},
            new Item{Id="house_mansion",Name="Mansion",Category=Category.House,MinLevel=40,Price=6000000,Currency=Currency.Coins},
            new Item{Id="charity_youth",Name="Youth Boxing Charity",Category=Category.Charity,MinLevel=6,Price=20000,Currency=Currency.Coins,Repeatable=true},
        };

        public static Item Find(string id) => Catalog.Find(i => i.Id == id);

        public static BuyResult Buy(CareerProfile p, Item it)
        {
            if (!it.Repeatable && p.Owned.Contains(it.Id)) return BuyResult.AlreadyOwned;
            if (p.Level < it.MinLevel) return BuyResult.LevelTooLow;   // skill gate: cannot be bypassed by paying
            if (it.Currency == Currency.Coins) { if (p.Money < it.Price) return BuyResult.NotEnough; p.Money -= it.Price; }
            else { if (p.Gems < it.Price) return BuyResult.NotEnough; p.Gems -= (int)it.Price; }
            if (!p.Owned.Contains(it.Id)) p.Owned.Add(it.Id);
            if (it.Category == Category.GymUpgrade) p.GymLevel++;
            if (it.Category == Category.Charity) p.Fame += 15;
            // repeatables are recorded once
            return BuyResult.Ok;
        }

        /// Total gear bonus, capped by level so money alone cannot outrun skill.
        public static float GearBonus(CareerProfile p, Attr a)
        {
            float sum = 0f;
            foreach (var it in Catalog) if (it.Bonus == a && p.Owned.Contains(it.Id)) sum += it.BonusAmount;
            return Math.Min(sum, 2f + 0.3f * p.Level);
        }

        /// Stats used in a fight: trained stats plus capped gear. Ranked PvP passes ranked=true to ignore gear.
        public static FighterStats EffectiveStats(CareerProfile p, bool ranked)
        {
            var s = new FighterStats { Style = p.Stats.Style };
            foreach (Attr a in Enum.GetValues(typeof(Attr))) AttrUtil.Set(s, a, AttrUtil.Get(p.Stats, a) + (ranked ? 0f : GearBonus(p, a)));
            return s;
        }
    }

    public interface IRewardedAds { bool IsReady { get; } void Show(string placement, Action<bool> onComplete); }

    /// Offline stub: grants the reward immediately. Replace with an AdMob-backed implementation.
    public sealed class NoAds : IRewardedAds { public bool IsReady => false; public void Show(string placement, Action<bool> onComplete) => onComplete(false); }

    public static class Legacy
    {
        public static bool CanRetire(CareerProfile p) => p.Age >= 28f || p.Damage > 100f || p.Fame >= 800;
        public static int CoachGymBonus(CareerProfile p) => 1 + p.Wins / 15;
        public static string Record(CareerProfile p) => p.Name + "  " + p.Wins + "-" + p.Losses + "-" + p.Draws + " (" + p.Kos + " KO), " + p.Belts.Count + " belt(s), age " + (int)p.Age;

        /// Retirement: pass half the wealth and a talent bump to an heir, or stay on as coach of a new prospect with a better gym.
        public static CareerProfile Retire(CareerProfile p, bool coach, Gender gender)
        {
            var n = new CareerProfile
            {
                Name = coach ? "Prospect of " + p.Name.Split(' ')[0] : p.Name.Replace(" Jr.", "") + " Jr.", Gender = gender, Class = p.Class, Skin = p.Skin, Trunks = p.Trunks,
                HairColor = p.HairColor, Face = p.Face, Eyes = p.Eyes, Hair = gender == Gender.Female ? 9 : 2,
                Money = coach ? p.Money : p.Money / 2, Gems = p.Gems, GymLevel = p.GymLevel + (coach ? CoachGymBonus(p) : 0),
                Stats = FighterStats.Uniform(30f + (coach ? 0.1f : 0.18f) * p.Stats.Overall), Generation = p.Generation + 1
            };
            n.Stats.Style = p.Stats.Style; n.HallOfFame.AddRange(p.HallOfFame); n.HallOfFame.Add(Record(p));
            foreach (var id in p.Owned) { var it = Shop.Find(id); if (it != null && (it.Category == Category.Car || it.Category == Category.House)) n.Owned.Add(id); }
            return n;
        }
    }
}
