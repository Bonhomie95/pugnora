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

        int newHair = 3, newHairColor, newBeard, newFace, newEyes;
        static readonly string[] StyleBlurbs = { "Jab and move. Keeps range.", "Pressure and volume up close.", "Heavy shots, one is enough.", "Slip, parry and punish." };

        static Look PlayerLook(CareerProfile p) => new Look
        {
            Female = p.Gender == Gender.Female, Skin = p.Skin, Trunks = p.Trunks, Hair = p.Hair, HairColor = p.HairColor, Beard = p.Beard, Face = p.Face, Eyes = p.Eyes,
            Gloves = p.Owned.Contains("gl_gold") ? 3 : p.Owned.Contains("gl_elite") ? 2 : 0,
            Body = Physique.For(p.Name, (int)p.Class, p.Gender == Gender.Female, p.Stats.Style)
        };

        FighterPreview preview;
        Look CustomLook => new Look { Female = newGender == 1, Skin = newSkin, Trunks = newTrunks, Hair = newHair, HairColor = newHairColor, Beard = newBeard, Face = newFace, Eyes = newEyes };
        void UpdatePreview()
        {
            if (state != State.Create) { preview?.Dispose(); preview = null; return; }
            preview ??= new FighterPreview(Camera.main);
            preview.Tick(CustomLook,Time.unscaledDeltaTime);
        }

        void DrawCreate(float W)
        {
            Header(W, "CREATE YOUR FIGHTER", Icon.Crown, Ui.Gold, "YOU START AT 16 IN THE AMATEURS");
            using var page = InterfaceMotion.Reveal(0,0,12);
            float col = Mathf.Min(400, (W - 80) / 3f), x0 = W / 2 - col * 1.5f - 20, x1 = x0 + col + 20, x2 = x1 + col + 20;

            Ui.Text(new Rect(x0, 84, col, 22), "Name", 15, Ui.Dim);
            newName = Ui.Field(new Rect(x0, 110, col, 50), newName, 20);
            int gender = Ui.Choice(new Rect(x0, 176, col, 48), newGender, "Men", "Women");
            if (gender != newGender) { newGender = gender; newHair = gender == 1 ? 9 : 3; newBeard = 0; }
            Stepper(new Rect(x0, 236, col, 48), WeightName((WeightClass)newClass), ref newClass, 9);
            Ui.Text(new Rect(x0, 300, col, 22), "Style", 15, Ui.Dim);
            newStyle = Ui.Choice(new Rect(x0, 326, col, 50), newStyle, "Boxer", "Swarmer", "Puncher", "Counter");
            Ui.Text(new Rect(x0, 380, col, 26), StyleBlurbs[newStyle], 15, Ui.Dim);
            Ui.Text(new Rect(x0, 420, col, 22), "Trunks and gloves", 15, Ui.Dim);
            Swatches(x0, 448, col, Palette.Trunks, ref newTrunks);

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
            preview?.Draw(frame);

            if (Ui.Button(new Rect(x2, 570, col, 84), "BEGIN CAREER", 30, true))
            {
                game = CareerGame.New(newName, (Gender)newGender, (WeightClass)newClass, (Style)newStyle, newSkin, newTrunks, System.Environment.TickCount);
                var p = game.P; p.Hair = newHair; p.HairColor = newHairColor; p.Beard = newBeard; p.Face = newFace; p.Eyes = newEyes;
                tab = 0; Save(); state = State.Career;
            }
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
            if (tab == 0 && pending == null)
            {
                Ui.Backdrop(new Color(.016f,.025f,.046f,.18f));
                Ui.Fill(new Rect(0,0,W,132),new Color(.023f,.032f,.053f,.94f));
            }
            else { Ui.Backdrop(Ui.Back); InterfaceMotion.Lights(W,false); }
            if (pending != null) { DrawTape(W); return; }
            BackArrow();
            Ui.Text(new Rect(92, 8, W - 112, 36), p.Name + "   •   " + p.Class + ", " + (p.Gender == Gender.Male ? "men" : "women") + (p.Generation > 1 ? "   •   generation " + p.Generation : ""), 26, Ui.Gold, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(92, 44, W - 112, 26), "Age " + p.Age.ToString("0.0") + "    Level " + p.Level + "    " + (p.Amateur ? "Amateur " + p.AmateurWins + "-" + p.AmateurLosses : "Rank #" + game.Rank + "    Record " + p.Wins + "-" + p.Losses + "-" + p.Draws + " (" + p.Kos + " KO)")
                + "    $" + p.Money.ToString("N0") + "    " + p.Gems + " gems", 17, anchor: TextAnchor.MiddleLeft);
            if (p.Belts.Count > 0) Ui.Text(new Rect(20, 8, W - 40, 36), "CHAMPION: " + string.Join("  ", p.Belts.Select(World.Short)), 20, Ui.Gold, TextAnchor.MiddleRight, true);
            int before = tab;
            tab = Ui.Choice(new Rect(20, 82, W - 40, 46), tab, "TRAIN", "FIGHT", "SHOP", "RANKINGS", "LIFE");
            if (tab != before) confirmRetire = false;
            using (InterfaceMotion.Reveal(0,0,9,.26f))
                if (tab == 0) DrawTrain(W); else if (tab == 1) DrawFights(W); else if (tab == 2) DrawShop(W); else if (tab == 3) DrawRank(W); else DrawLife(W);

            if (message != game.Message) { message = game.Message; messageAt = Time.unscaledTime; }
            using var notice = new InterfaceMotion.Layer(InterfaceMotion.Ease(Time.unscaledTime-messageAt,.31f),0,12);
            Ui.Card(new Rect(20, 646, W - 240, 62));
            Ui.Text(new Rect(32, 646, W - 264, 62), game.Message, 16);
            if (Ui.Button(new Rect(W - 200, 650, 180, 54), "NEXT MONTH", 20, p.Slots == 0, p.TournamentStage == 0)) { game.NextMonth(); Save(); }
        }

        TrainingRoom gym;
        string message;
        float messageAt, cueAt;
        int cueNumber;
        static readonly string[] attributes = System.Enum.GetNames(typeof(Attr));
        static readonly (GemBoost boost, string label)[] boosts =
        {
            (GemBoost.Recover, "Full rest"), (GemBoost.Heal, "Heal injury"), (GemBoost.ExtraSlot, "Extra session")
        };

        void CloseGym()
        {
            gym?.Dispose();
            gym = null;
        }

        void OnDestroy() { room?.Dispose(); CloseGym(); faceOff?.Dispose(); preview?.Dispose(); }

        void UpdateTraining()
        {
            if (state != State.Drill && (state != State.Career || tab != 0 || pending != null))
            {
                if (gym != null) CloseGym();
                return;
            }
            var look = PlayerLook(game.P);
            if (gym == null || !gym.Look.Equals(look))
            {
                CloseGym();
                gym = new TrainingRoom(look, game.P.Stats, Camera.main);
            }
            gym.Tick(Time.deltaTime,game.P.Fatigue);
            if (state != State.Drill) return;
            if (gym.Complete) CompleteTraining();
            else if (Input.GetKeyDown(KeyCode.Space)) gym.Perform();
        }

        void CompleteTraining()
        {
            if (state != State.Drill || !gym.Active) return;
            if (gym.Skill.HasValue) game.Train(gym.Skill.Value);
            else game.Camp();
            gym.Finish(); state = State.Career;
            Save();
        }

        void DrawDrill(float W)
        {
            Ui.Card(new Rect(W / 2 - 226, 18, 452, 90));
            Ui.Text(new Rect(W / 2 - 216, 22, 432, 40), gym.Name, 24, Ui.Gold, bold:true);
            Ui.Text(new Rect(W / 2 - 216, 59, 432, 30), gym.Done + "  /  " + gym.Total + "    •    TAP THE MOVE TO PRACTISE", 15, Ui.Dim);
            if (cueNumber != gym.Done) { cueNumber = gym.Done; cueAt = Time.unscaledTime; }
            float progress = InterfaceMotion.Ease(Time.unscaledTime - cueAt,.25f);
            Ui.Bar(new Rect(W / 2 - 205,92,410,5),Mathf.Max(0,gym.Done - 1 + progress) / gym.Total,Ui.Gold);
            using (new InterfaceMotion.Layer(progress,0,12,.92f,W*.5f,636))
                if (Ui.Button(new Rect(W/2-174,591,348,93),gym.Cue,30,gym.Ready,gym.Ready)) gym.Perform();
            if (Ui.Button(new Rect(W-255,620,228,60),"QUICK FINISH",19)) CompleteTraining();
            if (Ui.Button(new Rect(27,620,154,60),"CANCEL",18)) { gym.Finish(); state = State.Career; }
        }

        void DrawTrain(float W)
        {
            var p = game.P;
            float left = 20, width = Mathf.Min(412,W * .33f), cw = Mathf.Min(326,W * .285f), x = W - cw - 20;
            bool ready = game.CanTrain && gym != null;
            using (InterfaceMotion.Reveal(0,-22,0))
            {
                Ui.Card(new Rect(left,144,width,486));
                Ui.Text(new Rect(left+18,153,width-36,33),"TRAINING CAMP",21,Ui.Gold,TextAnchor.MiddleLeft,true);
                Ui.Text(new Rect(left+18,182,width-36,28),"Current skill limit   " + Training.Ceiling(p).ToString("0"),15,Ui.Dim,TextAnchor.MiddleLeft);
                for (int i = 0; i < attributes.Length; i++)
                {
                    float v = AttrUtil.Get(p.Stats,(Attr)i), y = 218 + i * 57;
                    var colour = p.Idle[i] > 3 ? new Color(1,.55f,.21f) : Ui.Green;
                    Ui.Text(new Rect(left+18,y,width-184,28),attributes[i],17,Color.white,TextAnchor.MiddleLeft,true);
                    Ui.Text(new Rect(left+width-181,y,57,28),v.ToString("0.0"),17,colour,TextAnchor.MiddleRight,true);
                    Ui.Bar(new Rect(left+18,y+34,width-142,7),v * InterfaceMotion.Progress(i*.036f,.48f) / 100f,colour);
                    if (Ui.Button(new Rect(left+width-106,y,92,44),"TRAIN",16,enabled:ready))
                    { gym.Start((Attr)i); state = State.Drill; }
                }
            }
            using var sessionPanel = InterfaceMotion.Reveal(0,22,0);
            Ui.Card(new Rect(x,144,cw,486));
            x += 14; cw -= 28;
            Ui.Text(new Rect(x,155,cw,28),p.Slots + (p.Slots == 1 ? " SESSION LEFT" : " SESSIONS LEFT"),20,Ui.Gold,bold:true);
            string condition = p.InjuredMonths > 0 ? "Injured for " + p.InjuredMonths + " mo." : p.Fatigue > 70 ? "Injury risk" : "Fatigue";
            Ui.Text(new Rect(x,189,cw,23),condition + "   •   " + Mathf.RoundToInt(p.Fatigue) + "%",16,p.Fatigue > 70 || p.InjuredMonths > 0 ? Ui.Red : Ui.Dim);
            Ui.Bar(new Rect(x,218,cw,8),p.Fatigue/100, p.Fatigue > 70 ? Ui.Red : Ui.Blue);
            if (Ui.Button(new Rect(x,245,cw,55),"BALANCED CAMP",20,true,ready)) { gym.Start(null); state = State.Drill; }
            if (Ui.Button(new Rect(x,310,cw,55),"SPARRING",20,enabled:game.CanFight(FightKind.Sparring,out _)))
                pending = game.Start(FightKind.Sparring);
            Ui.Text(new Rect(x,380,cw,26),"RECOVERY & SESSIONS",14,Ui.Dim,bold:true);
            for (int i = 0; i < boosts.Length; i++)
            {
                var (boost,label) = boosts[i];
                int cost = CareerGame.Cost(boost);
                if (Ui.Button(new Rect(x,414+i*50,cw,44),label+"   •   "+cost+" gems",16,enabled:p.Gems>=cost))
                { game.Boost(boost); Save(); }
            }
            if (ads.IsReady && Ui.Button(new Rect(x,565,cw,45),"WATCH AD   +1 SESSION",15))
                ads.Show("session", ok => { if (ok) { game.P.Slots++; Save(); } });
            else if (!ads.IsReady) Ui.Text(new Rect(x,567,cw,44),"A drill or sparring uses one session.",15,Ui.Dim);
        }

        void DrawFights(float W)
        {
            var p = game.P;
            string stage = p.TournamentStage == 1 ? "QUARTER-FINAL" : p.TournamentStage == 2 ? "SEMI-FINAL" : p.TournamentStage == 3 ? "FINAL" : null;
            var kinds = p.Amateur
                ? new[] { (FightKind.Amateur, "AMATEUR BOUT", "3 short rounds. Learn the craft.", Icon.Glove, Ui.Blue, "FIGHT"),
                    (FightKind.Tournament, "AMATEUR TOURNAMENT", "Three wins in a row for a gold medal, $1,500 and 50 gems.", Icon.Cup, Ways[3].Hue, stage ?? "ENTER") }
                : new[] { (FightKind.Pro, "RANKED BOUT", "Climb the rankings and earn a purse.", Icon.Glove, Ui.Blue, "FIGHT"),
                    (FightKind.Title, "TITLE SHOT", "12 rounds against a champion.", Icon.Crown, Ui.Gold, "CHALLENGE"),
                    (FightKind.Defence, "DEFEND YOUR TITLE", "Defend at least every 9 months or be stripped.", Icon.Shield, Ui.Red, "DEFEND") };
            float cw = Mathf.Min(400, (W - 72) / 3), x = W / 2 - cw * 1.5f - 16; int n = 0;
            bool Slot(Icon sign, Color hue, string title, string note, string go, bool can, float done = -1)   // one thing to do next: its sign, what it is, and its button
            {
                var c = new Rect(x + n * (cw + 16), 146, cw, 486);
                using var enter = InterfaceMotion.Reveal(n++ * .05f, 0, 22);
                Ui.Card(c);
                Ui.Fill(new Rect(c.x + 30, c.y + 2, cw - 60, 3), hue);
                Ui.Glow(new Rect(c.center.x - 120, c.y + 2, 240, 190), new Color(hue.r, hue.g, hue.b, can ? .24f : .1f));
                Ui.Draw(new Rect(c.center.x - 52, c.y + 42, 104, 104), sign, can ? hue : new Color(hue.r, hue.g, hue.b, .4f));
                Ui.Text(new Rect(c.x + 6, c.y + 170, cw - 12, 40), title, cw < 340 ? 21 : 25, can ? Ui.Gold : Ui.Dim, bold: true);
                Ui.Text(new Rect(c.x + 24, c.y + 220, cw - 48, 96), note, 16, can || done >= 0 ? Ui.Dim : new Color(1f, 0.6f, 0.3f), TextAnchor.UpperCenter);
                if (done >= 0) Ui.Bar(new Rect(c.x + 32, c.yMax - 128, cw - 64, 14), done, Ui.Gold);
                return Ui.Button(new Rect(c.x + 20, c.yMax - 94, cw - 40, 74), go, 24, can, can);
            }
            foreach (var (kind, label, hint, sign, hue, go) in kinds)
            {
                bool can = game.CanFight(kind, out var why);
                if (Slot(sign, hue, label, can ? hint : why, go, can)) pending = game.Start(kind);
            }
            if (p.Amateur && Slot(Icon.Crown, Ui.Gold, "TURN PROFESSIONAL", game.CanTurnPro ? "Purses, rankings and belts await." : "Win 5 amateur bouts (or reach age 19).\n" + p.AmateurWins + " of 5 won",
                "TURN PRO", game.CanTurnPro, Mathf.Clamp01(p.AmateurWins / 5f))) { game.TurnPro(); Save(); }
        }

        void DrawTape(float W)
        {
            var b = pending; var p = game.P;
            string head = b.Kind == FightKind.Title ? World.Short(b.Body) + " TITLE FIGHT" : b.Kind == FightKind.Defence ? World.Short(b.Body) + " TITLE DEFENCE" : b.Kind == FightKind.Pro ? "RANKED BOUT" : b.Kind == FightKind.Sparring ? "SPARRING" : b.Kind == FightKind.Tournament ? "TOURNAMENT" : "AMATEUR BOUT";
            Ui.Text(new Rect(0, 26, W, 56), head.ToUpper(), 40, Ui.Gold, bold: true);
            Ui.Text(new Rect(0, 84, W, 30), b.Config.Rounds + " rounds", 18, Ui.Dim, bold: true);

            var mine = PlayerLook(p);
            var foe = Look.For(b.Opponent != null ? b.Opponent.Name : b.Foe.Name, mine.Female);
            foe.Body = Physique.For(b.Foe.Name, (int)b.Class, mine.Female, b.Foe.Stats.Style);
            if (foe.Trunks == mine.Trunks) foe.Trunks = (foe.Trunks + 3) % Palette.Trunks.Length;
            float pw = Mathf.Min(520, W / 2 - 84);
            string myRecord = p.Amateur ? p.AmateurWins + " W  " + p.AmateurLosses + " L  •  amateur" : p.Wins + " W  " + p.Losses + " L  •  " + p.Kos + " KO  •  #" + game.Rank;
            FighterPanel(new Rect(W / 2 - 74 - pw, 132, pw, 352), mine, "YOU", Ui.Blue, b.Mine.Name, p.Belts.Count > 0 ? p.Belts[0] : null, myRecord, b.Mine.Stats, false, false);
            FighterPanel(new Rect(W / 2 + 74, 132, pw, 352), foe, "OPPONENT", Ui.Red, b.Foe.Name, b.Kind == FightKind.Title ? b.Body : null, b.Opponent != null ? RecordOf(b.Opponent) : b.Kind == FightKind.Sparring ? "sparring partner" : "amateur", b.Foe.Stats, true, false);
            Versus(W);

            if (Ui.Button(new Rect(W / 2 - 190, 540, 380, 92), "TOUCH GLOVES", 32, true))
            {
                bout = b; pending = null;
                BeginBout(b, mine, foe, false);
            }
            BackArrow();
        }

        void FinishCareerFight(int winner, Method method)
        {
            var e = fp.Engine; var f = e.F[0];
            game.Finish(bout, winner, method, 100f - f.Health, f.KnockdownsFight, f.Landed, f.Thrown);
            bout = null; Save(); state = State.Career;
        }

        static (Icon sign, Color hue) Ware(Category c) => c switch
        {
            Category.Gloves => (Icon.Glove, Ui.Red), Category.Headgear => (Icon.Shield, Ui.Blue), Category.Shorts => (Icon.Trunks, Ways[6].Hue), Category.Trainer => (Icon.Watch, Ui.Green),
            Category.GymUpgrade => (Icon.Dumbbell, Ui.Gold), Category.Car => (Icon.Car, Ways[4].Hue), Category.House => (Icon.House, Ways[3].Hue), _ => (Icon.Heart, new Color(1f, .45f, .6f)),
        };

        void DrawShop(float W)
        {
            var p = game.P; float w = Mathf.Min(1390, W - 40), x = W / 2 - w / 2;
            int cols = W < 1100 ? 4 : 7, per = cols * 2, pages = (Shop.Catalog.Count + per - 1) / per;   // a squarer screen turns the shelf into two pages
            shopPage = Mathf.Min(shopPage, pages - 1);
            const float th = 218; float tw = (w - 12 * (cols - 1)) / cols;
            for (int i = 0; i < per && shopPage * per + i < Shop.Catalog.Count; i++)
            {
                using var entry = InterfaceMotion.Reveal(i * .022f, 0, 18);
                var it = Shop.Catalog[shopPage * per + i]; var (sign, hue) = Ware(it.Category);
                var c = new Rect(x + i % cols * (tw + 12), 138 + i / cols * (th + 12), tw, th);
                bool owned = p.Owned.Contains(it.Id) && !it.Repeatable, locked = p.Level < it.MinLevel, gems = it.Currency == Currency.Gems;
                bool afford = gems ? p.Gems >= it.Price : p.Money >= it.Price;
                var tint = locked ? new Color(hue.r, hue.g, hue.b, .35f) : hue;
                Ui.Card(c);
                Ui.Fill(new Rect(c.x + 22, c.y + 2, tw - 44, 3), tint);
                if (!locked) Ui.Glow(new Rect(c.center.x - 66, c.y, 132, 96), new Color(hue.r, hue.g, hue.b, .2f));
                Ui.Draw(new Rect(c.center.x - 27, c.y + 14, 54, 54), sign, tint);
                Ui.Text(new Rect(c.x + 6, c.y + 69, tw - 12, 38), it.Name, tw < 175 ? 14 : 15, locked ? Ui.Dim : Color.white, bold: true);
                Ui.Text(new Rect(c.x + 6, c.y + 110, tw - 12, 18), it.Bonus.HasValue ? "+" + it.BonusAmount + " " + it.Bonus.ToString().ToUpper() : it.Category == Category.GymUpgrade ? "+1 GYM LEVEL"
                    : it.Category == Category.Charity ? "+15 FAME" : "ESTATE", 12, locked ? Ui.Dim : Ui.Green, bold: true);
                Ui.Text(new Rect(c.x + 6, c.y + 128, tw - 12, 24), it.Price == 0 ? "Free" : gems ? it.Price + " gems" : "$" + it.Price.ToString("N0"), 16, gems ? new Color(.5f, .86f, 1f) : Ui.Gold, bold: true);
                if (Ui.Button(new Rect(c.x + 10, c.yMax - 58, tw - 20, 46), owned ? "OWNED" : locked ? "LEVEL " + it.MinLevel : "BUY", 16, afford && !owned && !locked, !owned && !locked)) { game.Buy(it); Save(); }
            }
            const float by = 138 + th * 2 + 12 + 10;
            if (pages > 1) shopPage = Ui.Choice(new Rect(x, by, 260, 40), shopPage, Enumerable.Range(1, pages).Select(n => "Page " + n).ToArray());
            Ui.Text(new Rect(pages > 1 ? x + 276 : x, by, pages > 1 ? w - 276 : w, 40), "Gear bonuses are capped by your level. Gem packs arrive with the store release.", 14, Ui.Dim);
        }

        void DrawRank(float W)
        {
            var d = game.Division; var list = d.Rankings.ToList(); float x = W / 2 - 470;
            Ui.Text(new Rect(0, 130, W, 26), string.Join("      ", d.Belts.Select(kv => World.Short(kv.Key) + " champion: " + kv.Value.Name)), 16, Ui.Gold);
            int me = list.IndexOf(game.Me);
            for (int row = 0; row < 14; row++)
            {
                int i = row; if (me >= 14 && row >= 11) i = me - 1 + (row - 11); if (i >= list.Count) break;
                using var entry = InterfaceMotion.Reveal(row*.016f,-35,0);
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
            var p = game.P; float cw = Mathf.Min(500, (W - 56) / 2), iw = cw - 40, x = W / 2 - cw + 12, x2 = W / 2 + 28; var rule = new Color(1, 1, 1, .1f);
            Ui.Card(new Rect(x - 20, 138, cw, 500));
            Ui.Text(new Rect(x, 148, iw, 28), "MANAGER", 18, Ui.Gold, bold: true);
            for (int i = 0; i < 3; i++) if (Ui.Button(new Rect(x, 182 + i * 50, iw, 44), Manager.Names[i], 15, p.Manager == i)) { p.Manager = i; Save(); }
            var sponsor = Sponsors.Name(p);
            Ui.Text(new Rect(x, 334, iw, 28), sponsor == null ? "No sponsor yet (turn pro, reach level 5)" : "Sponsor: " + sponsor + "  $" + Sponsors.Monthly(p).ToString("N0") + " a month", 16, Ui.Gold);
            Ui.Fill(new Rect(x, 370, iw, 2), rule);
            var estate = Shop.Catalog.Where(i => p.Owned.Contains(i.Id) && (i.Category == Category.Car || i.Category == Category.House || i.Category == Category.Charity)).Select(i => i.Name).ToList();
            Ui.Text(new Rect(x, 380, iw, 20), "ESTATE", 12, Ui.Dim, bold: true);
            Ui.Text(new Rect(x, 402, iw, 50), (estate.Count > 0 ? string.Join(", ", estate) : "Nothing yet") + "\nGym level " + p.GymLevel + "   •   Medals " + p.Medals + "   •   Wear " + Mathf.RoundToInt(p.Damage) + "/200", 16);
            Ui.Fill(new Rect(x, 462, iw, 2), rule);
            Ui.Text(new Rect(x, 472, iw, 20), "WEIGHT CLASS", 12, Ui.Dim, bold: true);
            if (Ui.Button(new Rect(x, 498, iw / 2 - 4, 50), "MOVE DOWN", 16, enabled: game.CanMoveWeight(-1))) { game.MoveWeight(-1); Save(); }
            if (Ui.Button(new Rect(x + iw / 2 + 4, 498, iw / 2 - 4, 50), "MOVE UP", 16, enabled: game.CanMoveWeight(1))) { game.MoveWeight(1); Save(); }
            Ui.Text(new Rect(x, 554, iw, 60), "Pros at level 5+, once every 6 months.\nTitles are vacated.", 14, Ui.Dim);

            using var legacyPanel = InterfaceMotion.Reveal(.06f,26,0);
            Ui.Card(new Rect(x2 - 20, 138, cw, 500));
            Ui.Text(new Rect(x2, 148, iw, 28), "HALL OF FAME", 18, Ui.Gold, bold: true);
            if (p.HallOfFame.Count == 0) Ui.Draw(new Rect(x2 + iw / 2 - 44, 258, 88, 88), Icon.Crown, new Color(1, 1, 1, .07f));
            Ui.Text(new Rect(x2, 186, iw, 200), p.HallOfFame.Count == 0 ? "Retired fighters in your line are remembered here." : string.Join("\n", p.HallOfFame.Skip(Mathf.Max(0, p.HallOfFame.Count - 7))), 16, p.HallOfFame.Count == 0 ? Ui.Dim : Color.white, TextAnchor.UpperCenter);
            bool can = Legacy.CanRetire(p) && p.TournamentStage == 0;
            Ui.Fill(new Rect(x2, 394, iw, 2), rule);
            Ui.Text(new Rect(x2, 400, iw, 40), can ? (confirmRetire ? "Retiring is permanent. Choose who comes next:" : "Hang up the gloves") : "Retirement opens at 28,\nor after heavy wear or great fame", 14, Ui.Dim);
            if (!confirmRetire) { if (Ui.Button(new Rect(x2, 446, iw, 50), "RETIRE", 18, enabled: can)) confirmRetire = true; return; }
            if (Ui.Button(new Rect(x2, 444, iw, 42), "Pass on to a son", 16)) Retire(false, Gender.Male);
            if (Ui.Button(new Rect(x2, 490, iw, 42), "Pass on to a daughter", 16)) Retire(false, Gender.Female);
            if (Ui.Button(new Rect(x2, 536, iw, 42), "Become a coach (keep your wealth)", 16)) Retire(true, p.Gender);
            if (Ui.Button(new Rect(x2, 582, iw, 42), "Cancel", 15)) confirmRetire = false;
        }

        void Retire(bool coach, Gender g) { game.Retire(coach, g, System.Environment.TickCount); confirmRetire = false; tab = 0; Save(); }
    }
}
