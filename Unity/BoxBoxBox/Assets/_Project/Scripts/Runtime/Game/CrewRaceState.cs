using System;
using System.IO;

namespace BoxBoxBox
{
    internal enum CrewStage : byte { Grid, Driving, Parking, Service, Finish }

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
        internal bool CanCall => Stage==CrewStage.Driving && !Serviced && !Paused;

        static bool Percent(int value) => value >= 0 && value <= 100;
        static bool Distance(float value) => value >= 0 && value <= MaxLaps * LapLength;
        static bool Seconds(float value) => value >= 0 && value <= 86400;

        bool Valid()
        {
            if (Epoch == 0 || Sequence == 0 || (byte)Stage > (byte)CrewStage.Finish) return false;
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
                (Box ? 8 : 0) | (Serviced ? 16 : 0) | (Paused ? 32 : 0)));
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
            if ((flags & 0xc0) != 0) return false;
            var value = new CrewRaceState
            {
                Epoch = expectedEpoch, Sequence = sequence, Stage = stage,
                Front = (flags & 1) != 0, Rear = (flags & 2) != 0, Wet = (flags & 4) != 0,
                Box = (flags & 8) != 0, Serviced = (flags & 16) != 0, Paused = (flags & 32) != 0,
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
