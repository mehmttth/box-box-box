using System;
using System.Collections.Generic;

namespace BoxBoxBox
{
    internal enum PitRole : byte { Mechanic, Pilot, Engineer }

    // This table belongs to the host. Never take the sender ID or a role from
    // the payload. Disconnect invalidates the run, even for a returning Steam ID.
    internal sealed class PitAuthority
    {
        internal sealed class Seat
        {
            internal readonly int Slot;
            internal readonly PitRole Role;
            internal bool Ready;
            internal uint LastSequence;
            internal float LastSeen;
            internal Seat(int slot,PitRole role) { Slot=slot; Role=role; }
        }

        readonly Dictionary<ulong,Seat> members=new();
        readonly ulong host;
        readonly int capacity;
        ulong epoch;
        internal bool Playing => epoch!=0;
        internal Seat Find(ulong id) => members.TryGetValue(id,out var seat) ? seat : null;

        internal PitAuthority(ulong owner,int seats,PitRole role=PitRole.Mechanic)
        {
            if(owner==0 || seats<2 || seats>6) throw new ArgumentException();
            host=owner;
            capacity=seats;
            if(!Assign(owner,owner,0,role)) throw new ArgumentException();
            members[owner].Ready=true;
        }

        internal bool Assign(ulong actor,ulong id,int slot,PitRole role)
        {
            if(Playing || actor!=host || id==0 || slot<0 || slot>=capacity || members.ContainsKey(id)
                || (byte)role>(byte)PitRole.Engineer) return false;
            foreach(var s in members.Values)
                if(s.Slot==slot || (role!=PitRole.Mechanic && s.Role==role)) return false;
            members.Add(id,new Seat(slot,role));
            return true;
        }

        internal bool SetReady(ulong sender,bool ready)
        {
            if(Playing || !members.TryGetValue(sender,out var seat)) return false;
            seat.Ready=ready;
            return true;
        }

        internal bool Start(ulong actor,ulong run)
        {
            if(Playing || actor!=host || run==0 || members.Count!=capacity) return false;
            foreach(var member in members.Values) if(!member.Ready) return false;
            epoch=run;
            return true;
        }

        // Reliable ordered channel. Lost snapshots are harmless, lost commands
        // must be retried with their original sequence. New run = new authority.
        internal bool Receive(ulong sender,byte[] packet,float now,out byte[] input,out PitFocus focus)
        {
            input=null; focus=default;
            if(!Playing || sender==host || !members.TryGetValue(sender,out var seat)
                || seat.Role!=PitRole.Mechanic || !seat.Ready || packet==null || packet.Length!=PitCommand.Size
                || BitConverter.ToUInt32(packet,0)!=PitCommand.Magic || BitConverter.ToUInt64(packet,4)!=epoch)
                return false;
            uint seq=BitConverter.ToUInt32(packet,12);
            if(seq==0 || seq<=seat.LastSequence || !PitCommand.ValidInput(packet,22)) return false;
            var target=new PitFocus(BitConverter.ToUInt16(packet,16),BitConverter.ToUInt32(packet,18));
            if((target.Id==0)!=(target.Revision==0)) return false;
            seat.LastSequence=seq;
            seat.LastSeen=now;
            input=new byte[18];
            Buffer.BlockCopy(packet,22,input,0,18);
            focus=target;
            return true;
        }
    }

    // Position changes do not invalidate a grab. Respawn, changing holder,
    // docking or fitting do. The same slot may hold an entirely new wheel.
    internal sealed class PitVersions
    {
        readonly Dictionary<ushort,(uint bay,ulong owner,byte flags,uint lifetime,uint revision)> states=new();
        internal uint Observe(ushort id,uint bay,ulong owner,byte flags,uint lifetime=0)
        {
            flags=(byte)(flags & ~PitFocus.Highlight);
            if(states.TryGetValue(id,out var s) && s.bay==bay && s.owner==owner && s.flags==flags && s.lifetime==lifetime)
                return s.revision;
            uint revision=checked(s.revision+1);
            states[id]=(bay,owner,flags,lifetime,revision);
            return revision;
        }
    }

    // A nonzero ID must describe exactly the version visible to the sender.
    internal readonly struct PitFocus
    {
        internal const byte Highlight=128;
        internal readonly ushort Id;
        internal readonly uint Revision;
        internal PitFocus(ushort id,uint revision) { Id=id; Revision=revision; }
        internal bool Matches(ushort id,uint revision) => Id==id && Revision==revision;
        internal static PitFocus From(PitReplica replica)
        {
            for(int i=0;i<replica.Count;i++)
            {
                var item=replica[i];
                if((item.Flags&Highlight)!=0) return new PitFocus(item.Id,item.Revision);
            }
            return default;
        }
    }

    // One per remote mechanic. Never send the same E edge over two paths.
    internal sealed class PitInputStream
    {
        readonly PitAuthority roster;
        readonly ulong remote;
        PitFocus? queued, sampled;
        uint stagedSequence;
        internal bool Negotiated { get; private set; }

        internal PitInputStream(PitAuthority authority,ulong sender)
        {
            roster=authority;
            remote=sender;
        }

        // Four-seat commands already passed PitCrewRoom.Route on the host.
        internal bool Stage(CrewLink link,PitCrewAction action,bool paused)
        {
            if(!link.GarageOpen || link.State.Paused || link.Slot!=0 || action.Epoch!=link.Epoch ||
                action.Sequence<=stagedSequence || action.Role!=PitRole.Mechanic || action.Sender!=remote ||
                action.Controls==null || action.Controls.Length!=18 || paused) return false;
            stagedSequence=action.Sequence;
            Negotiated=true;
            if((action.Controls[0]&8)!=0) queued=action.Focus;
            return true;
        }

        internal bool Accept(ulong sender,byte[] packet,float now,bool paused,out byte[] controls)
        {
            controls=null;
            if(sender!=remote || roster==null || !roster.Playing || roster.Find(sender)?.Role!=PitRole.Mechanic || packet==null) return false;
            if(packet.Length==18 && !Negotiated && PitCommand.ValidInput(packet,0)) { controls=packet; return true; }
            if(!roster.Receive(sender,packet,now,out controls,out var focus)) return false;
            Negotiated=true;
            if((controls[0]&8)!=0 && !paused) queued=focus;
            return true;
        }

        // Discard pending interactions without reopening the replay window.
        internal void Interrupt() { sampled=queued=null; }
        internal ushort PendingGun => sampled is PitFocus f && (f.Id==PitLayout.Gun || f.Id==PitLayout.Spare)
            ? f.Id : (ushort)0;
        internal void NextFrame() { sampled=queued; queued=null; }
        internal bool Consume(ushort id,uint revision)
        {
            var request=sampled;
            sampled=null;
            return request.HasValue && request.Value.Matches(id,revision);
        }
    }

    // A focus/transport break is not a physical Q release. Use the existing
    // cancel bit and wait for a real key-up before allowing another charge.
    internal struct RemoteThrowGate
    {
        internal const int Throw=32, Cancel=64;
        bool waitForRelease;

        internal void Interrupt(int held)
        {
            if((held & Throw)!=0) waitForRelease=true;
        }

        internal int Filter(int held,int lastSent,bool active)
        {
            if(!active)
            {
                Interrupt(lastSent);
                held=0;
            }
            if(!waitForRelease) return held;
            // Keep sending cancel until the transport accepts it. Zero input
            // while inactive says nothing about the physical button.
            if((lastSent & Throw)!=0) return Cancel;
            if(active && (held & Throw)==0) waitForRelease=false;
            return held & ~Throw;
        }
    }

    internal static class PitCommand
    {
        internal const uint Magic=0x01434242; // BBC, v1
        internal const int Size=40;
        internal static bool ValidInput(byte[] a,int offset)
        {
            if((a[offset]&128)!=0 || (a[offset+1]&~a[offset])!=0) return false;
            float x=BitConverter.ToSingle(a,offset+2), y=BitConverter.ToSingle(a,offset+6);
            float u=BitConverter.ToSingle(a,offset+10), v=BitConverter.ToSingle(a,offset+14);
            return x*x+y*y<=1.01f && u*u+v*v<=360f*360f;
        }

        internal static byte[] Encode(ulong epoch,uint sequence,PitFocus focus,byte[] controls)
        {
            if(epoch==0 || sequence==0 || controls==null || controls.Length!=18) throw new ArgumentException();
            byte[] data=new byte[Size];
            BitConverter.TryWriteBytes(data.AsSpan(),Magic);
            BitConverter.TryWriteBytes(data.AsSpan(4),epoch);
            BitConverter.TryWriteBytes(data.AsSpan(12),sequence);
            BitConverter.TryWriteBytes(data.AsSpan(16),focus.Id);
            BitConverter.TryWriteBytes(data.AsSpan(18),focus.Revision);
            Buffer.BlockCopy(controls,0,data,22,18);
            return data;
        }
    }
}
