#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoxBoxBox
{
    public sealed partial class SteamPit
    {
        CrewLink run;
        PilotRace pilot;
        readonly CrewDashboard dashboard=new();
        Font dashboardFont;
        float nextTelemetry,nextPulse;
        bool requested, crewService;
        int crewJobs;
        float crewSeconds;
        readonly PitStateFeed[] feeds=new PitStateFeed[2];
        RenderTexture parkedEye;
        readonly byte[] idleKeys=new byte[18];

        partial void UpdateCrewRun()
        {
            if(run!=null && !run.Current) StopCrewRun();
            if(!Playing) return;
            if(run==null)
            {
                run=new CrewLink(Crew,Now);
                BeginCrewRadio();
                dashboardFont=FindAnyObjectByType<PitHUD>()?.fontBlack;
                nextTelemetry=nextPulse=nextInput=0;
                previous=crewJobs=0;
                turn=Vector2.zero;
                crewSeconds=0;
                requested=false;
                PitStopSession.I.ViewingGuestStream=!hosting;
                if(run.Slot>=2) replica=new PitReplica(run.Pilot,run.Epoch);
                Tell("Takım bağlanıyor");
            }
            if(hosting)
            {
                ReadCrewPackets(CrewLink.Controls);
                if(run.Expired(Now)) { ReturnToRoom("Bir oyuncudan veri alınamadı"); return; }
                if(!run.Connected) return;
                if(!pilot)
                {
                    pilot=GetComponent<PilotRace>();
                    pilot.Begin(RaceWeather.Dry,new Color(1,.42f,.075f),StartTeamService,
                        finished=>ReturnToRoom(finished?"Yarış tamamlandı":"Pilot yarıştan ayrıldı"),run);
                }
                if(crewService)
                {
                    if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                    { ReturnToRoom("Pilot servisi iptal etti"); return; }
                    var s=PitStopSession.I;
                    if(s.Phase==SessionPhase.Results && s.JobsDone==crewJobs)
                    {
                        crewSeconds=s.SeriesTime;
                        StopTeamService();
                        GameInput.LockCursor(true);
                        pilot.ResumeAfterService(crewSeconds);
                    }
                }
                if(Now>=nextTelemetry || run.State.Stage!=pilot.Stage) SendTelemetry();
            }
            else
            {
                ReadCrewPackets(CrewLink.Telemetry);
                if(run.Slot>=2) ReadCrewPackets(CrewLink.Garage);
                if(run.GarageExpired(Now)) { Leave(); Tell("Garaj verisi kesildi • Odaya yeniden katıl"); return; }
                if(run.Expired(Now)) { Leave(); Tell("Pilot bağlantısı kesildi • Yeniden katıl"); return; }
                SendSeatInput();
            }
        }

        void SendTelemetry()
        {
            var s=PitStopSession.I;
            int done=crewService && s.car.Plan!=null ? s.car.Plan.Completed(s.car) : crewService?0:crewJobs;
            var state=pilot.Telemetry(crewJobs,done,crewService?s.PitTime:crewSeconds);
            bool transition=run.State.Sequence==0 || run.State.Stage!=state.Stage;
            var bytes=run.Publish(state);
            for(int i=1;i<4;i++) SendCrew(Crew.Member(i),CrewLink.Telemetry,bytes,transition);
            nextTelemetry=Now+.1f;
        }

        void SendSeatInput()
        {
            bool engineer=run.Slot==1;
            bool driving=run.Fresh(Now) && run.State.CanCall;
            if(!driving) requested=false;
            bool call=engineer && driving && !covered && Application.isFocused &&
                Keyboard.current?.bKey.wasPressedThisFrame==true;
            if(call) requested=!requested;
            bool service=!engineer && run.State.Stage==CrewStage.Service && run.Fresh(Now);
            if(!service && !call && Now<nextPulse) return;
            byte[] controls=service ? ReadControls(Local) : idleKeys;
            if(controls==null) return;
            var bytes=run.GuestCommand(requested,controls,service?PitFocus.From(replica):default);
            if(SendCrew(run.Pilot,CrewLink.Controls,bytes,true))
            {
                previous=controls[0];
                turn=Vector2.zero;
                nextPulse=Now+.25f;
            }
        }

        bool SendCrew(ulong recipient,int channel,byte[] bytes,bool reliable)
        {
            if(bytes==null || run==null || !run.Current || recipient==0 || recipient==localId) return false;
            var destination=new SteamNetworkingIdentity();
            destination.SetSteamID(new CSteamID(recipient));
            int flags=(reliable?Constants.k_nSteamNetworkingSend_ReliableNoNagle:
                Constants.k_nSteamNetworkingSend_UnreliableNoNagle)|Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession;
            var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            try
            {
                return SteamNetworkingMessages.SendMessageToUser(ref destination,pin.AddrOfPinnedObject(),
                    (uint)bytes.Length,flags,channel)==EResult.k_EResultOK;
            }
            finally { pin.Free(); }
        }

        void ReadCrewPackets(int channel)
        {
            int count=SteamNetworkingMessages.ReceiveMessagesOnChannel(channel,inbox,inbox.Length);
            for(int i=0;i<count;i++)
            {
                try
                {
                    var msg=SteamNetworkingMessage_t.FromIntPtr(inbox[i]);
                    ulong sender=msg.m_identityPeer.GetSteamID().m_SteamID;
                    if(!hosting && sender!=run.Pilot) continue;
                    if(hosting && sender!=Crew.Member(1) && sender!=Crew.Member(2) && sender!=Crew.Member(3)) continue;
                    int size=msg.m_cbSize;
                    if(channel==CrewLink.Controls ? (size!=17 && size!=PitCommand.Size) :
                        channel==CrewLink.Telemetry ? size!=CrewRaceState.Bytes : size<17 || size>PitSnapshot.MaxBytes) continue;
                    var bytes=new byte[size];
                    Marshal.Copy(msg.m_pData,bytes,0,size);
                    if(channel==CrewLink.Controls)
                    {
                        if(run.Route(sender,bytes,Now,out var action) && crewService && action.Slot>=2)
                            feeds[action.Slot-2].Feed(run,action);
                    }
                    else if(channel==CrewLink.Telemetry) run.Receive(sender,bytes,Now);
                    else if(replica.Apply(sender,bytes))
                    {
                        complete=PitLayout.Complete(replica,run.Partner,localId);
                        if(complete) { lastState=Now; run.GarageFrame(lastState); }
                    }
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
        }

        // Only the pilot's process owns service physics. Lend the existing
        // primary and secondary mechanic controllers to slots 2 and 3.
        void StartTeamService(ServicePlan plan)
        {
            var s=PitStopSession.I;
            crewJobs=plan.Jobs;
            crewService=true;
            GameInput.I.Flush();
            GameInput.I.Remote=true;
            GameInput.I.Blocked=false;
            GetComponent<PitMenu>().LeaveShowcase();
            s.StartPractice(plan,1);
            rig=GetComponent<CoopRig>();
            parkedEye=new RenderTexture(16,16,0);
            rig.Connect(parkedEye);
            s.Guest.cam.cam.enabled=false;
            for(int i=0;i<2;i++)
            {
                ulong id=Crew.Member(i+2),other=Crew.Member(3-i);
                feeds[i]=gameObject.AddComponent<PitStateFeed>();
                feeds[i].BindMechanic(s,run,i==0,other,id,data=>SendCrew(id,CrewLink.Garage,data,false));
            }
            nextTelemetry=0;
        }

        void StopTeamService()
        {
            if(!crewService) return;
            crewService=false;
            for(int i=0;i<feeds.Length;i++)
            {
                if(feeds[i]) { feeds[i].Unbind(); Destroy(feeds[i]); }
                feeds[i]=null;
            }
            var s=PitStopSession.I;
            if(s && s.Guest) s.Guest.cam.cam.enabled=true;
            if(rig) rig.Disconnect();
            if(parkedEye) { parkedEye.Release(); Destroy(parkedEye); parkedEye=null; }
            if(GameInput.I)
            {
                GameInput.I.Flush();
                GameInput.I.Remote=false;
                GameInput.I.Blocked=true;
            }
            if(s) s.SetPaused(true);
        }

        void PresentCrew()
        {
            if(run==null || run.Slot<2) return;
            bool display=run.Current && run.Fresh(Now) && run.State.Stage==CrewStage.Service;
            if(PitLayout.CanPresent(display,viewFailed,complete,Now-lastState))
            {
                try
                {
                    localView??=new PitLocalView(PitStopSession.I);
                    localView.Present(replica);
                }
                catch(Exception e)
                {
                    localView?.Dispose(); localView=null; viewFailed=true;
                    Debug.LogWarning("Crew camera unavailable: "+e.Message);
                    Leave(); Tell("Mekaniker kamerası açılamadı • Yeniden katıl"); return;
                }
            }
            else localView?.Suspend();
            if(GameInput.I) GameInput.I.Blocked=!Local;
        }

        void DrawCrew()
        {
            if(run==null || !run.Current || (hosting && pilot && pilot.Active)) return;
            if(Local)
            {
                DrawLocalStatus();
                if(Keyboard.current?.f9Key.isPressed==true) DrawReplica();
            }
            else
            {
                dashboard.Draw(dashboardFont,run.Slot,run.Fresh(Now) && run.State.Sequence!=0,run.State,requested);
                if(run.Slot>=2 && run.State.Stage==CrewStage.Service)
                    GUI.Box(new Rect(Screen.width*.5f-180,12,360,34),"Garaj görüntüsü bekleniyor…");
            }
        }

        void ReturnToRoom(string reason)
        {
            if(!hosting || Crew==null) return;
            Crew.ResetRun();
            StopCrewRun();
            PublishCrew();
            Tell(reason);
        }

        partial void StopCrewRun()
        {
            if(run==null) return;
            EndCrewRadio();
            StopTeamService();
            if(pilot) pilot.Cancel();
            pilot=null;
            localView?.Dispose(); localView=null;
            replica=null;
            complete=viewFailed=false;
            lastState=0;
            var s=PitStopSession.I;
            if(s)
            {
                s.ViewingGuestStream=false;
                if(hosting && crewJobs!=0 && GameInput.I) s.StartPractice(null,0);
                s.SetPaused(true);
            }
            if(GameInput.I) GameInput.I.Blocked=true;
            run=null;
        }
    }
}
#endif
