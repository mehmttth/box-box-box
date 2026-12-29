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
            var race=new CrewRaceState{Stage=CrewStage.Driving,Lap=1,Position=2,Progress=920,Heat=85,Fuel=61};
            var frame=host.Publish(race,2);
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
            Check(link[2].Receive(ids[0],host.Publish(race,4.49f),4.49f) && link[2].State.Box,
                "short engineer jitter preserves the call");
            Check(link[2].Receive(ids[0],host.Publish(race,4.5f),4.5f) && !link[2].State.Box &&
                !host.Box && !host.Expired(4.5f),"silent engineer expires the call before room timeout");
            Check(!host.Route(ids[1],call,4.5f,out _) && !host.Box,"stale call cannot reopen box");
            Check(host.Route(ids[1],engineer.GuestCommand(true,null,default),4.6f,out _) &&
                link[2].Receive(ids[0],host.Publish(race,4.6f),4.6f) && link[2].State.Box,
                "new engineer packet restores current request");
            race.Stage=CrewStage.Parking;
            frame=host.Publish(race,4.7f);
            Check(!host.Box && engineer.Receive(ids[0],frame,4.7f) && !engineer.State.CanCall,"parking closes engineer call");
            Check(host.Route(ids[1],engineer.GuestCommand(true,null,default),4.7f,out _) && !host.Box,
                "old call during parking cannot rearm");
            race.Stage=CrewStage.Service; race.Jobs=1;
            frame=host.Publish(race,5);
            Check(!host.Box && link[2].Receive(ids[0],frame,5) && link[3].Receive(ids[0],frame,5),"service transfer");
            Check(!link[3].GarageExpired(25) && link[3].GarageExpired(25.1f),"first frame timeout independent of telemetry");
            link[3].GarageFrame(5.5f);
            Check(!link[3].GarageExpired(25.1f) && link[3].GarageExpired(26),"complete garage frame extends camera deadline");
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
            Check(host.Route(ids[3],link[3].GuestCommand(false,controls,default),6,out var late)
                && !new PitInputStream(null,ids[3]).Stage(host,late,false),"late E after service ignored");
            Check(!host.State.CanCall && host.Route(ids[1],engineer.GuestCommand(true,null,default),6,out _) &&
                !host.Box,"already serviced");
            race.Stage=CrewStage.Finish; race.Lap=RaceLoop.TeamLaps; race.Progress=RaceLoop.TeamLaps*RaceLoop.Length;
            frame=host.Publish(race,6);
            Check(engineer.Receive(ids[0],frame,6) && engineer.State.Stage==CrewStage.Finish,"engineer sees finish");
            // Last valid heartbeat is at t=6 even though its late box request was ignored.
            Check(!host.Expired(26) && host.Expired(26.1f) && !link[3].Fresh(7),"per-peer timeouts");
            seats[0].ResetRun();
            Check(!host.Current && !host.Route(ids[1],call,25,out _),"host reset");
            for(int i=1;i<4;i++) Check(Join(i) && !link[i].Current && !link[i].Receive(ids[0],frame,25),"guest reset");
            return checks;
        }
    }
}
