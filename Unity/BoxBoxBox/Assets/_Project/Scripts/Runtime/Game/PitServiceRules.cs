using System;

namespace BoxBoxBox
{
    public enum SessionPhase { WaitingForCar, Service, Leaving, Results, Paused, Preparation }
    public enum TireState { Free, Carried, Mounted, Racked, OnHelmet }
    internal enum StockAction { Keep, RefreshRack, ReturnToRack }

    // A series owns one fixed set of wheels. Only the four mounted ones
    // travel with the car. Keep usable loose stock wherever the crew staged it.
    internal static class SeriesBay
    {
        internal static bool CanAdmit(SessionPhase phase,bool away,bool hasOrder,CrewStage race) =>
            phase==SessionPhase.Preparation && away && !hasOrder && race==CrewStage.Service;
        internal static bool HasNext(bool planned,int length,int number) =>
            planned && (length==0 || number<length);
        internal static bool Persistent(bool planned,int length) => planned && length!=1;
        internal static bool EquipForTires(bool series,int tireJobs) => series || tireJobs>0;
        internal static bool CanChange(bool another,SessionPhase phase,bool away,float remaining) =>
            another && phase==SessionPhase.Results && away && remaining<=0;

        // Preserve old loose wheels as clutter unless the next order could
        // strand the team. A used rack or salvage slot can be recycled now.
        internal static StockAction Restock(TireState state,bool worn,bool mainRack,
            bool settled,bool lost,int fresh,bool slotAvailable)
        {
            if(!worn) return StockAction.Keep;
            if(state==TireState.Racked && mainRack) return StockAction.RefreshRack;
            if(!slotAvailable) return StockAction.Keep;
            if(state==TireState.Racked || (state==TireState.Free && settled && (lost || fresh<4)))
                return StockAction.ReturnToRack;
            return StockAction.Keep;
        }
    }
    internal enum BaySignal { Incoming, Working, Waiting, Blocked, Ready, Leaving, Clear }

    internal static class PitServiceRules
    {
        internal const int WearLimit=75, FuelLimit=60;
        internal static bool NeedsTire(int wear) => wear>=WearLimit;
        internal static bool NeedsFuel(int fuel) => fuel<FuelLimit;

        // The checklist measures work. Only the car's release checks can
        // confirm that the axles are down, the jacks out and the lane clear.
        internal static BaySignal Signal(SessionPhase phase, bool serviced, bool blocked, string reason)
        {
            if (phase == SessionPhase.WaitingForCar) return BaySignal.Incoming;
            if (phase == SessionPhase.Leaving) return BaySignal.Leaving;
            if (phase == SessionPhase.Results) return BaySignal.Clear;
            if (phase != SessionPhase.Service || !serviced) return BaySignal.Working;
            if (blocked) return BaySignal.Blocked;
            return reason == null ? BaySignal.Ready : BaySignal.Waiting;
        }

        internal static string Sign(BaySignal state) => state switch
        {
            BaySignal.Incoming => "▼   ARAÇ GELİYOR   ▼",
            BaySignal.Blocked => "ÇIKIŞI AÇ",
            BaySignal.Ready => "ÇIKIŞ HAZIR",
            BaySignal.Leaving => "ARAÇ ÇIKIYOR",
            BaySignal.Clear => "PİT BOŞ",
            _ => "SERVİS"
        };

        internal static string Counter(BaySignal state) => state switch
        {
            BaySignal.Waiting => "BEKLE",
            BaySignal.Blocked => "ÇIKIŞI AÇ",
            BaySignal.Ready => "HAZIR",
            BaySignal.Leaving => "ÇIKIYOR",
            BaySignal.Clear => "BİTTİ",
            _ => "GARAJ"
        };

        // The marker and the E action must pass the same geometric test.
        internal static bool InDockWindow(float gap, float range, float alignment, float heightError) =>
            gap < range && alignment > .6f && Math.Abs(heightError) <= .01f;

        // Keep the wider range for an already engaged tool. The same decision
        // tells the mechanic how to correct a failed first approach.
        internal static string GunPosition(float range, float outside, float facing, float aim, bool locked)
        {
            if (range < .18f) return "BİRAZ GERİ ÇEKİL";
            if (range > (locked ? 1.08f : .95f)) return "BİJONA YAKLAŞ";
            if (outside < (locked ? .6f : .72f)) return "TEKERİN KARŞISINA GEÇ";
            if (facing < (locked ? .48f : .58f) || aim < (locked ? .45f : .56f)) return "BİJONA DÖN";
            return null;
        }

        // A loose but seated wheel supports the axle during a jack drill.
        // Release of the car additionally requires every nut to be secured.
        internal static string WheelBlocker(int mounted, bool fitting, bool loose, bool turning, bool lowering)
        {
            if (mounted != (lowering ? 2 : 4)) return "LASTİK EKSİK";
            if (fitting) return "LASTİK TAKILIYOR";
            if (lowering) return null;
            if (loose) return "GEVŞEK BİJON VAR";
            return turning ? "BİJON İŞLEMİ" : null;
        }

        internal static string FuelBlocker(bool required, bool full, bool connected)
        {
            if (!required) return null;
            if (connected) return "YAKIT İKMALİ";
            return full ? null : "YAKIT GEREKLİ";
        }

        internal static float FuelLevel(float level, bool triggerOnTarget, bool coupled, float dt, float duration) =>
            triggerOnTarget && coupled ? Math.Min(1f, level + dt / duration) : level;

        internal static bool LaunchGrace(float elapsed, bool hasPartner) => elapsed < (hasPartner ? .03f : .12f);
        internal static bool Airborne(float sinceGround, bool unlanded, float speedSquared) =>
            sinceGround > .09f && (unlanded || speedSquared > 2.5f);
        internal static bool CanThrowWheel(int carried, bool placing) => carried == 1 && !placing;
    }

    // Host and guest HUDs share the session but each has its own hands.
    internal struct PlacementWarning
    {
        string text;
        float until, reachAtFailure;

        internal void Show(string message, float now, float reach)
        {
            text = message;
            until = now + 1.4f;
            reachAtFailure = reach;
        }

        internal string Read(float now, float reach, bool acting)
        {
            if (acting || reach > reachAtFailure || now >= until) this = default;
            return text;
        }
    }
}
