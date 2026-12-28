using System;

namespace BoxBoxBox
{
    // Only a successful Route yields an action. The host resolves mechanic focus
    // against its current item revision before executing an interaction.
    internal struct PitCrewAction
    {
        internal ulong Sender, Epoch;
        internal int Slot;
        internal PitRole Role;
        internal uint Sequence;
        internal float Steer, Throttle, Brake;
        internal bool Box;
        internal byte[] Controls;
        internal PitFocus Focus;
    }

    // Host-side four-seat rehearsal, independent of the two-seat Steam protocol.
    // Slot 0 is the local pilot. Actor/sender is the authenticated transport ID.
    internal sealed class PitCrewRoom
    {
        const uint DriveMagic=0x01444242, CallMagic=0x01454242; // BBD and BBE, version 1
        const int DriveSize=28, CallSize=17;
        readonly ulong[] members=new ulong[4];
        PitAuthority seats;
        ulong next=BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(),0);
        internal ulong Epoch { get; private set; }
        internal bool Playing => Epoch!=0;
        internal bool Closed => members[0]==0;
        internal ulong Member(int slot) => (uint)slot < members.Length ? members[slot] : 0;
        internal bool Ready(ulong id) => seats?.Find(id)?.Ready==true;
        static PitRole Role(int slot) => slot==0 ? PitRole.Pilot : slot==1 ? PitRole.Engineer : PitRole.Mechanic;

        internal PitCrewRoom(ulong host)
        {
            seats=new PitAuthority(host,members.Length,Role(0));
            members[0]=host;
        }

        internal bool Assign(ulong actor,ulong id,int slot)
        {
            if(Closed || !seats.Assign(actor,id,slot,Role(slot))) return false;
            members[slot]=id;
            return true;
        }

        internal bool SetReady(ulong sender,bool ready) => !Closed && seats.SetReady(sender,ready);

        internal bool Start(ulong actor)
        {
            if(next==0) next=1;
            if(Closed || !seats.Start(actor,next)) return false;
            Epoch=next;
            next=unchecked(next+1);
            return true;
        }

        internal bool Leave(ulong sender)
        {
            var seat=seats?.Find(sender);
            if(seat==null) return false;
            Epoch=0;
            members[seat.Slot]=0;
            if(Closed)
            {
                Array.Clear(members,0,members.Length);
                seats=null;
                return true;
            }
            // Rebuild instead of retaining sequences, pending ready bits or an old run.
            seats=new PitAuthority(members[0],members.Length,Role(0));
            for(int i=1;i<members.Length;i++)
                if(members[i]!=0) seats.Assign(members[0],members[i],i,Role(i));
            return true;
        }

        static byte[] Packet(uint magic,int size,ulong epoch,uint sequence)
        {
            if(epoch==0 || sequence==0) throw new ArgumentException();
            var data=new byte[size];
            BitConverter.TryWriteBytes(data.AsSpan(),magic);
            BitConverter.TryWriteBytes(data.AsSpan(4),epoch);
            BitConverter.TryWriteBytes(data.AsSpan(12),sequence);
            return data;
        }

        static bool Valid(float steer,float throttle,float brake) =>
            steer>=-1 && steer<=1 && throttle>=0 && throttle<=1 && brake>=0 && brake<=1;

        internal static byte[] Drive(ulong epoch,uint sequence,float steer,float throttle,float brake)
        {
            if(!Valid(steer,throttle,brake)) throw new ArgumentOutOfRangeException();
            var data=Packet(DriveMagic,DriveSize,epoch,sequence);
            BitConverter.TryWriteBytes(data.AsSpan(16),steer);
            BitConverter.TryWriteBytes(data.AsSpan(20),throttle);
            BitConverter.TryWriteBytes(data.AsSpan(24),brake);
            return data;
        }

        internal static byte[] Call(ulong epoch,uint sequence,bool box)
        {
            var data=Packet(CallMagic,CallSize,epoch,sequence);
            data[16]=(byte)(box?1:0);
            return data;
        }

        internal bool Route(ulong sender,byte[] data,float now,out PitCrewAction action)
        {
            action=default;
            if(!Playing || data==null || data.Length<16 || !(now>=0 && now<=float.MaxValue)) return false;
            var seat=seats.Find(sender);
            if(seat==null || !seat.Ready || now<seat.LastSeen) return false;
            var accepted=new PitCrewAction { Sender=sender,Epoch=Epoch,Slot=seat.Slot,Role=seat.Role,
                Sequence=BitConverter.ToUInt32(data,12) };
            if(seat.Role==PitRole.Mechanic)
            {
                // No unframed fallback here. PitAuthority validates the existing BBC packet.
                if(!seats.Receive(sender,data,now,out accepted.Controls,out accepted.Focus)) return false;
            }
            else
            {
                if(BitConverter.ToUInt64(data,4)!=Epoch || accepted.Sequence<=seat.LastSequence) return false;
                uint magic=BitConverter.ToUInt32(data,0);
                if(seat.Role==PitRole.Pilot)
                {
                    if(data.Length!=DriveSize || magic!=DriveMagic) return false;
                    accepted.Steer=BitConverter.ToSingle(data,16);
                    accepted.Throttle=BitConverter.ToSingle(data,20);
                    accepted.Brake=BitConverter.ToSingle(data,24);
                    if(!Valid(accepted.Steer,accepted.Throttle,accepted.Brake)) return false;
                }
                else
                {
                    if(data.Length!=CallSize || magic!=CallMagic || data[16]>1) return false;
                    accepted.Box=data[16]==1;
                }
                seat.LastSeen=now;
                seat.LastSequence=accepted.Sequence;
            }
            action=accepted;
            return true;
        }
    }
}
