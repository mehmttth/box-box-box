using UnityEngine;

namespace BoxBoxBox
{
    // Read-only crew monitor. Calls, race timing and controls belong to the host/transport.
    internal sealed class CrewDashboard
    {
        const float LapLength=RaceLoop.Length, Entry=RaceLoop.Entry;
        const int Laps=RaceLoop.TeamLaps;
        static readonly Color Ink = new(.034f,.062f,.115f);
        static readonly Color Panel = new(.066f,.108f,.18f);
        static readonly Color Line = new(.16f,.23f,.33f);
        static readonly Color Pale = new(.73f,.8f,.91f);
        static readonly Color Orange = new(1f,.42f,.075f);
        static readonly Color Mint = new(.29f,.9f,.72f);
        static readonly Color Blue = new(.29f,.73f,1f);
        static readonly Color White = Color.white;
        GUIStyle style;
        EngineerMap overview;
        static readonly string[] Legend={"P","A","B","C"};
        static readonly Color[] CarColors={Orange,Blue,Mint,new Color(1,.77f,.94f)};
        CrewServiceBrief plan;
        EngineerWindow window;
        ulong planRace;
        uint planSequence;

        static void Fill(float x,float y,float w,float h,Color color)
        {
            if(w<=0) return;
            GUI.color=color;
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color=White;
        }

        void Text(float x,float y,float w,float h,string text,int size,Color color,bool right=false,bool italic=false)
        {
            style.alignment=right?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            style.fontSize=size;
            style.fontStyle=italic?FontStyle.Italic:FontStyle.Normal;
            style.normal.textColor=color;
            GUI.Label(new Rect(x,y,w,h),text,style);
        }

        static string Clock(float time)
        {
            int tenths=Mathf.FloorToInt(Mathf.Max(0,time)*10);
            return $"{tenths/600:00}:{tenths/10%60:00}.{tenths%10}";
        }

        internal void Draw(Font font,int localSlot,bool hasData,CrewRaceState state,bool requested,CrewLink run,string radioKey)
        {
            if(Event.current.type!=EventType.Repaint) return;
            int depth=GUI.depth;
            var matrix=GUI.matrix;
            var color=GUI.color;
            var content=GUI.contentColor;
            try
            {
                GUI.depth=-100;
                GUI.matrix=Matrix4x4.identity;
                GUI.contentColor=White;
                Fill(0,0,Screen.width,Screen.height,Ink);
                float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
                GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2),
                    Quaternion.identity,Vector3.one*scale);
                style??=new GUIStyle(GUI.skin.label) { clipping=TextClipping.Clip,wordWrap=false,padding=new RectOffset() };
                style.font=font;
                string role=localSlot switch { 0=>"PİLOT", 1=>"YARIŞ MÜHENDİSİ", 2=>"MEKANİKER  01", _=>"MEKANİKER  02" };
                if(run.Roles.Driver!=0 && localSlot!=0) role+="    /    PİLOT M"+(run.Roles.Driver-1);
                for(int i=0;i<6;i++) Fill(48+12*i,39+12*(i%2),12,12,Orange);
                Text(140,24,240,54,"BOX BOX BOX!",31,White,italic:true);
                Text(392,24,390,54,role,run.Roles.Driver!=0?19:24,Orange);
                Text(810,24,422,54,run.Slot==0?"ESC   /   YARIŞI BIRAK       F8   /   AYRIL":"F8   /   ODADAN AYRIL",16,Pale,true);
                if(!hasData)
                {
                    Fill(48,312,6,90,Orange);
                    Text(80,308,1100,56,"YARIŞ VERİSİ BEKLENİYOR",36,White,italic:true);
                    Text(80,364,1100,38,"Ev sahibinden güncel bilgiler geldiğinde ekran yenilenecek.",21,Pale);
                    return;
                }
                Overview(state);
                if(CrewServiceBrief.Available(state,localSlot) && (planRace!=state.Epoch || planSequence!=state.Sequence))
                {
                    window=EngineerWindow.For(state,localSlot,out plan);
                    planRace=state.Epoch;
                    planSequence=state.Sequence;
                }
                if(localSlot==1) EngineerTrack(state);
                else Track(state);
                Vehicle(state);
                Pit(state,localSlot==1,requested);
                Brief(state,localSlot,run,radioKey);
            }
            finally
            {
                GUI.matrix=matrix;
                GUI.color=color;
                GUI.contentColor=content;
                GUI.depth=depth;
            }
        }

        void Overview(CrewRaceState s)
        {
            Fill(48,92,1184,88,Panel);
            string phase=s.Paused?"DURAKLATILDI":s.Stage switch
            {
                CrewStage.Grid=>"START DİZİLİŞİ", CrewStage.Driving=>"PİSTTE",
                CrewStage.Parking=>"PİT YOLUNDA", CrewStage.Service=>"SERVİSTE", _=>"DAMA BAYRAĞI"
            };
            void Stat(int x,int width,string key,string value,Color tone)
            {
                Text(x,102,width,23,key,15,Pale);
                Text(x,124,width,46,value,29,tone,italic:true);
            }
            Stat(70,160,"SIRA",$"P{s.Position} / 4",White);
            Stat(242,173,s.Lap>Laps?"EK TUR":"TUR",s.Lap>Laps?$"{s.Lap}":$"{s.Lap} / {Laps}",White);
            Stat(425,194,"YARIŞ SÜRESİ",Clock(s.Elapsed),White);
            Stat(631,155,"HIZ   /   km/sa",s.Speed.ToString(),White);
            if(s.Weather==RaceWeather.Changing && !s.Wet)
                Stat(800,150,"YAĞMURA",$"{Mathf.CeilToInt(s.RainIn)} m",Blue);
            else Stat(800,150,"ZEMİN",s.Surface,s.Wet?Blue:White);
            Stat(961,262,"DURUM",phase,s.Paused?Orange:Mint);
        }

        static void Segment(EngineerMap.Point a,EngineerMap.Point b,float width,Color color)
        {
            float dx=b.X-a.X,dy=b.Y-a.Y;
            var saved=GUI.matrix;
            GUI.matrix=saved*Matrix4x4.TRS(new Vector3(a.X,a.Y,0),
                Quaternion.Euler(0,0,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg),Vector3.one);
            Fill(-.5f,-width*.5f,Mathf.Sqrt(dx*dx+dy*dy)+1,width,color);
            GUI.matrix=saved;
        }

        void EngineerTrack(CrewRaceState s)
        {
            overview??=new EngineerMap();
            var map=overview;
            map.Locate(s);
            Fill(48,196,740,216,Panel);
            Text(70,205,266,32,"PİST   /   1.600 m",19,White);
            Text(337,205,429,32,"GİRİŞ   1.360 m      /      KUTU   1.430 m",16,Pale,true);
            var saved=GUI.matrix;
            GUI.matrix=saved*Matrix4x4.Translate(new Vector3(88,254,0));
            for(int i=1;i<map.Road.Length;i++) Segment(map.Road[i-1],map.Road[i],5,Pale);
            Segment(map.Entry,map.Box,5,Mint);
            void Gate(EngineerMap.Point p,float x,string label,Color color)
            {
                Segment(p,new EngineerMap.Point(x,91),2,color);
                Fill(p.X-2,p.Y-7,4,14,color);
                Text(x-23,91,56,23,label,13,color);
            }
            Gate(map.Road[0],4,"START",Pale);
            Gate(map.Entry,map.Entry.X-18,"GİRİŞ",Mint);
            Gate(map.Box,map.Box.X+15,"KUTU",Mint);
            Gate(map.Road[map.Road.Length-1],EngineerMap.Width-4,"FİNİŞ",Pale);
            for(int i=3;i>=0;i--) Segment(map.Pins[i],map.Tags[i],2,CarColors[i]);
            for(int i=3;i>=0;i--)
            {
                var p=map.Pins[i]; var tag=map.Tags[i]; var color=CarColors[i];
                Fill(p.X-6,p.Y-6,12,12,Ink);
                Fill(p.X-4,p.Y-4,8,8,color);
                Fill(tag.X-10,tag.Y-10,20,20,color);
                Text(tag.X-5,tag.Y-10,16,20,Legend[i],14,Ink);
            }
            GUI.matrix=saved;
            for(int i=0;i<4;i++)
            {
                float x=68+i*176;
                float d=map.Distances[i];
                int lap=i==0?s.Lap:1+Mathf.FloorToInt(d/LapLength);
                string position=map.Finished[i]?"FİNİŞ":$"T{lap}   {Mathf.FloorToInt(CircuitMap.Wrap(d))} m";
                Text(x,371,49,33,i==0?"PİLOT":Legend[i],15,CarColors[i]);
                Text(x+51,371,124,33,position,16,White);
            }
        }

        void Track(CrewRaceState s)
        {
            Fill(48,196,740,216,Panel);
            Text(70,205,380,34,"TUR İÇİ KONUM",19,White);
            Text(430,205,335,34,"PİT  1360 m     /     TUR  1600 m",16,Pale,true);
            const float x=169, w=444;
            float pit=x+w*Entry/LapLength;
            for(int i=1;i<=2;i++) Fill(x+w*i/3,248,1,144,Line);
            Fill(pit-1,248,2,144,Orange);
            void Lane(int y,string name,float distance,Color tint,bool finished)
            {
                float offset=finished?LapLength:Mathf.Repeat(distance,LapLength);
                int lap=1+Mathf.FloorToInt(distance/LapLength);
                float span=w*offset/LapLength;
                Text(70,y,92,32,name,17,tint);
                Fill(x,y+13,w,6,Line);
                Fill(x,y+13,span,6,tint);
                Fill(x+span-8,y+5,16,22,Ink);
                Fill(x+span-5,y+8,10,16,tint);
                Text(624,y,141,32,finished?"FİNİŞ":$"T{lap}   {Mathf.FloorToInt(offset)} m",17,tint,true);
            }
            Lane(246,"PİLOT",s.Progress,Orange,s.Stage==CrewStage.Finish);
            Lane(286,"BOT A",s.BotA,Pale,s.BotA>=Laps*LapLength);
            Lane(326,"BOT B",s.BotB,Pale,s.BotB>=Laps*LapLength);
            Lane(366,"BOT C",s.BotC,Pale,s.BotC>=Laps*LapLength);
        }

        void Vehicle(CrewRaceState s)
        {
            Fill(808,196,424,364,Panel);
            Text(830,205,386,34,s.Stage==CrewStage.Service?"PİT GİRİŞİNDE ARAÇ":"ARAÇ DURUMU",19,White);
            void Meter(int x,int y,string key,int value,bool alert,string suffix)
            {
                Color tone=alert?Orange:Mint;
                Text(x,y,101,32,key,16,Pale);
                Text(x+102,y,75,32,suffix==null?$"%{value}":$"{value}{suffix}",19,tone,true);
                Fill(x,y+36,177,7,Line);
                Fill(x,y+36,177*Mathf.Clamp01(value/(suffix==null?100f:130f)),7,tone);
            }
            Meter(830,247,"YAKIT",s.Fuel,s.Fuel<ServicePlan.FuelLimit,null);
            Meter(1032,247,"MOTOR",s.Heat,s.Heat>112,"°C");
            Text(830,303,376,34,$"LASTİK AŞINMASI     /     DEĞİŞİM  %{ServicePlan.WearLimit}+",16,White);
            Meter(830,342,"SOL ÖN",s.LF,s.LF>=ServicePlan.WearLimit,null);
            Meter(1032,342,"SAĞ ÖN",s.RF,s.RF>=ServicePlan.WearLimit,null);
            Meter(830,402,"SOL ARKA",s.LR,s.LR>=ServicePlan.WearLimit,null);
            Meter(1032,402,"SAĞ ARKA",s.RR,s.RR>=ServicePlan.WearLimit,null);
            Fill(830,469,379,1,Line);
            void Wing(int x,string key,bool damaged)
            {
                Text(x,482,178,26,key,16,Pale);
                Text(x,509,178,34,damaged?"HASARLI":"SAĞLAM",20,damaged?Orange:Mint);
            }
            Wing(830,"ÖN KANAT",s.Front);
            Wing(1032,"ARKA KANAT",s.Rear);
        }

        void Pit(CrewRaceState s,bool engineer,bool requested)
        {
            Fill(48,428,740,132,Panel);
            if(s.Stage==CrewStage.Service)
            {
                Text(70,439,385,35,"PİT SÜRESİ",17,Pale);
                Text(70,471,360,56,Clock(s.PitTime),40,White,italic:true);
                Text(414,459,351,56,$"{s.Done} / {s.Jobs}   İŞ TAMAM",25,Mint,true);
                Fill(70,533,695,9,Line);
                if(s.Jobs>0) Fill(70,533,695*Mathf.Clamp01((float)s.Done/s.Jobs),9,Mint);
                return;
            }
            bool parking=s.Stage==CrewStage.Parking;
            bool finished=s.Stage==CrewStage.Finish;
            bool canCall=engineer && s.CanCall;
            float offset=Mathf.Repeat(s.Progress,LapLength);
            int remaining=Mathf.CeilToInt(RaceLoop.ToEntry(s.Progress));
            string title=finished?"YARIŞ BİTTİ":s.Serviced?"SERVİS TAMAM":parking?"PİT YOLU":
                s.Reply==PitReply.StayOut?"PİLOT PİSTTE KALIYOR":
                s.Reply==PitReply.BoxThisLap?"PİLOT PİTE GİRİYOR":
                s.Box?"HAZIRLIK PAYLAŞILDI":"ZORUNLU PİT";
            string detail=finished?$"Finiş sırası   P{s.Position}":s.Serviced?"Pilot finişe gidiyor.":parking?
                "Pilot kutuya yanaşıyor.":$"Girişe {remaining} m"+(offset>=Entry?"   ·   Sonraki tur":"");
            if(!canCall)
            {
                Text(70,442,398,48,title,s.Box?23:29,s.Serviced || s.Reply==PitReply.BoxThisLap?Mint:Orange,italic:true);
                Text(70,491,413,48,detail,21,White);
                return;
            }
            string traffic=window.Traffic switch
            {
                ExitTraffic.Clear=>"AÇIK", ExitTraffic.Nearby=>"YAKIN RAKİP",
                ExitTraffic.OtherLap=>"TUR TRAFİĞİ", ExitTraffic.Waiting=>"RAKİP PİTTE",
                _=>"BEKLEMEDE"
            };
            Text(70,435,403,35,"PİT PENCERESİ   /   "+traffic,20,
                window.Traffic==ExitTraffic.Clear && window.Reason==StopReason.None?Mint:Orange,italic:true);
            Text(70,472,399,32,window.Estimated?$"Giriş {remaining} m    ·    Servis ~{window.Service} sn":detail,18,White);
            Text(472,435,295,29,title,15,Pale);
            Fill(473,468,37,37,Orange);
            Text(484,468,26,37,"B",21,Ink);
            Text(524,468,240,37,requested!=s.Box?"GÖNDERİLİYOR":requested?"NOTU GERİ AL":"HAZIRLIĞI PAYLAŞ",17,White);
            Fill(70,513,695,1,Line);
            if(!window.Estimated)
            {
                Text(70,518,694,34,"Çıkış farkları yarış hızında hesaplanır.",16,Pale);
                return;
            }
            Text(70,518,177,34,"ŞİMDİ / ÇIKIŞ  (+ önde)",14,Pale);
            void Gap(int x,string car,EngineerWindow.Rival r)
            {
                string value=r.AlreadyFinished?"FİNİŞ":
                    $"{r.Now:+0;-0;0} / {r.Label}";
                Text(x,518,172,34,car+"  "+value,15,r.Traffic==ExitTraffic.Clear?White:Orange);
            }
            Gap(253,"A",window.A); Gap(426,"B",window.B); Gap(599,"C",window.C);
        }

        void Brief(CrewRaceState s,int slot,CrewLink run,string radioKey)
        {
            string text;
            if(s.Paused && run.Roles.Driver!=0) text="Araç durdu. Pilot devri için ekip bağlantıları doğrulanıyor.";
            else if(s.Paused) text="Yarış duraklatıldı. Ev sahibinin devam etmesini bekle.";
            else if(slot>=2 && run.Transfer!=null && s.CanCall)
                text=run.Roles.Candidate==run.Slot
                    ?(run.Roles.Agreed?"Pilot onayladı.":"Pilot onayı bekleniyor.")+$"    ·    {run.Roles.EntryLap}. turda parkta değişim    ·    H  Vazgeç"
                    :run.Roles.Candidate!=0?"Diğer mekaniker pilot değişimi istedi. Sen servise hazırlan.":
                        run.Transfer.Vote!=0?"İstek gönderiliyor    ·    H  Vazgeç":"H   /   Sonraki pit girişinde pilot olmak için gönüllü ol.";
            else if(slot==0 && run.Roles.Driver!=0 && s.Stage==CrewStage.Service)
                text="Pilot sensin. Servis bitince sürüş tuşlarını bırak, sonra W ile piste dön.";
            else if(s.Stage==CrewStage.Finish) text=$"Servis {Clock(s.PitTime)}    ·    Servis dışı {Clock(s.Elapsed-s.PitTime)}    ·    Pilotun lobiye dönmesini bekle.";
            else if(s.Stage==CrewStage.Service) text=slot==0
                ?"Ekip aracı hazırlıyor. Servis bitince kokpite döneceksin."
                :"İş sayısını takip et. Çıkış için krikolar inmeli ve araç önü boşalmalı.";
            else if(s.Serviced) text="Zorunlu servis tamamlandı. Kalan turlarda pilotun sırasını takip et.";
            else if(slot==1) text="Planı ekrandan takip et. Pilota telsizle anlat. B ile garaj hazırlığını ve yazılı notu paylaş.";
            else if(run.Transfer==null) text="Yarış başlayınca garajda hazırlık yap. Pilot park edince gerçek servis listesi açılır.";
            else if(slot==2) text="Pilot durunca garaja geçeceksin. Krikoyu E ile tut, hizala ve sol tuşu basılı tutarak kaldır.";
            else text="Pilot durunca garaja geçeceksin. E ile ekipman al. Bijon ve yakıt için sol tuşu basılı tut.";
            Fill(48,578,1184,108,Panel);
            Fill(48,578,5,108,Orange);
            if(CrewServiceBrief.Available(s,slot))
            {
                string title=plan.InLane?"PİT YOLU":!s.Box?"ÖNİZLEME":
                    s.Reply==PitReply.StayOut?"ERTELENDİ":s.Reply==PitReply.BoxThisLap?"ONAYLANDI":"HAZIRLIK";
                string eta=plan.HasEta?$"~{plan.Seconds:0.0} sn":"—";
                string change=run.PlanChange(Time.realtimeSinceStartup);
                Text(70,584,290,28,change ?? $"{title}   /   TUR {plan.Lap}",16,Orange);
                Text(368,584,376,28,plan.InLane?"LASTİK":"LASTİK TAHMİNİ",16,Pale);
                Text(756,584,203,28,"KANAT",16,Pale);
                Text(976,584,232,28,plan.InLane?"YAKIT":"YAKIT TAHMİNİ",16,Pale);
                Text(70,609,290,32,(plan.InLane?"Kutu":"Giriş")+"   "+eta,20,White);
                Text(368,609,376,32,plan.TireText,19,White);
                Text(756,609,203,32,plan.WingText,19,White);
                Text(976,609,232,32,plan.FuelText,19,White);
                string channel=radioKey==null?"Telsiz kapalı. B ile paylaş, pilot Tab ile okur.":
                    $"[{radioKey}] basılı tut, pilota telsizle anlat.";
                string note=slot==1 && !plan.InLane
                    ?$"{window.Advice}    ·    {s.Surface}    ·    {channel}"
                    :plan.InLane?"Pilot durunca servis başlayacak. İş listesini araçta doğrulayın."
                    :run.Transfer!=null?text:"Tahmin hız ve hasarla değişir. Pilot sağ şeride girip kutuda durmalı.";
                Text(70,646,1140,32,note,17,Pale);
                return;
            }
            Text(70,590,1140,32,slot==0?"PİT EKİBİ":slot==1?"MÜHENDİS NOTU":"MEKANİKER NOTU",16,Orange);
            Text(70,623,1140,46,text,21,White);
        }

    }
}
