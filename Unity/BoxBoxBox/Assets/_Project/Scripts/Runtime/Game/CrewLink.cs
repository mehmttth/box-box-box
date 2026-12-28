using System;

namespace BoxBoxBox
{
    // One link per membership generation. Never accept a sender from message data.
    internal sealed class CrewLink
    {
        internal const int Controls=48241, Telemetry=48242, Garage=48243;
        readonly CrewSeats seats;
        readonly float[] seen=new float[4];
        readonly bool[] heard=new bool[4];
        internal readonly ulong Epoch;
        internal readonly int Slot;
        internal readonly ulong Pilot;
        internal ulong Partner => Slot==2 ? seats.Member(3) : Slot==3 ? seats.Member(2) : 0;
        internal bool Current => seats.Playing && seats.Epoch==Epoch && seats.LocalSlot==Slot;
        internal bool Connected => Slot==0 ? heard[1] && heard[2] && heard[3] : heard[0];
        internal CrewRaceState State { get; private set; }
        internal bool Box { get; private set; }
        uint sequence;

        internal CrewLink(CrewSeats seats,float now)
        {
            if(seats==null || !seats.Playing || seats.LocalSlot<0) throw new ArgumentException();
            this.seats=seats;
            Epoch=seats.Epoch; Slot=seats.LocalSlot; Pilot=seats.Member(0);
            for(int i=0;i<4;i++) seen[i]=now;
        }

        internal bool Expired(float now)
        {
            // Guests wait longer, so the host's reset reaches them before they leave.
            if(Slot!=0) return now-seen[0]>25;
            for(int i=1;i<=3;i++) if(now-seen[i]>20) return true;
            return false;
        }

        internal bool Fresh(float now) => Connected && (Slot==0 || now-seen[0]<1.5f);

        internal byte[] GuestCommand(bool call,byte[] keys,PitFocus focus)
        {
            if(!Current || Slot==0) return null;
            return Slot==1 ? PitCrewRoom.Call(Epoch,++sequence,call) :
                PitCommand.Encode(Epoch,++sequence,focus,keys);
        }

        internal bool Route(ulong sender,byte[] bytes,float now,out PitCrewAction action)
        {
            action=default;
            if(!Current || Slot!=0 || sender==Pilot || !seats.Room.Route(sender,bytes,now,out action)) return false;
            seen[action.Slot]=now;
            heard[action.Slot]=true;
            if(action.Slot==1 && State.Stage==CrewStage.Driving && !State.Serviced && !State.Paused)
                Box=action.Box;
            return true;
        }

        internal bool Drive(float steer,float throttle,float brake,float now,out PitCrewAction action)
        {
            action=default;
            return Current && Slot==0 && Connected &&
                seats.Room.Route(Pilot,PitCrewRoom.Drive(Epoch,++sequence,steer,throttle,brake),now,out action);
        }

        internal byte[] Publish(CrewRaceState state)
        {
            if(!Current || Slot!=0) return null;
            if(state.Stage!=CrewStage.Driving || state.Serviced) Box=false;
            state.Epoch=Epoch; state.Sequence=State.Sequence+1; state.Box=Box;
            var data=state.Encode();
            State=state;
            return data;
        }

        internal bool Receive(ulong sender,byte[] data,float now)
        {
            if(!Current || Slot==0 || sender!=Pilot ||
                !CrewRaceState.TryDecode(data,Epoch,State.Sequence,out var state)) return false;
            State=state;
            seen[0]=now;
            heard[0]=true;
            return true;
        }
    }
}
