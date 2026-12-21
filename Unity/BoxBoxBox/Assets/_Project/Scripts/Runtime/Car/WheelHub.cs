using UnityEngine;

namespace BoxBoxBox
{
    public enum Axle { Front, Rear }
    public enum HubStatus { OldTight, OldLoose, Empty, NewLoose, NewTight }

    /// <summary>
    /// One wheel corner of the car: which tire is on it, and whether the
    /// centre nut is tight. Tracked separately for each of the four corners.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    public sealed class WheelHub : MonoBehaviour, IInteractable
    {
        public string cornerName = "LF";     // LF, RF, LR, RR
        public Axle axle;
        public PitCar car;
        public float loosenTime = 0.85f;
        public float tightenTime = 1.05f;

        public Tire Tire { get; private set; }
        public bool NutTight { get; private set; }
        public bool Fitting { get; private set; }
        public float NutProgress { get; private set; }   // 0..1 current gun job
        public Highlight Highlight => Tire ? Tire.highlight : null;
        public Transform PromptAnchor => transform;
        /// <summary>World position of the centre nut, for the gun and the HUD ring.</summary>
        public Vector3 NutPosition => transform.TransformPoint(new Vector3(-0.12f, 0, 0));

        public event System.Action<WheelHub> Changed;

        public HubStatus Status
        {
            get
            {
                if (Tire == null) return HubStatus.Empty;
                if (Tire.IsWorn) return NutTight ? HubStatus.OldTight : HubStatus.OldLoose;
                return NutTight ? HubStatus.NewTight : HubStatus.NewLoose;
            }
        }

        public bool AxleLifted => car && car.IsAxleLifted(axle);
        /// <summary>E would take the tire off now (same rule the HUD shows).</summary>
        public bool CanRemove => Tire != null && !Fitting && !NutTight && AxleLifted;
        /// <summary>E would fit a carried tire now.</summary>
        public bool CanFit => Tire == null && AxleLifted;
        /// <summary>Last finished nut job: -1 loosened, +1 tightened, with its time.</summary>
        public int LastJob { get; private set; }
        public float LastJobTime { get; private set; } = -9f;
        float _nutSpin;

        void Awake()
        {
            var sc = GetComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.3f;
        }

        public void InstallInstant(Tire t, bool tight)
        {
            Fitting = false;
            Tire = t;
            t.SetMounted(this);
            NutTight = tight;
            NutProgress = 0;
            t.SetNut(0f, tight ? 0f : 1f);
            Changed?.Invoke(this);
        }

        public void ClearTire(Tire t)
        {
            if (Tire != t) return;
            Tire = null; Fitting = false; NutTight = false; NutProgress = 0;
            Changed?.Invoke(this);
        }

        // ------------------------------------------------------------ gun work
        /// <summary>What the gun would do here now: -1 loosen, +1 tighten, 0 nothing.</summary>
        public int GunAction => Tire == null || Fitting ? 0 : NutTight ? -1 : 1;

        /// <summary>Advance the nut job; returns true when the job completed this frame.</summary>
        public bool WorkNut(float dt)
        {
            int a = GunAction;
            if (a == 0) return false;
            NutProgress += dt / (a < 0 ? loosenTime : tightenTime);
            // the nut itself turns (loosen anticlockwise, tighten clockwise as seen
            // from outside) and walks out / in along its thread
            _nutSpin += (a < 0 ? -1f : 1f) * 620f * dt;
            float out01 = a < 0 ? Mathf.SmoothStep(0f, 1f, NutProgress) : 1f - Mathf.SmoothStep(0f, 1f, NutProgress);
            if (Tire) Tire.SetNut(_nutSpin, out01);
            if (NutProgress >= 1f)
            {
                NutProgress = 0;
                NutTight = a > 0;
                if (Tire) Tire.SetNut(_nutSpin, NutTight ? 0f : 1f);
                LastJob = a; LastJobTime = Time.time;
                Sfx.Play(a > 0 ? SfxId.NutTightened : SfxId.NutLoosened, NutPosition, 0.95f);
                Changed?.Invoke(this);
                return true;
            }
            return false;
        }

        /// <summary>A job released half-way unwinds back to where the nut was.</summary>
        public void DecayNut(float dt)
        {
            if (NutProgress <= 0f) return;
            NutProgress = Mathf.Max(0, NutProgress - dt * 1.5f);
            if (Tire) Tire.SetNut(_nutSpin, NutTight ? 0f : 1f);
        }

        // ------------------------------------------------------------ E: remove / fit
        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (hands.GrabbedJack || Fitting) return Prompt.None;
            if (Tire != null)
            {
                if (hands.HoldsGun) return Prompt.None; // LMB prompt comes from the gun
                if (NutTight) return new Prompt("E", "ÖNCE BİJONU SÖK", false);
                if (!AxleLifted) return new Prompt("E", axle == Axle.Front ? "ÖNCE ÖN KRİKOYU KALDIR" : "ÖNCE ARKA KRİKOYU KALDIR", false);
                if (!hands.HandsFree) return new Prompt("E", "ELLERİN DOLU", false);
                return new Prompt("E", Tire.IsWorn ? "ESKİ LASTİĞİ ÇIKAR" : "LASTİĞİ ÇIKAR");
            }
            if (hands.TireCount == 0) return hands.HoldsGun ? Prompt.None : new Prompt("E", "BOŞ GÖBEK", false);
            if (!AxleLifted) return new Prompt("E", axle == Axle.Front ? "ÖNCE ÖN KRİKOYU KALDIR" : "ÖNCE ARKA KRİKOYU KALDIR", false);
            return new Prompt("E", hands.stack.Top && hands.stack.Top.IsWorn ? "ESKİ LASTİĞİ TAK" : "YENİ LASTİĞİ TAK");
        }

        public void Interact(PlayerHands hands)
        {
            if (Tire != null)
            {
                if (!CanRemove || !hands.HandsFree) return;
                var t = Tire;
                hands.TakeTire(t, false, pullFromCar: true);
                Sfx.Play(SfxId.RubberThud, transform.position, 0.6f, 1.1f);
            }
            else if (hands.TireCount > 0 && CanFit)
            {
                var t = hands.TakeTopTireForPlacement();
                if (t == null) return;
                Tire = t;
                NutTight = false;
                Fitting = true;
                t.SetMounted(this, sliding: true);
                t.SetNut(_nutSpin, 1f);
                StartCoroutine(SlideOn(t, hands.GetComponent<CharacterController>()));
                Changed?.Invoke(this);
            }
        }

        System.Collections.IEnumerator SlideOn(Tire t, CharacterController fitter)
        {
            Vector3 p0 = t.transform.localPosition; Quaternion r0 = t.transform.localRotation;
            // approach from outside along the axle, then push home
            Vector3 outside = new Vector3(-0.22f, 0, 0);
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.26f)
            {
                if (!t || t.MountedOn != this || Tire != t) yield break;
                float e = k * k * (3 - 2 * k);
                Vector3 mid = Vector3.Lerp(p0, outside, e);
                t.transform.localPosition = Vector3.Lerp(mid, Vector3.zero, e * e);
                t.transform.localRotation = Quaternion.Slerp(r0, Quaternion.identity, Mathf.Clamp01(e * 1.4f));
                yield return null;
            }
            if (!t || t.MountedOn != this || Tire != t) yield break;
            t.SeatOn(this, fitter);
            Fitting = false;
            Changed?.Invoke(this);
            Sfx.Play(SfxId.TireSeat, transform.position, 0.8f);
            car?.Bump(axle, 0.012f);
        }
    }
}
