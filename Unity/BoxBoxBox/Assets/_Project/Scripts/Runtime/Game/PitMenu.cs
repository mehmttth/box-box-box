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
        Canvas hud;
        Font font;
        Texture2D shade;
        bool visible, playing, connected, binding;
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

        void Update()
        {
            if(net.InRoom && !connected) { connected=true; Play(); }
            if(!net.InRoom && connected) { connected=false; Open(); }
            if(!visible || tab!=2) binding=false;
            if(binding) { binding=!VoicePrefs.Bind(); return; }
            if(!GameInput.I.PauseDown) return;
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
            if(!session.ViewingGuestStream && Button(64,322,340,"GARAJ ANTRENMANI",tab==3)) tab=3;
            if(Button(64,380,340,playing?"DEVAM ET":"OYNA",tab==0) && !net.Busy) Play();
            if(Button(64,444,340,"MULTIPLAYER",tab==1))
            {
                tab=1; page=0;
                if(!net.InRoom) net.RefreshRooms();
            }
            if(Button(64,508,340,"AYARLAR",tab==2))tab=2;
            if(net.InRoom)
            {
                if(Button(64,572,340,"ODADAN AYRIL"))net.LeaveRoom();
            }
            else if(Button(64,572,340,"ÇIKIŞ")) Application.Quit();
            Label(new Rect(64,658,1100,32),tab!=0?"ESC   /   GERİ":net.Status??"",17,Pale);
            if(tab==0)return;
            Fill(new Rect(480,86,730,540),Dark);
            Fill(new Rect(480,86,730,5),Orange);
            if(tab==3) { Garage(); return; }
            if(tab==4) { Equipment(); return; }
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
                if(Button(520,535,230,"GERİ"))tab=0;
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
            if(net.Busy || session.ViewingGuestStream) return;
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
            if (!session.ViewingGuestStream)
            {
                var rig = session.GetComponent<CoopRig>();
                if(Button(845,455,330,rig.LongRescue ? "KASK  /  E + 5 SN" : "KASK  /  E + 2 SN",rig.LongRescue))
                    rig.LongRescue = !rig.LongRescue;
            }
            if(net.InRoom)
            {
                Label(new Rect(520,252,645,50),net.Linked?"Ekip hazır":net.HasPeer?"Arkadaşın odada, bağlantı kuruluyor":"Arkadaşının katılması bekleniyor",23,Color.white);
                if(Button(520,535,300,"PİTE DÖN"))Play();
                if(net.Hosting && !net.HasPeer && Button(845,535,330,"ARKADAŞ DAVET ET")) net.InviteFriend();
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