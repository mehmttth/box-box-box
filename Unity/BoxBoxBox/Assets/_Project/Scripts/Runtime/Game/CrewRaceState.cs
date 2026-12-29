using System;
using System.IO;

namespace BoxBoxBox
{
    internal enum CrewStage : byte { Grid, Driving, Parking, Service, Finish }
    internal enum PitReply : byte { Pending, BoxThisLap, StayOut }

    // A read-only forecast from the same host snapshot on every screen.
    // No projected value goes into ServicePlan. On the pit lane wear and
    // fuel stop changing, so the checklist uses the exact reported integers.
    internal readonly struct CrewServiceBrief
    {
        internal readonly int Tires, FuelToAdd, Lap;
        internal readonly bool Front, Rear, InLane;
        internal readonly float Seconds;
        internal bool HasEta => Seconds>=0;
        internal bool Replace(int corner) => (Tires & (1<<corner))!=0;
        internal string TireText => Tires==0?"Yok":Tires==15?"Dört lastik":
            ((Replace(0)?"Sol ön  ":"")+(Replace(1)?"Sağ ön  ":"")+
             (Replace(2)?"Sol arka  ":"")+(Replace(3)?"Sağ arka":"")).TrimEnd();
        internal string WingText => Front?(Rear?"Ön + arka":"Ön"):Rear?"Arka":"Yok";
        internal string FuelText => FuelToAdd>0?$"+%{FuelToAdd}":"Yok";

        internal static bool Available(CrewRaceState s,int role) =>
            role>=1 && role<=3 && !s.Paused && !s.Serviced &&
            (s.Stage==CrewStage.Parking || (s.CanCall && (role==1 || s.Box)));

        internal CrewServiceBrief(CrewRaceState s)
        {
            InLane=s.Stage==CrewStage.Parking;
            Lap=InLane?s.Lap:DriverFrame.NextEntry(s);
            Front=s.Front;
            Rear=s.Rear;
            float remaining=InLane?RaceLoop.Box-CircuitMap.Wrap(s.Progress):RaceLoop.ToEntry(s.Progress);
            Seconds=InLane && Math.Abs(remaining)<=RaceLoop.StopTolerance ? 0 :
                remaining*s.Speed>0 ? remaining*3.6f/s.Speed : -1;

            // Integrate the remaining bends at the current speed. The sender
            // floors percentages. Use the midpoint for estimates, never at park.
            float fuel=s.Fuel, left=0, right=0;
            if(!InLane)
            {
                fuel=Math.Min(100,fuel+.5f);
                left=right=.5f;
                for(float d=0;d<remaining;d+=CircuitMap.Step)
                {
                    float step=Math.Min(CircuitMap.Step,remaining-d);
                    float bend=CircuitMap.Bend(s.Progress+d+.5f*step);
                    float load=Math.Abs(bend)*s.Speed/(3.6f*72);
                    fuel-=step*RaceLoop.FuelRate(true,load);
                    left+=step*RaceLoop.TeamWearScale*RaceLoop.WearRate(load,bend);
                    right+=step*RaceLoop.TeamWearScale*RaceLoop.WearRate(load,-bend);
                }
            }
            int level=Math.Max(0,(int)fuel);
            FuelToAdd=PitServiceRules.NeedsFuel(level)?100-level:0;
            Tires=(PitServiceRules.NeedsTire((int)(s.LF+left))?1:0) |
                  (PitServiceRules.NeedsTire((int)(s.RF+right))?2:0) |
                  (PitServiceRules.NeedsTire((int)(s.LR+left))?4:0) |
                  (PitServiceRules.NeedsTire((int)(s.RR+right))?8:0);
        }
    }

    // Complete host telemetry. The transport must verify the sender is the host.
    internal struct CrewRaceState
    {
        const uint Magic = 0x01524242; // BBR, version 1, little endian
        internal const int Bytes = 55;
        const float LapLength = CircuitConditions.LapLength;
        const int MaxLaps = 4096;

        internal ulong Epoch;
        internal uint Sequence;
        internal CrewStage Stage;
        internal int Lap, Position, Fuel, Heat, Speed, LF, RF, LR, RR, Jobs, Done;
        internal float Progress, Elapsed, PitTime, BotA, BotB, BotC;
        internal bool Front, Rear, Wet, Box, Serviced, Paused;
        internal PitReply Reply;
        internal bool CanCall => Stage==CrewStage.Driving && !Serviced && !Paused;

        static bool Percent(int value) => value >= 0 && value <= 100;
        static bool Distance(float value) => value >= 0 && value <= MaxLaps * LapLength;
        static bool Seconds(float value) => value >= 0 && value <= 86400;

        bool Valid()
        {
            if (Epoch == 0 || Sequence == 0 || (byte)Stage > (byte)CrewStage.Finish) return false;
            if ((byte)Reply>2 || (Reply!=PitReply.Pending && (!CanCall || !Box))) return false;
            if (!Distance(Progress) || !Distance(BotA) || !Distance(BotB) || !Distance(BotC)
                || !Seconds(Elapsed) || !Seconds(PitTime)) return false;

            // A missed stop can add laps. PilotRace.Lap counts the completed lap at the flag.
            if (Lap < 1 || Lap > MaxLaps) return false;
            if (Stage == CrewStage.Finish ? Progress != Lap * LapLength :
                Progress < (Lap - 1) * LapLength || Progress >= Lap * LapLength) return false;
            return Position >= 1 && Position <= 4 && Heat >= 0 && Heat <= 250
                && Speed >= -30 && Speed <= 400 && (Speed >= 0 || Stage == CrewStage.Parking)
                && Percent(Fuel) && Percent(LF) && Percent(RF) && Percent(LR) && Percent(RR)
                && Jobs >= 0 && Jobs <= 7 && Done >= 0 && Done <= Jobs;
        }

        internal byte[] Encode()
        {
            if (!Valid()) throw new ArgumentException("Invalid crew race telemetry");
            var bytes = new byte[Bytes];
            using var writer = new BinaryWriter(new MemoryStream(bytes, true));
            writer.Write(Magic);
            writer.Write(Epoch);
            writer.Write(Sequence);
            writer.Write((byte)Stage);
            writer.Write((byte)((Front ? 1 : 0) | (Rear ? 2 : 0) | (Wet ? 4 : 0) |
                (Box ? 8 : 0) | (Serviced ? 16 : 0) | (Paused ? 32 : 0) | ((int)Reply << 6)));
            writer.Write((ushort)Lap);
            writer.Write((byte)Position);
            writer.Write((byte)Fuel);
            writer.Write((byte)Heat);
            writer.Write((short)Speed);
            writer.Write((byte)LF); writer.Write((byte)RF);
            writer.Write((byte)LR); writer.Write((byte)RR);
            writer.Write((byte)Jobs); writer.Write((byte)Done);
            writer.Write(Progress); writer.Write(Elapsed); writer.Write(PitTime);
            writer.Write(BotA); writer.Write(BotB); writer.Write(BotC);
            return bytes;
        }

        internal static bool TryDecode(byte[] data, ulong expectedEpoch, uint previous, out CrewRaceState state)
        {
            state = default;
            if (data == null || data.Length != Bytes || expectedEpoch == 0) return false;
            using var reader = new BinaryReader(new MemoryStream(data, false));
            if (reader.ReadUInt32() != Magic || reader.ReadUInt64() != expectedEpoch) return false;
            uint sequence = reader.ReadUInt32();
            if (sequence <= previous) return false;
            var stage = (CrewStage)reader.ReadByte();
            byte flags = reader.ReadByte();
            var value = new CrewRaceState
            {
                Epoch = expectedEpoch, Sequence = sequence, Stage = stage,
                Front = (flags & 1) != 0, Rear = (flags & 2) != 0, Wet = (flags & 4) != 0,
                Box = (flags & 8) != 0, Serviced = (flags & 16) != 0, Paused = (flags & 32) != 0,
                Reply = (PitReply)(flags >> 6),
                Lap = reader.ReadUInt16(), Position = reader.ReadByte(), Fuel = reader.ReadByte(),
                Heat = reader.ReadByte(), Speed = reader.ReadInt16(),
                LF = reader.ReadByte(), RF = reader.ReadByte(), LR = reader.ReadByte(), RR = reader.ReadByte(),
                Jobs = reader.ReadByte(), Done = reader.ReadByte(),
                Progress = reader.ReadSingle(), Elapsed = reader.ReadSingle(), PitTime = reader.ReadSingle(),
                BotA = reader.ReadSingle(), BotB = reader.ReadSingle(), BotC = reader.ReadSingle()
            };
            if (!value.Valid()) return false;
            state = value;
            return true;
        }
    }
}
