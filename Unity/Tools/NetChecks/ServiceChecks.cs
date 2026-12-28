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
            return count;
        }
    }
}
