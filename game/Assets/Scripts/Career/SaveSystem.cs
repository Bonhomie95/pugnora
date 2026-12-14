using System;
using System.IO;
using UnityEngine;
using Pugnora.Sim;

namespace Pugnora.Career
{
    [Serializable]
    public sealed class SaveData
    {
        public int version = 1;
        public string name, owned, belts; public int gender, cls, style;
        public float age, fatigue, damage; public float[] stats; public int[] idle;
        public long money; public int gems, fame, wins, losses, kos, week, gym, injured;
        public int worldSeed, worldWeeks, playerPoints, skin, trunks;

        public static SaveData From(CareerProfile p, World w, Boxer me)
        {
            var d = new SaveData
            {
                name = p.Name, gender = (int)p.Gender, cls = (int)p.Class, style = (int)p.Stats.Style, age = p.Age, fatigue = p.Fatigue, damage = p.Damage,
                stats = new float[7], idle = (int[])p.Idle.Clone(), money = p.Money, gems = p.Gems, fame = p.Fame, wins = p.Wins, losses = p.Losses, kos = p.Kos,
                week = p.Week, gym = p.GymLevel, injured = p.InjuredWeeks, owned = string.Join(",", p.Owned), belts = string.Join(",", p.Belts),
                worldSeed = w.Seed, worldWeeks = w.Weeks, playerPoints = me.Points, skin = p.Skin, trunks = p.Trunks
            };
            for (int i = 0; i < 7; i++) d.stats[i] = AttrUtil.Get(p.Stats, (Attr)i);
            return d;
        }

        /// World is rebuilt from its seed (approximate: AI results before the player joined replay, player bouts do not).
        public CareerProfile ToProfile(out World world, out Boxer me)
        {
            var p = new CareerProfile
            {
                Name = name, Gender = (Gender)gender, Class = (WeightClass)cls, Age = age, Fatigue = fatigue, Damage = damage, Money = money, Gems = gems, Fame = fame,
                Wins = wins, Losses = losses, Kos = kos, Week = week, GymLevel = gym, InjuredWeeks = injured, Skin = skin, Trunks = trunks
            };
            p.Stats = new FighterStats { Style = (Style)style };
            for (int i = 0; i < 7; i++) AttrUtil.Set(p.Stats, (Attr)i, stats[i]);
            Array.Copy(idle, p.Idle, Math.Min(idle.Length, 7));
            if (!string.IsNullOrEmpty(owned)) foreach (var s in owned.Split(',')) p.Owned.Add(s);
            if (!string.IsNullOrEmpty(belts)) foreach (var s in belts.Split(',')) p.Belts.Add(s);
            world = new World(worldSeed); for (int i = 0; i < worldWeeks; i++) world.Week();
            me = world.AddPlayer(p); me.Points = playerPoints; return p;
        }
    }

    public static class SaveSystem
    {
        public static string PathFor(string dir) => System.IO.Path.Combine(dir, "career.json");
        public static void Save(string dir, SaveData d) { Directory.CreateDirectory(dir); File.WriteAllText(PathFor(dir), JsonUtility.ToJson(d)); }
        public static SaveData Load(string dir)
        {
            var f = PathFor(dir); if (!File.Exists(f)) return null;
            try { return JsonUtility.FromJson<SaveData>(File.ReadAllText(f)); } catch { return null; }
        }
        public static void Delete(string dir) { var f = PathFor(dir); if (File.Exists(f)) File.Delete(f); }
    }
}
