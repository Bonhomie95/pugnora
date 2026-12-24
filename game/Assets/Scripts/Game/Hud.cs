using UnityEngine;
using Pugnora.Career;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Menu, settings and screen flow. Fight screen in FightHud.cs, fighter select in SelectScreen.cs, career in CareerScreens.cs.
    public sealed partial class Hud : MonoBehaviour
    {
        enum State { Menu, Settings, Exhibition, Fight, Result, Create, Career, Drill, Club, Room, Cups, Daily, Welcome, Rewards, Album }
        bool mixing;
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
            if (state != State.Fight || fp.Paused) InterfaceMotion.Feedback();
            fp.UiBlocks = state != State.Fight;
        }

        void Title(float W, string s)
        {
            Ui.Backdrop(Ui.Back);
            InterfaceMotion.Lights(W,false);
            using var heading = InterfaceMotion.Reveal(0,0,-19);
            Ui.Text(new Rect(0, 10, W, 60), s, 40, Ui.Gold, bold: true);
        }
        bool BackButton() => Ui.Button(new Rect(20, 650, 160, 52), "BACK");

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
            if (welcome == null && Ui.Looked)
            {   // decoded here rather than imported: a menu picture has to be made for the way this device paints the menus
                var file = Resources.Load<TextAsset>("Welcome"); var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (file != null && raw.LoadImage(file.bytes)) { welcome = Ui.Picture(raw.width, raw.height, raw.GetPixels32()); welcome.Apply(false, true); }
                Destroy(raw);
            }
            if (welcomed < 0) welcomed = Time.unscaledTime;
            float age = Time.unscaledTime - welcomed, zoom = 1f + (InterfaceMotion.Reduced ? 0f : 0.05f * Mathf.Min(1f, age / 9f)), s = Ui.Scale;
            var a = Screen.safeArea; var glass = new Rect(-a.x / s, -(Screen.height - a.yMax) / s, Screen.width / s, Screen.height / s);   // the whole screen, notch and all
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

        void DrawMenu(float W)
        {
            Ui.Fade(new Rect(-200,-80,W+400,350),new Color(.008f,.011f,.034f,.82f));
            Ui.Fade(new Rect(-200,380,W+400,440),new Color(.008f,.011f,.034f,.93f),true);

            InterfaceMotion.Lights(W,true);
            float mid = W / 2, width = Mathf.Clamp(W*.435f,480,584), x = mid-width*.5f;
            using (new InterfaceMotion.Layer(InterfaceMotion.Progress(0,.58f),0,-32,1.17f,mid,112))
                Ui.Text(new Rect(0, 30, W, 120), "PUGNORA", 94, Ui.Gold, bold: true, shadow: true);
            float streak = 80 * InterfaceMotion.Progress(.14f,.56f);
            Ui.Fill(new Rect(mid-157-streak,163,streak,3),Ui.Blue);
            Ui.Fill(new Rect(mid+157,163,streak,3),Ui.Red);
            using (InterfaceMotion.Reveal(.08f))
                Ui.Text(new Rect(0, 149, W, 30), "TRAIN.  FIGHT.  BECOME CHAMPION.", 16, Color.white,bold:true,shadow:true);
            using (InterfaceMotion.Reveal(.10f,0,24))
            {
                float pulse = .5f + .5f * Mathf.Sin(InterfaceMotion.TimeAtRest * 2.2f);
                Ui.Glow(new Rect(x-76,153,width+152,186),new Color(1,.56f,.14f,.32f+.14f*pulse));
                if (Ui.Button(new Rect(x,208,width,77),game == null ? "NEW CAREER" : "CONTINUE CAREER",28,true))
                    state = game == null ? State.Create : State.Career;
            }
            bool Tile(int row, int col, string title)
            {
                using var enter = InterfaceMotion.Reveal(.13f+row*.045f+col*.025f,col==0 ? -26 : 26,13);
                float span=(width-14)*.5f;
                return Ui.Button(new Rect(x+col*(span+14),299+row*76,span,63),title,19);
            }
            if (Tile(0,0,"QUICK FIGHT")) Solo(EventMode.Quick);
            if (Tile(0,1,"EXHIBITION")) state=State.Exhibition;
            if (Tile(1,0,"1 V 1    /    WI-FI")) OpenRoom(false,false);
            if (Tile(1,1,"TOURNAMENTS")) state=State.Cups;
            if (Tile(2,0,"SPARRING")) Solo(EventMode.Spar);
            if (Tile(2,1,"DAILY CHALLENGE")) state=State.Daily;
            if (Tile(3,0,"CLUB UPGRADES")) state=State.Club;
            if (Tile(3,1,"SETTINGS")) { mixing=confirmDelete=false; state=State.Settings; }
            RewardsChip(W);
            using var stats = InterfaceMotion.Reveal(.36f);
            Ui.Text(new Rect(0, 603, W, 35),club.Coins+" COINS     /     "+club.Wins+" W   "+club.Losses+" L   "+club.Draws+" D     /     "+club.Cups+(club.Cups==1 ? " CUP" : " CUPS"),18,Ui.Gold,bold:true,shadow:true);
            if (game != null) Ui.Text(new Rect(0,644,W,30),game.P.Name+"    /    CAREER    /    "+(game.P.Amateur ? "AMATEUR" : "RANK #"+game.Rank),16,Color.white,shadow:true);
        }

        void SoundOptions(float w)
        {
            float x=w/2-310;
            float Mix(int i,string label,float value)
            {
                float y=102+i*50;
                Ui.Text(new Rect(x,y,215,46),label,18,Ui.Dim,TextAnchor.MiddleLeft);
                Ui.Text(new Rect(x+562,y,62,46),Mathf.RoundToInt(value*100)+"%",16,Ui.Gold);
                return Ui.Slider(new Rect(x+202,y+10,355,26),value);
            }
            AudioListener.volume=Mix(0,"Master",AudioListener.volume);
            Broadcast.Ring=Mix(1,"Announcer & referee",Broadcast.Ring);
            Broadcast.Commentary=Mix(2,"Commentary",Broadcast.Commentary);
            Broadcast.Corner=Mix(3,"Coach",Broadcast.Corner);
            Sfx.Effects=Mix(4,"Ring & menu effects",Sfx.Effects);
            Sfx.Audience=Mix(5,"Audience",Sfx.Audience);
            bool Toggle(int row,string label,bool v,string off,string on)
            {
                float y=404+row*49;
                Ui.Text(new Rect(x,y,220,50),label,18,Ui.Dim,TextAnchor.MiddleLeft);
                return Ui.Choice(new Rect(x+224,y,396,44),v ? 1 : 0,off,on)==1;
            }
            Broadcast.Talk=Toggle(0,"Commentary",Broadcast.Talk,"Muted","On");
            Broadcast.Captions=Toggle(1,"Fight captions",Broadcast.Captions,"Off","On");
            Broadcast.DeviceNames=Toggle(2,"Announcements",Broadcast.DeviceNames,"Studio","Device names");
            if (Broadcast.DeviceNames) Voice.Warm();
            FightPresenter.AutoTowel=Toggle(3,"Coach stoppage",FightPresenter.AutoTowel,"Confirm","Auto at 20 HP");
            Ui.Text(new Rect(x,600,620,34),"Auto stops a bout in the corner at 20 health or less.",15,Ui.Dim);
            if (Ui.Button(new Rect(w/2-182,642,364,54),"TEST COMMENTARY",18,true))
                Broadcast.Play("RINGSIDE",Broadcast.Line("mic_open"));
        }

        void DrawSettings(float W)
        {
            Title(W, mixing ? "SOUND & CORNER" : "SETTINGS");
            if (Ui.Button(new Rect(W-231,18,212,50), mixing ? "GAMEPLAY" : "SOUND & CORNER",17)) { Broadcast.Stop(); mixing=!mixing; }
            if (mixing)
            {
                SoundOptions(W);
                if (BackButton()) { SavePrefs(); Broadcast.Stop(); state=State.Menu; }
                return;
            }
            using var panel = InterfaceMotion.Reveal(.025f,0,13);
            float x = W / 2 - 300;
            Ui.Text(new Rect(x,72,120,46),"UI motion",17,Ui.Dim);
            InterfaceMotion.Reduced = Ui.Choice(new Rect(x+130,72,470,46),InterfaceMotion.Reduced ? 1 : 0,"Full","Reduced") == 1;
            fp.Input.Scheme = (Scheme)Ui.Choice(new Rect(x, 132, 600, 50), (int)fp.Input.Scheme, "Swipe", "Buttons", "Tactical");
            Ui.Text(new Rect(x, 188, 600, 66), Help(fp.Input.Scheme) + " Flick the move stick to hop-step; TAUNT shows off.", 15, Ui.Dim);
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
            if (gfx != Quality.Choice) { Quality.Choice = gfx; Quality.Apply(); }
            Ui.Text(new Rect(x, 646, 120, 48), "Fight HUD", 17, Ui.Dim);
            arcade = Ui.Choice(new Rect(x + 130, 646, 470, 48), arcade ? 1 : 0, "Broadcast", "Arcade") == 1;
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
            MenuCamera();
            UpdatePreview();
            TrackBars();
            if (state == State.Result && Time.timeScale != 1f && !fp.Replaying) Time.timeScale = 1f;
            if (Input.GetKeyDown(KeyCode.Escape))   // Android back button
            {
                if (fp.Replaying) fp.Reel.Stop();
                else if (state == State.Room) LeaveRoom();
                else if (state == State.Club || state == State.Cups || state == State.Daily) state=State.Menu;
                else if (state == State.Drill) { gym.Finish(); state = State.Career; }
                else if (state == State.Fight && fp.Engine.Phase != Phase.Over) { fp.Paused = !fp.Paused; quitConfirm = false; }
                else if (state == State.Settings) { Broadcast.Stop(); SavePrefs(); state = State.Menu; }
                else if (state == State.Career && pending != null) pending = null;
                else if (state == State.Exhibition || state == State.Create || state == State.Career) state = State.Menu;
            }
        }
    }
}
