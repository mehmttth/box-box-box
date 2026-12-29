using UnityEngine;
using UnityEngine.UI;
using Role = BoxBoxBox.GarageStation.Role;

namespace BoxBoxBox
{
    // Built once for a custom series. All positions use the saved PitGarage layout.
    internal sealed class GarageBoard : MonoBehaviour
    {
        PitStopSession game;
        Font font;
        internal ServicePlan Plan => game.car.Plan;
        internal GarageStation Monitor { get; private set; }
        internal GarageStation Upper { get; private set; }
        internal GarageStation Lower { get; private set; }
        internal GarageStation Salvage { get; private set; }
        readonly RackSlot[] recycled = new RackSlot[4];
        readonly GarageStation[] parking = new GarageStation[4];
        GarageStation entry, sparePad;
        internal GarageStation Breaker { get; private set; }
        internal bool Tripped => game.Air.Tripped;
        readonly Image[] signals = new Image[3];
        readonly Renderer[] lenses = new Renderer[3];
        MaterialPropertyBlock lensTint;
        float nextRefresh;
        static readonly Color Cream = new(1,.956f,.84f);
        static readonly Color Teal = new(.14f,.82f,.76f);
        static readonly Color Amber = new(1,.61f,.23f);

        internal static GarageBoard Create(PitStopSession session)
        {
            var board = new GameObject("Garage service").AddComponent<GarageBoard>();
            board.game = session;
            board.font = FindAnyObjectByType<PitHUD>().fontBold;
            board.Install();
            return board;
        }

        GarageStation Sign(Role kind, string title, Vector3 position, float yaw, Vector2 size, bool floor = false)
        {
            const float pixels = 400;
            var go = new GameObject(title, typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform,false);
            rt.SetPositionAndRotation(position,Quaternion.Euler(floor ? 90 : 0,yaw,0));
            rt.sizeDelta = size*pixels;
            rt.localScale = Vector3.one/pixels;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var center = new Vector2(.5f,.5f);
            UIKit.Panel("Back",rt,center,center,Vector2.zero,rt.sizeDelta,new Color(.06f,.17f,.20f,.97f));
            var point = go.AddComponent<GarageStation>();
            point.Kind = kind;
            point.Board = this;
            point.Label = UIKit.Label("Display",rt,font,36,Cream,TextAnchor.MiddleCenter,center,center,
                Vector2.zero,rt.sizeDelta-new Vector2(12,6));
            point.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
            point.Label.verticalOverflow = VerticalWrapMode.Truncate;
            point.Label.resizeTextForBestFit = true;
            point.Label.resizeTextMinSize = 14;
            point.Label.resizeTextMaxSize = 38;
            point.Label.text = title;
            if (kind != Role.Sign)
            {
                var trigger = go.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(rt.sizeDelta.x,rt.sizeDelta.y,18);
            }
            return point;
        }

        void Install()
        {
            Breaker = Sign(Role.Breaker,"KOMPRESÖR",new(3.56f,1.07f,-3.71f),90,new(.85f,.30f));
            sparePad = Sign(Role.Sign,"BİJON B",new(-.7f,.018f,-1.84f),180,new(.84f,.23f),true);
            Monitor = Sign(Role.Monitor,"PİT KONTROL",new(-3.94f,1.62f,-3.01f),-90,new(1.12f,.56f));
            entry = Sign(Role.Sign,"PİT",new(0,2.49f,-.12f),0,new(1.64f,.25f));
            for (int i=0; i<3; ++i)
                signals[i] = UIKit.Panel("Signal",entry.transform,new(.5f,.5f),new(.5f,.5f),
                    new((i-1)*103,-92),new(68,68),Color.grey,UIKit.Dot);
            Lower = Sign(Role.LowerRow,"ALT RAF",new(3.18f,1.24f,-4.65f),180,new(.88f,.25f));
            Upper = Sign(Role.UpperRow,"ÜST RAF",new(4.17f,1.24f,-4.65f),180,new(.88f,.25f));
            Salvage = Sign(Role.Recycle,"HASARLI PARÇALAR",new(-1.65f,1.41f,-4.98f),180,new(1.23f,.26f));
            InstallModels();
            parking[0] = Sign(Role.Sign,"ÖN KRİKO",new(-2.91f,.018f,-2.37f),180,new(.95f,.24f),true);
            parking[1] = Sign(Role.Sign,"ARKA KRİKO",new(-1.75f,.018f,-2.37f),180,new(.95f,.24f),true);
            parking[2] = Sign(Role.Sign,"BİJON",new(-3.80f,.018f,-1.09f),-90,new(.83f,.24f),true);
            parking[3] = Sign(Role.Sign,"YAKIT",new(2.80f,.018f,-3.08f),180,new(.84f,.24f),true);
        }

        void InstallModels()
        {
            lensTint = new MaterialPropertyBlock();
            // Keep the interactive canvas and prompt on the face of the display.
            var monitor = PitArt.Place("Stations", "PitMonitor", transform);
            monitor.rotation = Quaternion.Euler(0, 90, 0);
            monitor.localScale = new Vector3(1.12f, 1.06f, 1f);
            monitor.Find("PitMonitor_ScreenArt").gameObject.SetActive(false);
            var screen = monitor.Find("Telemetry");
            monitor.position += Monitor.transform.position - screen.position - Vector3.right * .008f;

            var signal = PitArt.Place("Stations", "EntrySignal", transform);
            signal.position = new Vector3(-5.157f, 1.42f, .085f);
            string[] names = { "Stop", "Caution", "Go" };
            for (int i = 0; i < names.Length; ++i)
                lenses[i] = signal.Find("EntrySignal_" + names[i]).GetComponent<Renderer>();

            // Each cart has two authored axle centres. Keep all four salvage slots.
            for (int i = 0; i < 2; ++i)
            {
                var cart = PitArt.Place("Stations", "UsedTyreBay", transform);
                cart.position = new Vector3(-2.20f + i * 1.10f, 0, -4.70f);
                for (int j = 0; j < 2; ++j)
                {
                    var slot = cart.Find(j == 0 ? "UsedSlot_A" : "UsedSlot_B")
                        .gameObject.AddComponent<RackSlot>();
                    slot.GetComponent<BoxCollider>().enabled = false;
                    slot.SalvageOnly = true;
                    recycled[2*i+j] = slot;
                }
            }
        }

        internal void Configure(ServicePlan plan,bool continuing)
        {
            gameObject.SetActive(plan != null);
            if (plan == null) return;
            foreach (var slot in recycled)
            {
                if (!continuing && slot.Tire) slot.Clear(slot.Tire);
                slot.GetComponent<BoxCollider>().enabled = false;
            }
            Breaker.gameObject.SetActive(game.Air.Active);
            sparePad.gameObject.SetActive(game.Air.Shared);
            bool heat = plan.Has(BayOptions.Heater) && game.PrepareStock(plan);
            Lower.gameObject.SetActive(heat);
            Upper.gameObject.SetActive(heat);
            nextRefresh = 0;
        }

        static bool InRow(RackSlot slot, Role kind) =>
            (slot.transform.position.y > 1f) == (kind == Role.UpperRow);

        internal bool Cold(Role kind)
        {
            foreach (var slot in game.rackSlots)
                if (InRow(slot,kind) && slot.Tire && slot.Tire.Preparation?.Cold == true) return true;
            return false;
        }

        internal void Operate(Role kind, PlayerHands hands)
        {
            switch (kind)
            {
                case Role.Breaker:
                    game.Air.ResetBreaker();
                    game.Say("KOMPRESÖR DEVREDE");
                    break;
                case Role.Monitor:
                    Plan.Diagnosed = true;
                    game.Say(Plan.Summary());
                    break;
                case Role.UpperRow:
                case Role.LowerRow:
                    foreach (var slot in game.rackSlots)
                        if (InRow(slot,kind) && slot.Tire && slot.Tire.Preparation?.Cold == true)
                            slot.Tire.Preparation.Advance();
                    game.Say("ISITICI DEVREDE");
                    break;
                case Role.Recycle:
                    if (hands.HeldWing)
                    {
                        var wing = hands.ReleaseWing();
                        var y = wing.End == Axle.Front ? .93f : 1.31f;
                        wing.Place(transform,new(-3.63f,y,-5.16f),Quaternion.identity,false);
                    }
                    else
                    {
                        foreach (var slot in recycled)
                        {
                            if (slot.Tire) continue;
                            slot.Put(hands.TakeTopTireForPlacement(),true);
                            break;
                        }
                    }
                    game.Say("PARÇA AYRILDI");
                    break;
            }
            nextRefresh = 0;
            Sfx.Play2D(SfxId.UiTick,.42f);
        }

        void Heater(GarageStation control, string row)
        {
            if (!control.gameObject.activeSelf) return;
            int count = 0, hot = 0;
            foreach (var slot in game.rackSlots)
            {
                if (!InRow(slot,control.Kind) || !slot.Tire || slot.Tire.Preparation == null) continue;
                count++;
                if (slot.Tire.Preparation.Hot) hot++;
            }
            control.Label.text = row + "   /   " + hot + " SICAK";
            control.Label.color = count > 0 && hot == count ? Teal : Amber;
        }

        BaySignal lastSignal;
        string lastReason;
        void LateUpdate()
        {
            if (game.Paused || Plan == null) return;
            var state = game.Signal;
            string reason = game.car.ExitReason;
            if (Time.time < nextRefresh && state == lastSignal && reason == lastReason) return;
            lastSignal = state;
            lastReason = reason;
            nextRefresh = Time.time + .2f;
            bool caution = state is BaySignal.Incoming or BaySignal.Blocked or BaySignal.Ready or BaySignal.Leaving;
            bool clear = state == BaySignal.Clear;
            entry.Label.text = PitServiceRules.Sign(state);
            entry.Label.color = caution ? (Mathf.Repeat(Time.time,1f)<.5f ? Amber : Cream) : clear ? Teal : UIKit.Red;
            signals[0].color = caution || clear ? UIKit.NavySolid : UIKit.Red;
            signals[1].color = caution ? entry.Label.color : UIKit.NavySolid;
            signals[2].color = clear ? Teal : UIKit.NavySolid;
            for (int i = 0; i < lenses.Length; ++i)
            {
                Color c = signals[i].color;
                lensTint.SetColor("_BaseColor", c);
                lensTint.SetColor("_EmissionColor", c == UIKit.NavySolid ? Color.black : c * .6f);
                lenses[i].SetPropertyBlock(lensTint);
            }
            string detail = state is BaySignal.Waiting or BaySignal.Blocked ? reason : null;
            Monitor.Label.text = game.SeriesLabel + "    /    " + entry.Label.text + "\n" +
                (Plan.NeedsInspection ? "E  •  TEŞHİS ET" : (detail ?? Plan.Summary().Replace("  ·  ","  /  ")) + "\n" +
                 $"{Plan.Completed(game.car)} / {Plan.Jobs}     {UIKit.FormatTime(game.PitTime)}");
            if (game.Air.Active)
            {
                Breaker.Label.text = Tripped ? "SİGORTA  /  E" : $"HAVA   %{Mathf.RoundToInt(game.Air.Pressure*100)}";
                Breaker.Label.color = Tripped ? UIKit.Red : game.Air.Pressure < .5f ? Amber : Teal;
                if (game.Air.Shared)
                    sparePad.Label.color = !game.Air.Spare.IsHeld && Vector3.Distance(game.Air.Spare.transform.position,BayAir.Home)<.65f ? Teal : Amber;
            }
            Heater(Upper,"ÜST");
            Heater(Lower,"ALT");
            for (int i=0; i<2; i++)
                parking[i].Label.color = Vector3.Distance(game.jacks[i].transform.position,
                    parking[i].transform.position + Vector3.forward * 1.45f) < .65f ? Teal : Amber;
            parking[2].Label.color = !game.gun.IsHeld && Vector3.Distance(game.gun.transform.position,new(-4.25f,.92f,-1.14f)) < .6f ? Teal : Amber;
            parking[3].Label.color = Vector3.Distance(game.car.Fuel.transform.position,new(2.8f,.01f,-3.6f)) < .55f ? Teal : Amber;
        }
    }
}
