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
            Header(w, "BOXING CLUB", Icon.Dumbbell, Ui.Gold, "SPEND YOUR COINS, BUILD YOUR CLUB BOXER", true);
            float x = w * .5f - 410;
            using (InterfaceMotion.Reveal(.03f, -24,0))
            {
                Ui.Card(new Rect(x,94,308,510));
                DrawFace(new Rect(x+34,112,240,240),MyLook(),Ui.Blue);
                Ui.Text(new Rect(x,364,308,36),ClubName,26,bold:true);
                Ui.Text(new Rect(x,406,308,33),club.Wins+" W    "+club.Losses+" L    "+club.Draws+" D",20,Ui.Dim,bold:true);
                Ui.Text(new Rect(x,444,308,30),club.Stoppages+(club.Stoppages==1 ? " stoppage" : " stoppages")+"    /    "+club.Cups+(club.Cups==1 ? " cup" : " cups"),16,Ui.Gold);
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
            Header(w, "DAILY CHALLENGE", Ways[6].Sign, Ways[6].Hue, "A NEW OPPONENT EVERY DAY", true);
            int rival = Math.Abs(Today % 4);
            float mid = w*.5f;
            using (InterfaceMotion.Reveal(.07f,0,20))
            {
                DrawFace(new Rect(mid-400,130,300,300),MyLook(),Ui.Blue);
                DrawFace(new Rect(mid+100,130,300,300),ClubLook(Rival(rival),club.Female,true),Ui.Red);
                Ui.Text(new Rect(mid-416,436,332,40),ClubName,23,bold:true);
                Ui.Text(new Rect(mid+84,436,332,40),Rival(rival),23,bold:true);
                Versus(w);
                Ui.Text(new Rect(0,88,w,34),"ONE ROUND     /     60 SECONDS     /     FIXED RATINGS",19,Ui.Dim,bold:true);
                Ui.Text(new Rect(0,494,w,38),club.LastDaily>=Today ? "BONUS CLAIMED    •    Play again for regular coins" : "+75 COINS FOR TODAY'S FIRST WIN",22,Ui.Gold,bold:true);
                if (Ui.Button(new Rect(mid-170,560,340,84),"FIGHT",28,true)) Solo(EventMode.Daily);
            }
        }

        void DrawCups(float w)
        {
            var way = Ways[3];
            Header(w, "TOURNAMENTS", way.Sign, way.Hue, "CUP CHAMPION  /  +100 BONUS COINS", true);
            float cw = Mathf.Min(520, (w - 72) / 2);
            for (int i = 0; i < 2; i++)
            {
                using var tile = InterfaceMotion.Reveal(.04f+i*.08f,i==0 ? -40 : 40,0);
                var c = new Rect(w/2 + (i==0 ? -cw-16 : 16),96,cw,600);
                Ui.Card(c);
                Ui.Fill(new Rect(c.x+30,c.y+2,cw-60,3),way.Hue);
                Ui.Text(new Rect(c.x,c.y+14,cw,44), i==0 ? "KNOCKOUT CUP" : "RIVALRY CUP",27,Ui.Gold,bold:true);
                Ui.Text(new Rect(c.x,c.y+56,cw,26),i==0 ? "SOLO   /   FOUR BOXERS" : "WI-FI   /   TWO PLAYERS",14,Ui.Dim,bold:true);
                if (i==0)
                {
                    // the draw: the two semifinals down the left, their lines meeting at the cup
                    const float s = 78; float fx = c.x+26, top = c.y+118, join = c.xMax-150, meet = c.xMax-112; var line = new Color(1,1,1,.24f);
                    for (int k = 0; k < 4; k++)
                    {
                        float fy = top + k*(s+10) + k/2*26, half = top + 83 + k/2*202;   // half: where this boxer's semifinal sends its winner on
                        if (k%2 == 0) Ui.Text(new Rect(fx,fy-20,160,18),k==0 ? "SEMIFINAL 1" : "SEMIFINAL 2",11,Ui.Dim,TextAnchor.MiddleLeft,true);
                        DrawFace(new Rect(fx,fy,s,s),k==0 ? MyLook() : ClubLook(Rival(k-1),club.Female,true),k==0 ? Ui.Blue : Ui.Red);
                        Ui.Text(new Rect(fx+s+12,fy,150,s),k==0 ? ClubName : Rival(k-1),15,k==0 ? Color.white : Ui.Dim,TextAnchor.MiddleLeft,true);
                        Ui.Fill(new Rect(fx+s+166,fy+s/2-1,join-fx-s-166,3),line);
                        Ui.Fill(new Rect(join,Mathf.Min(fy+s/2,half)-1,3,Mathf.Abs(fy+s/2-half)+3),line);
                        if (k%2 == 0) Ui.Fill(new Rect(join,half-1,meet-join,3),line);
                    }
                    Ui.Fill(new Rect(meet,top+82,3,205),line);
                    Ui.Fill(new Rect(meet,top+183,16,3),line);
                    var cup = new Rect(c.xMax-96,top+148,72,72);
                    Ui.Glow(new Rect(cup.x-34,cup.y-34,140,140),new Color(1,.68f,.2f,.34f));
                    Ui.Draw(cup,Icon.Cup,Ui.Gold);
                    Ui.Text(new Rect(cup.x-14,cup.yMax+2,100,20),"FINAL",12,Ui.Gold,bold:true);
                    if (Ui.Button(new Rect(c.x+24,c.yMax-84,cw-48,68),"ENTER SOLO CUP",21,true))
                    { secondLeg=false; cupSeed=UnityEngine.Random.Range(1,100000); Solo(EventMode.Cup); }
                }
                else
                {
                    const float s = 128; float mid = c.center.x;
                    DrawFace(new Rect(mid-44-s,c.y+108,s,s),ClubLook(ClubName,club.Female),Ui.Blue);
                    DrawFace(new Rect(mid+44,c.y+108,s,s),ClubLook(Rival(0),club.Female,true),Ui.Red);
                    Ui.Text(new Rect(mid-44,c.y+108,88,s),"VS",34,Ui.Gold,bold:true,shadow:true);
                    Ui.Text(new Rect(mid-74-s,c.y+240,s+60,24),ClubName,15,bold:true);
                    Ui.Text(new Rect(mid+14,c.y+240,s+60,24),Rival(0),15,Ui.Dim,bold:true);
                    Ui.Text(new Rect(c.x+20,c.y+286,cw-40,100),"First to two wins takes the cup.\nDraws are replayed.\nBoth fighters start equally rated.",17);
                    if (Ui.Button(new Rect(c.x+24,c.yMax-164,cw-48,68),"CREATE TOURNAMENT",20,true)) OpenRoom(true,false);
                    if (Ui.Button(new Rect(c.x+24,c.yMax-84,cw-48,68),"JOIN TOURNAMENT",20)) OpenRoom(true,true);
                }
            }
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
            var way = Ways[series ? 3 : 4];
            Header(w, series ? "RIVALRY CUP" : "1 V 1", way.Sign, way.Hue, "PRIVATE ROOM  /  SAME WI-FI");
            if (room != null && room.Error != null) { roomNotice = room.Error; room.Dispose(); room=null; }
            // The corners: the host boxes as the club's boxer, the guest as its first rival. Who stands where is only known once the two devices have met.
            bool met = room != null && room.Connected, host = room != null ? room.Host : !joining, female = met ? room.Female : club.Female;
            string first = female ? "AYA VOSS" : "KAI MERCER", second = (female ? Women : Men)[0];
            float cw = Mathf.Min(600,w-480), iw = cw-48, x = w*.5f-iw*.5f, side = Mathf.Min(250,(w-cw)*.5f-36);
            using (InterfaceMotion.Reveal(.09f,-30,0)) Corner(new Rect(x-40-side,176,side,side),"YOU",met || host ? host ? first : second : null,female,false);
            using (InterfaceMotion.Reveal(.09f,30,0)) Corner(new Rect(x+iw+40,176,side,side),"OPPONENT",met ? host ? second : first : null,female,true);
            using var card=InterfaceMotion.Reveal(.05f,0,20);
            const float top = 156;
            Ui.Card(new Rect(x-24,top,cw,404));
            Ui.Fill(new Rect(x+6,top+2,iw-12,3),way.Hue);
            if (room == null)
            {
                if (!joining)
                {
                    Ui.Text(new Rect(x,top+22,iw,64),"Two devices, two human players.\nClub upgrades are off for both corners.",17,Ui.Dim);
                    if (Ui.Button(new Rect(x,top+102,iw,88),"CREATE ROOM",24,true)) HostRoom();
                    if (Ui.Button(new Rect(x,top+206,iw,88),"JOIN ROOM",24)) joining=true;
                }
                else
                {
                    Ui.Text(new Rect(x,top+18,iw,36),"The host's screen shows both.",17,Ui.Dim);
                    Ui.Text(new Rect(x,top+66,150,62),"HOST IP",17,Ui.Dim,TextAnchor.MiddleLeft);
                    ip=Ui.Field(new Rect(x+150,top+66,iw-150,62),ip,15);
                    Ui.Text(new Rect(x,top+140,150,62),"ROOM CODE",17,Ui.Dim,TextAnchor.MiddleLeft);
                    code=Ui.Field(new Rect(x+150,top+140,iw-150,62),code,4);
                    if (Ui.Button(new Rect(x,top+220,iw,82),"JOIN",25,true))
                    {
                        int.TryParse(code,out int n);
                        room=new ClubLink(); room.Join(ip.Trim(),n);
                    }
                }
                Ui.Text(new Rect(x,top+306,iw,90),roomNotice,16,Ui.Gold);
            }
            else if (!room.Connected)
            {
                Ui.Text(new Rect(x,top+20,iw,56),room.Host ? "Share this address and code with your opponent" : "Connecting to "+ip,18,Ui.Dim);
                if (room.Host)
                {
                    Ui.Text(new Rect(x,top+86,iw,18),"HOST IP",12,Ui.Dim,bold:true);
                    Ui.Text(new Rect(x,top+104,iw,50),localIP,30,bold:true);
                    Ui.Text(new Rect(x,top+170,iw,18),"ROOM CODE",12,Ui.Dim,bold:true);
                    Ui.Text(new Rect(x,top+186,iw,92),room.Code.ToString(),68,Ui.Gold,bold:true);
                }
                Ui.Text(new Rect(x,top+320,iw,45),"Waiting for opponent"+new string('.',1+(int)(Time.unscaledTime*2)%3),21,Ui.Dim);
            }
            else
            {
                Ui.Text(new Rect(x,top+36,iw,52),room.Series ? "FIRST TO TWO   /   "+room.Wins+"  –  "+room.Losses : "THREE ROUNDS   /   60 SECONDS",23,bold:true);
                Ui.Text(new Rect(x,top+100,iw,90),"Connected. Both players must be ready.\nOpening the menu during the fight keeps the clock running.",16,Ui.Dim);
                if (Ui.Button(new Rect(x,top+226,iw,96),room.Ready ? "WAITING FOR OPPONENT" : "READY",24,true,!room.Ready)) room.Confirm();
            }
        }

        /// One corner of a room: the boxer who will stand there, or a blank card until that is known.
        static void Corner(Rect r, string role, string name, bool female, bool red)
        {
            var hue = red ? Ui.Red : Ui.Blue;
            if (name != null) DrawFace(r,ClubLook(name,female,red),hue);
            else { Ui.Card(r,new Color(.05f,.06f,.1f,.9f)); Ui.Text(r,"?",(int)(r.width*.5f),new Color(1,1,1,.16f),bold:true); }
            Ui.Text(new Rect(r.x,r.yMax+10,r.width,20),role,13,hue,bold:true);
            Ui.Text(new Rect(r.x-20,r.yMax+30,r.width+40,32),name ?? (red ? "WAITING" : "THE HOST DECIDES"),20,name == null ? Ui.Dim : Color.white,bold:true);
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
