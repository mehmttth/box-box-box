using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    public enum CarPhase { Away, Arriving, Stopped, Leaving }

    /// <summary>
    /// The race car, driven by a simple bot for now: it drives down the pit
    /// lane, stops in the box, waits for service and leaves once every wheel
    /// is on and tight, both axles are down and the exit path is clear.
    /// Front and rear axle heights come from the docked jacks and are smoothed
    /// with a spring, so the car tilts on one axle and settles on its
    /// suspension when lowered.
    /// </summary>
    public sealed class PitCar : MonoBehaviour
    {
        [Header("Parts")]
        public Transform chassis;
        public WheelHub[] hubs = new WheelHub[4];
        public JackPoint frontPoint, rearPoint;
        public Collider[] bodyColliders;
        public WingSocket FrontWing { get; internal set; }
        public WingSocket RearWing { get; internal set; }
        public FuelCan Fuel { get; private set; }
        public bool WingStop { get; private set; }
        internal ServicePlan Plan { get; private set; }
        internal bool NeedsFuel => Plan?.Refuel ?? WingStop;
        internal bool NeedsWheel(WheelHub hub)
        {
            if (Plan == null) return true;
            int i = System.Array.IndexOf(hubs, hub);
            return i >= 0 && Plan.Replace(i) && !Plan.TireDone(hub);
        }

        internal void ConfigureService(ServicePlan plan)
        {
            Plan = plan;
            for (int i = 0; i < hubs.Length; i++) hubs[i].Tire.SetWorn(plan.Replace(i));
            if (plan.Front) FrontWing.PrepareDamagedWing();
            if (plan.Rear) RearWing.PrepareDamagedWing();
            Fuel.SetLevel(plan.Fuel, plan.Refuel);
        }

        [Header("Pit lane (world, along the car's forward)")]
        public Vector3 boxPosition;
        public float approachDistance = 60f;
        public float exitDistance = 70f;
        public float laneSpeed = 21f;         // ~ 75 km/h pit limiter
        public float brakeDistance = 16f;

        [Header("Geometry")]
        public float frontAxleZ = 1.131f;
        public float rearAxleZ = -1.39f;
        public float wheelRadius = 0.36f;

        public CarPhase Phase { get; private set; } = CarPhase.Away;
        public bool ExitBlocked { get; private set; }
        public string ExitReason { get; private set; }
        /// <summary>The jack standing in the exit path, the held one first.</summary>
        internal FloorJack ExitJack { get; private set; }
        /// <summary>Every job on the car is finished; only getting it out of the box is left.</summary>
        internal bool WorkDone => Phase == CarPhase.Stopped && Serviced && WorkBlocker() == null
            && (Plan != null || WingStop || NewTireCount == 4);
        /// <summary>Tire stop requires a lift. Wing stop requires a seated, intact replacement.</summary>
        public bool Serviced { get; private set; }
        public float FrontLift => _front;
        public float RearLift => _rear;
        public event System.Action<PitCar> Stopped;
        public event System.Action<PitCar> Released;
        public event System.Action<PitCar> Gone;

        float _front, _frontVel, _rear, _rearVel;
        bool _frontRaised, _rearRaised;
        float _distance;           // signed distance from the box along forward (negative = before)
        float _speed;
        float _wait;
        float _hornCooldown;
        float _wheelSpin;
        AudioSource _engine;
        Vector3 _boxForward;
        readonly Collider[] _overlap = new Collider[32];

        Mesh _road;
        float _slope;
        const float TrackAcceleration = 18f;
        float ApproachStart => _road ? Mathf.Max(approachDistance, PitLaneRoute.Join + 26f) : approachDistance;
        float ExitEnd => _road ? Mathf.Max(exitDistance, PitLaneRoute.Join + 1f) : exitDistance;
        public float ApproachLeadTime => _road ? Mathf.Max(0f, (PitLaneRoute.WallEnd - approachDistance) / laneSpeed
            + 2f * (ApproachStart - PitLaneRoute.WallEnd) / (SpeedLimit(ApproachStart) + laneSpeed)) : 0f;

        void Awake()
        {
            _boxForward = transform.forward;
            _road = PitLaneRoute.Build(chassis);
            WingSocket.Install(this);
            Fuel = FuelCan.Install(this);
        }

        void OnDestroy()
        {
            if (_road) Destroy(_road);
        }

        void Start()
        {
            if (Sfx.I) _engine = Sfx.AttachLoop(gameObject, Sfx.I.EngineLoop, 60f);
        }

        // ------------------------------------------------------------ queries
        /// <summary>
        /// Single source of truth for "this axle is up": the jack docked under it
        /// is at full travel and not lowering. Wheel prompts, the HUD and the
        /// remove/fit rules all read this.
        /// </summary>
        public bool IsAxleLifted(Axle a)
        {
            var p = PointFor(a);
            var j = p ? p.Docked : null;
            return j != null && j.Lift01 >= 0.98f && !j.Lowering;
        }

        public JackPoint PointFor(Axle a) => a == Axle.Front ? frontPoint : rearPoint;

        public bool AllWheelsReady => WheelBlocker() == null;

        internal string WheelBlocker(Axle? lowering = null)
        {
            if (hubs == null || hubs.Length != 4) return "LASTİK EKSİK";
            int mounted = 0;
            bool fitting = false, loose = false, turning = false;
            foreach (var h in hubs)
            {
                if (!Mounted(h) || (lowering.HasValue && h.axle != lowering.Value)) continue;
                mounted++;
                fitting |= h.Fitting;
                loose |= !h.NutTight;
                turning |= h.NutProgress > 0f;
            }
            // The tool takes 0.36 s to approach the nut, longer than the
            // 0.35 s release delay. Wait even before the first turn.
            var session = PitStopSession.I;
            if (!lowering.HasValue && session && session.car == this)
                turning |= (session.hands && session.hands.GunJob) || (session.Guest && session.Guest.GunJob);
            return PitServiceRules.WheelBlocker(mounted, fitting, loose, turning, lowering.HasValue);
        }

        static bool Mounted(WheelHub h) => h && h.Tire && h.Tire.State == TireState.Mounted && h.Tire.MountedOn == h;

        public int NewTireCount
        {
            get
            {
                int n = 0;
                foreach (var h in hubs) if (h && h.Tire && !h.Tire.IsWorn && h.NutTight) n++;
                return n;
            }
        }

        static bool Down(JackPoint point) => !point || !point.Docked || point.Docked.Down;

        public bool JacksDown => Down(frontPoint) && Down(rearPoint) && _front < 0.01f && _rear < 0.01f;
        public bool JacksClear => (!frontPoint || !frontPoint.Docked) && (!rearPoint || !rearPoint.Docked);

        // Keep the reason and the release decision together. A worn tire secured
        // with its nut is safe to drive on and still counts as worn for scoring.
        string ServiceBlocker()
        {
            string work = WorkBlocker();
            if (work != null) return work;
            if (!Serviced) return null; // initial four tight tires must not release the arriving car
            if (!Down(frontPoint)) return "ÖN KRİKOYU İNDİR";
            if (!Down(rearPoint)) return "ARKA KRİKOYU İNDİR";
            if (!JacksDown) return "ARAÇ İNİYOR";
            if (!JacksClear) return frontPoint && frontPoint.Docked ? "ÖN KRİKOYU ÇEK" : "ARKA KRİKOYU ÇEK";
            return null;
        }

        string WorkBlocker()
        {
            if (FrontWing && FrontWing.Wing && FrontWing.Wing.Damaged) return "ÖN KANAT HASARLI";
            if (FrontWing && !FrontWing.Ready) return FrontWing.Wing ? "ÖN KANAT TAKILIYOR" : "ÖN KANAT EKSİK";
            if (RearWing && RearWing.Wing && RearWing.Wing.Damaged) return "ARKA KANAT HASARLI";
            if (RearWing && !RearWing.Ready) return RearWing.Wing ? "ARKA KANAT TAKILIYOR" : "ARKA KANAT EKSİK";
            string wheel = WheelBlocker();
            if (wheel != null) return wheel;
            if (Plan != null)
                for (int i = 0; i < 4; ++i)
                    if (Plan.Replace(i) && !Plan.TireDone(hubs[i])) return ServicePlan.Corners[i] + " LASTİK";
            return PitServiceRules.FuelBlocker(NeedsFuel, Fuel && Fuel.Full, Fuel && Fuel.Connected);
        }

        public void Bump(Axle a, float v)
        {
            if (a == Axle.Front) _frontVel -= v * 10f; else _rearVel -= v * 10f;
        }

        // ------------------------------------------------------------ control
        // Per-renderer overrides keep the shared body, spares and track cars intact.
        internal static void SetLivery(MeshRenderer renderer, bool second)
        {
            if (!renderer) return;
            var slots = renderer.sharedMaterials;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < slots.Length; i++)
            {
                switch (slots[i].name)
                {
                    case "M_2444C6": case "M_Pit_254784": case "M_122373":
                        block.SetColor("_BaseColor", new Color(1f, .68f, .045f));
                        break;
                    case "M_Pit_fa7222": case "M_ff6023":
                        block.SetColor("_BaseColor", new Color(.075f, .1f, .16f));
                        break;
                    default: continue;
                }
                renderer.SetPropertyBlock(second ? block : null, i);
            }
        }

        internal bool PrepareSecondCar()
        {
            if (!Fuel || !FrontWing || !RearWing) return false;
            WingStop = true;
            Serviced = false;
            _hornCooldown = 0;
            // The mounted wheel set is already secured. Reuse it without
            // touching any old wheels on the floor or in the player's hands.
            foreach (var hub in hubs) hub.Tire.SetWorn(false);
            FrontWing.PrepareDamagedWing();
            SetLivery(chassis.Find("Body/Core").GetComponent<MeshRenderer>(), true);
            SetLivery(RearWing.Wing.Model, true);
            Fuel.ShowInlet();
            return true;
        }

        public void BeginApproach()
        {
            Serviced = false;
            Phase = CarPhase.Arriving;
            _distance = -ApproachStart;
            _speed = SpeedLimit(ApproachStart);
            PlaceOnLane();
        }

        /// <summary>Out of sight, waiting to be sent in.</summary>
        public void ResetAway()
        {
            if (WingStop) SetLivery(chassis.Find("Body/Core").GetComponent<MeshRenderer>(), false);
            Plan = null;
            WingStop = false;
            _hornCooldown = 0;
            if (Fuel) Fuel.ResetCan();
            if (FrontWing) FrontWing.ResetParts();
            if (RearWing) RearWing.ResetParts();
            ResetLane();
        }

        internal void PrepareNextOrder()
        {
            // Release already required four tight hubs, two healthy wings,
            // no connected nozzle and no attached jacks. Keep that assembly.
            foreach (var hub in hubs) hub.Tire.Preparation=null;
            FrontWing.PrepareNextOrder();
            RearWing.PrepareNextOrder();
            ResetLane();
        }

        void ResetLane()
        {
            Phase = CarPhase.Away;
            _speed = 0; _front = _rear = 0; _frontVel = _rearVel = 0; _wait = 0;
            _frontRaised = _rearRaised = false;
            ExitBlocked = false;
            ExitReason = null;
            ExitJack = null;
            Serviced = false;
            _distance = -ApproachStart;
            PlaceOnLane();
            ApplyChassis();
        }

        public void ParkInstant()
        {
            Phase = CarPhase.Stopped;
            _distance = 0; _speed = 0;
            PlaceOnLane();
        }

        float SpeedLimit(float distance)
        {
            float beyond = _road ? Mathf.Max(0f, distance - PitLaneRoute.WallEnd) : 0f;
            return Mathf.Min(65f, Mathf.Sqrt(laneSpeed * laneSpeed + 2f * TrackAcceleration * beyond));
        }

        float Travel(float dt) => _speed * dt / Mathf.Sqrt(1f + _slope * _slope);

        void PlaceOnLane()
        {
            var position = boxPosition + _boxForward * _distance;
            Vector3 facing = _boxForward;
            if (_road)
            {
                float distance = Mathf.Abs(_distance);
                position.z = PitLaneRoute.Center(distance, boxPosition.z, out _slope);
                position.y = Mathf.SmoothStep(boxPosition.y, -0.01f, (distance - PitLaneRoute.WallEnd) / PitLaneRoute.Blend);
                facing += Vector3.forward * (_slope * Mathf.Sign(_distance));
            }
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing, Vector3.up));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;

            switch (Phase)
            {
                case CarPhase.Arriving:
                {
                    float remaining = -_distance;
                    float target = remaining < brakeDistance ? Mathf.Lerp(0.6f, laneSpeed, Mathf.Sqrt(remaining / brakeDistance)) : SpeedLimit(remaining);
                    _speed = Mathf.MoveTowards(_speed, target, (_speed > laneSpeed ? TrackAcceleration : 14f) * dt);
                    _distance = Mathf.Min(0, _distance + Travel(dt));
                    if (_distance >= -0.002f)
                    {
                        _distance = 0; _speed = 0;
                        Phase = CarPhase.Stopped;
                        _frontVel -= 0.25f; _rearVel += 0.1f;      // nose dives a little when it stops
                        Stopped?.Invoke(this);
                    }
                    break;
                }
                case CarPhase.Stopped:
                {
                    if (Plan != null) Serviced = !Plan.NeedsInspection && Plan.Completed(this) == Plan.Jobs;
                    else if (WingStop) Serviced = FrontWing && FrontWing.Ready;
                    else if (_front > 0.045f || _rear > 0.045f) Serviced = true;
                    ExitJack = null;
                    ExitReason = ServiceBlocker();
                    bool ready = Serviced && ExitReason == null;
                    if (ready) ExitReason = PathBlocker();
                    ExitBlocked = ready && ExitReason != null;
                    if (ready && !ExitBlocked)
                    {
                        _wait += dt;
                        if (_wait > 0.35f) { Phase = CarPhase.Leaving; _wait = 0; Released?.Invoke(this); }
                    }
                    else
                    {
                        _wait = 0;
                        _hornCooldown -= dt;
                        if (ExitBlocked && _hornCooldown <= 0) { Sfx.Play(SfxId.Horn, transform.position, 0.9f); _hornCooldown = 2.2f; }
                    }
                    break;
                }
                case CarPhase.Leaving:
                {
                    float target = SpeedLimit(_distance);
                    float acceleration = target > laneSpeed ? TrackAcceleration : _speed < 6 ? 9f : 6f;
                    _speed = Mathf.MoveTowards(_speed, target, acceleration * dt);
                    _distance += Travel(dt);
                    if (_distance > ExitEnd) { Phase = CarPhase.Away; Gone?.Invoke(this); }
                    break;
                }
                case CarPhase.Away:
                    // The result is final once merged. Continue out of view
                    // instead of leaving a parked car on the racing surface.
                    if (_road && _distance > 0f && _distance < 500f)
                    {
                        _speed = SpeedLimit(_distance);
                        _distance += Travel(dt);
                        PlaceOnLane();
                    }
                    else _speed = 0f;
                    break;
            }
            if (Phase != CarPhase.Away) PlaceOnLane();

            // axle heights from jacks, spring smoothed (overshoot = suspension settle)
            SettleAxle(frontPoint, ref _front, ref _frontVel, ref _frontRaised, dt);
            SettleAxle(rearPoint, ref _rear, ref _rearVel, ref _rearRaised, dt);
            ApplyChassis();

            // wheels spin with distance travelled
            _wheelSpin += _speed * dt / wheelRadius * Mathf.Rad2Deg;
            foreach (var h in hubs)
                if (h && h.Tire && h.Tire.State == TireState.Mounted && Phase != CarPhase.Stopped)
                    h.Tire.transform.localRotation = Quaternion.AngleAxis(_wheelSpin * (Vector3.Dot(h.transform.right, chassis.right) > 0 ? 1f : -1f), Vector3.right);

            if (_engine)
            {
                float rev = Phase == CarPhase.Away ? 0 : 0.35f + Mathf.Min(1.35f, _speed / laneSpeed) * 0.65f;
                _engine.volume = Mathf.Lerp(_engine.volume, Phase == CarPhase.Away ? 0f : 0.55f, dt * 3f);
                _engine.pitch = Mathf.Lerp(_engine.pitch, 0.7f + rev * 1.1f, dt * 4f);
            }
        }

        float TargetLift(JackPoint p)
        {
            if (p == null || p.Docked == null) return 0f;
            return Mathf.Max(0f, p.Docked.SaddleTopHeight - p.contactHeight);
        }

        void SettleAxle(JackPoint point, ref float height, ref float speed, ref bool raised, float dt)
        {
            float target = TargetLift(point);
            if (target > .012f) raised = true;
            // Follow the saddle firmly under load, then let the suspension compress
            // once as the wheels touch. No landing sound on approach or reset.
            int steps = Mathf.CeilToInt(dt / .006f);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                bool supported = target > .001f;
                float frequency = supported ? 24f : 21f;
                float damping = supported ? .87f : .49f;
                speed += ((target - height) * frequency * frequency - 2f * damping * frequency * speed) * h;
                height = Mathf.Max(-.014f, height + speed * h);
                if (!raised || supported || height > .001f) continue;
                raised = false;
                speed = -Mathf.Clamp(.2f - speed * .65f, .22f, .43f);
                Sfx.Play(SfxId.RubberThud, point.transform.position, .44f, .82f);
            }
        }

        void ApplyChassis()
        {
            float zF = frontPoint ? frontPoint.transform.localPosition.z : frontAxleZ;
            float zR = rearPoint ? rearPoint.transform.localPosition.z : rearAxleZ;
            float span = Mathf.Max(0.5f, zF - zR);
            float pitch = Mathf.Atan2(_front - _rear, span) * Mathf.Rad2Deg;
            float y0 = _rear + (_front - _rear) * (0 - zR) / span;
            chassis.localPosition = new Vector3(0, y0, 0);
            chassis.localRotation = Quaternion.Euler(-pitch, 0, 0);
        }

        string PathBlocker()
        {
            // Include the whole rear lifting area and the first few metres of the exit.
            Vector3 center = transform.position + _boxForward * 3.05f + Vector3.up * 0.65f;
            Vector3 half = new Vector3(1.05f, 0.65f, 5.45f);
            var rotation = Quaternion.LookRotation(_boxForward);
            int n = Physics.OverlapBoxNonAlloc(center, half, _overlap, rotation, ~0, QueryTriggerInteraction.Ignore);
            // A saturated non-alloc query can omit the very object blocking the exit.
            var hits = n < _overlap.Length ? _overlap : Physics.OverlapBox(center, half, rotation, ~0, QueryTriggerInteraction.Ignore);
            string reason = null;
            for (int i = 0; i < (hits == _overlap ? n : hits.Length); i++)
            {
                var c = hits[i];
                if (c.transform.IsChildOf(transform)) continue;
                // The player hauling a jack out also stands in the path. Name the
                // jack in that case, whichever collider the query returns first.
                var jack = c.GetComponentInParent<FloorJack>();
                if (jack) { if (!ExitJack || jack.IsGrabbed) ExitJack = jack; }
                else reason ??= Obstacle(c);
            }
            return ExitJack ? "YOLDA KRİKO VAR" : reason;
        }

        static string Obstacle(Collider c)
        {
            if (c.GetComponentInParent<PlayerMotor>()) return "YOLDAN ÇEKİL";
            var t = c.GetComponentInParent<Tire>();
            if (t && t.State == TireState.Free) return "YOLDA LASTİK VAR";
            if (c.GetComponentInParent<WheelGun>()) return "YOLDA TABANCA VAR";
            if (c.GetComponentInParent<FuelCan>()) return "YOLDA YAKIT BİDONU VAR";
            if (c.GetComponentInParent<PitWing>()) return "YOLDA KANAT VAR";
            return null;
        }
    }
}
