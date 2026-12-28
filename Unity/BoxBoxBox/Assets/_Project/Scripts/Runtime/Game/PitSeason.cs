using UnityEngine;

namespace BoxBoxBox
{
    // Solo progression. Team colours are cosmetic and have no effect on the co-op roles.
    internal sealed class PitSeason
    {
        const string Key = "bbb.solo.v1.";
        static readonly (string name, Color color, int points)[] Teams =
        {
            ("MANDALİNA", new Color(1f,.42f,.075f), 0),
            ("OKYANUS", new Color(.1f,.58f,1f), 0),
            ("NANE", new Color(.15f,.85f,.62f), 2),
            ("KİRAZ", new Color(1f,.19f,.31f), 5),
            ("LEYLAK", new Color(.74f,.49f,1f), 9)
        };
        static readonly Color Orange = Teams[0].color;
        static readonly Color Ink = new(.04f,.07f,.12f);
        static readonly Color Slate = new(.09f,.14f,.23f);
        static readonly Color Pale = new(.73f,.8f,.91f);

        internal Font Font;
        GUIStyle style;
        bool loaded, transient, pending;
        RaceWeather weather, lastWeather, started;
        int points, finishes, team;
        float lastPit, bestPit;
        internal RaceWeather WeatherMode { get { Load(); return weather; } }
        internal Color TeamColor { get { Load(); return Teams[team].color; } }

        // Keep PlayerPrefs access out of MonoBehaviour field initializers and batch checks.
        void Load()
        {
            if (loaded && transient == PitStopSession.NoSave) return;
            loaded = true;
            transient = PitStopSession.NoSave;
            pending = false;
            points = transient ? 0 : Mathf.Max(0,PlayerPrefs.GetInt(Key+"points"));
            finishes = transient ? 0 : Mathf.Max(0,PlayerPrefs.GetInt(Key+"finishes"));
            lastPit = transient ? 0 : PlayerPrefs.GetFloat(Key+"lastPit");
            bestPit = transient ? 0 : PlayerPrefs.GetFloat(Key+"bestPit");
            weather=CircuitConditions.Read(transient ? 0 : PlayerPrefs.GetInt(Key+"rain"));
            lastWeather=CircuitConditions.Read(transient ? 0 : PlayerPrefs.GetInt(Key+"lastRain"));
            team = transient ? 0 : PlayerPrefs.GetInt(Key+"team");
            if (team<0 || team>=Teams.Length || Teams[team].points>points) team=0;
        }

        void SaveSelection()
        {
            if (transient) return;
            PlayerPrefs.SetInt(Key+"team",team);
            PlayerPrefs.SetInt(Key+"rain",(int)weather);
        }

        internal void Cancel() => pending=false;

        internal void Finish(float pitSeconds)
        {
            Load();
            if (!pending) return;
            pending=false;
            if (pitSeconds<=0 || float.IsNaN(pitSeconds) || float.IsInfinity(pitSeconds)) return;
            finishes++;
            lastWeather=started;
            points+=CircuitConditions.Reward(lastWeather);
            lastPit=pitSeconds;
            if (bestPit<=0 || lastPit<bestPit) bestPit=lastPit;
            if (transient) return;
            PlayerPrefs.SetInt(Key+"points",points);
            PlayerPrefs.SetInt(Key+"finishes",finishes);
            PlayerPrefs.SetFloat(Key+"lastPit",lastPit);
            PlayerPrefs.SetFloat(Key+"bestPit",bestPit);
            PlayerPrefs.SetInt(Key+"lastRain",(int)lastWeather);
            PlayerPrefs.Save();
        }

        static void Fill(Rect box, Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=old;
        }

        void Text(Rect box,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            style ??= new GUIStyle(GUI.skin.label) { padding=new RectOffset(), wordWrap=false,
                clipping=TextClipping.Clip };
            style.font=Font;
            style.fontSize=size;
            style.alignment=align;
            style.fontStyle=size>=22 ? FontStyle.Italic : FontStyle.Normal;
            style.normal.textColor=color;
            var content=new GUIContent(value);
            float width=style.CalcSize(content).x;
            if (width>box.width) style.fontSize=Mathf.Max(12,Mathf.FloorToInt(size*box.width/width));
            GUI.Label(box,content,style);
        }

        bool Weather(Rect box,RaceWeather mode)
        {
            bool hover=GUI.enabled && box.Contains(Event.current.mousePosition);
            bool selected=mode==weather;
            Fill(box,hover ? Orange : selected ? new Color(.16f,.23f,.33f) : Slate);
            if (selected) Fill(new Rect(box.x,box.y,6,box.height),hover ? Ink : Orange);
            Text(new Rect(box.x+14,box.y,box.width-91,box.height),CircuitConditions.Name(mode),
                18,hover ? Ink : Color.white);
            Text(new Rect(box.xMax-78,box.y,66,box.height),"+"+CircuitConditions.Reward(mode)+" PUAN",
                15,hover ? Ink : Orange,TextAnchor.MiddleRight);
            return GUI.Button(box,GUIContent.none,GUIStyle.none);
        }

        // The caller supplies the dark panel, menu font and Escape navigation.
        internal bool Draw(Rect area)
        {
            Load();
            const float pad=24;
            float x=area.x+pad, y=area.y, width=area.width-2*pad;
            Rect Row(float top,float height) => new(x,y+top,width,height);
            Text(new Rect(x,y,width-182,52),"TEK KİŞİLİK YARIŞ",30,Color.white);
            Text(new Rect(x+width-180,y,180,52),points+" PUAN",22,Orange,TextAnchor.MiddleRight);

            Fill(Row(58,74),Slate);
            string summary=finishes==0 ? "3 TUR    /    1 ZORUNLU PİT"
                : $"SON YARIŞ    /    {CircuitConditions.Name(lastWeather)}    +{CircuitConditions.Reward(lastWeather)} PUAN";
            Text(new Rect(x+16,y+62,width-32,31),summary,18,Color.white);
            string record=finishes==0 ? "Yarışı tamamla, puan topla ve yeni takım renklerini aç."
                : $"{finishes} finiş     /     Son pit {lastPit:F2} sn     /     En iyi pit {bestPit:F2} sn";
            Text(new Rect(x+16,y+93,width-32,30),record,16,Pale);

            Text(Row(141,32),"PİST KOŞULLARI",17,Orange);
            float third=(width-16)/3;
            for(int i=0;i<3;i++)
                if(Weather(new Rect(x+i*(third+8),y+176,third,50),(RaceWeather)i))
                { weather=(RaceWeather)i; SaveSelection(); }
            Text(Row(229,32),weather==RaceWeather.Changing ? "İlk tur kuru başlar. Pit girişinden önce yağmur gelir." :
                weather==RaceWeather.Rain ? "Mavi su birikintilerinde gaz kes ya da kuru çizgiyi seç."
                : "Kuru zeminde tutuş daha yüksek. İlk yarış için ideal.",16,Pale);

            Text(Row(270,32),"TAKIM RENGİ    /    "+Teams[team].name,17,Orange);
            float swatch=(width-4*8)/Teams.Length;
            int next=-1;
            for (int i=0;i<Teams.Length;i++)
            {
                var item=Teams[i];
                var box=new Rect(x+i*(swatch+8),y+306,swatch,66);
                bool unlocked=points>=item.points;
                if (!unlocked && next<0) next=i;
                bool hot=GUI.enabled && unlocked && box.Contains(Event.current.mousePosition);
                Fill(box,team==i ? Color.white : hot ? Orange : Slate);
                Fill(new Rect(box.x+5,box.y+5,swatch-10,28),unlocked ? item.color : Color.Lerp(Ink,item.color,.5f));
                Text(new Rect(box.x+4,box.y+33,swatch-8,32),unlocked ? item.name : item.points+" PUAN",
                    15,team==i || hot ? Ink : unlocked ? Color.white : Pale,TextAnchor.MiddleCenter);
                if (unlocked && GUI.Button(box,GUIContent.none,GUIStyle.none))
                {
                    team=i;
                    SaveSelection();
                }
            }
            Fill(Row(386,5),Slate);
            float progress=next<0 ? 1 : Mathf.InverseLerp(Teams[next-1].points,Teams[next].points,points);
            Fill(new Rect(x,y+386,width*progress,5),Teams[team].color);
            Text(Row(395,32),next<0 ? "Tüm takım renkleri açık."
                : $"Sıradaki renk    /    {Teams[next].name}    /    {Teams[next].points-points} puan kaldı",16,Pale);

            var start=Row(440,54);
            bool over=GUI.enabled && start.Contains(Event.current.mousePosition);
            Fill(start,over ? Color.white : Orange);
            Text(start,"YARIŞI BAŞLAT",23,Ink,TextAnchor.MiddleCenter);
            if (!GUI.Button(start,GUIContent.none,GUIStyle.none)) return false;
            started=weather;
            pending=true;
            return true;
        }
    }
}
