using System;

namespace BoxBoxBox
{
    public static class SnapshotChecks
    {
        public static int Run()
        {
            int checks = 0;
            void Check(bool ok, string label)
            {
                if (!ok) throw new InvalidOperationException("Snapshot: " + label);
                ++checks;
            }
            void Reject(Action attempt, string label)
            {
                try { attempt(); }
                catch (ArgumentException) { ++checks; return; }
                throw new InvalidOperationException("Snapshot accepted " + label);
            }

            const ulong host = 76561198000000001UL, guest = host + 1, epoch = 0xfedcba9876543210UL;
            var a = new PitObjectState { Id = 11, Owner = guest, Revision = 3, X = -7.5f, Y = 2.25f,
                Z = .125f, Qx = .5f, Qy = -.5f, Qz = .5f, Qw = .5f, Flags = 0x82 };
            var b = new PitObjectState { Id = 65535, Revision = uint.MaxValue, Qw = 1 };
            var live = new PitReplica(host, epoch);
            var first = PitSnapshot.Encode(epoch, 0, new[] { a, b });
            Check(first.Length == 103 && first[3] == 1 && first[4] == 0x10 && first[16] == 2, "wire layout");
            Check(!live.Apply(guest, first) && live.Count == 0, "wrong transport sender");
            Check(!new PitReplica(host, epoch - 1).Apply(host, first), "old room");
            Check(live.Apply(host, first) && live.Count == 2 && live.Tick == 0, "initial tick zero");
            Check(live.TryGet(a.Id, out var item) && item.Equals(a) && live[1].Equals(b), "full round trip");
            Check(!live.Apply(host, first), "duplicate tick");

            a.Owner = 0;
            a.Revision++;
            var update = PitSnapshot.Encode(epoch, 4, new[] { a, b });
            bool RejectAt(int offset, params byte[] replacement)
            {
                var copy = (byte[])update.Clone();
                Array.Copy(replacement, 0, copy, offset, replacement.Length);
                return !live.Apply(host, copy);
            }
            const int second = 17 + 43;
            Check(RejectAt(0, 0) && RejectAt(3, 2), "wrong magic or version");
            Check(RejectAt(16, 3) && RejectAt(16, 1), "count mismatch and trailing data");
            Check(RejectAt(second, 0, 0) && RejectAt(second, 11, 0), "zero and duplicate id");
            Check(RejectAt(second+14, 0, 0, 192, 127), "NaN position");
            Check(RejectAt(second+22, 0, 0, 128, 127), "infinite position");
            Check(RejectAt(second+38, 0, 0, 0, 0) && RejectAt(second+26, 0, 0, 192, 127), "bad rotation");
            Check(!live.Apply(host, null) && !live.Apply(host, new byte[PitSnapshot.MaxBytes+1]), "null or oversized");
            for (int size = 0; size < update.Length; ++size)
            {
                var prefix = new byte[size];
                Array.Copy(update, prefix, size);
                if (live.Apply(host, prefix)) throw new InvalidOperationException("Accepted prefix of length " + size);
            }
            Check(live.Tick == 0 && live.Count == 2 && live[0].Owner == guest && live[1].Equals(b),
                "truncation or malformed later object cannot partially replace earlier objects");
            Check(live.Apply(host, update) && live.Tick == 4 && live[0].Owner == 0 && live[0].Revision == 4,
                "resync after missed ticks");
            Check(!live.Apply(host, first) && live.Tick == 4, "out-of-order frame");
            Check(live.Apply(host, PitSnapshot.Encode(epoch, 5, new[] { b })) && live.Count == 1 &&
                !live.TryGet(a.Id, out _) && live[0].Equals(b), "full replacement removes absent object");
            Check(live.Apply(host, PitSnapshot.Encode(epoch, 6, Array.Empty<PitObjectState>())) && live.Count == 0 &&
                !live.TryGet(b.Id, out _), "empty world");
            Reject(() => { _ = live[0]; }, "access to old data after removal");
            var max = new PitObjectState[PitSnapshot.MaxObjects];
            for (int i = 0; i < max.Length; ++i) max[i] = new PitObjectState { Id = (ushort)(i+1), Qw = 1 };
            var full = PitSnapshot.Encode(epoch, 7, max);
            Check(full.Length == PitSnapshot.MaxBytes && live.Apply(host, full) && live.Count == max.Length, "capacity");
            Reject(() => new PitReplica(0, epoch), "zero host");
            Reject(() => new PitReplica(host, 0), "zero replica epoch");
            Reject(() => PitSnapshot.Encode(0, 8, max), "zero encoded epoch");
            Reject(() => PitSnapshot.Encode(epoch, 8, new[] { a, a }), "duplicate encoded id");
            Reject(() => PitSnapshot.Encode(epoch, 8, new PitObjectState[max.Length+1]), "excess objects");
            a.X = float.NegativeInfinity;
            Reject(() => PitSnapshot.Encode(epoch, 8, new[] { a }), "infinite source");
            return checks;
        }
    }
}
