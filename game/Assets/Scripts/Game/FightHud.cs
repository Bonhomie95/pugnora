using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// The fight screen: bars, touch controls, punch warnings, pause, corner and result.
    public sealed partial class Hud
    {
        readonly float[] ghost = { 100, 100 }, ghostHold = new float[2], seenHealth = { 100, 100 };
        bool quitConfirm; Look hudMe, hudFoe;
        public static bool Warnings = true;

        static readonly string[] PadNames = { "GUARD", "DODGE", "DODGE", "DUCK", "JAB", "CROSS", "L HOOK", "R HOOK", "UPPER", "CLINCH" };
        static readonly Icon[] PadIcons = { Icon.Shield, Icon.Left, Icon.Right, Icon.Down, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Clinch };

        void TrackBars()
        {
            var e = fp.Engine; if (e == null || (state != State.Fight && state != State.Result)) return;
            for (int i = 0; i < 2; i++)
            {
                float h = e.F[i].Health;
                if (h < seenHealth[i] - 0.01f) ghostHold[i] = 0.45f;
                seenHealth[i] = h;
                if (ghost[i] < h) ghost[i] = h;
                if (ghostHold[i] > 0) ghostHold[i] -= Time.deltaTime; else ghost[i] = Mathf.MoveTowards(ghost[i], h, 45f * Time.deltaTime);
            }
        }

        static Rect ToGui(Rect screen)
        {
            var a = Screen.safeArea; float s = Ui.Scale;
            return new Rect((screen.x - a.x) / s, (a.yMax - screen.yMax) / s, screen.width / s, screen.height / s);
        }
        static Vector2 GuiPoint(Vector2 screen) => ToGui(new Rect(screen.x, screen.y, 0, 0)).position;
        static Rect ToScreen(Rect g)
        {
            var a = Screen.safeArea; float s = Ui.Scale;
            return new Rect(a.x + g.x * s, a.yMax - (g.y + g.height) * s, g.width * s, g.height * s);
        }

        void DrawFight(float W)
        {
            var e = fp.Engine; if (e == null) return;
            if (e.Phase == Phase.Over && state != State.Result) { state = State.Result; resultAt = Time.unscaledTime; }
            var a = e.F[0]; var input = fp.Input; input.HudRects.Clear();

            if (e.Phase != Phase.Over && a.Daze > 60) Ui.Backdrop(new Color(0.45f, 0.1f, 0.7f, (a.Daze - 60) / 150f));
            DrawPopups();
            if (e.Phase == Phase.Fighting && !fp.Paused && !fp.Introducing) { DrawWarning(e); DrawControls(e); }
            if (fp.Introducing) Ui.Text(new Rect(0, 690, W, 34), "TAP TO SKIP", 18, Ui.Dim, bold: true, shadow: true);
            DrawBars(W, e);
            // a lower third for the introductions, under the call to get up during a count, out of the way otherwise
            if (state != State.Result && !fp.Paused) DrawCaption(W, fp.Introducing ? 630 : e.Phase == Phase.Counting ? 608 : 112);

            if (e.Phase != Phase.Break && Time.unscaledTime < fp.BannerUntil && !fp.Paused)
                Ui.Text(new Rect(0, e.Phase == Phase.Counting ? 100 : 170, W, 100), fp.Banner, 66, Ui.Gold, bold: true, shadow: true);   // over the crowd during a count
            if (fp.CountShown > 0 && !fp.Paused)
            {
                var at = new Vector2(190, 520);   // where the stick sits: nothing to move during a count, and it hides nobody
                Ui.Disc(at, 82, new Color(0.03f, 0.04f, 0.08f, 0.75f)); Ui.Ring(at, 86, 0.07f, Ui.Gold);
                Ui.Text(new Rect(at.x - 80, at.y - 65, 160, 130), fp.CountShown.ToString(), 92, Ui.Gold, bold: true, shadow: true);
            }
            if (e.Phase == Phase.Counting && a.Down && !a.Rising) Ui.Text(new Rect(0, 645, W, 50), "TAP FAST TO GET UP!", 34, bold: true, shadow: true);
            if (e.Phase == Phase.Break) DrawCorner(W, e);
            if (e.Phase == Phase.Over) return;

            if (!fp.Paused)
            {
                var pause = new Rect(W - 140, 112, 58, 44); var eye = new Rect(W - 72, 112, 58, 44);   // clear of the heads and damage numbers
                if (IconButton(pause, Icon.Pause)) { fp.Paused = true; quitConfirm = false; }
                if (IconButton(eye, Icon.Eye)) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;
                input.HudRects.Add(ToScreen(pause)); input.HudRects.Add(ToScreen(eye));
                Tutorial(W, e);
            }
            else DrawPause(W);
        }

        static bool IconButton(Rect r, Icon icon)
        {
            bool hit = Ui.Button(r, "");
            Ui.Draw(new Rect(r.center.x - 12, r.center.y - 12, 24, 24), icon, Color.white);
            return hit;
        }

        void Tutorial(float W, FightEngine e)
        {
            if (PlayerPrefs.GetInt("tutorial", 0) != 0 || e.Phase != Phase.Fighting || e.Round != 1 || fp.Introducing) return;
            string tip = e.RoundTime < 9f ? "Left thumb: drag to move.   Right side: TAP where you want to punch, head or body."
                : e.RoundTime < 18f ? "Swipe sideways to hook, up to uppercut, down to duck.   HOLD the shield to guard."
                : e.RoundTime < 27f ? "A red ring means a punch is coming: dodge, duck or block before it closes."
                : e.RoundTime < 36f ? "Chest to chest, CLINCH appears: hold on when you're hurt or out of breath." : null;
            if (tip == null) { PlayerPrefs.SetInt("tutorial", 1); return; }
            var box = new Rect(268, 652, Mathf.Max(320, W - 268 - 448), 52);   // between the stick and the pads
            Ui.Card(box, new Color(0.03f, 0.04f, 0.09f, 0.7f));
            Ui.Text(box, tip, 16, Ui.Gold);
        }

        static void DrawFace(Rect r, Look look, Color team)
        {
            Ui.Card(r, new Color(team.r * 0.45f, team.g * 0.45f, team.b * 0.45f, 0.95f));
            var tex = Portraits.Get(look);
            if (tex != null) GUI.DrawTextureWithTexCoords(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), tex, new Rect(0, 1f - 240f / 280f, 1, 240f / 280f));
        }

        void DrawBars(float W, FightEngine e)
        {
            float len = W / 2 - 204;
            for (int i = 0; i < 2; i++)
            {
                var f = e.F[i]; bool right = i == 1;
                DrawFace(new Rect(right ? W - 102 : 14, 12, 88, 88), right ? hudFoe : hudMe, right ? Ui.Red : Ui.Blue);
                float x = right ? W - 116 - len : 116;
                float v = f.Health / 100f;
                var top = v > 0.5f ? new Color(0.5f, 1f, 0.82f) : v > 0.25f ? new Color(1f, 0.9f, 0.45f) : new Color(1f, 0.52f, 0.42f);
                var bottom = v > 0.5f ? new Color(0.02f, 0.62f, 0.55f) : v > 0.25f ? new Color(0.95f, 0.52f, 0.04f) : new Color(0.8f, 0.07f, 0.12f);
                Ui.SlantBar(new Rect(x, 20, len, 28), v, ghost[i] / 100f, top, bottom, right);
                float sw = len * 0.82f * f.Wind / 100f;
                Ui.SlantBar(new Rect(right ? x + len - sw : x, 55, sw, 12), f.Stamina / Mathf.Max(1f, f.Wind), 0, new Color(1f, 0.93f, 0.55f), new Color(0.95f, 0.6f, 0.1f), right, 10);
                if (f.Daze > 5) Ui.SlantBar(new Rect(right ? x + len * 0.6f : x, 72, len * 0.4f, 7), f.Daze / 100f, 0, new Color(0.92f, 0.65f, 1f), new Color(0.55f, 0.2f, 0.92f), right);
                Ui.Text(new Rect(x + 4, 82, len - 8, 24), f.Name, 18, anchor: right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, bold: true, shadow: true);
                for (int k = 0; k < f.KnockdownsFight && k < 6; k++) Ui.Disc(new Vector2(right ? x + 14 + k * 20 : x + len - 14 - k * 20, 94), 6, Ui.Red);
                if (f.Cuts == 0) continue;
                float clear = 8 + Mathf.Min(f.KnockdownsFight, 6) * 20;
                var tag = new Rect(right ? x + clear : x + len - clear - 70, 83, 70, 22);
                Ui.Card(tag, new Color(0.5f, 0.02f, 0.04f, 0.92f)); Ui.Text(tag, f.Cuts == 1 ? "CUT" : "CUTS " + f.Cuts, 13, bold: true);
            }
            var plate = new Rect(W / 2 - 74, 8, 148, 76); Ui.Card(plate);
            Ui.Text(new Rect(plate.x, plate.y + 6, plate.width, 20), "ROUND " + e.Round + "/" + e.Config.Rounds, 14, Ui.Dim, bold: true);
            float left = Mathf.Max(0, e.Config.RoundSeconds - e.RoundTime);
            bool brk = e.Phase == Phase.Break;
            Ui.Text(new Rect(plate.x, plate.y + 28, plate.width, 42), brk ? "BREAK" : Mathf.FloorToInt(left / 60) + ":" + (Mathf.FloorToInt(left) % 60).ToString("00"),
                brk ? 28 : 36, !brk && left < 10f ? Ui.Red : Color.white, bold: true);
        }

        void DrawCaption(float W, float y)
        {
            if (Time.unscaledTime >= fp.CaptionUntil || fp.Caption.Length == 0) return;
            float w = Mathf.Min(860, W - 320); var box = new Rect((W - w) / 2, y, w, 30);
            Ui.Card(box, new Color(0.02f, 0.03f, 0.07f, 0.8f));
            Ui.Text(new Rect(box.x + 16, box.y, 130, box.height), fp.Speaker, 13, Ui.Gold, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(box.x + 132, box.y, box.width - 148, box.height), fp.Caption, fp.Caption.Length > 70 ? 15 : 19, Color.white, bold: true);
        }

        void DrawPopups()
        {
            var cam = Camera.main;
            foreach (var p in fp.Popups)
            {
                float age = Time.unscaledTime - p.T0; var sp = cam.WorldToScreenPoint(p.At); if (sp.z < 0) continue;
                var g = GuiPoint(sp);
                if (p.Burst && age < 0.18f)
                {
                    float s = (50 + p.Size * 2.4f) * (0.55f + age * 3.2f);
                    Ui.Draw(new Rect(g.x - s / 2, g.y - s / 2, s, s), Icon.Burst, new Color(1f, 0.93f, 0.62f, 0.9f * (1f - age / 0.18f)));
                }
                var c = p.Color; c.a = Mathf.Clamp01((0.9f - age) * 3f);
                float pop = 1f + Mathf.Max(0, 0.15f - age) * 3f;
                Ui.Text(new Rect(g.x - 160, g.y - 54 - age * 70, 320, 50), p.Text, Mathf.RoundToInt(p.Size * pop), c, bold: true, shadow: true);
            }
        }

        /// A ring closes on the glove that is coming for you, with the best answer to it.
        void DrawWarning(FightEngine e)
        {
            if (!Warnings || !e.TryGetIncoming(0, out var fl)) return;
            var sp = Camera.main.WorldToScreenPoint(fp.GloveWorld(1, fl.Intent)); if (sp.z < 0) return;
            var p = GuiPoint(sp); float k = Mathf.Clamp01(fl.Remaining / Mathf.Max(0.01f, fl.Total));
            var col = k < 0.35f ? new Color(1f, 0.92f, 0.35f) : new Color(1f, 0.3f, 0.2f);
            Ui.Ring(p, 34, 0.08f, new Color(1, 1, 1, 0.55f));
            Ui.Ring(p, 34 + 76 * k, 0.1f, col);
            string hint = fl.Intent == Intent.Uppercut || fl.Body ? "BLOCK" : fl.Intent == Intent.HookLeft || fl.Intent == Intent.HookRight ? "DUCK" : "DODGE";
            Ui.Text(new Rect(p.x - 90, p.y + 62, 180, 30), hint, 24, col, bold: true, shadow: true);
        }

        void DrawControls(FightEngine e)
        {
            var input = fp.Input;
            float R = PlayerInput.StickRadius / Ui.Scale;
            var origin = GuiPoint(input.StickActive ? input.StickOrigin : PlayerInput.StickHome);
            float alpha = input.StickActive ? 1f : 0.65f;
            Ui.Disc(origin, R, new Color(0.04f, 0.06f, 0.13f, 0.4f * alpha));
            Ui.Ring(origin, R, 0.05f, new Color(0.75f, 0.85f, 1f, 0.55f * alpha));
            var knob = origin + new Vector2(input.StickValue.x, -input.StickValue.y) * (R * 0.68f);
            Ui.Disc(knob, R * 0.4f, new Color(1f, 0.79f, 0.3f, input.StickActive ? 0.95f : 0.5f));
            if (!input.StickActive) Ui.Text(new Rect(origin.x - 60, origin.y - 12, 120, 24), "MOVE", 16, Ui.Ink, bold: true);

            var pads = PlayerInput.Pads(); int n = input.Scheme == Scheme.Buttons ? 9 : 4;
            bool close = e.CanClinch(0);   // the clinch button only shows when it can be used
            for (int i = 0; i < pads.Length; i++)
            {
                if (i >= n && !(i == 9 && close)) continue;
                var g = ToGui(pads[i]); var c = g.center; float r = g.width / 2;
                bool held = i == 0 && input.GuardHeld, hot = Time.unscaledTime - input.PadHit[i] < 0.16f;
                bool ready = i < 1 || i > 3 || e.CanDodge(0);
                Ui.Disc(c, r, held ? new Color(0.18f, 0.52f, 1f, 0.65f) : hot ? new Color(1f, 0.74f, 0.22f, 0.65f) : new Color(0.05f, 0.07f, 0.15f, 0.55f));
                Ui.Ring(c, r, held || hot ? 0.09f : 0.05f, held || hot ? Color.white : new Color(0.75f, 0.85f, 1f, ready ? 0.65f : 0.25f));
                float s = r * 0.86f; var ink = new Color(1, 1, 1, ready ? 0.95f : 0.35f);
                Ui.Draw(new Rect(c.x - s / 2, c.y - s * 0.74f, s, s), PadIcons[i], ink);
                Ui.Text(new Rect(c.x - r, c.y + r * 0.2f, r * 2, r * 0.46f), PadNames[i], Mathf.RoundToInt(r * 0.25f), ink, bold: true);
            }

            float age = Time.unscaledTime - input.TapTime;
            if (age < 0.4f)
            {
                var t = GuiPoint(input.TapAt); float k = age / 0.4f;
                var col = input.TapBody ? new Color(1f, 0.6f, 0.2f, 1f - k) : new Color(1f, 0.92f, 0.55f, 1f - k);
                Ui.Ring(t, 18 + 46 * k, 0.12f, col); Ui.Disc(t, 8, col);
                Ui.Text(new Rect(t.x - 60, t.y + 20, 120, 24), input.TapBody ? "BODY" : "HEAD", 17, col, bold: true, shadow: true);
            }
        }

        void DrawPause(float W)
        {
            Ui.Backdrop(new Color(0.02f, 0.03f, 0.06f, 0.75f));
            var panel = new Rect(W / 2 - 240, 130, 480, 460); Ui.Card(panel);
            float x = panel.x + 40;
            Ui.Text(new Rect(panel.x, panel.y + 14, panel.width, 50), "PAUSED", 38, Ui.Gold, bold: true);
            if (Ui.Button(new Rect(x, panel.y + 76, 400, 72), "RESUME", 28, true)) { fp.Paused = false; quitConfirm = false; }
            if (Ui.Button(new Rect(x, panel.y + 162, 400, 52), "CAMERA:  " + (fp.Cam == CamMode.FirstPerson ? "1st person" : "3rd person"), 18)) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;
            if (Ui.Button(new Rect(x, panel.y + 224, 400, 52), "CONTROLS:  " + fp.Input.Scheme, 18)) fp.Input.Scheme = (Scheme)(((int)fp.Input.Scheme + 1) % 3);
            Ui.Text(new Rect(panel.x + 24, panel.y + 282, panel.width - 48, 80), Help(fp.Input.Scheme), 14, Ui.Dim);
            bool career = bout != null && bout.Kind != FightKind.Sparring;
            if (Ui.DangerButton(new Rect(x, panel.y + 374, 400, 56), career && quitConfirm ? "TAP AGAIN: COUNTS AS A LOSS" : "QUIT FIGHT", 18))
            {
                if (career && !quitConfirm) quitConfirm = true;
                else { quitConfirm = false; QuitFight(); }
            }
        }

        void DrawCorner(float W, FightEngine e)
        {
            var panel = new Rect(W / 2 - 350, 190, 700, 290); Ui.Card(panel);
            Ui.Text(new Rect(panel.x, panel.y + 12, panel.width, 40), "YOUR CORNER", 30, Ui.Gold, bold: true);
            Ui.Text(new Rect(panel.x, panel.y + 52, panel.width, 28), "Next round in " + Mathf.CeilToInt(e.BreakLeft), 18, Ui.Dim);
            if (e.F[0].Cuts >= FightEngine.MaxCuts - 1) Ui.Text(new Rect(panel.x, panel.y + 76, panel.width, 22), "One more cut and the doctor stops the fight.", 15, Ui.Red, bold: true);
            if (e.F[0].CornerUsed) { Ui.Text(new Rect(panel.x, panel.y + 130, panel.width, 60), "Done. Breathe.", 24, bold: true); return; }
            float y = panel.y + 100;
            if (Ui.Button(new Rect(panel.x + 24, y, 206, 150), "WATER\n\n+ stamina", 24)) e.CornerWork(0, Corner.Water);
            if (Ui.Button(new Rect(panel.x + 247, y, 206, 150), "ICE\n\n+ health", 24)) e.CornerWork(0, Corner.Ice);
            if (Ui.Button(new Rect(panel.x + 470, y, 206, 150), "CUTMAN\n\nclose a cut (" + e.F[0].Cuts + ")", 24, enabled: e.F[0].Cuts > 0)) e.CornerWork(0, Corner.Cutman);
        }

        float resultAt;

        void DrawResult(float W)
        {
            var e = fp.Engine; var r = e.Result; var a = e.F[0]; var b = e.F[1];
            Ui.Backdrop(new Color(0.015f, 0.02f, 0.045f, 0.88f));
            Ui.Text(new Rect(0, 26, W, 96), r.Winner < 0 ? "DRAW" : r.Winner == 0 ? "YOU WIN" : "YOU LOSE", 76, r.Winner == 0 ? Ui.Gold : Color.white, bold: true, shadow: true);
            Ui.Text(new Rect(0, 122, W, 32), MethodNames[(int)r.Method] + (r.OnCuts ? "  •  CUTS" : "") + (r.Method <= Method.TKO ? "  •  ROUND " + r.Round : ""), 24, Ui.Dim, bold: true);

            float side = Mathf.Min(420, W / 2 - 120);
            for (int i = 0; i < 2; i++)
            {
                var face = new Rect(i == 0 ? W / 2 - side - 30 : W / 2 + side - 160, 172, 190, 190);
                if (r.Winner == i) Ui.Highlight(new Rect(face.x - 5, face.y - 5, face.width + 10, face.height + 10));
                DrawFace(face, i == 0 ? hudMe : hudFoe, i == 0 ? Ui.Blue : Ui.Red);
                Ui.Text(new Rect(face.x - 40, face.yMax + 6, face.width + 80, 30), e.F[i].Name, 20, bold: true);
            }
            var table = new Rect(W / 2 - 170, 172, 340, 190); Ui.Card(table);
            Row(table, 0, a.Landed.ToString(), "LANDED", b.Landed.ToString());
            Row(table, 1, Percent(a), "ACCURACY", Percent(b));
            Row(table, 2, b.KnockdownsFight.ToString(), "KNOCKDOWNS", a.KnockdownsFight.ToString());
            Row(table, 3, Mathf.RoundToInt(a.Health).ToString(), "HEALTH LEFT", Mathf.RoundToInt(b.Health).ToString());
            for (int j = 0; j < r.Cards.Count; j++) Ui.Text(new Rect(0, 410 + j * 28, W, 28), "Judge " + (j + 1) + "     " + r.Cards[j][0] + " - " + r.Cards[j][1], 18, Ui.Dim);
            // thumbs are still on the controls when a fight ends, and two at once read as one tap in the middle
            DrawCaption(W, 688);
            if (Time.unscaledTime - resultAt < 1f) return;
            if (bout != null)
            {
                if (Ui.Button(new Rect(W / 2 - 170, 540, 340, 80), "CONTINUE", 30, true)) { fp.End(); FinishCareerFight(r.Winner, r.Method); }
                return;
            }
            if (exBout.Body != null && r.Winner == 0) Ui.Text(new Rect(0, 498, W, 36), "You take the " + World.Short(exBout.Body) + " title!", 26, Ui.Gold, bold: true);
            if (Ui.Button(new Rect(W / 2 - 320, 540, 300, 80), "REMATCH", 28, true)) { fp.End(); exBout.Config.Seed += 101; BeginBout(exBout, exMeLook, exFoeLook, FightPresenter.AutoLevel); }
            if (Ui.Button(new Rect(W / 2 + 20, 540, 300, 80), "FIGHTERS", 28)) { fp.End(); state = State.Exhibition; }
            if (Ui.Button(new Rect(W / 2 - 90, 636, 180, 50), "MENU", 18)) { fp.End(); state = State.Menu; }
        }

        static string Percent(Fighter f) => f.Thrown == 0 ? "0%" : Mathf.RoundToInt(100f * f.Landed / f.Thrown) + "%";

        static void Row(Rect table, int row, string left, string name, string right)
        {
            float y = table.y + 14 + row * 42;
            Ui.Text(new Rect(table.x + 14, y, 96, 36), left, 24, anchor: TextAnchor.MiddleLeft, bold: true);   // wide enough for "100%"
            Ui.Text(new Rect(table.x + 96, y, table.width - 192, 36), name, 14, Ui.Dim, bold: true);
            Ui.Text(new Rect(table.xMax - 110, y, 96, 36), right, 24, anchor: TextAnchor.MiddleRight, bold: true);
        }

        void QuitFight()
        {
            fp.End();
            if (bout == null) { state = State.Exhibition; return; }
            if (bout.Kind == FightKind.Sparring) { bout = null; game.Message = "Sparring cut short."; state = State.Career; return; }
            FinishCareerFight(1, Method.TKO);   // walking out of a real fight is a loss
        }
    }
}
