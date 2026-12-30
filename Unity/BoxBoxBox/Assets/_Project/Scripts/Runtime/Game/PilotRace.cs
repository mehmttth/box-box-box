using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Mode=BoxBoxBox.RaceMode;

namespace BoxBoxBox
{
    // Solo sprint and host simulation. Distances in metres, speed in m/s.
    [DefaultExecutionOrder(540)]
    internal sealed class PilotRace : MonoBehaviour
    {
        const float Length=RaceLoop.Length, Entry=RaceLoop.Entry, Box=RaceLoop.Box, PitSide=RaceLoop.PitSide;
        readonly RaceLoop loop=new();
        bool remoteView;
        uint rendered, shownTicket, shownCall;
        int shownSeat;
        Mode mode => remoteView ? (team.State.Stage==CrewStage.Finish?Mode.Finish:Mode.Driving) : loop.Mode;
        bool serviced => remoteView || loop.Serviced;
        int Laps => loop.Laps;
        CrewLink team;
        Action<ServicePlan> enter;
        Action<bool> finish;
        ServicePlan pending;
        float progress, speed, side, drift, steering, fuel, heat, wearMax;
        float impactTime, messageTime, labelTime;
        readonly float[] wear = new float[4];
        bool front, rear;
        bool wet => CircuitConditions.Wet(weather,progress);
        RaceWeather weather;
        Color paint;
        string message;
        GameObject overlay;
        RaceProjection display;
        CircuitView circuit;
        bool roadVisible, flatOnly;
        Text rank, timing, instruction, gauge, status, help, engineer, advice, sectors;
        bool monitoring;
        Font font;
        readonly float[] bots = new float[3], lane = new float[3];
        readonly float[] pitWait = new float[3];

        internal bool Active => mode != Mode.Off && mode != Mode.Service;
        internal bool InService => mode == Mode.Service;
        internal int Position { get; private set; }
        internal float Elapsed => remoteView?team.State.Elapsed:loop.Elapsed;
        internal DriverFrame View => new DriverFrame {
            Side=side, Steering=steering, Impact=Mathf.Max(0,impactTime),
            LaneA=lane[0], LaneB=lane[1], LaneC=lane[2],
            WaitingBots=(byte)((pitWait[0]>0?1:0)|(pitWait[1]>0?2:0)|(pitWait[2]>0?4:0))
        };

        internal void ConfirmShownTransfer(float now)
        {
            if(!remoteView && shownTicket!=0 && team?.Transfer?.Confirm(shownSeat,shownTicket,now)==true)
                labelTime=0;
        }

        internal void SetPitNote(bool reading)
        {
            if(team==null || remoteView) return;
            bool open=reading && mode==Mode.Driving && !serviced;
            if(!open) shownCall=0;
            if(open==monitoring) return;
            monitoring=open;
            labelTime=0;
        }

        internal bool AnswerShownCall(PitReply choice,float now)
        {
            if(!monitoring || remoteView || mode!=Mode.Driving || serviced || team==null || shownCall==0) return false;
            int entry=Lap+(CircuitMap.Wrap(progress)>=Entry?1:0);
            if(!team.AnswerPit(shownCall,entry,choice,now)) return false;
            labelTime=0;
            return true;
        }

        // Create the overlay before acknowledging the parked transfer. This
        // instance draws snapshots only. It never calls Step or touches physics.
        internal void PrepareRemote(CrewLink link)
        {
            Cancel();
            team=link;
            loop.Start(true);
            remoteView=true;
            monitoring=false;
            messageTime=0;
            paint=new Color(1,.42f,.075f);
            if(!overlay) BuildOverlay();
            overlay.SetActive(false);
        }

        internal void PresentRemote(bool visible)
        {
            if(!remoteView) return;
            if(overlay.activeSelf!=visible) overlay.SetActive(visible);
            if(!visible || rendered==team.State.Sequence) return;
            var state=team.State;
            var view=team.Roles;
            rendered=state.Sequence;
            progress=state.Progress; speed=state.Speed/3.6f; side=view.Side;
            steering=view.Steering; impactTime=view.Impact; Position=state.Position;
            heat=state.Heat; fuel=state.Fuel; front=state.Front; rear=state.Rear;
            wear[0]=state.LF; wear[1]=state.RF; wear[2]=state.LR; wear[3]=state.RR;
            wearMax=Mathf.Max(Mathf.Max(wear[0],wear[1]),Mathf.Max(wear[2],wear[3]));
            weather=state.Weather;
            bots[0]=state.BotA; bots[1]=state.BotB; bots[2]=state.BotC;
            lane[0]=view.LaneA; lane[1]=view.LaneB; lane[2]=view.LaneC;
            for(int i=0;i<3;i++) pitWait[i]=(view.WaitingBots&(1<<i))!=0?1:0;
            Refresh();
        }
        internal int Lap => Mathf.FloorToInt(progress / Length) + (mode == Mode.Finish ? 0 : 1);
        internal float LapFraction => Mathf.Repeat(progress,Length)/Length;
        internal int FuelPercent => Mathf.FloorToInt(fuel);
        internal int HeatC => Mathf.RoundToInt(heat);
        internal int SpeedKph => Mathf.RoundToInt(speed*3.6f);
        internal int WearAt(int index) => Mathf.FloorToInt(wear[index]);
        internal string Damage => front ? (rear ? "İKİ KANAT" : "ÖN KANAT") : rear ? "ARKA KANAT" : "YOK";

        internal CrewStage Stage => mode switch
        {
            Mode.Grid=>CrewStage.Grid,Mode.Parking=>CrewStage.Parking,
            Mode.Service=>CrewStage.Service,Mode.Finish=>CrewStage.Finish,
            _=>CrewStage.Driving
        };

        CrewRaceState VehicleReadings() => new CrewRaceState {
            Fuel=FuelPercent, Front=front, Rear=rear,
            LF=WearAt(0),RF=WearAt(1),LR=WearAt(2),RR=WearAt(3)
        };

        internal CrewRaceState Telemetry(int jobs,int done,float seconds)
        {
            if(InService) AdvanceService(seconds);
            var state=VehicleReadings();
            state.Stage=Stage; state.Lap=Lap; state.Position=Position;
            state.Heat=HeatC; state.Speed=InService?0:SpeedKph;
            state.Progress=progress; state.Elapsed=Elapsed; state.PitTime=loop.ServiceTime;
            state.Jobs=jobs; state.Done=done; state.Serviced=serviced;
            state.BotA=bots[0]; state.BotB=bots[1]; state.BotC=bots[2]; state.Weather=weather;
            return state;
        }

        internal void Begin(RaceWeather conditions, Color team, Action<ServicePlan> enterPit, Action<bool> finished,
            CrewLink link=null)
        {
            Cancel();
            this.team=link;
            enter=enterPit;
            finish=finished;
            weather=conditions;
            paint=team;
            loop.Start(link!=null);
            progress=speed=side=drift=steering=impactTime=messageTime=labelTime=wearMax=0;
            // Both profiles are below the refuel threshold at the first box.
            fuel=loop.InitialFuel; heat=76;
            front=rear=monitoring=false;
            Array.Clear(wear,0,4);
            Position=4;
            for (int i=0;i<3;i++)
            {
                bots[i]=14+i*13;
                lane[i]=(i-1)*3;
                pitWait[i]=-1;
            }
            if (!overlay) BuildOverlay();
            overlay.SetActive(true);
            Refresh();
        }

        void AdvanceService(float seconds)
        {
            float delta=loop.AccountService(seconds);
            if(delta>0) AdvanceBots(delta);
        }

        internal void ResumeAfterService(float seconds)
        {
            if (!InService) return;
            AdvanceService(seconds);
            if(!loop.Resume(loop.ServiceTime)) return;
            if (pending.Refuel) fuel=100;
            for (int i=0;i<4;i++) if (pending.Replace(i)) wear[i]=0;
            wearMax=0;
            foreach(float amount in wear) wearMax=Mathf.Max(wearMax,amount);
            if (pending.Front) front=false;
            if (pending.Rear) rear=false;
            heat=78;
            impactTime=1.5f;
            speed=drift=steering=0;
            side=PitSide;
            pending=null;
            overlay.SetActive(team==null || team.Roles.Driver==0);
            Notify($"SERVİS   {seconds:0.0} sn    ·    W ile piste dön");
            Refresh();
        }

        internal void Cancel()
        {
            SuspendCircuit();
            remoteView=false;
            rendered=shownTicket=shownCall=0;
            shownSeat=0;
            team=null;
            loop.Cancel();
            if (overlay) overlay.SetActive(false);
            pending=null; enter=null; finish=null;
        }

        void OnDestroy()
        {
            Cancel();
            circuit?.Dispose();
            if (overlay) Destroy(overlay);
        }

        void OnDisable() => SuspendCircuit();

        void SuspendCircuit()
        {
            if(circuit==null) return;
            circuit.Suspend();
            if(roadVisible && display) display.SetVerticesDirty();
            roadVisible=false;
        }

        // After both local simulation and remote snapshot presentation.
        // This is the only path that creates or updates the optional 3D layer.
        void LateUpdate()
        {
            if(flatOnly) return;
            if(!Active || !overlay || !overlay.activeInHierarchy)
            {
                SuspendCircuit();
                return;
            }
            try
            {
                circuit??=new CircuitView((RectTransform)display.transform.parent);
                float pitch=impactTime>.85f?-.26f*Mathf.Sin(Elapsed*84):0;
                bool visible=circuit.Present(progress,side,steering,pitch,wet,serviced,bots,lane,pitWait,Length*Laps);
                if(roadVisible==visible) return;
                roadVisible=visible;
                display.SetVerticesDirty();
            }
            catch(Exception e)
            {
                flatOnly=true;
                roadVisible=false;
                circuit?.Dispose();
                circuit=null;
                display.SetVerticesDirty();
                Debug.LogWarning("Circuit unavailable, keeping perspective road: "+e.Message);
            }
        }

        void Notify(string text)
        {
            message=text;
            messageTime=2.5f;
        }

        void Update()
        {
            if (remoteView || !Active) return;
            var k=Keyboard.current;
            bool delegated=team!=null && team.Roles.Driver!=0;
            if (k==null && !delegated) return;
            if(mode==Mode.Finish && team!=null && team.State.Stage!=CrewStage.Finish) return;
            if (k?.escapeKey.wasPressedThisFrame==true ||
                (mode==Mode.Finish && (delegated?team.Transfer.FinishRequested:
                    k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)))
            {
                bool complete=mode==Mode.Finish;
                var callback=finish;
                Cancel();
                callback?.Invoke(complete);
                return;
            }
            if (mode==Mode.Finish) return;
            if (team==null && k.tabKey.wasPressedThisFrame)
            {
                monitoring=!monitoring;
                labelTime=0;
            }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if (mode==Mode.Grid)
            {
                loop.Tick(dt);
            }
            else
            {
                float turn;
                bool throttle,brake,hand;
                if(delegated)
                {
                    if(!team.Transfer.Driving(Time.realtimeSinceStartup,out var drive,out hand)) return;
                    turn=drive.Steer; throttle=drive.Throttle>0; brake=drive.Brake>0;
                }
                else
                {
                    turn=(k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0)
                        -(k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                    throttle=k.wKey.isPressed || k.upArrowKey.isPressed;
                    brake=k.sKey.isPressed || k.downArrowKey.isPressed;
                    hand=k.spaceKey.isPressed;
                    if(team!=null && !team.Drive(turn,throttle?1:0,brake?1:0,Time.realtimeSinceStartup,out _)) return;
                }
                float remaining=dt;
                while (remaining>0 && (mode==Mode.Driving || mode==Mode.Parking))
                {
                    float h=Mathf.Min(remaining,1f/60f);
                    Step(h,turn,throttle,brake,hand);
                    remaining-=h;
                }
            }
            if (!Active || delegated) return;
            display.SetVerticesDirty();
            labelTime-=dt;
            if (labelTime<=0 || mode==Mode.Finish) Refresh();
        }

        // Positive bend means the road turns to the right. The entry and box are on a straight.
        static float Bend(float d) => CircuitMap.Bend(d);

        void AdvanceBots(float dt)
        {
            Position=1;
            for(int i=0;i<3;i++)
            {
                loop.AdvanceBot(i,wet,dt,ref bots[i],ref pitWait[i]);
                lane[i]=pitWait[i]>0?PitSide:(i-1)*3.4f+Mathf.Sin(.013f*bots[i]+i)*1.2f;
                if (bots[i]>progress || (bots[i]>=Length*Laps && progress>=Length*Laps)) Position++;
            }
        }

        void Step(float dt,float turn,bool throttle,bool brake,bool handbrake)
        {
            loop.Tick(dt);
            impactTime-=dt; messageTime-=dt;
            steering=Mathf.MoveTowards(steering,turn,dt*6);
            bool parking=mode==Mode.Parking;
            float surface=CircuitConditions.Grip(wet,progress,side,speed);
            float grip=surface*(1f-.002f*wearMax)*(rear?.88f:1f);
            float top=parking?17f:CircuitConditions.TopSpeed(wet)*(front?.88f:1)*(heat>112?.74f:1)*(fuel<=0?.45f:1);
            float desired=handbrake?0:brake?(parking?-5:0):throttle?top:0;
            float rate=handbrake || brake && speed>0 ? 32*grip : throttle || brake ? 14 : parking?12:4;
            speed=Mathf.MoveTowards(speed,desired,dt*rate);
            float lateral=steering*Mathf.Min(14,Mathf.Abs(speed)*.52f)*grip*Mathf.Sign(speed)
                -Bend(progress)*speed*speed*.00275f;
            drift=Mathf.MoveTowards(drift,lateral,dt*37*grip);
            side+=drift*dt;
            if (parking)
            {
                side=Mathf.Clamp(side,3.65f,7.15f);
                float origin=loop.PitOrigin;
                progress=Mathf.Clamp(progress+speed*dt,origin+Entry,origin+Box+33);
                if ((progress>=origin+Box+33 && speed>0) || (progress<=origin+Entry && speed<0)) speed=0;
            }
            else
            {
                if (Mathf.Abs(side)>7.45f)
                {
                    int axle=side>0?1:0;
                    if (impactTime<=0 && speed>14)
                    {
                        wear[axle]=Mathf.Min(100,wear[axle]+24);
                        if (speed>38) front=true;
                        speed*=.72f;
                        impactTime=1;
                        Notify(ServicePlan.Corners[axle]+"   ·   BARİYER TEMASI");
                    }
                    side=Mathf.Sign(side)*7.38f;
                    drift=-Mathf.Sign(side)*3;
                }
                float before=progress, step=speed*dt;
                progress+=step;
                if(team==null && weather==RaceWeather.Changing && before<CircuitConditions.RainAt && wet)
                    Notify("YAĞMUR BAŞLADI    ·    ERKEN FRENLE");
                float load=Mathf.Abs(Bend(progress))*speed/72;
                fuel=Mathf.Max(0,fuel-step*loop.FuelRate(load));
                heat=Mathf.MoveTowards(heat,throttle?85+speed*.52f:75,dt*(throttle?1.1f:5));
                for (int i=0;i<4;i++)
                {
                    float outside=(i%2==0?1:-1)*Bend(progress);
                    wear[i]=Mathf.Min(100,wear[i]+step*loop.WearScale*RaceLoop.WearRate(load,outside));
                    wearMax=Mathf.Max(wearMax,wear[i]);
                }
                switch(loop.Cross(before,progress,side,speed))
                {
                    case RaceEvent.Entered:
                        SetPitNote(false);
                        side=Mathf.Min(7.15f,side);
                        speed=Mathf.Min(speed,17);
                        drift=0;
                        messageTime=0;
                        break;
                    case RaceEvent.Missed:
                        if(team==null || RaceLoop.EntryLane(side)) Notify("PİT KAÇTI    ·    SONRAKİ TURDA TEKRAR DENE");
                        break;
                    case RaceEvent.ExtraLap:
                        Notify("EK TUR    ·    SERVİS ZORUNLU");
                        break;
                    case RaceEvent.Flag:
                        progress=loop.FinishAt;
                        break;
                }
            }
            AdvanceBots(dt);
            if (mode==Mode.Driving && impactTime<=0)
            {
                for(int i=0;i<3;i++)
                {
                    if (!Racing(i) || Mathf.Abs(side-lane[i])>1.65f) continue;
                    float gap=Separation(i);
                    if (Mathf.Abs(gap)>3.4f) continue;
                    if (gap>0) { front=true; speed*=.72f; }
                    else rear=true;
                    drift=side>=lane[i]?5:-5;
                    impactTime=1.8f;
                    Notify(gap>0?"ÖN KANAT    ·    TEMAS":"ARKA KANAT    ·    TEMAS");
                    break;
                }
            }
            if (parking && loop.Park(progress,side,speed,dt))
            {
                team?.Transfer?.Park(loop,Time.realtimeSinceStartup);
                pending=WorkOrder();
                overlay.SetActive(false);
                enter?.Invoke(pending.Copy());
            }
        }

        ServicePlan WorkOrder() => ServicePlan.FromVehicle(VehicleReadings());

        void EngineerReport()
        {
            if(team!=null)
            {
                sectors.enabled=false;
                shownCall=team.WrittenCall(monitoring && !remoteView && mode==Mode.Driving && !serviced,Time.realtimeSinceStartup);
                engineer.enabled=advice.enabled=monitoring && mode==Mode.Driving && !serviced;
                if(!engineer.enabled) return;
                engineer.text="YAZILI PİT NOTU";
                advice.text="Paylaşılan not yok.";
                if(shownCall==0) return;
                var note=new CrewServiceBrief(team.State);
                engineer.text=team.State.Reply switch
                {
                    PitReply.BoxThisLap=>"Pite giriyorum    ·    Enter  Pistte kal",
                    PitReply.StayOut=>"Pistte kalıyorum    ·    B  Pite gir",
                    _=>"YAZILI NOT    /    B  Pite giriyorum    ·    Enter  Pistte kalıyorum"
                };
                advice.text=$"Tahmin    /    Lastik  {note.TireText}    ·    Kanat  {note.WingText}    ·    Yakıt  {note.FuelText}";
                return;
            }
            sectors.enabled=engineer.enabled=advice.enabled=monitoring && mode!=Mode.Finish;
            if(!engineer.enabled) return;
            sectors.text=$"S{1+(int)(LapFraction*3)}    ·    {LapFraction*Length:0} m    /    1600 m";
            engineer.text=$"MÜHENDİS    /    YAKIT %{FuelPercent}      ÖN  %{WearAt(0)}  %{WearAt(1)}      ARKA  %{WearAt(2)}  %{WearAt(3)}";
            float distance=RaceLoop.ToEntry(progress);
            float braking=Mathf.Max(0,speed*speed-100*100/12.96f)/
                (64*CircuitConditions.Grip(wet,progress,side,speed)*(1-.002f*wearMax)*(rear?.88f:1));
            int pool=CircuitConditions.Pool(wet,progress+100);
            bool brakingNow=!serviced && distance<braking+speed*.8f && SpeedKph>100;
            string tip=mode==Mode.Parking ? "Kutuda tam dur" :
                brakingNow ? "Şimdi frenle" :
                pool!=0 ? (pool<0?"Solda su var, sağa geç":"Sağda su var, sola geç") :
                weather==RaceWeather.Changing && !wet ? $"Yağmura {CircuitConditions.RainAt-progress:0} m" :
                HeatC>109 ? "Motor sıcak, gaz kes" :
                serviced ? "Finişe devam" :
                Lap>=Laps || front || rear || wearMax>=75 ? "Bu tur pite gir" : "Sağdaki yeşil şeridi izle";
            var plan=WorkOrder();
            advice.text=serviced ? tip : tip+"    /    "+(plan.Jobs>0 ? plan.Summary() : "Servis ihtiyacı yok");
        }

        bool Racing(int i) => bots[i]<Length*Laps && pitWait[i]<=0;
        float Separation(int i) => CircuitMap.Gap(progress,bots[i]);

        void BuildOverlay()
        {
            flatOnly=Application.isBatchMode ||
                Array.IndexOf(Environment.GetCommandLineArgs(),"-bbb-flat-track")>=0;
            overlay=new GameObject("Race cockpit",typeof(RectTransform),typeof(Canvas));
            var canvas=overlay.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=250;
            var scaler=overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var back=new GameObject("Letterbox",typeof(RectTransform),typeof(Image));
            back.transform.SetParent(overlay.transform,false);
            var backdrop=back.GetComponent<Image>();
            backdrop.color=Color.black; backdrop.raycastTarget=false;
            backdrop.rectTransform.anchorMin=Vector2.zero;
            backdrop.rectTransform.anchorMax=Vector2.one;
            backdrop.rectTransform.sizeDelta=Vector2.zero;
            var root=new GameObject("Circuit",typeof(RectTransform),typeof(RectMask2D));
            var rect=root.GetComponent<RectTransform>();
            rect.SetParent(overlay.transform,false);
            rect.sizeDelta=new Vector2(1280,720);
            var surface=new GameObject("Road",typeof(RectTransform),typeof(CanvasRenderer));
            surface.transform.SetParent(rect,false);
            display=surface.AddComponent<RaceProjection>();
            display.raycastTarget=false;
            display.rectTransform.sizeDelta=rect.sizeDelta;
            display.draw=Draw;
            var hud=FindAnyObjectByType<PitHUD>();
            font=hud ? hud.fontBlack : null;
            if (!font) font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text Label(string name,float x,float y,float w,float h,int size)
            {
                var go=new GameObject(name,typeof(RectTransform),typeof(Text));
                go.transform.SetParent(rect,false);
                var label=go.GetComponent<Text>();
                label.font=font; label.fontSize=size; label.alignment=TextAnchor.MiddleCenter;
                label.resizeTextForBestFit=true; label.resizeTextMinSize=12; label.resizeTextMaxSize=size;
                label.raycastTarget=false;
                label.rectTransform.anchoredPosition=new Vector2(x-640,360-y);
                label.rectTransform.sizeDelta=new Vector2(w,h);
                return label;
            }
            rank=Label("Running order",165,46,268,44,22);
            timing=Label("Time",1115,46,268,44,23);
            instruction=Label("Pit radio",640,47,625,52,21);
            engineer=Label("Engineer telemetry",640,108,660,30,18);
            sectors=Label("Circuit sector",151,211,240,27,16);
            advice=Label("Engineer strategy",640,141,660,32,18);
            advice.color=new Color(.5f,1,.79f);
            gauge=Label("Tachometer",640,574,204,52,33);
            status=Label("Condition",640,635,690,32,19);
            help=Label("Keys",640,696,1180,37,18);
        }

        void Refresh()
        {
            display.SetVerticesDirty();
            labelTime=.08f;
            rank.text=$"P{Position} / 4    ·    TUR {Lap}/{Mathf.Max(Lap,Mathf.RoundToInt(loop.FinishAt/Length))}";
            timing.text=$"{(wet?"YAĞMUR":"GÜNEŞ")}    {Mathf.FloorToInt(Elapsed/60):00}:{Elapsed%60:00.0}";
            gauge.text=$"{SpeedKph} km/sa";
            status.text=$"MOTOR {HeatC}°    ·    AŞINMA %{Mathf.FloorToInt(wearMax)}    ·    HASAR  {Damage}";
            status.color=front || rear || heat>112 || wearMax>=75 ? new Color(1,.68f,.28f) : Color.white;
            help.text="W  Gaz      S  Fren      A / D  Yön      Boşluk  Sert fren      Tab  Mühendis      Esc  Ayrıl";
            if(team!=null) help.text="W  Gaz      S  Fren      A / D  Yön      Boşluk  Sert fren      Tab basılı  Yazılı not      Esc  Ayrıl";
            if(remoteView) help.text="W  Gaz      S  Fren      A / D  Yön      Boşluk  Sert fren      F8  Odadan ayrıl";
            if(team?.Transfer!=null && !remoteView)
            {
                shownTicket=team.Roles.Ticket;
                shownSeat=team.Roles.Candidate;
                if(shownTicket!=0 && mode==Mode.Driving)
                    help.text=$"M{shownSeat-1} pilot olmak istiyor    ·    {team.Roles.EntryLap}. tur    ·    Y  {(team.Roles.Agreed?"Onayı geri al":"Kutuda yer değiştir")}";
            }
            EngineerReport();
            instruction.color=new Color(.5f,1,.79f);
            if (mode==Mode.Finish)
            {
                instruction.text=$"DAMA BAYRAĞI    ·    {Position}. SIRA";
                help.text="Yarış tamamlandı     ·     ENTER ile devam et";
            }
            else if (mode==Mode.Grid)
                instruction.text=$"{Mathf.CeilToInt(loop.Countdown)}    ·    {Laps} TUR    /    1 ZORUNLU PİT";
            else if (mode==Mode.Parking)
            {
                float remain=loop.PitOrigin+Box-progress;
                instruction.text=remain>2.6f?$"KUTUYA {remain:0} m    ·    MERKEZDE DUR"
                    :remain< -2.6f?$"KUTUYU GEÇTİN   ·   S ile {-remain:0} m geri gel"
                    :Mathf.Abs(side-PitSide)>=1.15f ? (side<PitSide?"SAĞA YAKLAŞ":"SOLA YAKLAŞ") : "BOŞLUK    ·    DUR";
                help.text="W   İleri       S   Fren ve geri       A / D   Hizala       Boşluk   Dur       Esc   Ayrıl";
            }
            else
            {
                float toEntry=RaceLoop.ToEntry(progress);
                if (remoteView && !team.Roles.Armed) instruction.text="DEVİR    ·    SÜRÜŞ TUŞLARINI BIRAK";
                else if (messageTime>0) instruction.text=message;
                else if (serviced) instruction.text="SERVİS TAMAM    ·    FİNİŞE DEVAM";
                else if(team!=null)
                {
                    bool near=RaceLoop.NearGate(progress,side);
                    if(near && speed*3.6f>100) instruction.color=new Color(1,.68f,.22f);
                    instruction.text=near?$"PİT GİRİŞİ   {toEntry:0} m    ·    SINIR 100 km/sa":"";
                }
                else if (toEntry<315)
                {
                    bool fast=speed*3.6f>100;
                    if (fast) instruction.color=new Color(1,.68f,.22f);
                    instruction.text=$"PİT   {toEntry:0} m    ·    SAĞ ŞERİT    ·    {(fast?"FREN  ":"")}100 km/sa SINIR";
                }
                else instruction.text=$"ZORUNLU PİT   ·   {toEntry:0} m   ·   SAĞ ŞERİT";
            }
        }

        void DrawFlatTrack(RaceProjection g)
        {
            Color ink=Hex(0x122033), milk=Hex(0xfff2d1), dark=Hex(0x263344), mint=Hex(0x57edb7);
            float horizon=280;
            float cx=640+steering*15;
            float shake=impactTime>.85f?Mathf.Sin(Elapsed*84)*3:0;
            horizon+=shake;
            g.Rect(0,0,1280,720,wet?Hex(0x8095a8):Hex(0x86d5ed));
            if (!wet) g.Disc(1000,162,58,milk);
            for (int i=-2;i<13;i++)
            {
                float x=i*125-Mathf.Repeat(progress*.1f,125);
                g.Tri(x-130,300,x+35,124+(i*i%9)*10,x+200,300,wet?Hex(0x54697b):Hex(0x85aaa8));
                g.Tri(x-55,300,x+95,213+(i*i%7)*6,x+190,300,wet?Hex(0x38515a):Hex(0x43857a));
            }
            g.Rect(0,horizon+2,1280,450,wet?Hex(0x476556):Hex(0x72a25f));
            float focal=660;
            float Y(float z)=>horizon+focal*1.24f/z;
            float X(float z,float x)
            {
                float bend=(Bend(progress+z*.22f)*.65f+Bend(progress+z*.6f)*.35f)*.00225f;
                return cx+focal*((x-side)/z+bend*z);
            }
            float far=180;
            for (int n=45;n>=0;n--)
            {
                float near=Mathf.Max(1.6f,n*4-Mathf.Repeat(progress,4));
                if (near>=far) continue;
                float z=(near+far)*.5f;
                float road=Mathf.Repeat(progress+z,Length);
                int slab=Mathf.FloorToInt(road/4);
                float a=Y(far), b=Y(near);
                float xf=X(far,0), xn=X(near,0);
                float sf=focal/far, sn=focal/near;
                void Band(float left,float right,Color color)
                {
                    g.Quad(xf+left*sf,a,xf+right*sf,a,xn+right*sn,b,xn+left*sn,b,color);
                }
                bool stripe=(slab&1)==0;
                Band(-8,8,wet?Hex(stripe?0x48586a:0x4a5a6c):Hex(stripe?0x575b66:0x595d68));
                int pool=CircuitConditions.Pool(wet,road);
                if(pool!=0)
                {
                    float half=CircuitConditions.PuddleWidth*.5f;
                    Band(pool-half,pool+half,Hex(stripe?0x4885a0:0x46809c));
                    if(slab%3==0) Band(pool-.85f,pool-.6f,Hex(0x91c5d6));
                }
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float mark=sign*7.3f;
                    Band(mark-.08f,mark+.08f,milk);
                    Band(sign*7.45f-.02f,sign*8,milk);
                    if (stripe) Band(sign*7.45f,sign*8,Hex(0xf44e3f));
                    if (stripe) Band(sign*2.5f-.055f,sign*2.5f+.055f,Hex(0xc6bdac));
                    float post=xf+sign*10*sf;
                    g.Quad(post,a-sf*.8f,xn+sign*10*sn,b-sn*.8f,xn+sign*10*sn,b,post,a,
                        slab%6<3?milk:Hex(0xe95d40));
                    if (slab%4==0 && far>6)
                    {
                        g.Rect(post-sf*.08f,a-5*sf,.16f*sf,5*sf,ink);
                        g.Rect(post-sf,a-5*sf,2*sf,1.3f*sf,slab%8==0?paint:milk);
                    }
                }
                if (road<4)
                    for(int i=-7;i<7;i++) Band(i,i+1,(i&1)==0?milk:ink);
                if (!serviced && road>=Entry-160 && road<Box+36)
                {
                    Band(3.55f,7.22f,road>=Box-3 && road<Box+3?mint:Hex(0x287862));
                    Band(3.5f,3.65f,mint);
                    if (road>=Entry && road<Entry+4) Band(3.55f,7.22f,milk);
                    if (slab%4==0 && road<Entry)
                    {
                        float x=X(z,PitSide),y=Y(z),s=focal/z;
                        g.Tri(x-s,y+.12f*s,x,y-.12f*s,x+s,y+.12f*s,mint);
                    }
                }
                for(int i=0;i<3;i++)
                {
                    float d=Separation(i);
                    if(!Racing(i) || d<near || d>=far || d<3) continue;
                    float x=X(d,lane[i]),y=Y(d),s=focal/d;
                    Color c=Hex(i==0?0xe8453e:i==1?0xffb426:0x58d1e8);
                    g.Rect(x-s,y-.13f*s,s*2,s*.14f,ink);
                    g.Rect(x-.82f*s,y-.46f*s,1.64f*s,.29f*s,c);
                    g.Rect(x-s,y-.65f*s,.47f*s,.64f*s,ink);
                    g.Rect(x+s*.53f,y-.65f*s,.47f*s,.64f*s,ink);
                    g.Disc(x,y-.89f*s,.19f*s,milk);
                    g.Rect(x-s*.83f,y-.88f*s,s*1.66f,.24f*s,c);
                    g.Rect(x-.07f*s,y-.32f*s,.14f*s,.14f*s,Hex(0xff433a));
                }
                far=near;
            }
        }

        void Draw(RaceProjection g)
        {
            if(!roadVisible) DrawFlatTrack(g);
            Color ink=Hex(0x122033), milk=Hex(0xfff2d1), dark=Hex(0x263344), mint=Hex(0x57edb7);
            if (wet)
                for (int i=0;i<80;i++)
                {
                    float x=Mathf.Repeat(i*771-Elapsed*115,1280);
                    float y=Mathf.Repeat(i*573+Elapsed*(680+speed*9),600);
                    g.Line(x,y,x-3,y+14,1.5f,new Color(1,1,1,.36f));
                }

            // Cockpit, tyre shoulders and the front suspension frame the vanishing point.
            g.Quad(530,528,604,397,676,397,750,528,paint);
            for (int sign=-1;sign<=1;sign+=2)
            {
                float x=640+sign*421;
                g.Line(640+sign*96,520,x,440,19,ink);
                g.Line(640+sign*64,463,x,470,10,dark);
                g.Rect(x-80,385,160,175,ink);
                g.Rect(x-72,386,144,13,dark);
                g.Rect(x-54,398,5,115,dark);
                g.Rect(x+47,398,5,115,dark);
                g.Line(x-75,414,x+75,414,5,Hex(0xffbd39));
                g.Quad(640+sign*166,570,640+sign*640,414,640+sign*640,720,640+sign*166,720,paint);
                g.Line(640+sign*172,578,640+sign*640,427,11,milk);
                g.Line(640+sign*325,526,640+sign*510,387,14,ink);
                g.Rect(640+sign*533-74,343,148,57,paint);
                g.Rect(640+sign*533-67,350,134,41,dark);
                g.Rect(640+sign*533-67,350,134,17,Hex(0x88afb8));
                for(int i=0;i<3;i++)
                {
                    float distance=Separation(i);
                    if(Racing(i) && distance<0 && distance> -45 && (lane[i]-side)*sign>=0)
                        g.Rect(640+sign*533-11,364,23,12,Hex(0xffbb42));
                }
            }
            g.Rect(0,563,1280,157,ink);
            g.Quad(326,702,451,503,829,503,954,702,dark);
            g.Rect(520,530,240,76,ink);
            for (int i=0;i<14;i++)
                g.Rect(536+i*15,539,11,6,i<speed/5?(i<10?mint:Hex(0xff793d)):dark);
            for(int s=-1;s<=1;s+=2)
            {
                float y=557+steering*s*46;
                g.Line(640+110*s,581,640+219*s,y,63,ink);
                g.Disc(640+218*s,y,52,paint);
                g.Line(640+218*s,y+32,640+253*s,y+72,64,paint);
                g.Line(640+196*s,y+6,640+240*s,y,9,milk);
            }
            g.Rect(268,610,744,50,ink);
            g.Rect(0,672,1280,48,Hex(0x0a1524));
            g.Rect(18,16,294,60,ink);
            if(!string.IsNullOrEmpty(instruction.text)) g.Rect(320,16,640,60,ink);
            g.Rect(968,16,294,60,ink);
            if(monitoring && mode!=Mode.Finish)
            {
                g.Rect(296,88,688,76,ink);
                g.Rect(296,88,5,76,mint);
                if(team==null) DrawCircuit(g,ink,mint);
            }
            g.Rect(18,73,294*(mode==Mode.Finish?1:LapFraction),4,paint);
        }

        // Schematic lap ring. All four markers use the same distance scale.
        void DrawCircuit(RaceProjection g,Color ink,Color mint)
        {
            g.Rect(18,88,266,142,ink);
            Vector2 Point(float fraction)
            {
                float angle=fraction*2*Mathf.PI;
                return new Vector2(151+103*Mathf.Sin(angle),143+38*Mathf.Cos(angle)-9*Mathf.Sin(3*angle));
            }
            var prev=Point(0);
            for(int i=1;i<=60;i++)
            {
                var pt=Point(i/60f);
                g.Line(prev.x,prev.y,pt.x,pt.y,6,i>50 && i<=54 ? mint : Hex(0x63788b));
                if(i%20==0) g.Rect(pt.x-3,pt.y-6,6,12,Color.white);
                prev=pt;
            }
            for(int i=0;i<3;i++)
            {
                if(bots[i]>=Length*Laps) continue;
                var bot=Point(CircuitConditions.Fraction(bots[i]));
                g.Disc(bot.x,bot.y,5,Hex(i==0?0xe8453e:i==1?0xffb426:0x58d1e8));
            }
            var me=Point(LapFraction);
            g.Disc(me.x,me.y,8,Color.white);
            g.Disc(me.x,me.y,5,paint);
        }

        static Color32 Hex(int c) => new((byte)(c>>16),(byte)(c>>8),(byte)c,255);
    }

    // One UI mesh, updated in place. Coordinates use a top-left 1280x720 design space.
    internal sealed class RaceProjection : MaskableGraphic
    {
        internal Action<RaceProjection> draw;
        VertexHelper mesh;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            mesh=vh;
            mesh.Clear();
            draw?.Invoke(this);
            mesh=null;
        }
        void Point(float x,float y,Color32 c) =>
            mesh.AddVert(new Vector3(x-640,360-y,0),c,Vector2.zero);
        internal void Tri(float x,float y,float a,float b,float m,float n,Color32 c)
        {
            int i=mesh.currentVertCount;
            Point(x,y,c); Point(a,b,c); Point(m,n,c);
            mesh.AddTriangle(i,i+1,i+2);
        }
        internal void Quad(float x,float y,float a,float b,float m,float n,float p,float q,Color32 c)
        {
            int i=mesh.currentVertCount;
            Point(x,y,c); Point(a,b,c); Point(m,n,c); Point(p,q,c);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i+2,i+3,i);
        }
        internal void Rect(float x,float y,float width,float height,Color32 c) =>
            Quad(x,y,x+width,y,x+width,y+height,x,y+height,c);
        internal void Line(float x,float y,float a,float b,float width,Color32 c)
        {
            var v=new Vector2(b-y,x-a).normalized*(width*.5f);
            Quad(x-v.x,y-v.y,a-v.x,b-v.y,a+v.x,b+v.y,x+v.x,y+v.y,c);
        }
        internal void Disc(float x,float y,float r,Color32 c)
        {
            for(int i=0;i<24;i++)
            {
                float f=i*Mathf.PI/12, g=(i+1)*Mathf.PI/12;
                Tri(x,y,x+r*Mathf.Cos(f),y+r*Mathf.Sin(f),x+r*Mathf.Cos(g),y+r*Mathf.Sin(g),c);
            }
        }
    }
}
