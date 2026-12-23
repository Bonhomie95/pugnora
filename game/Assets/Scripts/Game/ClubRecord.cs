using System;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    [Serializable]
    public sealed class ClubRecord
    {
        public int Coins, Wins, Draws, Losses, Stoppages, Cups, LastDaily = -1;
        public int[] Levels = new int[7];
        public bool Female;
        public int Price(int i) => 50 + Levels[i] * 25;
        public bool Buy(int i)
        {
            if ((uint)i >= 7 || Levels[i] >= 5 || Coins < Price(i)) return false;
            Coins -= Price(i);
            Levels[i]++;
            return true;
        }
        public FighterStats Build()
        {
            var stats = FighterStats.Styled(69, Style.Boxer);
            for (int i = 0; i < 7; i++)
                AttrUtil.Set(stats, (Attr)i, AttrUtil.Get(stats, (Attr)i) + Levels[i] * 3);
            return stats;
        }
        public int Record(FightResult r, bool cup = false, int day = -1)
        {
            int reward = 15;
            if (r.Winner == 0)
            {
                Wins++;
                reward = 50;
                if (r.Method == Method.KO || r.Method == Method.TKO) Stoppages++;
                if (cup) { Cups++; reward += 100; }
                if (day >= 0 && day > LastDaily) { LastDaily = day; reward += 75; }
            }
            else if (r.Winner == 1) Losses++;
            else { Draws++; reward = 25; }
            Coins += reward;
            return reward;
        }
    }
}
