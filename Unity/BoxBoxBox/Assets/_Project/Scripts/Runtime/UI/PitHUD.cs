using UnityEngine;
using UnityEngine.UI;

namespace BoxBoxBox
{
    /// <summary>
    /// Mechanic HUD after the AGY-HUD references: pit timer top-left, car
    /// top view with four tire states and two jack marks top-right, a
    /// minimal crosshair, prompts next to the target, the nut ring, a
    /// balance level that only shows with 2+ tires, results and pause.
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

        // timer
        Text _timerTitle, _timer, _timerSub, _wingState, _fuelState;
        Image _jobs, _fuelBar, _marker;
        Text _markerText;
        Image _timerAccent;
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
        Text _nutDone;
        // nut ring
        RectTransform _nutRoot; Image _nutBg, _nutFill; Text _nutText;
        // balance
        RectTransform _balRoot; Image _balRing, _balDot; Text _balText;
        // notice / results / pause
        Text _notice; Image _noticeBg;
        RectTransform _results; Text _resTitle, _resTime, _resBest, _resTires, _resBadge;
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

            BuildTimer();
            BuildStatus();
            BuildCenter();
            BuildNutRing();
            BuildBalance();
            BuildNotice();
            BuildResults();
            BuildPause();
        }

        // ------------------------------------------------------------ build
        void BuildTimer()
        {
            var p = UIKit.Panel("Timer", _root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(300, 132), UIKit.Navy);
            _timerAccent = UIKit.Panel("Accent", p.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(6, 104), UIKit.Orange);
            _timerTitle = UIKit.Label("Title", p.transform, fontBold, 19, UIKit.Orange, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -14), new Vector2(260, 24));
            _timer = UIKit.Label("Time", p.transform, fontBlack, 62, UIKit.White, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -36), new Vector2(260, 70));
            _timerSub = UIKit.Label("Sub", p.transform, fontMedium, 17, UIKit.Grey, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -102), new Vector2(260, 22));

            var corner = new Vector2(0, 1);
            _jobs = UIKit.Panel("Jobs", _root, corner, corner, new Vector2(36, -179), new Vector2(300, 100), UIKit.Navy);
            _wingState = UIKit.Label("FrontWing", _jobs.transform, fontBold, 18, UIKit.White, TextAnchor.UpperLeft, corner, corner, new Vector2(22, -12), new Vector2(262, 24));
            _fuelState = UIKit.Label("Fuel", _jobs.transform, fontBold, 18, UIKit.White, TextAnchor.UpperLeft, corner, corner, new Vector2(22, -42), new Vector2(262, 24));
            var track = UIKit.Panel("Gauge", _jobs.transform, corner, corner, new Vector2(22, -73), new Vector2(256, 10), UIKit.Slot);
            _fuelBar = UIKit.Panel("Level", track.transform, corner, corner, Vector2.zero, new Vector2(256, 10), UIKit.Amber);
            _fuelBar.type = Image.Type.Filled;
            _fuelBar.fillMethod = Image.FillMethod.Horizontal;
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

            // one main action just right-below the crosshair, fixed (never chases the target)
            _promptRoot = UIKit.Rect("Prompts", _root, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(46, -40), new Vector2(10, 10));
            _main = MakeChip("Main", _promptRoot, new Vector2(0, 1), new Vector2(0, 1), 44f, 17, 21, UIKit.Navy);
            // secondary controls: small, bottom centre
            _hintRoot = UIKit.Rect("Hints", _root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 34), new Vector2(10, 30));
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
            _balRoot = UIKit.Rect("Balance", _root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(120, 120));
            var bg = UIKit.Panel("Bg", _balRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120), new Color(0.05f, 0.08f, 0.15f, 0.6f), UIKit.Dot);
            bg.type = Image.Type.Simple;
            _balRing = UIKit.Panel("Ring", _balRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120), UIKit.Grey, UIKit.ThinRing);
            _balRing.type = Image.Type.Simple;
            var center = UIKit.Panel("Center", _balRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34), new Color(1, 1, 1, 0.25f), UIKit.ThinRing);
            center.type = Image.Type.Simple;
            _balDot = UIKit.Panel("Dot", _balRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20, 20), UIKit.White, UIKit.Dot);
            _balDot.type = Image.Type.Simple;
            _balText = UIKit.Label("Text", _balRoot, fontBold, 15, UIKit.White, TextAnchor.UpperCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(220, 22));
        }

        void BuildNotice()
        {
            _noticeBg = UIKit.Panel("Notice", _root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(520, 50), UIKit.Navy);
            _notice = UIKit.Label("Text", _noticeBg.transform, fontBlack, 24, UIKit.White, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 50));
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
            UIKit.Label("Again", p.transform, fontBold, 18, UIKit.White, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(500, 26)).text = "R  ·  TEKRAR DENE";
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
                { "E", "Al · tak · sök · bidonu bırak" }, { "SOL TIK", "Alet kullan · bırak · yakıt doldur" },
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
            UpdateTimer();
            UpdateJobs();
            UpdateStatus();
            UpdateCenter();
            UpdateNut();
            UpdateBalance();
            UpdateOverlays();
        }

        void UpdateTimer()
        {
            bool running = session.Phase == SessionPhase.Service;
            _timer.text = UIKit.FormatTime(session.PitTime);
            _timer.color = running ? UIKit.White : session.Phase == SessionPhase.WaitingForCar ? UIKit.Grey : UIKit.Green;
            string best = session.BestTime > 0 ? UIKit.FormatTime(session.BestTime) : "--.--";
            bool second = session.car.WingStop;
            _timerTitle.text = second ? "2/2  ·  KANAT VE YAKIT" : "1/2  ·  LASTİK SERVİSİ";
            _timerSub.text = second ? $"İLK PİT   {UIKit.FormatTime(session.TireTime)}   ·   {session.TiresChanged}/4 LASTİK"
                : $"HEDEF {UIKit.FormatTime(session.targetTime)}   ·   REKOR {best}";
            _timerAccent.color = !second && running && session.PitTime > session.targetTime ? new Color(0.9f, 0.25f, 0.2f) : UIKit.Orange;
        }

        void UpdateJobs()
        {
            var car = session.car;
            bool show = car.WingStop && !session.Paused && session.Phase != SessionPhase.Results;
            _jobs.gameObject.SetActive(show);
            if (!show) { _marker.gameObject.SetActive(false); return; }
            var front = car.FrontWing;
            var can = car.Fuel;
            _wingState.text = front.Ready ? "ÖN KANAT  ·  HAZIR"
                : !front.Wing ? "ÖN KANAT  ·  YEDEĞİ TAK"
                : front.Wing.Damaged ? "ÖN KANAT  ·  HASARLI" : "ÖN KANAT  ·  TAKILIYOR";
            _wingState.color = front.Ready ? UIKit.Green : UIKit.Amber;
            _fuelBar.fillAmount = can.Level;
            _fuelBar.color = _fuelState.color = can.Full ? UIKit.Green : UIKit.Amber;
            _fuelState.text = can.Full ? "YAKIT  ·  DEPO DOLU" : $"YAKIT  ·  %{Mathf.FloorToInt(can.Level * 100f)}";
            if (session.Phase != SessionPhase.Service || car.ExitBlocked) { _marker.gameObject.SetActive(false); return; }

            if (hands.HeldFuel && !can.Full && !can.OnTarget)
                Mark(can.Inlet.position, "DEPO");
            else if (hands.HandsFree && !front.Wing && hands.Target as PitWing != front.Spare)
                Mark(front.Spare.transform.position, "YEDEK KANAT");
            else if (hands.HandsFree && !can.Full && hands.Target as FuelCan != can)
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
                    case HubStatus.Empty: c = UIKit.Slot; label = up ? "BOŞ\nTAK" : "BOŞ"; tc = UIKit.Orange; outline = true; break;
                    case HubStatus.OldLoose: c = up ? UIKit.Orange : UIKit.Slot; label = up ? "ESKİ\nÇIKAR" : "GEVŞEK\nKALDIR"; if (!up) { tc = UIKit.Orange; outline = true; } break;
                    default: c = UIKit.Grey; label = "ESKİ\nSIKI"; break;
                }
                if (h && h.Fitting) { label = "…"; c = UIKit.Amber; }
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
            // A blocked exit is announced by the banner alone.
            string reason = car.ExitBlocked ? null : car.ExitReason;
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

        void UpdateCenter()
        {
            bool target = hands.MainPrompt.IsValid && hands.Mode != HoldMode.Jack && (hands.Target != null || hands.HeldFuel);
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
            if (finished && ((hands.GunTarget && hands.GunTarget != finished) ||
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
            bool show = hands.HoldsGun && hands.UsePrompt.enabled && h != null && (h.GunAction != 0) && (h.NutProgress > 0f || hands.GunJob == h || !done);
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
            bool show = s.Count >= 2;
            _balRoot.gameObject.SetActive(show);
            if (!show) return;
            Vector2 l = s.Lean / s.fallAngle;
            _balDot.rectTransform.anchoredPosition = new Vector2(l.x, l.y) * 50f;
            float d = s.Danger;
            Color c = d < 0.45f ? UIKit.Green : d < 0.75f ? UIKit.Orange : new Color(0.95f, 0.25f, 0.2f);
            _balDot.color = c;
            _balRing.color = Color.Lerp(UIKit.Grey, c, d);
            _balText.text = d > 0.6f ? (l.x > 0.25f ? "D  ▶  DENGELE" : l.x < -0.25f ? "DENGELE  ◀  A" : "YAVAŞLA") : $"{s.Count} LASTİK";
            _balText.color = d > 0.6f ? c : UIKit.Grey;
        }

        void UpdateOverlays()
        {
            float age = Time.unscaledTime - session.NoticeTime;
            float a = Mathf.Clamp01(2.6f - age);
            _noticeBg.gameObject.SetActive(a > 0.01f && !session.Paused && session.Phase != SessionPhase.Results);
            _notice.text = session.Notice;
            _noticeBg.color = new Color(UIKit.Navy.r, UIKit.Navy.g, UIKit.Navy.b, UIKit.Navy.a * a);
            _notice.color = new Color(1, 1, 1, a);
            _noticeBg.rectTransform.sizeDelta = new Vector2(Mathf.Max(320, _notice.preferredWidth + 60), 50);

            bool results = session.Phase == SessionPhase.Results;
            _results.gameObject.SetActive(results && !session.Paused);
            if (results)
            {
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
