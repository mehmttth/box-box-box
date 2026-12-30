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
                var weather=driver==2 ? RaceWeather.Changing : RaceWeather.Rain;
                Check(seats[0].SelectWeather(weather),"host sets swap weather");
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
                var wrongMode=(byte[])initial.Clone();
                wrongMode[16]=(byte)((int)(driver==2?RaceWeather.Rain:RaceWeather.Changing)<<4 | (int)race.Stage);
                Check(!pilot.Receive(30,wrongMode,1),"reject wrong weather before transfer state advances");
                var withdrawn=new CrewLink(seats[driver],0,true);
                Check(withdrawn.Receive(30,initial,1),"withdrawal endpoint");
                withdrawn.Transfer.ToggleVote();
                withdrawn.Transfer.ToggleVote();
                Check(!pilot.Receive(ids[1],initial,1) && !pilot.Receive(ids[0],new byte[55],1),"only extended host frame");
                Check(!new CrewLink(seats[driver],0).Receive(ids[0],initial,1),"normal room rejects swap frame");
                Deliver(initial);
                Check(!host.GarageOpen && !pilot.MechanicView && !mech.MechanicView,
                    "swap keeps both mechanics in the voting view until parked");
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
                var nextLap=Emit();
                Deliver(nextLap);
                Check(withdrawn.Receive(30,nextLap,1),"same target lap for withdrawal");
                withdrawn.Transfer.ToggleVote();
                withdrawn.Transfer.ToggleVote();
                withdrawn.Transfer.ToggleVote();
                pilot.Transfer.ToggleVote();
                Check(Send(driver) && swap.Confirm(driver,host.Roles.Ticket,1) &&
                    swap.Confirm(driver,host.Roles.Ticket,1) && !host.Roles.Agreed,"pilot can withdraw");
                Check(swap.Confirm(driver,host.Roles.Ticket,1),"pilot agrees");
                Check(host.Route(ids[1],links[1].GuestCommand(true,null,default),1,out _),"engineer can advise during handoff vote");
                Deliver(Emit());
                uint proposal=host.CallTicket;
                Check(host.AnswerPit(proposal,2,PitReply.BoxThisLap,1),"accept proposal in extended mode");
                var agreed=Emit();
                Deliver(agreed);
                Check(agreed.Length==93 && mech.State.Reply==PitReply.BoxThisLap &&
                    pilot.State.Reply==PitReply.BoxThisLap && host.Roles.Agreed,"answer preserves driver agreement and extended layout");
                var oldCommand=Input(driver);
                var oldRadio=new CrewRadio(seats[0],host);
                var oldVoice=new CrewRadio(seats[other],mech).Uplink(new byte[]{71,1,0,1},1);
                var loop=new RaceLoop(); loop.Start(true); loop.Tick(3);
                Check(!swap.Park(loop,1),"cannot switch on track");
                loop.Cross(2959,2960,5,16);
                race.Stage=CrewStage.Parking; race.Progress=2960;
                Deliver(Emit());
                Check(!host.Box && pilot.State.Reply==PitReply.Pending && host.Roles.Agreed,
                    "entry retires call without losing swap agreement");
                Check(!swap.Park(loop,1),"cannot switch while rolling");
                for(int n=0;n<4;n++) loop.Park(3030,5.35f,0,.1f);
                Check(swap.Park(loop,1) && !swap.Park(loop,1) && !host.Drive(0,1,0,1,out _),"one transfer, former pilot loses drive");
                race.Stage=CrewStage.Service; race.Progress=3030; race.Jobs=2;
                byte[] stopped=Emit();
                Check(withdrawn.Transfer.Vote==host.Roles.Ticket,"same outstanding ticket before withdrawal");
                withdrawn.Transfer.ToggleVote();
                Check(!withdrawn.Receive(30,stopped,1) && withdrawn.LocalRole==driver,"late withdrawal blocks acknowledgment");
                var forged=(byte[])stopped.Clone();
                BitConverter.TryWriteBytes(forged.AsSpan(CrewRaceState.Bytes+4),host.Roles.Ticket+1);
                Check(!pilot.Receive(30,forged,1),"driver checks own ticket");
                Check(!swap.AllReady(1) && swap.Failed(8),"no start without acknowledgements");
                Deliver(stopped);
                Check(!host.AnswerPit(proposal,2,PitReply.StayOut,1) && !pilot.AnswerPit(proposal,2,PitReply.BoxThisLap,1),
                    "neither driver can answer a retired proposal after swapping");
                Check(host.LocalRole==driver && pilot.LocalRole==0 && mech.LocalRole==other &&
                    host.Pilot==30 && pilot.Pilot==30 && mech.Partner==30 && host.Partner==ids[other],"host and roles");
                Check(!host.Route(ids[driver],oldCommand,1,out _) && !Send(driver,DriverTransfer.Gas),"old keys rejected");
                Check(Send(1) && Send(driver) && !swap.AllReady(1) && Send(other) && swap.AllReady(1),"all seats acknowledge");
                Check(!oldRadio.Live(1),"reset prior voice");
                var radio=new CrewRadio(seats[0],host);
                Check(radio.Pair(0,other) && radio.Spatial(0,other) && !radio.Pair(driver,other) &&
                    radio.Pair(driver,1) && !radio.Receive(ids[other],oldVoice,1,out _,out _),"new voice routes");
                Check(!pilot.GarageExpired(22) && mech.GarageExpired(22),"garage watchdog follows role");
                var replica=new PitReplica(30,host.Epoch);
                byte[] world=PitSnapshot.Encode(host.Epoch,1,new[]{new PitObjectState{Id=11,Qw=1,Revision=1,Owner=30}});
                byte[] camera=swap.Camera(other,world);
                Check(swap.Camera(driver,world)==null && !pilot.Transfer.ApplyCamera(replica,30,camera) &&
                    !mech.Transfer.ApplyCamera(replica,ids[driver],camera),"camera only for active mechanic");
                var wrongView=(byte[])camera.Clone(); wrongView[1]=0;
                Check(!mech.Transfer.ApplyCamera(replica,30,wrongView),"old role camera");
                wrongView=(byte[])camera.Clone(); wrongView[3]=(byte)driver;
                Check(!mech.Transfer.ApplyCamera(replica,30,wrongView) &&
                    mech.Transfer.ApplyCamera(replica,30,camera) && !mech.Transfer.ApplyCamera(replica,30,camera),
                    "recipient and replay checks");
                keys[0]=keys[1]=8;
                var tool=mech.GuestCommand(false,keys,new PitFocus(121,1));
                Check(host.Route(ids[other],tool,1,out var action) && action.Sender==ids[other] &&
                    new PitInputStream(null,ids[other]).Stage(host,action,false),"remaining remote mechanic owns tools");
                GunPass pass=default;
                int localHand=host.Roles.First==0?1:2;
                pass.Release(localHand,true,1);
                var stream=new PitInputStream(null,ids[other]);
                var versions=new PitVersions();
                uint revision=versions.Observe(PitLayout.Gun,1,0,PitLayout.GunFlying,pass.Lifetime);
                var airborne=new PitObjectState { Id=PitLayout.Gun, Qw=1, Revision=revision,
                    Flags=PitFocus.Highlight|PitLayout.GunFlying };
                var delivery=swap.Camera(other,PitSnapshot.Encode(host.Epoch,2,new[]{airborne}));
                Check(mech.Transfer.ApplyCamera(replica,30,delivery) && PitFocus.From(replica).Matches(PitLayout.Gun,revision),
                    "swapped recipient sees current flight");
                var press=mech.GuestCommand(false,keys,PitFocus.From(replica));
                Check(!host.Route(ids[driver],press,1,out _) && host.Route(ids[other],press,1,out var take) &&
                    stream.Stage(host,take,false),"new pilot cannot claim remaining mechanic catch");
                stream.NextFrame();
                Check(stream.Consume(PitLayout.Gun,revision) && !pass.TryClaim(localHand,1.2f,true,true) &&
                    pass.TryClaim(3-localHand,1.2f,true,GunPass.Incoming(4,2,36,12,4.5f,true)),
                    "physical hand identity follows role transfer");
                var delayed=Input(other);
                race.Stage=CrewStage.Driving; race.Serviced=true; race.Done=2;
                var driving=Emit();
                Check(!withdrawn.Receive(30,driving,1),"no skipped parked handshake");
                var broken=(byte[])driving.Clone();
                BitConverter.TryWriteBytes(broken.AsSpan(CrewRaceState.Bytes+12),float.NaN);
                Check(!pilot.Receive(30,broken,1) && !pilot.Receive(30,stopped,1),"reject invalid view and replay");
                Deliver(driving);
                Check(pilot.State.Wet && pilot.State.Weather==weather && mech.State.Weather==weather &&
                    host.State.Weather==weather,"new pilot inherits weather across park and restart");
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
                Check(Send(driver,DriverTransfer.Inactive) && !swap.Driving(1,out _,out _) &&
                    Send(driver,DriverTransfer.Gas) && !swap.Driving(1,out _,out _) &&
                    Send(driver) && swap.Driving(1,out _,out _),"focus recovery requires neutral");
                Check(!swap.Driving(1.26f,out _,out _) && !Send(driver,DriverTransfer.Finish),"stale input and premature finish");
                race.Stage=CrewStage.Finish; race.Progress=16000; race.Lap=10;
                Deliver(Emit());
                Check(!Send(driver,DriverTransfer.Gas) && Send(driver,DriverTransfer.Finish) &&
                    swap.FinishRequested && !swap.Driving(1,out _,out _),"finish acknowledged");
                Check(host.Interrupt(ids[driver]) && swap.Failed(1) && !Send(driver),"broken route fails closed");
                seats[0].ResetRun();
                Check(!host.Current && !swap.AllReady(1),"retired race");
            }
            // Repeat an opt-in race without swapping, including both camera
            // recipients, then verify the ordinary non-extended crew path.
            foreach(int scenario in new[]{0,1,2})
            {
                bool swap=scenario!=0;
                ulong[] ids={101,102,103,104};
                var seats=Array.ConvertAll(ids,id=>new CrewSeats(101,id));
                bool Poll() => seats[0].Poll(ids,id=>seats[(int)id-101].LocalData,null);
                bool Join(int i) => seats[i].Poll(ids,null,seats[0].Roster);
                Check(Poll(),"fresh room");
                for(int i=1;i<4;i++) if(!Join(i) || !seats[i].ToggleReady()) throw new InvalidOperationException();
                Check(Poll() && seats[0].Start(),"fresh start");
                var peers=new CrewLink[4];
                for(int i=0;i<4;i++)
                {
                    if(i!=0 && !Join(i)) throw new InvalidOperationException();
                    peers[i]=new CrewLink(seats[i],0,swap);
                }
                var owner=peers[0];
                var state=new CrewRaceState{Stage=CrewStage.Driving,Position=1,Lap=1};
                void Sync()
                {
                    var bytes=owner.Publish(state,1);
                    for(int i=1;i<4;i++)
                    {
                        if(!peers[i].Receive(101,bytes,1) ||
                            !owner.Route(ids[i],peers[i].GuestCommand(true,new byte[18],default),1,out _))
                            throw new InvalidOperationException("default role sync");
                    }
                }
                Sync();
                Check(owner.Box && owner.Drive(0,1,0,1,out _),"ordinary box call");
                if(swap) peers[2].Transfer.ToggleVote();
                Sync();
                if(scenario==2)
                {
                    Check(owner.Transfer.Confirm(2,owner.Roles.Ticket,1) && owner.Roles.Agreed,"agreement before entry");
                    peers[2].Transfer.ToggleVote();
                    var withdrawal=peers[2].GuestCommand(false,new byte[18],default);
                    // The driver crosses the line before the cancellation reaches the host.
                    state.Stage=CrewStage.Parking; state.Progress=1360;
                    owner.Publish(state,1);
                    Check(owner.Route(103,withdrawal,1,out _) && owner.Roles.Candidate==0 &&
                        !owner.Roles.Agreed && owner.Roles.Ticket==0,"withdrawal received in pit lane cancels agreement");
                    peers[3].Transfer.ToggleVote();
                    Check(owner.Route(104,peers[3].GuestCommand(false,new byte[18],default),1,out _) &&
                        owner.Roles.Candidate==0,"late replacement cannot start a handoff in pit lane");
                }
                state.Stage=CrewStage.Parking; state.Progress=1360; Sync();
                var stop=new RaceLoop();
                stop.Start(true); stop.Tick(3); stop.Cross(1359,1360,5,16);
                for(int k=0;k<4;k++) stop.Park(1430,5,0,.1f);
                Check(owner.Transfer?.Park(stop,1)!=true && !owner.Box,"no agreement no transfer");
                state.Stage=CrewStage.Service; state.Progress=1430; Sync();
                Check(peers[2].Partner==104 && peers[3].Partner==103 && owner.LocalRole==0,"unchanged partners");
                if(swap)
                {
                    byte[] snap=PitSnapshot.Encode(owner.Epoch,1,new[]{new PitObjectState{Id=11,Qw=1,Revision=1}});
                    for(int i=2;i<=3;i++)
                    {
                        var replica=new PitReplica(101,owner.Epoch);
                        Check(!peers[i].Transfer.ApplyCamera(replica,101,owner.Transfer.Camera(5-i,snap)) &&
                            peers[i].Transfer.ApplyCamera(replica,101,owner.Transfer.Camera(i,snap)),"two views");
                    }
                }
                state.Stage=CrewStage.Driving; state.Serviced=true; Sync();
                Check(owner.Drive(0,1,0,1,out var drive) && drive.Sender==101 && !owner.Box,"host retains control");
            }
            return checks;
        }
    }
}
