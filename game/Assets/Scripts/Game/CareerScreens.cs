using System.Linq;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public sealed partial class Hud
    {
        CareerGame game; Bout bout, pending; int tab; int shopPage;
        string newName = "Kai Mercer"; int newGender, newClass = (int)WeightClass.Welterweight, newStyle, newSkin = 1, newTrunks;
        bool confirmRetire;
        readonly IRewardedAds ads = new NoAds();

        void Save() { if (game != null) SaveSystem.Save(Application.persistentDataPath, game); }

        void DrawCreate(float W)
        {
            Title(W, "CREATE YOUR FIGHTER");
            float x = W / 2 - 300;
            Ui.Text(new Rect(x, 96, 600, 22), "Name", 16, Ui.Dim);
            newName = Ui.Field(new Rect(x, 122, 600, 46), newName, 20);
            newGender = Ui.Choice(new Rect(x, 184, 280, 46), newGender, "Men", "Women");
            Stepper(new Rect(x + 296, 184, 304, 46), ((WeightClass)newClass).ToString(), ref newClass, 9);
            Ui.Text(new Rect(x, 244, 600, 22), "Style", 16, Ui.Dim);
            newStyle = Ui.Choice(new Rect(x, 270, 600, 46), newStyle, "Boxer", "Swarmer", "Puncher", "Counter");
            string[] blurb = { "Jab and move. Keeps range.", "Pressure and volume up close.", "Heavy shots, one is enough.", "Slip, parry and punish." };
            Ui.Text(new Rect(x, 320, 600, 26), blurb[newStyle], 16, Ui.Dim);
            Ui.Text(new Rect(x, 356, 600, 22), "Skin", 16, Ui.Dim);
            Swatches(x, 384, 600, Palette.Skins, ref newSkin);
            Ui.Text(new Rect(x, 446, 600, 22), "Trunks and gloves", 16, Ui.Dim);
            Swatches(x, 474, 600, Palette.Trunks, ref newTrunks);
            Ui.Text(new Rect(x, 534, 600, 26), "You start at 16 in the amateurs.", 18, Ui.Dim);
            if (Ui.Button(new Rect(W / 2 - 180, 574, 360, 70), "BEGIN CAREER", 28, true))
            {
                game = CareerGame.New(newName, (Gender)newGender, (WeightClass)newClass, (Style)newStyle, newSkin, newTrunks, System.Environment.TickCount);
                tab = 0; Save(); state = State.Career;
            }
            if (BackButton()) state = State.Menu;
        }

        static void Swatches(float x, float y, float width, Color[] colors, ref int sel)
        {
            float step = width / colors.Length;
            for (int i = 0; i < colors.Length; i++)
            {
                var r = new Rect(x + i * step + step / 2 - 24, y, 48, 48);
                if (sel == i) Ui.Card(new Rect(r.x - 5, r.y - 5, 58, 58), Ui.Gold);
                Ui.Card(r, colors[i]);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) sel = i;
            }
        }

        void DrawCareer(float W)
        {
            var p = game.P;
            Ui.Backdrop(Ui.Back);
            if (pending != null) { DrawTape(W); return; }
            Ui.Text(new Rect(20, 8, W - 40, 36), p.Name + "   •   " + p.Class + ", " + (p.Gender == Gender.Male ? "men" : "women") + (p.Generation > 1 ? "   •   generation " + p.Generation : ""), 26, Ui.Gold, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(20, 44, W - 40, 26), "Age " + p.Age.ToString("0.0") + "    Level " + p.Level + "    " + (p.Amateur ? "Amateur " + p.AmateurWins + "-" + p.AmateurLosses : "Rank #" + game.Rank + "    Record " + p.Wins + "-" + p.Losses + "-" + p.Draws + " (" + p.Kos + " KO)")
                + "    $" + p.Money.ToString("N0") + "    " + p.Gems + " gems", 17, anchor: TextAnchor.MiddleLeft);
            if (p.Belts.Count > 0) Ui.Text(new Rect(20, 8, W - 40, 36), "CHAMPION: " + string.Join("  ", p.Belts.Select(World.Short)), 20, Ui.Gold, TextAnchor.MiddleRight, true);
            int before = tab;
            tab = Ui.Choice(new Rect(20, 78, W - 40, 46), tab, "TRAIN", "FIGHT", "SHOP", "RANKINGS", "LIFE");
            if (tab != before) confirmRetire = false;
            if (tab == 0) DrawTrain(W); else if (tab == 1) DrawFights(W); else if (tab == 2) DrawShop(W); else if (tab == 3) DrawRank(W); else DrawLife(W);

            Ui.Card(new Rect(200, 646, W - 420, 62));
            Ui.Text(new Rect(212, 646, W - 444, 62), game.Message, 16);
            if (Ui.Button(new Rect(20, 650, 160, 54), "MENU")) { Save(); state = State.Menu; }
            if (Ui.Button(new Rect(W - 200, 650, 180, 54), "NEXT MONTH", 20, p.Slots == 0, p.TournamentStage == 0)) { game.NextMonth(); Save(); }
        }

        void DrawTrain(float W)
        {
            var p = game.P; float left = Mathf.Max(20, W / 2 - 560);
            string[] names = System.Enum.GetNames(typeof(Attr));
            for (int i = 0; i < 7; i++)
            {
                float v = AttrUtil.Get(p.Stats, (Attr)i), y = 140 + i * 52; bool fading = p.Idle[i] > 3;
                Ui.Text(new Rect(left, y, 130, 42), names[i], 18, fading ? new Color(1f, 0.6f, 0.2f) : Color.white, TextAnchor.MiddleLeft);
                Ui.Bar(new Rect(left + 130, y + 9, 250, 24), v / 100f, fading ? new Color(0.9f, 0.5f, 0.1f) : Ui.Green);
                Ui.Text(new Rect(left + 386, y, 60, 42), v.ToString("0.0"), 18);
                if (Ui.Button(new Rect(left + 452, y, 110, 42), "TRAIN", 16, enabled: game.CanTrain)) { game.Train((Attr)i); Save(); }
            }
            float x = left + 590, cw = Mathf.Min(420, W - x - 20);
            Ui.Card(new Rect(x, 140, cw, 100));
            Ui.Text(new Rect(x, 148, cw, 28), "Sessions left this month: " + p.Slots, 20, bold: true);
            Ui.Text(new Rect(x, 176, cw, 26), "Fatigue " + Mathf.RoundToInt(p.Fatigue) + (p.Fatigue > 70 ? "  (injury risk!)" : "") + (p.InjuredMonths > 0 ? "    INJURED " + p.InjuredMonths + "m" : ""), 17, p.Fatigue > 70 || p.InjuredMonths > 0 ? Ui.Red : Color.white);
            Ui.Text(new Rect(x, 204, cw, 26), "Skill limit at your level: " + Training.Ceiling(p).ToString("0"), 16, Ui.Dim);
            if (Ui.Button(new Rect(x, 252, cw, 56), "BALANCED CAMP (all skills)", 18, true, game.CanTrain)) { game.Camp(); Save(); }
            if (Ui.Button(new Rect(x, 318, cw, 56), "SPARRING", 18, enabled: game.CanFight(FightKind.Sparring, out _))) pending = game.Start(FightKind.Sparring);
            Ui.Text(new Rect(x, 388, cw, 24), "Gem boosts", 16, Ui.Dim);
            var boosts = new[] { (GemBoost.Recover, "Full rest"), (GemBoost.Heal, "Heal injury"), (GemBoost.ExtraSlot, "Extra session") };
            for (int i = 0; i < 3; i++)
                if (Ui.Button(new Rect(x, 416 + i * 50, cw, 44), boosts[i].Item2 + "  •  " + CareerGame.Cost(boosts[i].Item1) + " gems", 16, enabled: p.Gems >= CareerGame.Cost(boosts[i].Item1))) { game.Boost(boosts[i].Item1); Save(); }
            if (Ui.Button(new Rect(x, 570, cw, 46), ads.IsReady ? "WATCH AD: +1 session" : "Rewarded ad bonus (at store release)", 15, enabled: ads.IsReady)) ads.Show("session", ok => { if (ok) { game.P.Slots++; Save(); } });
        }

        void DrawFights(float W)
        {
            var p = game.P; float x = W / 2 - 320;
            var kinds = p.Amateur
                ? new[] { (FightKind.Amateur, "AMATEUR BOUT", "3 short rounds. Learn the craft."), (FightKind.Tournament, p.TournamentStage > 0 ? (p.TournamentStage == 1 ? "TOURNAMENT: QUARTER-FINAL" : p.TournamentStage == 2 ? "TOURNAMENT: SEMI-FINAL" : "TOURNAMENT: FINAL") : "AMATEUR TOURNAMENT", "Three wins in a row for a gold medal, $1,500 and 50 gems.") }
                : new[] { (FightKind.Pro, "RANKED BOUT", "Climb the rankings and earn a purse."), (FightKind.Title, "TITLE SHOT", "12 rounds against a champion."), (FightKind.Defence, "DEFEND YOUR TITLE", "Defend at least every 9 months or be stripped.") };
            float y = 146;
            foreach (var (kind, label, hint) in kinds)
            {
                bool can = game.CanFight(kind, out var why);
                if (Ui.Button(new Rect(x, y, 640, 68), label, 26, can, can)) pending = game.Start(kind);
                Ui.Text(new Rect(x, y + 70, 640, 28), can ? hint : why, 16, can ? Ui.Dim : new Color(1f, 0.6f, 0.3f));
                y += 112;
            }
            if (p.Amateur)
            {
                if (Ui.Button(new Rect(x, y + 20, 640, 68), "TURN PROFESSIONAL", 26, game.CanTurnPro, game.CanTurnPro)) { game.TurnPro(); Save(); }
                Ui.Text(new Rect(x, y + 90, 640, 28), game.CanTurnPro ? "Purses, rankings and belts await." : "Win 5 amateur bouts (or reach age 19).", 16, Ui.Dim);
            }
        }

        void DrawTape(float W)
        {
            var b = pending; var p = game.P;
            string head = b.Kind == FightKind.Title ? World.Short(b.Body) + " TITLE FIGHT" : b.Kind == FightKind.Defence ? World.Short(b.Body) + " TITLE DEFENCE" : b.Kind == FightKind.Pro ? "RANKED BOUT" : b.Kind == FightKind.Sparring ? "SPARRING" : b.Kind == FightKind.Tournament ? "TOURNAMENT" : "AMATEUR BOUT";
            Ui.Text(new Rect(0, 60, W, 60), head, 40, Ui.Gold, bold: true);
            Ui.Text(new Rect(0, 130, W, 30), b.Config.Rounds + " rounds", 20, Ui.Dim);
            float x = W / 2 - 440;
            Side(x, b.Mine, game.Me != null && !p.Amateur ? "Rank #" + game.Rank : "");
            Side(x + 500, b.Foe, b.Opponent != null ? "Record " + b.Opponent.Wins + "-" + b.Opponent.Losses : "");
            Ui.Text(new Rect(W / 2 - 60, 300, 120, 60), "VS", 40, bold: true);
            if (Ui.Button(new Rect(W / 2 - 180, 540, 360, 80), "TOUCH GLOVES", 30, true))
            {
                bout = b; pending = null;
                int gloves = p.Owned.Contains("gl_gold") ? 3 : p.Owned.Contains("gl_elite") ? 2 : 0;
                var mine = new Look(p.Gender == Gender.Female, p.Skin, p.Trunks, gloves);
                var foe = Look.For(b.Foe.Name, mine.Female); if (foe.Trunks == mine.Trunks) foe.Trunks = (foe.Trunks + 3) % Palette.Trunks.Length;
                BeginBout(b, mine, foe, false);
            }
            if (Ui.Button(new Rect(20, 650, 160, 52), "BACK")) pending = null;

            static void Side(float sx, Fighter f, string sub)
            {
                Ui.Card(new Rect(sx, 180, 380, 330));
                Ui.Text(new Rect(sx, 192, 380, 36), f.Name, 26, bold: true);
                Ui.Text(new Rect(sx, 230, 380, 24), f.Stats.Style + (sub.Length > 0 ? "  •  " + sub : ""), 16, Ui.Dim);
                for (int i = 0; i < 7; i++)
                {
                    float v = AttrUtil.Get(f.Stats, (Attr)i), y = 266 + i * 32;
                    Ui.Text(new Rect(sx + 16, y, 120, 26), ((Attr)i).ToString(), 15, anchor: TextAnchor.MiddleLeft);
                    Ui.Bar(new Rect(sx + 140, y + 5, 224, 16), v / 100f, Ui.Green);
                }
            }
        }

        void FinishCareerFight(int winner, Method method)
        {
            var e = fp.Engine; var f = e.F[0];
            game.Finish(bout, winner, method, 100f - f.Health, f.KnockdownsFight, f.Landed, f.Thrown);
            bout = null; Save(); state = State.Career;
        }

        void DrawShop(float W)
        {
            var p = game.P; float x = Mathf.Max(20, W / 2 - 560), w = Mathf.Min(1120, W - 40);
            const int per = 7; int pages = (Shop.Catalog.Count + per - 1) / per;
            for (int i = 0; i < per && shopPage * per + i < Shop.Catalog.Count; i++)
            {
                var it = Shop.Catalog[shopPage * per + i]; float y = 138 + i * 62;
                bool owned = p.Owned.Contains(it.Id) && !it.Repeatable, locked = p.Level < it.MinLevel;
                Ui.Card(new Rect(x, y, w, 56));
                Ui.Text(new Rect(x + 18, y, w - 460, 56), it.Name + (it.Bonus.HasValue ? "   +" + it.BonusAmount + " " + it.Bonus : ""), 20, locked ? Ui.Dim : Color.white, TextAnchor.MiddleLeft);
                Ui.Text(new Rect(x + w - 450, y, 260, 56), locked ? "Unlocks at level " + it.MinLevel : it.Price == 0 ? "Free" : it.Currency == Currency.Gems ? it.Price + " gems" : "$" + it.Price.ToString("N0"), 18, locked ? Ui.Red : Ui.Gold);
                if (Ui.Button(new Rect(x + w - 180, y + 6, 164, 44), owned ? "OWNED" : "BUY", 18, enabled: !owned && !locked)) { game.Buy(it); Save(); }
            }
            float by = 138 + per * 62 + 6;
            shopPage = Ui.Choice(new Rect(x, by, 300, 40), shopPage, Enumerable.Range(1, pages).Select(n => "Page " + n).ToArray());
            Ui.Text(new Rect(x + 320, by, w - 320, 40), "Gear bonuses are capped by your level. Gem packs arrive with the store release.", 15, Ui.Dim);
        }

        void DrawRank(float W)
        {
            var d = game.Division; var list = d.Rankings.ToList(); float x = W / 2 - 470;
            Ui.Text(new Rect(0, 130, W, 26), string.Join("      ", d.Belts.Select(kv => World.Short(kv.Key) + " champion: " + kv.Value.Name)), 16, Ui.Gold);
            int me = list.IndexOf(game.Me);
            for (int row = 0; row < 14; row++)
            {
                int i = row; if (me >= 14 && row >= 11) i = me - 1 + (row - 11); if (i >= list.Count) break;
                var b = list[i]; float y = 162 + row * 34;
                Ui.Card(new Rect(x, y, 940, 31), b.IsPlayer ? new Color(0.35f, 0.27f, 0.08f) : Ui.Panel);
                Ui.Text(new Rect(x + 14, y, 60, 31), "#" + (i + 1), 16, anchor: TextAnchor.MiddleLeft);
                Ui.Text(new Rect(x + 80, y, 400, 31), b.Name + (d.Belts.ContainsValue(b) ? "   (champion)" : ""), 16, anchor: TextAnchor.MiddleLeft, bold: b.IsPlayer);
                Ui.Text(new Rect(x + 500, y, 120, 31), b.Wins + "-" + b.Losses, 16);
                Ui.Text(new Rect(x + 640, y, 140, 31), "rating " + Mathf.RoundToInt(b.Rating), 16, Ui.Dim);
                Ui.Text(new Rect(x + 790, y, 130, 31), b.Points + " pts", 16);
            }
        }

        void DrawLife(float W)
        {
            var p = game.P; float x = W / 2 - 470;
            Ui.Text(new Rect(x, 136, 460, 24), "Manager", 16, Ui.Dim);
            for (int i = 0; i < 3; i++) if (Ui.Button(new Rect(x, 164 + i * 50, 460, 44), Manager.Names[i], 15, p.Manager == i)) { p.Manager = i; Save(); }
            var sponsor = Sponsors.Name(p);
            Ui.Text(new Rect(x, 318, 460, 28), sponsor == null ? "No sponsor yet (turn pro, reach level 5)" : "Sponsor: " + sponsor + "  $" + Sponsors.Monthly(p).ToString("N0") + " a month", 17, Ui.Gold);
            var estate = Shop.Catalog.Where(i => p.Owned.Contains(i.Id) && (i.Category == Category.Car || i.Category == Category.House || i.Category == Category.Charity)).Select(i => i.Name).ToList();
            Ui.Text(new Rect(x, 352, 460, 50), "Estate: " + (estate.Count > 0 ? string.Join(", ", estate) : "nothing yet") + "\nGym level " + p.GymLevel + "   Medals " + p.Medals + "   Wear " + Mathf.RoundToInt(p.Damage) + "/200", 16);
            Ui.Text(new Rect(x, 414, 460, 24), "Weight class", 16, Ui.Dim);
            if (Ui.Button(new Rect(x, 442, 226, 46), "MOVE DOWN", 16, enabled: game.CanMoveWeight(-1))) { game.MoveWeight(-1); Save(); }
            if (Ui.Button(new Rect(x + 234, 442, 226, 46), "MOVE UP", 16, enabled: game.CanMoveWeight(1))) { game.MoveWeight(1); Save(); }
            Ui.Text(new Rect(x, 490, 460, 26), "Pros at level 5+, once every 6 months. Titles are vacated.", 14, Ui.Dim);

            float x2 = x + 480;
            Ui.Text(new Rect(x2, 136, 460, 24), "Hall of fame", 16, Ui.Dim);
            Ui.Text(new Rect(x2, 164, 460, 220), p.HallOfFame.Count == 0 ? "Retired fighters in your line are remembered here." : string.Join("\n", p.HallOfFame.Skip(Mathf.Max(0, p.HallOfFame.Count - 7))), 16, anchor: TextAnchor.UpperCenter);
            bool can = Legacy.CanRetire(p) && p.TournamentStage == 0;
            Ui.Text(new Rect(x2, 414, 460, 24), can ? (confirmRetire ? "Retiring is permanent. Choose who comes next:" : "Hang up the gloves") : "Retirement opens at 28, or after heavy wear or great fame", 15, Ui.Dim);
            if (!confirmRetire) { if (Ui.Button(new Rect(x2, 442, 460, 46), "RETIRE", 18, enabled: can)) confirmRetire = true; return; }
            if (Ui.Button(new Rect(x2, 442, 460, 46), "Pass on to a son", 16)) Retire(false, Gender.Male);
            if (Ui.Button(new Rect(x2, 494, 460, 46), "Pass on to a daughter", 16)) Retire(false, Gender.Female);
            if (Ui.Button(new Rect(x2, 546, 460, 46), "Become a coach (keep your wealth)", 16)) Retire(true, p.Gender);
            if (Ui.Button(new Rect(x2, 598, 460, 40), "Cancel", 15)) confirmRetire = false;
        }

        void Retire(bool coach, Gender g) { game.Retire(coach, g, System.Environment.TickCount); confirmRetire = false; tab = 0; Save(); }
    }
}
