using System;

namespace BoxBoxBox
{
    // Four linked production endpoints. Only Steam delivery and physical input
    // are replaced. No duplicate proposal model and no Unity dependencies.
    public static class DriverHandoffChecks
    {
        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string message)
            {
                if(!ok) throw new InvalidOperationException(message);
                ++checks;
            }
            foreach(int driver in new[]{2,3})
            {
                int other=5-driver;
                ulong[] ids={30,31,32,33};
                var seats=Array.ConvertAll(ids,id=>new CrewSeats(30,id));
                bool Poll() => seats[0].Poll(ids,id=>seats[(int)id-30].LocalData,null);
                bool Join(int i) => seats[i].Poll(ids,null,seats[0].Roster);
                Check(Poll(),"membership");
                for(int i=1;i<4;i++) Check(Join(i) && seats[i].ToggleReady(),"ready");
                Check(Poll() && seats[0].Start(),"start");
                var links=new CrewLink[4];
                for(int i=0;i<4;i++)
                {
                    if(i>0 && !Join(i)) throw new InvalidOperationException();
                    links[i]=new CrewLink(seats[i],0,true);
                }
                var host=links[0]; var pilot=links[driver]; var mech=links[other];
                var swap=host.Transfer;
                var keys=new byte[18];
                byte[] Input(int i,byte mask=0) => links[i].GuestCommand(false,keys,default,mask);
                bool Send(int i,byte mask=0) => host.Route(ids[i],Input(i,mask),1,out _);
                var race=new CrewRaceState{Lap=1,Position=2,Progress=1100,Stage=CrewStage.Driving};
                var view=new DriverFrame{Side=5,Steering=-.7f,Impact=.5f,LaneA=-3,LaneB=1,LaneC=3,WaitingBots=2};
                byte[] Emit() => host.Publish(race,1,view);
                void Deliver(byte[] frame)
                {
                    for(int i=1;i<4;i++)
                        if(!links[i].Receive(ids[0],frame,1)) throw new InvalidOperationException("state "+i);
                }
                Check(Send(1) && Send(2) && Send(3),"pulses");
                var initial=Emit();
                Check(!pilot.Receive(ids[1],initial,1) && !pilot.Receive(ids[0],new byte[55],1),"only extended host frame");
                Check(!new CrewLink(seats[driver],0).Receive(ids[0],initial,1),"normal room rejects swap frame");
                Deliver(initial);
                Check(host.Drive(0,1,0,1,out _),"owner drives");
                links[1].Transfer.ToggleVote();
                Check(links[1].Transfer.Vote==0 && Send(1) && host.Roles.Candidate==0,"engineer excluded");
                pilot.Transfer.ToggleVote();
                var volunteer=Input(driver);
                Check(!host.Route(ids[other],volunteer,1,out _) && host.Route(ids[driver],volunteer,1,out _) &&
                    !host.Route(ids[driver],volunteer,1,out _),"authenticated vote once");
                mech.Transfer.ToggleVote();
                Check(Send(other) && host.Roles.Candidate==driver,"first volunteer wins");
                mech.Transfer.ToggleVote();
                uint first=host.Roles.Ticket;
                Check(!swap.Confirm(other,first,1) && !swap.Confirm(driver,first+1,1) &&
                    !swap.Confirm(driver,first,3) && !pilot.Transfer.Confirm(driver,first,1),"exact fresh host acceptance");
                Check(swap.Confirm(driver,first,1) && host.Roles.Driver==0,"no early transfer");
                pilot.Transfer.ToggleVote();
                Check(Send(driver) && host.Roles.Candidate==0 && !swap.Confirm(driver,first,1),"withdrawal");
                pilot.Transfer.ToggleVote();
                Check(Send(driver) && swap.Confirm(driver,host.Roles.Ticket,1),"new agreement");
                race.Progress=1390;
                Deliver(Emit());
                Check(host.Roles.Candidate==0 && pilot.Transfer.Vote==0,"missed entry clears agreement");
                race.Progress=2900; race.Lap=2;
                Deliver(Emit());
                pilot.Transfer.ToggleVote();
                Check(Send(driver) && swap.Confirm(driver,host.Roles.Ticket,1) &&
                    swap.Confirm(driver,host.Roles.Ticket,1) && !host.Roles.Agreed,"pilot can withdraw");
                Check(swap.Confirm(driver,host.Roles.Ticket,1),"pilot agrees");
                var oldCommand=Input(driver);
                var oldRadio=new CrewRadio(seats[0],host);
                var oldVoice=new CrewRadio(seats[other],mech).Uplink(new byte[]{71,1,0,1},1);
                var loop=new RaceLoop(); loop.Start(true); loop.Tick(3);
                Check(!swap.Park(loop,1),"cannot switch on track");
                loop.Cross(2959,2960,5,16);
                race.Stage=CrewStage.Parking; race.Progress=2960;
                Deliver(Emit());
                Check(!swap.Park(loop,1),"cannot switch while rolling");
                for(int n=0;n<4;n++) loop.Park(3030,5.35f,0,.1f);
                Check(swap.Park(loop,1) && !swap.Park(loop,1) && !host.Drive(0,1,0,1,out _),"one transfer, former pilot loses drive");
                race.Stage=CrewStage.Service; race.Progress=3030; race.Jobs=2;
                byte[] stopped=Emit();
                Check(!swap.AllReady(1) && swap.Failed(8),"no start without acknowledgements");
                Deliver(stopped);
                Check(host.LocalRole==driver && pilot.LocalRole==0 && mech.LocalRole==other &&
                    host.Pilot==30 && pilot.Pilot==30 && mech.Partner==30 && host.Partner==ids[other],"host and roles");
                Check(!host.Route(ids[driver],oldCommand,1,out _) && !Send(driver,DriverTransfer.Gas),"old keys rejected");
                Check(Send(1) && Send(driver) && !swap.AllReady(1) && Send(other) && swap.AllReady(1),"all seats acknowledge");
                Check(!oldRadio.Live(1),"reset prior voice");
                var radio=new CrewRadio(seats[0],host);
                Check(radio.Pair(0,other) && radio.Spatial(0,other) && !radio.Pair(driver,other) &&
                    radio.Pair(driver,1) && !radio.Receive(ids[other],oldVoice,1,out _,out _),"new voice routes");
                Check(!pilot.GarageExpired(22) && mech.GarageExpired(22),"garage watchdog follows role");
                keys[0]=keys[1]=8;
                var tool=mech.GuestCommand(false,keys,new PitFocus(121,1));
                Check(host.Route(ids[other],tool,1,out var action) && action.Sender==ids[other] &&
                    new PitInputStream(null,ids[other]).Stage(host,action,false),"remaining remote mechanic owns tools");
                var delayed=Input(other);
                race.Stage=CrewStage.Driving; race.Serviced=true; race.Done=2;
                var driving=Emit();
                var broken=(byte[])driving.Clone();
                BitConverter.TryWriteBytes(broken.AsSpan(CrewRaceState.Bytes+12),float.NaN);
                Check(!pilot.Receive(30,broken,1) && !pilot.Receive(30,stopped,1),"reject invalid view and replay");
                Deliver(driving);
                Check(pilot.Roles.Steering==-.7f && pilot.Roles.Side==5 && pilot.Roles.WaitingBots==2 &&
                    pilot.Roles.LaneA==-3 && pilot.Roles.LaneC==3,"cockpit snapshot");
                Check(!host.Route(ids[other],delayed,1,out _) && !swap.Driving(1,out _,out _),"late garage keys");
                Check(Send(1) && Send(other) && Send(driver,DriverTransfer.Gas) &&
                    !swap.Driving(1,out _,out _),"neutral required");
                var neutral=Input(driver);
                Check(!host.Route(ids[other],neutral,1,out _) && host.Route(ids[driver],neutral,1,out _) &&
                    !host.Route(ids[driver],neutral,1,out _),"driver sequence");
                Check(Send(driver,DriverTransfer.Left|DriverTransfer.Gas) &&
                    swap.Driving(1,out var drive,out bool hand) && drive.Sender==ids[driver] &&
                    drive.Steer==-1 && drive.Throttle==1 && !hand,"remote drive");
                Check(Send(driver,DriverTransfer.Brake|DriverTransfer.Hand) &&
                    swap.Driving(1,out drive,out hand) && drive.Brake==1 && hand,"remote brake");
                Check(!swap.Driving(1.26f,out _,out _) && !Send(driver,DriverTransfer.Finish),"stale input and premature finish");
                race.Stage=CrewStage.Finish; race.Progress=16000; race.Lap=10;
                Deliver(Emit());
                Check(!Send(driver,DriverTransfer.Gas) && Send(driver,DriverTransfer.Finish) &&
                    swap.FinishRequested && !swap.Driving(1,out _,out _),"finish acknowledged");
                Check(host.Interrupt(ids[driver]) && swap.Failed(1) && !Send(driver),"broken route fails closed");
                seats[0].ResetRun();
                Check(!host.Current && !swap.AllReady(1),"retired race");
            }
            return checks;
        }
    }
}
