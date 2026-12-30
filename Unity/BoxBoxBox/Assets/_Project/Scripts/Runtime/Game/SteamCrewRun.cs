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
        bool requested, crewGarage, crewService;
        int crewJobs;
        float crewSeconds;
        readonly PitStateFeed[] feeds=new PitStateFeed[2];
        RenderTexture parkedEye;
        readonly byte[] idleKeys=new byte[18];
        ServicePlan parkedPlan;
        bool RemoteCockpit => !hosting && run!=null && run.LocalRole==0 && run.Roles.Phase>=2 && run.Fresh(Now);
        bool CrewKeys => !covered && Application.isFocused && Keyboard.current!=null;

        partial void UpdateCrewRun()
        {
            if(run!=null && !run.Current) StopCrewRun();
            if(!Playing) return;
            if(run==null)
            {
                run=new CrewLink(Crew,Now,SwapMode);
                BeginCrewRadio();
                dashboardFont=FindAnyObjectByType<PitHUD>()?.fontBlack;
                nextTelemetry=nextPulse=nextInput=0;
                previous=crewJobs=0;
                throwGate=default;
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
                if(run.Transfer?.Failed(Now)==true)
                { ReturnToRoom("Pilot devri kesildi • Takım güvenli şekilde durdu"); return; }
                if(run.Expired(Now)) { ReturnToRoom("Bir oyuncudan veri alınamadı"); return; }
                if(!run.Connected) return;
                if(!pilot)
                {
                    pilot=GetComponent<PilotRace>();
                    pilot.Begin(run.Weather,new Color(1,.42f,.075f),StartTeamService,
                        finished=>ReturnToRoom(finished?"Yarış tamamlandı":"Pilot yarıştan ayrıldı"),run);
                }
                if(!crewGarage && run.Preparing && pilot.Stage==CrewStage.Driving && crewJobs==0)
                {
                    try { OpenTeamGarage(null); }
                    catch(Exception e)
                    {
                        Debug.LogWarning("Crew preparation unavailable: "+e.Message);
                        ReturnToRoom("Hazırlık garajı açılamadı"); return;
                    }
                }
                if(SwapMode && CrewKeys && Keyboard.current.yKey.wasPressedThisFrame)
                    pilot.ConfirmShownTransfer(Now);
                bool reading=CrewKeys && Keyboard.current.tabKey.isPressed;
                pilot.SetPitNote(reading);
                if(reading && run.Box)
                {
                    var k=Keyboard.current;
                    bool accept=k.bKey.wasPressedThisFrame, defer=k.enterKey.wasPressedThisFrame;
                    if(accept!=defer && pilot.AnswerShownCall(accept?PitReply.BoxThisLap:PitReply.StayOut,Now))
                        nextTelemetry=0;
                }
                if(parkedPlan!=null)
                {
                    if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                    { ReturnToRoom("Pilot devri iptal edildi"); return; }
                    if(run.Transfer.AllReady(Now))
                    {
                        var plan=parkedPlan;
                        parkedPlan=null;
                        try { OpenTeamGarage(plan); }
                        catch(Exception e)
                        {
                            Debug.LogWarning("Crew handoff garage unavailable: "+e.Message);
                            ReturnToRoom("Devir sonrası garaj açılamadı"); return;
                        }
                    }
                }
                if(crewService)
                {
                    if(run.Roles.Driver!=0) GameInput.I.Blocked=!CrewKeys;
                    if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                    { ReturnToRoom("Ev sahibi servisi iptal etti"); return; }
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
                if(run.Transfer?.Failed(Now)==true) { Leave(); Tell("Devir bağlantısı kesildi"); return; }
                if(run.LocalRole==0)
                {
                    try
                    {
                        if(!pilot)
                        {
                            localView?.Dispose(); localView=null;
                            replica=null; complete=false;
                            pilot=GetComponent<PilotRace>();
                            pilot.PrepareRemote(run);
                            GameInput.I.Blocked=true;
                            nextPulse=0;
                        }
                        pilot.PresentRemote(RemoteCockpit);
                    }
                    catch(Exception e)
                    {
                        Debug.LogWarning("Remote cockpit unavailable: "+e.Message);
                        Leave(); Tell("Pilot kokpiti açılamadı"); return;
                    }
                }
                else if(run.LocalRole>=2) ReadCrewPackets(CrewLink.Garage);
                if(run.GarageExpired(Now)) { Leave(); Tell("Garaj verisi kesildi • Odaya yeniden katıl"); return; }
                if(run.Expired(Now)) { Leave(); Tell("Pilot bağlantısı kesildi • Yeniden katıl"); return; }
                SendSeatInput();
            }
        }

        void SendTelemetry()
        {
            var s=PitStopSession.I;
            int done=crewService && s.car.Plan!=null ? s.car.Plan.Completed(s.car) : crewService || parkedPlan!=null?0:crewJobs;
            var state=pilot.Telemetry(crewJobs,done,crewService?s.PitTime:crewSeconds);
            state.Paused=parkedPlan!=null;
            bool transition=run.State.Sequence==0 || run.State.Stage!=state.Stage || run.State.Paused!=state.Paused;
            var previousState=run.State;
            var bytes=run.Publish(state,Now,SwapMode?pilot.View:default);
            transition|=previousState.Box!=run.State.Box || previousState.Reply!=run.State.Reply ||
                run.State.ChangeFrom(previousState)!=null;
            for(int i=1;i<4;i++) SendCrew(Crew.Member(i),CrewLink.Telemetry,bytes,transition);
            nextTelemetry=Now+(run.Roles.Phase==2?1f/30:.1f);
        }

        void SendSeatInput()
        {
            bool engineer=run.Slot==1;
            bool driving=run.Fresh(Now) && run.State.CanCall;
            if(SwapMode && run.LocalRole>=2 && CrewKeys && driving && Keyboard.current.hKey.wasPressedThisFrame)
            {
                run.Transfer.ToggleVote();
                nextPulse=0;
            }
            if(!driving) requested=false;
            bool call=engineer && driving && !covered && Application.isFocused &&
                Keyboard.current?.bKey.wasPressedThisFrame==true;
            if(call) requested=!requested;
            bool service=run.MechanicView && !run.State.Paused && run.Fresh(Now);
            bool driver=run.LocalRole==0;
            byte buttons=driver ? DriverKeys() : (byte)0;
            bool cancelCharge=!service && run.LocalRole>=2 && (previous & RemoteThrowGate.Throw)!=0;
            if(!service && !cancelCharge && !call && buttons!=DriverTransfer.Finish && Now<nextPulse) return;
            byte[] controls=service || cancelCharge ? ReadControls(service && Local) : idleKeys;
            if(controls==null) return;
            var bytes=run.GuestCommand(requested,controls,service?PitFocus.From(replica):default,buttons);
            bool wheel=driver && run.Roles.Phase==2;
            if(SendCrew(run.Pilot,CrewLink.Controls,bytes,!wheel))
            {
                previous=controls[0];
                turn=Vector2.zero;
                nextPulse=Now+(wheel?1f/40:.25f);
            }
        }

        byte DriverKeys()
        {
            var k=Keyboard.current;
            if(run.Roles.Phase==3)
                return CrewKeys && k.enterKey.wasPressedThisFrame?DriverTransfer.Finish:(byte)0;
            if(run.Roles.Phase!=2) return 0;
            if(!CrewKeys || !RemoteCockpit) return DriverTransfer.Inactive;
            return (byte)((k.aKey.isPressed || k.leftArrowKey.isPressed?DriverTransfer.Left:0) |
                (k.dKey.isPressed || k.rightArrowKey.isPressed?DriverTransfer.Right:0) |
                (k.wKey.isPressed || k.upArrowKey.isPressed?DriverTransfer.Gas:0) |
                (k.sKey.isPressed || k.downArrowKey.isPressed?DriverTransfer.Brake:0) |
                (k.spaceKey.isPressed?DriverTransfer.Hand:0));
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
                    if(channel==CrewLink.Controls ? (SwapMode?size!=DriverTransfer.Short && size!=DriverTransfer.Long:
                        size!=17 && size!=PitCommand.Size) :
                        channel==CrewLink.Telemetry ? size!=(SwapMode?DriverFrame.Bytes:CrewRaceState.Bytes) :
                        size<17 || size>PitSnapshot.MaxBytes+(SwapMode?DriverTransfer.GarageHead:0)) continue;
                    var bytes=new byte[size];
                    Marshal.Copy(msg.m_pData,bytes,0,size);
                    if(channel==CrewLink.Controls)
                    {
                        if(run.Route(sender,bytes,Now,out var action) && crewGarage && action.Role==PitRole.Mechanic)
                            feeds[action.Slot-2]?.Feed(run,action);
                    }
                    else if(channel==CrewLink.Telemetry)
                    {
                        byte old=run.Roles.Phase;
                        if(run.Receive(sender,bytes,Now) && old!=run.Roles.Phase)
                        {
                            nextInput=nextPulse=0;
                            previous=0; turn=Vector2.zero;
                            throwGate=default;
                            GameInput.I.Flush();
                        }
                    }
                    else if(run.MechanicView && (SwapMode?
                        run.Transfer.ApplyCamera(replica,sender,bytes):replica.Apply(sender,bytes)))
                    {
                        complete=PitLayout.Complete(replica,run.Partner,localId);
                        if(complete) { lastState=Now; run.GarageFrame(lastState); }
                    }
                }
                finally { SteamNetworkingMessage_t.Release(inbox[i]); }
            }
        }

        // Fixed seats retain their original feeds, input sequences and inventories.
        // A swap opens a fresh garage only once the parked roles are acknowledged.
        void StartTeamService(ServicePlan plan)
        {
            if(!hosting || run==null || !run.Current || !pilot || pilot.Stage!=CrewStage.Service || crewService) return;
            crewJobs=plan.Jobs;
            if(crewGarage)
            {
                if(SwapMode || !PitStopSession.I.AdmitCrewCar(plan,pilot.Stage))
                { ReturnToRoom("Hazırlık garajı aracı kabul edemedi"); return; }
                crewService=true;
                nextTelemetry=0;
                return;
            }
            if(run.Roles.Driver!=0)
            {
                parkedPlan=plan;
                nextTelemetry=0;
                return;
            }
            OpenTeamGarage(plan);
        }

        void OpenTeamGarage(ServicePlan plan)
        {
            var s=PitStopSession.I;
            crewGarage=true;
            crewService=plan!=null;
            GameInput.I.Flush();
            GameInput.I.Remote=run.Roles.Driver==0;
            GameInput.I.Blocked=false;
            GetComponent<PitMenu>().LeaveShowcase();
            if(crewService) s.StartPractice(plan,1);
            else s.PrepareCrewGarage();
            if(run.Roles.Driver!=0) GetComponent<PitMenu>().ShowServiceHands(true);
            rig=GetComponent<CoopRig>();
            parkedEye=new RenderTexture(16,16,0);
            rig.Connect(parkedEye);
            s.Guest.cam.cam.enabled=false;
            if(run.Roles.Driver!=0 && (!s.hands || !s.playerCamera.cam.isActiveAndEnabled ||
                !s.LocalCrewService || GameInput.I.Remote))
                throw new InvalidOperationException("Local mechanic is unavailable.");
            for(int i=0;i<2;i++)
            {
                int seat=i==0?run.Roles.First:run.Roles.Second;
                if(seat==0) continue; // Former pilot now owns local hands and camera.
                ulong id=Crew.Member(seat),other=Crew.Member(i==0?run.Roles.Second:run.Roles.First);
                feeds[seat-2]=gameObject.AddComponent<PitStateFeed>();
                feeds[seat-2].BindMechanic(s,run,i==0,other,id,
                    data=>SendCrew(id,CrewLink.Garage,SwapMode?run.Transfer.Camera(seat,data):data,false));
            }
            nextTelemetry=0;
        }

        void StopTeamService()
        {
            if(!crewGarage) return;
            crewGarage=crewService=false;
            for(int i=0;i<feeds.Length;i++)
            {
                if(feeds[i]) { feeds[i].Unbind(); Destroy(feeds[i]); }
                feeds[i]=null;
            }
            var s=PitStopSession.I;
            if(s && s.LocalCrewService)
            {
                s.LocalCrewService=false;
                if(TryGetComponent<PitMenu>(out var menu)) menu.ShowServiceHands(false);
            }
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
            if(run==null || hosting || run.LocalRole<2) return;
            bool display=run.MechanicView && run.Fresh(Now);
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
            if(run==null || !run.Current || RemoteCockpit ||
                (hosting && (run.LocalRole==0 && pilot && pilot.Active || run.LocalRole>=2 && crewService))) return;
            if(Local)
            {
                string prep=null;
                if(run.Preparing)
                {
                    prep=run.State.Surface+"  ·  Aletleri ve lastikleri yerleştir";
                    if(CrewServiceBrief.Available(run.State,run.LocalRole))
                    {
                        var brief=new CrewServiceBrief(run.State);
                        prep=(run.PlanChange(Now) ?? (brief.InLane?"PİTTE":run.State.Surface+"  ·  TAHMİN"))+
                            "  ·  "+brief.TireText+"  ·  Kanat "+brief.WingText+"  ·  Yakıt "+brief.FuelText;
                    }
                }
                DrawLocalStatus(prep);
                if(Keyboard.current?.f9Key.isPressed==true) DrawReplica();
            }
            else
            {
                string radioKey=run.LocalRole==1 && VoicePrefs.CrewEnabled?VoicePrefs.Label(VoicePrefs.TeamKey(SwapMode)):null;
                dashboard.Draw(dashboardFont,run.LocalRole,run.Fresh(Now) && run.State.Sequence!=0,run.State,requested,run,radioKey);
                if(run.MechanicView && !run.State.Paused)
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
            parkedPlan=null;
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
                if(hosting && (crewJobs!=0 || s.Phase==SessionPhase.Preparation) && GameInput.I) s.StartPractice(null,0);
                s.SetPaused(true);
            }
            if(GameInput.I) GameInput.I.Blocked=true;
            run=null;
        }
    }
}
#endif
