using System;

namespace BoxBoxBox
{
    // The same state machine runs on both ends. The host consumes Steam member
    // metadata, the guest consumes only the host's published run ticket.
    internal sealed class DuoLobby
    {
        bool joined, host;
        string seat;
        float nextPoll;
        internal bool Playing { get; private set; }
        internal bool Ready { get; private set; }
        internal float LastPacket { get; private set; }
        internal bool CanStart => joined && host && Ready && !Playing;
        internal bool SendInput => Playing && !host;
        internal bool SendFrames => Playing && host;
        internal string MemberData => joined && !host ? seat+(Ready?"1":"0") : null;
        internal string Run => Playing ? seat : null;
        internal bool AllowsState(bool enabled,string subscription) =>
            enabled && SendFrames && subscription==Run;
        internal ulong Epoch
        {
            get
            {
                if(!Playing) return 0;
                var nonce=Guid.ParseExact(seat,"N").ToByteArray();
                ulong first=BitConverter.ToUInt64(nonce,0);
                return first==0 ? BitConverter.ToUInt64(nonce,8) : first;
            }
        }

        internal void Leave()
        {
            joined=Playing=Ready=host=false;
            seat=null;
            LastPacket=nextPoll=0;
        }

        internal void Join(bool asHost)
        {
            Leave();
            joined=true;
            host=asHost;
            if(!host) seat=Guid.NewGuid().ToString("N");
        }

        internal bool PollDue(float now)
        {
            if(now<nextPoll) return false;
            nextPoll=now+.4f;
            return true;
        }

        internal static bool ReadSeat(string value,out string id,out bool ready)
        {
            id=null; ready=false;
            if(value==null || value.Length!=33 || (value[32]!='0' && value[32]!='1')) return false;
            string key=value.Substring(0,32);
            if(!Guid.TryParseExact(key,"N",out var nonce) || nonce==Guid.Empty) return false;
            id=key;
            ready=value[32]=='1';
            return true;
        }

        internal bool Toggle()
        {
            if(!joined || host || Playing) return false;
            Ready=!Ready;
            if(!Ready) seat=Guid.NewGuid().ToString("N");
            return true;
        }

        // False asks the adapter to tear down the old stream before a new join.
        internal bool ObserveMember(string data)
        {
            if(!joined || !host) return false;
            if(!ReadSeat(data,out var id,out var isReady))
            {
                if(!Playing) Ready=false;
                return true;
            }
            if(Playing && seat!=id) return false;
            seat=id;
            Ready=isReady;
            return true;
        }

        internal bool Start(float now,Func<string,bool> publish)
        {
            if(!CanStart || !publish(seat)) return false;
            return Begin(now);
        }

        internal bool ObserveRun(string value,float now) =>
            joined && !host && !Playing && Ready && value==seat && Begin(now);

        bool Begin(float now)
        {
            Playing=true;
            LastPacket=now;
            return true;
        }

        internal void Packet(float now) => LastPacket=now;
        internal bool TimedOut(float now) => Playing && now-LastPacket>20;
    }
}
