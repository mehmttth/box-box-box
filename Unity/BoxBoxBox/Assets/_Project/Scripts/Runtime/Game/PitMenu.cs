#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoxBoxBox
{
    [DefaultExecutionOrder(500)]
    public sealed class PitMenu : MonoBehaviour
    {
        PitStopSession session;
        SteamPit net;
        PilotRace race;
        int serviceJobs;
        float pitSeconds;
        Canvas hud;
        Font font;
        Texture2D shade;
        bool visible, playing, connected, binding, inMatch;
        int tab, page;
        ServicePlan draft = new ServicePlan { Front = true, Fuel = 40 };
        int series = 3;
        Vector3 parked;
        Quaternion direction;
        static readonly Color Orange = new(1,.42f,.075f);
        static readonly Color Dark = new(.034f,.062f,.115f,.96f);
        static readonly Color Pale = new(.73f,.8f,.91f);
        public bool Visible => visible;

        void Start()
        {
            session=GetComponent<PitStopSession>();
            net=GetComponent<SteamPit>();
            race=gameObject.AddComponent<PilotRace>();
            var ui=FindAnyObjectByType<PitHUD>();
            font=ui.fontBlack;
            hud=ui.GetComponentInChildren<Canvas>();
            shade=new Texture2D(128,1);
            for(int i=0;i<128;i++) shade.SetPixel(i,0,new Color(.025f,.055f,.11f,Mathf.Lerp(.99f,.03f,Mathf.SmoothStep(0,1,(i-25)/65f))));
            shade.Apply();
            AudioListener.volume=PlayerPrefs.GetFloat("pit.volume",1);
            GameInput.I.mouseSensitivity=PlayerPrefs.GetFloat("pit.look",.075f);
            parked=session.car.transform.position;
            direction=session.car.transform.rotation;
            session.car.transform.SetPositionAndRotation(session.car.boxPosition,Quaternion.LookRotation(Vector3.left));
            Open();
        }

        void Open()
        {
            visible=true; tab=0;
            session.SetPaused(true);
            GameInput.I.Blocked=true;
            hud.enabled=false;
        }

        void Play()
        {
            if(!playing) session.car.transform.SetPositionAndRotation(parked,direction);
            playing=true;
            visible=false;
            hud.enabled=true;
            GameInput.I.Blocked=false;
            if(!session.ViewingGuestStream) session.SetPaused(false);
            else GameInput.LockCursor(true);
        }

        void Cockpit()
        {
            session.SetPaused(true);
            GameInput.I.Blocked=true;
            GameInput.LockCursor(true);
            visible=hud.enabled=false;
        }

        void BeginRace(bool rain,Color color)
        {
            if(net.InRoom || net.Busy || net.SoloRace) return;
            net.SoloRace=true;
            serviceJobs=0;
            pitSeconds=0;
            Cockpit();
            race.Begin(rain,color,EnterService,EndRace);
        }

        void EnterService(ServicePlan plan)
        {
            serviceJobs=plan.Jobs;
            Play();
            session.StartPractice(plan,1);
        }

        void EndRace(bool finished)
        {
            race.Cancel();
            net.SoloRace=false;
            // Do not let Continue re-enter a completed or abandoned race service.
            if(serviceJobs>0) session.StartPractice(null,0);
            Open();
            tab=5;
        }

        void Update()
        {
            if(race.Active) return;
            if(race.InService && !visible && session.Phase==SessionPhase.Results &&
                serviceJobs>0 && session.JobsDone==serviceJobs)
            {
                pitSeconds=session.SeriesTime;
                Cockpit();
                race.ResumeAfterService(pitSeconds);
                return;
            }
            if(net.ShowInvitation)
            {
                net.ShowInvitation=false;
                Open(); tab=1;
            }
            if(net.Waiting && (!connected || inMatch))
            {
                connected=true; inMatch=false;
                Open(); tab=1;
                return;
            }
            if(net.Playing && !inMatch)
            {
                connected=inMatch=true;
                Play();
                if(net.Hosting) session.StartPractice(null,0);
                return;
            }
            if(!net.InRoom && connected)
            {
                connected=inMatch=false;
                Open(); tab=1;
                return;
            }
            if(!visible || tab!=2) binding=false;
            if(binding) { binding=!VoicePrefs.Bind(); return; }
            if(!GameInput.I.PauseDown) return;
            if(net.Waiting) { tab=1; return; }
            if(net.Busy) { net.LeaveRoom(); tab=1; return; }
            if(!visible) Open();
            else if(tab==4) tab=3;
            else if(tab!=0) tab=0;
            else if(playing) Play();
        }

        void LateUpdate()
        {
            if(!visible || playing) return;
            var eye=session.playerCamera.cam.transform;
            var p=session.car.boxPosition;
            eye.position=p+new Vector3(-4.4f,1.52f,-3.85f);
            eye.LookAt(p+new Vector3(-1.2f,.5f,1.26f));
        }

        void Fill(Rect r,Color c)
        {
            GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=Color.white;
        }
        void Label(Rect r,string text,int size,Color c,bool italic=false)
        {
            var style=new GUIStyle(GUI.skin.label){font=font,fontSize=size,alignment=TextAnchor.MiddleLeft,
                fontStyle=italic?FontStyle.Italic:FontStyle.Normal,clipping=TextClipping.Clip};
            style.normal.textColor=c;
            GUI.Label(r,text,style);
        }
        bool Button(float x,float y,float w,string text,bool selected=false)
        {
            var r=new Rect(x,y,w,52);
            bool hot=r.Contains(Event.current.mousePosition);
            Fill(r,hot?Orange:selected?new Color(.16f,.23f,.33f):new Color(.09f,.14f,.23f,.88f));
            if(selected) Fill(new Rect(x,y,6,52),Orange);
            Label(new Rect(x+18,y,w-30,52),text,22,hot?Dark:Color.white,true);
            return GUI.Button(r,"",GUIStyle.none);
        }

        void OnGUI()
        {
            if(!visible || !shade) return;
            GUI.depth=-200;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),shade);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2),Quaternion.identity,Vector3.one*scale);
            Label(new Rect(64,30,360,28),"PIT CREW    /    01",16,Orange);
            for(int i=0;i<3;i++) Label(new Rect(55,42+i*68,380,108),i==2?"BOX!":"BOX",96,i==2?Orange:Color.white,true);
            for(int i=0;i<20;i++)Fill(new Rect(66+i*12,292+10*(i%2),10,10),Color.white);
            bool free=!net.InRoom && !net.Busy && !net.SoloRace;
            if(free && Button(64,318,340,"GARAJ ANTRENMANI",tab==3)) tab=3;
            if(net.Waiting)
                Label(new Rect(64,330,354,78),"PİT EKİBİ   /   "+(net.HasPeer?"2":"1")+" / 2",26,Orange,true);
            else if(!net.Busy && Button(64,374,340,playing?"DEVAM ET":"OYNA",tab==0)) Play();
            if(free && Button(64,430,340,"TEK KİŞİLİK YARIŞ",tab==5)) tab=5;
            if(!net.SoloRace && Button(64,486,340,net.InRoom?"TAKIM LOBİSİ":"MULTIPLAYER",tab==1))
            {
                tab=1; page=0;
                if(!net.InRoom) net.RefreshRooms();
            }
            if(Button(64,542,340,"AYARLAR",tab==2))tab=2;
            if(net.SoloRace)
            {
                if(Button(64,598,340,"YARIŞTAN AYRIL")) { EndRace(false); return; }
            }
            else if(net.InRoom)
            {
                if(Button(64,598,340,"ODADAN AYRIL"))net.LeaveRoom();
            }
            else if(Button(64,598,340,"ÇIKIŞ")) Application.Quit();
            Label(new Rect(64,658,400,32),net.Busy?"ESC   /   İPTAL":net.Waiting?"F8   /   ODADAN AYRIL":tab!=0?"ESC   /   GERİ":net.Status,17,Pale);
            if(tab==0)return;
            Fill(new Rect(480,86,730,540),Dark);
            Fill(new Rect(480,86,730,5),Orange);
            if(tab==3) { Garage(); return; }
            if(tab==4) { Equipment(); return; }
            if(tab==5)
            {
                Label(new Rect(516,112,650,54),"TEK KİŞİLİK YARIŞ",32,Color.white,true);
                Label(new Rect(516,182,650,42),"3 TUR    /    3 RAKİP    /    1 ZORUNLU PİT",22,Orange);
                Label(new Rect(516,256,660,40),"W gaz, S fren, A ve D yön. Tab ile mühendise bak.",19,Pale);
                Label(new Rect(516,308,660,40),"Sağdaki yeşil şeride 100 km/sa veya altında gir.",19,Pale);
                Label(new Rect(516,360,660,40),"Kutuda boşlukla dur. Gerekirse S ile geri gel.",19,Pale);
                Label(new Rect(516,412,660,40),"Servisi garajda tamamlayınca kokpite dönersin.",19,Pale);
                if(free && Button(518,535,650,"YARIŞI BAŞLAT",true)) BeginRace(false,Orange);
                return;
            }
            Label(new Rect(515,110,650,52),tab==1?"MULTIPLAYER":"AYARLAR",36,Color.white,true);
            if(tab==1) Rooms();
            else
            {
                var level=AudioListener.volume;
                var sens=GameInput.I.mouseSensitivity;
                Label(new Rect(520,164,300,34),"SES     %"+Mathf.RoundToInt(level*100),20,Pale);
                var v=GUI.HorizontalSlider(new Rect(520,204,305,30),level,0,1);
                Label(new Rect(855,164,340,34),"FARE HASSASİYETİ     "+sens.ToString("F3"),20,Pale);
                var m=GUI.HorizontalSlider(new Rect(855,204,305,30),sens,.02f,.2f);
                if(v!=level) PlayerPrefs.SetFloat("pit.volume",AudioListener.volume=v);
                if(m!=sens) PlayerPrefs.SetFloat("pit.look",GameInput.I.mouseSensitivity=m);
                VoiceSettings();
                if(Button(520,535,230,"GERİ"))tab=net.Waiting?1:0;
            }
        }

        void VoiceSettings()
        {
            Label(new Rect(520,244,655,34),"SESLİ SOHBET    /    BAS KONUŞ",18,Orange);
            bool mic=VoicePrefs.Mic, muted=VoicePrefs.Muted;
            if(Button(518,284,324,mic?"MİKROFON    AÇIK":"MİKROFON    KAPALI",mic)) VoicePrefs.Mic=!mic;
            if(Button(852,284,324,binding?"BİR TUŞA BAS":"KONUŞ TUŞU    "+VoicePrefs.TalkLabel,binding)) binding=!binding;
            if(Button(518,346,324,muted?"ARKADAŞ    SESSİZ":"ARKADAŞ    DUYULUYOR",muted)) VoicePrefs.Muted=!muted;
            Label(new Rect(866,346,320,52),binding?"ESC   /   VAZGEÇ":"Yalnız tuş basılıyken ses gider.",17,Pale);
            float level=VoicePrefs.Volume, reach=VoicePrefs.Cutoff;
            Label(new Rect(520,408,300,34),"ARKADAŞ SESİ     %"+Mathf.RoundToInt(level*100),20,Pale);
            float v=GUI.HorizontalSlider(new Rect(520,448,305,30),level,0,1);
            Label(new Rect(855,408,340,34),"DUYMA MESAFESİ     "+Mathf.RoundToInt(reach)+" M",20,Pale);
            float r=GUI.HorizontalSlider(new Rect(855,448,305,30),reach,VoiceMix.MinCutoff,VoiceMix.MaxCutoff);
            if(v!=level) VoicePrefs.Volume=v;
            if(r!=reach) VoicePrefs.Cutoff=r;
        }

        internal void StartRun(ServicePlan selected, int length)
        {
            if(net.Busy || net.InRoom || net.SoloRace || session.ViewingGuestStream) return;
            Play();
            session.StartPractice(selected, length);
        }

        void Equipment()
        {
            Label(new Rect(512,100,650,46),"GARAJ AYARLARI",32,Color.white,true);
            Label(new Rect(518,151,655,34),"Seçtiğin ayarlar tüm seri boyunca geçerli.",18,Pale);
            void Toggle(int i, BayOptions option, string label, string hint)
            {
                int y = 191 + i*63;
                bool on = draft.Has(option);
                if(Button(518,y,278,label + (on ? "    AÇIK" : "    KAPALI"),on))
                    draft.Options ^= option;
                Label(new Rect(810,y,380,52),hint,17,Pale);
            }
            Toggle(0,BayOptions.Heater,"ISITICI","Raftaki yeni lastiği E ile ısıt.");
            Toggle(1,BayOptions.Gauge,"BASINÇ","Rafta E ile ölç, gerekirse ayarla.");
            Toggle(2,BayOptions.Inspect,"TEŞHİS","İş listesini kontrol masasından al.");
            Toggle(3,BayOptions.SharedAir,"ORTAK HAVA","İki tabanca aynı depodan beslenir.");
            Toggle(4,BayOptions.Breaker,"ARIZA","İlk kullanımda kompresör durur.");
            if(Button(518,537,324,"ARAÇ DURUMUNA DÖN",true)) tab=3;
            if(Button(852,537,324,"HEPSİNİ KAPAT")) draft.Options=BayOptions.None;
        }

        void Garage()
        {
            Label(new Rect(512,100,370,46),"ARAÇ DURUMU",32,Color.white,true);
            if (Button(930,104,245,"KARIŞTIR")) draft=ServicePlan.Shuffle(draft);
            Label(new Rect(516,151,650,34),"Aşınma %75 ve üstü değişir.  %60 altı yakıt tamamlanır.",18,Pale);
            for(int i=0;i<4;i++)
            {
                int wear=draft.Wear[i];
                string state=wear==100 ? "PATLAK" : "%" + wear;
                if(Button(518+334*(i%2),191+59*(i/2),324,
                    ServicePlan.Corners[i]+"    "+state,draft.Replace(i)))
                    draft.Wear[i]=(wear+20)%120;
            }
            if(Button(518,315,324,draft.Front?"ÖN KANAT    HASARLI":"ÖN KANAT    SAĞLAM",draft.Front))
                draft.Front=!draft.Front;
            if(Button(852,315,324,draft.Rear?"ARKA KANAT    HASARLI":"ARKA KANAT    SAĞLAM",draft.Rear))
                draft.Rear=!draft.Rear;
            if(Button(518,377,324,"YAKIT    %"+draft.Fuel,draft.Refuel)) draft.Fuel=(draft.Fuel+20)%120;
            if(Button(852,377,324,series==1?"TEK ARAÇ":series==3?"3 ARAÇ":"SONSUZ"))
                series=series==1?3:series==3?0:1;
            Label(new Rect(518,437,655,36),draft.Jobs==0?"En az bir servis ihtiyacı seç.":draft.Summary(),20,Orange);
            if(Button(518,476,324,"GARAJ AYARLARI",draft.Options != BayOptions.None)) tab=4;
            Label(new Rect(860,476,320,52),series==1?"R ile tekrar dene.":"Sonraki araçlar karışık gelir.",18,Pale);
            GUI.enabled=!net.Busy && draft.Jobs>0;
            if(Button(518,537,324,"ANTRENMANI BAŞLAT",true)) StartRun(draft,series);
            GUI.enabled=!net.Busy;
            if(Button(852,537,324,"KLASİK İKİ PİT")) StartRun(null,0);
            GUI.enabled=true;
        }

        void Rooms()
        {
            Label(new Rect(520,162,655,40),net.InRoom?"ORTAK PİT    /    "+(net.HasPeer?"2/2":"1/2"):"STEAM ARKADAŞLARININ ODALARI",18,Orange);
            if (!net.InRoom || net.Hosting)
            {
                var rig = session.GetComponent<CoopRig>();
                if(Button(845,455,330,rig.LongRescue ? "KASK  /  E + 5 SN" : "KASK  /  E + 2 SN",rig.LongRescue))
                    rig.LongRescue = !rig.LongRescue;
            }
            if(net.InRoom)
            {
                void Member(float y,string role,string name,string state,bool active)
                {
                    Fill(new Rect(518,y,658,76),new Color(.09f,.14f,.23f));
                    Fill(new Rect(518,y,5,76),active?Orange:Pale);
                    Label(new Rect(538,y+6,396,24),role,15,Pale);
                    Label(new Rect(538,y+29,404,40),name,23,Color.white,true);
                    Label(new Rect(949,y+17,218,42),state,17,active?Orange:Pale);
                }
                Member(211,net.Hosting?"EV SAHİBİ   /   SEN":"EV SAHİBİ",net.HostName,
                    net.Playing?"PİTTE":"HAZIR",true);
                Member(296,net.Hosting?"MİSAFİR":"MİSAFİR   /   SEN",net.HasPeer?net.GuestName:"Boş koltuk",
                    !net.HasPeer?"DAVET BEKLİYOR":net.Playing?"PİTTE":net.GuestReady?"HAZIR":"BEKLİYOR",
                    net.HasPeer && (net.Playing || net.GuestReady));
                string hint=net.Playing?net.Status:!net.HasPeer?"Bir Steam arkadaşını davet et.":
                    net.GuestReady?"Ev sahibi ortak servisi başlatabilir.":"Misafirin hazır olması bekleniyor.";
                Label(new Rect(520,382,651,50),hint,20,Color.white);
                Label(new Rect(520,455,320,52),"KLASİK   /   İKİ PİT",18,Pale);
                if(net.Playing)
                {
                    if(Button(520,535,300,"PİTE DÖN"))Play();
                }
                else if(net.Hosting)
                {
                    GUI.enabled=net.CanStart;
                    if(Button(520,535,300,"SERVİSİ BAŞLAT",net.CanStart)) net.StartMatch();
                    GUI.enabled=true;
                }
                else if(Button(520,535,340,net.GuestReady?"HAZIRLIĞI GERİ AL":"HAZIRIM",!net.GuestReady))
                    net.ToggleReady();
                if(net.Hosting && !net.HasPeer && Button(845,535,330,"ARKADAŞ DAVET ET")) net.InviteFriend();
                if(!net.Playing) Label(new Rect(490,639,725,40),net.Status,16,Pale);
                return;
            }
            int count=net.Rooms.Count;
            page=Mathf.Clamp(page,0,Mathf.Max(0,(count-1)/4));
            if(count==0)Label(new Rect(520,270,650,45),net.Online?"Aynı sürümde açık arkadaş odası bulunamadı":"Steam bağlantısı bekleniyor",22,Pale);
            GUI.enabled=!net.Busy;
            for(int i=0;i<4 && page*4+i<count;i++)
            {
                var room=net.Rooms[page*4+i];
                int y=212+i*60;
                Label(new Rect(520,y,362,52),room.Item1,22,Color.white);
                Label(new Rect(895,y,80,52),"1/2",20,Pale);
                if(Button(985,y,174,"KATIL"))net.JoinRoom(room.Item2);
            }
            if(page>0 && Button(520,456,130,"ÖNCEKİ"))page--;
            if((page+1)*4<count && Button(680,456,145,"SONRAKİ"))page++;
            if(Button(520,535,245,"ODA KUR",true))net.HostRoom();
            if(Button(790,535,195,"YENİLE"))net.RefreshRooms();
            GUI.enabled=true;
            if(Button(1010,535,150,"GERİ"))tab=0;
            Label(new Rect(490,639,725,40),net.Status??"",16,Color.white);
        }

        void OnDestroy(){if(shade)Destroy(shade);}
    }
}
#endif
