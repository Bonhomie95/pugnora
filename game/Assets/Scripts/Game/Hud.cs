using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Immediate-mode UI (OnGUI): menu, fight HUD, result. Swap for UI Toolkit when art lands.
    public sealed partial class Hud : MonoBehaviour
    {
        enum State { Menu, Fight, Result, Create, Hub, Shop, Rank }
        State state = State.Menu; FightPresenter fp; float difficulty = 0.4f; int rounds = 3;
        GUIStyle big, mid, small, btn; Texture2D px;
        int seed = 1; string[] names = { "Dante Voss", "Kofi Adara", "Mateo Rin", "Ilya Brandt", "Sora Tanabe", "Rafa Dellmar", "Jonas Okoye", "Leon Marchetti" };

        void Awake()
        {
            fp = GetComponent<FightPresenter>(); px = Texture2D.whiteTexture;
            fp.Input.Scheme = (Scheme)PlayerPrefs.GetInt("scheme", 0); fp.Cam = (CamMode)PlayerPrefs.GetInt("cam", 0);
            FightPresenter.AutoLevel = PlayerPrefs.GetInt("auto", 1) == 1; AudioListener.volume = PlayerPrefs.GetFloat("vol", 1f); LoadCareer(); difficulty = PlayerPrefs.GetFloat("diff", 0.4f); rounds = PlayerPrefs.GetInt("rounds", 3);
        }

        void Styles()
        {
            if (big != null) return;
            big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            mid = new GUIStyle(big) { fontSize = 28 }; small = new GUIStyle(big) { fontSize = 18, fontStyle = FontStyle.Normal };
            btn = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
        }

        void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, px); GUI.color = o; }
        void Bar(Rect r, float v, Color c) { Box(r, new Color(0, 0, 0, 0.6f)); Box(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(v), r.height - 4), c); }

        void OnGUI()
        {
            Styles();
            float s = Screen.height / 720f; float W = Screen.width / s;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1));
            if (state == State.Menu) DrawMenu(W);
            else if (state == State.Create || state == State.Hub || state == State.Shop || state == State.Rank) DrawCareer(W);
            else { DrawFight(W, s); if (state == State.Result) DrawResult(W); }
            fp.UiBlocks = state != State.Fight;
        }

        void DrawMenu(float W)
        {
            Box(new Rect(0, 0, W, 720), new Color(0.02f, 0.02f, 0.05f, 0.88f));
            GUI.Label(new Rect(0, 30, W, 90), "PUGNORA", big); GUI.Label(new Rect(0, 110, W, 40), "EXHIBITION", small);
            float x = W / 2 - 260;
            FightPresenter.AutoLevel = GUI.Toggle(new Rect(x, 160, 520, 30), FightPresenter.AutoLevel, "  Adaptive opponent (matches your skill: " + Mathf.RoundToInt(FightPresenter.Adaptive.Rating * 100) + ")");
            GUI.Label(new Rect(x, 190, 520, 24), FightPresenter.AutoLevel ? "Opponent level follows how well you fight" : "Opponent level: " + Mathf.RoundToInt(difficulty * 100), small);
            if (!FightPresenter.AutoLevel) difficulty = GUI.HorizontalSlider(new Rect(x, 215, 520, 24), difficulty, 0f, 1f);
            GUI.Label(new Rect(x, 235, 520, 30), "Rounds", small);
            int[] rs = { 3, 6, 12 };
            for (int i = 0; i < 3; i++) { if (rounds == rs[i]) Box(new Rect(x + i * 175 - 3, 267, 176, 54), Color.yellow); if (GUI.Button(new Rect(x + i * 175, 270, 170, 48), rs[i].ToString(), btn)) rounds = rs[i]; }
            GUI.Label(new Rect(x, 330, 520, 30), "Controls", small);
            string[] sn = { "Swipe", "Buttons", "Tactical" };
            for (int i = 0; i < 3; i++) { if ((int)fp.Input.Scheme == i) Box(new Rect(x + i * 175 - 3, 362, 176, 54), Color.yellow); if (GUI.Button(new Rect(x + i * 175, 365, 170, 48), sn[i], btn)) fp.Input.Scheme = (Scheme)i; }
            GUI.Label(new Rect(x, 425, 520, 30), "Camera", small);
            string[] cn = { "3rd person", "1st person" };
            for (int i = 0; i < 2; i++) { if ((int)fp.Cam == i) Box(new Rect(x + i * 265 - 3, 457, 261, 54), Color.yellow); if (GUI.Button(new Rect(x + i * 265, 460, 255, 48), cn[i], btn)) fp.Cam = (CamMode)i; }
            if (GUI.Button(new Rect(W / 2 - 310, 545, 300, 70), "EXHIBITION", new GUIStyle(btn) { fontSize = 30 })) StartFight();
            if (GUI.Button(new Rect(W / 2 + 10, 545, 300, 70), career == null ? "NEW CAREER" : "CAREER", new GUIStyle(btn) { fontSize = 30 })) state = career == null ? State.Create : State.Hub;
            FightPresenter.Haptics = GUI.Toggle(new Rect(20, 20, 200, 30), FightPresenter.Haptics, " Vibration");
            GUI.Label(new Rect(20, 52, 70, 24), "Volume", new GUIStyle(small) { fontSize = 14, alignment = TextAnchor.MiddleLeft });
            float vol = GUI.HorizontalSlider(new Rect(90, 58, 120, 20), AudioListener.volume, 0f, 1f); if (vol != AudioListener.volume) { AudioListener.volume = vol; PlayerPrefs.SetFloat("vol", vol); }
            if (career != null && GUI.Button(new Rect(W - 190, 20, 170, 40), "Delete career", new GUIStyle(btn) { fontSize = 14 })) DeleteCareer();
            GUI.Label(new Rect(0, 640, W, 60), "Swipe right side to punch (up=jab/cross, sideways=hook, down=uppercut). Hold left side to guard; flick it to slip or step.\nDesktop: J K H L I punch, Space guard, A D slip, W S step, C clinch, V camera.", small);
        }

        void QuitFight()
        {
            fp.End();
            if (sparring) { sparring = false; careerFight = false; msg = "Sparring cut short."; state = State.Hub; }
            else if (careerFight) { careerFight = false; titleFight = false; career.Losses++; msg = "You withdrew from the fight. No purse, and it counts as a loss."; AdvanceWeek(); state = State.Hub; }
            else state = State.Menu;
        }

        void StartFight()
        {
            PlayerPrefs.SetInt("scheme", (int)fp.Input.Scheme); PlayerPrefs.SetInt("cam", (int)fp.Cam); PlayerPrefs.SetFloat("diff", difficulty); PlayerPrefs.SetInt("auto", FightPresenter.AutoLevel ? 1 : 0); PlayerPrefs.SetInt("rounds", rounds);
            float skill = FightPresenter.AutoLevel ? FightPresenter.Adaptive.OpponentSkill() : 0.25f + 0.65f * difficulty; float v = AdaptiveDifficulty.StatsFor(FightPresenter.AutoLevel ? skill : difficulty); var rnd = new System.Random(seed++ * 31 + 7);
            var me = new Fighter { Name = "YOU", Stats = FighterStats.Uniform(58) };
            var foe = new Fighter { Name = names[rnd.Next(names.Length)].ToUpper(), Stats = FighterStats.Uniform(v, (Style)rnd.Next(4)) };
            fp.Begin(me, foe, new FightConfig { Rounds = rounds, Seed = seed * 17 + 3, RoundSeconds = 75f }, skill, false, rnd.Next(2) == 0);
            state = State.Fight;
        }

        void DrawFight(float W, float s)
        {
            var e = fp.Engine; if (e == null) return;
            if (e.Phase == Phase.Over) state = State.Result;
            var a = e.F[0]; var b = e.F[1];
            Bar(new Rect(20, 16, W / 2 - 110, 26), a.Health / 100f, new Color(0.9f, 0.15f, 0.15f));
            Bar(new Rect(W / 2 + 90, 16, W / 2 - 110, 26), b.Health / 100f, new Color(0.9f, 0.15f, 0.15f));
            Bar(new Rect(20, 46, W / 2 - 110, 12), a.Stamina / 100f, new Color(1f, 0.8f, 0.1f));
            Bar(new Rect(W / 2 + 90, 46, W / 2 - 110, 12), b.Stamina / 100f, new Color(1f, 0.8f, 0.1f));
            if (a.Daze > 5) Bar(new Rect(20, 62, (W / 2 - 110) * 0.6f, 8), a.Daze / 100f, new Color(0.7f, 0.3f, 1f));
            GUI.Label(new Rect(20, 70, 300, 24), a.Name, new GUIStyle(small) { alignment = TextAnchor.MiddleLeft });
            GUI.Label(new Rect(W - 320, 70, 300, 24), b.Name, new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
            float left = Mathf.Max(0, e.Config.RoundSeconds - e.RoundTime);
            GUI.Label(new Rect(W / 2 - 80, 8, 160, 34), "R" + e.Round + "/" + e.Config.Rounds, mid);
            GUI.Label(new Rect(W / 2 - 80, 40, 160, 30), e.Phase == Phase.Break ? "BREAK" : Mathf.FloorToInt(left / 60) + ":" + (Mathf.FloorToInt(left) % 60).ToString("00"), small);
            if (GUI.Button(new Rect(W / 2 - 50, 76, 100, 30), fp.Cam == CamMode.FirstPerson ? "1st PERSON" : "3rd PERSON", new GUIStyle(btn) { fontSize = 13 })) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;

            if (Time.unscaledTime < fp.BannerUntil) GUI.Label(new Rect(0, 240, W, 100), fp.Banner, big);
            if (fp.CountShown >= 0) GUI.Label(new Rect(0, 330, W, 120), fp.CountShown.ToString(), new GUIStyle(big) { fontSize = 110, normal = { textColor = Color.yellow } });
            if (e.Phase == Phase.Counting && e.F[0].Down) GUI.Label(new Rect(0, 460, W, 40), "TAP FAST TO GET UP!", mid);
            if (e.Phase == Phase.Break) GUI.Label(new Rect(0, 300, W, 60), "Recovering... next round in " + Mathf.CeilToInt(e.BreakLeft), mid);
            if (e.Phase != Phase.Over && a.Daze > 60) Box(new Rect(0, 0, W, 720), new Color(0.6f, 0.1f, 0.8f, (a.Daze - 60) / 160f));

            if (fp.Input.Scheme == Scheme.Buttons) DrawButtons(W, s);
            if (e.Phase != Phase.Over && GUI.Button(new Rect(W - 210, 76, 90, 30), fp.Paused ? "RESUME" : "PAUSE", new GUIStyle(btn) { fontSize = 13 })) fp.Paused = !fp.Paused;
            if (fp.Paused) GUI.Label(new Rect(0, 280, W, 100), "PAUSED", big);
            if (e.Phase != Phase.Over && GUI.Button(new Rect(W - 110, 76, 90, 30), "QUIT", new GUIStyle(btn) { fontSize = 13 })) QuitFight();
            if (PlayerPrefs.GetInt("tutorial", 0) == 0 && e.Phase == Phase.Fighting && e.Round == 1 && e.RoundTime < 14f)
            {
                string hint = fp.Input.Scheme == Scheme.Swipe ? "RIGHT SIDE: swipe up = jab/cross, sideways = hook, down = uppercut   |   LEFT SIDE: hold to guard, flick to slip or step"
                    : fp.Input.Scheme == Scheme.Buttons ? "Tap the punch buttons on the right. Hold GUARD on the left. Slip or step to dodge." : "Tap the right side to punch. Tap the left side to slip. You guard automatically.";
                GUI.Label(new Rect(0, 600, W, 50), hint, new GUIStyle(small) { fontSize = 16, normal = { textColor = Color.yellow } });
            }
            if (e.RoundTime > 14f) PlayerPrefs.SetInt("tutorial", 1);
        }

        void DrawButtons(float W, float s)
        {
            var r = PlayerInput.ButtonRects(Screen.width, Screen.height);
            string[] n = { "GUARD", "SLIP←", "SLIP→", "IN", "OUT", "JAB", "CROSS", "HOOK←", "HOOK→", "UPPER" };
            for (int i = 0; i < r.Length; i++)
            {
                var g = new Rect(r[i].x / s, (Screen.height - r[i].y - r[i].height) / s, r[i].width / s, r[i].height / s);
                Box(g, new Color(1, 1, 1, 0.16f)); GUI.Label(g, n[i], new GUIStyle(small) { fontSize = 15 });
            }
        }

        void DrawResult(float W)
        {
            var e = fp.Engine; var r = e.Result;
            Box(new Rect(0, 0, W, 720), new Color(0, 0, 0, 0.78f));
            string head = r.Winner < 0 ? "DRAW" : (r.Winner == 0 ? "YOU WIN" : "YOU LOSE");
            GUI.Label(new Rect(0, 90, W, 90), head, big);
            string how = r.Method == Method.KO ? "KNOCKOUT" : r.Method == Method.TKO ? "TECHNICAL KNOCKOUT" : r.Method == Method.UD ? "UNANIMOUS DECISION" : r.Method == Method.SD ? "SPLIT DECISION" : r.Method == Method.MD ? "MAJORITY DECISION" : "DRAW";
            GUI.Label(new Rect(0, 180, W, 40), how + (r.Method <= Method.TKO ? "  \u2022  ROUND " + r.Round : ""), mid);
            for (int j = 0; j < r.Cards.Count; j++) GUI.Label(new Rect(0, 245 + j * 34, W, 34), "Judge " + (j + 1) + ":   " + r.Cards[j][0] + " - " + r.Cards[j][1], small);
            GUI.Label(new Rect(0, 360, W, 34), "Punches landed: " + e.F[0].Landed + "/" + e.F[0].Thrown + "    Knockdowns: " + e.F[1].KnockdownsFight + " for / " + e.F[0].KnockdownsFight + " against", small);
            if (careerFight) { if (GUI.Button(new Rect(W / 2 - 150, 460, 300, 70), "CONTINUE", btn)) { fp.End(); FinishCareerFight(); } return; }
            if (GUI.Button(new Rect(W / 2 - 330, 460, 300, 70), "REMATCH", btn)) { fp.End(); StartFight(); }
            if (GUI.Button(new Rect(W / 2 + 30, 460, 300, 70), "MENU", btn)) { fp.End(); state = State.Menu; }
        }

        void Update()
        {
            if (state == State.Result && Time.timeScale != 1f) Time.timeScale = 1f;
        }

    }
}
