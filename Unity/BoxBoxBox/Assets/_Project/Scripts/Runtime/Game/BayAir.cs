using UnityEngine;

namespace BoxBoxBox
{
    // One reservoir per pit, advanced only on the host. A single wrench can run
    // continuously. Simultaneous jobs slow both tools without stalling a solo run.
    internal sealed class BayAir
    {
        internal bool Active { get; private set; }
        internal bool Tripped { get; private set; }
        internal float Pressure { get; private set; } = 1;
        internal float Torque => Active ? Mathf.Lerp(.47f,1,Mathf.InverseLerp(.34f,1,Pressure)) : 1f;
        internal WheelGun Spare { get; private set; }
        internal bool Shared => Spare && Spare.gameObject.activeSelf;
        internal static readonly Vector3 Home = new(-.70f,.22f,-1.34f);
        float breakerTime;

        internal void Configure(ServicePlan plan, WheelGun main, bool series)
        {
            Active = plan != null && SeriesBay.EquipForTires(series,plan.TireCount) &&
                plan.Has(BayOptions.SharedAir | BayOptions.Breaker);
            Pressure = 1f;
            Tripped = false;
            breakerTime = Active && plan.Has(BayOptions.Breaker) ? .32f : -1f;
            if (Active && plan.Has(BayOptions.SharedAir))
            {
                if (!Spare)
                {
                    Spare = Object.Instantiate(main, Home, Quaternion.identity);
                    Spare.name = "WheelGun B";
                    // The scene gun's sound mixer adds sources in Start. Don't play
                    // cloned loops as well as the spare's own mixer.
                    foreach (var source in Spare.GetComponents<AudioSource>())
                    {
                        source.enabled = false;
                        Object.Destroy(source);
                    }
                }
                Spare.gameObject.SetActive(true);
                Spare.ResetHeat();
                Spare.transform.SetPositionAndRotation(Home,Quaternion.identity);
                Spare.SetFree(Vector3.zero,Vector3.zero);
            }
            else if (Spare) Spare.gameObject.SetActive(false);
        }

        internal void Tick(PitStopSession game,float dt)
        {
            if (!Active || Tripped) return;
            bool first = game.gun.Working;
            bool second = Shared && Spare.Working;
            if (breakerTime > 0 && (first || second))
            {
                breakerTime -= dt;
                if (breakerTime <= 0)
                {
                    Tripped = true;
                    Pressure = 0;
                    game.Say("SİGORTA ATTI  /  KOMPRESÖRE GİT");
                    Sfx.Play2D(SfxId.AirHiss,.42f);
                    return;
                }
            }
            float target = first && second ? .34f : 1f;
            Pressure = Mathf.MoveTowards(Pressure,target,dt*(target < 1 ? 1.2f : .72f));
        }

        internal void ResetBreaker()
        {
            Tripped = false;
            breakerTime = -1;
            Pressure = .6f;
        }
    }
}
