using System.Text;

namespace BoxBoxBox
{
    [System.Flags]
    internal enum BayOptions { None = 0, Heater = 1, Gauge = 2, Inspect = 4, SharedAir = 8, Breaker = 16 }

    // Values at pit entry. Drafts in the menu are copied before a run begins.
    internal sealed partial class ServicePlan
    {
        internal const int WearLimit = PitServiceRules.WearLimit, FuelLimit = PitServiceRules.FuelLimit;
        internal static readonly string[] Corners = { "SOL ÖN", "SAĞ ÖN", "SOL ARKA", "SAĞ ARKA" };
        internal readonly int[] Wear = new int[4];
        internal bool Front, Rear;
        internal BayOptions Options;
        internal bool Has(BayOptions option) => (Options & option) != 0;
        internal bool Diagnosed { get; set; }
        internal bool NeedsInspection => Has(BayOptions.Inspect) && !Diagnosed;
        internal bool PrepareTires => TireCount > 0 && Has(BayOptions.Heater | BayOptions.Gauge);
        internal int Fuel = 100;
        internal bool Refuel => PitServiceRules.NeedsFuel(Fuel);
        internal bool Replace(int index) => PitServiceRules.NeedsTire(Wear[index]);
        internal int TireCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Wear.Length; ++i) if (Replace(i)) n++;
                return n;
            }
        }
        internal int Jobs => TireCount + (Front ? 1 : 0) + (Rear ? 1 : 0) + (Refuel ? 1 : 0);
        internal ServicePlan Copy()
        {
            var copy = new ServicePlan { Fuel = Fuel, Front = Front, Rear = Rear, Options = Options };
            Wear.CopyTo(copy.Wear, 0);
            return copy;
        }

        // Always copy the actual readings, never the projection or the most
        // recently delivered packet. Weather and subsequent hits cannot edit it.
        internal static ServicePlan FromVehicle(CrewRaceState vehicle)
        {
            var plan=new ServicePlan { Fuel=vehicle.Fuel, Front=vehicle.Front, Rear=vehicle.Rear };
            plan.Wear[0]=vehicle.LF; plan.Wear[1]=vehicle.RF;
            plan.Wear[2]=vehicle.LR; plan.Wear[3]=vehicle.RR;
            return plan;
        }

        internal string Summary()
        {
            if (NeedsInspection) return "TEŞHİS İÇİN MONİTÖRE GİT";
            var text = new StringBuilder();
            if (TireCount > 0) text.Append(TireCount).Append(" LASTİK");
            void Append(string job)
            {
                if (text.Length > 0) text.Append("  ·  ");
                text.Append(job);
            }
            if (Front || Rear) Append(Front && Rear ? "2 KANAT" : Front ? "ÖN KANAT" : "ARKA KANAT");
            if (Refuel) Append($"YAKIT +%{100-Fuel}");
            return text.ToString();
        }
    }
}
