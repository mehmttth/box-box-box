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
        readonly bool[] interrupted=new bool[4];
        float lastGarage;
        internal readonly ulong Epoch;
        internal readonly int Slot;
        internal readonly ulong Pilot;
        internal readonly RaceWeather Weather;
        internal readonly DriverTransfer Transfer;
        internal DriverFrame Roles => Transfer?.Frame??default;
        internal int LocalRole => Roles.Role(Slot);
        internal ulong Partner => LocalRole>=2 ? seats.Member(Slot==Roles.First?Roles.Second:Roles.First) : 0;
        internal bool Current => seats.Playing && seats.Epoch==Epoch && seats.LocalSlot==Slot;
        internal bool Connected => Slot==0 ? heard[1] && heard[2] && heard[3] : heard[0];
        // Only the fixed seats can keep both mechanic identities through park.
        // A transfer still binds the garage after the new roles acknowledge.
        internal bool Preparing => Current && Connected && Transfer==null && !State.Serviced && !State.Paused &&
            (State.Stage==CrewStage.Driving || State.Stage==CrewStage.Parking);
        internal bool GarageOpen => Current && (Preparing || State.Stage==CrewStage.Service);
        internal bool MechanicView => LocalRole>=2 && GarageOpen;
        internal CrewRaceState State { get; private set; }
        internal bool Box { get; private set; }
        internal uint CallTicket { get; private set; }
        string change;
        float changedAt;
        internal string PlanChange(float now) =>
            Fresh(now) && CrewServiceBrief.Available(State,LocalRole) &&
            now>=changedAt && now-changedAt<4 ? change : null;
        PitReply reply;
        uint sequence;

        internal CrewLink(CrewSeats seats,float now,bool transfers=false)
        {
            if(seats==null || !seats.Playing || seats.LocalSlot<0) throw new ArgumentException();
            this.seats=seats;
            Epoch=seats.Epoch; Slot=seats.LocalSlot; Pilot=seats.Member(0);
            Weather=seats.Weather;
            if(transfers) Transfer=new DriverTransfer(this,seats);
            for(int i=0;i<4;i++) seen[i]=now;
        }

        internal bool Expired(float now)
        {
            // Guests wait longer, so the host's reset reaches them before they leave.
            if(Slot!=0) return now-seen[0]>25;
            for(int i=1;i<=3;i++) if(now-seen[i]>20) return true;
            return false;
        }

        internal bool Fresh(float now) => Current && Connected && (Slot==0 || FreshPeer(0,now));

        // A Steam route failure may recover. Only authenticated controls or
        // telemetry can restore it, never voice, notifications or retries.
        internal bool FreshPeer(int slot,float now) =>
            Current && (uint)slot<4 && heard[slot] && !interrupted[slot] && now>=seen[slot] && now-seen[slot]<1.5f;

        internal bool Interrupt(ulong sender)
        {
            if(!Current || sender==0) return false;
            for(int i=Slot==0?1:0;i<(Slot==0?4:1);i++)
            {
                if(seats.Member(i)!=sender) continue;
                interrupted[i]=true;
                Transfer?.Interrupt(i);
                if(i==1) SetCall(false);
                return true;
            }
            return false;
        }

        internal void GarageFrame(float now)
        {
            if(Slot!=0 && MechanicView && now>=lastGarage)
                lastGarage=now;
        }

        internal bool GarageExpired(float now) => Slot!=0 && MechanicView && now-lastGarage>20;

        internal byte[] GuestCommand(bool call,byte[] keys,PitFocus focus,byte buttons=0)
        {
            if(!Current || Slot==0) return null;
            if(Transfer!=null) return Transfer.Command(++sequence,call,keys,focus,buttons);
            return Slot==1 ? PitCrewRoom.Call(Epoch,++sequence,call) :
                PitCommand.Encode(Epoch,++sequence,focus,keys);
        }

        internal bool Route(ulong sender,byte[] bytes,float now,out PitCrewAction action)
        {
            action=default;
            if(!Current || Slot!=0 || sender==Pilot) return false;
            if(Transfer!=null)
            {
                int seat=sender==seats.Member(1)?1:sender==seats.Member(2)?2:sender==seats.Member(3)?3:-1;
                if(seat<1 || !(now>=seen[seat]) || !Transfer.Route(sender,bytes,now,out action)) return false;
            }
            else if(!seats.Room.Route(sender,bytes,now,out action)) return false;
            if(action.Slot==1)
            {
                // A heartbeat can resume between two publications after a gap.
                if(!FreshPeer(1,now)) SetCall(false);
                SetCall(State.CanCall && action.Box);
            }
            seen[action.Slot]=now;
            heard[action.Slot]=true;
            interrupted[action.Slot]=false;
            return true;
        }

        void SetCall(bool active)
        {
            if(Box==active) return;
            Box=active;
            reply=PitReply.Pending;
            if(active) ++CallTicket;
        }

        // Radio is the normal path. No call is exposed to the cockpit unless
        // the local driver explicitly opens the written alternative.
        internal uint WrittenCall(bool reading,float now) =>
            reading && Slot==0 && Roles.Driver==0 && Box && State.Box && State.CanCall &&
            FreshPeer(1,now) ? CallTicket : 0;

        // Only the local driver can answer a visible call. After a swap the
        // mandatory stop is already complete. A reply never moves the car.
        internal bool AnswerPit(uint ticket,int entryLap,PitReply choice,float now)
        {
            if(ticket==0 || ticket!=WrittenCall(true,now) ||
                entryLap!=DriverFrame.NextEntry(State) ||
                (choice!=PitReply.BoxThisLap && choice!=PitReply.StayOut)) return false;
            reply=choice;
            return true;
        }

        internal bool Drive(float steer,float throttle,float brake,float now,out PitCrewAction action)
        {
            action=default;
            return Current && Slot==0 && Roles.Driver==0 && Connected &&
                seats.Room.Route(Pilot,PitCrewRoom.Drive(Epoch,++sequence,steer,throttle,brake),now,out action);
        }

        internal byte[] Publish(CrewRaceState state,float now,DriverFrame view=default)
        {
            if(!Current || Slot!=0) return null;
            // The engineer repeats the current request in each heartbeat.
            // A silent route does not always raise a Steam failure callback.
            if(!state.CanCall || !FreshPeer(1,now)) SetCall(false);
            else if(Box && State.Box && DriverFrame.NextEntry(state)!=DriverFrame.NextEntry(State))
            {
                // Missed or declined this entry. The engineer's advice can
                // remain active, but the driver did not commit to another lap.
                ++CallTicket;
                reply=PitReply.Pending;
            }
            state.Epoch=Epoch; state.Sequence=State.Sequence+1; state.Box=Box;
            state.Weather=Weather;
            state.Reply=reply;
            var data=state.Encode();
            if(Transfer!=null)
            {
                Transfer.Publish(state,now,view);
                data=Roles.Encode(data);
            }
            State=state;
            return data;
        }

        internal bool Receive(ulong sender,byte[] data,float now)
        {
            if(!Current || Slot==0 || sender!=Pilot || !(now>=seen[0] && now<=float.MaxValue)) return false;
            CrewRaceState state;
            if(Transfer!=null)
            {
                if(!DriverFrame.Decode(data,Epoch,State.Sequence,Roles,out state,out var frame)) return false;
                if(state.Weather!=Weather || !Transfer.Observe(frame,state)) return false;
            }
            else if(!CrewRaceState.TryDecode(data,Epoch,State.Sequence,out state) || state.Weather!=Weather) return false;
            bool hadCamera=MechanicView;
            var previousStage=State.Stage;
            string reason=state.ChangeFrom(State);
            if(!CrewServiceBrief.Available(state,LocalRole) ||
                (state.CanCall && State.CanCall && DriverFrame.NextEntry(state)!=DriverFrame.NextEntry(State))) change=null;
            else if(reason!=null) { change=reason; changedAt=now; }
            State=state;
            seen[0]=now;
            heard[0]=true;
            interrupted[0]=false;
            if(MechanicView && (!hadCamera || state.Stage==CrewStage.Service && state.Stage!=previousStage)) lastGarage=now;
            return true;
        }
    }
}
