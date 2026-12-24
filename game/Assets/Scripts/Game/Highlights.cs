using System.Collections.Generic;
using UnityEngine;

namespace Pugnora.Game
{
    /// A fight's big moments, shown again in slow motion. Nothing is fought twice: every frame the whole skeleton of everyone in
    /// the ring is written into a loop holding the last few seconds, and when something worth seeing happens the seconds around it
    /// are lifted out. What replays is what was seen, and it can be slowed as far as you like because the poses in between are blended.
    public sealed class Highlights
    {
        public sealed class Moment
        {
            public float At, Score, From, To; public string Title, When, By; public bool Mine, Slow;   // Mine: the player's own work, which the hall cheers again
            public float[] Frames; public int Count; public readonly List<Hit> Hits = new List<Hit>();
        }
        /// A punch landing inside a moment: its sweat and its sound come back with it.
        public struct Hit { public float T, Force; public Vector3 At, Along; public int Drops; public bool Cut, Body; }

        public const int Keep = 3;
        public const float Knockdown = 500f;   // every knockdown outranks every punch, and the latest of them outlasts the earlier ones
        const float Before = 1.7f, After = 2.3f, Every = 1f / 61f;
        static readonly Stack<float[]> spare = new Stack<float[]>();   // a fight's worth of pictures is megabytes: the next fight takes them over
        readonly Transform[][] bones; readonly Transform[] heads = new Transform[2]; readonly int stride, room, cap; readonly float[] ring, now;
        readonly int[] first;   // where each root's own place sits in a picture
        int head, held; float clock, last = -1f;
        readonly List<Moment> waiting = new List<Moment>(); readonly List<Hit> hits = new List<Hit>();
        public readonly List<Moment> Kept = new List<Moment>();   // in the order they happened
        public bool Any => Kept.Count + waiting.Count > 0;
        Moment finish;
        /// The fight ended on a moment that is held here.
        public bool Crowned => finish != null;
        /// Fight seconds still to pass before the last moment has been filmed to its end.
        public float Owed => waiting.Count == 0 ? 0f : Mathf.Max(0f, waiting[waiting.Count - 1].At + After - clock);

        /// roots: the boxers first, then anyone else who should move in the replay. Each is filmed with everything under it.
        public Highlights(params Transform[] roots)
        {
            bones = new Transform[roots.Length][]; first = new int[roots.Length]; int n = 0;
            for (int r = 0; r < roots.Length; r++) { bones[r] = roots[r].GetComponentsInChildren<Transform>(true); first[r] = 1 + 7 * n; n += bones[r].Length; }
            for (int r = 0; r < 2; r++) heads[r] = r < roots.Length ? System.Array.Find(bones[r], t => t.name == "Head") ?? roots[r] : roots[0];
            stride = 1 + 7 * n; cap = Mathf.CeilToInt((Before + After) / Every) + 2; room = cap + Mathf.CeilToInt(0.6f / Every);
            ring = Take(room * stride); now = new float[stride];
        }

        static float[] Take(int length)
        {
            while (spare.Count > 0) { var b = spare.Pop(); if (b.Length == length) return b; }   // another body's: let it go
            return new float[length];
        }
        /// This fight is done with: hand its memory to the next one.
        public void Release()
        {
            playing = -1; spare.Clear();
            foreach (var m in Kept) if (m.Frames != null) spare.Push(m.Frames);
            spare.Push(ring); Kept.Clear(); waiting.Clear(); finish = null;   // the loop on top: it is the first thing the next fight asks for
        }

        void Write(float[] to, int o, float stamp)
        {
            to[o++] = stamp;
            foreach (var set in bones)
                for (int k = 0; k < set.Length; k++, o += 7)
                {
                    var t = set[k]; if (t == null) continue;   // something thrown away mid-fight
                    Vector3 p; Quaternion q;
                    if (k == 0) t.GetPositionAndRotation(out p, out q); else t.GetLocalPositionAndRotation(out p, out q);
                    to[o] = p.x; to[o + 1] = p.y; to[o + 2] = p.z; to[o + 3] = q.x; to[o + 4] = q.y; to[o + 5] = q.z; to[o + 6] = q.w;
                }
        }

        /// Stand everyone as they stood between two pictures, a at u = 0 and b at u = 1.
        void Stand(float[] f, int a, int b, float u)
        {
            a++; b++;
            foreach (var set in bones)
                for (int k = 0; k < set.Length; k++, a += 7, b += 7)
                {
                    var t = set[k]; if (t == null) continue;
                    var p = Vector3.LerpUnclamped(new Vector3(f[a], f[a + 1], f[a + 2]), new Vector3(f[b], f[b + 1], f[b + 2]), u);
                    var q = Quaternion.SlerpUnclamped(new Quaternion(f[a + 3], f[a + 4], f[a + 5], f[a + 6]), new Quaternion(f[b + 3], f[b + 4], f[b + 5], f[b + 6]), u);
                    if (k == 0) t.SetPositionAndRotation(p, q); else t.SetLocalPositionAndRotation(p, q);
                }
        }

        // ------------------------------------------------------------------ while the fight runs
        /// Once a frame, after everyone has been posed. dt is fight time, so a hit-stop or the fight's own slow motion adds nothing.
        public void Record(float dt)
        {
            clock += dt;
            if (clock - last >= Every)
            {
                last = clock; Write(ring, head * stride, clock);
                head = (head + 1) % room; if (held < room) held++;
            }
            for (int i = waiting.Count - 1; i >= 0; i--) if (clock >= waiting[i].At + After) { Lift(waiting[i]); waiting.RemoveAt(i); }
            while (hits.Count > 0 && hits[0].T < clock - Before - After - 1f) hits.RemoveAt(0);
        }

        /// Something worth seeing again has just happened. Things close together are one moment, named for the biggest of them.
        public void Mark(float score, string title, string when, string by, bool mine = false, bool slow = true)
        {
            Moment near = null;
            foreach (var m in waiting) if (clock - m.At < 3.2f) near = m;
            if (near == null && Kept.Count > 0 && clock - Kept[Kept.Count - 1].At < After + 1.6f)
            {   // already lifted, and this is the same passage of the fight: film it again only if this is the better part
                if (score <= Kept[Kept.Count - 1].Score) return;
                Drop(Kept.Count - 1);
            }
            if (near == null) { waiting.Add(new Moment { At = clock, Score = score, Title = title, When = when, By = by, Mine = mine, Slow = slow }); return; }
            if (score > near.Score) { near.Score = score; near.Title = title; near.When = when; near.By = by; near.At = clock; near.Slow = slow; near.Mine = mine; }
        }

        /// The fight ended on the last thing marked: the one highlight nobody would leave out.
        public void Crown(string title)
        {
            var m = waiting.Count > 0 ? waiting[waiting.Count - 1] : Kept.Count > 0 ? Kept[Kept.Count - 1] : null;
            // a count of ten sits between a knockout punch and the end; a punch that put nobody down ended it only if it was the last thing thrown
            if (m == null || clock - m.At > (m.Score >= Knockdown ? 14f : 3f)) return;
            m.Title = title; m.Score += 1000f; finish = m;
        }

        public void Landed(Vector3 at, Vector3 along, int drops, bool cut, bool body, float force) =>
            hits.Add(new Hit { T = clock, At = at, Along = along, Drops = drops, Cut = cut, Body = body, Force = force });

        void Drop(int i) { if (Kept[i].Frames != null) spare.Push(Kept[i].Frames); Kept.RemoveAt(i); }

        void Lift(Moment m)
        {
            if (Kept.Count >= Keep)
            {   // room for it only by letting the least of them go: the earliest, where they are level
                int worst = 0; for (int i = 1; i < Kept.Count; i++) if (Kept[i].Score < Kept[worst].Score) worst = i;
                if (m.Score < Kept[worst].Score) return;
                Drop(worst);
            }
            float from = m.At - Before, to = Mathf.Min(clock, m.At + After); int first = -1, n = 0;
            for (int i = 0; i < held && n < cap; i++)
            {
                float t = ring[(head - held + i + room * 2) % room * stride];
                if (t >= from && t <= to) { if (first < 0) first = i; n++; }
            }
            if (n < 12) return;   // a blink is not a highlight
            m.Frames = Take(cap * stride); m.Count = n;
            for (int i = 0; i < n; i++) System.Array.Copy(ring, (head - held + first + i + room * 2) % room * stride, m.Frames, i * stride, stride);
            m.From = m.Frames[0]; m.To = m.Frames[(n - 1) * stride];
            foreach (var h in hits) if (h.T >= m.From && h.T <= m.To) m.Hits.Add(h);
            Kept.Add(m);
        }

        // ------------------------------------------------------------------ showing them again
        int playing = -1, cursor, beat; float t, hold; bool roared, placed, one, alone; Vector3 lensAt, lookAt; float sign = 1f, lens = 40f;
        public bool Playing => playing >= 0;
        /// How many moments this showing runs to, and which of them is on.
        public int Showing => one ? 1 : Kept.Count;
        public int Place => one ? 0 : playing;
        public Moment Now => playing >= 0 ? Kept[playing] : null;
        /// How fast the picture is running against the fight: the hall and the sweat should run at the same rate.
        public float Speed { get; private set; } = 1f;
        public float Focus { get; private set; } = 3f;
        /// How far through the moment on screen, 0 to 1.
        public float Through => playing < 0 ? 0f : Mathf.InverseLerp(Kept[playing].From, Kept[playing].To, t);

        /// Whatever was still being filmed is kept as it stands.
        public void Settle() { foreach (var m in waiting) Lift(m); waiting.Clear(); }
        /// Start the reel: all of it in the order things happened, or only the one moment asked for.
        public void Play(int only = -1)
        {
            Settle(); if (Kept.Count == 0) return;
            one = only >= 0;
            if (!Playing) Write(now, 0, clock);   // where everyone really is, to be put back afterwards
            playing = Mathf.Clamp(only, 0, Kept.Count - 1); Cue();
        }
        /// Only the moment the fight ended on. False if there is no such thing.
        public bool PlayFinish() { Settle(); int i = finish != null ? Kept.IndexOf(finish) : -1; if (i >= 0) Play(i); return i >= 0; }
        public void Skip() { if (playing < 0) return; if (one || playing + 1 >= Kept.Count) Stop(); else { playing++; Cue(); } }
        public void Stop() { if (playing < 0) return; playing = -1; Speed = 1f; Stand(now, 0, 0, 0f); }
        void Cue() { t = Kept[playing].From; cursor = beat = 0; hold = 0; roared = placed = false; Speed = 1f; sign = Side(Kept[playing], out alone); Sfx.Play("whoosh", 0.5f, 0.6f); }

        Vector3 Where(float[] f, int frame, int root) { int o = frame * stride + first[root]; return new Vector3(f[o], 0f, f[o + 2]); }

        /// Which side of the pair the lens takes for a moment: the one with room to stand back and nobody standing in the way,
        /// judged as the moment opens, as it happens and as it closes. alone: the only side with room is the one the referee
        /// worked from, so this once the ring is shown without them.
        float Side(Moment m, out bool alone)
        {
            float best = float.MinValue, pick = 1f; alone = false; int other = Mathf.Min(1, bones.Length - 1);
            for (int s = 1; s >= -1; s -= 2)
            {
                float score = 0f; bool blocked = false;
                for (int i = 0; i < 3; i++)
                {
                    int frame = i == 0 ? 0 : i == 2 ? m.Count - 1 : Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(m.From, m.To, m.At) * (m.Count - 1)), 0, m.Count - 1);
                    Vector3 a = Where(m.Frames, frame, 0), b = Where(m.Frames, frame, other), mid = (a + b) * 0.5f, line = b - a;
                    if (line.sqrMagnitude < 0.01f) line = Vector3.forward;
                    var to = Vector3.Cross(Vector3.up, line.normalized) * s; float far = Vector3.Distance(FightPresenter.InsideRopes(mid + to * 2.7f), mid);
                    score += far;   // against the ropes there is no standing back
                    for (int r = 2; r < bones.Length; r++)
                    {
                        var p = Where(m.Frames, frame, r) - mid; float along = Vector3.Dot(p, to);
                        blocked |= along > 0.25f && along < far + 0.4f && (p - to * along).magnitude < 1.3f;
                    }
                }
                if (blocked) score -= 2.2f;   // a clear side wins unless it leaves the lens under two metres
                if (score > best) { best = score; pick = s; alone = blocked; }
            }
            return pick;
        }

        /// Move the reel on by dt of real time: pose everyone, bring back the punches' sweat and sound, aim the camera.
        /// False once it has run out, with everyone back where they really are.
        public bool Step(float dt, Camera cam, Spray spray)
        {
            if (playing < 0) return false;
            var m = Kept[playing]; float d = t - m.At;
            // real speed up to the moment, a long look at it, then away again
            float want = !m.Slow ? 1f : d > -0.3f && d < 0.45f ? 0.2f : d > -0.55f && d < 0.9f ? 0.5f : 1f;
            Speed = Mathf.MoveTowards(Speed, want, dt * 5f);
            t += dt * Speed;
            if (t >= m.To)
            {
                t = m.To; hold += dt;
                if (hold > 0.5f) { Skip(); if (playing < 0) return false; if (spray != null) spray.Clear(); m = Kept[playing]; }
            }
            var f = m.Frames;
            while (cursor < m.Count - 2 && f[(cursor + 1) * stride] <= t) cursor++;
            int a = cursor * stride, b = Mathf.Min(cursor + 1, m.Count - 1) * stride; float span = f[b] - f[a];
            Stand(f, a, b, span > 1e-5f ? Mathf.Clamp01((t - f[a]) / span) : 0f);
            if (alone) for (int r = 2; r < bones.Length; r++) if (bones[r][0] != null) bones[r][0].position += Vector3.down * 40f;
            while (beat < m.Hits.Count && m.Hits[beat].T <= t)
            {
                var h = m.Hits[beat++];
                if (h.Drops > 0 && spray != null) spray.Burst(h.At, h.Along, h.Drops, h.Cut);
                Sfx.Play(h.Body ? "body" : h.Force > 10f ? "heavy" : "head", Mathf.Clamp01(0.5f + h.Force / 22f), Speed < 0.9f ? 0.72f : 1f);   // slowed, a punch sounds deeper
            }
            if (!roared && t >= m.At) { roared = true; Crowd.React(m.Mine ? 1f : 0.5f); if (m.Mine) Sfx.Shout("cheer", 0.6f); }
            if (cam != null) Aim(cam, dt);
            return true;
        }

        /// A ringside lens: side-on to the pair from inside the ropes, drifting round them and closing in while time is slow.
        void Aim(Camera cam, float dt)
        {
            Vector3 a = bones[0][0].position, b = bones[bones.Length > 1 ? 1 : 0][0].position, mid = (a + b) * 0.5f, line = b - a; line.y = 0;
            if (line.sqrMagnitude < 0.01f) line = Vector3.forward;
            line.Normalize(); var side = Vector3.Cross(Vector3.up, line);
            float swing = Mathf.Lerp(-0.4f, 0.36f, Through), apart = Vector3.Distance(heads[0].position, heads[1].position);
            float reach = (Speed < 0.9f ? 2.5f : 2.95f) + Mathf.Max(0f, apart - 1f) * 0.9f;
            var want = FightPresenter.InsideRopes(mid + (side * sign * Mathf.Cos(swing) + line * Mathf.Sin(swing)) * reach) + Vector3.up * 1.25f;
            var look = (heads[0].position + heads[1].position) * 0.5f - Vector3.up * 0.3f;   // someone going down takes the picture down with them
            // and the lens opens up, so the one still standing keeps their head. The black bars leave 0.85 of the top half of the frame and 0.65 of the
            // bottom. Each head is measured at its own depth: the one standing is often the nearer, walking to a corner, and needs the steeper line.
            var into = look - want; into.y = 0; float far = Mathf.Max(1f, into.magnitude); into /= far;
            float over = float.MinValue, under = float.MaxValue;
            foreach (var h in heads)
            {
                float deep = Mathf.Max(0.8f, Vector3.Dot(h.position - want, into));
                over = Mathf.Max(over, (h.position.y + 0.3f - want.y) / deep); under = Mathf.Min(under, (Mathf.Max(-0.1f, h.position.y - 0.4f) - want.y) / deep);
            }
            float half = Mathf.Clamp((over - under) / 1.5f, 0.364f, 0.577f);   // 40 to 60 degrees
            look.y = Mathf.Max(look.y, want.y + far * (over - 0.85f * half));
            float k = 1f - Mathf.Exp(-4f * dt), wide = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
            lensAt = placed ? Vector3.Lerp(lensAt, want, k) : want; lookAt = placed ? Vector3.Lerp(lookAt, look, k) : look; lens = placed ? Mathf.Lerp(lens, wide, k) : wide; placed = true;
            cam.transform.SetPositionAndRotation(lensAt, Quaternion.LookRotation(lookAt - lensAt, Vector3.up));
            cam.fieldOfView = lens; Focus = Vector3.Distance(lensAt, lookAt);
        }
    }
}
