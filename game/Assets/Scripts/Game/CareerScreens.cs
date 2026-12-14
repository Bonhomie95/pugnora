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

        int newHair = 2, newHairColor, newBeard, newFace, newEyes;
        static readonly string[] StyleBlurbs = { "Jab and move. Keeps range.", "Pressure and volume up close.", "Heavy shots, one is enough.", "Slip, parry and punish." };

        static Look PlayerLook(CareerProfile p) => new Look
        {
            Female = p.Gender == Gender.Female, Skin = p.Skin, Trunks = p.Trunks, Hair = p.Hair, HairColor = p.HairColor, Beard = p.Beard, Face = p.Face, Eyes = p.Eyes,
            Gloves = p.Owned.Contains("gl_gold") ? 3 : p.Owned.Contains("gl_elite") ? 2 : 0
        };

        void DrawCreate(float W)
        {
            Ui.Backdrop(Ui.Back);
            Ui.Text(new Rect(0, 14, W, 52), "CREATE YOUR FIGHTER", 36, Ui.Gold, bold: true);
            float col = Mathf.Min(400, (W - 80) / 3f), x0 = W / 2 - col * 1.5f - 20, x1 = x0 + col + 20, x2 = x1 + col + 20;

            Ui.Text(new Rect(x0, 84, col, 22), "Name", 15, Ui.Dim);
            newName = Ui.Field(new Rect(x0, 110, col, 50), newName, 20);
            int gender = Ui.Choice(new Rect(x0, 176, col, 48), newGender, "Men", "Women");
            if (gender != newGender) { newGender = gender; newHair = gender == 1 ? 9 : 2; newBeard = 0; }
            Stepper(new Rect(x0, 236, col, 48), WeightName((WeightClass)newClass), ref newClass, 9);
            Ui.Text(new Rect(x0, 300, col, 22), "Style", 15, Ui.Dim);
            newStyle = Ui.Choice(new Rect(x0, 326, col, 50), newStyle, "Boxer", "Swarmer", "Puncher", "Counter");
            Ui.Text(new Rect(x0, 380, col, 26), StyleBlurbs[newStyle], 15, Ui.Dim);
            Ui.Text(new Rect(x0, 420, col, 22), "Trunks and gloves", 15, Ui.Dim);
            Swatches(x0, 448, col, Palette.Trunks, ref newTrunks);
            Ui.Text(new Rect(x0, 516, col, 26), "You start at 16 in the amateurs.", 16, Ui.Dim);

            Ui.Text(new Rect(x1, 84, col, 22), "Skin", 15, Ui.Dim);
            Swatches(x1, 112, col, Palette.Skins, ref newSkin);
            var hairs = newGender == 1 ? Look.WomenHair : Look.MenHair;
            int h = Mathf.Max(0, System.Array.IndexOf(hairs, newHair));
            Stepper(new Rect(x1, 176, col, 48), "Hair: " + Look.HairNames[hairs[h]], ref h, hairs.Length); newHair = hairs[h];
            Ui.Text(new Rect(x1, 238, col, 22), "Hair colour", 15, Ui.Dim);
            Swatches(x1, 264, col, Palette.HairColors, ref newHairColor);
            if (newGender == 0) Stepper(new Rect(x1, 328, col, 48), "Beard: " + Look.BeardNames[newBeard], ref newBeard, Look.BeardNames.Length);
            Stepper(new Rect(x1, newGender == 0 ? 388 : 328, col, 48), "Face " + (newFace + 1), ref newFace, Look.Faces.Length);
            Ui.Text(new Rect(x1, 446, col, 22), "Eyes", 15, Ui.Dim);
            Swatches(x1, 474, col, Palette.Eyes, ref newEyes);

            var frame = new Rect(x2, 84, col, 468); Ui.Card(frame);
            var look = new Look { Female = newGender == 1, Skin = newSkin, Trunks = newTrunks, Hair = newHair, HairColor = newHairColor, Beard = newBeard, Face = newFace, Eyes = newEyes };
            Ui.Glow(new Rect(frame.x, frame.y + 60, col, frame.height - 60), new Color(0.25f, 0.6f, 1f, 0.55f));
            var tex = Portraits.Get(look); if (tex != null) GUI.DrawTexture(new Rect(frame.x + 4, frame.y + 4, col - 8, frame.height - 8), tex, ScaleMode.ScaleToFit, true);

            if (Ui.Button(new Rect(x2, 570, col, 84), "BEGIN CAREER", 30, true))
            {
                game = CareerGame.New(newName, (Gender)newGender, (WeightClass)newClass, (Style)newStyle, newSkin, newTrunks, System.Environment.TickCount);
                var p = game.P; p.Hair = newHair; p.HairColor = newHairColor; p.Beard = newBeard; p.Face = newFace; p.Eyes = newEyes;
                tab = 0; Save(); state = State.Career;
            }
            if (BackButton()) state = State.Menu;
        }

        static void Swatches(float x, float y, float width, Color[] colors, ref int sel)
        {
            float step = width / colors.Length, size = Mathf.Min(48, step - 8);
            for (int i = 0; i < colors.Length; i++)
            {
                var r = new Rect(x + i * step + (step - size) / 2, y, size, size);
                if (sel == i) Ui.Card(new Rect(r.x - 4, r.y - 4, size + 8, size + 8), Color.white);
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
            Ui.Text(new Rect(0, 26, W, 56), head.ToUpper(), 40, Ui.Gold, bold: true);
            Ui.Text(new Rect(0, 84, W, 30), b.Config.Rounds + " rounds", 18, Ui.Dim, bold: true);

            var mine = PlayerLook(p);
            var foe = Look.For(b.Opponent != null ? b.Opponent.Name : b.Foe.Name, mine.Female);
            if (foe.Trunks == mine.Trunks) foe.Trunks = (foe.Trunks + 3) % Palette.Trunks.Length;
            float pw = Mathf.Min(520, W / 2 - 84);
            string myRecord = p.Amateur ? p.AmateurWins + " W  " + p.AmateurLosses + " L  •  amateur" : p.Wins + " W  " + p.Losses + " L  •  " + p.Kos + " KO  •  #" + game.Rank;
            FighterPanel(new Rect(W / 2 - 74 - pw, 132, pw, 352), mine, "YOU", Ui.Blue, b.Mine.Name, p.Belts.Count > 0 ? p.Belts[0] : null, myRecord, b.Mine.Stats, false, false);
            FighterPanel(new Rect(W / 2 + 74, 132, pw, 352), foe, "OPPONENT", Ui.Red, b.Foe.Name, b.Kind == FightKind.Title ? b.Body : null, b.Opponent != null ? RecordOf(b.Opponent) : b.Kind == FightKind.Sparring ? "sparring partner" : "amateur", b.Foe.Stats, true, false);
            Ui.Text(new Rect(W / 2 - 74, 250, 148, 100), "VS", 62, Ui.Gold, bold: true, shadow: true);

            if (Ui.Button(new Rect(W / 2 - 190, 540, 380, 92), "TOUCH GLOVES", 32, true))
            {
                bout = b; pending = null;
                BeginBout(b, mine, foe, false);
            }
            if (Ui.Button(new Rect(20, 650, 160, 52), "BACK")) pending = null;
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
                var face = Portraits.Get(b.IsPlayer ? PlayerLook(game.P) : Look.For(b.Name, game.P.Gender == Gender.Female));
                if (face != null) GUI.DrawTextureWithTexCoords(new Rect(x + 72, y, 31, 31), face, new Rect(0, 1f - 240f / 280f, 1, 240f / 280f));
                Ui.Text(new Rect(x + 112, y, 380, 31), b.Name + (d.Belts.ContainsValue(b) ? "   (champion)" : ""), 16, anchor: TextAnchor.MiddleLeft, bold: b.IsPlayer);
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
