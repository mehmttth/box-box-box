using UnityEngine;
using UnityEngine.UI;

namespace BoxBoxBox
{
    /// <summary>
    /// Mechanic HUD. A bottom strip after the arcade style reference: a
    /// context bar (time left to the target, or fuel) bottom-left, the job
    /// counter, a balance bar in the centre that only shows with 2 tires,
    /// and the pit clock. Only short action-related notices appear above the crosshair.
    /// The car top view with four tire states stays top-right; the crosshair,
    /// prompts, nut ring, results and pause are unchanged.
    /// Turkish text. Built in code so it is easy to iterate.
    /// </summary>
    public sealed class PitHUD : MonoBehaviour
    {
        public PlayerHands hands;
        public PitStopSession session;
        public Camera cam;
        public Font fontBlack, fontBold, fontMedium;
        public Sprite carTopView;

        Canvas _canvas;
        RectTransform _root;

        // bottom strip
        Text _ctxLabel, _ctxValue, _count, _clock;
        Image _ctxFill, _countIcon, _marker;
        Text _markerText;
        // status
        Image[] _tireBox = new Image[4];
        Text[] _tireText = new Text[4];
        Image _jackF, _jackR;
        Text _jackFText, _jackRText, _statusFoot;
        // center
        Image _crossDot, _crossRing, _charge;
        RectTransform _promptRoot;
        PromptChip[] _chips = new PromptChip[3];
        PromptChip _main;
        RectTransform _hintRoot;
        PromptChip[] _hints = new PromptChip[3];
        Outline[] _tireOutline = new Outline[4];
        Text _nutDone, _feedback;
        Image _feedbackPanel;
        // nut ring
        RectTransform _nutRoot; Image _nutBg, _nutFill; Text _nutText;
        // balance
        RectTransform _balRoot, _balTrack; Image _balDot; Text _balText;
        // notice / results / pause
        RectTransform _results; Text _resTitle, _resTime, _resBest, _resTires, _resBadge, _again;
        Image _serviceCard;
        Text _serviceHeading;
        readonly Text[] _work = new Text[8];
        RectTransform _pause;

        class PromptChip
        {
            public RectTransform root; public Image bg, key; public Text keyText, label;
            public float height = 38f, keyH = 30f;
            string _k, _l; bool _e, _on;
            public void Set(Prompt p, Font bold)
            {
                if (p.IsValid != _on) { _on = p.IsValid; root.gameObject.SetActive(_on); }
                if (!_on) return;
                if (p.key == _k && p.label == _l && p.enabled == _e) return;   // no relayout/alloc when unchanged
                _k = p.key; _l = p.label; _e = p.enabled;
                keyText.text = p.key;
                label.text = p.label;
                float kw = Mathf.Max(keyH, keyText.preferredWidth + 16f);
                key.rectTransform.sizeDelta = new Vector2(kw, keyH);
                label.rectTransform.anchoredPosition = new Vector2(kw + 14f, 0);
                float w = kw + 14f + label.preferredWidth + 14f;
                root.sizeDelta = new Vector2(w, height);
                key.color = p.enabled ? UIKit.Orange : UIKit.Dim;
                label.color = p.enabled ? UIKit.White : UIKit.Grey;
            }
        }

        PromptChip MakeChip(string name, RectTransform parent, Vector2 anchor, Vector2 pivot, float h, int keySize, int labelSize, Color bg)
        {
            var c = new PromptChip { height = h, keyH = h - 8f };
            c.root = UIKit.Rect(name, parent, anchor, pivot, Vector2.zero, new Vector2(200, h));
            c.bg = c.root.gameObject.AddComponent<Image>(); c.bg.sprite = UIKit.Rounded; c.bg.type = Image.Type.Sliced; c.bg.color = bg; c.bg.raycastTarget = false;
            c.key = UIKit.Panel("Key", c.root, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(c.keyH, c.keyH), UIKit.Orange);
            c.keyText = UIKit.Label("K", c.key.transform, fontBlack, keySize, new Color(0.06f, 0.07f, 0.1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, c.keyH));
            c.label = UIKit.Label("L", c.root, fontBold, labelSize, UIKit.White, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(44, 0), new Vector2(380, c.keyH));
            c.root.gameObject.SetActive(false);
            return c;
        }

        void Awake() => Build();

        RectTransform foam;
        void BuildFoam()
        {
            foam = UIKit.Rect("Visor foam",_root,new(.5f,.5f),new(.5f,.5f),Vector2.zero,Vector2.zero);
            for (int i=0; i<11; i++)
                UIKit.Panel("Splash",foam,Vector2.zero,Vector2.zero,
                    new((i%2==0 ? -1 : 1)*(265+i*43),Mathf.Sin(i*7.1f)*275),
                    Vector2.one*(150+i*19),new Color(.88f,.97f,1,.66f),UIKit.Dot);
            foam.gameObject.SetActive(false);
        }

        void Build()
        {
            var go = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)go.transform;

            BuildFoam();
            BuildServiceCard();
            BuildTimer();
            BuildStatus();
            BuildCenter();
            BuildNutRing();
            BuildBalance();
            BuildResults();
            BuildPause();
        }

        // ------------------------------------------------------------ build
        void BuildServiceCard()
        {
            Vector2 corner = new(0,1);
            _serviceCard = UIKit.Panel("Work order", _root, corner, corner, new(36,-35), new(341,90), UIKit.NavySolid);
            _serviceHeading = UIKit.Label("Bay", _serviceCard.transform, fontBlack, 21, UIKit.Orange,
                TextAnchor.MiddleLeft, corner, corner, new(16,-12), new(308,28));
            for (int i=0; i<_work.Length; i++)
                _work[i] = UIKit.Label("Task", _serviceCard.transform, fontBold, 21, UIKit.White,
                    TextAnchor.MiddleLeft, corner, corner, new(16,-47-i*33), new(308,30));
            _serviceCard.gameObject.SetActive(false);
        }

        void UpdateServiceCard()
        {
            var car = session.car;
            var plan = car.Plan;
            bool show = plan != null && !session.Paused && session.Phase != SessionPhase.Results;
            _serviceCard.gameObject.SetActive(show);
            if (!show) return;
            _serviceHeading.text = session.SeriesLabel + (car.Phase == CarPhase.Stopped ? "   /   SERVİS" :
                car.Phase == CarPhase.Leaving ? "   /   ÇIKIŞ" : "   /   YAKLAŞIYOR");
            int row = 0;
            void Line(string label, bool done)
            {
                var t = _work[row++];
                t.text = (done ? "OK    " : "›      ") + label;
                t.color = done ? UIKit.Green : UIKit.White;
            }
            if (plan.NeedsInspection)
            {
                Line("MONİTÖR  /  E İLE TEŞHİS", false);
                _serviceCard.rectTransform.sizeDelta = new Vector2(341,91);
                for (; row < _work.Length; ++row) _work[row].text = "";
                return;
            }
            if (plan.PrepareTires)
            {
                int ready = 0, required = 0;
                foreach (var slot in session.rackSlots)
                    if (slot.Tire && slot.Tire.Preparation != null && slot.Tire.Preparation.Ready) ++ready;
                for (int i=0; i<4; ++i)
                    if (plan.Replace(i) && (!car.hubs[i].Tire || car.hubs[i].Tire.IsWorn)) ++required;
                if (required > 0) Line($"RAF   /   {ready} HAZIR", ready >= required);
            }
            for (int i = 0; i < 4; ++i)
                if (plan.Replace(i)) Line(ServicePlan.Corners[i] + (plan.Wear[i] == 100 ? "  /  PATLAK" :
                    $"  /  %{plan.Wear[i]} AŞINMA"), plan.TireDone(car.hubs[i]));
            if (plan.Front) Line("ÖN KANAT", car.FrontWing.Ready);
            if (plan.Rear) Line("ARKA KANAT", car.RearWing.Ready);
            if (plan.Refuel) Line($"YAKIT  /  %{Mathf.FloorToInt(car.Fuel.Level*100)}", car.Fuel.Full && !car.Fuel.Connected);
            _serviceCard.rectTransform.sizeDelta = new Vector2(341, 58+row*33);
            for (; row < _work.Length; ++row) _work[row].text = "";
        }

        void BuildTimer()
        {
            var bl = new Vector2(0, 0);
            // context bar: the reference's stamina slot
            _ctxLabel = UIKit.Outlined(UIKit.Label("CtxLabel", _root, fontBlack, 21, UIKit.White, TextAnchor.LowerLeft, bl, bl, new Vector2(50, 84), new Vector2(320, 26)), 1.5f);
            var frame = UIKit.Panel("CtxBar", _root, bl, bl, new Vector2(46, 40), new Vector2(312, 40), UIKit.Ink);
            var inner = UIKit.Panel("Track", frame.transform, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(5, 0), new Vector2(302, 28), new Color(1, 1, 1, .10f));
            _ctxFill = UIKit.Panel("Fill", inner.transform, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, new Vector2(302, 28), UIKit.Amber);
            _ctxFill.type = Image.Type.Filled;
            _ctxFill.fillMethod = Image.FillMethod.Horizontal;
            _ctxValue = UIKit.Outlined(UIKit.Label("Value", frame.transform, fontBlack, 20, UIKit.White, TextAnchor.MiddleRight, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-14, 1), new Vector2(200, 30)), 1.5f);

            // job counter: tires (first stop) or the front wing (second stop)
            _countIcon = UIKit.IconImage("CountIcon", _root, UIKit.TireIcon, bl, bl, new Vector2(398, 40), 44);
            _count = UIKit.Outlined(UIKit.Label("Count", _root, fontBlack, 34, UIKit.White, TextAnchor.MiddleLeft, bl, new Vector2(0, .5f), new Vector2(454, 62), new Vector2(260, 44)));

            // pit clock, right of the balance bar
            var bc = new Vector2(.5f, 0);
            UIKit.IconImage("ClockIcon", _root, UIKit.ClockIcon, bc, bl, new Vector2(286, 40), 42);
            _clock = UIKit.Outlined(UIKit.Label("Clock", _root, fontBlack, 38, UIKit.White, TextAnchor.MiddleLeft, bc, new Vector2(0, .5f), new Vector2(338, 61), new Vector2(240, 46)));

            var mid = new Vector2(.5f, .5f);
            _marker = UIKit.Panel("Marker", _root, mid, mid, Vector2.zero, new Vector2(182, 32), UIKit.NavySolid);
            _markerText = UIKit.Label("Label", _marker.transform, fontBold, 16, UIKit.Amber, TextAnchor.MiddleCenter, mid, mid, Vector2.zero, new Vector2(180, 32));
        }

        void BuildStatus()
        {
            var p = UIKit.Panel("Status", _root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -36), new Vector2(250, 372), UIKit.Navy);
            UIKit.Label("Title", p.transform, fontBold, 19, UIKit.White, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(240, 24)).text = "ARAÇ DURUMU";
            UIKit.Panel("Rule", p.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -46), new Vector2(206, 2), new Color(1, 1, 1, 0.12f));

            var car = UIKit.Rect("Car", p.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -14), new Vector2(100, 250));
            var carImg = car.gameObject.AddComponent<Image>();
            carImg.sprite = carTopView;
            carImg.preserveAspect = true;
            carImg.color = carTopView ? new Color(0.85f, 0.88f, 0.95f, 0.95f) : new Color(1, 1, 1, 0.15f);
            carImg.raycastTarget = false;

            // corners: LF, RF, LR, RR (front is up). Car nose points up on the sprite.
            Vector2[] pos = { new(-78, 62), new(78, 62), new(-78, -86), new(78, -86) };
            for (int i = 0; i < 4; i++)
            {
                _tireBox[i] = UIKit.Panel("Tire" + i, p.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i] + new Vector2(0, -14), new Vector2(46, 66), UIKit.Grey);
                _tireText[i] = UIKit.Label("T", _tireBox[i].transform, fontBlack, 12, new Color(0.05f, 0.07f, 0.12f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52, 66));
                _tireOutline[i] = _tireBox[i].gameObject.AddComponent<Outline>();
                _tireOutline[i].effectDistance = new Vector2(2, -2);
                _tireOutline[i].effectColor = UIKit.Orange;
                _tireOutline[i].enabled = false;
            }
            _jackF = UIKit.Panel("JackF", p.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -54), new Vector2(128, 22), UIKit.Dim);
            _jackFText = UIKit.Label("t", _jackF.transform, fontBold, 12, UIKit.White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128, 22));
            _jackR = UIKit.Panel("JackR", p.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(128, 22), UIKit.Dim);
            _jackRText = UIKit.Label("t", _jackR.transform, fontBold, 12, UIKit.White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128, 22));
            _statusFoot = UIKit.Label("Foot", p.transform, fontBold, 15, UIKit.Grey, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(240, 22));
        }

        void BuildCenter()
        {
            _crossRing = UIKit.Panel("CrossRing", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26), new Color(1, 1, 1, 0.0f), UIKit.ThinRing);
            _crossRing.type = Image.Type.Simple;
            _crossDot = UIKit.Panel("CrossDot", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6), new Color(1, 1, 1, 0.9f), UIKit.Dot);
            _crossDot.type = Image.Type.Simple;
            _charge = UIKit.Panel("Charge", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54), UIKit.Orange, UIKit.Ring);
            _charge.type = Image.Type.Filled; _charge.fillMethod = Image.FillMethod.Radial360; _charge.fillOrigin = (int)Image.Origin360.Top; _charge.fillClockwise = true;

            var center = new Vector2(.5f, .5f);
            _feedbackPanel = UIKit.Panel("Feedback", _root, center, center, new Vector2(0, 179),
                new Vector2(360, 36), UIKit.Navy, UIKit.Rounded);
            _feedback = UIKit.Label("Message", _feedbackPanel.transform, fontBold, 18, UIKit.Amber,
                TextAnchor.MiddleCenter, center, center, Vector2.zero, new Vector2(350, 34));

            // one main action just right-below the crosshair, fixed (never chases the target)
            _promptRoot = UIKit.Rect("Prompts", _root, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(46, -40), new Vector2(10, 10));
            _main = MakeChip("Main", _promptRoot, new Vector2(0, 1), new Vector2(0, 1), 44f, 17, 21, UIKit.Navy);
            // secondary controls: small, bottom centre
            _hintRoot = UIKit.Rect("Hints", _root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 178), new Vector2(10, 30));
            for (int i = 0; i < _hints.Length; i++)
                _hints[i] = MakeChip("Hint" + i, _hintRoot, new Vector2(0, 0.5f), new Vector2(0, 0.5f), 30f, 12, 14, new Color(UIKit.Navy.r, UIKit.Navy.g, UIKit.Navy.b, 0.6f));
        }

        void BuildNutRing()
        {
            _nutRoot = UIKit.Rect("NutRing", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            _nutBg = UIKit.Panel("Bg", _nutRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150), new Color(0.05f, 0.08f, 0.15f, 0.55f), UIKit.Ring);
            _nutBg.type = Image.Type.Simple;
            _nutFill = UIKit.Panel("Fill", _nutRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150), UIKit.Orange, UIKit.Ring);
            _nutFill.type = Image.Type.Filled; _nutFill.fillMethod = Image.FillMethod.Radial360; _nutFill.fillOrigin = (int)Image.Origin360.Top;
            _nutText = UIKit.Label("Label", _nutRoot, fontBlack, 16, UIKit.White, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(150, 24));
            _nutDone = UIKit.Label("Done", _root, fontBlack, 26, UIKit.Green, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(520, 40));
            _nutDone.gameObject.AddComponent<Outline>().effectColor = new Color(0.03f, 0.05f, 0.1f, 0.8f);
        }

        void BuildBalance()
        {
            // a level bar: red edges, green middle, a white pill for the lean
            var bc = new Vector2(.5f, 0);
            _balRoot = UIKit.Rect("Balance", _root, bc, bc, new Vector2(-10, 44), new Vector2(470, 90));
            var frame = UIKit.Panel("Frame", _balRoot, new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(470, 40), UIKit.Ink);
            _balTrack = UIKit.Rect("Track", frame.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(454, 24));
            (float w, Color c)[] bands = { (.17f, UIKit.Red), (.17f, UIKit.Amber), (.32f, UIKit.Green), (.17f, UIKit.Amber), (.17f, UIKit.Red) };
            float x = 0f;
            foreach (var (w, c) in bands)
            {
                var band = UIKit.Panel("Band", _balTrack, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x * 454f, 0), new Vector2(w * 454f, 24), c);
                band.type = Image.Type.Simple; band.sprite = null;
                x += w;
            }
            _balDot = UIKit.Panel("Pill", _balTrack, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(16, 46), UIKit.White);
            var o = _balDot.gameObject.AddComponent<Outline>(); o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(2, -2);
            _balText = UIKit.Outlined(UIKit.Label("Text", _balRoot, fontBlack, 26, UIKit.White, TextAnchor.UpperCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -46), new Vector2(470, 34)));
            _balText.fontStyle = FontStyle.Italic;
        }

        void BuildResults()
        {
            var p = UIKit.Panel("Results", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(520, 300), UIKit.NavySolid);
            _results = p.rectTransform;
            UIKit.Panel("Accent", p.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(520, 6), UIKit.Orange);
            _resTitle = UIKit.Label("Title", p.transform, fontBold, 22, UIKit.Orange, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(500, 30));
            _resTime = UIKit.Label("Time", p.transform, fontBlack, 84, UIKit.White, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(500, 96));
            _resBadge = UIKit.Label("Badge", p.transform, fontBlack, 22, UIKit.Green, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(500, 30));
            _resTires = UIKit.Label("Tires", p.transform, fontBold, 19, UIKit.Grey, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(500, 26));
            _resBest = UIKit.Label("Best", p.transform, fontBold, 19, UIKit.Grey, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -224), new Vector2(500, 26));
            _again = UIKit.Label("Again", p.transform, fontBold, 18, UIKit.White, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(500, 26));
        }

        void BuildPause()
        {
            var p = UIKit.Panel("Pause", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 470), UIKit.NavySolid);
            _pause = p.rectTransform;
            UIKit.Panel("Accent", p.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(560, 6), UIKit.Orange);
            UIKit.Label("Title", p.transform, fontBlack, 34, UIKit.White, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(520, 40)).text = "DURAKLATILDI";
            string[,] rows =
            {
                { "WASD", "Hareket" }, { "FARE", "Etrafa bak" }, { "SHIFT", "Koş" }, { "SPACE / CTRL", "Zıpla / eğil" },
                { "E", "Al · tak · sök · aleti bırak" }, { "SOL TIK", "Kullan · lastik veya kanat bırak" },
                { "Q (BASILI)", "Fırlat" }, { "SAĞ TIK", "Fırlatmayı iptal et" }, { "A / D", "İstif yatınca dengele" }, { "R", "Sıfırla" },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = -88 - i * 30;
                UIKit.Label("K" + i, p.transform, fontBlack, 17, UIKit.Orange, TextAnchor.MiddleRight, new Vector2(0.5f, 1), new Vector2(1, 0.5f), new Vector2(-14, y), new Vector2(200, 26)).text = rows[i, 0];
                UIKit.Label("V" + i, p.transform, fontMedium, 18, UIKit.White, TextAnchor.MiddleLeft, new Vector2(0.5f, 1), new Vector2(0, 0.5f), new Vector2(10, y), new Vector2(300, 26)).text = rows[i, 1];
            }
            UIKit.Label("Foot", p.transform, fontBold, 17, UIKit.Grey, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(520, 24)).text = "ESC  ·  DEVAM ET";
        }

        // ------------------------------------------------------------ update
        void LateUpdate()
        {
            if (!session || !hands) return;
            UpdateServiceCard();
            UpdateTimer();
            UpdateJobs();
            UpdateStatus();
            UpdateNut();
            UpdateCenter();
            UpdateFeedback();
            UpdateBalance();
            UpdateOverlays();
        }

        void UpdateTimer()
        {
            var car = session.car;
            bool second = car.WingStop;
            bool running = session.Phase == SessionPhase.Service;
            bool late = !second && running && session.PitTime > session.targetTime;
            _clock.text = UIKit.FormatTime(session.PitTime);
            _clock.color = late ? UIKit.Red : running ? UIKit.White : session.Phase == SessionPhase.WaitingForCar ? UIKit.Grey : UIKit.Green;

            if (car.Plan != null)
            {
                var plan = car.Plan;
                if (plan.NeedsInspection)
                {
                    _ctxLabel.text = session.SeriesLabel + "   ·   TEŞHİS";
                    _ctxFill.fillAmount = 0;
                    _ctxValue.text = "–";
                    _countIcon.enabled = false;
                    _count.text = "MONİTÖR";
                    _count.color = UIKit.Amber;
                    return;
                }
                int done = plan.Completed(car);
                var signal = session.Signal;
                bool released = signal is BaySignal.Ready or BaySignal.Leaving or BaySignal.Clear;
                _ctxLabel.text = session.SeriesLabel + "   ·   SERVİS";
                _ctxFill.fillAmount = done / (float)plan.Jobs;
                _ctxFill.color = released ? UIKit.Green : UIKit.Orange;
                _ctxValue.text = $"{done} / {plan.Jobs}";
                _countIcon.sprite = plan.TireCount > 0 ? UIKit.TireIcon : UIKit.WingIcon;
                _countIcon.enabled = plan.Front || plan.Rear || plan.TireCount > 0;
                _count.text = PitServiceRules.Counter(signal);
                _count.color = released ? UIKit.Green : done == plan.Jobs ? UIKit.Amber : UIKit.White;
                return;
            }
            _countIcon.enabled = true;
            if (second)
            {
                var can = car.Fuel;
                _ctxLabel.text = "2/2  ·  YAKIT";
                _ctxFill.fillAmount = can ? can.Level : 0f;
                _ctxFill.color = can && can.Full ? UIKit.Green : UIKit.Amber;
                _ctxValue.text = !can ? "" : can.Full ? "DOLU" : $"%{Mathf.FloorToInt(can.Level * 100f)}";
                _ctxValue.color = UIKit.White;
                var front = car.FrontWing;
                bool ready = front && front.Ready;
                _countIcon.sprite = UIKit.WingIcon;
                _count.text = ready ? "KANAT 1/1" : "KANAT 0/1";
                _count.color = ready ? UIKit.Green : UIKit.White;
            }
            else
            {
                // time left to the target drains like a stamina bar
                float target = Mathf.Max(1f, session.targetTime);
                float left = session.Phase == SessionPhase.WaitingForCar ? target : target - session.PitTime;
                _ctxLabel.text = "1/2  ·  HEDEF " + UIKit.FormatTime(target);
                _ctxFill.fillAmount = Mathf.Clamp01(left / target);
                _ctxFill.color = left < target * .25f ? UIKit.Red : UIKit.Amber;
                _ctxValue.text = left >= 0f ? UIKit.FormatTime(left) : "+" + UIKit.FormatTime(-left);
                _ctxValue.color = late ? UIKit.Red : UIKit.White;
                int n = session.LiveNewTires;
                _countIcon.sprite = UIKit.TireIcon;
                _count.text = $"LASTİK {n}/4";
                _count.color = n == 4 ? UIKit.Green : UIKit.White;
            }
        }

        void UpdateJobs()
        {
            var car = session.car;
            bool show = (car.WingStop || car.Plan != null) && !session.Paused && session.Phase != SessionPhase.Results;
            if (!show) { _marker.gameObject.SetActive(false); return; }
            if (session.Air.Tripped && session.Board)
            {
                Mark(session.Board.Breaker.transform.position,"SİGORTA");
                return;
            }
            if (car.Plan != null && car.Plan.NeedsInspection && session.Board)
            {
                Mark(session.Board.Monitor.transform.position,"TEŞHİS");
                return;
            }
            var front = car.FrontWing;
            var can = car.Fuel;
            if (session.Phase != SessionPhase.Service || car.ExitBlocked) { _marker.gameObject.SetActive(false); return; }

            if (car.NeedsFuel && hands.HeldFuel && !can.Full && !can.OnTarget)
                Mark(can.Inlet.position, "DEPO");
            else if (hands.HandsFree && !front.Wing && hands.Target as PitWing != front.Spare)
                Mark(front.Spare.transform.position, "YEDEK KANAT");
            else if (hands.HandsFree && !car.RearWing.Wing && hands.Target as PitWing != car.RearWing.Spare)
                Mark(car.RearWing.Spare.transform.position, "ARKA YEDEK");
            else if (hands.HandsFree && car.NeedsFuel && !can.Full && hands.Target as FuelCan != can)
                Mark(can.transform.position + Vector3.up * .35f, "YAKIT BİDONU");
            else _marker.gameObject.SetActive(false);
        }

        void Mark(Vector3 point, string label)
        {
            var v = cam.WorldToViewportPoint(point);
            float w = _root.rect.width, h = _root.rect.height;
            bool outside = v.z <= 0f || v.x < .06f || v.x > .94f;
            var x = (v.x - .5f) * w;
            var y = (v.y - .5f) * h + 58f;
            if (outside)
            {
                bool left = Vector3.Dot(cam.transform.right, point - cam.transform.position) < 0;
                x = (left ? -1 : 1) * (w * .5f - 126f);
                y = 0f;
                label = left ? "<  " + label : label + "  >";
            }
            _markerText.text = label;
            _marker.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, 110f - w * .5f, w * .5f - 110f),
                Mathf.Clamp(y, 120f - h * .5f, h * .5f - 140f));
            _marker.gameObject.SetActive(true);
        }

        static readonly string[] Corner = { "SOL\nÖN", "SAĞ\nÖN", "SOL\nARKA", "SAĞ\nARKA" };

        void UpdateStatus()
        {
            var car = session.car;
            Color ink = new Color(0.05f, 0.07f, 0.12f);
            for (int i = 0; i < 4; i++)
            {
                var h = car.hubs[i];
                var st = h ? h.Status : HubStatus.Empty;
                bool up = h && h.AxleLifted;
                Color c; string label; Color tc = ink; bool outline = false;
                // the same rules the wheel itself uses (WheelHub.CanRemove / CanFit)
                switch (st)
                {
                    case HubStatus.NewTight: c = UIKit.Green; label = "YENİ\nSIKI"; break;
                    case HubStatus.NewLoose: c = UIKit.Amber; label = "YENİ\nSIK"; break;
                    case HubStatus.Empty: c = UIKit.Slot; label = up && hands.TireCount <= 1 ? "BOŞ\nTAK" : "BOŞ"; tc = UIKit.Orange; outline = true; break;
                    case HubStatus.OldLoose: c = up ? UIKit.Orange : UIKit.Slot; label = up ? "ESKİ\nÇIKAR" : "GEVŞEK\nKALDIR"; if (!up) { tc = UIKit.Orange; outline = true; } break;
                    default: c = UIKit.Grey; label = "ESKİ\nSIKI"; break;
                }
                if (h && h.Fitting) { label = "…"; c = UIKit.Amber; }
                if (car.Plan != null && st == HubStatus.NewTight && !car.Plan.Replace(i))
                {
                    c = UIKit.Grey;
                    label = "SAĞLAM";
                }
                if (car.Plan != null && car.Plan.NeedsInspection)
                {
                    label = "?";
                    c = UIKit.Grey;
                    outline = false;
                }
                // a nut being worked pulses towards the ring colour
                if (h && h.NutProgress > 0.01f) c = Color.Lerp(c, h.GunAction > 0 ? UIKit.Green : UIKit.Orange, 0.5f + 0.5f * Mathf.Sin(Time.time * 18f));
                _tireBox[i].color = c;
                _tireText[i].color = tc;
                _tireOutline[i].enabled = outline;
                if (_tireText[i].text != label) _tireText[i].text = label;
            }
            SetJack(_jackF, _jackFText, car.frontPoint, "ÖN KRİKO");
            SetJack(_jackR, _jackRText, car.rearPoint, "ARKA KRİKO");
            int n = session.LiveNewTires;
            // With no notice banner, the exit warning lives here.
            string reason = car.ExitReason;
            if (car.Plan != null)
            {
                _statusFoot.text = car.Plan.NeedsInspection ? "TEŞHİS" : reason ?? PitServiceRules.Counter(session.Signal);
                _statusFoot.color = reason == null ? UIKit.Green : UIKit.Orange;
                return;
            }
            _statusFoot.text = reason ?? (car.WingStop ? (car.Phase == CarPhase.Arriving || car.Phase == CarPhase.Away ? "İKİNCİ ARAÇ" : "SERVİS HAZIR") : $"YENİ LASTİK {n}/4");
            _statusFoot.color = reason != null ? UIKit.Orange : n == 4 ? UIKit.Green : UIKit.Grey;
        }

        void SetJack(Image img, Text t, JackPoint p, string name)
        {
            var j = p ? p.Docked : null;
            string s; Color c;
            bool up = p && p.car && p.car.IsAxleLifted(p.axle);   // same truth the wheels use
            if (j == null) { c = UIKit.Dim; s = name; }
            else if (up) { c = UIKit.Green; s = name + " · KALKTI"; }
            else if (j.Lowering) { c = UIKit.Orange; s = name + " · İNİYOR"; }
            else if (j.Lift01 > 0.01f) { c = UIKit.Amber; s = name + " · KALKIYOR"; }
            else { c = UIKit.Orange; s = name + " · YERİNDE"; }
            img.color = c;
            if (t.text != s) t.text = s;
        }

        void UpdateFeedback()
        {
            var gun = hands.Gun;
            var buddy = hands.GetComponent<Teammate>();
            foam.gameObject.SetActive(buddy && buddy.Foamy);
            string message = session.ActionNotice;
            if (hands.motor.IsSlipping) message = "YAĞDA KAYDIN · YAVAŞLA";
            else if (hands.motor.Fallen) message = "DÜŞTÜN · ARKADAŞIN E İLE KALDIRABİLİR";
            else if (hands.PlacementMessage != null) message = hands.PlacementMessage;
            else if (hands.HeldPressure && hands.HeldPressure.Tangled) message = "2 SN BEKLE · ARKADAŞIN E İLE AÇABİLİR";
            else if (buddy && (buddy.Assistant || buddy.Supporting)) message = "KANAT DESTEĞİ · YAKIN KAL";
            else if (session.Air.Tripped) message = gun ? "TABANCAYI BIRAK  /  SİGORTAYI AÇ" : "KOMPRESÖRDE SİGORTAYI AÇ";
            else if (gun && gun.Overheated) message = $"TABANCA SOĞUYOR · {gun.CooldownSeconds:0.0} sn";
            else if (message == null && gun && session.Air.Shared && session.Air.Pressure < .95f) message = $"ORTAK HAVA · %{Mathf.RoundToInt(session.Air.Pressure*100)}";
            else if (message == null && gun && gun.HeatWarning) message = $"TABANCA ISINIYOR · %{Mathf.RoundToInt(gun.Heat * 100f)}";
            _feedbackPanel.gameObject.SetActive(message != null && !session.Paused);
            if (message == null) return;
            _feedback.text = message;
            _feedback.color = gun && gun.Overheated ? UIKit.Red : UIKit.Amber;
        }

        void UpdateCenter()
        {
            bool target = hands.MainPrompt.IsValid && hands.Mode != HoldMode.Jack && (hands.Target != null || hands.GunTarget || hands.HeldFuel);
            var ring = _crossRing.color; ring.a = Mathf.MoveTowards(ring.a, target ? 0.75f : 0f, Time.deltaTime * 6f); _crossRing.color = ring;
            _crossDot.color = new Color(1, 1, 1, hands.TireCount >= TireStack.MaxTires ? 0.35f : 0.9f);

            _charge.gameObject.SetActive(hands.Charging);
            _charge.fillAmount = hands.ThrowCharge;

            _main.Set(hands.MainPrompt, fontBold);
            if (hands.HoldsGun && hands.GunTarget && hands.UsePrompt.enabled)
                _main.key.color = hands.GunTarget.GunAction > 0 ? UIKit.Green : UIKit.Orange;
            // with the nut ring up, the main chip moves under the ring so the centre stays clear
            _promptRoot.anchoredPosition = _nutRoot.gameObject.activeSelf || hands.HeldFuel ? new Vector2(46, -96) : new Vector2(46, -40);

            float x = 0, total = 0;
            for (int i = 0; i < _hints.Length; i++)
            {
                _hints[i].Set(i < hands.HintCount ? hands.Hints[i] : Prompt.None, fontBold);
                if (i < hands.HintCount) total += _hints[i].root.sizeDelta.x + 10f;
            }
            x = -total * 0.5f;
            for (int i = 0; i < hands.HintCount && i < _hints.Length; i++)
            {
                _hints[i].root.anchoredPosition = new Vector2(x, 0);
                x += _hints[i].root.sizeDelta.x + 10f;
            }
        }

        float _nutLeft = -9f;   // finish time of the job whose notice was dismissed

        void UpdateNut()
        {
            // "BİJON SÖKÜLDÜ / SIKILDI" for a moment after a job finishes
            var car = session.car;
            float bestT = -9f; int job = 0; WheelHub finished = null;
            foreach (var hb in car.hubs) if (hb && hb.LastJobTime > bestT) { bestT = hb.LastJobTime; job = hb.LastJob; finished = hb; }
            // The notice belongs to that wheel. Drop it for good once the player
            // turns away or aims the gun at another one.
            if (finished && (!hands.Gun || hands.GunJob || hands.Charging || (hands.GunTarget && hands.GunTarget != finished) ||
                Vector3.Angle(cam.transform.forward, finished.NutPosition - cam.transform.position) > 45f)) _nutLeft = bestT;
            float age = Time.time - bestT;
            bool done = age < 1.1f && bestT != _nutLeft;
            _nutDone.gameObject.SetActive(done);
            if (done)
            {
                string s = job < 0 ? "BİJON SÖKÜLDÜ" : "BİJON SIKILDI";
                if (_nutDone.text != s) _nutDone.text = s;
                Color dc = job < 0 ? UIKit.Orange : UIKit.Green;
                dc.a = Mathf.Clamp01((1.1f - age) * 4f);
                _nutDone.color = dc;
                _nutDone.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0, 0.15f - age) * 2f);
            }

            var h = hands.GunTarget;
            bool show = hands.HoldsGun && !hands.Charging && (hands.UsePrompt.enabled || (hands.Gun.Overheated && h && h.NutProgress > 0f)) && h != null && (h.GunAction != 0) && (h.NutProgress > 0f || hands.GunJob == h || !done);
            if (_nutRoot.gameObject.activeSelf != show) _nutRoot.gameObject.SetActive(show);
            if (!show) return;
            Vector3 sp = cam.WorldToScreenPoint(h.NutPosition);
            if (sp.z <= 0) { _nutRoot.gameObject.SetActive(false); return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp, null, out var local);
            _nutRoot.anchoredPosition = local;
            float size = Mathf.Clamp(150f / Mathf.Max(0.4f, sp.z), 90f, 230f);
            _nutRoot.sizeDelta = Vector2.one * size;
            _nutBg.rectTransform.sizeDelta = _nutFill.rectTransform.sizeDelta = Vector2.one * size;
            // An Image without a live sprite renders a solid rectangular quad.
            if (!_nutFill.sprite || !_nutFill.sprite.texture || !_nutBg.sprite || !_nutBg.sprite.texture)
                _nutBg.sprite = _nutFill.sprite = UIKit.Ring;
            _nutFill.fillAmount = h.NutProgress;
            _nutFill.fillClockwise = h.GunAction > 0;          // tighten clockwise, loosen anticlockwise
            _nutFill.color = h.GunAction > 0 ? UIKit.Green : UIKit.Orange;
            _nutText.enabled = false;   // the main prompt already says SÖK / SIK
        }

        void UpdateBalance()
        {
            var s = hands.stack;
            bool show = s.Count >= 2 && !session.Paused;
            if (_balRoot.gameObject.activeSelf != show) _balRoot.gameObject.SetActive(show);
            if (!show) return;
            Vector2 l = s.Lean / s.fallAngle;
            float d = s.Danger;
            // side lean moves the pill; a forward or backward lean shows as a shake
            float shake = d > .5f ? Mathf.Sin(Time.time * 38f) * 4f * (d - .5f) * 2f : 0f;
            _balDot.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(l.x, -1f, 1f) * 219f + shake, 0f);
            _balDot.color = d < .75f ? UIKit.White : Color.Lerp(UIKit.White, UIKit.Red, .5f + .5f * Mathf.Sin(Time.time * 20f));
            _balText.text = d > .6f ? (l.x > .25f ? "DENGELE  >  D" : l.x < -.25f ? "A  <  DENGELE" : "YAVAŞLA!") : "DENGEDE TUT!";
            _balText.color = d > .6f ? (d < .8f ? UIKit.Amber : UIKit.Red) : UIKit.White;
        }

        void UpdateOverlays()
        {
            bool results = session.Phase == SessionPhase.Results;
            _results.gameObject.SetActive(results && !session.Paused);
            if (results && session.car.Plan != null)
            {
                _resTitle.text = session.SeriesLabel + "   /   SERVİS TAMAMLANDI";
                _resTime.text = UIKit.FormatTime(session.PitTime);
                _resBadge.text = session.car.Plan.Summary();
                _resBadge.color = UIKit.Green;
                _resTires.text = $"TOPLAM   {session.JobsDone} İŞ    ·    {UIKit.FormatTime(session.SeriesTime)}";
                _resBest.text = session.AnotherCar ? $"SIRADAKİ ARAÇ    {Mathf.CeilToInt(session.Intermission)} sn" :
                    "ANTRENMAN BİTTİ";
                _again.text = session.ViewingGuestStream || hands != session.hands ? "GARAJ" : "R  ·  SERİYİ YENİDEN BAŞLAT";
            }
            else if (results)
            {
                _again.text = "R  ·  TEKRAR DENE";
                bool both = session.car.WingStop;
                _resTitle.text = both ? "İKİ PİT TAMAMLANDI  ·  TOPLAM SÜRE" : "LASTİK SERVİSİ TAMAMLANDI";
                // Sum displayed hundredths. Keep the original precision for personal records.
                int hundredths = Mathf.RoundToInt(session.TireTime * 100f);
                if (both) hundredths += Mathf.RoundToInt(session.PitTime * 100f);
                _resTime.text = UIKit.FormatTime(hundredths / 100f);
                _resBadge.text = !both ? "" : $"LASTİK  {UIKit.FormatTime(session.TireTime)}   ·   KANAT VE YAKIT  {UIKit.FormatTime(session.PitTime)}";
                _resBadge.color = UIKit.Green;
                _resTires.text = $"DEĞİŞEN LASTİK  {session.TiresChanged}/4" + (both ? "   ·   ÖN KANAT YENİ   ·   YAKIT %100" : "");
                _resBest.text = session.TiresChanged < 4 ? "REKOR İÇİN 4 YENİ LASTİK GEREKİR"
                    : (session.NewBest ? "YENİ LASTİK SERVİSİ REKORU  " : "LASTİK SERVİSİ REKORU  ") + UIKit.FormatTime(session.BestTime);
            }
            _pause.gameObject.SetActive(session.Paused);
        }
    }
}
