using System;

namespace BoxBoxBox
{
    // Executable design only. Keep out of Assets until remote cockpit rendering,
    // input routing, voice pairs and mechanic ownership can change together.
    public static class DriverHandoffChecks
    {
        sealed class Proposal
        {
            readonly CrewSeats seats;
            readonly CrewLink host;
            readonly uint[] last=new uint[4];
            int candidate;
            uint ticket;
            bool accepted;
            int targetLap;
            public int Driver { get; private set; }
            public int RoleAt(int seat) => seat==Driver?0:seat==0?Driver:seat;

            public Proposal(CrewSeats seats,CrewLink host)
            {
                this.seats=seats;
                this.host=host;
            }

            bool Live(ulong epoch) => host.Current && host.Slot==0 && epoch==host.Epoch && !host.State.Paused;
            int NextEntry => host.State.Lap+(host.State.Progress%RaceLoop.Length>=RaceLoop.Entry?1:0);
            void Expire()
            {
                if(candidate!=0 && targetLap!=NextEntry) { candidate=0; accepted=false; }
            }
            public bool Volunteer(ulong sender,ulong epoch,uint sequence,bool wants,float now)
            {
                if(!Live(epoch) || Driver!=0 || !host.State.CanCall) return false;
                int seat=sender==seats.Member(2)?2:sender==seats.Member(3)?3:-1;
                if(seat<0 || !host.FreshPeer(seat,now) || sequence<=last[seat]) return false;
                last[seat]=sequence;
                Expire();
                if(candidate!=0 && candidate!=seat) return false;
                accepted=false;
                candidate=wants?seat:0;
                ticket=sequence;
                targetLap=NextEntry;
                return true;
            }

            public bool Confirm(ulong actor,ulong epoch,int seat,uint request,bool yes,float now)
            {
                Expire();
                if(!Live(epoch) || actor!=host.Pilot || !host.State.CanCall || candidate==0 ||
                    candidate!=seat || ticket!=request || !host.FreshPeer(seat,now)) return false;
                accepted=yes;
                if(!yes) candidate=0;
                return true;
            }

            // One attempt per stop. Run on the host's Park transition, before
            // spawning service bindings. Fail closed on stale or missing inputs.
            public bool AtStop(RaceLoop loop,float now)
            {
                if(loop.Mode!=RaceMode.Service) return false;
                int seat=candidate;
                candidate=0;
                if(!Live(host.Epoch) || !accepted || seat==0 || Driver!=0 || !loop.Team ||
                    host.State.Stage!=CrewStage.Parking || host.State.Lap!=targetLap ||
                    loop.PitOrigin!=(targetLap-1)*RaceLoop.Length || !host.FreshPeer(2,now) ||
                    !host.FreshPeer(3,now)) return false;
                Driver=seat;
                return true;
            }
        }

        public static int Run()
        {
            int checks=0;
            void Check(bool value,string name)
            {
                if(!value) throw new InvalidOperationException("Driver proposal: "+name);
                checks++;
            }
            ulong[] ids={30,31,32,33};
            var seats=Array.ConvertAll(ids,id=>new CrewSeats(30,id));
            bool Poll() => seats[0].Poll(ids,id=>seats[(int)id-30].LocalData,null);
            bool Join(int i) => seats[i].Poll(ids,null,seats[0].Roster);
            if(!Poll()) throw new InvalidOperationException();
            for(int i=1;i<4;i++) if(!Join(i) || !seats[i].ToggleReady()) throw new InvalidOperationException();
            if(!Poll() || !seats[0].Start()) throw new InvalidOperationException();
            var host=new CrewLink(seats[0],0);
            for(int i=1;i<4;i++)
            {
                if(!Join(i)) throw new InvalidOperationException();
                var guest=new CrewLink(seats[i],0);
                if(!host.Route(ids[i],guest.GuestCommand(false,new byte[18],default),1,out _))
                    throw new InvalidOperationException();
            }
            ulong epoch=host.Epoch;
            var state=new CrewRaceState{Lap=1,Position=3,Progress=1300,Stage=CrewStage.Driving};
            host.Publish(state);
            Proposal New() => new Proposal(seats[0],host);
            var plan=New();
            Check(!plan.Volunteer(31,epoch,1,true,1) && !plan.Volunteer(30,epoch,1,true,1),"mechanics only");
            Check(!plan.Volunteer(32,epoch^1,1,true,1) && !plan.Volunteer(32,epoch,1,true,3),"epoch and freshness");
            Check(plan.Volunteer(32,epoch,1,true,1) && !plan.Volunteer(33,epoch,1,true,1),"no stolen request");
            Check(!plan.Confirm(31,epoch,2,1,true,1) && !plan.Confirm(32,epoch,2,1,true,1),"pilot alone accepts");
            Check(!plan.Confirm(30,epoch,3,1,true,1) && !plan.Confirm(30,epoch,2,2,true,1),"exact request");
            Check(plan.Confirm(30,epoch,2,1,true,1) && plan.Driver==0,"consent does not steer");
            Check(plan.Volunteer(32,epoch,2,false,1) && !plan.Volunteer(32,epoch,1,true,1) &&
                !plan.Confirm(30,epoch,2,1,true,1),"withdraw and replay");
            Proposal Accepted(int seat)
            {
                var p=New();
                if(!p.Volunteer(ids[seat],epoch,1,true,1) || !p.Confirm(30,epoch,seat,1,true,1))
                    throw new InvalidOperationException();
                return p;
            }
            var missed=Accepted(2);
            state.Progress=1370; host.Publish(state);
            Check(!missed.Confirm(30,epoch,2,1,true,1) && missed.Volunteer(33,epoch,1,true,1),
                "missed entry frees the seat");
            state.Progress=1600+1300; state.Lap=2; host.Publish(state);
            var first=Accepted(2); var second=Accepted(3); var stale=Accepted(2); var old=Accepted(2);
            var offline=Accepted(2);
            var declined=Accepted(2);
            Check(declined.Confirm(30,epoch,2,1,false,1),"pilot withdraws");
            var loop=new RaceLoop();
            loop.Start(true); loop.Tick(3);
            Check(!first.AtStop(loop,1),"no rolling transfer");
            loop.Cross(2959,2960,5,16);
            state.Stage=CrewStage.Parking; state.Progress=2960; host.Publish(state);
            Check(!first.AtStop(loop,1) && !plan.Volunteer(32,epoch,3,true,1),"entry locks proposals");
            for(int n=0;n<4;n++) loop.Park(3030,5.35f,0,.1f);
            Check(!plan.AtStop(loop,1) && !declined.AtStop(loop,1),"either party can cancel");
            Check(!stale.AtStop(loop,3) && !stale.AtStop(loop,1),"missed deadline cannot retry");
            Check(first.AtStop(loop,1) && !first.AtStop(loop,1) && first.Driver==2 &&
                first.RoleAt(0)==2 && first.RoleAt(2)==0 && first.RoleAt(1)==1 && first.RoleAt(3)==3,"atomic first pair");
            Check(second.AtStop(loop,1) && second.Driver==3 && second.RoleAt(0)==3 &&
                second.RoleAt(2)==2 && host.Pilot==30 && seats[0].Hosting,"other mechanic and fixed host");
            Check(host.Interrupt(32) && !offline.AtStop(loop,1),"connection failure at box");
            seats[0].ResetRun();
            Check(!old.AtStop(loop,1),"reset invalidates agreement");
            return checks;
        }
    }
}
