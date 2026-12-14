using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Pugnora.Career
{
    [Serializable]
    public sealed class SaveData
    {
        public const int Current = 2;
        public int version = Current;
        public CareerProfile profile; public List<DivisionData> world; public string message;

        public static SaveData From(CareerGame g) => new SaveData { profile = g.P, world = g.World.Export(), message = g.Message };

        public CareerGame ToGame()
        {
            var w = new World(world, profile.Month * 131 + profile.Wins);
            var me = w.Get(profile.Gender, profile.Class).Roster.Find(b => b.IsPlayer);
            return new CareerGame { P = profile, World = w, Me = me, Message = message };
        }
    }

    public static class SaveSystem
    {
        public static string PathFor(string dir) => Path.Combine(dir, "career.json");

        /// Write to a temp file first so a kill mid-write cannot destroy the career.
        public static void Save(string dir, CareerGame g)
        {
            Directory.CreateDirectory(dir); var f = PathFor(dir); var tmp = f + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(SaveData.From(g)));
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
        }

        public static CareerGame Load(string dir)
        {
            var f = PathFor(dir); if (!File.Exists(f)) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(f));
                return d != null && d.version == SaveData.Current ? d.ToGame() : null;
            }
            catch (Exception e) { Debug.LogWarning("Save unreadable: " + e.Message); return null; }
        }

        public static void Delete(string dir) { var f = PathFor(dir); if (File.Exists(f)) File.Delete(f); }
    }
}
