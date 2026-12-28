using System;
using System.IO;

namespace BoxBoxBox
{
    // Host world-space transform. Owner 0 means no player is holding this item.
    internal struct PitObjectState
    {
        public ushort Id;
        public ulong Owner;
        public uint Revision;
        public float X, Y, Z, Qx, Qy, Qz, Qw;
        public byte Flags;
    }

    // Little-endian full frames: "BBS", version, epoch, tick, count, records.
    // No dependency on a previous frame, Unity instance IDs, or native struct packing.
    internal static class PitSnapshot
    {
        const uint Magic = 0x01534242;
        const int Header = 17, Record = 43;
        public const int MaxObjects = 64;
        public const int MaxBytes = Header + MaxObjects * Record;

        static bool Valid(PitObjectState[] states, int index)
        {
            var s = states[index];
            float norm = s.Qx*s.Qx + s.Qy*s.Qy + s.Qz*s.Qz + s.Qw*s.Qw;
            if (s.Id == 0 || !(norm >= .999f && norm <= 1.001f)) return false;
            // Bounds exclude NaNs, infinities and positions that could overflow local physics.
            if (!(Math.Abs(s.X) <= 1e6f && Math.Abs(s.Y) <= 1e6f && Math.Abs(s.Z) <= 1e6f)) return false;
            for (int i = 0; i < index; ++i)
                if (states[i].Id == s.Id) return false;
            return true;
        }

        public static byte[] Encode(ulong epoch, uint tick, PitObjectState[] objects)
        {
            if (epoch == 0) throw new ArgumentOutOfRangeException(nameof(epoch));
            if (objects == null || objects.Length > MaxObjects) throw new ArgumentException(nameof(objects));
            var bytes = new byte[Header + Record * objects.Length];
            using var writer = new BinaryWriter(new MemoryStream(bytes, true));
            writer.Write(Magic);
            writer.Write(epoch);
            writer.Write(tick);
            writer.Write((byte)objects.Length);
            for (int i = 0; i < objects.Length; ++i)
            {
                if (!Valid(objects, i)) throw new ArgumentException("Invalid snapshot object at index " + i);
                var s = objects[i];
                writer.Write(s.Id);
                writer.Write(s.Owner);
                writer.Write(s.Revision);
                writer.Write(s.X); writer.Write(s.Y); writer.Write(s.Z);
                writer.Write(s.Qx); writer.Write(s.Qy); writer.Write(s.Qz); writer.Write(s.Qw);
                writer.Write(s.Flags);
            }
            return bytes;
        }

        internal static bool Read(byte[] bytes, ulong epoch, uint? previous, PitObjectState[] scratch,
            out uint tick, out int count)
        {
            tick = 0;
            count = 0;
            if (bytes == null || bytes.Length < Header || bytes.Length > MaxBytes) return false;
            using var reader = new BinaryReader(new MemoryStream(bytes, false));
            if (reader.ReadUInt32() != Magic || reader.ReadUInt64() != epoch || epoch == 0) return false;
            tick = reader.ReadUInt32();
            if (previous.HasValue && tick <= previous.Value) return false;
            count = reader.ReadByte();
            if (count > MaxObjects || count > scratch.Length || bytes.Length != Header + count * Record) return false;
            for (int i = 0; i < count; ++i)
            {
                scratch[i] = new PitObjectState
                {
                    Id = reader.ReadUInt16(), Owner = reader.ReadUInt64(), Revision = reader.ReadUInt32(),
                    X = reader.ReadSingle(), Y = reader.ReadSingle(), Z = reader.ReadSingle(),
                    Qx = reader.ReadSingle(), Qy = reader.ReadSingle(), Qz = reader.ReadSingle(),
                    Qw = reader.ReadSingle(), Flags = reader.ReadByte()
                };
                if (!Valid(scratch, i)) return false;
            }
            return true;
        }
    }

    // Owned by the game thread. Create a fresh replica on every host/session change.
    // The sender comes from the transport, never from the packet body.
    internal sealed class PitReplica
    {
        readonly ulong host, epoch;
        PitObjectState[] current = new PitObjectState[PitSnapshot.MaxObjects];
        PitObjectState[] scratch = new PitObjectState[PitSnapshot.MaxObjects];
        uint? last;
        uint command;
        public bool Synced => last.HasValue;
        internal byte[] Input(byte[] controls) => Synced
            ? PitCommand.Encode(epoch,++command,PitFocus.From(this),controls)
            : controls;
        public uint Tick => last ?? 0;
        public int Count { get; private set; }
        public PitObjectState this[int index] => (uint)index < (uint)Count
            ? current[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public PitReplica(ulong host, ulong epoch)
        {
            if (host == 0) throw new ArgumentOutOfRangeException(nameof(host));
            if (epoch == 0) throw new ArgumentOutOfRangeException(nameof(epoch));
            this.host = host;
            this.epoch = epoch;
        }

        public bool Apply(ulong sender, byte[] packet)
        {
            if (sender != host || !PitSnapshot.Read(packet, epoch, last, scratch, out uint tick, out int count))
                return false;
            (scratch, current) = (current, scratch);
            Count = count;
            last = tick;
            return true;
        }

        public bool TryGet(ushort id, out PitObjectState state)
        {
            for (int i = 0; i < Count; ++i)
            {
                if (current[i].Id != id) continue;
                state = current[i];
                return true;
            }
            state = default;
            return false;
        }
    }
}
