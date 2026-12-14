using UnityEngine;
using Pugnora.Controls;
using Pugnora.Sim;

namespace Pugnora.Game
{
    /// Drives a Blender-authored boxer (BoxerRig) from engine state.
    public sealed class FighterView
    {
        public readonly Transform Root;
        public bool Down, FirstPerson; public readonly bool IsPlayer;
        readonly BoxerRig rig;
        Vector3 kick; float flash, oneShotUntil, lastDist = 0.6f; bool slipping, victory; string baseName = "";

        public FighterView(string name, Look look, bool player)
        {
            IsPlayer = player;
            var trunks = Palette.Trunks[look.Trunks % Palette.Trunks.Length];
            var gloves = look.Gloves == 2 ? new Color(0.06f, 0.06f, 0.07f) : look.Gloves == 3 ? new Color(0.95f, 0.72f, 0.15f) : Color.Lerp(trunks, Color.black, 0.15f);
            rig = new BoxerRig(look.Female ? "Boxer_F" : "Boxer_M", name, Palette.Skins[look.Skin % Palette.Skins.Length], trunks, gloves, new Color(0.07f, 0.05f, 0.04f));
            Root = rig.Holder.transform;
        }

        public void Dispose() { if (rig != null && rig.Holder != null) Object.Destroy(rig.Holder); }
        public void Reset() { victory = false; oneShotUntil = 0; baseName = ""; Down = false; rig.Play("Guard", 1f, 0f); }

        void OneShot(string clip, float secs, float fade = 0.06f) { rig.Play(clip, secs, fade); oneShotUntil = Time.time + secs; baseName = ""; }

        public void StartPunch(Intent i, float windup, float total, float reachM)
        {
            string c = i == Intent.Jab ? "Jab" : i == Intent.Cross ? "Cross" : i == Intent.HookLeft ? "HookL" : i == Intent.HookRight ? "HookR" : "Uppercut";
            OneShot(c, Mathf.Max(0.2f, total), 0.04f);
        }

        public void HitReact(Vector3 dir, float strength, bool head)
        {
            kick += dir * Mathf.Min(0.35f, strength * 0.03f); flash = 0.12f;
            if (!Down) OneShot(head ? "HitHead" : "HitBody", 0.45f, 0.03f);
        }

        public void BlockReact() { if (!Down && Time.time >= oneShotUntil) OneShot("GuardHit", 0.26f, 0.03f); }
        public void OnKnockdown() { OneShot("Knockdown", 1.2f, 0.04f); }
        public void OnGotUp() { OneShot("GetUp", 1.3f, 0.05f); }
        public void Victory() { victory = true; }
        public void SetFirstPerson(bool fp) { if (fp != FirstPerson) { FirstPerson = fp; rig.SetFirstPerson(fp); } }

        public void Tick(FightEngine e, int who, Vector3 basePos, Vector3 facing)
        {
            var f = e.F[who]; Down = f.Down;
            kick = Vector3.Lerp(kick, Vector3.zero, Time.deltaTime * 9f);
            flash = Mathf.Max(0, flash - Time.deltaTime);
            Root.position = Vector3.Lerp(Root.position, basePos + kick, Time.deltaTime * 18f);
            Root.rotation = Quaternion.Slerp(Root.rotation, Quaternion.LookRotation(facing, Vector3.up), Time.deltaTime * 14f);

            bool slipNow = e.Time < f.SlipUntil;
            if (slipNow && !slipping && !Down) OneShot(f.SlipSide < 0 ? "SlipL" : "SlipR", 0.35f, 0.04f);
            slipping = slipNow;

            if (Time.time >= oneShotUntil)
            {
                bool moving = Mathf.Abs(e.Distance - lastDist) > 0.0008f;
                string want; float secs;
                if (f.Down) { want = "Down"; secs = 3f; }
                else if (victory) { want = "Win"; secs = 1.4f; }
                else if (e.Time < f.ClinchUntil) { want = "Clinch"; secs = 1f; }
                else if (f.Daze > 65f) { want = "Dazed"; secs = 1.3f; }
                else if (e.GuardActive(who)) { want = "Guard"; secs = 1f; }
                else if (moving) { want = "Step"; secs = 0.6f; }
                else { want = "Idle"; secs = 1.2f; }
                if (want != baseName) { baseName = want; rig.Play(want, secs, 0.12f); }
            }
            lastDist = e.Distance;
            rig.Update(Time.deltaTime);
            rig.Tint(Color.white, flash * 5f);
        }
    }
}
