using UnityEngine;

namespace BoxBoxBox
{
    internal sealed partial class ServicePlan
    {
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
    }
}
