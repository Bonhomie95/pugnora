using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Pugnora.Career;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Exhibition: pick your fighter and your opponent from faces, records and ratings.
    public sealed partial class Hud
    {
        World exWorld; int exGender, exClass = (int)WeightClass.Welterweight, exMe = 7, exFoe = 6, exSide, aiLevel; bool exTitle;
        float rosterScroll = -1, rosterDragX, rosterMoved; bool rosterDrag;
        Bout exBout; Look exMeLook, exFoeLook; int exPlays;

        static readonly float[] AiSkills = { 0, 0.2f, 0.45f, 0.7f, 0.92f };
        static readonly string[] AiNames = { "ADAPTIVE", "ROOKIE", "CONTENDER", "PRO", "LEGEND" };
        static readonly string[] StatNames = { "POWER", "SPEED", "STAMINA", "CHIN", "DEFENCE", "TECHNIQUE", "HEART" };

        static string WeightName(WeightClass c) => System.Text.RegularExpressions.Regex.Replace(c.ToString(), "(?<=[a-z])(?=[A-Z])", " ");
        Look LookOf(Boxer b) => Look.For(b.Name, exGender == 1);
        static string BeltOf(Division d, Boxer b) => d.Belts.FirstOrDefault(kv => kv.Value == b).Key;
        static string RecordOf(Boxer b)
        {
            float rate = b.Style == Style.Puncher ? 0.7f : b.Style == Style.Swarmer ? 0.48f : 0.34f;
            return b.Wins + " W  " + b.Losses + " L  •  " + Mathf.RoundToInt(b.Wins * rate) + " KO";
        }

        void DrawExhibition(float W)
        {
            if (exWorld == null) exWorld = new World(2026);   // one fixed cast so exhibition names are familiar
            Ui.Backdrop(Ui.Back);
            var div = exWorld.Get((Gender)exGender, (WeightClass)exClass); var list = div.Rankings.ToList();
            exMe = Mathf.Clamp(exMe, 0, list.Count - 1); exFoe = Mathf.Clamp(exFoe, 0, list.Count - 1);
            if (exFoe == exMe) exFoe = (exMe + 1) % list.Count;
            var me = list[exMe]; var foe = list[exFoe];

            if (Ui.Button(new Rect(16, 14, 120, 48), "BACK")) { SavePrefs(); state = State.Menu; }
            Ui.Text(new Rect(W / 2 - 220, 10, 440, 54), "SELECT FIGHTERS", 32, Ui.Gold, bold: true);
            int g = Ui.Choice(new Rect(W - 276, 14, 260, 48), exGender, "MEN", "WOMEN");
            if (g != exGender) { exGender = g; rosterScroll = -1; }
            if (Stepper(new Rect(W / 2 - 200, 66, 400, 44), WeightName((WeightClass)exClass).ToUpper(), ref exClass, 9)) rosterScroll = -1;

            float pw = Mathf.Min(520, W / 2 - 84);
            if (FighterPanel(new Rect(W / 2 - 74 - pw, 122, pw, 352), LookOf(me), exSide == 0 ? "YOU  •  CHOOSING" : "YOU", Ui.Blue, me.Name, BeltOf(div, me), RecordOf(me), FighterStats.Styled(me.Rating, me.Style), false, exSide == 0)) exSide = 0;
            if (FighterPanel(new Rect(W / 2 + 74, 122, pw, 352), LookOf(foe), exSide == 1 ? "OPPONENT  •  CHOOSING" : "OPPONENT", Ui.Red, foe.Name, BeltOf(div, foe), RecordOf(foe), FighterStats.Styled(foe.Rating, foe.Style), true, exSide == 1)) exSide = 1;
            Ui.Text(new Rect(W / 2 - 74, 240, 148, 100), "VS", 62, Ui.Gold, bold: true, shadow: true);

            Roster(new Rect(16, 484, W - 32, 122), div, list);

            var belt = BeltOf(div, foe); if (belt == null) exTitle = false;
            float bw = Mathf.Min(270, (W - 364) / 3f);
            if (Ui.Button(new Rect(16, 628, bw, 66), exTitle ? "12 ROUNDS" : "ROUNDS: " + rounds, 20, false, !exTitle)) rounds = rounds == 3 ? 6 : rounds == 6 ? 12 : 3;
            string ai = "AI: " + AiNames[aiLevel] + (aiLevel == 0 ? "  " + Mathf.RoundToInt(FightPresenter.Adaptive.Rating * 100) : "");
            if (Ui.Button(new Rect(26 + bw, 628, bw, 66), ai, 18)) aiLevel = (aiLevel + 1) % AiNames.Length;
            if (Ui.Button(new Rect(36 + bw * 2, 628, bw, 66), belt == null ? "NO BELT AT STAKE" : exTitle ? World.Short(belt).ToUpper() + " TITLE: YES" : "TITLE FIGHT: NO", 17, exTitle, belt != null)) exTitle = !exTitle;
            if (Ui.Button(new Rect(W - 296, 620, 280, 82), "FIGHT", 38, true)) StartExhibition();
        }

        /// Returns true when tapped.
        static bool FighterPanel(Rect r, Look look, string tag, Color team, string name, string belt, string record, FighterStats s, bool mirrored, bool active)
        {
            if (active) Ui.Highlight(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10));
            Ui.Card(r);
            float w = Mathf.Min((r.height - 16) * 240f / 280f, r.width * 0.52f), h = w * 280f / 240f;
            var pr = new Rect(mirrored ? r.xMax - 8 - w : r.x + 8, r.yMax - 8 - h, w, h);
            Ui.Glow(new Rect(pr.x - pr.width * 0.1f, pr.y, pr.width * 1.2f, pr.height * 1.15f), new Color(team.r, team.g, team.b, 0.6f));
            var tex = Portraits.Get(look); if (tex != null) GUI.DrawTexture(pr, tex, ScaleMode.ScaleToFit, true);

            float ix = mirrored ? r.x + 18 : pr.xMax + 10, iw = r.width - w - 36;
            var at = TextAnchor.MiddleLeft;
            Ui.Text(new Rect(ix, r.y + 8, iw, 22), tag, 15, team, at, true);
            Ui.Text(new Rect(ix, r.y + 30, iw, 62), name, name.Length > 13 ? 23 : 28, Color.white, at, true);
            Ui.Text(new Rect(ix, r.y + 94, iw, 20), belt != null ? World.Short(belt).ToUpper() + " CHAMPION" : s.Style.ToString().ToUpper(), 14, belt != null ? Ui.Gold : Ui.Dim, at, true);
            Ui.Text(new Rect(ix, r.y + 114, iw, 20), record, 14, Ui.Dim, at);
            Ui.Text(new Rect(ix, r.y + 134, 92, 62), Mathf.RoundToInt(s.Overall).ToString(), 56, Ui.Gold, at, true);
            Ui.Text(new Rect(ix + 90, r.y + 146, iw - 90, 40), "OVERALL\nRATING", 13, Ui.Dim, at, true);
            float barX = ix + 78, barW = Mathf.Max(20, iw - 108);
            for (int i = 0; i < 7; i++)
            {
                float v = AttrUtil.Get(s, (Attr)i), y = r.y + 202 + i * 20;
                Ui.Text(new Rect(ix, y, 78, 20), StatNames[i], 11, Ui.Dim, at, true);
                Ui.Bar(new Rect(barX, y + 5, barW, 10), v / 100f, v >= 75 ? Ui.Gold : v >= 55 ? Ui.Green : Ui.Blue);
                Ui.Text(new Rect(barX + barW + 4, y, 28, 20), Mathf.RoundToInt(v).ToString(), 12, Color.white, at, true);
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// Faces of the whole division, ranked; drag to scroll, tap to pick.
        void Roster(Rect r, Division div, List<Boxer> list)
        {
            const float step = 102f;
            float max = Mathf.Max(0, list.Count * step - r.width);
            if (rosterScroll < 0) rosterScroll = (Mathf.Min(exMe, exFoe) - 2) * step;
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition)) { rosterDrag = true; rosterDragX = ev.mousePosition.x; rosterMoved = 0; }
            else if (ev.type == EventType.MouseDrag && rosterDrag)
            {
                float dx = ev.mousePosition.x - rosterDragX; rosterDragX = ev.mousePosition.x; rosterScroll -= dx; rosterMoved += Mathf.Abs(dx); ev.Use();
            }
            else if (ev.type == EventType.MouseUp && rosterDrag)
            {
                rosterDrag = false;
                int i = Mathf.FloorToInt((ev.mousePosition.x - r.x + rosterScroll) / step);
                if (rosterMoved < 16 && r.Contains(ev.mousePosition) && i >= 0 && i < list.Count) Pick(i);
            }
            rosterScroll = Mathf.Clamp(rosterScroll, 0, max);

            GUI.BeginGroup(r);
            int first = Mathf.Max(0, Mathf.FloorToInt(rosterScroll / step)), last = Mathf.Min(list.Count - 1, Mathf.CeilToInt((rosterScroll + r.width) / step));
            for (int i = first; i <= last; i++)
            {
                var card = new Rect(i * step - rosterScroll + 4, 4, step - 10, r.height - 8);
                var b = list[i];
                if (i == exMe || i == exFoe) Ui.Card(new Rect(card.x - 3, card.y - 3, card.width + 6, card.height + 6), i == exMe ? Ui.Blue : Ui.Red);
                Ui.Card(card);
                var face = new Rect(card.x + 4, card.y + 4, card.width - 8, card.width - 8);
                var tex = Portraits.Get(LookOf(b));
                if (tex != null) GUI.DrawTextureWithTexCoords(face, tex, new Rect(0, 1f - 240f / 280f, 1, 240f / 280f));
                Ui.Text(new Rect(card.x, face.yMax - 2, card.width, 22), "#" + (i + 1) + "   " + Mathf.RoundToInt(b.Rating), 14, i == exMe || i == exFoe ? Ui.Gold : Color.white, bold: true);
                if (div.Belts.ContainsValue(b)) { Ui.Disc(new Vector2(card.xMax - 14, card.y + 14), 10, Ui.Gold); Ui.Text(new Rect(card.xMax - 24, card.y + 4, 20, 20), "C", 13, Ui.Ink, bold: true); }
            }
            GUI.EndGroup();
        }

        void Pick(int i)
        {
            Sfx.Play("tick", 0.6f);
            if (exSide == 0) { if (i == exFoe) exFoe = exMe; exMe = i; exSide = 1; }
            else { if (i == exMe) exMe = exFoe; exFoe = i; }
        }

        void StartExhibition()
        {
            FightPresenter.AutoLevel = aiLevel == 0;
            SavePrefs();
            var d = exWorld.Get((Gender)exGender, (WeightClass)exClass); var list = d.Rankings.ToList(); var me = list[exMe]; var foe = list[exFoe];
            exBout = new Bout
            {
                Mine = new Fighter { Name = me.Name.ToUpper(), Stats = FighterStats.Styled(me.Rating, me.Style) },
                Foe = new Fighter { Name = foe.Name.ToUpper(), Stats = FighterStats.Styled(foe.Rating, foe.Style) },
                Config = new FightConfig { Rounds = exTitle ? 12 : rounds, RoundSeconds = 75f, Seed = ++exPlays * 7919 + exMe * 31 + exFoe },
                AiSkill = aiLevel == 0 ? FightPresenter.Adaptive.OpponentSkill() : AiSkills[aiLevel],
                Body = exTitle ? BeltOf(d, foe) : null, Class = (WeightClass)exClass
            };
            exMeLook = LookOf(me); exFoeLook = LookOf(foe);
            if (exFoeLook.Trunks == exMeLook.Trunks) exFoeLook.Trunks = (exFoeLook.Trunks + 3) % Palette.Trunks.Length;
            BeginBout(exBout, exMeLook, exFoeLook, FightPresenter.AutoLevel);
        }
    }
}
