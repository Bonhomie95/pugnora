using System.Linq;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public sealed partial class Hud
    {
        CareerProfile career; World world; Boxer me; bool careerFight, titleFight; Boxer careerOpp; string titleBody, msg = "";
        int worldSeed = 1; int slots = 3; string newName = "Kai Mercer"; Gender newGender; WeightClass newClass = WeightClass.Welterweight; bool sparring; Style newStyle = Style.Boxer; int newSkin = 1, newTrunks = 0;
        readonly IRewardedAds ads = new NoAds();

        string SaveDir => Application.persistentDataPath;
        void SaveCareer() { if (career != null && world != null) SaveSystem.Save(SaveDir, SaveData.From(career, world, me)); }
        void LoadCareer() { var d = SaveSystem.Load(SaveDir); if (d != null && d.stats != null && d.stats.Length == 7) { career = d.ToProfile(out world, out me); worldSeed = d.worldSeed; msg = "Career loaded."; } }
        void DeleteCareer() { SaveSystem.Delete(SaveDir); career = null; world = null; me = null; }

        bool B(Rect r, string t, int size = 20) => GUI.Button(r, t, new GUIStyle(btn) { fontSize = size });

        void DrawCareer(float W)
        {
            Box(new Rect(0, 0, W, 720), new Color(0.02f, 0.02f, 0.05f, 0.92f));
            if (state == State.Create) { DrawCreate(W); return; }
            var d = world.Get(career.Gender, career.Class); var rank = d.Rankings.ToList().IndexOf(me) + 1;
            GUI.Label(new Rect(20, 10, W - 40, 40), career.Name + "  •  " + career.Class + " (" + career.Gender + ")", new GUIStyle(mid) { alignment = TextAnchor.MiddleLeft });
            GUI.Label(new Rect(20, 50, W - 40, 28), "Age " + career.Age.ToString("0.0") + "   Week " + career.Week + "   Level " + career.Level + "   Rank #" + rank + "   Record " + career.Wins + "-" + career.Losses + " (" + career.Kos + " KO)   $" + career.Money + "   Gems " + career.Gems + (career.Belts.Count > 0 ? "   Belts: " + string.Join(", ", career.Belts) : ""), new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 15 });
            if (state == State.Hub) DrawHub(W, d, rank);
            else if (state == State.Shop) DrawShop(W);
            else DrawRank(W, d);
            if (state != State.Hub && B(new Rect(W - 160, 660, 140, 48), "BACK")) state = State.Hub;
            if (state == State.Hub && B(new Rect(W - 160, 660, 140, 48), "MENU")) state = State.Menu;
        }

        void DrawCreate(float W)
        {
            GUI.Label(new Rect(0, 30, W, 70), "CREATE FIGHTER", big);
            float x = W / 2 - 260;
            GUI.Label(new Rect(x, 130, 520, 28), "Name", small); newName = GUI.TextField(new Rect(x, 160, 520, 44), newName, 20, new GUIStyle(GUI.skin.textField) { fontSize = 24 });
            GUI.Label(new Rect(x, 215, 520, 28), "Division", small);
            for (int i = 0; i < 2; i++) { if ((int)newGender == i) Box(new Rect(x + i * 265 - 3, 245, 261, 50), Color.yellow); if (B(new Rect(x + i * 265, 248, 255, 44), i == 0 ? "Men" : "Women")) newGender = (Gender)i; }
            GUI.Label(new Rect(x, 305, 520, 28), "Weight class: " + newClass, small);
            if (B(new Rect(x, 335, 120, 44), "<")) newClass = (WeightClass)(((int)newClass + 8) % 9);
            if (B(new Rect(x + 400, 335, 120, 44), ">")) newClass = (WeightClass)(((int)newClass + 1) % 9);
            GUI.Label(new Rect(x, 390, 520, 28), "Style", small);
            for (int i = 0; i < 4; i++) { if ((int)newStyle == i) Box(new Rect(x + i * 132 - 3, 420, 128, 50), Color.yellow); if (B(new Rect(x + i * 132, 423, 122, 44), ((Style)i).ToString(), 16)) newStyle = (Style)i; }
            GUI.Label(new Rect(x, 478, 520, 24), "Look", small);
            for (int i = 0; i < Palette.Skins.Length; i++) { Box(new Rect(x + i * 44 - (newSkin == i ? 3 : 0), 506 - (newSkin == i ? 3 : 0), newSkin == i ? 42 : 36, newSkin == i ? 42 : 36), newSkin == i ? Color.yellow : Color.clear); Box(new Rect(x + i * 44, 509, 36, 36), Palette.Skins[i]); if (GUI.Button(new Rect(x + i * 44, 509, 36, 36), GUIContent.none, GUIStyle.none)) newSkin = i; }
            for (int i = 0; i < Palette.Trunks.Length; i++) { Box(new Rect(x + 280 + i * 29 - (newTrunks == i ? 2 : 0), 509 - (newTrunks == i ? 2 : 0), newTrunks == i ? 30 : 26, newTrunks == i ? 30 : 26), newTrunks == i ? Color.yellow : Color.clear); Box(new Rect(x + 280 + i * 29, 509, 26, 26), Palette.Trunks[i]); if (GUI.Button(new Rect(x + 280 + i * 29, 509, 26, 26), GUIContent.none, GUIStyle.none)) newTrunks = i; }
            GUI.Label(new Rect(x, 552, 520, 30), "You start at 16 in the amateurs. Train every week or your skills fade.", small);
            if (B(new Rect(W / 2 - 150, 600, 300, 60), "BEGIN CAREER", 28)) NewCareer();
            if (B(new Rect(20, 660, 140, 48), "BACK")) state = State.Menu;
        }

        void NewCareer()
        {
            career = new CareerProfile { Name = newName, Gender = newGender, Class = newClass, Skin = newSkin, Trunks = newTrunks }; career.Stats.Style = newStyle;
            worldSeed = System.Environment.TickCount; world = new World(worldSeed); me = world.AddPlayer(career); slots = 3; msg = "Welcome to the amateurs. Train, then fight.";
            state = State.Hub; SaveCareer();
        }

        void DrawHub(float W, Division d, int rank)
        {
            string[] names = System.Enum.GetNames(typeof(Attr));
            for (int i = 0; i < 7; i++)
            {
                float v = AttrUtil.Get(career.Stats, (Attr)i); float y = 95 + i * 54;
                GUI.Label(new Rect(20, y, 130, 40), names[i], new GUIStyle(small) { alignment = TextAnchor.MiddleLeft });
                Bar(new Rect(150, y + 6, 260, 26), v / 100f, career.Idle[i] > 2 ? new Color(0.9f, 0.5f, 0.1f) : new Color(0.2f, 0.8f, 0.4f));
                GUI.Label(new Rect(415, y, 60, 40), v.ToString("0.0"), small);
                GUI.enabled = slots > 0 && career.InjuredWeeks == 0;
                if (B(new Rect(480, y, 110, 40), "TRAIN", 16)) { float g = Training.Train(career, (Attr)i, 1f); slots--; SaveCareer(); msg = "+" + g.ToString("0.00") + " " + names[i] + (v >= Training.Ceiling(career) ? " (at your level's limit: win fights to raise it)" : ""); }
                GUI.enabled = true;
            }
            GUI.Label(new Rect(20, 475, 570, 30), "Training slots: " + slots + "   Fatigue " + Mathf.RoundToInt(career.Fatigue) + (career.InjuredWeeks > 0 ? "   INJURED " + career.InjuredWeeks + "w" : "") + "   Level cap " + Training.Ceiling(career).ToString("0"), new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 16 });
            GUI.Label(new Rect(20, 510, 600, 80), msg, new GUIStyle(small) { alignment = TextAnchor.UpperLeft, fontSize = 17, wordWrap = true });

            GUI.enabled = slots > 0 && career.InjuredWeeks == 0;
            if (B(new Rect(20, 610, 330, 50), "SPARRING (uses 1 slot)", 17)) StartSparring();
            GUI.enabled = true;
            float x = 640;
            if (B(new Rect(x, 100, 300, 56), "REST → NEXT WEEK", 20)) { AdvanceWeek(); msg = "A week passes. Idle skills fade, rested bodies heal."; }
            GUI.enabled = career.InjuredWeeks == 0;
            if (B(new Rect(x, 170, 300, 56), "FIGHT NEXT OPPONENT", 20)) StartCareerFight(false);
            GUI.enabled = career.InjuredWeeks == 0 && rank <= 3;
            if (B(new Rect(x, 240, 300, 56), rank <= 3 ? "TITLE SHOT" : "TITLE SHOT (reach top 3)", 20)) StartCareerFight(true);
            GUI.enabled = true;
            if (B(new Rect(x, 310, 300, 56), "SHOP", 20)) state = State.Shop;
            if (B(new Rect(x, 380, 300, 56), "RANKINGS", 20)) state = State.Rank;
            GUI.enabled = ads.IsReady; if (B(new Rect(x, 450, 300, 56), ads.IsReady ? "WATCH AD: +500 coins" : "Rewarded ad (not configured)", 16)) ads.Show("coins", ok => { if (ok) career.Money += 500; }); GUI.enabled = true;
            GUI.enabled = CareerEnding(); if (B(new Rect(x, 520, 300, 56), "RETIRE & PASS ON LEGACY", 16)) Retire(); GUI.enabled = true;
        }

        bool CareerEnding() => career.Age >= 33f || Training.ShouldRetire(career);

        void AdvanceWeek() { Training.AdvanceWeek(career, new System.Random(career.Week * 7 + 1)); world.Week(); slots = 3; me.Rating = career.Stats.Overall; SaveCareer(); }

        void Retire()
        {
            var heir = Legacy.Pass(career, career.Gender);
            var c = new CareerProfile { Name = career.Name + " Jr.", Gender = heir.Gender, Class = career.Class, Money = heir.Money, GymLevel = heir.GymLevel, Stats = heir.Stats };
            career = c; worldSeed = System.Environment.TickCount; world = new World(worldSeed); me = world.AddPlayer(career); slots = 3; msg = "A new fighter steps into the gym, carrying half your fortune and your gym.";
        }

        void StartSparring()
        {
            slots--; sparring = true; careerFight = true; titleFight = false;
            float lv = career.Stats.Overall;
            var mine = new Fighter { Name = career.Name.ToUpper(), Stats = Shop.EffectiveStats(career, false) };
            var foe = new Fighter { Name = "SPARRING PARTNER", Stats = FighterStats.Uniform(Mathf.Clamp(lv + 2f, 30f, 95f), (Style)(career.Week % 4)) };
            careerOpp = null;
            fp.Begin(mine, foe, new FightConfig { Rounds = 2, Seed = career.Week * 29 + slots, RoundSeconds = 60f }, Mathf.Clamp01(0.2f + (lv - 30f) / 70f), career.Gender == Gender.Female, career.Gender == Gender.Female, career.Skin, career.Trunks);
            state = State.Fight;
        }

        void FinishSparring()
        {
            sparring = false; careerFight = false; var e = fp.Engine; float acc = e.F[0].Thrown > 0 ? (float)e.F[0].Landed / e.F[0].Thrown : 0f;
            float g1 = Training.Train(career, Attr.Technique, 0.8f + acc), g2 = Training.Train(career, Attr.Defense, 0.8f);
            career.Fatigue += 6f; msg = "Sparring done. Technique +" + g1.ToString("0.00") + ", Defense +" + g2.ToString("0.00") + ". No record, no purse."; SaveCareer();
        }

        void StartCareerFight(bool title)
        {
            var d = world.Get(career.Gender, career.Class); titleFight = title; titleBody = null;
            if (title) { titleBody = World.Bodies[new System.Random(career.Week).Next(3)]; careerOpp = d.Belts[titleBody]; }
            else careerOpp = world.PickOpponent(d, me, career.Level < 5 ? 0 : 2);
            if (careerOpp == me) careerOpp = d.Rankings.First(b => b != me);
            var mine = new Fighter { Name = career.Name.ToUpper(), Stats = Shop.EffectiveStats(career, false) };
            var foe = new Fighter { Name = careerOpp.Name.ToUpper(), Stats = FighterStats.Uniform(Mathf.Clamp(careerOpp.Rating, 30f, 95f), careerOpp.Style) };
            int rounds = title ? 12 : career.Level < 5 ? 3 : 6;
            careerFight = true;
            fp.Begin(mine, foe, new FightConfig { Rounds = rounds, Seed = career.Week * 13 + 5, RoundSeconds = 75f }, CareerSkill(), career.Gender == Gender.Female, career.Gender == Gender.Female, career.Skin, career.Trunks);
            state = State.Fight;
        }

        // Opponent rating sets most of the AI skill; the adaptive estimate of the player nudges it so careers stay fun at any ability.
        float CareerSkill()
        {
            float b = Mathf.Clamp01(0.2f + (careerOpp.Rating - 30f) / 70f);
            return FightPresenter.AutoLevel ? Mathf.Clamp01(b * 0.65f + FightPresenter.Adaptive.OpponentSkill() * 0.35f) : b;
        }

        void FinishCareerFight()
        {
            if (sparring) { FinishSparring(); return; }
            var e = fp.Engine; var r = e.Result; bool won = r.Winner == 0; var d = world.Get(career.Gender, career.Class);
            int oppLevel = Mathf.Clamp((int)((careerOpp.Rating - 30f) / 1.2f), 1, 50);
            long purse = Purse.For(career, oppLevel, won); career.Money += purse;
            Training.ApplyFightDamage(career, 100f - e.F[0].Health, e.F[0].KnockdownsFight);
            if (won)
            {
                career.Wins++; if (r.Method <= Method.TKO) career.Kos++; career.Fame += 10 + oppLevel / 2 + (titleFight ? 40 : 0);
                world.Result(d, me, careerOpp);
                if (titleFight) { d.Belts[titleBody] = me; career.Belts.Add(titleBody.Split(' ')[0]); }
                msg = "WIN by " + r.Method + ". Purse $" + purse + ". Fame up.";
            }
            else if (r.Winner == 1) { career.Losses++; world.Result(d, careerOpp, me); msg = "Defeat by " + r.Method + ". Purse $" + purse + ". Train and come back."; }
            else msg = "Draw. Purse $" + purse + ".";
            careerFight = false; titleFight = false; AdvanceWeek(); AdvanceWeek();
            if (Training.ShouldRetire(career)) msg += "  Your body says it's time to retire.";
            state = State.Hub;
        }

        Vector2 shopScroll;
        void DrawShop(float W)
        {
            GUI.Label(new Rect(20, 90, 400, 30), "SHOP  (items unlock by career level; gear bonuses are capped by level)", new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 16 });
            int row = 0;
            foreach (var it in Shop.Catalog)
            {
                float y = 125 + row++ * 38; bool owned = career.Owned.Contains(it.Id) && !it.Repeatable; bool locked = career.Level < it.MinLevel;
                GUI.Label(new Rect(20, y, 420, 34), it.Name + (it.Bonus.HasValue ? "  (+" + it.BonusAmount + " " + it.Bonus + ")" : ""), new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 16, normal = { textColor = locked ? Color.gray : Color.white } });
                GUI.Label(new Rect(440, y, 160, 34), locked ? "Level " + it.MinLevel : (it.Price + (it.Currency == Currency.Gems ? " gems" : " $")), new GUIStyle(small) { fontSize = 16 });
                GUI.enabled = !owned && !locked;
                if (B(new Rect(620, y, 110, 32), owned ? "OWNED" : "BUY", 15)) { var res = Shop.Buy(career, it); msg = res == BuyResult.Ok ? "Bought " + it.Name : res.ToString(); SaveCareer(); }
                GUI.enabled = true;
            }
        }

        void DrawRank(float W, Division d)
        {
            GUI.Label(new Rect(20, 90, W, 30), d.Class + " " + d.Gender + " • belt holders: " + string.Join("  |  ", d.Belts.Select(kv => kv.Key.Split(' ')[0] + ": " + kv.Value.Name)), new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 15 });
            int i = 1; foreach (var b in d.Rankings.Take(15))
            { GUI.Label(new Rect(20, 125 + (i - 1) * 32, 600, 30), i + ".  " + b.Name + "   " + b.Points + " pts   " + b.Wins + "-" + b.Losses + (b.IsPlayer ? "   ← YOU" : ""), new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, fontSize = 16, normal = { textColor = b.IsPlayer ? Color.yellow : Color.white } }); i++; }
        }
    }
}
