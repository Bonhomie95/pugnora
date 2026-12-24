using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Welcome, settings and screen flow. Home screen in HomeScreen.cs, fight screen in FightHud.cs, fighter select in SelectScreen.cs, career in CareerScreens.cs.
    public sealed partial class Hud : MonoBehaviour
    {
        enum State { Menu, Settings, Exhibition, Fight, Result, Create, Career, Drill, Club, Room, Cups, Daily, Welcome, Rewards, Album }
        State state = State.Menu; FightPresenter fp; int rounds = 3; bool confirmDelete, arcade;
        static readonly string[] MethodNames = { "", "KNOCKOUT", "TECHNICAL KNOCKOUT", "UNANIMOUS DECISION", "SPLIT DECISION", "MAJORITY DECISION", "DRAW" };

        void Awake()
        {
            fp = GetComponent<FightPresenter>();
            if (!Application.isBatchMode) state = State.Welcome;   // players are greeted; the headless test runs start at the menu they drive
            InterfaceMotion.Reduced = PlayerPrefs.GetInt("reducedMotion",0) == 1;
            arcade = PlayerPrefs.GetInt("arcade", 0) == 1;
            fp.Input.Scheme = (Scheme)PlayerPrefs.GetInt("scheme", 0); fp.Cam = (CamMode)PlayerPrefs.GetInt("cam", 0);
            aiLevel = Mathf.Clamp(PlayerPrefs.GetInt("ai", 0), 0, AiNames.Length - 1); FightPresenter.AutoLevel = aiLevel == 0;
            FightPresenter.Haptics = PlayerPrefs.GetInt("haptics", 1) == 1; Warnings = PlayerPrefs.GetInt("warn", 1) == 1;
            AudioListener.volume = PlayerPrefs.GetFloat("vol", 1f); rounds = PlayerPrefs.GetInt("rounds", 3);
            game = SaveSystem.Load(Application.persistentDataPath);
            Quality.Choice = PlayerPrefs.GetInt("gfx", 0); Quality.Apply();
            LoadClub();
            Broadcast.Ring = PlayerPrefs.GetFloat("ring",1);
            Broadcast.Commentary = PlayerPrefs.GetFloat("commentary",.91f);
            Broadcast.Corner = PlayerPrefs.GetFloat("corner",1);
            Broadcast.Captions = PlayerPrefs.GetInt("captions",1)==1;
            Broadcast.Talk = PlayerPrefs.GetInt("commentaryOn",1)==1;
            Broadcast.DeviceNames = PlayerPrefs.GetInt("names",0)==1;
            Sfx.Audience = PlayerPrefs.GetFloat("audience",.68f);
            Sfx.Effects = PlayerPrefs.GetFloat("effects",1);
            FightPresenter.AutoTowel = PlayerPrefs.GetInt("autoTowel",0)==1;
            if (Broadcast.DeviceNames) Voice.Warm();
        }

        void SavePrefs()
        {
            PlayerPrefs.SetFloat("ring",Broadcast.Ring);
            PlayerPrefs.SetFloat("commentary",Broadcast.Commentary);
            PlayerPrefs.SetFloat("corner",Broadcast.Corner);
            PlayerPrefs.SetFloat("effects",Sfx.Effects);
            PlayerPrefs.SetFloat("audience",Sfx.Audience);
            PlayerPrefs.SetInt("captions",Broadcast.Captions ? 1 : 0);
            PlayerPrefs.SetInt("commentaryOn",Broadcast.Talk ? 1 : 0);
            PlayerPrefs.SetInt("names",Broadcast.DeviceNames ? 1 : 0);
            PlayerPrefs.SetInt("autoTowel",FightPresenter.AutoTowel ? 1 : 0);
            PlayerPrefs.SetInt("reducedMotion",InterfaceMotion.Reduced ? 1 : 0);
            PlayerPrefs.SetInt("arcade", arcade ? 1 : 0);
            PlayerPrefs.SetInt("scheme", (int)fp.Input.Scheme); PlayerPrefs.SetInt("cam", (int)fp.Cam); PlayerPrefs.SetInt("rounds", rounds); PlayerPrefs.SetInt("ai", aiLevel);
            PlayerPrefs.SetInt("haptics", FightPresenter.Haptics ? 1 : 0); PlayerPrefs.SetInt("warn", Warnings ? 1 : 0); PlayerPrefs.SetFloat("vol", AudioListener.volume); PlayerPrefs.SetInt("gfx", Quality.Choice); PlayerPrefs.Save();
        }

        void OnGUI()
        {
            Ui.Begin();
            float W = Ui.W;
            int section = state == State.Career ? (pending != null ? 10 : tab) : state == State.Fight && fp.Paused ? 1 : fp.Replaying ? 2 : 0;
            InterfaceMotion.Begin((int)state * 16 + section);
            switch (state)
            {
                case State.Club: DrawClub(W); break;
                case State.Cups: DrawCups(W); break;
                case State.Room: DrawRoom(W); break;
                case State.Daily: DrawDaily(W); break;
                case State.Menu: DrawMenu(W); break;
                case State.Welcome: DrawWelcome(W); break;
                case State.Rewards: DrawRewards(W); break;
                case State.Album: DrawAlbum(W); break;
                case State.Settings: DrawSettings(W); break;
                case State.Exhibition: DrawExhibition(W); break;
                case State.Create: DrawCreate(W); break;
                case State.Career: DrawCareer(W); break;
                case State.Drill: DrawDrill(W); break;
                default:
                    if (fp.Replaying) { DrawReel(W); reeled = true; break; }
                    if (reeled) { reeled = false; guardUntil = Time.unscaledTime + .7f; if (!resultSeen) resultAt = Time.unscaledTime; }   // the page opens after the finish; a replay asked for from it comes back to it as it was
                    DrawFight(W); if (state == State.Result) DrawResult(W); break;
            }
            if (leaving) { leaving = false; Back(); }
            if (state != State.Fight || fp.Paused) InterfaceMotion.Feedback();
            fp.UiBlocks = state != State.Fight;
        }

        bool leaving;   // the header's arrow was tapped: acted on once the page has finished drawing, so no page sees its state change half drawn

        void BackArrow() { if (IconButton(new Rect(20, 16, 58, 58), Icon.Left, 28)) leaving = true; }

        /// The top bar every menu page shares with the home screen: the way back where the badge sits, the page's sign and name where
        /// the wordmark sits, the purse where the purse sits. Here the purse is shown, not pressed: back always leads the same way.
        void Header(float W, string title, Icon sign, Color hue, string note = null, bool purse = false)
        {
            Ui.Backdrop(Ui.Back);
            InterfaceMotion.Lights(W, false);
            BackArrow();
            using (InterfaceMotion.Reveal(0, -26, 0))
            {
                Ui.Glow(new Rect(72, -2, 98, 94), new Color(hue.r, hue.g, hue.b, .34f));
                Ui.Draw(new Rect(98, 22, 46, 46), sign, hue);
                Ui.Text(new Rect(158, note == null ? 16 : 10, W - 350, note == null ? 54 : 44), title, 34, Ui.Gold, TextAnchor.MiddleLeft, true, true);
                if (note != null) Ui.Text(new Rect(160, 51, W - 350, 18), note, 11, Color.white, TextAnchor.MiddleLeft, true, true);
                float streak = 62 * InterfaceMotion.Progress(.16f, .5f);
                Ui.Fill(new Rect(160, 73, streak, 3), Ui.Blue); Ui.Fill(new Rect(160 + streak, 73, streak, 3), Ui.Red);
            }
            if (!purse) return;
            using var coins = InterfaceMotion.Reveal(.08f, 26, 0);
            var r = new Rect(W - 170, 20, 150, 50);
            Ui.Card(r); Coins(r, club.Coins.ToString("N0"));
        }

        /// The club's coins: a gold coin and the count.
        static void Coins(Rect r, string count)
        {
            Ui.Disc(new Vector2(r.x + 27, r.center.y), 13, Ui.Gold); Ui.Ring(new Vector2(r.x + 27, r.center.y), 9, .22f, new Color(.56f, .36f, .04f));
            Ui.Text(new Rect(r.x + 48, r.y, r.width - 58, r.height), count, 21, Color.white, TextAnchor.MiddleLeft, true);
        }

        /// The one way out of a menu page, for the header's arrow and for Android's back button alike.
        void Back()
        {
            switch (state)
            {
                case State.Settings: Broadcast.Stop(); SavePrefs(); state = State.Menu; break;
                case State.Exhibition: SavePrefs(); state = State.Menu; break;
                case State.Room: if (joining && room == null && !series) joining = false; else LeaveRoom(); break;   // the join form steps back to the room's two choices
                case State.Album: state = State.Rewards; break;
                case State.Rewards: if (pulls.Count > 0) pulls.Clear(); else if (oddsOpen) oddsOpen = false; else state = State.Menu; break;
                case State.Career: if (pending != null) pending = null; else { Save(); state = State.Menu; } break;
                case State.Drill: gym.Finish(); state = State.Career; break;
                case State.Club: case State.Cups: case State.Daily: case State.Create: state = State.Menu; break;
            }
        }

        FaceOff faceOff;

        void MenuCamera()
        {
            // Only the title screen in the playable scene owns the main camera.
            if (state != State.Menu || fp.Active || gameObject.scene.name != "Main")
            {
                faceOff?.Dispose();
                faceOff = null;
                return;
            }
            if (faceOff == null)
            {
                var mine = game != null ? PlayerLook(game.P) : new Look { Skin = 3, Hair = 3, Beard = 1, Trunks = 1, Face = 2 };
                var other = mine.Female ? Look.For("Sorara Okoye", true) : new Look { Skin = 1, Hair = 3, HairColor = 2, Beard = 3, Face = 1 };
                if (other.GloveColor == mine.GloveColor) other.Trunks = mine.Trunks == 0 ? 1 : 0;
                faceOff = new FaceOff(mine, other, Camera.main);
            }
            faceOff.Tick(Time.deltaTime);
        }

        Texture2D welcome; float welcomed = -1f;

        /// The first thing a player sees after the engine's own logo: the game's picture, its name, and an invitation.
        void DrawWelcome(float W)
        {
            if (welcome == null) welcome = Art("Welcome");   // decoded rather than imported: a menu picture has to be made for the way this device paints the menus
            if (welcomed < 0) welcomed = Time.unscaledTime;
            float age = Time.unscaledTime - welcomed, zoom = 1f + (InterfaceMotion.Reduced ? 0f : 0.05f * Mathf.Min(1f, age / 9f)), s = Ui.Scale;
            var a = Ui.Safe; var glass = new Rect(-a.x / s, -(Screen.height - a.yMax) / s, Screen.width / s, Screen.height / s);   // the whole screen, notch and all
            if (welcome == null) Ui.Backdrop(Ui.Back);
            else GUI.DrawTexture(new Rect(glass.center.x - glass.width * zoom / 2, glass.center.y - glass.height * zoom / 2, glass.width * zoom, glass.height * zoom), welcome, ScaleMode.ScaleAndCrop);
            // the name sits under the boxers, on the dark of the canvas, and leaves their faces alone
            Ui.Fade(new Rect(glass.x, glass.y, glass.width, 170), new Color(.008f, .011f, .034f, .6f));
            Ui.Fade(new Rect(glass.x, glass.yMax - 400, glass.width, 400), new Color(.008f, .011f, .034f, .97f), true);
            Ui.Text(new Rect(0, 438, W, 126), "PUGNORA", 104, Ui.Gold, bold: true, shadow: true);
            Ui.Text(new Rect(0, 560, W, 30), "TRAIN.  FIGHT.  BECOME CHAMPION.", 17, Color.white, bold: true, shadow: true);
            Ui.Text(new Rect(0, 622, W, 44), "TAP TO START", 28, new Color(1, 1, 1, .55f + .45f * Mathf.Sin(Time.unscaledTime * 3.2f)), bold: true, shadow: true);
            Ui.Text(new Rect(W - 224, 684, 208, 24), "v" + Application.version, 13, Ui.Dim, TextAnchor.MiddleRight);
            // a press or a lift, by either road: the first touch after the launch screen does not always arrive as both
            if (age > 0.4f && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp || Input.GetMouseButtonDown(0)))
            {
                if (Event.current.isMouse) Event.current.Use();
                Sfx.Play("bell", .45f); state = State.Menu; if (welcome != null) Destroy(welcome); welcome = null;
            }
        }

        int settingsTab; float settingsAt = -9;
        static readonly (string name, Icon sign)[] SettingsTabs = { ("FIGHT", Icon.Glove), ("DISPLAY", Icon.Eye), ("SOUND", Icon.Sound) };
        static readonly Color RowTint = new Color(.13f, .17f, .27f, .95f);

        /// Three sections down the left, the chosen one's rows on the right: every row a name, a line about it, and its control.
        void DrawSettings(float W)
        {
            Header(W, "SETTINGS", Icon.Gear, Color.white, "PUGNORA  " + Application.version);
            float w = Mathf.Min(1120, W - 40), x = W / 2 - w / 2, rail = 232;
            using (InterfaceMotion.Reveal(.03f, -24, 0))
            {
                Ui.Card(new Rect(x, 92, rail, 608));
                for (int i = 0; i < SettingsTabs.Length; i++)
                {
                    var t = new Rect(x + 12, 104 + i * 76, rail - 24, 66); bool on = i == settingsTab;
                    if (Ui.Button(t, "") && !on) { settingsTab = i; settingsAt = Time.unscaledTime; confirmDelete = false; Broadcast.Stop(); }
                    if (on) Ui.Highlight(t);
                    Ui.Draw(new Rect(t.x + 16, t.y + 15, 36, 36), SettingsTabs[i].sign, on ? Ui.Gold : Color.white);
                    Ui.Text(new Rect(t.x + 66, t.y, t.width - 74, t.height), SettingsTabs[i].name, 19, on ? Ui.Gold : Color.white, TextAnchor.MiddleLeft, true);
                }
                if (game != null)
                {
                    Ui.Text(new Rect(x + 12, 584, rail - 24, 20), "CAREER SAVE", 11, Ui.Dim, bold: true);
                    Ui.Text(new Rect(x + 12, 602, rail - 24, 26), game.P.Name, 16, bold: true);
                    var wipe = new Rect(x + 12, 636, rail - 24, 52);
                    if (confirmDelete ? Ui.DangerButton(wipe, "TAP AGAIN TO DELETE", 14) : Ui.Button(wipe, "DELETE CAREER", 15))
                    {
                        if (confirmDelete) { SaveSystem.Delete(Application.persistentDataPath); game = null; }
                        confirmDelete = !confirmDelete;
                    }
                }
            }
            var panel = new Rect(x + rail + 16, 92, w - rail - 16, 608);
            using var enter = InterfaceMotion.Reveal(.07f, 24, 0);
            Ui.Card(panel);
            using var turn = new InterfaceMotion.Layer(InterfaceMotion.Ease(Time.unscaledTime - settingsAt, .22f), 0, 10);   // its own clock: a new section must not send the header in again
            float y = panel.y + 16, cw = Mathf.Min(440, panel.width * .54f), pitch = settingsTab == 1 ? 108 : 84;   // Display has five rows to fill the panel with
            Rect Row(string label, string note = null, float tall = 0)   // paints the row and returns where its control goes
            {
                if (tall == 0) tall = pitch;
                var r = new Rect(panel.x + 16, y, panel.width - 32, tall - 8); y += tall;
                float lw = r.width - cw - 44;
                Ui.Card(r, RowTint);
                Ui.Text(new Rect(r.x + 18, note == null ? r.y : r.center.y - 25, lw, note == null ? r.height : 28), label, 17, Color.white, TextAnchor.MiddleLeft, true);
                if (note != null) Ui.Text(new Rect(r.x + 18, r.center.y + 1, lw, 22), note, 12, Ui.Dim, TextAnchor.MiddleLeft);
                float deep = tall > 100 ? 64 : 54;
                return new Rect(r.xMax - cw - 12, r.center.y - deep / 2, cw, deep);
            }
            bool Flip(string label, string note, bool v, string off, string on) => Ui.Choice(Row(label, note), v ? 1 : 0, off, on) == 1;
            float Mix(string label, float v)
            {
                var c = Row(label, null, 50);
                Ui.Text(new Rect(c.xMax - 56, c.y, 56, c.height), Mathf.RoundToInt(v * 100) + "%", 15, Ui.Gold, TextAnchor.MiddleRight);
                return Ui.Slider(new Rect(c.x, c.center.y - 14, c.width - 66, 28), v);
            }
            if (settingsTab == 0)
            {
                fp.Input.Scheme = (Scheme)Ui.Choice(Row("Controls", "How you throw punches"), (int)fp.Input.Scheme, "Swipe", "Buttons", "Tactical");
                Ui.Text(new Rect(panel.x + 34, y - 2, panel.width - 68, 58), Help(fp.Input.Scheme) + " Flick the move stick to hop-step; TAUNT shows off.", 13, Ui.Dim, TextAnchor.UpperLeft); y += 62;
                if (Stepper(Row("Opponent", "In Quick Fight and Exhibition"), AiNames[aiLevel], ref aiLevel, AiNames.Length)) FightPresenter.AutoLevel = aiLevel == 0;
                FightPresenter.Haptics = Flip("Vibration", "Feel the punches that land", FightPresenter.Haptics, "Off", "On");
                Warnings = Flip("Punch warnings", "A red glove shows the punch coming", Warnings, "Off", "On");
                FightPresenter.AutoTowel = Flip("Coach stoppage", "Auto stops the bout at 20 health", FightPresenter.AutoTowel, "Confirm", "Auto at 20 HP");
                bool due = PlayerPrefs.GetInt("tutorial", 0) == 0;
                if (Ui.Button(Row("Fight tutorial", due ? "Shows in round one of your next fight" : "The first-fight lessons, once more"), due ? "READY" : "SHOW AGAIN", 17, false, !due)) PlayerPrefs.SetInt("tutorial", 0);
            }
            else if (settingsTab == 1)
            {
                fp.Cam = (CamMode)Ui.Choice(Row("Camera", "Also switchable mid-fight"), (int)fp.Cam, "3rd person", "1st person");
                arcade = Flip("Fight HUD", "TV strip, or bars and hit pop-ups", arcade, "Broadcast", "Arcade");
                Broadcast.Captions = Flip("Captions", "What is said, written on screen", Broadcast.Captions, "Off", "On");
                int gfx = Ui.Choice(Row("Graphics", "Auto picks what suits this phone"), Quality.Choice, "Auto", "High", "Medium", "Low");
                if (gfx != Quality.Choice) { Quality.Choice = gfx; Quality.Apply(); }
                InterfaceMotion.Reduced = Flip("Menu motion", "Reduced stops slides and pulses", InterfaceMotion.Reduced, "Full", "Reduced");
            }
            else
            {
                AudioListener.volume = Mix("Master", AudioListener.volume);
                Broadcast.Ring = Mix("Announcer & referee", Broadcast.Ring);
                Broadcast.Commentary = Mix("Commentary", Broadcast.Commentary);
                Broadcast.Corner = Mix("Coach", Broadcast.Corner);
                Sfx.Effects = Mix("Ring & menu effects", Sfx.Effects);
                Sfx.Audience = Mix("Audience", Sfx.Audience);
                y += 8;
                Broadcast.Talk = Flip("Commentary", "The voices at ringside", Broadcast.Talk, "Muted", "On");
                Broadcast.DeviceNames = Flip("Announcements", "This phone's voice can say the names", Broadcast.DeviceNames, "Studio", "Device names");
                if (Broadcast.DeviceNames) Voice.Warm();
                if (Ui.Button(Row("Sound check", "One line at these levels"), "TEST COMMENTARY", 17, true)) Broadcast.Play("RINGSIDE", Broadcast.Line("mic_open"));
            }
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

        /// A boxer's frame: the one they were given, else the one their name and class always produce.
        static Physique FrameOf(Fighter f, WeightClass c, bool female) => f.Body.Known ? f.Body : Physique.For(f.Name, (int)c, female, f.Stats.Style);

        void BeginBout(Bout b, Look me, Look foe, bool learn)
        {
            // fresh fighters every time so a rematch starts clean
            var mine = new Fighter { Name = b.Mine.Name, Stats = b.Mine.Stats, Body = FrameOf(b.Mine, b.Class, me.Female) }; var other = new Fighter { Name = b.Foe.Name, Stats = b.Foe.Stats, Body = FrameOf(b.Foe, b.Class, foe.Female) };
            me.Body = mine.Body; foe.Body = other.Body;   // the same frame on screen as in the rules
            hudMe = me; hudFoe = foe; ghost[0] = ghost[1] = seenHealth[0] = seenHealth[1] = 100; quitConfirm = false;
            var billing = new Billing { Sparring = b.Kind == FightKind.Sparring, Class = WeightName(b.Class).ToLowerInvariant(), Belt = b.Body == null ? null : World.Short(b.Body), Holder = b.Kind == FightKind.Defence ? 0 : 1 };
            towelConfirm = false;
            b.Config.BreakSeconds = 18;
            CloseGym();
            fp.Begin(mine, other, b.Config, b.AiSkill, me, foe, learn, billing); state = State.Fight;
        }

        void Update()
        {
            Quality.Watch();
            UpdateRoom();
            UpdateTraining();
            TurnTable();
            MenuCamera();
            UpdatePreview();
            TrackBars();
            if (state == State.Result && Time.timeScale != 1f && !fp.Replaying) Time.timeScale = 1f;
            if (Input.GetKeyDown(KeyCode.Escape))   // Android back button
            {
                if (fp.Replaying) fp.Reel.Stop();
                else if (state == State.Fight && fp.Engine.Phase != Phase.Over) { fp.Paused = !fp.Paused; quitConfirm = false; }
                else Back();
            }
        }
    }
}
