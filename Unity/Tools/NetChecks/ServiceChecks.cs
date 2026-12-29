using System;

namespace BoxBoxBox
{
    public static class ServiceChecks
    {
        public static int Run()
        {
            int count = 0;
            void Check(bool ok, string name)
            {
                if (!ok) throw new InvalidOperationException("Pit service: " + name);
                count++;
            }
            bool Dock(float gap, float align, float height) =>
                PitServiceRules.InDockWindow(gap, .24f, align, height);
            Check(Dock(.23f, .61f, .01f), "inside window");
            Check(Dock(.23f, .61f, -.01f), "negative floor tolerance");
            Check(!Dock(.24f, .99f, 0f), "range limit");
            Check(!Dock(.1f, .60f, 0f), "wrong angle");
            Check(!Dock(.1f, .99f, .011f), "airborne");
            Check(!Dock(.1f, .99f, -.011f), "below floor");

            string Wheels(int n, bool fitting = false, bool loose = false, bool turning = false, bool lower = false)
                => PitServiceRules.WheelBlocker(n, fitting, loose, turning, lower);
            for (int n = 0; n < 4; ++n)
                Check(Wheels(n, loose:true) == "LASTİK EKSİK", "missing first " + n);
            Check(Wheels(4, fitting:true, loose:true) == "LASTİK TAKILIYOR", "seating");
            Check(Wheels(4, loose:true) == "GEVŞEK BİJON VAR", "loose");
            Check(Wheels(4, turning:true) == "BİJON İŞLEMİ", "approach or partial turn");
            Check(Wheels(4) == null, "tight including worn set");
            Check(Wheels(0, lower:true) != null, "empty axle");
            Check(Wheels(1, lower:true) != null, "one missing");
            Check(Wheels(2, fitting:true, lower:true) != null, "still sliding");
            Check(Wheels(2, loose:true, lower:true) == null, "loose seated pair supports axle");
            Check(Wheels(2, lower:true) == null, "tight seated pair");

            float Tick(float level, bool aim, bool coupled) => PitServiceRules.FuelLevel(level, aim, coupled, .8f, 3.2f);
            float part = Tick(.25f, true, true);
            Check(part == .5f, "partial fill");
            Check(Tick(part, false, true) == part, "release");
            Check(Tick(part, false, false) == part, "disconnected");
            Check(Tick(part, true, false) == part, "reconnecting");
            Check(Tick(part, true, true) == .75f, "resume");
            Check(Tick(.9f, true, true) == 1f, "clamp");
            Check(PitServiceRules.FuelBlocker(false, false, false) == null, "no fuel job");
            Check(PitServiceRules.FuelBlocker(true, false, false) == "YAKIT GEREKLİ", "unfinished");
            Check(PitServiceRules.FuelBlocker(true, true, true) == "YAKIT İKMALİ", "nozzle attached");
            Check(PitServiceRules.FuelBlocker(true, true, false) == null, "full and clear");

            string Aim(float range, float outside, float facing, float aim = 1f, bool locked = false)
                => PitServiceRules.GunPosition(range, outside, facing, aim, locked);
            Check(Aim(.9324f, .478f, .54f) == "TEKERİN KARŞISINA GEÇ", "recorded first RF approach");
            Check(Aim(1.0491f, 1f, 1f) == "BİJONA YAKLAŞ", "second RF distance alone");
            Check(Aim(.18f, .72f, .58f, .56f) == null, "near boundary");
            Check(Aim(.95f, .72f, .58f, .56f) == null, "far boundary");
            Check(Aim(.17f, 1f, 1f) == "BİRAZ GERİ ÇEKİL", "too close");
            Check(Aim(.5f, .8f, .57f) == "BİJONA DÖN", "turn to face wheel");
            Check(Aim(.5f, 1f, 1f, .55f) == "BİJONA DÖN", "look towards hub");
            Check(Aim(1.08f, .60f, .48f, .45f, true) == null, "existing lock tolerance");
            Check(Aim(1.081f, 1f, 1f, 1f, true) != null, "release lock");

            PlacementWarning host = default, guest = default;
            host.Show("gun", 10f, 8f);
            Check(guest.Read(10f, 8f, false) == null, "no leak to guest");
            guest.Show("wing", 10f, 9f);
            Check(host.Read(10.1f, 8f, false) == "gun", "guest cannot overwrite host");
            Check(guest.Read(10.1f, 9f, false) == "wing", "guest owns warning");
            Check(host.Read(10.2f, 10f, false) == null, "reach dismisses warning");
            Check(guest.Read(10.3f, 9f, false) == "wing", "other reach has no effect");
            Check(guest.Read(10.4f, 9f, true) == null, "new action dismisses warning");
            Check(guest.Read(10.5f, 9f, false) == null, "warning stays dismissed");
            host.Show("fuel", 11f, 10f);
            Check(host.Read(12.41f, 10f, false) == null, "expires");
            guest.Show("tire", 13f, 11f);
            guest = default;
            Check(guest.Read(13.1f, -9f, false) == null, "next bay");
            return count;
        }

        public static int Series()
        {
            int n=0;
            void Check(bool ok,string name)
            {
                if(!ok) throw new InvalidOperationException("Series bay: "+name);
                n++;
            }
            Check(!SeriesBay.Persistent(false,0) && !SeriesBay.HasNext(false,0,1),"classic two-car path remains separate");
            Check(!SeriesBay.Persistent(true,1) && !SeriesBay.HasNext(true,1,1),"single solo or crew service");
            Check(SeriesBay.Persistent(true,3) && SeriesBay.HasNext(true,3,1) &&
                SeriesBay.HasNext(true,3,2) && !SeriesBay.HasNext(true,3,3),"three orders then results");
            Check(SeriesBay.Persistent(true,0) && SeriesBay.HasNext(true,0,500),"endless order");
            Check(SeriesBay.EquipForTires(true,0) && !SeriesBay.EquipForTires(false,0) &&
                SeriesBay.EquipForTires(false,2),"equipment can be prepared on fuel-only opening stop");
            Check(!SeriesBay.CanChange(true,SessionPhase.Service,false,0) &&
                !SeriesBay.CanChange(true,SessionPhase.Leaving,false,0),"blocked exit cannot roll order");
            Check(!SeriesBay.CanChange(true,SessionPhase.Results,false,-1) &&
                !SeriesBay.CanChange(true,SessionPhase.Results,true,.001f),"wait for lane and intermission");
            Check(SeriesBay.CanChange(true,SessionPhase.Results,true,0) &&
                !SeriesBay.CanChange(true,SessionPhase.WaitingForCar,true,-1),"one transition only");
            Check(!SeriesBay.CanChange(false,SessionPhase.Results,true,-1),"terminal car stays in results");
            foreach(TireState state in Enum.GetValues(typeof(TireState)))
                Check(SeriesBay.Restock(state,false,false,true,false,0,true)==StockAction.Keep,
                    "preserve prepared wheel "+state);
            foreach(var protectedState in new[]{TireState.Carried,TireState.OnHelmet,TireState.Mounted})
                Check(SeriesBay.Restock(protectedState,true,false,true,true,0,true)==StockAction.Keep,
                    "never reclaim "+protectedState);
            Check(SeriesBay.Restock(TireState.Free,true,false,false,false,0,true)==StockAction.Keep,"mid-flight");
            Check(SeriesBay.Restock(TireState.Free,true,false,true,false,4,true)==StockAction.Keep,"safe loose clutter");
            Check(SeriesBay.Restock(TireState.Free,true,false,true,true,7,true)==StockAction.ReturnToRack,"lost used wheel");
            Check(SeriesBay.Restock(TireState.Free,true,false,true,false,3,true)==StockAction.ReturnToRack,
                "settled wheel after release or disconnect restores minimum supply");
            Check(SeriesBay.Restock(TireState.Racked,true,false,true,false,6,true)==StockAction.ReturnToRack,
                "salvage feeds vacant cradle");
            Check(SeriesBay.Restock(TireState.Racked,true,true,true,false,2,false)==StockAction.RefreshRack,
                "old stock on main rack stays in its own cradle");
            Check(SeriesBay.Restock(TireState.Racked,true,false,true,false,0,false)==StockAction.Keep &&
                SeriesBay.Restock(TireState.Free,true,false,true,true,0,false)==StockAction.Keep,"never overwrite occupied cradle");
            // Repeated maximum-size jobs, no new identities, empty shelf at
            // the handoff and six protected/loose wheels in the bay.
            int ready=10,used=0;
            for(int order=1;order<=30;order++)
            {
                if(ready<4 || ready+used+4!=PitLayout.TireCount) throw new InvalidOperationException("stock "+order);
                ready-=4; used+=4;
                while(used>0 && SeriesBay.Restock(TireState.Free,true,false,true,false,ready,true)==StockAction.ReturnToRack)
                { ++ready; --used; }
            }
            Check(ready==4 && used==6,"fixed pool remains serviceable without respawning");
            var versions=new PitVersions();
            const ushort id=PitLayout.Tires;
            uint first=versions.Observe(id,1,12,1);
            var request=new PitFocus(id,first);
            uint next=versions.Observe(id,2,12,1);
            Check(!request.Matches(id,next) && next==versions.Observe(id,2,12,1),"new vehicle invalidates pending ownership request once");
            Check(next!=versions.Observe(id,2,0,0),"disconnect releases ownership revision");
            return n;
        }

        public static int GarageSignals()
        {
            int n = 0;
            void Expect(SessionPhase phase, bool serviced, bool blocked, string reason,
                BaySignal expected, string sign, string counter)
            {
                var signal = PitServiceRules.Signal(phase, serviced, blocked, reason);
                if (signal != expected || PitServiceRules.Sign(signal) != sign ||
                    PitServiceRules.Counter(signal) != counter)
                    throw new InvalidOperationException($"Garage {phase} {reason}: {signal}, expected {expected}");
                n++;
            }
            const SessionPhase service = SessionPhase.Service;
            Expect(SessionPhase.WaitingForCar,false,false,null,BaySignal.Incoming,"▼   ARAÇ GELİYOR   ▼","GARAJ");
            Expect(service,false,false,null,BaySignal.Working,"SERVİS","GARAJ"); // inspection pending
            Expect(service,false,false,"YAKIT GEREKLİ",BaySignal.Working,"SERVİS","GARAJ");
            foreach (string reason in new[]{"ÖN KRİKOYU İNDİR","ARKA KRİKOYU İNDİR","ARAÇ İNİYOR",
                "ÖN KRİKOYU ÇEK","ARKA KRİKOYU ÇEK","BİJON İŞLEMİ"})
                Expect(service,true,false,reason,BaySignal.Waiting,"SERVİS","BEKLE");
            foreach (string reason in new[]{"YOLDAN ÇEKİL","YOLDA KRİKO VAR","YOLDA LASTİK VAR",
                "YOLDA TABANCA VAR","YOLDA YAKIT BİDONU VAR","YOLDA KANAT VAR"})
                Expect(service,true,true,reason,BaySignal.Blocked,"ÇIKIŞI AÇ","ÇIKIŞI AÇ");
            Expect(service,true,false,null,BaySignal.Ready,"ÇIKIŞ HAZIR","HAZIR");
            Expect(service,true,true,"YOLDAN ÇEKİL",BaySignal.Blocked,"ÇIKIŞI AÇ","ÇIKIŞI AÇ");
            Expect(SessionPhase.Leaving,true,false,null,BaySignal.Leaving,"ARAÇ ÇIKIYOR","ÇIKIYOR");
            Expect(SessionPhase.Results,true,false,null,BaySignal.Clear,"PİT BOŞ","BİTTİ");
            Expect(SessionPhase.WaitingForCar,true,true,"old",BaySignal.Incoming,"▼   ARAÇ GELİYOR   ▼","GARAJ");
            return n;
        }

        public static int WheelFlight()
        {
            int n = 0;
            void Check(bool ok, string reason)
            {
                if (!ok) throw new InvalidOperationException("Wheel flight: " + reason);
                n++;
            }
            Check(!PitServiceRules.CanThrowWheel(0,false), "empty");
            Check(PitServiceRules.CanThrowWheel(1,false), "single");
            Check(!PitServiceRules.CanThrowWheel(1,true), "supporting during placement");
            Check(!PitServiceRules.CanThrowWheel(2,false), "pair");
            Check(PitServiceRules.LaunchGrace(.029f,true), "leaving hand");
            Check(!PitServiceRules.LaunchGrace(.03f,true), "partner window");
            Check(PitServiceRules.LaunchGrace(.119f,false), "solo grace");
            Check(!PitServiceRules.LaunchGrace(.12f,false), "solo window");
            Check(!PitServiceRules.Airborne(.09f,false,64f), "just grounded");
            Check(PitServiceRules.Airborne(.3f,true,0f), "apex");
            Check(!PitServiceRules.Airborne(.3f,false,0f), "at rest");
            Check(PitServiceRules.Airborne(.3f,false,4f), "bounce");
            return n;
        }
    }
}
