using System;

namespace BoxBoxBox
{
    // Per race. Steam authenticates the direct peer. The pilot relays only
    // permitted pairs, supplying positions from the two service controllers.
    internal sealed class CrewRadio
    {
        internal const int Channel=48244, MaxBlock=4096;
        const int Header=14, Up=255, GuestHead=3, HostHead=15;
        internal const int MaxSize=Header+HostHead+MaxBlock;
        const uint Magic=0x01564242;
        readonly CrewLink link;
        readonly CrewSeats seats;
        readonly Window[] streams=new Window[4];
        readonly string listen, transmit;
        internal readonly byte Driver;
        uint Protocol => Magic^((uint)Driver<<24);

        internal CrewRadio(CrewSeats seats,CrewLink link)
        {
            this.seats=seats;
            this.link=link;
            Driver=link.Roles.Driver;
            string stamp=link.Epoch.ToString("X16")+(Driver==0?"":"/"+Driver);
            listen=stamp+"+";
            transmit=stamp+"m";
        }

        internal string Preference(bool enabled,bool muted) => !enabled?"-":muted?transmit:listen;
        internal bool Subscribed(string preference,bool receiving) =>
            preference==listen || (!receiving && preference==transmit);

        internal bool Live(float now) => Driver==link.Roles.Driver && link.Fresh(now) && link.State.Sequence!=0 &&
            !link.State.Paused && link.State.Stage!=CrewStage.Finish;

        internal bool LocalActive(float now,bool optedIn,bool focused,bool overlay,bool menu,bool batch) =>
            optedIn && focused && !overlay && !menu && !batch && Live(now);

        internal bool CanTransmit(float now,string engineerPreference) => Live(now) &&
            (link.Slot!=0 || Driver!=0 || (Ready(1,now) && Subscribed(engineerPreference,true)));

        internal bool Pair(int source,int target) => (uint)source<4 && (uint)target<4 && source!=target &&
            (source==1 || target==1 || (Spatial(source,target) && link.State.Stage==CrewStage.Service));

        internal bool Spatial(int source,int target) => link.Roles.Role(source)>=2 && link.Roles.Role(target)>=2;

        internal bool Ready(int seat,float now) => (uint)seat<4 && Live(now) &&
            (link.Slot!=0 || seat==0 || link.FreshPeer(seat,now));

        struct Window
        {
            bool used;
            ushort last;
            float time,credit,packets;
            internal bool Accept(ushort sequence,int size,float now)
            {
                if(!float.IsFinite(now) || now<time || (used && unchecked((short)(sequence-last))<=0)) return false;
                const int limit=32*1024;
                credit=used?Math.Min(limit,credit+(now-time)*limit):limit;
                packets=used?Math.Min(100,packets+(now-time)*100):100;
                time=now;
                if(size>credit || packets<1) return false;
                credit-=size;
                packets--;
                used=true;
                last=sequence;
                return true;
            }
        }

        static bool Block(byte[] data) => data!=null && data.Length>GuestHead &&
            data.Length<=GuestHead+MaxBlock && data[0]=='G';

        byte[] Wrap(int source,int target,int size)
        {
            var data=new byte[Header+size];
            BitConverter.TryWriteBytes(data.AsSpan(),Protocol);
            BitConverter.TryWriteBytes(data.AsSpan(4),link.Epoch);
            data[12]=(byte)source;
            data[13]=(byte)target;
            return data;
        }

        internal byte[] Uplink(byte[] block,float now)
        {
            if(link.Slot==0 || !Live(now) || !Block(block)) return null;
            var data=Wrap(link.Slot,Up,block.Length);
            Buffer.BlockCopy(block,0,data,Header,block.Length);
            return data;
        }

        bool Position(int source,int target,float x,float y,float z)
        {
            if(!Spatial(source,target)) return x==0 && y==0 && z==0;
            return x*x+y*y+z*z<VoiceDistance.MaxCutoff*VoiceDistance.MaxCutoff;
        }

        // Transform a validated guest block (or the pilot's own local block)
        // into a VoicePacket host block addressed to one listener.
        internal byte[] Downlink(int source,int target,byte[] block,float x,float y,float z,float now)
        {
            if(link.Slot!=0 || !Pair(source,target) || !Ready(source,now) || !Ready(target,now) ||
                !Block(block) || !Position(source,target,x,y,z)) return null;
            var data=Wrap(source,target,block.Length+HostHead-GuestHead);
            data[Header]=(byte)'H';
            Buffer.BlockCopy(block,1,data,Header+1,2);
            BitConverter.TryWriteBytes(data.AsSpan(Header+3),x);
            BitConverter.TryWriteBytes(data.AsSpan(Header+7),y);
            BitConverter.TryWriteBytes(data.AsSpan(Header+11),z);
            Buffer.BlockCopy(block,GuestHead,data,Header+HostHead,block.Length-GuestHead);
            return data;
        }

        // For the pilot's own headphones, pass the locally constructed downlink
        // directly to Unwrap. Receive never accepts a network pilot loopback.
        internal static byte[] Unwrap(byte[] data) => data.AsSpan(Header).ToArray();

        internal bool Receive(ulong sender,byte[] data,float now,out int source,out byte[] block)
        {
            block=null;
            source=-1;
            bool host=link.Slot==0;
            int head=host?GuestHead:HostHead;
            if(sender==0 || data==null || data.Length<=Header+head || data.Length>Header+head+MaxBlock ||
                BitConverter.ToUInt32(data,0)!=Protocol || BitConverter.ToUInt64(data,4)!=link.Epoch ||
                data[13]!=(host?Up:link.Slot) || data[Header]!=(host?'G':'H')) return false;
            int slot=data[12];
            if(!Ready(slot,now)) return false;
            if(host)
            {
                if(slot==0 || seats.Member(slot)!=sender) return false;
            }
            else if(sender!=link.Pilot || !Pair(slot,link.Slot) ||
                !Position(slot,link.Slot,BitConverter.ToSingle(data,Header+3),
                    BitConverter.ToSingle(data,Header+7),BitConverter.ToSingle(data,Header+11))) return false;
            if(!streams[slot].Accept(BitConverter.ToUInt16(data,Header+1),data.Length,now)) return false;
            source=slot;
            block=Unwrap(data);
            return true;
        }
    }
}
