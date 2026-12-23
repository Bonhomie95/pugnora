using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pugnora.Controls;
using Pugnora.Game;
using Pugnora.Sim;
using UnityEngine;
using UnityEngine.TestTools;

/// Film strips of the real presenter driven by a scripted engine: footwork, punches, knockdown and get-up, clinch.
/// Also logs how far planted feet slide, which is what reads as skating.
public class MotionStripTests
{
    FightPresenter fight; FightEngine e; Camera cam; string dir;
    readonly Dictionary<string, Vector3> lastFoot = new Dictionary<string, Vector3>();
    float drift, planted, eyeFar, refNear = 9f; int refFrames, refBlocking, refOutside, refFront, eyeFrames, eyeSeen;

    readonly List<Renderer> hidden = new();
    [TearDown]
    public void ResetScene()
    {
        foreach (var rope in hidden) if (rope != null) rope.enabled = true;
        hidden.Clear();
        if (fight != null) { fight.End(); fight.Scripted = false; }
        if (cam != null) UnityEngine.Object.DestroyImmediate(cam.gameObject);
        if (Camera.main != null) Camera.main.ResetAspect();
        Time.captureDeltaTime = 0;
    }

    [UnityTest]
    public IEnumerator Motion()
    {
        dir = Environment.GetEnvironmentVariable("PUGNORA_SHOTS");
        if (string.IsNullOrEmpty(dir)) yield break;
        Time.captureDeltaTime = 1f / 30f;
        fight = UnityEngine.Object.FindFirstObjectByType<FightPresenter>();
        cam = new GameObject("StripCamera").AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.06f);
        cam.nearClipPlane = 0.05f;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.name.StartsWith("Rope")) { hidden.Add(r); r.enabled = false; }   // ropes would cross the strips
        Begin();

        // footwork: walk in, back off, circle, then stop; then the same again as a very quick fighter
        foreach (var (name, pace) in new[] { ("walk", 60f), ("walk_fast", 95f) })
        {
            e.F[0].Stats.Speed = pace;
            yield return Strip(name, 12, 0.25f, t => { var f = e.F[0]; f.Advance = t < 1f ? 1f : t < 1.6f ? -1f : 0f; f.Strafe = t >= 1.6f && t < 2.6f ? 1f : 0f; }, Side);
            Report(name);
        }
        e.F[0].Stats.Speed = 60;

        // punches from just in range
        e.Distance = 0.55f; yield return Run(0.8f);
        foreach (var punch in new[] { Intent.Jab, Intent.Cross, Intent.HookLeft, Intent.Uppercut })
        {
            e.F[0].Stamina = 100; Assert.IsTrue(e.Act(0, punch), punch.ToString());
            yield return Strip(punch.ToString(), 8, 0.07f, null, Side);
            yield return Run(0.6f); e.Distance = 0.55f; yield return Run(0.3f);
        }

        // holding on, then pulled apart
        e.Distance = 0.3f; yield return Run(0.4f);
        Assert.IsTrue(e.Act(0, Intent.Clinch), "clinch");
        yield return Strip("clinch", 12, 0.25f, null, Quarter);
        Report("clinch");

        // knocked down, counted, up again: the foe goes down first, watched wide, then the player, watched close
        foreach (int victim in new[] { 1, 0 })
        {
            Begin(); yield return Run(0.3f);
            yield return Floor(victim);
            e.F[victim].GetUpAt = 4.5f;
            var downed = victim; var across = Across();
            yield return Strip(victim == 1 ? "down_wide" : "down_close", 24, 0.35f, null, () => { if (downed == 1) Wide(); else Close(downed, across); });
            Report("knockdown " + victim);
        }

        // the other ways down: a shot to the body puts them on a knee, a hook spins them as they go
        foreach (var (name, punch, body) in new[] { ("down_body", Intent.Cross, true), ("down_hook", Intent.HookRight, false) })
        {
            Begin(); yield return Run(0.3f);
            yield return Floor(0, punch, body);
            var stood = GameObject.Find("Player").transform.rotation;
            e.F[0].GetUpAt = body ? 6.5f : 8.8f; var across = Across();   // the late riser tries once and fails first
            float low = 9f, turned = 0f, tried = 0f, after = 9f;
            yield return Strip(name, 24, 0.3f, t =>
            {
                float c = e.F[0].DownCount, up = View(0, "Head").position.y;
                if (c > 2.3f && c < 3.2f) tried = Mathf.Max(tried, up); if (c > 3.7f && c < 4.3f) after = Mathf.Min(after, up);
                if (t < 1f || t > 2f) return;
                low = Mathf.Min(low, View(0, "Head").position.y); turned = Mathf.Max(turned, Quaternion.Angle(stood, GameObject.Find("Player").transform.rotation));
            }, () => Close(0, across));
            if (body) Assert.Greater(low, 0.55f, "a body shot should leave them on a knee, not flat");
            else
            {
                Assert.Less(low, 0.45f, "a hook should put them down"); Assert.Greater(turned, 40f, "a hook should spin them as they fall");
                Assert.Greater(tried, after + 0.15f, $"a slow riser should try, and fall back ({tried:0.00} then {after:0.00} m)");
            }
        }

        // frantic tapping can turn a lost cause into a get-up, and back, in the middle of an effort: the head must never jump
        foreach (var (flip, to) in new[] { (2.5f, 9.9f), (6.5f, 9.9f), (6.5f, 10.6f) })
        {
            Begin(); yield return Run(0.3f); yield return Floor(0);
            e.F[0].GetUpAt = to > 10f ? 9.9f : 10.5f;
            var was = View(0, "Head").position; float jump = 0f, since = 0f, when = 0f; bool flipped = false;
            while (e.Phase == Phase.Counting && e.F[0].Down && e.F[0].DownCount < 9.8f)
            {
                if (!flipped && e.F[0].DownCount >= flip) { e.F[0].GetUpAt = to; flipped = true; }
                yield return null; since += 1f / 30f;
                var now = View(0, "Head").position;
                if (since > 1.6f && Vector3.Distance(now, was) > jump) { jump = Vector3.Distance(now, was); when = e.F[0].DownCount; }
                was = now;
            }
            Debug.Log($"TAP odds turned to {to} at {flip}: the head moved {jump:0.000} m in its worst frame, at count {when:0.0}");
            Assert.IsTrue(flipped, "the odds never turned");
            Assert.Less(jump, 0.16f, $"the head jumped when the odds turned to {to} at {flip}");
        }

        // your own arms and chest from your own eyes: a woman's kit, at long, mid and the closest range there is,
        // ducking and slipping, and looking down at someone on the canvas
        Begin(women: true); fight.Cam = CamMode.FirstPerson; yield return Run(0.8f);
        foreach (var (name, gap) in new[] { ("fp_long", 0.75f), ("fp_mid", 0.35f), ("fp_close", 0f) })
        {
            var punches = new[] { Intent.Jab, Intent.Cross, Intent.HookLeft, Intent.Uppercut };
            int next = 0;
            yield return Strip(name, 16, 0.08f, t => { if (t >= next * 0.4f && next < 4) { e.Distance = gap; e.F[0].Stamina = 100; e.Act(0, punches[next]); next++; } }, null);
        }
        Begin(women: true); fight.Cam = CamMode.FirstPerson; e.Distance = 0f; yield return Run(0.8f);
        var moves = new[] { Intent.Duck, Intent.SlipLeft, Intent.SlipRight }; int step = 0;
        yield return Strip("fp_evade", 12, 0.15f, t => { if (t >= step * 0.6f && step < 3) { e.Distance = 0f; e.F[0].Stamina = 100; e.Act(0, moves[step]); step++; } }, null);
        // their punches come at your eyes: the glove must stop short of the lens
        Begin(women: true); fight.Cam = CamMode.FirstPerson; yield return Run(0.8f);
        var incoming = new[] { Intent.Jab, Intent.Cross, Intent.HookLeft, Intent.Uppercut }; int thrown = 0; float lensRoom = 9f;
        yield return Strip("fp_incoming", 32, 0.1f, t =>
        {
            if (thrown < 4 && t >= thrown * 0.6f && e.CanAct(1)) { e.Distance = 0.3f; e.F[1].Stamina = 100; e.F[0].Health = 100; Assert.IsTrue(e.Act(1, incoming[thrown]), incoming[thrown].ToString()); thrown++; }
            if (thrown > 0) lensRoom = Mathf.Min(lensRoom, Vector3.Distance(Camera.main.transform.position, fight.GloveWorld(1, incoming[thrown - 1])));
        }, null);
        Assert.AreEqual(4, thrown, "not all their punches were thrown");
        Debug.Log($"LENS their glove came no closer than {lensRoom:0.00} m");
        Assert.Greater(lensRoom, 0.17f, "their glove went through the lens");
        yield return Floor(1); e.F[1].GetUpAt = 4.5f;
        yield return Strip("fp_down", 16, 0.4f, null, null);
        // your own get-up, mid-ring and trapped in a corner: his face stays in your picture, under the health bars
        foreach (var (corner, punch, body, tag) in new[] { (false, Intent.Cross, false, ""), (true, Intent.Cross, false, "_corner"), (false, Intent.HookRight, false, "_hook"), (true, Intent.HookLeft, false, "_hook_corner"), (false, Intent.Cross, true, "_body") })
        {
            Begin(); fight.Cam = CamMode.FirstPerson; yield return Run(0.8f);
            if (corner) { e.F[1].X = 2.4f; e.F[1].Z = 2.4f; e.F[0].X = 1.7f; e.F[0].Z = 1.7f; }
            else { e.F[0].X = e.F[0].Z = -0.3f; e.F[1].X = e.F[1].Z = 0.3f; }
            yield return Run(1f);
            yield return Floor(0, punch, body); e.F[0].GetUpAt = 6f;
            seen = unseen = 0; Camera.main.aspect = 2.17f;
            yield return Strip("fp_rise" + tag, 24, 0.4f, t => { if (t >= 0.7f) LookForHim(); }, null);
            SawHim("getting up" + tag);
        }
        fight.Cam = CamMode.ThirdPerson;
        Debug.Log($"EYES standing in first person the lens got {eyeFar:0.00} m from the head, sideways");
        Assert.Less(eyeFar, 0.2f, "the lens left your head, where your own neck is open to it");

        // ducking chest to chest: the head must not end up inside the other boxer
        Begin(); yield return Run(0.3f); e.Distance = 0f; yield return Run(0.5f);
        e.F[0].Stamina = 100; e.Act(0, Intent.Duck);
        float headRoom = 9f;
        yield return Strip("duck_close", 8, 0.07f, t => { e.Distance = 0f; if (t < 0.2f) return; var d = View(0, "Head").position - View(1, "Spine").position; d.y = 0; headRoom = Mathf.Min(headRoom, d.magnitude); }, Side);
        Debug.Log($"DUCK at the closest range the head stays {headRoom:0.00} m short of their spine");
        Assert.Greater(headRoom, 0.45f, "ducking in close put your head into them");

        // badly hurt: still a boxer in trouble
        Begin(); yield return Run(0.3f); e.Distance = 0.55f;
        yield return Strip("dazed", 12, 0.2f, t => e.F[1].Daze = 90f, Side);

        // knockdowns through the game's camera, mid-ring and in a corner, yours and theirs, up again and counted out:
        // the one on the canvas stays in the picture and the lens stays inside the ring
        foreach (var (name, victim, corner, upAt, punch, body) in new[] { ("down_game", 0, false, 4.5f, Intent.Cross, false), ("down_corner", 0, true, 4.5f, Intent.Cross, false), ("down_corner_foe", 1, true, 4.5f, Intent.Cross, false), ("down_out", 0, false, 20f, Intent.Cross, false),
            ("down_hook_game", 0, false, 4.5f, Intent.HookLeft, false), ("down_hook_corner", 1, true, 8f, Intent.HookRight, false), ("down_body_corner", 0, true, 6f, Intent.Cross, true), ("down_body_foe", 1, false, 6f, Intent.Cross, true) })
        {
            Begin(); yield return Run(0.3f);
            if (corner) { e.F[1].X = 2.4f; e.F[1].Z = 2.4f; e.F[0].X = 1.7f; e.F[0].Z = 1.7f; yield return Run(1f); }
            yield return Floor(victim, punch, body); e.F[victim].GetUpAt = upAt;
            int off = 0, on = 0; float far = 0;
            Camera.main.aspect = 2.17f;   // the phone's shape, whatever the editor's is
            yield return Strip(name, upAt > 10f ? 24 : 16, 0.5f, t =>
            {
                if (t < 1.5f || !e.F[victim].Down) return;
                var lens = Camera.main; var v = lens.WorldToViewportPoint(View(victim, "Spine").position);
                if (v.z > 0 && v.x > 0.2f && v.x < 0.8f && v.y > 0.1f && v.y < 0.8f) on++; else off++;
                far = Mathf.Max(far, Mathf.Abs(lens.transform.position.x), Mathf.Abs(lens.transform.position.z));
            }, null);
            Camera.main.ResetAspect();
            Assert.That(on, Is.GreaterThan(30), name + $": never filmed the count ({off} frames out of the picture)");
            Assert.AreEqual(0, off, name + ": the boxer on the canvas left the picture");
            Assert.That(far, Is.LessThan(3.4f), name + ": the lens went through the ropes");
        }

        // the referee, through the game's own camera: following, in a corner, parting a clinch, counting and waving it off
        refNear = 9f; refFrames = refBlocking = refOutside = refFront = eyeFrames = eyeSeen = 0;
        foreach (var view in new[] { CamMode.ThirdPerson, CamMode.FirstPerson })
        {
            Begin(); fight.Cam = view; string tag = view == CamMode.ThirdPerson ? "tp" : "fp";
            e.F[0].Stats.Speed = 95;   // the referee has to keep up with the quickest feet
            yield return Run(2.5f);
            yield return Strip("ref_follow_" + tag, 8, 0.6f, t => { e.F[0].Strafe = t < 3f ? 1f : 0f; }, null);
            e.F[1].X = 2.4f; e.F[1].Z = 2.4f; e.F[0].X = 1.7f; e.F[0].Z = 1.7f;   // trapped in a corner
            yield return Strip("ref_corner_" + tag, 4, 0.7f, null, null);
            e.F[1].X = 0.4f; e.F[1].Z = 0; e.F[0].X = -0.4f; e.F[0].Z = 0; yield return Run(1.5f);
            e.Distance = 0.3f; yield return Run(0.4f);
            e.F[0].ClinchReadyAt = 0; Assert.IsTrue(e.Act(0, Intent.Clinch), "clinch");
            yield return Strip("ref_clinch_" + tag, 8, 0.4f, null, null);
            int victim = view == CamMode.ThirdPerson ? 1 : 0;
            bool mine = view == CamMode.FirstPerson;
            if (mine) { e.F[0].X = e.F[0].Z = -0.3f; e.F[1].X = e.F[1].Z = 0.3f; yield return Run(1f); }   // their neutral corner is now square off to one side
            yield return Floor(victim);
            e.F[victim].GetUpAt = 20f;
            seen = unseen = 0;
            if (mine) Camera.main.aspect = 2.17f;
            yield return Strip("ref_count_" + tag, 8, 0.45f, t => { if (mine && t >= 0.7f) LookForHim(); }, null);
            while (e.Phase == Phase.Counting && e.F[victim].DownCount < 8.6f) { yield return Run(0.1f); if (mine) LookForHim(); }
            if (mine) SawHim("counted out");
            yield return Strip("ref_ko_" + tag, 8, 0.45f, null, null);
            Assert.AreEqual(Phase.Over, e.Phase, "counted out");
        }
        fight.Cam = CamMode.ThirdPerson;
        Debug.Log($"REF closest to a boxer while they fight {refNear:0.00} m; in the sightline {refBlocking} of {refFrames} frames; in your own view {eyeSeen} of {eyeFrames}; in the foreground {refFront}; outside the ropes {refOutside}");
        Assert.That(refFront, Is.LessThan(refFrames / 20), "the referee stood between the lens and the boxers");
        int referees = 0; foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr.name == "Referee" && tr.parent == null) referees++;
        Assert.AreEqual(1, referees, "one referee however many bouts");
        Assert.Greater(refNear, 0.6f, "keeps out of the way");
        Assert.AreEqual(0, refOutside, "stays in the ring");
        Assert.Less(refBlocking, refFrames / 20 + 1, "keeps out of the picture");
        Assert.Less(eyeSeen, eyeFrames / 4 + 1, "out of your own eyes while you fight");
        Time.captureDeltaTime = 0;
    }

    void Begin(bool women = false)
    {
        var me = new Look { Female = women, Skin = 0, Trunks = 0, Hair = women ? 9 : 3, Beard = women ? 0 : 1 }; var them = new Look { Female = women, Skin = 3, Trunks = 1, Gloves = 1, Hair = 6 };
        fight.Begin(new Fighter { Name = "A", Stats = FighterStats.Uniform(60) }, new Fighter { Name = "B", Stats = FighterStats.Uniform(60) }, new FightConfig { Rounds = 3, Seed = 4 }, 0.5f, me, them);
        fight.Cam = CamMode.ThirdPerson;   // another test may have left it in first person
        fight.Scripted = true; e = fight.Engine; lastFoot.Clear();
    }

    IEnumerator Floor(int victim, Intent punch = Intent.Cross, bool body = false)
    {
        e.Distance = 0.5f; yield return Run(0.6f);
        for (int tries = 0; tries < 40 && e.Phase == Phase.Fighting; tries++)
        {
            e.F[victim].Daze = 99.9f; e.F[1 - victim].Stamina = 100; e.Distance = 0.45f; e.Act(1 - victim, punch, 1f, body);
            yield return Run(0.7f);
        }
        Assert.AreEqual(Phase.Counting, e.Phase, "no knockdown");
    }

    Transform Ref() => GameObject.Find("Referee").transform;
    Vector3 RefHead() { foreach (var tr in Ref().GetComponentsInChildren<Transform>()) if (tr.name == "Head") return tr.position + Vector3.up * 0.1f; return default; }

    int seen, unseen;
    void LookForHim()
    {
        if (!e.F[0].Down) return;
        var face = Camera.main.WorldToViewportPoint(RefHead()); var crown = Camera.main.WorldToViewportPoint(RefHead() + Vector3.up * 0.1f);
        if (face.z > 0 && face.x > 0.15f && face.x < 0.85f && face.y > 0.2f && crown.y < 0.87f) seen++; else unseen++;
    }
    void SawHim(string when)
    {
        Camera.main.ResetAspect();
        Debug.Log($"COUNT from the canvas, {when}: his head clear in the picture for {seen} frames, hidden for {unseen}");
        Assert.Greater(seen, 30, when + ": the count was never watched");
        Assert.AreEqual(0, unseen, when + ": you lost sight of the man counting over you");
    }

    void WatchReferee()
    {
        var at = Ref().position; refFrames++;
        if (Mathf.Abs(at.x) > 3.15f || Mathf.Abs(at.z) > 3.15f) refOutside++;
        if (e.Phase == Phase.Fighting && e.Time > e.F[0].ClinchUntil + 1f)
            for (int who = 0; who < 2; who++) { var d = at - View(who, "Hips").position; d.y = 0; refNear = Mathf.Min(refNear, d.magnitude); }
        var lens = Camera.main; var mine = lens.WorldToViewportPoint(at + Vector3.up * 1.2f);
        if (fight.Cam == CamMode.FirstPerson && e.Phase == Phase.Fighting && e.Time > e.F[0].ClinchUntil + 1.5f) { eyeFrames++; if (mine.z > 0 && mine.x > 0.04f && mine.x < 0.96f) eyeSeen++; }
        if (fight.Cam == CamMode.ThirdPerson && e.Phase == Phase.Fighting && mine.z > 0 && mine.x > 0 && mine.x < 1
            && mine.z < Mathf.Min(lens.WorldToViewportPoint(View(0, "Spine").position).z, lens.WorldToViewportPoint(View(1, "Spine").position).z) - 0.5f) refFront++;
        for (int who = 0; who < 2; who++)
        {
            var theirs = lens.WorldToViewportPoint(View(who, "Spine").position);
            if (fight.Cam == CamMode.ThirdPerson && mine.z > 0 && mine.z < theirs.z - 0.3f && Mathf.Abs(mine.x - theirs.x) < 0.06f) { refBlocking++; break; }
        }
    }

    IEnumerator Run(float secs) { for (float t = 0; t < secs; t += 1f / 30f) { yield return null; Track(); } }

    Transform View(int who, string joint) { var go = GameObject.Find(who == 0 ? "Player" : "Foe"); foreach (var tr in go.GetComponentsInChildren<Transform>()) if (tr.name == joint) return tr; return null; }

    void Track()
    {
        for (int who = 0; who < 2; who++)
            foreach (var joint in new[] { "FootL", "FootR" })
            {
                var p = View(who, joint).position; string key = who + joint;
                // planted: low, and neither lifting nor still landing
                if (lastFoot.TryGetValue(key, out var was) && p.y < 0.081f && Mathf.Abs(p.y - was.y) < 0.0005f) { drift += Vector2.Distance(new Vector2(p.x, p.z), new Vector2(was.x, was.z)); planted += 1f / 30f; }
                lastFoot[key] = p;
            }
    }

    void Report(string what) { Debug.Log($"DRIFT {what}: planted feet slid {drift:0.00} m over {planted:0.0} foot-seconds ({(planted > 0 ? drift / planted : 0):0.000} m/s)"); drift = planted = 0; }

    Vector3 Across() { var line = GameObject.Find("Foe").transform.position - GameObject.Find("Player").transform.position; line.y = 0; return Vector3.Cross(Vector3.up, line.normalized); }
    void Side() { var mid = Mid(); cam.fieldOfView = 36; cam.transform.position = mid + Across() * 3.3f + Vector3.up * 1.45f; cam.transform.LookAt(mid + Vector3.up * 0.9f); }
    void Quarter() { var mid = Mid(); var along = Vector3.Cross(Across(), Vector3.up); cam.fieldOfView = 36; cam.transform.position = mid + (Across() + along * 0.75f).normalized * 2.5f + Vector3.up * 2.35f; cam.transform.LookAt(mid + Vector3.up * 1.15f); }
    void Wide() { cam.fieldOfView = 46; cam.transform.position = new Vector3(0, 2.7f, -5.4f); cam.transform.LookAt(new Vector3(0, 0.6f, 0)); }
    void Close(int who, Vector3 across) { var h = View(who, "Hips").position; h.y = 0; cam.fieldOfView = 40; cam.transform.position = h + across * 2.7f + Vector3.up * 1.6f; cam.transform.LookAt(h + Vector3.up * 0.55f); }
    Vector3 Mid() => (GameObject.Find("Player").transform.position + GameObject.Find("Foe").transform.position) * 0.5f;

    /// aim: a test camera placed from the side, with the referee hidden; null: the game's own camera.
    IEnumerator Strip(string name, int frames, float every, Action<float> drive, Action aim)
    {
        int W = aim == null ? 640 : 480, H = aim == null ? 296 : 360; const int Cols = 4;
        var lens = aim == null ? Camera.main : cam;
        var sheet = new Texture2D(W * Cols, H * ((frames + Cols - 1) / Cols), TextureFormat.RGB24, false);
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var shot = new Texture2D(W, H, TextureFormat.RGB24, false);
        float t = 0, next = 0; int n = 0;
        while (n < frames)
        {
            drive?.Invoke(t);
            // Read the actual frame once skinning and rigid glove transforms
            // have both been updated. A manual Render here can mix two poses.
            bool capture = t + 1f / 30f >= next;
            if (capture)
            {
                aim?.Invoke();
                if (aim != null)
                {
                    foreach (var r in Ref().GetComponentsInChildren<Renderer>()) r.enabled = false;
                    lens.enabled = true;
                }
                lens.targetTexture = rt;
            }
            yield return null; Track(); if (aim == null) WatchReferee(); t += 1f / 30f;
            if (aim == null && fight.Cam == CamMode.FirstPerson && e.Phase != Phase.Over && !e.F[0].Down && e.Time > e.F[0].ClinchUntil + 1f)
            { var off = Camera.main.transform.position - View(0, "Head").position; off.y = 0; eyeFar = Mathf.Max(eyeFar, off.magnitude); }
            if (!capture) continue;
            next += every;
            RenderTexture.active = rt; shot.ReadPixels(new Rect(0, 0, W, H), 0, 0); shot.Apply(); RenderTexture.active = null; lens.targetTexture = null;
            if (aim != null)
            {
                lens.enabled = false;
                foreach (var r in Ref().GetComponentsInChildren<Renderer>()) r.enabled = true;
            }
            sheet.SetPixels(n % Cols * W, sheet.height - (n / Cols + 1) * H, W, H, shot.GetPixels()); n++;
        }
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), sheet.EncodeToPNG());
        UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(shot); UnityEngine.Object.Destroy(sheet);
    }
}
