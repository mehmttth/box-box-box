using System;

namespace BoxBoxBox
{
    internal static class PitServiceRules
    {
        // The marker and the E action must pass the same geometric test.
        internal static bool InDockWindow(float gap, float range, float alignment, float heightError) =>
            gap < range && alignment > .6f && Math.Abs(heightError) <= .01f;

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
    }
}
