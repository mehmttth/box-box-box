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
        /// <summary>The empty hub is high enough to receive a single tire.</summary>
        public bool CanFit => Tire == null && AxleLifted;
        /// <summary>Last finished nut job: -1 loosened, +1 tightened, with its time.</summary>
        public int LastJob { get; private set; }
        public float LastJobTime { get; private set; } = -9f;
        // Both ends of the tool use the same two turns. Breakaway is slower than
        // free spinning, and torque comes back on the final turn during fitting.
        internal static float ThreadTravel(float direction, float progress)
        {
            float t = Mathf.Clamp01(progress);
            float drag = .65f * t * (1f - t);
            return direction > 0f ? t + drag : t - drag;
        }

        void PoseNut()
        {
            if (!Tire) return;
            float travel = ThreadTravel(NutTight ? -1f : 1f, NutProgress);
            float loose = NutTight ? travel : 1f - travel;
            Tire.SetNut(720f * loose, loose);
        }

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
            LastJob = 0;
            LastJobTime = -9f;
            PoseNut();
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
        public int GunAction => Tire == null || Fitting || (car && !car.NeedsWheel(this)) ? 0 : NutTight ? -1 : 1;

        /// <summary>Advance the nut job; returns true when the job completed this frame.</summary>
        public bool WorkNut(float dt)
        {
            int a = GunAction;
            if (a == 0) return false;
            NutProgress += dt / (a < 0 ? loosenTime : tightenTime);
            PoseNut();
            if (NutProgress >= 1f)
            {
                NutProgress = 0;
                NutTight = a > 0;
                PoseNut();
                LastJob = a; LastJobTime = Time.time;
                Sfx.PlayExact(a > 0 ? SfxId.NutTightened : SfxId.NutLoosened, NutPosition, .95f, a > 0 ? 1.08f : .88f);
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
            PoseNut();
        }

        // ------------------------------------------------------------ E: remove / fit
        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (car && !car.NeedsWheel(this)) return Prompt.None;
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
            if (hands.TireCount > 1) return new Prompt("E", "ÖNCE BİR LASTİK BIRAK", false);
            if (!AxleLifted) return new Prompt("E", axle == Axle.Front ? "ÖNCE ÖN KRİKOYU KALDIR" : "ÖNCE ARKA KRİKOYU KALDIR", false);
            return new Prompt("E", hands.stack.Top && hands.stack.Top.IsWorn ? "ESKİ LASTİĞİ TAK" : "YENİ LASTİĞİ TAK");
        }

        public void Interact(PlayerHands hands)
        {
            if (car && !car.NeedsWheel(this)) return;
            if (Tire != null)
            {
                if (!CanRemove || !hands.HandsFree) return;
                var t = Tire;
                hands.TakeTire(t, false, pullFromCar: true);
                Sfx.Play(SfxId.RubberThud, transform.position, 0.6f, 1.1f);
            }
            else if (hands.TireCount == 1 && CanFit)
            {
                var t = hands.TakeTopTireForPlacement();
                if (t == null) return;
                Tire = t;
                NutTight = false;
                Fitting = true;
                t.SetMounted(this, sliding: true);
                PoseNut();
                StartCoroutine(SlideOn(t, hands.GetComponent<CharacterController>()));
                Changed?.Invoke(this);
            }
        }

        System.Collections.IEnumerator SlideOn(Tire t, CharacterController fitter)
        {
            var from = t.transform.localPosition;
            var rotation = t.transform.localRotation;
            const float align = .15f, contact = .255f, finish = .34f;
            bool sliding = false, seated = false;
            for (float elapsed = 0f; ; elapsed += Time.deltaTime)
            {
                if (!t || t.MountedOn != this || Tire != t || !Fitting) yield break;
                // The recorded scrape in TireSeat precedes the clunk by about 100 ms.
                if (!sliding && elapsed >= align)
                {
                    Sfx.PlayExact(SfxId.TireSeat, transform.position, .87f);
                    sliding = true;
                }
                if (!seated && elapsed >= contact)
                {
                    car?.Bump(axle, .018f);
                    seated = true;
                }
                if (elapsed >= finish) break;
                var outside = Vector3.left * .205f;
                float approach = Mathf.SmoothStep(0f, 1f, elapsed / align);
                float push = Mathf.InverseLerp(align, contact, elapsed);
                float settle = Mathf.InverseLerp(contact, finish, elapsed);
                var position = Vector3.Lerp(from, outside, approach) * (1f - push * push);
                position += Vector3.left * (.013f * Mathf.Sin(settle * Mathf.PI) * (1f - settle));
                t.transform.SetLocalPositionAndRotation(position, Quaternion.Slerp(rotation, Quaternion.identity, approach));
                yield return null;
            }
            t.SeatOn(this, fitter);
            Fitting = false;
            Changed?.Invoke(this);
        }
    }
}
