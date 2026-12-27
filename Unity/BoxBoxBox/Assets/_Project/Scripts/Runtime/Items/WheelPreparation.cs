using UnityEngine;

namespace BoxBoxBox
{
    // Each rack cradle operates independently. Readiness follows the wheel when
    // passed to another mechanic or returned to a different slot.
    internal sealed class WheelPreparation
    {
        const float HeatDuration = 3f;
        const int Target = 20; // tenths of a bar, an arcade target
        readonly bool heater, gauge;
        bool measured;
        int pressure;
        float finish = -1f;
        internal WheelPreparation(ServicePlan plan, int slot)
        {
            heater = plan.Has(BayOptions.Heater);
            gauge = plan.Has(BayOptions.Gauge);
            pressure = Target + (slot % 3 - 1)*3;
        }
        internal bool Cold => heater && finish < 0;
        internal bool Hot => !heater || (finish >= 0 && Time.time >= finish);
        internal bool Ready => Hot && (!gauge || (measured && pressure == Target));

        internal Prompt Prompt()
        {
            if (!Hot)
            {
                if (finish < 0) return new Prompt("E", "ISITICIYI AÇ");
                float t = Mathf.Clamp01(1 - (finish - Time.time) / HeatDuration);
                return new Prompt("E", $"ISINIYOR  {Mathf.RoundToInt(20+60*t)}°C", false);
            }
            if (gauge && !measured) return new Prompt("E","BASINCI ÖLÇ");
            if (gauge && pressure != Target)
                return new Prompt("E",pressure < Target ? "1,7 BAR · ŞİŞİR" : "2,3 BAR · İNDİR");
            return new Prompt("E", gauge ? "2,0 BAR · AL" : "80°C · AL");
        }

        internal void Advance()
        {
            if (!Hot)
            {
                if (finish < 0) finish = Time.time + HeatDuration;
            }
            else if (!measured) measured = true;
            else pressure = Target;
        }
    }
}
