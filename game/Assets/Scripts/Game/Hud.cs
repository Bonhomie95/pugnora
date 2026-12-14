using System.Linq;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Menu, settings, exhibition, fight HUD and result. Career screens are in CareerScreens.cs.
    public sealed partial class Hud : MonoBehaviour
    {
        enum State { Menu, Settings, Exhibition, Fight, Result, Create, Career }
        State state = State.Menu; FightPresenter fp; float difficulty = 0.4f; int rounds = 3;
        World exWorld; int exGender, exClass = (int)WeightClass.Welterweight, exMe = 7, exFoe; bool exTitle; bool confirmDelete;
        static readonly string[] MethodNames = { "", "KNOCKOUT", "TECHNICAL KNOCKOUT", "UNANIMOUS DECISION", "SPLIT DECISION", "MAJORITY DECISION", "DRAW" };

        void Awake()
        {
            fp = GetComponent<FightPresenter>();
            fp.Input.Scheme = (Scheme)PlayerPrefs.GetInt("scheme", 0); fp.Cam = (CamMode)PlayerPrefs.GetInt("cam", 0);
            FightPresenter.AutoLevel = PlayerPrefs.GetInt("auto", 1) == 1; FightPresenter.Haptics = PlayerPrefs.GetInt("haptics", 1) == 1;
            AudioListener.volume = PlayerPrefs.GetFloat("vol", 1f); difficulty = PlayerPrefs.GetFloat("diff", 0.4f); rounds = PlayerPrefs.GetInt("rounds", 3);
            game = SaveSystem.Load(Application.persistentDataPath);
        }

        void SavePrefs()
        {
            PlayerPrefs.SetInt("scheme", (int)fp.Input.Scheme); PlayerPrefs.SetInt("cam", (int)fp.Cam); PlayerPrefs.SetFloat("diff", difficulty); PlayerPrefs.SetInt("rounds", rounds);
            PlayerPrefs.SetInt("auto", FightPresenter.AutoLevel ? 1 : 0); PlayerPrefs.SetInt("haptics", FightPresenter.Haptics ? 1 : 0); PlayerPrefs.SetFloat("vol", AudioListener.volume); PlayerPrefs.Save();
        }

        void OnGUI()
        {
            Ui.Begin();
            float W = Ui.W;
            switch (state)
            {
                case State.Menu: DrawMenu(W); break;
                case State.Settings: DrawSettings(W); break;
                case State.Exhibition: DrawExhibition(W); break;
                case State.Create: DrawCreate(W); break;
                case State.Career: DrawCareer(W); break;
                default: DrawFight(W); if (state == State.Result) DrawResult(W); break;
            }
            fp.UiBlocks = state != State.Fight;
        }

        void Title(float W, string s) { Ui.Backdrop(Ui.Back); Ui.Text(new Rect(0, 24, W, 60), s, 44, Ui.Gold, bold: true); }
        bool BackButton() => Ui.Button(new Rect(20, 650, 160, 52), "BACK");

        void DrawMenu(float W)
        {
            Ui.Backdrop(new Color(0.02f, 0.025f, 0.05f, 0.82f));
            Ui.Text(new Rect(0, 90, W, 130), "PUGNORA", 104, Ui.Gold, bold: true);
            Ui.Text(new Rect(0, 216, W, 30), "TRAIN.  FIGHT.  BECOME CHAMPION.", 20, Ui.Dim);
            float x = W / 2 - 200;
            if (Ui.Button(new Rect(x, 290, 400, 84), game == null ? "NEW CAREER" : "CONTINUE CAREER", 30, true)) state = game == null ? State.Create : State.Career;
            if (Ui.Button(new Rect(x, 390, 400, 72), "EXHIBITION", 26)) state = State.Exhibition;
            if (Ui.Button(new Rect(x, 478, 400, 60), "SETTINGS", 22)) { confirmDelete = false; state = State.Settings; }
            if (game != null) Ui.Text(new Rect(0, 560, W, 30), game.P.Name + (game.P.Amateur ? "  •  amateur " + game.P.AmateurWins + "-" + game.P.AmateurLosses : "  •  " + game.P.Wins + "-" + game.P.Losses + "-" + game.P.Draws + "  •  rank #" + game.Rank), 18, Ui.Dim);
        }

        void DrawSettings(float W)
        {
            Title(W, "SETTINGS");
            float x = W / 2 - 300;
            Ui.Text(new Rect(x, 110, 600, 24), "Controls", 18, Ui.Dim);
            fp.Input.Scheme = (Scheme)Ui.Choice(new Rect(x, 138, 600, 50), (int)fp.Input.Scheme, "Swipe", "Buttons", "Tactical");
            Ui.Text(new Rect(x, 194, 600, 52), Help(fp.Input.Scheme), 16, Ui.Dim);
            Ui.Text(new Rect(x, 258, 600, 24), "Camera (also switchable mid-fight)", 18, Ui.Dim);
            fp.Cam = (CamMode)Ui.Choice(new Rect(x, 286, 600, 50), (int)fp.Cam, "3rd person", "1st person");
            Ui.Text(new Rect(x, 352, 600, 24), "Vibration", 18, Ui.Dim);
            FightPresenter.Haptics = Ui.Choice(new Rect(x, 380, 600, 50), FightPresenter.Haptics ? 1 : 0, "Off", "On") == 1;
            Ui.Text(new Rect(x, 446, 600, 24), "Volume", 18, Ui.Dim);
            AudioListener.volume = Ui.Slider(new Rect(x, 478, 600, 24), AudioListener.volume);
            if (Ui.Button(new Rect(x, 524, 292, 46), "Show fight tutorial again", 16)) PlayerPrefs.SetInt("tutorial", 0);
            if (game != null && Ui.Button(new Rect(x + 308, 524, 292, 46), confirmDelete ? "TAP AGAIN TO DELETE" : "Delete career", 16))
            {
                if (confirmDelete) { SaveSystem.Delete(Application.persistentDataPath); game = null; confirmDelete = false; }
                else confirmDelete = true;
            }
            if (BackButton()) { SavePrefs(); state = State.Menu; }
        }

        static string Help(Scheme s) =>
            s == Scheme.Swipe ? "Right side: swipe up = jab / cross, sideways = hook, down = uppercut, tap = jab. Left side: hold to guard, flick sideways to slip, up or down to step."
            : s == Scheme.Buttons ? "Punch buttons on the right; guard, slip and step buttons on the left."
            : "Tap the right side to punch (the best punch for the range is picked), tap the left side to slip. You guard automatically.";

        bool Stepper(Rect r, string text, ref int v, int count)
        {
            bool changed = false;
            if (Ui.Button(new Rect(r.x, r.y, 56, r.height), "<", 24)) { v = (v + count - 1) % count; changed = true; }
            Ui.Card(new Rect(r.x + 62, r.y, r.width - 124, r.height));
            Ui.Text(new Rect(r.x + 66, r.y, r.width - 132, r.height), text, 18);
            if (Ui.Button(new Rect(r.xMax - 56, r.y, 56, r.height), ">", 24)) { v = (v + 1) % count; changed = true; }
            return changed;
        }

        void DrawExhibition(float W)
        {
            if (exWorld == null) exWorld = new World(2026);   // one fixed cast so exhibition names are familiar
            Title(W, "EXHIBITION");
            float x = W / 2 - 440;
            exGender = Ui.Choice(new Rect(x + 140, 96, 280, 46), exGender, "Men", "Women");
            Stepper(new Rect(x + 450, 96, 290, 46), ((WeightClass)exClass).ToString(), ref exClass, 9);
            var d = exWorld.Get((Gender)exGender, (WeightClass)exClass); var list = d.Rankings.ToList();
            if (exFoe == exMe) exFoe = (exMe + 1) % list.Count;
            var me = list[exMe]; var foe = list[exFoe];
            Ui.Text(new Rect(x, 156, 430, 24), "YOU FIGHT AS", 16, Ui.Dim);
            Ui.Text(new Rect(x + 450, 156, 430, 24), "OPPONENT", 16, Ui.Dim);
            Stepper(new Rect(x, 182, 430, 62), Tag(d, me, exMe), ref exMe, list.Count);
            Stepper(new Rect(x + 450, 182, 430, 62), Tag(d, foe, exFoe), ref exFoe, list.Count);

            var belt = d.Belts.FirstOrDefault(kv => kv.Value == foe).Key;
            Ui.Text(new Rect(x, 266, 880, 24), "Bout", 16, Ui.Dim);
            if (belt != null) exTitle = Ui.Choice(new Rect(x + 190, 292, 500, 46), exTitle ? 1 : 0, "Friendly", "For the " + World.Short(belt) + " title") == 1;
            else { exTitle = false; if (Ui.Button(new Rect(x + 190, 292, 500, 46), "Pick a champion to fight for a title (tap)", 16)) exFoe = list.IndexOf(d.Belts[World.Bodies[0]]); }
            Ui.Text(new Rect(x, 350, 880, 24), "Rounds", 16, Ui.Dim);
            int[] rs = { 3, 6, 12 };
            if (exTitle) Ui.Text(new Rect(x + 190, 376, 500, 46), "12 rounds (title fight)", 18);
            else rounds = rs[Ui.Choice(new Rect(x + 190, 376, 500, 46), System.Math.Max(0, System.Array.IndexOf(rs, rounds)), "3", "6", "12")];
            Ui.Text(new Rect(x, 434, 880, 24), "Opponent AI", 16, Ui.Dim);
            FightPresenter.AutoLevel = Ui.Choice(new Rect(x + 190, 460, 500, 46), FightPresenter.AutoLevel ? 0 : 1, "Adapts to you (" + Mathf.RoundToInt(FightPresenter.Adaptive.Rating * 100) + ")", "Fixed level") == 0;
            if (!FightPresenter.AutoLevel)
            {
                difficulty = Ui.Slider(new Rect(x + 190, 518, 400, 24), difficulty);
                Ui.Text(new Rect(x + 600, 516, 90, 26), Mathf.RoundToInt(difficulty * 100).ToString(), 18);
            }
            if (Ui.Button(new Rect(W / 2 - 160, 570, 320, 76), "FIGHT", 32, true)) StartExhibition();
            if (BackButton()) { SavePrefs(); state = State.Menu; }
        }

        static string Tag(Division d, Boxer b, int idx)
        {
            var belts = string.Join(" ", d.Belts.Where(kv => kv.Value == b).Select(kv => World.Short(kv.Key)));
            return "#" + (idx + 1) + "  " + b.Name + "\n" + b.Style + "  •  rating " + Mathf.RoundToInt(b.Rating) + (belts.Length > 0 ? "  •  " + belts + " champ" : "");
        }

        Bout exBout; Look exMeLook, exFoeLook; int exPlays;
        void StartExhibition()
        {
            SavePrefs();
            var d = exWorld.Get((Gender)exGender, (WeightClass)exClass); var list = d.Rankings.ToList(); var me = list[exMe]; var foe = list[exFoe];
            exBout = new Bout
            {
                Mine = new Fighter { Name = me.Name.ToUpper(), Stats = FighterStats.Uniform(me.Rating, me.Style) },
                Foe = new Fighter { Name = foe.Name.ToUpper(), Stats = FighterStats.Uniform(foe.Rating, foe.Style) },
                Config = new FightConfig { Rounds = exTitle ? 12 : rounds, RoundSeconds = 75f, Seed = ++exPlays * 7919 + exMe * 31 + exFoe },
                AiSkill = FightPresenter.AutoLevel ? FightPresenter.Adaptive.OpponentSkill() : difficulty,
                Body = exTitle ? d.Belts.FirstOrDefault(kv => kv.Value == foe).Key : null
            };
            exMeLook = Look.For(me.Name, exGender == 1); exFoeLook = Look.For(foe.Name, exGender == 1);
            if (exFoeLook.Trunks == exMeLook.Trunks) exFoeLook.Trunks = (exFoeLook.Trunks + 3) % Palette.Trunks.Length;
            BeginBout(exBout, exMeLook, exFoeLook, FightPresenter.AutoLevel);
        }

        void BeginBout(Bout b, Look me, Look foe, bool learn)
        {
            // fresh fighters every time so a rematch starts clean
            var mine = new Fighter { Name = b.Mine.Name, Stats = b.Mine.Stats }; var other = new Fighter { Name = b.Foe.Name, Stats = b.Foe.Stats };
            fp.Begin(mine, other, b.Config, b.AiSkill, me, foe, learn); state = State.Fight;
        }

        void DrawFight(float W)
        {
            var e = fp.Engine; if (e == null) return;
            if (e.Phase == Phase.Over) state = State.Result;
            var a = e.F[0]; var b = e.F[1];
            float bw = W / 2 - 110;
            Ui.Bar(new Rect(20, 16, bw, 26), a.Health / 100f, Ui.Red); Ui.Bar(new Rect(W - 20 - bw, 16, bw, 26), b.Health / 100f, Ui.Red);
            Ui.Bar(new Rect(20, 46, bw * a.Wind / 100f, 12), a.Stamina / a.Wind, Ui.Gold); Ui.Bar(new Rect(W - 20 - bw, 46, bw * b.Wind / 100f, 12), b.Stamina / b.Wind, Ui.Gold);
            if (a.Daze > 5) Ui.Bar(new Rect(20, 62, bw * 0.6f, 8), a.Daze / 100f, new Color(0.7f, 0.3f, 1f));
            Ui.Text(new Rect(20, 72, 320, 26), a.Name, 18, anchor: TextAnchor.MiddleLeft, bold: true);
            Ui.Text(new Rect(W - 340, 72, 320, 26), b.Name, 18, anchor: TextAnchor.MiddleRight, bold: true);
            float left = Mathf.Max(0, e.Config.RoundSeconds - e.RoundTime);
            Ui.Text(new Rect(W / 2 - 80, 8, 160, 34), "R" + e.Round + "/" + e.Config.Rounds, 28, bold: true);
            Ui.Text(new Rect(W / 2 - 80, 42, 160, 28), e.Phase == Phase.Break ? "BREAK" : Mathf.FloorToInt(left / 60) + ":" + (Mathf.FloorToInt(left) % 60).ToString("00"), 20);

            if (e.Phase != Phase.Break && Time.unscaledTime < fp.BannerUntil) Ui.Text(new Rect(0, 200, W, 100), fp.Banner, 64, Ui.Gold, bold: true);
            if (fp.CountShown >= 0 && !fp.Paused) Ui.Text(new Rect(0, 300, W, 130), fp.CountShown.ToString(), 110, Ui.Gold, bold: true);
            if (e.Phase == Phase.Counting && a.Down) Ui.Text(new Rect(0, 460, W, 40), "TAP FAST TO GET UP!", 30, bold: true);
            if (e.Phase != Phase.Over && a.Daze > 60) Ui.Fill(new Rect(0, 0, W, 720), new Color(0.6f, 0.1f, 0.8f, (a.Daze - 60) / 160f));
            if (e.Phase == Phase.Break) DrawCorner(W, e);

            if (e.Phase == Phase.Fighting)
            {
                if (fp.Input.Scheme == Scheme.Buttons) DrawButtons();
                var aim = ToGui(PlayerInput.AimRect());   // input handled by PlayerInput
                Ui.Card(aim, fp.Input.AimBody ? new Color(0.85f, 0.3f, 0.15f, 0.85f) : new Color(0.15f, 0.17f, 0.25f, 0.7f));
                Ui.Text(aim, fp.Input.AimBody ? "AIM: BODY" : "AIM: HEAD", 18, bold: true);
            }
            if (e.Phase != Phase.Over)
            {
                if (Ui.Button(new Rect(W / 2 - 62, 76, 124, 36), fp.Cam == CamMode.FirstPerson ? "1st PERSON" : "3rd PERSON", 14)) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;
                if (Ui.Button(new Rect(W - 230, 104, 100, 36), fp.Paused ? "RESUME" : "PAUSE", 14)) fp.Paused = !fp.Paused;
                if (Ui.Button(new Rect(W - 120, 104, 100, 36), "QUIT", 14)) QuitFight();
                if (fp.Paused) Ui.Text(new Rect(0, 290, W, 100), "PAUSED", 64, bold: true);
            }
            if (PlayerPrefs.GetInt("tutorial", 0) == 0 && e.Phase == Phase.Fighting && e.Round == 1)
            {
                if (e.RoundTime < 8f) Ui.Text(new Rect(60, 590, W - 120, 60), Help(fp.Input.Scheme), 18, Ui.Gold);
                else if (e.RoundTime < 16f) Ui.Text(new Rect(60, 590, W - 120, 60), "Raise your guard just before a punch lands to PARRY. Aim at the BODY to drain their stamina.", 18, Ui.Gold);
                else { PlayerPrefs.SetInt("tutorial", 1); }
            }
        }

        void DrawCorner(float W, FightEngine e)
        {
            Ui.Card(new Rect(W / 2 - 330, 250, 660, 220));
            Ui.Text(new Rect(W / 2 - 330, 262, 660, 34), "YOUR CORNER  •  next round in " + Mathf.CeilToInt(e.BreakLeft), 22, Ui.Gold, bold: true);
            if (e.F[0].CornerUsed) { Ui.Text(new Rect(W / 2 - 330, 340, 660, 40), "Done. Breathe.", 22); return; }
            if (Ui.Button(new Rect(W / 2 - 310, 320, 195, 120), "WATER\n+ stamina", 22)) e.CornerWork(0, Corner.Water);
            if (Ui.Button(new Rect(W / 2 - 97, 320, 195, 120), "ICE\n+ health", 22)) e.CornerWork(0, Corner.Ice);
            if (Ui.Button(new Rect(W / 2 + 116, 320, 195, 120), "CUTMAN\nclose a cut (" + e.F[0].Cuts + ")", 22, enabled: e.F[0].Cuts > 0)) e.CornerWork(0, Corner.Cutman);
        }

        static Rect ToGui(Rect screen)
        {
            var a = Screen.safeArea; float s = Ui.Scale;
            return new Rect((screen.x - a.x) / s, (a.yMax - screen.yMax) / s, screen.width / s, screen.height / s);
        }

        void DrawButtons()
        {
            var r = PlayerInput.ButtonRects(Screen.width, Screen.height);
            string[] n = { "GUARD", "SLIP <", "SLIP >", "IN", "OUT", "JAB", "CROSS", "L HOOK", "R HOOK", "UPPER" };
            for (int i = 0; i < r.Length; i++) { var g = ToGui(r[i]); Ui.Card(g, new Color(0.3f, 0.34f, 0.5f, 0.45f)); Ui.Text(g, n[i], 16, bold: true); }
        }

        void DrawResult(float W)
        {
            var e = fp.Engine; var r = e.Result;
            Ui.Backdrop(new Color(0, 0, 0, 0.75f));
            Ui.Text(new Rect(0, 70, W, 100), r.Winner < 0 ? "DRAW" : r.Winner == 0 ? "YOU WIN" : "YOU LOSE", 72, r.Winner == 0 ? Ui.Gold : Color.white, bold: true);
            Ui.Text(new Rect(0, 170, W, 40), MethodNames[(int)r.Method] + (r.Method <= Method.TKO ? "  •  ROUND " + r.Round : ""), 28);
            for (int j = 0; j < r.Cards.Count; j++) Ui.Text(new Rect(0, 240 + j * 32, W, 32), "Judge " + (j + 1) + ":   " + r.Cards[j][0] + " - " + r.Cards[j][1], 20, Ui.Dim);
            Ui.Text(new Rect(0, 350, W, 32), "Punches landed  " + e.F[0].Landed + " / " + e.F[0].Thrown + "      Knockdowns  " + e.F[1].KnockdownsFight + " for, " + e.F[0].KnockdownsFight + " against", 20);
            if (bout != null)
            {
                if (Ui.Button(new Rect(W / 2 - 150, 470, 300, 76), "CONTINUE", 28, true)) { fp.End(); FinishCareerFight(r.Winner, r.Method); }
                return;
            }
            if (exBout.Body != null && r.Winner == 0) Ui.Text(new Rect(0, 400, W, 40), "You take the " + World.Short(exBout.Body) + " title!", 28, Ui.Gold, bold: true);
            if (Ui.Button(new Rect(W / 2 - 330, 470, 300, 76), "REMATCH", 26, true)) { fp.End(); exBout.Config.Seed += 101; BeginBout(exBout, exMeLook, exFoeLook, FightPresenter.AutoLevel); }
            if (Ui.Button(new Rect(W / 2 + 30, 470, 300, 76), "MENU", 26)) { fp.End(); state = State.Menu; }
        }

        void QuitFight()
        {
            var e = fp.Engine; fp.End();
            if (bout == null) { state = State.Exhibition; return; }
            if (bout.Kind == FightKind.Sparring) { bout = null; game.Message = "Sparring cut short."; state = State.Career; return; }
            FinishCareerFight(1, Method.TKO);   // walking out of a real fight is a loss
        }

        void Update()
        {
            if (state == State.Result && Time.timeScale != 1f) Time.timeScale = 1f;
            if (Input.GetKeyDown(KeyCode.Escape))   // Android back button
            {
                if (state == State.Fight) fp.Paused = !fp.Paused;
                else if (state == State.Settings || state == State.Exhibition || state == State.Create || state == State.Career) state = State.Menu;
            }
        }
    }
}
