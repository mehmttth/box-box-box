using System;

namespace BoxBoxBox
{
    public static class CrewLinkChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string message)
            {
                if(!ok) throw new InvalidOperationException(message);
                checks++;
            }
            ulong[] ids={10,11,12,13};
            var seats=new CrewSeats[4];
            for(int i=0;i<4;i++) seats[i]=new CrewSeats(ids[0],ids[i]);
            string Read(ulong id) => seats[(int)id-10].LocalData;
            bool HostPoll() => seats[0].Poll(ids,Read,null);
            bool Join(int i) => seats[i].Poll(ids,null,seats[0].Roster);
            Check(HostPoll(),"collect four from Steam membership");
            Check(seats[0].SelectWeather(RaceWeather.Changing),"fixed seats select changing weather");
            for(int i=1;i<4;i++) Check(Join(i) && seats[i].ToggleReady(),"seat "+i);
            Check(HostPoll() && seats[0].Start(),"start");
            var link=new CrewLink[4];
            for(int i=0;i<4;i++)
            {
                if(i!=0) Check(Join(i),"receive start");
                link[i]=new CrewLink(seats[i],0);
            }
            var host=link[0]; var engineer=link[1];
            var idle=new byte[18];
            Check(!host.Connected && !host.Drive(0,1,0,0,out _),"no early driving");
            Check(!host.FreshPeer(-1,0) && !host.FreshPeer(4,0) && !host.FreshPeer(1,0),"unknown or silent slot");
            for(int i=1;i<4;i++)
                Check(host.Route(ids[i],link[i].GuestCommand(false,idle,default),1,out var pulse)
                    && pulse.Slot==i,"heartbeat");
            Check(host.Connected && host.Drive(.5f,1,0,2,out var drive) && drive.Steer==.5f,"pilot role");
            Check(!host.GarageOpen && !link[2].MechanicView,"no garage before driving telemetry");
            var race=new CrewRaceState{Stage=CrewStage.Driving,Lap=1,Position=2,Progress=920,Heat=85,Fuel=61};
            var frame=host.Publish(race,2);
            var wrongWeather=(byte[])frame.Clone();
            wrongWeather[16]=(byte)CrewStage.Driving;
            Check(!engineer.Receive(ids[0],wrongWeather,2) && !host.State.Wet &&
                host.State.Weather==RaceWeather.Changing,"same dry surface does not permit wrong forecast");
            Check(!engineer.Receive(ids[2],frame,2) && engineer.Receive(ids[0],frame,2)
                && !engineer.Receive(ids[0],frame,3),"only current pilot packets");
            var call=engineer.GuestCommand(true,null,default);
            Check(!host.Route(ids[2],call,3,out _) && host.Route(ids[1],call,3,out _) && host.Box,"engineer call");
            Check(!host.Route(ids[1],call,4,out _),"no double call");
            Check(!host.Interrupt(0) && !host.Interrupt(99) && !host.Interrupt(ids[0]),"only a direct peer can fail");
            Check(host.Interrupt(ids[1]) && !host.Box && !host.FreshPeer(1,3),"failed engineer cannot leave a pit call active");
            Check(!host.Route(ids[1],call,3,out _) && !host.FreshPeer(1,3),"replay cannot restore a failed route");
            Check(host.Route(ids[1],engineer.GuestCommand(true,null,default),3,out _) && host.FreshPeer(1,3),"fresh heartbeat restores peer");
            Check(!engineer.Interrupt(ids[2]) && engineer.Interrupt(ids[0]) && !engineer.Fresh(2),"guest only observes host");
            Check(link[2].Partner==ids[3] && link[3].Partner==ids[2],"paired views");
            var status=host.Publish(race,4);
            Check(!engineer.Receive(ids[0],status,float.NaN) && engineer.Receive(ids[0],status,4) && engineer.Fresh(4),
                "valid host telemetry reconnects guest");
            Check(link[2].Receive(ids[0],status,4) && link[2].State.Box,"mechanic sees call");
            Check(host.Preparing && !host.MechanicView && !engineer.MechanicView && link[2].MechanicView,
                "fixed seats prepare under host authority");
            Check(!link[2].GarageExpired(24) && link[2].GarageExpired(24.1f),"prep camera first frame deadline");
            link[2].GarageFrame(4.5f);
            Check(!link[2].GarageExpired(24.4f),"prep camera heartbeat");
            var key=new byte[18]; key[0]=key[1]=8;
            var prepStream=new PitInputStream(null,ids[2]);
            var versions=new PitVersions();
            uint rev=versions.Observe(PitLayout.Gun,1,0,0);
            var packet=link[2].GuestCommand(false,key,new PitFocus(PitLayout.Gun,rev));
            Check(!host.Route(ids[1],packet,4,out _),"engineer cannot borrow prep controls");
            var routed=host.Route(ids[2],packet,4,out var pick);
            Check(routed && !prepStream.Stage(link[2],pick,false) && !prepStream.Stage(host,pick,true) &&
                prepStream.Stage(host,pick,false) && !prepStream.Stage(host,pick,false),"host takes one authenticated prep edge");
            prepStream.NextFrame();
            Check(prepStream.Consume(PitLayout.Gun,rev),"mechanic can pick up a tool before arrival");
            GunPass pass=default;
            pass.Release(1,true,4);
            var incoming=new PitInputStream(null,ids[3]);
            var passVersions=new PitVersions();
            uint flight=passVersions.Observe(PitLayout.Gun,1,0,PitLayout.GunFlying,pass.Lifetime);
            var catchPacket=link[3].GuestCommand(false,key,new PitFocus(PitLayout.Gun,flight));
            Check(!host.Route(ids[2],catchPacket,4,out _) && host.Route(ids[3],catchPacket,4,out var catchAction) &&
                !prepStream.Stage(host,catchAction,false) && incoming.Stage(host,catchAction,false),
                "prep pass goes to mechanic two on their own stream");
            incoming.NextFrame();
            Check(incoming.Consume(PitLayout.Gun,flight) &&
                pass.TryClaim(2,4.2f,true,GunPass.Incoming(4,2,36,12,4.5f,true)) &&
                !host.Route(ids[3],catchPacket,4,out _) && !pass.TryClaim(1,4.2f,true,true),
                "fixed-seat catch consumes one host action");
            uint caught=passVersions.Observe(PitLayout.Gun,1,ids[3],0,pass.Lifetime);
            Check(caught!=flight && !incoming.Consume(PitLayout.Gun,caught),"caught tool cannot be dropped by replay");
            Check(!SeriesBay.CanAdmit(SessionPhase.Preparation,true,false,host.State.Stage),"no order on track");
            uint firstCall=host.CallTicket;
            Check(firstCall!=0 && host.WrittenCall(false,4)==0,"radio-first cockpit stays quiet on a shared plan");
            Check(host.WrittenCall(true,4)==firstCall && host.WrittenCall(false,4)==0,"explicit written alternative closes on release");
            Check(engineer.WrittenCall(true,4)==0 && link[2].WrittenCall(true,4)==0,"written pilot controls never appear on crew terminals");
            Check(host.WrittenCall(true,4.5f)==0,"note expires even before next broadcast");
            Check(!engineer.AnswerPit(firstCall,1,PitReply.BoxThisLap,4) &&
                !link[2].AnswerPit(firstCall,1,PitReply.StayOut,4),"engineer and mechanic cannot decide");
            Check(!host.AnswerPit(firstCall,2,PitReply.BoxThisLap,4) &&
                !host.AnswerPit(firstCall,1,PitReply.Pending,4),"wrong entry and invalid choice");
            Check(host.AnswerPit(firstCall,1,PitReply.StayOut,4),"driver may defer");
            var defer=host.Publish(race,4);
            Check(engineer.Receive(ids[0],defer,4) && engineer.State.Reply==PitReply.StayOut &&
                link[3].Receive(ids[0],defer,4) && link[3].State.Reply==PitReply.StayOut,"deferral shared with engineer and garage");
            Check(host.AnswerPit(firstCall,1,PitReply.BoxThisLap,4) &&
                host.Route(ids[1],engineer.GuestCommand(true,null,default),4,out _),"pilot can revise choice");
            var accepted=host.Publish(race,4);
            Check(link[3].Receive(ids[0],accepted,4) && link[3].State.Reply==PitReply.BoxThisLap &&
                !link[3].Receive(ids[0],defer,4),"heartbeat preserves decision and replay cannot change it");
            bool UpdatePlan(float t)
            {
                var snapshot=host.Publish(race,4);
                return engineer.Receive(ids[0],snapshot,t) && link[3].Receive(ids[0],snapshot,4);
            }
            race.Progress=1049; race.Speed=216;
            Check(UpdatePlan(4) && !engineer.State.Wet && engineer.State.RainIn==1 && link[3].Preparing,
                "one metre left, tools active");
            race.Progress=1050;
            Check(UpdatePlan(4) && engineer.State.Wet && engineer.PlanChange(4)=="YAĞMUR BAŞLADI" &&
                link[3].PlanChange(4)==engineer.PlanChange(4) && link[3].MechanicView,"single rain transition shared with prep");
            Check(host.WrittenCall(false,4)==0 && host.PlanChange(4)==null && host.State.Reply==PitReply.BoxThisLap &&
                !SeriesBay.CanAdmit(SessionPhase.Preparation,true,false,host.State.Stage),"weather cannot instruct driver or open service");
            Check(UpdatePlan(7.9f) && engineer.PlanChange(7.9f)!=null && UpdatePlan(8) && engineer.PlanChange(8)==null,
                "identical updates do not extend notice");
            race.LF=75; race.Progress=1300;
            Check(UpdatePlan(8) && engineer.PlanChange(8)=="LASTİK AŞINDI" &&
                EngineerWindow.For(engineer.State,1).Reason==StopReason.Tires,"actual wear crossing refreshes advice");
            race.Fuel=59;
            Check(UpdatePlan(8) && engineer.PlanChange(8)=="YAKIT GEREKİYOR","fuel service threshold");
            race.Fuel=20;
            Check(UpdatePlan(8) && engineer.PlanChange(8)=="YAKIT KRİTİK" &&
                EngineerWindow.For(engineer.State,1).Reason==StopReason.Fuel,"critical fuel supersedes wear");
            race.Front=true;
            Check(UpdatePlan(8) && engineer.PlanChange(8)=="KANAT HASARI" &&
                EngineerWindow.For(engineer.State,1,out var revised).Reason==StopReason.Damage &&
                new CrewServiceBrief(link[3].State).Equals(revised) && revised.Front && revised.Replace(0) &&
                link[3].Preparing && host.State.Jobs==0 && host.State.PitTime==0,"live shared plan without service clock");
            var missed=race; missed.Progress=1370;
            var retry=host.Publish(missed,4);
            Check(link[3].Receive(ids[0],retry,4) && link[3].State.Box && link[3].PlanChange(4)==null &&
                link[3].State.Reply==PitReply.Pending && !host.AnswerPit(firstCall,2,PitReply.BoxThisLap,4),
                "miss keeps advice but clears the prior commitment");
            Check(host.AnswerPit(host.CallTicket,2,PitReply.BoxThisLap,4),"new entry can be approved");
            uint cancelled=host.CallTicket;
            Check(host.Route(ids[1],engineer.GuestCommand(false,null,default),4,out _) &&
                host.Route(ids[1],engineer.GuestCommand(true,null,default),4,out _) &&
                !host.AnswerPit(cancelled,2,PitReply.BoxThisLap,4),"same-frame recall invalidates the displayed call");
            race.Progress=1620; race.Lap=2;
            host.Publish(race,4);
            Check(host.State.Reply==PitReply.Pending && host.AnswerPit(host.CallTicket,2,PitReply.BoxThisLap,4),
                "fresh recommendation starts undecided");
            Check(link[2].Receive(ids[0],host.Publish(race,5.49f),5.49f) && link[2].State.Box,
                "short engineer jitter preserves the call");
            Check(link[2].Receive(ids[0],host.Publish(race,5.5f),5.5f) && !link[2].State.Box &&
                link[2].State.Reply==PitReply.Pending && !host.Box && !host.Expired(5.5f),"silent engineer expires the call before room timeout");
            Check(!host.Route(ids[1],call,5.5f,out _) && !host.Box,"stale call cannot reopen box");
            Check(host.Route(ids[1],engineer.GuestCommand(true,null,default),5.6f,out _) &&
                link[2].Receive(ids[0],host.Publish(race,5.6f),5.6f) && link[2].State.Box,
                "new engineer packet restores current request");
            race.Stage=CrewStage.Parking; race.Progress=2960;
            frame=host.Publish(race,5.7f);
            Check(!host.Box && engineer.Receive(ids[0],frame,9) && !engineer.State.CanCall,"parking closes engineer call");
            Check(host.WrittenCall(true,5.7f)==0,"parking retires optional note");
            Check(host.Preparing && !SeriesBay.CanAdmit(SessionPhase.Preparation,true,false,host.State.Stage),
                "pit lane retains tools without starting service");
            Check(host.Route(ids[2],link[2].GuestCommand(false,key,new PitFocus(PitLayout.Gun,rev)),5.7f,out var delayed)
                && prepStream.Stage(host,delayed,false),"last prep edge");
            Check(host.Route(ids[1],engineer.GuestCommand(true,null,default),5.7f,out _) && !host.Box,
                "old call during parking cannot rearm");
            race.Stage=CrewStage.Service; race.Jobs=1;
            frame=host.Publish(race,5.8f);
            Check(!host.Box && link[2].Receive(ids[0],frame,5.8f) && link[3].Receive(ids[0],frame,5.8f),"service transfer");
            Check(!host.Preparing && link[2].MechanicView &&
                SeriesBay.CanAdmit(SessionPhase.Preparation,true,false,host.State.Stage),"park admits one prepared order");
            Check(!SeriesBay.CanAdmit(SessionPhase.WaitingForCar,true,false,host.State.Stage) &&
                  !SeriesBay.CanAdmit(SessionPhase.Preparation,false,false,host.State.Stage) &&
                  !SeriesBay.CanAdmit(SessionPhase.Preparation,true,true,host.State.Stage),"no duplicate admission or occupied lane");
            prepStream.NextFrame();
            Check(!prepStream.Consume(PitLayout.Gun,versions.Observe(PitLayout.Gun,2,0,0)),"park invalidates queued prep focus");
            Check(pass.Held && passVersions.Observe(PitLayout.Gun,2,ids[3],0,pass.Lifetime)!=caught,
                "park changes the command revision without releasing the caught gun");
            Check(!link[3].GarageExpired(25.8f) && link[3].GarageExpired(25.9f),"first frame timeout independent of telemetry");
            link[3].GarageFrame(6);
            Check(!link[3].GarageExpired(26) && link[3].GarageExpired(26.1f),"complete garage frame extends camera deadline");
            Check(!engineer.GarageExpired(100) && !host.GarageExpired(100),"camera timer is mechanic-only");
            var controls=new byte[18]; controls[0]=controls[1]=8;
            for(int i=2;i<4;i++)
            {
                var command=link[i].GuestCommand(false,controls,new PitFocus((ushort)(i+100),7));
                Check(host.Route(ids[i],command,6,out var action) && action.Focus.Id==100+i && action.Controls[1]==8,
                    "independent mechanic input");
                var input=new PitInputStream(null,ids[i]);
                Check(!new PitInputStream(null,link[i].Partner).Stage(host,action,false) &&
                    !input.Stage(host,action,true),"other mechanic and pause");
                Check(input.Stage(host,action,false) && !input.Stage(host,action,false),"stage exactly once");
                input.NextFrame();
                Check(input.Consume((ushort)(100+i),7) && !input.Consume((ushort)(100+i),7),"execute once");
            }
            race.Stage=CrewStage.Driving; race.Done=1; race.Serviced=true; race.PitTime=16;
            frame=host.Publish(race,6);
            Check(link[2].Receive(ids[0],frame,6) && link[2].State.Serviced && link[2].State.Done==1,"back to track");
            Check(!link[2].GarageExpired(100),"no camera required after service");
            Check(!link[2].MechanicView && !host.GarageOpen,"no second garage after service");
            Check(host.Route(ids[3],link[3].GuestCommand(false,controls,default),6,out var late)
                && !new PitInputStream(null,ids[3]).Stage(host,late,false),"late E after service ignored");
            Check(!host.State.CanCall && host.Route(ids[1],engineer.GuestCommand(true,null,default),6,out _) &&
                !host.Box,"already serviced");
            race.Stage=CrewStage.Finish; race.Lap=RaceLoop.TeamLaps; race.Progress=RaceLoop.TeamLaps*RaceLoop.Length;
            frame=host.Publish(race,6);
            Check(engineer.Receive(ids[0],frame,10) && engineer.State.Stage==CrewStage.Finish,"engineer sees finish");
            // Last valid heartbeat is at t=6 even though its late box request was ignored.
            Check(!host.Expired(26) && host.Expired(26.1f) && link[3].Fresh(7.29f) && !link[3].Fresh(7.3f),"per-peer timeouts");
            seats[0].ResetRun();
            Check(!host.Current && !host.Route(ids[1],call,25,out _),"host reset");
            for(int i=1;i<4;i++) Check(Join(i) && !link[i].Current && !link[i].Receive(ids[0],frame,25),"guest reset");
            return checks;
        }
    }
}
