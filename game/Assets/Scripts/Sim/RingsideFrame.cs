using System;
using System.IO;
using Pugnora.Controls;

namespace Pugnora.Sim
{
    public sealed partial class FightEngine
    {
        // Host owns all physics, scoring, random outcomes and clocks. Guest sees
        // a 180 degree rotation, with the local boxer always in the blue corner.
        static int Other(int i) => i == -1 ? -1 : 1 - i;
        static int Range(int n, int lo, int hi)
        {
            if (n < lo || n > hi) throw new InvalidDataException();
            return n;
        }
        static float Number(BinaryReader r, float bound = 10000)
        {
            var v = r.ReadSingle();
            if (!(v >= -bound && v <= bound)) throw new InvalidDataException();
            return v;
        }

        public void WriteFrame(BinaryWriter w)
        {
            w.Write((byte)Phase); w.Write((byte)Round); w.Write(Time); w.Write(RoundTime); w.Write(BreakLeft);
            w.Write((sbyte)Other(holder));
            for (int i = 1; i >= 0; i--)
            {
                var f = F[i];
                w.Write(-f.X); w.Write(-f.Z); w.Write(f.Advance); w.Write(f.Strafe);
                w.Write(f.Health); w.Write(f.Stamina); w.Write(f.Wind); w.Write(f.Daze);
                w.Write(f.GuardInput); w.Write(f.GuardSince); w.Write(f.GuardDroppedAt);
                w.Write(f.SlipUntil); w.Write(f.SlipSide); w.Write(f.DuckUntil); w.Write(f.DodgeReadyAt);
                w.Write(f.RecoverUntil); w.Write(f.CounterUntil); w.Write(f.ClinchUntil); w.Write(f.ClinchReadyAt);
                w.Write(f.LastHitAt); w.Write(f.StepReadyAt); w.Write(f.Dash); w.Write(f.DashRate);
                w.Write(f.KnockdownsFight); w.Write(f.KnockdownsRound); w.Write(f.Thrown); w.Write(f.Landed);
                w.Write(f.RoundThrown); w.Write(f.RoundLanded); w.Write(f.RoundDamage);
                w.Write(f.EyeL); w.Write(f.EyeR); w.Write(f.RibL); w.Write(f.RibR);
                w.Write((byte)f.Cuts); foreach (bool side in f.CutLeft) w.Write(side);
                w.Write(f.Down); w.Write(f.DownCount); w.Write(f.GetUpAt); w.Write(f.Rising); w.Write(f.UpAt);
                w.Write(f.MashedCounts); w.Write(f.CornerUsed); w.Write((sbyte)(f.CornerChoice.HasValue ? (int)f.CornerChoice.Value : -1));
                // relative to the fighter's own facing, like Strafe and SlipSide, so the turned ring leaves them alone
                w.Write(f.DashSide); w.Write(f.TauntLive); w.Write(f.TauntUntil); w.Write(f.TauntReadyAt); w.Write(f.SwaggerUntil); w.Write(f.RattledUntil);
                w.Write((byte)f.TauntKind); w.Write((byte)Math.Min(255, f.Taunts)); w.Write((byte)f.RoundTaunts);
            }
            w.Write((byte)Flights.Count);
            foreach (var fl in Flights)
            {
                w.Write(fl.Id); w.Write((byte)Other(fl.Who)); w.Write((byte)fl.Intent); w.Write(fl.Body);
                w.Write(fl.Power); w.Write(fl.Total); w.Write(fl.Remaining);
            }
            w.Write((byte)Events.Count);
            foreach (var e in Events)
            {
                w.Write((byte)e.Type); w.Write((sbyte)Other(e.Who)); w.Write((byte)e.Intent); w.Write(e.Value); w.Write(e.Flag); w.Write(e.Body);
            }
            w.Write((byte)RoundCards.Count);
            foreach (var c in RoundCards) for (int j = 0; j < 6; j++) w.Write((byte)c[j ^ 1]);
            if (Result == null) return;
            w.Write((sbyte)Other(Result.Winner)); w.Write((byte)Result.Method); w.Write(Result.OnCuts); w.Write(Result.Towel);
            w.Write((byte)Result.Cards.Count);
            foreach (var c in Result.Cards) { w.Write(c[1]); w.Write(c[0]); }
        }

        public void ReadFrame(BinaryReader r)
        {
            Phase = (Phase)Range(r.ReadByte(), 0, 3); Round = Range(r.ReadByte(), 1, Config.Rounds);
            Time = Number(r); RoundTime = Number(r); BreakLeft = Number(r);
            holder = Range(r.ReadSByte(), -1, 1);
            foreach (var f in F)
            {
                f.X = Number(r, 3); f.Z = Number(r, 3); f.Advance = Number(r, 2); f.Strafe = Number(r, 2);
                f.Health = Number(r); f.Stamina = Number(r); f.Wind = Number(r); f.Daze = Number(r);
                f.GuardInput = r.ReadBoolean(); f.GuardSince = Number(r); f.GuardDroppedAt = Number(r);
                f.SlipUntil = Number(r); f.SlipSide = Range(r.ReadInt32(), -1, 1); f.DuckUntil = Number(r); f.DodgeReadyAt = Number(r);
                f.RecoverUntil = Number(r); f.CounterUntil = Number(r); f.ClinchUntil = Number(r); f.ClinchReadyAt = Number(r);
                f.LastHitAt = Number(r); f.StepReadyAt = Number(r); f.Dash = Number(r); f.DashRate = Number(r);
                f.KnockdownsFight = r.ReadInt32(); f.KnockdownsRound = r.ReadInt32(); f.Thrown = r.ReadInt32(); f.Landed = r.ReadInt32();
                f.RoundThrown = r.ReadInt32(); f.RoundLanded = r.ReadInt32(); f.RoundDamage = Number(r);
                f.EyeL = Number(r); f.EyeR = Number(r); f.RibL = Number(r); f.RibR = Number(r);
                f.CutLeft.Clear();
                for (int n = Range(r.ReadByte(), 0, 64); n > 0; n--) f.CutLeft.Add(r.ReadBoolean());
                f.Down = r.ReadBoolean(); f.DownCount = Number(r); f.GetUpAt = Number(r); f.Rising = r.ReadBoolean(); f.UpAt = Number(r);
                f.MashedCounts = Number(r); f.CornerUsed = r.ReadBoolean();
                int c = Range(r.ReadSByte(), -1, 2); f.CornerChoice = c < 0 ? (Corner?)null : (Corner)c;
                f.DashSide = Number(r, 2); f.TauntLive = r.ReadBoolean(); f.TauntUntil = Number(r); f.TauntReadyAt = Number(r); f.SwaggerUntil = Number(r); f.RattledUntil = Number(r);
                f.TauntKind = Range(r.ReadByte(), 0, 2); f.Taunts = r.ReadByte(); f.RoundTaunts = Range(r.ReadByte(), 0, 2);
            }
            Flights.Clear();
            for (int n = Range(r.ReadByte(), 0, 8); n > 0; n--)
            {
                var fl = new Flight { Id = r.ReadInt32(), Who = Range(r.ReadByte(), 0, 1), Intent = (Intent)Range(r.ReadByte(), 1, 5),
                    Body = r.ReadBoolean(), Power = Number(r, 1), Total = Number(r, 2), Remaining = Number(r, 2) };
                if (fl.Total <= 0 || fl.Remaining < 0 || fl.Remaining > fl.Total) throw new InvalidDataException();
                Flights.Add(fl);
            }
            for (int n = Range(r.ReadByte(), 0, 32); n > 0; n--)
            {
                var type = (FightEventType)Range(r.ReadByte(), 0, (int)FightEventType.Step);
                Events.Add(new FightEvent { Type = type, Who = Range(r.ReadSByte(), type == FightEventType.FightEnd ? -1 : 0, 1),
                    Intent = (Intent)Range(r.ReadByte(), 0, (int)Intent.StepRight), Value = Number(r, 200), Flag = r.ReadBoolean(), Body = r.ReadBoolean() });
            }
            int rounds = Range(r.ReadByte(), 0, Config.Rounds);
            for (int i = 0; i < rounds; i++)
            {
                if (RoundCards.Count <= i) RoundCards.Add(new int[6]);
                for (int j = 0; j < 6; j++) RoundCards[i][j] = Range(r.ReadByte(), 0, 10);
            }
            if (Phase != Phase.Over) return;
            Result = new FightResult { Winner = Range(r.ReadSByte(), -1, 1), Method = (Method)Range(r.ReadByte(), 1, (int)Method.Draw),
                OnCuts = r.ReadBoolean(), Towel = r.ReadBoolean(), Round = Round, RoundTime = RoundTime };
            for (int n = Range(r.ReadByte(), 0, 3); n > 0; n--)
                Result.Cards.Add(new[] { Range(r.ReadInt32(), 0, 150), Range(r.ReadInt32(), 0, 150) });
        }
    }
}
