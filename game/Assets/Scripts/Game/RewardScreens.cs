using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Reasons to come back: the Fight Week card, today's missions, packs, and the album they fill. The rules are in Rewards.
    public sealed partial class Hud
    {
        readonly List<Pull> pulls = new List<Pull>();
        float pulledAt; int pullCoins, pullsHeard, albumPick; bool pullBig, oddsOpen;
        string[] missionNews = new string[0];
        static readonly Color[] RarityColors = { new Color(.62f, .68f, .8f), new Color(.25f, .6f, 1f), new Color(.74f, .45f, 1f), new Color(1f, .77f, .24f) };
        static readonly string[] RarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

        /// The rewards record, moved to today first: every screen and every counted fight goes through here.
        Rewards Prizes { get { club.Rewards.Tick(DateTime.UtcNow, DateTimeOffset.Now.Offset); return club.Rewards; } }

        static string Wait(TimeSpan t) => t.TotalHours >= 1 ? (int)t.TotalHours + " H  " + t.Minutes + " M" : Math.Max(1, t.Minutes + (t.Seconds > 0 ? 1 : 0)) + " MIN";

        /// The club boxer in the kit worn from the album.
        Look MyLook() { var look = ClubLook(ClubName, club.Female); look.Trunks = club.Rewards.Trunks; look.Gloves = club.Rewards.Gloves; return look; }

        /// What one finished fight adds to today's missions. Returns nothing; the result screen reads missionNews.
        void CountFight(FightResult r)
        {
            var e = fp.Engine; var prizes = Prizes; var today = prizes.Today();
            var before = new bool[3]; for (int i = 0; i < 3; i++) before[i] = prizes.Done(i);
            prizes.Fought(new Tally
            {
                Won = r.Winner == 0, Stoppage = r.Method <= Method.TKO, Daily = match == EventMode.Daily, Sparring = fp.Billing.Sparring,
                Landed = e.F[0].Landed, Knockdowns = e.F[1].KnockdownsFight, TimesDown = e.F[0].KnockdownsFight, Bows = fp.Bows
            });
            missionNews = new string[3];
            for (int i = 0; i < 3; i++)
                missionNews[i] = prizes.Paid[i] ? null : today[i].Text + (prizes.Done(i) ? before[i] ? "   DONE" : "   DONE!" : "   " + prizes.Progress[i] + " / " + today[i].Count);
        }

        /// Under the result table: where today's three missions stand after this fight.
        void MissionNews(float W)
        {
            int n = missionNews.Count(s => s != null); if (n == 0) return;
            float span = Mathf.Min(360, (W - 40) / n), x = W / 2 - span * n / 2; int k = 0;
            foreach (var s in missionNews)
            {
                if (s == null) continue;
                Ui.Text(new Rect(x + span * k++, 368, span, 34), s, 14, s.EndsWith("!") ? Ui.Gold : s.EndsWith("DONE") ? Ui.Green : Ui.Dim, bold: true);
            }
        }

        /// The corner of the home screen that says something is waiting.
        void RewardsChip(float W)
        {
            var prizes = Prizes; int n = prizes.Waiting; var box = new Rect(W - 240, 20, 220, 58);
            using var enter = InterfaceMotion.Reveal(.2f, 26, 0);
            if (n > 0) Ui.Glow(new Rect(box.x - 34, box.y - 24, box.width + 68, box.height + 48), new Color(1, .56f, .14f, .32f + .16f * Mathf.Sin(InterfaceMotion.TimeAtRest * 3f)));
            if (Ui.Button(box, n > 0 ? "REWARDS   •   " + n : "REWARDS", 19, n > 0)) state = State.Rewards;
            int streak = prizes.Standing;
            Ui.Text(new Rect(box.x - 40, box.yMax + 4, box.width + 40, 22), streak > 0 ? streak + " DAY STREAK" + (prizes.CardReady ? "   •   KEEP IT ALIVE" : "") : "START A STREAK TODAY",
                13, Color.white, TextAnchor.MiddleRight, true, true);
        }

        void DrawRewards(float W)
        {
            Title(W, "REWARDS");
            var prizes = Prizes;
            if (pulls.Count > 0) { DrawPulls(W, prizes); return; }
            if (oddsOpen) { DrawOdds(W); return; }
            float cw = Mathf.Min(392, (W - 60) / 3f), gap = 14, x0 = W / 2 - cw * 1.5f - gap, top = 86, h = 548;
            Ui.Text(new Rect(W - 320, 18, 300, 44), club.Coins + "  COINS", 24, Ui.Gold, TextAnchor.MiddleRight, true);
            TimeSpan left = prizes.DayLeft(DateTimeOffset.Now.Offset);
            if (prizes.ClockBehind) Ui.Text(new Rect(20, 18, 420, 44), "Your device clock is behind.\nRewards carry on when it catches up.", 13, Ui.Red, TextAnchor.MiddleLeft);

            using (InterfaceMotion.Reveal(.03f, -24, 0))   // ------------------------------------------------ Fight Week
            {
                var c = new Rect(x0, top, cw, h); Ui.Card(c);
                Ui.Text(new Rect(c.x, c.y + 12, cw, 30), "FIGHT WEEK", 22, Ui.Gold, bold: true);
                Ui.Text(new Rect(c.x, c.y + 42, cw, 58), prizes.Standing.ToString(), 52, bold: true);
                Ui.Text(new Rect(c.x, c.y + 98, cw, 20), "DAY STREAK", 14, Ui.Dim, bold: true);
                Ui.Text(new Rect(c.x, c.y + 119, cw, 20), "Best " + prizes.BestStreak + "     •     " + prizes.Freezes + (prizes.Freezes == 1 ? " freeze" : " freezes"), 13, Ui.Dim);
                int at = prizes.CardStep % 7; bool whole = !prizes.CardReady && at == 0 && prizes.CardStep > 0;
                float tw = (cw - 32 - 24) / 4f;
                for (int i = 0; i < 7; i++)
                {
                    var step = Rewards.Week[i]; bool taken = whole || i < at, now = prizes.CardReady && i == at;
                    var t = new Rect(c.x + 16 + i % 4 * (tw + 8), c.y + 150 + i / 4 * 86, i == 6 ? tw * 2 + 8 : tw, 78);
                    if (now) Ui.Highlight(new Rect(t.x - 3, t.y - 3, t.width + 6, t.height + 6));
                    Ui.Card(t, taken ? new Color(.1f, .3f, .22f, .95f) : new Color(.13f, .17f, .27f, .95f));
                    Ui.Text(new Rect(t.x, t.y + 5, t.width, 16), "DAY " + (i + 1), 11, Ui.Dim, bold: true);
                    Ui.Text(new Rect(t.x, t.y + 22, t.width, 28), step.big ? step.coins + "  +  BIG PACK" : step.packs > 0 ? "PACK" : step.coins.ToString(), step.big ? 16 : 19, now ? Ui.Gold : Color.white, bold: true);
                    Ui.Text(new Rect(t.x, t.y + 52, t.width, 18), taken ? "TAKEN" : step.big ? "COINS, 3 CARDS" : step.packs > 0 ? "2 CARDS" : "COINS", 11, taken ? Ui.Green : Ui.Dim, bold: true);
                }
                Ui.Text(new Rect(c.x + 16, c.y + 328, cw - 32, 84), "Come back each day for the next step.\nA missed day uses a freeze, and a week kept earns one back.", 13, Ui.Dim);
                var claim = new Rect(c.x + 16, c.y + h - 76, cw - 32, 60);
                if (prizes.CardReady)
                {
                    Ui.Glow(new Rect(claim.x - 30, claim.y - 24, claim.width + 60, claim.height + 48), new Color(1, .56f, .14f, .3f));
                    if (Ui.Button(claim, "CLAIM DAY " + (at + 1), 22, true)) { club.Coins += prizes.ClaimCard(); SaveClub(); Sfx.Play("bell", .4f, 1.2f); }
                }
                else Ui.Button(claim, "NEXT STEP IN  " + Wait(left), 16, false, false);
            }

            using (InterfaceMotion.Reveal(.07f, 0, 24))   // ------------------------------------------------ missions
            {
                var c = new Rect(x0 + cw + gap, top, cw, h); Ui.Card(c); var today = prizes.Today();
                Ui.Text(new Rect(c.x, c.y + 12, cw, 30), "TODAY'S MISSIONS", 22, Ui.Gold, bold: true);
                Ui.Text(new Rect(c.x, c.y + 42, cw, 20), "New missions in  " + Wait(left), 13, Ui.Dim);
                for (int i = 0; i < 3; i++)
                {
                    var m = today[i]; var row = new Rect(c.x + 12, c.y + 72 + i * 132, cw - 24, 122); bool done = prizes.Done(i), paid = prizes.Paid[i];
                    Ui.Card(row, paid ? new Color(.1f, .3f, .22f, .95f) : new Color(.13f, .17f, .27f, .95f));
                    Ui.Text(new Rect(row.x + 12, row.y + 8, row.width - 24, 28), m.Text, 17, anchor: TextAnchor.MiddleLeft, bold: true);
                    Ui.Bar(new Rect(row.x + 12, row.y + 44, row.width - 110, 12), prizes.Progress[i] / (float)m.Count, done ? Ui.Green : Ui.Gold);
                    Ui.Text(new Rect(row.xMax - 96, row.y + 36, 86, 28), prizes.Progress[i] + " / " + m.Count, 14, Ui.Dim, TextAnchor.MiddleRight, true);
                    Ui.Text(new Rect(row.x + 12, row.y + 68, 150, 44), "+" + m.Coins + " COINS", 16, Ui.Gold, TextAnchor.MiddleLeft, true);
                    var take = new Rect(row.xMax - 152, row.y + 68, 142, 44);
                    if (paid) Ui.Text(take, "COLLECTED", 14, Ui.Green, bold: true);
                    else if (Ui.Button(take, "COLLECT", 17, true, done)) { club.Coins += prizes.ClaimMission(i); SaveClub(); Sfx.Play("bell", .35f, 1.35f); }
                }
                Ui.Text(new Rect(c.x, c.y + h - 62, cw, 44), prizes.AllPaid ? "All three collected: a pack is yours" : "Collect all three for a free pack", 15, prizes.AllPaid ? Ui.Green : Ui.Dim, bold: true);
            }

            using (InterfaceMotion.Reveal(.11f, 24, 0))   // ------------------------------------------------ packs
            {
                var c = new Rect(x0 + (cw + gap) * 2, top, cw, h); Ui.Card(c); int waiting = prizes.Packs + prizes.BigPacks;
                Ui.Text(new Rect(c.x, c.y + 12, cw, 30), "PACKS", 22, Ui.Gold, bold: true);
                Ui.Text(new Rect(c.x, c.y + 42, cw, 58), waiting.ToString(), 52, bold: true);
                Ui.Text(new Rect(c.x, c.y + 98, cw, 20), prizes.BigPacks > 0 ? "TO OPEN, A FIGHT WEEK PACK AMONG THEM" : "TO OPEN", 13, Ui.Dim, bold: true);
                if (Ui.Button(new Rect(c.x + 16, c.y + 128, cw - 32, 60), "OPEN A PACK", 22, true, waiting > 0)) OpenPack(prizes);

                bool Row(int i, string name, string note, string label, bool enabled)
                {
                    float y = c.y + 204 + i * 68;
                    Ui.Text(new Rect(c.x + 18, y, cw - 170, 26), name, 16, anchor: TextAnchor.MiddleLeft, bold: true);
                    Ui.Text(new Rect(c.x + 18, y + 26, cw - 170, 20), note, 12, Ui.Dim, TextAnchor.MiddleLeft);
                    return Ui.Button(new Rect(c.xMax - 150, y, 134, 48), label, 15, false, enabled);
                }
                if (Row(0, "DAILY PACK", "Free, once a day", prizes.FreePackReady ? "TAKE" : "TOMORROW", prizes.FreePackReady)) { prizes.TakeFreePack(); SaveClub(); Sfx.Play("tick", .6f); }
                bool afford = club.Coins >= Rewards.CoinPackPrice && prizes.CoinPacks < Rewards.CoinPacksADay;
                if (Row(1, "COIN PACK", Rewards.CoinPackPrice + " coins   •   " + (Rewards.CoinPacksADay - prizes.CoinPacks) + " of " + Rewards.CoinPacksADay + " left today", "BUY", afford) && prizes.BuyPack(ref club.Coins))
                { SaveClub(); Sfx.Play("tick", .6f); }
                bool adPack = prizes.AdPackReady && ads.IsReady;   // a pack for one advert the player chose to watch; never shown unasked
                string adLabel = !prizes.CanWatch || prizes.AdPacks >= Rewards.AdPacksADay ? "TOMORROW" : prizes.AdPackWait > TimeSpan.Zero ? Wait(prizes.AdPackWait) : ads.IsReady ? "WATCH" : "NO AD NOW";
                if (Row(2, "AD PACK", "Watch one advert   •   every 4 hours", adLabel, adPack))
                    ads.Show("pack", ok => { if (!ok) return; Prizes.TakeAdPack(); SaveClub(); });
                float half = (cw - 44) / 2f;
                if (Ui.Button(new Rect(c.x + 16, c.y + h - 76, half, 60), "ODDS", 17)) oddsOpen = true;
                if (Ui.Button(new Rect(c.x + 28 + half, c.y + h - 76, half, 60), "ALBUM  " + prizes.Owned.Count + "/" + Rewards.Catalogue.Length, 17)) state = State.Album;
            }
            if (BackButton()) state = State.Menu;
        }

        void OpenPack(Rewards prizes)
        {
            pulls.Clear(); pullBig = prizes.BigPacks > 0;
            pullCoins = prizes.Open(new System.Random(), pulls); club.Coins += pullCoins;
            SaveClub();   // what was in it is the player's before the cards have turned
            pulledAt = Time.unscaledTime; pullsHeard = 0;
        }

        Rect CardFace(Rect r, Collectible c, bool owned)
        {
            var tint = RarityColors[(int)c.Rarity];
            Ui.Card(r, owned ? new Color(.1f, .13f, .22f, .97f) : new Color(.05f, .06f, .1f, .9f));
            Ui.Fill(new Rect(r.x + 8, r.y + 7, r.width - 16, 4), owned ? tint : new Color(tint.r, tint.g, tint.b, .35f));
            float side = Mathf.Min(r.width - 36, r.height * .56f); var art = new Rect(r.center.x - side / 2, r.y + 18, side, side);
            if (!owned) Ui.Text(art, "?", (int)(side * .55f), new Color(1, 1, 1, .16f), bold: true);
            else if (c.Kind == 2) DrawFace(art, Look.For(c.Name, c.Female), tint);
            else if (c.Kind == 0) { Ui.Card(new Rect(art.x + side * .12f, art.y + side * .2f, side * .76f, side * .6f), Palette.Trunks[c.Value]); Ui.Fill(new Rect(art.x + side * .12f, art.y + side * .2f, side * .76f, side * .1f), Color.white); }
            else Ui.Draw(new Rect(art.x + side * .1f, art.y + side * .1f, side * .8f, side * .8f), Icon.Glove, new Look { Gloves = c.Value }.GloveColor);
            return art;
        }

        void DrawPulls(float W, Rewards prizes)
        {
            Ui.Backdrop(new Color(.008f, .011f, .034f, .9f));
            Ui.Text(new Rect(0, 74, W, 40), pullBig ? "FIGHT WEEK PACK" : "PACK OPENED", 26, Ui.Gold, bold: true);
            float cw = Mathf.Min(250, (W - 80) / 3f), ch = 348, gap = 20, x0 = W / 2 - (pulls.Count * cw + (pulls.Count - 1) * gap) / 2;
            float age = Time.unscaledTime - pulledAt;
            for (int i = 0; i < pulls.Count; i++)
            {
                float mine = age - .15f - i * .4f; if (mine < 0) continue;
                var p = pulls[i]; var c = p.Item; var r = new Rect(x0 + i * (cw + gap), 128, cw, ch); var tint = RarityColors[(int)c.Rarity];
                if (pullsHeard <= i) { pullsHeard = i + 1; Sfx.Play(c.Rarity >= Rarity.Epic ? "bells" : "tick", c.Rarity >= Rarity.Epic ? .5f : .7f); if (c.Rarity >= Rarity.Epic) Sfx.Shout("cheer", .5f); }
                using var turn = new InterfaceMotion.Layer(InterfaceMotion.Ease(mine, .42f), 0, 34, 1.16f, r.center.x, r.center.y);
                if (c.Rarity >= Rarity.Rare) Ui.Glow(new Rect(r.x - 40, r.y - 40, r.width + 80, r.height + 80), new Color(tint.r, tint.g, tint.b, .3f));
                var art = CardFace(r, c, true);
                Ui.Text(new Rect(r.x, art.yMax + 8, cw, 18), RarityNames[(int)c.Rarity] + (c.Kind == 2 ? "  LEGEND" : c.Kind == 0 ? "  TRUNKS" : "  GLOVES"), 12, tint, bold: true);
                Ui.Text(new Rect(r.x + 6, art.yMax + 26, cw - 12, 30), c.Name.ToUpper(), c.Name.Length > 14 ? 17 : 20, bold: true);
                Ui.Text(new Rect(r.x + 12, art.yMax + 56, cw - 24, 38), c.Kind == 2 ? c.Note : "Wear it from the album", 12, Ui.Dim);
                Ui.Text(new Rect(r.x, r.yMax - 34, cw, 26), p.New ? "NEW" : "OWNED    +" + p.Coins + " COINS", p.New ? 18 : 14, p.New ? Ui.Gold : Ui.Dim, bold: true);
            }
            if (age < .3f + pulls.Count * .4f) return;
            Ui.Text(new Rect(0, 488, W, 34), "+" + pullCoins + " COINS", 22, Ui.Gold, bold: true);
            int more = prizes.Packs + prizes.BigPacks;
            if (more > 0 && Ui.Button(new Rect(W / 2 - 250, 540, 240, 68), "OPEN NEXT  (" + more + ")", 19, true)) OpenPack(prizes);
            if (Ui.Button(new Rect(more > 0 ? W / 2 + 10 : W / 2 - 120, 540, 240, 68), "DONE", 21, more == 0)) pulls.Clear();
        }

        /// Everything a pack can hold and how likely each is, open to read before any pack is opened.
        void DrawOdds(float W)
        {
            float w = Mathf.Min(1080, W - 60), x = W / 2 - w / 2;
            Ui.Card(new Rect(x, 82, w, 548));
            Ui.Text(new Rect(x + 24, 92, w - 48, 104), Rewards.OddsText, 14, anchor: TextAnchor.MiddleLeft);
            for (int k = 0; k < 4; k++)
            {
                float y = 206 + k * 94;
                Ui.Text(new Rect(x + 24, y, 190, 84), RarityNames[k] + "\n" + Mathf.RoundToInt(Rewards.Odds[k] * 100) + "%", 17, RarityColors[k], TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(x + 214, y, w - 238, 84), string.Join(",  ", Rewards.Catalogue.Where(c => (int)c.Rarity == k).Select(c => c.Name)), 14, Ui.Dim, TextAnchor.MiddleLeft);
            }
            Ui.Text(new Rect(x + 24, 584, w - 48, 36), "Packs are earned by playing, with coins won in the ring, or by an advert you choose to watch. They are never sold for money.", 13, Ui.Dim);
            if (BackButton()) oddsOpen = false;
        }

        void DrawAlbum(float W)
        {
            Title(W, "ALBUM");
            var prizes = Prizes; var all = Rewards.Catalogue;
            float cw = Mathf.Min(150, (W - 40 - 56) / 8f), ch = 150, x0 = W / 2 - (cw * 8 + 56) / 2, y0 = 82;
            int toPage = 6 - prizes.Owned.Count % 6;
            Ui.Text(new Rect(W - 440, 18, 420, 44), prizes.Owned.Count + " / " + all.Length + "  CARDS", 24, Ui.Gold, TextAnchor.MiddleRight, true);
            if (prizes.Owned.Count < all.Length) Ui.Text(new Rect(20, 18, 420, 44), toPage + (toPage == 1 ? " more card" : " more cards") + " for the next page: +200 coins", 14, Ui.Dim, TextAnchor.MiddleLeft);
            albumPick = Mathf.Clamp(albumPick, 0, all.Length - 1);
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i]; bool own = prizes.Has(c.Id); var cell = new Rect(x0 + i % 8 * (cw + 8), y0 + i / 8 * (ch + 8), cw, ch);
                using var enter = InterfaceMotion.Reveal(.015f * i, 0, 12);
                if (i == albumPick) Ui.Highlight(new Rect(cell.x - 3, cell.y - 3, cw + 6, ch + 6));
                var art = CardFace(cell, c, own);
                Ui.Text(new Rect(cell.x + 2, art.yMax + 4, cw - 4, 32), c.Name, 12, own ? Color.white : Ui.Dim, bold: true);
                if (own && prizes.Wearing(c) && c.Kind != 2) Ui.Text(new Rect(cell.x, cell.yMax - 22, cw, 18), "WORN", 11, Ui.Gold, bold: true);
                else Ui.Text(new Rect(cell.x, cell.yMax - 22, cw, 18), RarityNames[(int)c.Rarity], 10, RarityColors[(int)c.Rarity], bold: true);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) { albumPick = i; Sfx.Play("tick", .5f); }
            }
            var pick = all[albumPick]; bool mine = prizes.Has(pick.Id); float px = W / 2 - 400;
            Ui.Card(new Rect(px, 562, 800, 76));
            string what = pick.Kind == 2 ? (pick.Note + ".  " + (mine ? "Pick " : "Own this card to pick ") + (pick.Female ? "her" : "him") + " in Exhibition, " + WeightName((WeightClass)pick.Value).ToLower() + (pick.Female ? ", women." : ", men."))
                : mine ? "Your club boxer can wear this in Quick Fight, Sparring, the Daily Challenge and the cups." : "Found in packs. Your club boxer can wear it once it is yours.";
            Ui.Text(new Rect(px + 20, 566, 560, 28), pick.Name.ToUpper() + "     " + RarityNames[(int)pick.Rarity], 17, RarityColors[(int)pick.Rarity], TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(px + 20, 592, pick.Kind == 2 || !mine ? 760 : 590, 42), what, 13, Ui.Dim, TextAnchor.MiddleLeft);
            if (mine && pick.Kind != 2 && Ui.Button(new Rect(px + 628, 574, 156, 52), prizes.Wearing(pick) ? "TAKE OFF" : "WEAR", 17, !prizes.Wearing(pick))) { prizes.Wear(pick); SaveClub(); Sfx.Play("tick", .6f); }
            if (BackButton()) state = State.Rewards;
        }
    }
}
