using System;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    public sealed partial class Hud
    {
        enum EventMode { Regular, Quick, Spar, Daily, Cup, Versus }
        EventMode match;
        ClubRecord club;
        ClubLink room;
        string ip = "", code = "", localIP, roomNotice = "";
        bool joining, series, secondLeg, champion, doubled;
        int earned, dayOfFight, finalist = -1, cupSeed;
        const string ClubKey = "club.v1";
        int Today => Prizes.Day;   // the Daily Challenge turns over with the rewards day, at four in the morning

        void LoadClub()
        {
            try { club = JsonUtility.FromJson<ClubRecord>(PlayerPrefs.GetString(ClubKey, "")); }
            catch (ArgumentException) { club = null; }
            if (club == null || club.Levels == null || club.Levels.Length != 7) club = new ClubRecord();
            if (club.Rewards == null) club.Rewards = new Rewards();
            club.Rewards.Mend();
        }

        void SaveClub()
        {
            PlayerPrefs.SetString(ClubKey, JsonUtility.ToJson(club));
            PlayerPrefs.Save();
        }

        void DrawClub(float w)
        {
            Title(w, "BOXING CLUB");
            float x = w * .5f - 410;
            using (InterfaceMotion.Reveal(.03f, -24,0))
            {
                Ui.Card(new Rect(x,94,308,510));
                Ui.Text(new Rect(x,112,308,37),club.Coins + "  COINS",27,Ui.Gold,bold:true);
                DrawFace(new Rect(x+53,162,202,202),MyLook(),Ui.Blue);
                Ui.Text(new Rect(x,376,308,32),ClubName,24,bold:true);
                Ui.Text(new Rect(x,420,308,33),club.Wins+" W    "+club.Losses+" L    "+club.Draws+" D",20,Ui.Dim,bold:true);
                Ui.Text(new Rect(x,455,308,30),club.Stoppages+(club.Stoppages==1 ? " stoppage" : " stoppages")+"    /    "+club.Cups+(club.Cups==1 ? " cup" : " cups"),16,Ui.Gold);
                int g = Ui.Choice(new Rect(x+20,510,268,58),club.Female ? 1 : 0,"MEN","WOMEN");
                if ((g == 1) != club.Female) { club.Female = g == 1; SaveClub(); }
            }
            var stats = club.Build();
            for (int i = 0; i < 7; i++)
            {
                using var entry = InterfaceMotion.Reveal(.05f+i*.035f,32,0);
                float y = 94+i*67;
                float value = AttrUtil.Get(stats,(Attr)i);
                Ui.Card(new Rect(x+332,y,488,59));
                Ui.Text(new Rect(x+349,y,112,59),StatNames[i],16,Color.white,TextAnchor.MiddleLeft,true);
                Ui.Text(new Rect(x+458,y,52,59),value.ToString("0"),22,Ui.Gold,bold:true);
                for (int k=0; k<5; k++) Ui.Fill(new Rect(x+520+k*20,y+22,16,15), k<club.Levels[i] ? Ui.Gold : new Color(.18f,.23f,.32f));
                int cost = club.Price(i);
                if (Ui.Button(new Rect(x+634,y+4,181,51),club.Levels[i]==5 ? "MAX" : "+3   /   "+cost+" COINS",16,false,
                    club.Levels[i]<5 && club.Coins>=cost) && club.Buy(i)) { SaveClub(); Sfx.Play("bell",.28f,1.4f); }
            }
            Ui.Text(new Rect(x+338,561,473,60),"Win 50 coins, draw 25 or earn 15 for a loss.\nUpgrades apply in Quick Fight, Sparring and the solo cup.",15,Ui.Dim);
            if (Ui.Button(new Rect(w*.5f-140,637,280,62),"QUICK FIGHT",21,true)) Solo(EventMode.Quick);
            if (BackButton()) state = State.Menu;
        }

        static Look ClubLook(string name, bool female, bool red = false)
        {
            var look = Look.For(name, female);
            look.Trunks = red ? 0 : 1;
            return look;
        }

        string ClubName => club.Female ? "AYA VOSS" : "KAI MERCER";
        static readonly string[] Men = { "DAYO FERRAN", "LENNOX VALE", "NOEL CRUZ", "TARI KNOX" };
        static readonly string[] Women = { "SORA REYES", "IVY JIN", "JENNA WEST", "MARA LEE" };
        string Rival(int i) => (club.Female ? Women : Men)[i];

        void Launch(EventMode mode, string blue, string red, FighterStats mine, FighterStats theirs, int count, float duration, float skill, int seed, bool female)
        {
            bout = null; match = mode;
            var card = new Bout {
                Kind = mode == EventMode.Spar ? FightKind.Sparring : FightKind.Amateur,
                Class = WeightClass.Welterweight, AiSkill = skill,
                Mine = new Fighter { Name = blue, Stats = mine }, Foe = new Fighter { Name = red, Stats = theirs },
                Config = new FightConfig { Seed = seed, Rounds = count, RoundSeconds = duration }
            };
            var left = mode == EventMode.Versus ? ClubLook(blue,female) : MyLook(); var right = ClubLook(red,female,true);
            if (right.Trunks == left.Trunks) right.Trunks = 1;   // the player took the red trunks from the album: the other corner goes blue
            BeginBout(card,left,right,mode == EventMode.Quick && aiLevel == 0);
        }

        void Solo(EventMode mode)
        {
            dayOfFight = Today;
            bool daily = mode == EventMode.Daily, cup = mode == EventMode.Cup;
            int seed = daily ? dayOfFight : cup ? cupSeed : UnityEngine.Random.Range(1,100000);
            int rival = daily ? Math.Abs(seed % 4) : cup ? secondLeg ? finalist : 0 : seed % 4;
            float skill = daily ? .52f : cup ? secondLeg ? .65f : .43f : mode == EventMode.Spar ? .24f :
                aiLevel == 0 ? FightPresenter.Adaptive.OpponentSkill() : AiSkills[aiLevel];
            int strength = daily ? 74 : cup ? secondLeg ? 77 : 69 : mode == EventMode.Spar ? 58 : 71;
            Launch(mode, ClubName, Rival(rival), daily ? FighterStats.Uniform(72) : club.Build(), FighterStats.Styled(strength,(Style)rival),
                daily ? 1 : mode == EventMode.Spar ? 2 : 3, daily ? 60 : mode == EventMode.Spar ? 45 : 60,skill,seed,club.Female);
        }

        void DrawDaily(float w)
        {
            Title(w,"DAILY CHALLENGE");
            int rival = Math.Abs(Today % 4);
            float mid = w*.5f;
            using (InterfaceMotion.Reveal(.07f,0,20))
            {
                DrawFace(new Rect(mid-380,142,272,272),MyLook(),Ui.Blue);
                DrawFace(new Rect(mid+108,142,272,272),ClubLook(Rival(rival),club.Female,true),Ui.Red);
                Ui.Text(new Rect(mid-410,419,332,40),ClubName,23,bold:true);
                Ui.Text(new Rect(mid+78,419,332,40),Rival(rival),23,bold:true);
                Versus(w);
                Ui.Text(new Rect(0,90,w,34),"ONE ROUND     /     60 SECONDS     /     FIXED RATINGS",19,Ui.Dim,bold:true);
                Ui.Text(new Rect(0,475,w,38),club.LastDaily>=Today ? "BONUS CLAIMED    •    Play again for regular coins" : "+75 COINS FOR TODAY'S FIRST WIN",22,Ui.Gold,bold:true);
                Ui.Text(new Rect(0,516,w,30),"A new opponent every day",16,Ui.Dim);
                if (Ui.Button(new Rect(mid-162,567,324,74),"FIGHT",27,true)) Solo(EventMode.Daily);
            }
            if (BackButton()) state = State.Menu;
        }

        void DrawCups(float w)
        {
            Title(w,"TOURNAMENTS");
            float x = w/2 - 404;
            for (int i = 0; i < 2; i++)
            {
                using var tile = InterfaceMotion.Reveal(.04f+i*.08f,i==0 ? -40 : 40,0);
                float left = x+i*420;
                Ui.Card(new Rect(left,108,388,465));
                Ui.Text(new Rect(left,132,388,48), i==0 ? "KNOCKOUT CUP" : "RIVALRY CUP",27,Ui.Gold,bold:true);
                Ui.Text(new Rect(left,181,388,38),i==0 ? "SOLO   /   FOUR BOXERS" : "WI-FI   /   TWO PLAYERS",15,Ui.Dim,bold:true);
                if (i==0)
                {
                    Ui.Text(new Rect(left,246,388,116),ClubName+"   vs   "+Rival(0)+"\n\n"+Rival(1)+"   vs   "+Rival(2),18,bold:true);
                    Ui.Text(new Rect(left,372,388,48),"Win the semifinal and the final.",17,Ui.Dim);
                    if (Ui.Button(new Rect(left+24,464,340,74),"ENTER SOLO CUP",21,true))
                    { secondLeg=false; cupSeed=UnityEngine.Random.Range(1,100000); Solo(EventMode.Cup); }
                }
                else
                {
                    Ui.Text(new Rect(left,235,388,116),"First to two wins takes the cup.\nDraws are replayed.\nBoth fighters start equally rated.",18);
                    if (Ui.Button(new Rect(left+24,383,340,65),"CREATE TOURNAMENT",20,true)) OpenRoom(true,false);
                    if (Ui.Button(new Rect(left+24,463,340,65),"JOIN TOURNAMENT",20)) OpenRoom(true,true);
                }
            }
            Ui.Text(new Rect(0,594,w,42),"CUP CHAMPION    /    +100 BONUS COINS",19,Ui.Gold,bold:true);
            if (BackButton()) state=State.Menu;
        }

        void OpenRoom(bool cup, bool join)
        {
            series=cup; joining=join; state=State.Room; roomNotice="";
            if (cup && !join) HostRoom();
        }

        void HostRoom()
        {
            localIP = ClubLink.LocalAddress();
            room = new ClubLink();
            room.Create(series, club.Female, UnityEngine.Random.Range(1000,10000));
        }

        void LeaveRoom()
        {
            room?.Dispose(); room=null; joining=false;
            state=series ? State.Cups : State.Menu;
        }

        void DrawRoom(float w)
        {
            Title(w,series ? "RIVALRY CUP" : "1 V 1");
            float mid=w*.5f, x=mid-300;
            using var card=InterfaceMotion.Reveal(.05f,0,20);
            Ui.Card(new Rect(x-36,112,672,464));
            Ui.Text(new Rect(x,136,600,42),"PRIVATE ROOM    /    SAME WI-FI",20,Ui.Gold,bold:true);
            if (room != null && room.Error != null) { roomNotice = room.Error; room.Dispose(); room=null; }
            if (room == null)
            {
                if (!joining)
                {
                    Ui.Text(new Rect(x,193,600,75),"Two devices, two human players.\nClub upgrades are off for both corners.",18,Ui.Dim);
                    if (Ui.Button(new Rect(x,298,600,82),"CREATE ROOM",24,true)) HostRoom();
                    if (Ui.Button(new Rect(x,400,600,82),"JOIN ROOM",24)) joining=true;
                }
                else
                {
                    Ui.Text(new Rect(x,202,190,62),"HOST IP",18,Ui.Dim);
                    ip=Ui.Field(new Rect(x+200,202,385,62),ip,15);
                    Ui.Text(new Rect(x,280,190,62),"ROOM CODE",18,Ui.Dim);
                    code=Ui.Field(new Rect(x+200,280,385,62),code,4);
                    if (Ui.Button(new Rect(x+46,395,508,80),"JOIN",25,true))
                    {
                        int.TryParse(code,out int n);
                        room=new ClubLink(); room.Join(ip.Trim(),n);
                    }
                }
                Ui.Text(new Rect(x,492,600,59),roomNotice,17,Ui.Gold);
            }
            else if (!room.Connected)
            {
                Ui.Text(new Rect(x,209,600,52),room.Host ? "Share this address and code with your opponent" : "Connecting to "+ip,19,Ui.Dim);
                if (room.Host)
                {
                    Ui.Text(new Rect(x,276,600,62),localIP,30,bold:true);
                    Ui.Text(new Rect(x,346,600,88),room.Code.ToString(),61,Ui.Gold,bold:true);
                }
                Ui.Text(new Rect(x,464,600,45),"Waiting for opponent"+new string('.',1+(int)(Time.unscaledTime*2)%3),21,Ui.Dim);
            }
            else
            {
                Ui.Text(new Rect(x,205,600,52),room.Series ? "FIRST TO TWO   /   "+room.Wins+"  –  "+room.Losses : "THREE ROUNDS   /   60 SECONDS",23,bold:true);
                Ui.Text(new Rect(x,270,600,76),"Connected. Both players must be ready.\nOpening the menu during the fight keeps the clock running.",17,Ui.Dim);
                if (Ui.Button(new Rect(x,387,600,92),room.Ready ? "WAITING FOR OPPONENT" : "READY",24,true,!room.Ready)) room.Confirm();
            }
            if (BackButton()) LeaveRoom();
        }

        void UpdateRoom()
        {
            if (room == null) return;
            room.Poll(Time.unscaledDeltaTime);
            if (room.Error != null)
            {
                if (state == State.Fight && fp.Engine.Phase != Phase.Over)
                { fp.End(); state=State.Room; match=EventMode.Regular; }
                return;
            }
            if (!room.Start || state != State.Room) return;
            series=room.Series;
            fp.Link=room;
            string host=room.Female ? "AYA VOSS" : "KAI MERCER";
            string guest=room.Female ? Women[0] : Men[0];
            Launch(EventMode.Versus,room.Host ? host : guest,room.Host ? guest : host,FighterStats.Uniform(73),
                FighterStats.Uniform(73),series ? 1 : 3,60,.5f,room.Code + room.Wins + room.Losses,room.Female);
        }

        void PayResult(FightResult r)
        {
            champion=false;
            if (match == EventMode.Versus)
            {
                room.Complete();
                champion=room.Series && room.Wins>=2;
            }
            if (match == EventMode.Cup && r.Winner==0)
            {
                if (secondLeg) champion=true;
                else
                {
                    // Simulate the other semifinal using the same boxing rules.
                    var rival = new FightEngine(new Fighter { Stats=FighterStats.Styled(74,Style.Swarmer) },
                        new Fighter { Stats=FighterStats.Styled(74,Style.Puncher) },
                        new FightConfig { Rounds=3, RoundSeconds=60, Seed=cupSeed+1 });
                    var a=new FighterAI(rival,0,.55f,cupSeed+2); var b=new FighterAI(rival,1,.55f,cupSeed+3);
                    while (rival.Phase!=Phase.Over) { a.Update(.05f); b.Update(.05f); rival.Update(.05f); rival.Events.Clear(); }
                    finalist=rival.Result.Winner==1 ? 2 : 1;
                }
            }
            earned=fp.Billing.Sparring ? 0 : club.Record(r,champion,match==EventMode.Daily ? dayOfFight : -1);
            doubled=false; CountFight(r);
            SaveClub();
        }

        bool EventResult(Rect at,FightResult r)
        {
            if (match==EventMode.Regular) return false;
            bool next=match==EventMode.Cup && !secondLeg && r.Winner==0;
            bool replay=match==EventMode.Cup && r.Winner<0;
            bool more=match==EventMode.Versus && !room.Finished && room.Connected;
            string label=next ? "FINAL  /  "+Rival(finalist) : replay ? "REPLAY DRAW" : more ? "NEXT BOUT" : "MENU";
            bool again=match==EventMode.Quick || match==EventMode.Spar;   // nothing rides on these: straight back in
            if (again)
            {
                float big=(at.width-8)*.64f;
                if (Ui.Button(new Rect(at.x,at.y,big,at.height),"FIGHT AGAIN",24,true)) { var mode=match; fp.End(); Solo(mode); return true; }
                at=new Rect(at.x+big+8,at.y,at.width-big-8,at.height);
            }
            if (Ui.Button(at,label,again ? 18 : 24,!again))
            {
                fp.End(); match=EventMode.Regular;
                if (more) state=State.Room;
                else if (next || replay) { if (next) secondLeg=true; Solo(EventMode.Cup); }
                else { room?.Dispose(); room=null; state=State.Menu; }
            }
            return true;
        }
    }
}
