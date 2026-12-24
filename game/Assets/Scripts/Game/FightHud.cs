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
        bool quitConfirm, towelConfirm; Look hudMe, hudFoe;
        public static bool Warnings = true;

        static readonly string[] PadNames = { "GUARD", "DODGE", "DODGE", "DUCK", "JAB", "CROSS", "L HOOK", "R HOOK", "UPPER", "CLINCH", "TAUNT" };
        static readonly Icon[] PadIcons = { Icon.Shield, Icon.Left, Icon.Right, Icon.Down, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Glove, Icon.Clinch, Icon.Burst };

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
            var a = Ui.Safe; float s = Ui.Scale;
            return new Rect((screen.x - a.x) / s, (a.yMax - screen.yMax) / s, screen.width / s, screen.height / s);
        }
        static Vector2 GuiPoint(Vector2 screen) => ToGui(new Rect(screen.x, screen.y, 0, 0)).position;
        static Rect ToScreen(Rect g)
        {
            var a = Ui.Safe; float s = Ui.Scale;
            return new Rect(a.x + g.x * s, a.yMax - (g.y + g.height) * s, g.width * s, g.height * s);
        }

        void DrawFight(float W)
        {
            var e = fp.Engine; if (e == null) return;
            if (e.Phase == Phase.Over && fp.ResultAt > 0 && Time.unscaledTime >= fp.ResultAt && state != State.Result && !fp.Filming)
            {   // paid once, here; then the punch that ended it once more, and the cards after that
                PayResult(e.Result); state = State.Result; resultAt = Time.unscaledTime; coinShown = 0; resultSeen = false; fp.Reel.Settle();
                if (fp.ReplayFinish()) return;
            }
            var a = e.F[0]; var input = fp.Input; input.HudRects.Clear();

            if (e.Phase != Phase.Over && a.Daze > 60)
            {
                float haze = (a.Daze - 60) / 100f;
                if (arcade) Ui.Backdrop(new Color(.45f,.1f,.7f,haze * .67f));
                else
                {
                    var red = new Color(.32f,.025f,.015f,haze);
                    Ui.Fade(new Rect(-200,-60,W+400,275), red);
                    Ui.Fade(new Rect(-200,505,W+400,275), red, true);
                }
            }
            if (arcade) DrawPopups();
            if (e.Phase == Phase.Fighting && !fp.Paused && !fp.Introducing) { DrawWarning(e); DrawControls(e); }
            if (fp.Introducing && !fp.Paused) Ui.Text(new Rect(0, 674, W, 34), "TAP TO SKIP", 18, Ui.Dim, bold: true, shadow: true);
            if (arcade) DrawBars(W,e);
            else if (!fp.Introducing && e.Phase != Phase.Over) DrawScore(W,e);
            if (state != State.Result && !fp.Paused)
            {
                bool banner = !fp.CornerShot && Time.unscaledTime < fp.BannerUntil;
                if (!arcade) DrawBroadcast(W, e, banner);
                else if (banner)
                    Ui.Text(new Rect(0, e.Phase == Phase.Counting ? 100 : 170, W, 100), fp.Banner, 66, Ui.Gold, bold: true, shadow: true);
                DrawCaption(W, fp.Introducing ? 630 : e.Phase == Phase.Counting ? 608 : fp.CornerShot ? 454 : 112);
            }
            if (fp.CountShown > 0 && state != State.Result && !fp.Paused)
            {
                var at = new Vector2(190, e.Phase == Phase.Fighting ? 265 : 520);   // where the stick sits: nothing to move during a count, and it hides nobody
                float tick = e.Phase == Phase.Counting ? (a.Down ? a : e.F[1]).DownCount : 0;
                float pulse = tick > 0 && !InterfaceMotion.Reduced ? Mathf.Clamp01(1 - (tick - Mathf.Floor(tick)) * 4f) : 0;
                Ui.Ring(at, 89 + 13 * (1-pulse), .025f, new Color(1,.76f,.32f,pulse));
                Ui.Disc(at, 82, new Color(0.03f, 0.04f, 0.08f, 0.75f)); Ui.Ring(at, 86, 0.07f, Ui.Gold);
                Ui.Text(new Rect(at.x - 80, at.y - 65, 160, 130), fp.CountShown.ToString(), 92, Ui.Gold, bold: true, shadow: true);
            }
            if (e.Phase == Phase.Counting && a.Down && !a.Rising) Ui.Text(new Rect(0, 645, W, 50), "TAP FAST TO GET UP!", 34, bold: true, shadow: true);
            if (e.Phase == Phase.Break && !fp.Paused) DrawCorner(W, e);
            if (e.Phase == Phase.Over) return;

            if (!fp.Paused)
            {
                var pause = new Rect(W - 140, 112, 58, 44); var eye = new Rect(W - 72, 112, 58, 44);   // clear of the heads and damage numbers
                if (IconButton(pause, Icon.Pause)) { fp.Paused = true; quitConfirm = towelConfirm = false; }
                if (IconButton(eye, Icon.Eye)) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;
                input.HudRects.Add(ToScreen(pause)); input.HudRects.Add(ToScreen(eye));
                Tutorial(W, e);
            }
            else DrawPause(W);
        }

        // Keep the space between the fighters clear, including at first-person range.
        void DrawBroadcast(float w, FightEngine e, bool banner)
        {
            int named = fp.Announced;
            string line;
            Color stripe = Ui.Gold;
            if (named >= 0)
            {
                line = e.F[named].Name.ToUpperInvariant();
                stripe = named == 0 ? Ui.Blue : Ui.Red;
            }
            else if (banner && e.Phase != Phase.Break) line = fp.Banner;   // at the bell the corner's own title is already on this spot
            else if (fp.Popups.Count > 0 && e.Phase == Phase.Fighting)
            {
                var last = fp.Popups[fp.Popups.Count - 1];
                if (Time.unscaledTime - last.T0 > .5f) return;
                if (last.Burst && !last.Text.StartsWith("COUNTER")) return;
                line = last.Burst ? "COUNTER" : last.Text;
                stripe = last.Color;
            }
            else return;
            float width = named >= 0 ? Mathf.Min(530,w - 80) : 216;
            var box = new Rect((w-width)*.5f, named >= 0 ? 556 : 553, width, named >= 0 ? 62 : 38);
            Ui.Fill(box, new Color(.018f,.027f,.048f,.91f));
            Ui.Fill(new Rect(box.x,box.y,6,box.height),stripe);
            Ui.Text(box,line,named >= 0 ? (line.Length > 22 ? 22 : 31) : 19,Color.white,bold:true);
        }

        static bool IconButton(Rect r, Icon icon, float size = 24)
        {
            bool hit = Ui.Button(r, "");
            Ui.Draw(new Rect(r.center.x - size / 2, r.center.y - size / 2, size, size), icon, Color.white);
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

        // Grey trails show recent damage. Gold is stamina. Each dot is a knockdown.
        void DrawScore(float w, FightEngine e)
        {
            float length = Mathf.Min(374,w * .5f - 108);
            var black = new Color(.017f,.026f,.047f,.87f);
            for (int i = 0; i < 2; i++)
            {
                var f = e.F[i]; bool right = i == 1;
                float x = right ? w - length - 16 : 16;
                Ui.Fill(new Rect(x,14,length,76),black);
                Ui.Fill(new Rect(right ? x+length-6 : x,14,6,76),right ? Ui.Red : Ui.Blue);
                float left = x+16, track = length-32;
                var text = new Rect(left,16,track-65,29);
                if (right) text.x += 65;
                Ui.Text(text,f.Name,f.Name.Length > 18 ? 15 : 18,Color.white,right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,true);
                if (f.Cuts > 0) Ui.Text(new Rect(right ? left : left+track-65,16,65,29),"CUT "+f.Cuts,14,Ui.Red,bold:true);
                void Meter(float y, float height, float value, Color colour)
                {
                    float width = track*Mathf.Clamp01(value);
                    Ui.Fill(new Rect(right ? left+track-width : left,y,width,height),colour);
                }
                Meter(47,11,1,new Color(.13f,.15f,.2f));
                Meter(47,11,ghost[i]/100f,Ui.Dim);
                Meter(47,11,f.Health/100f,f.Health < 25 ? Ui.Red : new Color(.76f,.93f,.89f));
                Meter(64,6,f.Wind/100f,new Color(.32f,.23f,.11f));
                Meter(64,6,f.Stamina/100f,Ui.Gold);
                if (f.Daze > 5) Meter(76,5,f.Daze/150f,Ui.Red);
                for (int k=0;k<Mathf.Min(6,f.KnockdownsFight);k++)
                    Ui.Disc(new Vector2(right ? left+5+k*12 : left+track-5-k*12,79),3.5f,Ui.Red);
            }
            var box = new Rect(w*.5f-74,14,148,76);
            Ui.Fill(box,black);
            bool rest = e.Phase == Phase.Break;
            int remaining = Mathf.CeilToInt(Mathf.Max(0,rest ? e.BreakLeft : e.Config.RoundSeconds-e.RoundTime));
            Ui.Text(new Rect(box.x,18,148,22),rest ? "CORNER" : "ROUND  "+e.Round+" / "+e.Config.Rounds,15,Ui.Gold,bold:true);
            Ui.Text(new Rect(box.x,37,148,47),remaining/60+":"+(remaining%60).ToString("00"),36,remaining<=10 && !rest ? Ui.Red : Color.white,bold:true);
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
            int left = Mathf.CeilToInt(Mathf.Max(0, e.Config.RoundSeconds - e.RoundTime));
            bool brk = e.Phase == Phase.Break;
            Ui.Text(new Rect(plate.x, plate.y + 28, plate.width, 42), brk ? "BREAK" : (left / 60) + ":" + (left % 60).ToString("00"),
                brk ? 28 : 36, !brk && left < 10f ? Ui.Red : Color.white, bold: true);
        }

        void DrawCaption(float W, float y, float x = -1, float width = 0)
        {
            if ((!Broadcast.Captions && fp.Speaker != "YOU" && fp.Speaker != "COACH") || Time.unscaledTime >= fp.CaptionUntil || fp.Caption.Length == 0) return;
            float w = width > 0 ? width : Mathf.Min(860, W - 320); int size = fp.Caption.Length > 70 ? 15 : 19;
            var box = new Rect(x >= 0 ? x : (W - w) / 2, y, w, fp.Caption.Length * size * .52f > w - 148 ? 48 : 30);   // a long call in a narrow place runs to a second line
            Ui.Card(box, new Color(0.02f, 0.03f, 0.07f, 0.8f));
            Ui.Text(new Rect(box.x + 16, box.y, 130, box.height), fp.Speaker, 13, Ui.Gold, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(box.x + 132, box.y, box.width - 148, box.height), fp.Caption, size, Color.white, bold: true);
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
            if (!arcade)
            {
                col.a = .82f;
                Ui.Ring(p, 24 + 38 * k, .055f, col);
                return;
            }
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
                if ((i >= n && !(i == 9 && close) && i != 10) || (i == 10 && fp.CountShown > 0)) continue;   // the count is shown where the taunt button sits
                var g = ToGui(pads[i]); var c = g.center; float r = g.width / 2;
                bool held = i == 0 && input.GuardHeld, hot = Time.unscaledTime - input.PadHit[i] < 0.16f;
                bool ready = i == 10 ? e.Time >= e.F[0].TauntReadyAt && e.CanAct(0) : i < 1 || i > 3 || e.CanDodge(0);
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
                if (!arcade) { Ui.Ring(t, 12 + 19 * k, .08f, col); return; }
                Ui.Ring(t, 18 + 46 * k, 0.12f, col); Ui.Disc(t, 8, col);
                Ui.Text(new Rect(t.x - 60, t.y + 20, 120, 24), input.TapBody ? "BODY" : "HEAD", 17, col, bold: true, shadow: true);
            }
        }

        void DrawPause(float W)
        {
            Ui.Backdrop(new Color(0.02f, 0.03f, 0.06f, 0.75f));
            using var sheet = new InterfaceMotion.Layer(InterfaceMotion.Progress(0,.22f),0,14,.96f,W*.5f,360);
            var panel = new Rect(W / 2 - 240, 76, 480, 566); Ui.Card(panel);
            float x = panel.x + 40;
            Ui.Text(new Rect(panel.x, panel.y + 14, panel.width, 50), fp.Link == null ? "PAUSED" : "LIVE  •  CLOCK RUNNING", 31, Ui.Gold, bold: true);
            if (Ui.Button(new Rect(x, panel.y + 76, 400, 72), "RESUME", 28, true)) { fp.Paused = false; quitConfirm = false; }
            if (Ui.Button(new Rect(x, panel.y + 162, 400, 52), "CAMERA:  " + (fp.Cam == CamMode.FirstPerson ? "1st person" : "3rd person"), 18)) fp.Cam = fp.Cam == CamMode.FirstPerson ? CamMode.ThirdPerson : CamMode.FirstPerson;
            if (Ui.Button(new Rect(x, panel.y + 224, 400, 52), "CONTROLS:  " + fp.Input.Scheme, 18)) fp.Input.Scheme = (Scheme)(((int)fp.Input.Scheme + 1) % 3);
            if (Ui.Button(new Rect(x, panel.y + 286, 400, 46), "COMMENTARY:  " + (Broadcast.Talk ? "on" : "muted"), 18)) { Broadcast.Talk = !Broadcast.Talk; if (!Broadcast.Talk) Broadcast.Stop(); PlayerPrefs.SetInt("commentaryOn", Broadcast.Talk ? 1 : 0); }
            Ui.Text(new Rect(panel.x + 24, panel.y + 338, panel.width - 48, 80), Help(fp.Input.Scheme), 14, Ui.Dim);
            if (fp.Engine.CanThrowTowel(0) && Towel(new Rect(x, panel.y + 500,400,52))) return;
            bool career = fp.Link != null || bout != null && bout.Kind != FightKind.Sparring;
            if (Ui.DangerButton(new Rect(x, panel.y + 430, 400, 56), career && quitConfirm ? fp.Link != null ? "LEAVE BOTH PLAYERS’ ROOM?" : "TAP AGAIN: COUNTS AS A LOSS" : "QUIT FIGHT", 18))
            {
                if (career && !quitConfirm) quitConfirm = true;
                else { quitConfirm = false; QuitFight(); }
            }
        }

        bool Towel(Rect r)
        {
            if (!Ui.DangerButton(r, towelConfirm ? "CONFIRM TKO LOSS" : "THROW IN TOWEL", 16)) return false;
            if (!towelConfirm) { towelConfirm = true; return false; }
            towelConfirm = false;
            fp.Retire();
            return true;
        }

        void DrawCorner(float w, FightEngine e)
        {
            if (fp.SecondsOut) { towelConfirm = false; return; }
            var me = e.F[0];
            float x = w * .5f - 414;
            Ui.Fade(new Rect(-200,415,w+400,350),new Color(.008f,.011f,.034f,.96f),true);
            if (!fp.ChatUsed && e.BreakLeft > 6 && fp.CornerShot)
                for (int i = 0; i < Calls.Questions.Length; i++)
                    if (Ui.Button(new Rect(x + i * 210, 498,198,51),Calls.Questions[i],17)) fp.Ask(i);
            string title = "YOUR CORNER   /   " + Mathf.CeilToInt(e.BreakLeft) + "s";
            if (me.CornerUsed) title += "   •   " + me.CornerChoice.ToString().ToUpper() + " APPLIED";
            if (me.Cuts >= 2) title += "   •   CUTS AT RISK";
            Ui.Text(new Rect(x,559,828,38),title,19,Ui.Gold,bold:true,shadow:true);
            bool hurt = e.CanThrowTowel(0);
            float bw = hurt ? 179 : 210;
            for (int i = 0; i < 3; i++)
            {
                string label = i == 0 ? "WATER\n+ stamina" : i == 1 ? "ICE\n+ health" : "CUTMAN\n" + me.Cuts + " cuts";
                if (Ui.Button(new Rect(x + i * (bw+8),609,bw,78),label,18,me.CornerChoice == (Corner)i,!me.CornerUsed && (i != 2 || me.Cuts > 0))) fp.Choose((Corner)i);
            }
            if (hurt) Towel(new Rect(x+562,609,184,78));
            if (fp.Link == null && Ui.Button(new Rect(x + (hurt ? 754 : 656),609,hurt ? 74 : 170,78),"SKIP",16)) e.SkipBreak();
        }

        float resultAt, guardUntil, nextTick; bool reeled, resultSeen; int coinShown;
        static string Clock(float seconds) => (int)(seconds / 60f) + ":" + ((int)seconds % 60).ToString("00");
        static string Brief(string name) => name.Length <= 15 ? name : name.Substring(name.LastIndexOf(' ') + 1);

        /// A moment of the fight again: bars top and bottom as on television, what it was, who did it and when. A tap moves on.
        void DrawReel(float W)
        {
            var reel = fp.Reel; var m = reel.Now; if (m == null) return;
            float left = Mathf.Max(24, W * .028f);
            Ui.Fill(new Rect(-200, -100, W + 400, 148), Color.black); Ui.Fill(new Rect(-200, 626, W + 400, 200), Color.black);
            Ui.Fill(new Rect(-200, 626, (W + 400) * reel.Through, 3), Ui.Gold);   // how much of it is left
            Ui.Disc(new Vector2(left + 9, 25), 7, new Color(1f, .2f, .18f, .55f + .45f * Mathf.Sin(Time.unscaledTime * 5f)));
            Ui.Text(new Rect(left + 26, 5, 220, 40), "REPLAY", 22, Color.white, TextAnchor.MiddleLeft, true);
            if (reel.Speed < .9f) Ui.Text(new Rect(W - left - 300, 5, 300, 40), "SLOW MOTION", 15, Ui.Dim, TextAnchor.MiddleRight, true);
            using (InterfaceMotion.Reveal(.05f, -30, 0))
            {
                Ui.Text(new Rect(left, 634, W * .62f, 48), m.Title, 34, Ui.Gold, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(left, 680, W * .62f, 26), m.By.ToUpperInvariant() + "  •  " + m.When, 14, Ui.Dim, TextAnchor.MiddleLeft, true);
            }
            for (int i = 0; i < reel.Showing; i++) Ui.Disc(new Vector2(W - left - 8 - (reel.Showing - 1 - i) * 18, 652), 4.5f, i == reel.Place ? Ui.Gold : new Color(1, 1, 1, .28f));
            Ui.Text(new Rect(W - left - 320, 672, 320, 30), reel.Showing > 1 && reel.Place < reel.Showing - 1 ? "TAP FOR THE NEXT" : "TAP TO SKIP", 14, Ui.Dim, TextAnchor.MiddleRight, true);
            if (Event.current.type == EventType.MouseDown && InterfaceMotion.Age > .35f) { Event.current.Use(); Sfx.Play("tick", .5f); reel.Skip(); }
        }

        /// Paper in the air over the winner. Every piece's place comes from the clock alone, so each frame agrees with the last.
        static void Confetti(float width, float age, int pieces)
        {
            if (Event.current.type != EventType.Repaint || InterfaceMotion.Reduced || age > 10f) return;
            var saved = GUI.matrix; float thin = Mathf.Clamp01((10f - age) / 2f);
            for (int i = 0; i < pieces; i++)
            {
                float u = Mathf.Repeat(i * .6180339f, 1f), v = Mathf.Repeat(i * .7548777f, 1f);
                float y = -40f - v * 560f + age * (120f + 150f * u); if (y > 760f) continue;
                float x = width * Mathf.Repeat(u + v * .37f, 1f) + 38f * Mathf.Sin(age * (1.3f + v) + i);
                var c = (i & 3) == 0 ? Ui.Gold : (i & 3) == 1 ? Color.white : (i & 3) == 2 ? Ui.Blue : new Color(1f, .45f, .35f);
                GUI.matrix = saved * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, age * (140f + 220f * u) + i * 47f),
                    new Vector3(Mathf.Max(.16f, Mathf.Abs(Mathf.Cos(age * (3f + 4f * v) + i))), 1, 1));   // tumbling shows as a strip that narrows and widens
                Ui.Fill(new Rect(-3.5f, -6.5f, 7, 13), new Color(c.r, c.g, c.b, .9f * thin));
            }
            GUI.matrix = saved;
        }

        /// What the corner would say after a loss: the one thing the numbers point at.
        static string Advice(Fighter me, Fighter them)
        {
            if (me.Thrown < 12) return (me.Thrown == 0 ? "You never threw a punch." : me.Thrown == 1 ? "You threw one punch." : "You threw " + me.Thrown + " punches.") + " Let your hands go.";
            if (me.Landed * 10 < me.Thrown * 3) return "You landed " + me.Landed + " of " + me.Thrown + ". Step in before you throw.";
            if (them.Landed * 2 > me.Landed * 3) return "They landed " + them.Landed + ". Hold GUARD, or dodge and make them miss.";
            if (me.KnockdownsFight > 0) return "Hurt? Clinch, or get on your toes until your head clears.";
            return "Work the body early: it slows them down late.";
        }
        static string Praise(FightResult r, Fighter me, Fighter them)
        {
            if ((r.Method == Method.KO || r.Method == Method.TKO) && r.Round == 1) return "Over inside a round.";
            if (them.KnockdownsFight >= 2) return "Down " + them.KnockdownsFight + " times. No way back from that.";
            if (them.Landed <= 3) return "They barely laid a glove on you.";
            if (me.Thrown >= 10 && me.Landed * 2 >= me.Thrown) return "Every other punch found its mark.";
            return null;
        }

        /// One line of the tale of the fight: both numbers, and a bar each growing out from the middle. The better number is the bright one.
        static void Versus(Rect row, int n, string label, float mine, float theirs, string unit = "")
        {
            float grow = InterfaceMotion.Progress(.3f + n * .07f, .55f), top = Mathf.Max(mine, theirs, .0001f), half = row.width / 2 - 4, mid = row.center.x, y = row.y + 24;
            Ui.Text(new Rect(row.x, row.y, 96, 22), Mathf.RoundToInt(mine * grow) + unit, 19, mine >= theirs ? Color.white : Ui.Dim, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(row.x + 90, row.y, row.width - 180, 22), label, 12, Ui.Dim, bold: true);
            Ui.Text(new Rect(row.xMax - 96, row.y, 96, 22), Mathf.RoundToInt(theirs * grow) + unit, 19, theirs >= mine ? Color.white : Ui.Dim, TextAnchor.MiddleRight, true);
            Ui.Fill(new Rect(row.x, y, row.width, 5), new Color(1, 1, 1, .07f));
            float wa = half * mine / top * grow, wb = half * theirs / top * grow;
            Ui.Fill(new Rect(mid - 4 - wa, y, wa, 5), Ui.Blue); Ui.Fill(new Rect(mid + 4, y, wb, 5), Ui.Red);
        }

        /// The fight is over. The ring keeps the left of the screen, where the lens holds whoever won, with the verdict under them;
        /// the right is the account of it: who, the numbers, the judges, the moments worth seeing again, what it paid, and what next.
        void DrawResult(float W)
        {
            var e = fp.Engine; var r = e.Result; var a = e.F[0]; var b = e.F[1]; var reel = fp.Reel;
            bool won = r.Winner == 0, lost = r.Winner == 1, stopped = r.Method == Method.KO || r.Method == Method.TKO;
            float age = Time.unscaledTime - resultAt;
            float P = Mathf.Clamp(W * .42f, 470, 600), px = W - P - 18, left = Mathf.Max(24, W * .028f), free = px - left - 24;
            fp.Podium = resultSeen = true; fp.PodiumShift = Mathf.Clamp(1f - px / W, .3f, .56f);
            bool belt = won && match == EventMode.Regular && bout == null && exBout != null && exBout.Body != null;   // an exhibition for a title
            bool settled = age > 1f && Time.unscaledTime >= guardUntil;   // thumbs are still on the controls when a fight ends, or on the replay they just skipped

            var night = new Color(.008f, .011f, .034f);
            Ui.Fade(new Rect(-200, -80, W + 400, 240), new Color(night.r, night.g, night.b, .72f));
            Ui.Fade(new Rect(-200, 300, px + 260, 520), new Color(night.r, night.g, night.b, .97f), true);
            Ui.Fill(new Rect(px + 30, -100, P + 400, 920), new Color(night.r, night.g, night.b, .9f));
            if (won) { Ui.Glow(new Rect(left - 300, 330, 980, 420), new Color(1f, .66f, .16f, .3f)); Confetti(px, age, champion || belt ? 90 : 44); }
            DrawCaption(W, 20, left, Mathf.Min(free + 24, 780));

            // ---- the verdict, under whoever won
            float vy = 408;
            using (new InterfaceMotion.Layer(InterfaceMotion.Progress(0, .42f), -46, 0, 1.16f, left, vy + 62))
                Ui.Text(new Rect(left - 4, vy, free + 80, 124), r.Winner < 0 ? "DRAW" : won ? "VICTORY" : "DEFEAT", free < 560 ? 90 : 112, won ? Ui.Gold : lost ? new Color(.84f, .89f, 1f) : Color.white, TextAnchor.MiddleLeft, true, true);
            string how = r.Method == Method.Draw ? "AFTER " + e.Config.Rounds + " ROUNDS" : MethodNames[(int)r.Method] + (r.Towel ? "  •  TOWEL" : "") + (r.OnCuts ? "  •  CUTS" : "")
                + (stopped ? "  •  ROUND " + r.Round + "  •  " + Clock(r.RoundTime) : "  •  " + e.Config.Rounds + " ROUNDS");
            using (InterfaceMotion.Reveal(.16f, -26, 0)) Ui.Text(new Rect(left, vy + 122, free + 60, 30), how, free < 560 ? 17 : 21, Color.white, TextAnchor.MiddleLeft, true, true);
            string note = belt ? "You take the " + World.Short(exBout.Body) + " title!" : won ? Praise(r, a, b) : lost ? "CORNER:  " + Advice(a, b) : null;
            if (note != null) using (InterfaceMotion.Reveal(.3f, -26, 0)) Ui.Text(new Rect(left, vy + 154, free + 60, 26), note, 16, won ? Ui.Gold : new Color(1, 1, 1, .8f), TextAnchor.MiddleLeft, won, true);
            if (reel != null && reel.Kept.Count > 0)
                using (InterfaceMotion.Reveal(.55f, 0, 14))
                {
                    var watch = new Rect(left, 616, 316, 66);
                    if (Ui.Button(watch, "       WATCH HIGHLIGHTS", 20) && settled) reel.Play();
                    Ui.Draw(new Rect(watch.x + 22, watch.y + 17, 32, 32), Icon.Eye, Ui.Gold);
                    if (free > 600) Ui.Text(new Rect(watch.xMax + 16, watch.y, 250, 66), reel.Kept.Count == 1 ? "The moment of the fight,\nin slow motion" : "The " + reel.Kept.Count + " moments of the fight,\nin slow motion", 14, Ui.Dim, TextAnchor.MiddleLeft);
                }

            // ---- the account of it
            using var slide = new InterfaceMotion.Layer(InterfaceMotion.Progress(.1f, .45f), 70, 0);
            Ui.Card(new Rect(px, 16, P, 688));
            float x0 = px + 22, iw = P - 44, y = 34;
            for (int i = 0; i < 2; i++)
            {   // the winner's picture is framed in gold, the beaten one's dims
                var face = new Rect(i == 0 ? x0 : x0 + iw - 84, y, 84, 84);
                if (r.Winner == i) Ui.Highlight(new Rect(face.x - 4, face.y - 4, 92, 92));
                DrawFace(face, i == 0 ? hudMe : hudFoe, i == 0 ? Ui.Blue : Ui.Red);
                if (r.Winner == 1 - i) Ui.Fill(face, new Color(night.r, night.g, night.b, .5f));
                var words = new Rect(i == 0 ? face.xMax + 12 : x0 + iw / 2 + 4, y + 12, iw / 2 - 100, 28); var side = i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                Ui.Text(words, Brief(e.F[i].Name), 17, r.Winner == 1 - i ? Ui.Dim : Color.white, side, true);
                Ui.Text(new Rect(words.x, y + 42, words.width, 22), r.Winner == i ? "WINNER" : r.Winner < 0 ? "DRAW" : i == 0 ? "YOU" : "", 13, r.Winner == i ? Ui.Gold : Ui.Dim, side, true);
            }
            y += 98;
            int thrownA = Mathf.Max(1, a.Thrown), thrownB = Mathf.Max(1, b.Thrown);
            Versus(new Rect(x0, y, iw, 34), 0, "PUNCHES LANDED", a.Landed, b.Landed);
            Versus(new Rect(x0, y + 34, iw, 34), 1, "ACCURACY", 100f * a.Landed / thrownA, 100f * b.Landed / thrownB, "%");
            Versus(new Rect(x0, y + 68, iw, 34), 2, "HARDEST PUNCH", Mathf.Ceil(fp.Best[0]), Mathf.Ceil(fp.Best[1]));
            Versus(new Rect(x0, y + 102, iw, 34), 3, "KNOCKDOWNS", b.KnockdownsFight, a.KnockdownsFight);
            Versus(new Rect(x0, y + 136, iw, 34), 4, "HEALTH LEFT", Mathf.Max(0, a.Health), Mathf.Max(0, b.Health));
            y += 176;
            if (r.Cards.Count > 0)
            {
                Ui.Text(new Rect(x0, y, iw, 18), "JUDGES' CARDS", 12, Ui.Dim, TextAnchor.MiddleLeft, true); y += 20;
                int cards = Mathf.Min(3, r.Cards.Count); float cw = (iw - 16) / 3f;
                for (int j = 0; j < cards; j++)
                    using (InterfaceMotion.Reveal(.5f + j * .12f, 0, 10))
                    {
                        var c = new Rect(x0 + j * (cw + 8), y, cw, 40); int mine = r.Cards[j][0], theirs = r.Cards[j][1];
                        Ui.Card(c, new Color(.1f, .13f, .21f, .9f));
                        Ui.Text(c, mine + "  –  " + theirs, 20, mine > theirs ? Ui.Gold : mine < theirs ? new Color(1f, .56f, .5f) : Color.white, bold: true);
                    }
                y += 48;
            }
            if (reel != null && reel.Kept.Count > 0)
            {
                Ui.Text(new Rect(x0, y, iw, 18), "KEY MOMENTS", 12, Ui.Dim, TextAnchor.MiddleLeft, true); y += 20;
                for (int j = 0; j < reel.Kept.Count; j++)
                    using (InterfaceMotion.Reveal(.6f + j * .1f, 14, 0))
                    {
                        var m = reel.Kept[j]; var line = new Rect(x0, y, iw, 22);
                        Ui.Draw(new Rect(x0, y + 5, 12, 12), Icon.Right, m.Mine ? Ui.Blue : Ui.Red);   // whose it was, in their corner's colour
                        Ui.Text(new Rect(x0 + 20, y, 110, 22), m.When.Replace("ROUND ", "R"), 13, Ui.Dim, TextAnchor.MiddleLeft, true);
                        Ui.Text(new Rect(x0 + 124, y, iw - 124, 22), m.Title, 14, m.Score >= Highlights.Knockdown ? Ui.Gold : Color.white, TextAnchor.MiddleLeft, true);
                        if (settled && GUI.Button(line, GUIContent.none, GUIStyle.none)) { Sfx.Play("tick", .5f); reel.Play(j); }   // that one alone
                        y += 22;
                    }
            }

            // ---- what it paid, from the bottom up: missions over the buttons, the purse over them
            float by = 626, my = by - 8 - (missionNews.Length > 0 ? 20 + missionNews.Length * 24 : 0);
            if (earned > 0)
            {
                var purse = new Rect(x0, my - 58, iw, 50); Ui.Card(purse, new Color(.2f, .15f, .05f, .92f));
                int shown = Mathf.RoundToInt(earned * InterfaceMotion.Ease(age - .7f, .8f));
                if (shown != coinShown) { coinShown = shown; if (Time.unscaledTime >= nextTick) { nextTick = Time.unscaledTime + .06f; Sfx.Play("tick", .2f, 1.2f + .6f * shown / earned); } }
                string more = champion ? "CUP CHAMPION" : match == EventMode.Versus && room.Series ? "SERIES  " + room.Wins + " – " + room.Losses : doubled ? "DOUBLED" : "PURSE";
                Ui.Text(new Rect(purse.x + 16, purse.y + 3, 220, 18), more, 11, more == "PURSE" ? Ui.Dim : Ui.Gold, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(purse.x + 16, purse.y + 17, 260, 32), "+" + shown + " COINS", 24, Ui.Gold, TextAnchor.MiddleLeft, true);
                // an advert the player asks for doubles what the fight itself paid; never offered unless one is loaded
                if (!doubled && ads.IsReady && club.Rewards.CanDouble && settled && Ui.Button(new Rect(purse.xMax - 220, purse.y + 6, 214, 38), "DOUBLE IT   •   WATCH AD", 13))
                    ads.Show("double", ok => { if (!ok || doubled) return; doubled = true; int extra = ClubRecord.Base(r); club.Coins += extra; earned += extra; Prizes.Doubled(); SaveClub(); });
            }
            if (missionNews.Length > 0)
            {
                bool ready = false; foreach (var m in missionNews) ready |= m.Done;
                Ui.Text(new Rect(x0, my, iw, 18), "TODAY'S MISSIONS", 12, Ui.Dim, TextAnchor.MiddleLeft, true);
                if (ready) Ui.Text(new Rect(x0, my, iw, 18), "COLLECT IN REWARDS", 12, Ui.Gold, TextAnchor.MiddleRight, true);
                float grow = InterfaceMotion.Progress(.8f, .6f), ry = my + 20;
                foreach (var m in missionNews)
                {
                    Ui.Text(new Rect(x0, ry, iw - 90, 18), m.Text, 13, m.Done ? Ui.Gold : Color.white, TextAnchor.MiddleLeft, m.Done);
                    Ui.Text(new Rect(x0 + iw - 90, ry, 90, 18), m.Done ? m.New ? "DONE!" : "DONE" : m.Have + " / " + m.Need, 13, m.Done ? Ui.Gold : Ui.Dim, TextAnchor.MiddleRight, true);
                    Ui.Fill(new Rect(x0, ry + 19, iw, 2), new Color(1, 1, 1, .08f));
                    Ui.Fill(new Rect(x0, ry + 19, iw * grow * m.Have / Mathf.Max(1, m.Need), 2), m.Done ? Ui.Gold : Ui.Blue);
                    ry += 24;
                }
            }

            if (!settled) return;
            var next = new Rect(x0, by, iw, 62);
            if (EventResult(next, r)) return;
            if (bout != null)
            {
                if (Ui.Button(next, "CONTINUE", 28, true)) { fp.End(); FinishCareerFight(r.Winner, r.Method); }
                return;
            }
            float bw = (iw - 16) * .44f, sw = (iw - 16 - bw) / 2f;
            if (Ui.Button(new Rect(x0, by, bw, 62), "REMATCH", 24, true)) { fp.End(); exBout.Config.Seed += 101; BeginBout(exBout, exMeLook, exFoeLook, FightPresenter.AutoLevel); }
            if (Ui.Button(new Rect(x0 + bw + 8, by, sw, 62), "FIGHTERS", 16)) { fp.End(); state = State.Exhibition; }
            if (Ui.Button(new Rect(x0 + bw + sw + 16, by, sw, 62), "MENU", 16)) { fp.End(); state = State.Menu; }
        }

        void QuitFight()
        {
            fp.End();
            if (match != EventMode.Regular)
            {
                room?.Dispose(); room = null; match = EventMode.Regular; state = State.Menu; return;
            }
            if (bout == null) { state = State.Exhibition; return; }
            if (bout.Kind == FightKind.Sparring) { bout = null; game.Message = "Sparring cut short."; state = State.Career; return; }
            FinishCareerFight(1, Method.TKO);   // walking out of a real fight is a loss
        }
    }
}
