using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Menu, settings and screen flow. Fight screen in FightHud.cs, fighter select in SelectScreen.cs, career in CareerScreens.cs.
    public sealed partial class Hud : MonoBehaviour
    {
        enum State { Menu, Settings, Exhibition, Fight, Result, Create, Career }
        State state = State.Menu; FightPresenter fp; int rounds = 3; bool confirmDelete;
        static readonly string[] MethodNames = { "", "KNOCKOUT", "TECHNICAL KNOCKOUT", "UNANIMOUS DECISION", "SPLIT DECISION", "MAJORITY DECISION", "DRAW" };

        void Awake()
        {
            fp = GetComponent<FightPresenter>();
            fp.Input.Scheme = (Scheme)PlayerPrefs.GetInt("scheme", 0); fp.Cam = (CamMode)PlayerPrefs.GetInt("cam", 0);
            aiLevel = Mathf.Clamp(PlayerPrefs.GetInt("ai", 0), 0, AiNames.Length - 1); FightPresenter.AutoLevel = aiLevel == 0;
            FightPresenter.Haptics = PlayerPrefs.GetInt("haptics", 1) == 1; Warnings = PlayerPrefs.GetInt("warn", 1) == 1;
            AudioListener.volume = PlayerPrefs.GetFloat("vol", 1f); rounds = PlayerPrefs.GetInt("rounds", 3);
            game = SaveSystem.Load(Application.persistentDataPath);
            Quality.Choice = PlayerPrefs.GetInt("gfx", 0); Quality.Apply();
            Voice.Warm();
        }

        void SavePrefs()
        {
            PlayerPrefs.SetInt("scheme", (int)fp.Input.Scheme); PlayerPrefs.SetInt("cam", (int)fp.Cam); PlayerPrefs.SetInt("rounds", rounds); PlayerPrefs.SetInt("ai", aiLevel);
            PlayerPrefs.SetInt("haptics", FightPresenter.Haptics ? 1 : 0); PlayerPrefs.SetInt("warn", Warnings ? 1 : 0); PlayerPrefs.SetFloat("vol", AudioListener.volume); PlayerPrefs.SetInt("gfx", Quality.Choice); PlayerPrefs.Save();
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

        void Title(float W, string s) { Ui.Backdrop(Ui.Back); Ui.Text(new Rect(0, 24, W, 60), s, 40, Ui.Gold, bold: true); }
        bool BackButton() => Ui.Button(new Rect(20, 650, 160, 52), "BACK");

        void DrawMenu(float W)
        {
            Ui.Backdrop(new Color(0.02f, 0.028f, 0.058f, 0.93f));
            // two faces of the game either side of the title
            var mine = game != null ? PlayerLook(game.P) : Look.For("Koya Brandt", false);
            var other = Look.For(mine.Female ? "Sorara Okoye" : "Dayo Ferran", mine.Female);   // men face men, women face women
            float ph = 520, pw = ph * Portraits.Width / Portraits.Height, inset = Mathf.Max(0, W / 2 - 230 - pw);
            Showcase(new Rect(inset * 0.5f, 752 - ph, pw, ph), mine, Ui.Blue);   // bleeds past the bottom safe inset
            Showcase(new Rect(W - inset * 0.5f - pw, 752 - ph, pw, ph), other, Ui.Red);

            Ui.Text(new Rect(0, 80, W, 130), "PUGNORA", 100, Ui.Gold, bold: true, shadow: true);
            Ui.Text(new Rect(0, 206, W, 30), "TRAIN.  FIGHT.  BECOME CHAMPION.", 19, Ui.Dim, bold: true);
            float x = W / 2 - 200;
            if (Ui.Button(new Rect(x, 280, 400, 92), game == null ? "NEW CAREER" : "CONTINUE CAREER", 30, true)) state = game == null ? State.Create : State.Career;
            if (Ui.Button(new Rect(x, 392, 400, 76), "EXHIBITION", 28)) state = State.Exhibition;
            if (Ui.Button(new Rect(x, 488, 400, 60), "SETTINGS", 20)) { confirmDelete = false; state = State.Settings; }
            if (game != null) Ui.Text(new Rect(0, 570, W, 30), game.P.Name + (game.P.Amateur ? "  •  amateur " + game.P.AmateurWins + "-" + game.P.AmateurLosses : "  •  " + game.P.Wins + "-" + game.P.Losses + "-" + game.P.Draws + "  •  rank #" + game.Rank), 18, Ui.Dim);
        }

        static void Showcase(Rect r, Look look, Color team)
        {
            Ui.Glow(new Rect(r.x - r.width * 0.25f, r.y, r.width * 1.5f, r.height * 1.2f), new Color(team.r, team.g, team.b, 0.5f));
            var tex = Portraits.Get(look); if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
        }

        void DrawSettings(float W)
        {
            Title(W, "SETTINGS");
            float x = W / 2 - 300;
            Ui.Text(new Rect(x, 104, 600, 24), "Controls", 17, Ui.Dim);
            fp.Input.Scheme = (Scheme)Ui.Choice(new Rect(x, 132, 600, 50), (int)fp.Input.Scheme, "Swipe", "Buttons", "Tactical");
            Ui.Text(new Rect(x, 188, 600, 66), Help(fp.Input.Scheme), 15, Ui.Dim);
            Ui.Text(new Rect(x, 262, 600, 24), "Camera (also switchable mid-fight)", 17, Ui.Dim);
            fp.Cam = (CamMode)Ui.Choice(new Rect(x, 290, 600, 50), (int)fp.Cam, "3rd person", "1st person");
            Ui.Text(new Rect(x, 354, 292, 24), "Vibration", 17, Ui.Dim);
            FightPresenter.Haptics = Ui.Choice(new Rect(x, 382, 292, 50), FightPresenter.Haptics ? 1 : 0, "Off", "On") == 1;
            Ui.Text(new Rect(x + 308, 354, 292, 24), "Punch warnings", 17, Ui.Dim);
            Warnings = Ui.Choice(new Rect(x + 308, 382, 292, 50), Warnings ? 1 : 0, "Off", "On") == 1;
            Ui.Text(new Rect(x, 446, 600, 24), "Volume", 17, Ui.Dim);
            AudioListener.volume = Ui.Slider(new Rect(x, 478, 600, 24), AudioListener.volume);
            if (Ui.Button(new Rect(x, 530, 292, 48), "Show fight tutorial again", 16)) PlayerPrefs.SetInt("tutorial", 0);
            if (game != null && Ui.Button(new Rect(x + 308, 530, 292, 48), confirmDelete ? "TAP AGAIN TO DELETE" : "Delete career", 16))
            {
                if (confirmDelete) { SaveSystem.Delete(Application.persistentDataPath); game = null; confirmDelete = false; }
                else confirmDelete = true;
            }
            Ui.Text(new Rect(x, 588, 120, 48), "Graphics", 17, Ui.Dim);
            int gfx = Ui.Choice(new Rect(x + 130, 588, 470, 48), Quality.Choice, "Auto", "High", "Medium", "Low");
            if (gfx != Quality.Choice) { Quality.Choice = gfx; PlayerPrefs.SetInt("gfxAuto", 0); Quality.Apply(); }
            if (BackButton()) { SavePrefs(); state = State.Menu; }
        }

        static string Help(Scheme s) =>
            s == Scheme.Swipe ? "Left thumb moves. Right side: TAP where you want to punch (head or body, left or right hand). Swipe sideways = hook, up = uppercut, down = duck. Hold the shield to guard; tap DODGE to slip."
            : s == Scheme.Buttons ? "Left thumb moves. Punch buttons on the right (drag one down for a body shot). Hold the shield to guard; DODGE and DUCK below."
            : "Left thumb moves. Tap to punch and the best punch for the range is thrown. You guard automatically between punches.";

        bool Stepper(Rect r, string text, ref int v, int count)
        {
            bool changed = false;
            if (Ui.Button(new Rect(r.x, r.y, 56, r.height), "", 24)) { v = (v + count - 1) % count; changed = true; }
            Ui.Draw(new Rect(r.x + 17, r.center.y - 11, 22, 22), Icon.Left, Color.white);
            Ui.Card(new Rect(r.x + 62, r.y, r.width - 124, r.height));
            Ui.Text(new Rect(r.x + 66, r.y, r.width - 132, r.height), text, 18, bold: true);
            if (Ui.Button(new Rect(r.xMax - 56, r.y, 56, r.height), "", 24)) { v = (v + 1) % count; changed = true; }
            Ui.Draw(new Rect(r.xMax - 39, r.center.y - 11, 22, 22), Icon.Right, Color.white);
            return changed;
        }

        void BeginBout(Bout b, Look me, Look foe, bool learn)
        {
            // fresh fighters every time so a rematch starts clean
            var mine = new Fighter { Name = b.Mine.Name, Stats = b.Mine.Stats }; var other = new Fighter { Name = b.Foe.Name, Stats = b.Foe.Stats };
            hudMe = me; hudFoe = foe; ghost[0] = ghost[1] = seenHealth[0] = seenHealth[1] = 100; quitConfirm = false;
            var billing = new Billing { Sparring = b.Kind == FightKind.Sparring, Class = WeightName(b.Class).ToLowerInvariant(), Belt = b.Body == null ? null : World.Short(b.Body), Holder = b.Kind == FightKind.Defence ? 0 : 1 };
            fp.Begin(mine, other, b.Config, b.AiSkill, me, foe, learn, billing); state = State.Fight;
        }

        void Update()
        {
            TrackBars();
            if (state == State.Result && Time.timeScale != 1f) Time.timeScale = 1f;
            if (Input.GetKeyDown(KeyCode.Escape))   // Android back button
            {
                if (state == State.Fight) { fp.Paused = !fp.Paused; quitConfirm = false; }
                else if (state == State.Settings || state == State.Exhibition || state == State.Create || state == State.Career) state = State.Menu;
            }
        }
    }
}
