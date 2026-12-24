using UnityEngine;

namespace Pugnora.Game
{
    /// The home screen: the game's badge top left, coins and settings top right, the club and the rewards in the bottom corners,
    /// and the ways to play standing round a lazy Susan that the player turns. The table's arithmetic is in Turntable.cs.
    public sealed partial class Hud
    {
        /// A way to play: one place at the table.
        readonly struct Way
        {
            public readonly string Title, Go, About; public readonly Icon Sign; public readonly Color Hue;
            public Way(string title, Icon sign, Color hue, string go, string about) { Title = title; Sign = sign; Hue = hue; Go = go; About = about; }
        }

        // In the order they stand round the table: the next one waits on the right.
        static readonly Way[] Ways =
        {
            new Way("CAREER", Icon.Crown, Ui.Gold, "CONTINUE CAREER", "From a sixteen-year-old amateur to world champion.\nTrain, climb the rankings, take the belts."),
            new Way("QUICK FIGHT", Icon.Bolt, Ui.Red, "FIGHT NOW", "Three rounds against a club rival, straight to the bell.\nWin, lose or draw, coins go to your club."),
            new Way("EXHIBITION", Icon.Glove, Ui.Blue, "PICK THE BOXERS", "Any two boxers from any weight class.\nYou set the rounds, the difficulty and whether a belt is at stake."),
            new Way("TOURNAMENTS", Icon.Cup, new Color(.74f, .54f, 1f), "CHOOSE A CUP", "The four-boxer Knockout Cup on your own,\nor a Rivalry Cup against a friend."),
            new Way("1 V 1  •  WI-FI", Icon.Wifi, new Color(.3f, .86f, .96f), "OPEN A ROOM", "Two phones, two players, one ring.\nA private room on the same Wi-Fi."),
            new Way("SPARRING", Icon.Bag, Ui.Green, "START SPARRING", "Two short rounds with nothing at stake.\nThe place to work on your timing."),
            new Way("DAILY CHALLENGE", Icon.Calendar, new Color(1f, .56f, .2f), "TODAY'S FIGHT", "One round, sixty seconds, a new opponent every day.\nThe first win of the day pays a bonus."),
        };

        const int Places = 7;
        const float TileW = 220, TileH = 196, TableY = 470, TableDeep = 92, PlaceTurn = 2f * Mathf.PI / Places;
        static float TableReach => Mathf.Clamp(Ui.W * .31f, 270f, 420f);   // how far left and right the tiles travel

        float spin, spinSpeed, spinRest, lastSpin, pressSpin, pressedAt, chosenAt, notedAt = -9;
        bool turning, slid, tableSet; int chosen, passing, prizesWaiting; Vector2 pressAt;   // chosen: the way the headline and the gold button speak for
        readonly int[] order = new int[Places]; readonly float[] depth = new float[Places];
        readonly string[] wayNote = new string[Places]; string clubNote, prizeNote, coinNote;
        Texture2D badge;

        /// Everything drawn inside is scaled about a point. A shape is a texture made for its size on screen, so the tiles are all
        /// drawn at one size and brought to their place this way instead of being asked for at a new size every frame.
        readonly struct At : System.IDisposable
        {
            readonly Matrix4x4 was;
            public At(float x, float y, float wide, float tall)
            {
                was = GUI.matrix;
                GUI.matrix = was * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.identity, new Vector3(wide, tall, 1)) * Matrix4x4.Translate(new Vector3(-x, -y, 0));
            }
            public void Dispose() => GUI.matrix = was;
        }

        /// A picture from Resources as this device's menus must paint it (see Ui.Picture); null until the first frame has been looked at.
        static Texture2D Art(string name)
        {
            if (!Ui.Looked) return null;
            var file = Resources.Load<TextAsset>(name); var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false); Texture2D made = null;
            if (file != null && raw.LoadImage(file.bytes)) { made = Ui.Picture(raw.width, raw.height, raw.GetPixels32()); made.Apply(false, true); }
            Destroy(raw); return made;
        }

        /// Where a place's tile stands: the middle of its bottom edge, its size against the one in front, and how near it is (1 front, -1 back).
        Vector2 Foot(int i, out float size, out float near)
        {
            Turntable.Place(spin, i, Places, out float across, out near);
            size = Mathf.Lerp(.5f, 1f, Mathf.Pow((near + 1) * .5f, 1.15f));
            return new Vector2(Ui.W * .5f + TableReach * across, TableY + TableDeep * near);
        }

        void DrawMenu(float W)
        {
            var e = Event.current;
            // The press that brought the player here (the tap on the welcome screen is taken as it goes down) must not land on whatever
            // has just appeared under the finger: the gold button sits where "tap to start" was.
            if (e.isMouse && InterfaceMotion.Age < .3f) e.Use();
            Ui.Fade(new Rect(-200, -80, W + 400, 270), new Color(.008f, .011f, .034f, .78f));
            Ui.Fade(new Rect(-200, 300, W + 400, 520), new Color(.008f, .011f, .034f, .96f), true);
            InterfaceMotion.Lights(W, true);
            HomeNotes();
            if (e.type == EventType.Repaint) PaintTable(W);
            HomeBar(W); HomeHeadline(W); HomeDock(W);   // the buttons take their presses first; what is left belongs to the table
            if (e.type == EventType.MouseDown && !turning && e.mousePosition.y > 262 && e.mousePosition.y < 612 && Mathf.Abs(e.mousePosition.x - W * .5f) < TableReach + 150)
            { turning = true; slid = false; pressAt = e.mousePosition; pressedAt = Time.unscaledTime; pressSpin = spin; spinSpeed = 0; e.Use(); }
        }

        /// The lines that change with the save. The ranking and the rewards count are worked out afresh each time they are asked for,
        /// so they are read once a second (and at once on arriving), not on every repaint.
        void HomeNotes()
        {
            if (Time.unscaledTime - notedAt < 1f && InterfaceMotion.Age > .1f) return;
            notedAt = Time.unscaledTime;
            var p = game?.P;
            wayNote[0] = p == null ? "NEW BOXER" : p.Amateur ? "AMATEUR  •  " + p.AmateurWins + " W  " + p.AmateurLosses + " L"
                : (p.Belts.Count > 0 ? "CHAMPION" : "RANK #" + game.Rank) + "  •  " + p.Wins + " W  " + p.Losses + " L";
            wayNote[1] = "WIN 50 COINS";
            wayNote[2] = "MEN  •  WOMEN  •  9 CLASSES";
            wayNote[3] = club.Cups == 0 ? "+100 COINS FOR THE CUP" : club.Cups + (club.Cups == 1 ? " CUP WON" : " CUPS WON");
            wayNote[4] = "TWO PLAYERS";
            wayNote[5] = "NO RECORD KEPT";
            wayNote[6] = club.LastDaily >= Today ? "BONUS CLAIMED" : "+75 COINS TODAY";
            coinNote = club.Coins.ToString("N0");
            clubNote = club.Wins + " W   " + club.Losses + " L   " + club.Draws + " D   •   " + club.Cups + (club.Cups == 1 ? " CUP" : " CUPS");
            var prizes = Prizes; prizesWaiting = prizes.Waiting; int streak = prizes.Standing;
            prizeNote = streak > 0 ? streak + " DAY STREAK" + (prizes.CardReady ? "  •  KEEP IT ALIVE" : "") : "START A STREAK TODAY";
        }

        void PaintTable(float W)
        {
            float cx = W * .5f, wide = TableReach + 118, deep = TableDeep + 36; var hue = Ways[chosen].Hue;
            using var enter = new InterfaceMotion.Layer(InterfaceMotion.Progress(.05f, .5f), 0, 46);
            // the hall falls dark behind the table, the chosen way's colour pools under it, and the tray casts its shadow
            Ui.Glow(new Rect(cx - wide * 1.45f, TableY - deep * 2.5f, wide * 2.9f, deep * 5.6f), new Color(.004f, .006f, .02f, .93f));
            Ui.Glow(new Rect(cx - wide * 1.15f, TableY - deep * 1.3f, wide * 2.3f, deep * 3.5f), new Color(hue.r, hue.g, hue.b, .34f));
            Ui.Glow(new Rect(cx - wide * 1.06f, TableY - deep * .55f, wide * 2.12f, deep * 2.5f), new Color(0, 0, 0, .9f));
            Ui.Tray(new Rect(cx - wide, TableY - deep, wide * 2, deep * 2), 15);
            for (int k = 0; k < Places * 3; k++)   // studs on the rim go round with it: a big one at each place
            {
                float a = (k / 3f - spin) * PlaceTurn, lit = (Mathf.Cos(a) + 1) * .5f; bool place = k % 3 == 0;
                Ui.Disc(new Vector2(cx + (wide - 30) * Mathf.Sin(a), TableY + (deep - 9) * Mathf.Cos(a)), (place ? 4.2f : 2.2f) * Mathf.Lerp(.55f, 1f, lit),
                    place ? new Color(1f, .8f, .3f, .35f + .6f * lit) : new Color(.75f, .82f, 1f, .12f + .3f * lit));
            }
            for (int i = 0; i < Places; i++)   // furthest first
            {
                float near = Mathf.Cos((i - spin) * PlaceTurn); int k = i;
                for (; k > 0 && depth[k - 1] > near; k--) { depth[k] = depth[k - 1]; order[k] = order[k - 1]; }
                depth[k] = near; order[k] = i;
            }
            float settled = 1f - Mathf.Clamp01(Mathf.Abs(spin - Mathf.Round(spin)) * 5f);   // the gold frame closes on the front tile as the table comes to rest
            for (int k = 0; k < Places; k++) PaintTile(order[k], order[k] == passing ? settled : 0);
        }

        void PaintTile(int i, float framed)
        {
            var foot = Foot(i, out float size, out float near); var way = Ways[i]; float lit = (near + 1) * .5f;
            Ui.Glow(new Rect(foot.x - 104 * size, foot.y - 15 * size, 208 * size, 32 * size), new Color(0, 0, 0, .75f));   // it stands on the table
            using var placed = new At(foot.x, foot.y, size, size);
            var r = new Rect(foot.x - TileW * .5f, foot.y - TileH, TileW, TileH);
            Ui.Card(r, new Color(.03f, .04f, .075f));   // solid: a panel lets a third of what is behind it through, and here that is another tile's writing
            Ui.Card(r);
            if (framed > 0) { var was = GUI.color; GUI.color = new Color(was.r, was.g, was.b, was.a * framed); Ui.Highlight(r); GUI.color = was; }
            Ui.Fill(new Rect(r.x + 30, r.y + 2, r.width - 60, 3), way.Hue);
            Ui.Glow(new Rect(r.center.x - 84, r.y - 6, 168, 142), new Color(way.Hue.r, way.Hue.g, way.Hue.b, .2f));
            if (i == 0 && game != null) DrawFace(new Rect(r.center.x - 47, r.y + 20, 94, 94), PlayerLook(game.P), Ui.Gold);
            else Ui.Draw(new Rect(r.center.x - 40, r.y + 28, 80, 80), way.Sign, way.Hue);
            Ui.Text(new Rect(r.x + 4, r.y + 119, r.width - 8, 34), way.Title, 19, Color.white, bold: true);
            Ui.Text(new Rect(r.x + 4, r.y + 152, r.width - 8, 26), wayNote[i], 12, way.Hue, bold: true);
            if (lit < .999f) Ui.Card(r, new Color(.012f, .016f, .04f, (1 - lit) * .58f));   // further round the table is further into the dark
        }

        void HomeBar(float W)
        {
            if (badge == null) badge = Art("Icon");
            using (InterfaceMotion.Reveal(.02f, -26, 0))
            {
                if (badge != null) GUI.DrawTexture(new Rect(20, 16, 60, 60), badge);
                Ui.Text(new Rect(92, 12, 300, 44), "PUGNORA", 34, Ui.Gold, TextAnchor.MiddleLeft, true, true);
                Ui.Text(new Rect(94, 52, 300, 18), "TRAIN.  FIGHT.  BECOME CHAMPION.", 11, Color.white, TextAnchor.MiddleLeft, true, true);
                float streak = 62 * InterfaceMotion.Progress(.16f, .5f);
                Ui.Fill(new Rect(94, 73, streak, 3), Ui.Blue); Ui.Fill(new Rect(94 + streak, 73, streak, 3), Ui.Red);
            }
            using (InterfaceMotion.Reveal(.08f, 26, 0))
            {
                if (IconButton(new Rect(W - 78, 16, 58, 58), Icon.Gear, 32)) { mixing = confirmDelete = false; state = State.Settings; }
                var purse = new Rect(W - 240, 20, 150, 50);   // the coins are spent at the club
                if (Ui.Button(purse, "")) state = State.Club;
                Ui.Disc(new Vector2(purse.x + 27, purse.center.y), 13, Ui.Gold); Ui.Ring(new Vector2(purse.x + 27, purse.center.y), 9, .22f, new Color(.56f, .36f, .04f));
                Ui.Text(new Rect(purse.x + 48, purse.y, purse.width - 58, purse.height), coinNote, 21, Color.white, TextAnchor.MiddleLeft, true);
            }
        }

        void HomeHeadline(float W)
        {
            var way = Ways[chosen]; float half = Mathf.Min(340, W * .27f);
            using var enter = InterfaceMotion.Reveal(.06f, 0, -18);
            using var change = new InterfaceMotion.Layer(InterfaceMotion.Ease(Time.unscaledTime - chosenAt, .22f), 0, 9);
            Ui.Text(new Rect(W * .5f - half, 92, half * 2, 66), way.Title, half < 300 ? 40 : 50, Ui.Gold, bold: true, shadow: true);
            Ui.Text(new Rect(W * .5f - half, 160, half * 2, 52), way.About, half < 300 ? 14 : 16, Color.white, TextAnchor.UpperCenter, shadow: true);   // on a tablet's squarer screen the two faces stand closer
        }

        void HomeDock(float W)
        {
            float mid = W * .5f, tip = Mathf.Max(34, mid - TableReach - 158);
            using (InterfaceMotion.Reveal(.22f))
            {
                if (IconButton(new Rect(tip - 26, TableY - 26, 52, 52), Icon.Left)) spinRest = Mathf.Round(spinRest) - 1;
                if (IconButton(new Rect(W - tip - 26, TableY - 26, 52, 52), Icon.Right)) spinRest = Mathf.Round(spinRest) + 1;
            }
            using (InterfaceMotion.Reveal(.16f, -22, 12))
            {
                var r = new Rect(20, 626, 262, 76);
                if (Ui.Button(r, "")) state = State.Club;
                Ui.Draw(new Rect(r.x + 16, r.y + 20, 36, 36), Icon.Dumbbell, Ui.Gold);
                Ui.Text(new Rect(r.x + 64, r.y + 10, r.width - 72, 30), "BOXING CLUB", 18, Color.white, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(r.x + 64, r.y + 40, r.width - 72, 24), clubNote, 12, Ui.Dim, TextAnchor.MiddleLeft, true);
            }
            using (InterfaceMotion.Reveal(.2f, 22, 12))
            {
                var r = new Rect(W - 282, 626, 262, 76); bool waiting = prizesWaiting > 0;
                if (waiting) Ui.Glow(new Rect(r.x - 34, r.y - 26, r.width + 68, r.height + 52), new Color(1, .56f, .14f, .3f + .16f * Mathf.Sin(InterfaceMotion.TimeAtRest * 3f)));
                if (Ui.Button(r, "")) state = State.Rewards;
                Ui.Draw(new Rect(r.x + 16, r.y + 19, 38, 38), Icon.Gift, waiting ? Ui.Gold : Color.white);
                Ui.Text(new Rect(r.x + 64, r.y + 10, r.width - 72, 30), "REWARDS", 18, waiting ? Ui.Gold : Color.white, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(r.x + 64, r.y + 40, r.width - 72, 24), prizeNote, 12, Ui.Dim, TextAnchor.MiddleLeft, true);
                if (waiting)
                {   // how many are waiting to be opened or claimed
                    Ui.Disc(new Vector2(r.xMax - 10, r.y + 8), 15, Ui.Red);
                    Ui.Text(new Rect(r.xMax - 26, r.y - 8, 32, 32), prizesWaiting.ToString(), 15, Color.white, bold: true);
                }
            }
            using (InterfaceMotion.Reveal(.12f, 0, 22))
            {
                Ui.Glow(new Rect(mid - 250, 588, 500, 132), new Color(1, .56f, .14f, .3f + .14f * (.5f + .5f * Mathf.Sin(InterfaceMotion.TimeAtRest * 2.2f))));
                if (Ui.Button(new Rect(mid - 190, 622, 380, 64), chosen == 0 && game == null ? "START A CAREER" : Ways[chosen].Go, 25, true)) Enter(chosen);
                for (int i = 0; i < Places; i++)
                    Ui.Disc(new Vector2(mid + (i - (Places - 1) * .5f) * 18, 703), i == chosen ? 4.5f : 3f, i == chosen ? Ui.Gold : new Color(1, 1, 1, .3f));
            }
        }

        void Enter(int way)
        {
            PlayerPrefs.SetInt("home", way);   // the table is found as it was left
            switch (way)
            {
                case 0: state = game == null ? State.Create : State.Career; break;
                case 1: Solo(EventMode.Quick); break;
                case 2: state = State.Exhibition; break;
                case 3: state = State.Cups; break;
                case 4: OpenRoom(false, false); break;
                case 5: Solo(EventMode.Spar); break;
                default: state = State.Daily; break;
            }
        }

        /// Called every frame: the hand on the table, the table coming to rest, and the click as each place passes the front.
        void TurnTable()
        {
            if (state != State.Menu) { turning = false; return; }
            if (!tableSet)
            {   // it swings round to the place it was left at
                tableSet = true; spinRest = chosen = Mathf.Clamp(PlayerPrefs.GetInt("home", 0), 0, Places - 1);
                spin = lastSpin = spinRest - (InterfaceMotion.Reduced ? 0 : 1.4f); passing = Turntable.Front(spin, Places);
            }
            float dt = Time.unscaledDeltaTime;
            if (turning)
            {
                var safe = Ui.Safe;   // the finger, on the menus' own canvas (see Ui.Begin)
                var at = new Vector2((Input.mousePosition.x - safe.x) / Ui.Scale, (safe.yMax - Input.mousePosition.y) / Ui.Scale);
                if (Input.GetMouseButton(0))
                {
                    slid |= Mathf.Abs(at.x - pressAt.x) > 12;
                    spin = pressSpin - (at.x - pressAt.x) * 1.5f / (TableReach * PlaceTurn);   // the table turns half as far again as the tile under the finger travels: a short pull is enough
                    if (dt > 0) spinSpeed = Mathf.Lerp(spinSpeed, (spin - lastSpin) / dt, .5f);
                }
                else
                {
                    turning = false;
                    if (slid || Time.unscaledTime - pressedAt > .6f) spinRest = Turntable.Land(spin, spinSpeed, pressSpin);
                    else Tapped(pressAt);
                }
            }
            else if (InterfaceMotion.Reduced) { spin = spinRest; spinSpeed = 0; }
            else Turntable.Step(ref spin, ref spinSpeed, spinRest, dt);
            lastSpin = spin;
            // Under the hand the headline follows the table; let go, sent round by a tap or an arrow, it names where the table is going.
            int now = Turntable.Front(turning ? spin : spinRest, Places);
            if (now != chosen) { chosen = now; chosenAt = Time.unscaledTime; }
            now = Turntable.Front(spin, Places);
            if (now == passing) return;
            passing = now; Sfx.Play("tick", .3f, 1.3f); if (FightPresenter.Haptics) Haptic.Tap(0);   // a click as each place passes the front
        }

        /// A tap: the tile in front is entered, any other is brought round to the front.
        void Tapped(Vector2 at)
        {
            for (int k = Places - 1; k >= 0; k--)   // nearest first, as they were last painted
            {
                int i = order[k]; var foot = Foot(i, out float size, out _);
                if (!new Rect(foot.x - TileW * size * .5f, foot.y - TileH * size, TileW * size, TileH * size).Contains(at)) continue;
                InterfaceMotion.Touch(at); Sfx.Play("tick", .5f);
                if (i == passing && Mathf.Abs(spin - spinRest) < .2f) Enter(i); else spinRest = Turntable.Toward(spin, i, Places);
                return;
            }
        }
    }
}
