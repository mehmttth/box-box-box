using System.Text;
using UnityEngine;

namespace BoxBoxBox
{
    [System.Flags]
    internal enum BayOptions { None = 0, Heater = 1, Gauge = 2, Inspect = 4, SharedAir = 8, Breaker = 16 }

    // Values at pit entry. Drafts in the menu are copied before a run begins.
    internal sealed class ServicePlan
    {
        internal const int WearLimit = PitServiceRules.WearLimit, FuelLimit = PitServiceRules.FuelLimit;
        internal static readonly string[] Corners = { "SOL ÖN", "SAĞ ÖN", "SOL ARKA", "SAĞ ARKA" };
        internal readonly int[] Wear = new int[4];
        internal bool Front, Rear;
        internal BayOptions Options;
        internal bool Has(BayOptions option) => (Options & option) != 0;
        internal bool Diagnosed;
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

        // Never follow a car with the same checklist, even with a repeated RNG seed.
        internal static ServicePlan Shuffle(ServicePlan previous)
        {
            var plan = new ServicePlan {
                Options = previous?.Options ?? BayOptions.None,
                Front = Random.value < .33f, Rear = Random.value < .25f,
                Fuel = Random.Range(1, 6) * 20
            };
            for (int i = 0; i < 4; i++) plan.Wear[i] = Random.Range(0, 6) * 20;
            if (plan.Jobs == 0) plan.Wear[Random.Range(0, 4)] = 100;
            if (previous != null && previous.SameJobs(plan))
            {
                if (plan.Jobs == 1 && plan.Front) plan.Rear = true;
                else plan.Front = !plan.Front;
            }
            return plan;
        }

        bool SameJobs(ServicePlan other)
        {
            if (Front != other.Front || Rear != other.Rear || Refuel != other.Refuel) return false;
            for (int i = 0; i < 4; i++) if (Replace(i) != other.Replace(i)) return false;
            return true;
        }

        internal bool TireDone(WheelHub hub) => hub.Tire && !hub.Tire.IsWorn && hub.NutTight && !hub.Fitting;
        internal int Completed(PitCar car)
        {
            int n = 0;
            for (int i = 0; i < 4; i++) if (Replace(i) && TireDone(car.hubs[i])) ++n;
            if (Front && car.FrontWing.Ready) ++n;
            if (Rear && car.RearWing.Ready) ++n;
            if (Refuel && car.Fuel.Full && !car.Fuel.Connected) ++n;
            return n;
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
