using System;

namespace BoxBoxBox
{
    // Seat numbers and the Steam owner never move. Only logical roles swap,
    // once per race. Phase 1 is the stopped car, 2 driving and 3 the flag.
    internal struct DriverFrame
    {
        internal byte Driver, Phase, Candidate;
        internal uint Ticket;
        internal int EntryLap;
        internal bool Agreed, Armed;
        internal float Side, Steering, Impact, LaneA, LaneB, LaneC;
        internal byte WaitingBots;
        internal const int Bytes=CrewRaceState.Bytes+38;

        internal int Role(int seat) => seat==0?Driver:seat==Driver?0:seat;
        internal int First => Driver==0?2:0;
        internal int Second => Driver==3?2:3;
        internal static int NextEntry(CrewRaceState s) => s.Lap+(s.Progress%RaceLoop.Length>=RaceLoop.Entry?1:0);

        internal byte[] Encode(byte[] telemetry)
        {
            var data=new byte[Bytes];
            Buffer.BlockCopy(telemetry,0,data,0,CrewRaceState.Bytes);
            var b=data.AsSpan(CrewRaceState.Bytes);
            b[0]=0xd1; b[1]=Driver; b[2]=Phase; b[3]=Candidate;
            BitConverter.TryWriteBytes(b.Slice(4),Ticket);
            BitConverter.TryWriteBytes(b.Slice(8),(ushort)EntryLap);
            b[10]=(byte)((Agreed?1:0)|(Armed?2:0));
            b[11]=WaitingBots;
            BitConverter.TryWriteBytes(b.Slice(12),Side);
            BitConverter.TryWriteBytes(b.Slice(16),Steering);
            BitConverter.TryWriteBytes(b.Slice(20),Impact);
            BitConverter.TryWriteBytes(b.Slice(24),LaneA);
            BitConverter.TryWriteBytes(b.Slice(28),LaneB);
            BitConverter.TryWriteBytes(b.Slice(32),LaneC);
            b[36]=0x42; b[37]=1;
            return data;
        }

        internal static bool Decode(byte[] data,ulong epoch,uint sequence,DriverFrame prior,
            out CrewRaceState race,out DriverFrame frame)
        {
            frame=default; race=default;
            if(data==null || data.Length!=Bytes ||
                !CrewRaceState.TryDecode(data.AsSpan(0,CrewRaceState.Bytes).ToArray(),epoch,sequence,out race)) return false;
            int i=CrewRaceState.Bytes;
            if(data[i]!=0xd1 || data[i+36]!=0x42 || data[i+37]!=1 || data[i+10]>3 || data[i+11]>7) return false;
            var f=new DriverFrame {
                Driver=data[i+1], Phase=data[i+2], Candidate=data[i+3],
                Ticket=BitConverter.ToUInt32(data,i+4), EntryLap=BitConverter.ToUInt16(data,i+8),
                Agreed=(data[i+10]&1)!=0, Armed=(data[i+10]&2)!=0, WaitingBots=data[i+11],
                Side=BitConverter.ToSingle(data,i+12), Steering=BitConverter.ToSingle(data,i+16),
                Impact=BitConverter.ToSingle(data,i+20), LaneA=BitConverter.ToSingle(data,i+24),
                LaneB=BitConverter.ToSingle(data,i+28), LaneC=BitConverter.ToSingle(data,i+32)
            };
            if(!(Math.Abs(f.Side)<=8 && Math.Abs(f.Steering)<=1 && f.Impact>=0 && f.Impact<=3 &&
                Math.Abs(f.LaneA)<=8 && Math.Abs(f.LaneB)<=8 && Math.Abs(f.LaneC)<=8)) return false;
            if(f.Driver==1 || f.Driver>3 || f.Candidate==1 || f.Candidate>3 ||
                f.Phase<prior.Phase || f.Phase>prior.Phase+1 || (prior.Driver!=0 && f.Driver!=prior.Driver)) return false;
            if(f.Driver==0)
            {
                if(f.Phase!=0 || f.Armed) return false;
                if(f.Candidate==0 ? f.Ticket!=0 || f.EntryLap!=0 || f.Agreed :
                    f.Ticket==0 || f.EntryLap<1 || race.Serviced ||
                    (race.Stage!=CrewStage.Parking && !race.CanCall)) return false;
            }
            else
            {
                if(f.Candidate!=0 || f.Ticket==0 || f.EntryLap<1 || !f.Agreed || f.EntryLap>race.Lap ||
                    prior.Driver!=0 && (f.Ticket!=prior.Ticket || f.EntryLap!=prior.EntryLap)) return false;
                if(f.Phase==1 ? race.Stage!=CrewStage.Service || race.Speed!=0 || race.Serviced || f.Armed || f.EntryLap!=race.Lap :
                    f.Phase==2 ? race.Stage!=CrewStage.Driving || !race.Serviced :
                    f.Phase!=3 || race.Stage!=CrewStage.Finish || !race.Serviced) return false;
            }
            frame=f;
            return true;
        }
    }

    internal sealed class DriverTransfer
    {
        const uint DriverMagic=0x01534242;
        const int Head=10;
        internal const int Short=Head+17, Long=Head+PitCommand.Size;
        internal const byte Left=1,Right=2,Gas=4,Brake=8,Hand=16,Finish=32,Inactive=64;
        readonly CrewLink link;
        readonly CrewSeats seats;
        readonly uint[] latest=new uint[4];
        readonly byte[] acknowledged=new byte[4];
        readonly uint[] retired=new uint[4];
        internal DriverFrame Frame;
        internal uint Vote { get; private set; }
        int lap;
        uint serial;
        float changedAt, inputAt;
        byte keys;
        bool failed;

        internal DriverTransfer(CrewLink link,CrewSeats seats)
        {
            this.link=link;
            this.seats=seats;
        }

        internal void ToggleVote()
        {
            if(!link.Current || link.Slot<2 || !link.State.CanCall || Frame.Driver!=0) return;
            int target=DriverFrame.NextEntry(link.State);
            if(Vote!=0 && lap==target) Vote=0;
            else { Vote=++serial; lap=target; }
        }

        internal bool Confirm(int seat,uint ticket,float now)
        {
            if(!link.Current || link.Slot!=0 || !link.State.CanCall || Frame.Candidate==0 ||
                seat!=Frame.Candidate || ticket!=Frame.Ticket || !link.FreshPeer(seat,now) ||
                Frame.EntryLap!=DriverFrame.NextEntry(link.State)) return false;
            Frame.Agreed=!Frame.Agreed;
            return true;
        }

        void Clear()
        {
            if(Frame.Candidate!=0) retired[Frame.Candidate]=Frame.Ticket;
            Frame.Candidate=0; Frame.Ticket=0; Frame.EntryLap=0; Frame.Agreed=false;
        }

        internal void Interrupt(int seat)
        {
            if(Frame.Driver!=0) failed=true;
            else if(Frame.Candidate==seat) Clear();
        }

        // Called synchronously by the host at the physical park transition.
        internal bool Park(RaceLoop loop,float now)
        {
            if(!link.Current || link.Slot!=0 || !loop.Team || loop.Mode!=RaceMode.Service ||
                Frame.Driver!=0 || Frame.Candidate==0) return false;
            bool commit=Frame.Agreed && link.State.Stage==CrewStage.Parking && !link.State.Paused &&
                Frame.EntryLap==link.State.Lap && loop.PitOrigin==(Frame.EntryLap-1)*RaceLoop.Length &&
                link.FreshPeer(1,now) && link.FreshPeer(2,now) && link.FreshPeer(3,now);
            if(commit)
            {
                Frame.Driver=Frame.Candidate;
                Frame.Candidate=0;
                ChangePhase(1,now);
            }
            else Clear();
            return commit;
        }

        void ChangePhase(byte phase,float now)
        {
            Frame.Phase=phase;
            Frame.Armed=false;
            keys=0;
            changedAt=now;
        }

        internal void Publish(CrewRaceState state,float now,DriverFrame view)
        {
            if(Frame.Candidate!=0 && (state.Stage!=CrewStage.Parking &&
                (!state.CanCall || Frame.EntryLap!=DriverFrame.NextEntry(state)) ||
                !link.FreshPeer(Frame.Candidate,now))) Clear();
            if(Frame.Driver!=0)
            {
                if(Frame.Phase==1 && state.Serviced && state.Stage==CrewStage.Driving) ChangePhase(2,now);
                if(Frame.Phase==2 && state.Stage==CrewStage.Finish) ChangePhase(3,now);
            }
            Frame.Side=view.Side; Frame.Steering=view.Steering; Frame.Impact=view.Impact;
            Frame.LaneA=view.LaneA; Frame.LaneB=view.LaneB; Frame.LaneC=view.LaneC; Frame.WaitingBots=view.WaitingBots;
        }

        internal bool Observe(DriverFrame frame,CrewRaceState state)
        {
            // The host could have missed a late withdrawal. Never acknowledge
            // a cockpit assignment that this client no longer requested.
            if(frame.Driver==link.Slot && Frame.Driver==0 && (Vote!=frame.Ticket || lap!=frame.EntryLap))
                return false;
            Frame=frame;
            if(state.Stage!=CrewStage.Parking && (!state.CanCall || DriverFrame.NextEntry(state)!=lap)) Vote=0;
            return true;
        }

        internal bool AllReady(float now)
        {
            if(!link.Current || failed || Frame.Driver==0) return false;
            for(int i=1;i<=3;i++)
                if(acknowledged[i]!=Frame.Phase || !link.FreshPeer(i,now)) return false;
            return true;
        }

        internal bool Failed(float now) => failed || (Frame.Driver!=0 && link.Slot==0 &&
            (now-changedAt>6 && !AllReady(now) || Frame.Phase==2 && now-changedAt>10 && !Frame.Armed));

        internal byte[] Command(uint sequence,bool call,byte[] controls,PitFocus focus,byte buttons)
        {
            byte[] inner;
            if(link.Slot==Frame.Driver)
            {
                inner=new byte[17];
                BitConverter.TryWriteBytes(inner.AsSpan(),DriverMagic);
                BitConverter.TryWriteBytes(inner.AsSpan(4),link.Epoch);
                BitConverter.TryWriteBytes(inner.AsSpan(12),sequence);
                inner[16]=buttons;
            }
            else inner=link.Slot==1?PitCrewRoom.Call(link.Epoch,sequence,call):
                PitCommand.Encode(link.Epoch,sequence,focus,controls);
            var data=new byte[Head+inner.Length];
            data[0]=0xd2; data[1]=Frame.Driver; data[2]=Frame.Phase; data[3]=(byte)link.Slot;
            BitConverter.TryWriteBytes(data.AsSpan(4),Vote);
            BitConverter.TryWriteBytes(data.AsSpan(8),(ushort)(Vote==0?0:lap));
            Buffer.BlockCopy(inner,0,data,Head,inner.Length);
            return data;
        }

        internal bool Route(ulong sender,byte[] data,float now,out PitCrewAction action)
        {
            action=default;
            if(failed || data==null || (data.Length!=Short && data.Length!=Long) || data[0]!=0xd2 ||
                data[1]!=Frame.Driver || data[2]!=Frame.Phase || data[3]<1 || data[3]>3 ||
                sender!=seats.Member(data[3]) || sender==0 || !float.IsFinite(now) || now<0 ||
                BitConverter.ToUInt64(data,Head+4)!=link.Epoch) return false;
            int seat=data[3];
            uint seq=BitConverter.ToUInt32(data,Head+12), ticket=BitConverter.ToUInt32(data,4);
            int entry=BitConverter.ToUInt16(data,8);
            if(seq<=latest[seat] || (ticket==0)!=(entry==0) ||
                (ticket!=0 && (seat==1 || Frame.Driver!=0))) return false;
            if(seat==Frame.Driver)
            {
                if(data.Length!=Short || BitConverter.ToUInt32(data,Head)!=DriverMagic) return false;
                byte buttons=data[Head+16];
                if(Frame.Phase==1?buttons!=0:Frame.Phase==2?buttons>=Finish && buttons!=Inactive:buttons!=0 && buttons!=Finish) return false;
                if(buttons==Inactive && Frame.Armed) { Frame.Armed=false; changedAt=now; }
                if(Frame.Phase==2 && buttons==0) Frame.Armed=true;
                if(!FinishRequested) keys=buttons;
                inputAt=now;
                action=new PitCrewAction { Sender=sender, Epoch=link.Epoch, Slot=seat, Role=PitRole.Pilot, Sequence=seq };
            }
            else
            {
                if(!seats.Room.Route(sender,data.AsSpan(Head).ToArray(),now,out action)) return false;
                if(seat>=2 && Frame.Driver==0)
                {
                    // A withdrawal sent on approach can arrive after pit entry.
                    // Honour it until Park commits, but never start a new vote in the lane.
                    if(Frame.Candidate==seat && ticket!=Frame.Ticket) Clear();
                    if(link.State.CanCall && Frame.Candidate==0 && ticket>retired[seat] && entry==DriverFrame.NextEntry(link.State))
                    { Frame.Candidate=(byte)seat; Frame.Ticket=ticket; Frame.EntryLap=entry; }
                }
            }
            latest[seat]=seq;
            acknowledged[seat]=Frame.Phase;
            return true;
        }

        internal bool FinishRequested => Frame.Phase==3 && keys==Finish;

        // PitSnapshot still validates epoch, tick and object identities. This
        // envelope prevents confusing a previous role or the other camera.
        internal const int GarageHead=4;
        internal byte[] Camera(int target,byte[] data)
        {
            if(!link.Current || link.Slot!=0 || link.State.Stage!=CrewStage.Service ||
                target<2 || target>3 || Frame.Role(target)<2 || data==null || data.Length>PitSnapshot.MaxBytes)
                return null;
            var packet=new byte[data.Length+GarageHead];
            packet[0]=0xd3; packet[1]=Frame.Driver; packet[2]=Frame.Phase; packet[3]=(byte)target;
            Buffer.BlockCopy(data,0,packet,GarageHead,data.Length);
            return packet;
        }

        internal bool ApplyCamera(PitReplica replica,ulong sender,byte[] data)
        {
            if(!link.Current || link.Slot<2 || link.LocalRole<2 || sender!=link.Pilot ||
                link.State.Stage!=CrewStage.Service || replica==null || data==null ||
                data.Length<=GarageHead || data.Length>PitSnapshot.MaxBytes+GarageHead ||
                data[0]!=0xd3 || data[1]!=Frame.Driver || data[2]!=Frame.Phase || data[3]!=link.Slot) return false;
            return replica.Apply(sender,data.AsSpan(GarageHead).ToArray());
        }

        internal bool Driving(float now,out PitCrewAction action,out bool hand)
        {
            action=default; hand=true;
            if(Frame.Phase!=2 || !Frame.Armed || !AllReady(now) || now<inputAt || now-inputAt>.25f) return false;
            hand=(keys&Hand)!=0;
            action=new PitCrewAction { Role=PitRole.Pilot, Slot=Frame.Driver, Sender=seats.Member(Frame.Driver),
                Epoch=link.Epoch, Sequence=latest[Frame.Driver], Throttle=(keys&Gas)!=0?1:0, Brake=(keys&Brake)!=0?1:0,
                Steer=((keys&Right)!=0?1:0)-((keys&Left)!=0?1:0) };
            return true;
        }
    }
}
