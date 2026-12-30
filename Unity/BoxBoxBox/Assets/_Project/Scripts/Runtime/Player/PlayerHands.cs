using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// What the player is holding and what the crosshair points at.
    /// Routes E / LMB / Q / RMB to the right object and publishes the
    /// context prompts for the HUD.
    /// </summary>
    [DefaultExecutionOrder(150)]   // after the camera has moved, before FPSHands (200)
    public sealed class PlayerHands : MonoBehaviour
    {
        public PlayerMotor motor;
        public PlayerCamera cam;
        public TireStack stack;
        public Transform gunHold;            // child of camera
        public float reach = 2.2f;
        public float catchReach = 4.5f;

        [Header("Throw")]
        public float minThrowSpeed = 5.5f;
        public float maxThrowSpeed = 13.5f;
        public float chargeTime = 0.75f;

        public PlayerCamera Cam => cam;
        public HoldMode Mode => HeldPressure ? HoldMode.Pressure : HeldFuel ? HoldMode.Fuel : HeldWing ? HoldMode.Wing : GrabbedJack ? HoldMode.Jack : Gun ? HoldMode.Gun : stack.Count > 0 ? HoldMode.Tires : HoldMode.Empty;
        public bool HandsFree => Mode == HoldMode.Empty;
        internal bool CanCatchGun => HandsFree && !_contact.Busy && !Placement && !motor.Fallen;
        public bool HoldsGun => Gun != null;
        public int TireCount => stack.Count;
        public bool CanTakeTire => !HeldPressure && !HeldFuel && !HeldWing && !GrabbedJack && !Gun && stack.Count < TireStack.MaxTires;
        public WheelGun Gun { get; private set; }
        public PressureTool HeldPressure { get; private set; }
        public FuelCan HeldFuel { get; private set; }
        public PitWing HeldWing { get; private set; }
        public FloorJack GrabbedJack { get; private set; }

        public IInteractable Target { get; private set; }
        // Only an opted-in remote mechanic has this guard. Resolve against
        // the same target and prompts as the normal E action, after aiming.
        internal System.Func<bool> CheckRemoteAction;
        internal Component ActionItem => _primary switch
        {
            PrimaryAction.SnapJack or PrimaryAction.ReleaseJack => GrabbedJack,
            PrimaryAction.DropGun => Gun,
            PrimaryAction.DropFuel => HeldFuel,
            PrimaryAction.ReturnPressure => HeldPressure,
            PrimaryAction.Target when Target is WingSocket socket => socket.Wing ? socket.Wing : HeldWing,
            PrimaryAction.Target when Target is WheelHub hub => hub.Tire ? hub.Tire : stack.Top,
            PrimaryAction.Target when Target is RackSlot rack => rack.Tire ? rack.Tire : stack.Top,
            PrimaryAction.Target => Target as Component,
            _ => null
        };
        public WheelHub GunTarget { get; private set; }
        string _gunHint;
        PlacementWarning _placementWarning;
        internal string PlacementMessage { get; private set; }
        void Warn(string message) => _placementWarning.Show(message, Time.unscaledTime, ReachTime);
        public Prompt PrimaryPrompt { get; private set; }
        public Prompt UsePrompt { get; private set; }
        public Prompt ExtraPrompt { get; private set; }
        /// <summary>The one action that matters now (shown big next to the crosshair).</summary>
        public Prompt MainPrompt { get; private set; }
        /// <summary>Secondary controls (drop, throw, release...) shown small at the bottom.</summary>
        public readonly Prompt[] Hints = new Prompt[3];
        public int HintCount { get; private set; }
        /// <summary>The hub the gun is working on right now (locked while LMB is held).</summary>
        public WheelHub GunJob => _gunJob;
        public bool GunEngaged => Gun && Gun.Working;
        public float ThrowCharge { get; private set; }
        public bool Charging { get; private set; }

        /// <summary>Recent reach (pickup / place) for the hands animation.</summary>
        public Vector3 ReachPoint { get; private set; }
        public float ReachTime { get; private set; } = -9f;

        // Gameplay ownership transfers immediately. Keep the visual grips on the
        // moving part until its actual seat frame, even with a tire left in the stack.
        internal Component Placement { get; private set; }
        PlacementContact _contact;
        internal HoldMode VisibleMode => _contact.Visible(Mode);
        bool _throwCancelled, _useBlocked;

        void BeginPickup(Vector3 point, bool dip = true)
        {
            Placement = null;
            _contact=default;
            _lastFound = null;
            _useBlocked = motor.Controls && motor.Controls.UseHeld;
            ReachPoint = point;
            ReachTime = Time.time;
            if (dip) cam.DipForPickup(point);
        }

        void FollowPlacement(Component part)
        {
            Placement = part;
            _contact.Begin(part switch
            {
                PitWing => HoldMode.Wing,
                FuelCan => HoldMode.Fuel,
                Tire => HoldMode.Tires,
                _ => HoldMode.Empty
            });
            ReachPoint = part.transform.position;
            ReachTime = Time.time;
        }

        void TrackPlacement()
        {
            if (!Placement)
            {
                _contact=default;
                return;
            }
            bool moving = Placement switch
            {
                PitWing wing => wing.Moving,
                FuelCan can => can.Lowering,
                Tire tire when tire.MountedOn => tire.MountedOn.Fitting,
                Tire tire when tire.Rack => tire.transform.localPosition != Vector3.zero,
                _ => false
            };
            bool reclaimed = Placement switch
            {
                PitWing wing => wing.BeingLifted,
                FuelCan can => can.transform.parent != null,
                Tire tire => tire.State==TireState.Carried || tire.State==TireState.OnHelmet,
                _ => false
            };
            if (!_contact.Sample(moving,reclaimed))
            {
                Placement = null;
                return;
            }
            ReachPoint = Placement.transform.position;
            ReachTime = Time.time;
        }

        /// <summary>Where the hands want the jack handle to be.</summary>
        public Vector3 JackAnchor => transform.position + transform.forward * 0.5f + Vector3.up * 0.98f;

        public event System.Action<Tire> TireTaken;

        Highlight _lit;
        readonly Collider[] _catchHits = new Collider[32];
        Transform _camT;
        Vector2 _wingSway;
        bool _dropWing;

        void Awake() { _camT = cam.cam.transform; }

        void Update()
        {
            var input = motor.Controls;
            if (input == null || Time.timeScale == 0f) return;
            float dt = Time.deltaTime;

            // A button held through a pickup or a cancelled throw must be released
            // before it can operate the new tool.
            if (!input.UseHeld) _useBlocked = false;
            if (input.ThrowHeld && !CanThrow) _throwCancelled = true;
            bool winding = Charging || (input.ThrowHeld && !_throwCancelled);
            if (winding && input.UseHeld) _useBlocked = true;
            bool use = input.UseHeld && !_useBlocked;
            if (HeldFuel) HeldFuel.Tick(_camT, use, dt);
            if (HeldPressure) HeldPressure.Tick(use && !input.InteractDown, dt);
            FindTarget();
            BuildPrompts();

            // Resolve the E action against the original load. A simultaneous
            // click may drop a tire when E is disabled, but never do both.
            bool interacting = input.InteractDown && !winding && _primary != PrimaryAction.None;
            if (interacting && (CheckRemoteAction==null || CheckRemoteAction()))
            {
                switch (_primary)
                {
                    case PrimaryAction.SnapJack: GrabbedJack.Snap(); break;
                    case PrimaryAction.ReleaseJack: ReleaseJack(); break;
                    case PrimaryAction.ReturnPressure: ReturnPressure(); break;
                    case PrimaryAction.DropGun: DropGun(); break;
                    case PrimaryAction.DropFuel: DropFuel(); break;
                    case PrimaryAction.Target: Target.Interact(this); break;
                }
            }

            // ---------------- LMB
            if (GrabbedJack)
            {
                GrabbedJack.TickUse(input.UseDown && !interacting, use && !_useBlocked, input.UseUp, dt);
            }
            else if (Gun)
            {
                UseGun(use && !interacting, dt);
            }
            else if (HeldWing)
            {
                // Keep an intentional click during pickup, never the one used to grab it.
                _dropWing |= input.UseDown && !interacting;
                if (_dropWing && !HeldWing.Moving)
                {
                    _dropWing = false;
                    if (HeldWing.TryDrop(transform)) ReleaseWing();
                    else Warn("KANAT İÇİN YER AÇ");
                }
            }
            else if (stack.Count > 0 && !_contact.Busy && input.UseDown && !winding && !interacting)
            {
                DropTopTire();
            }

            // A press begun while pouring or carrying a stack cannot arm a
            // throw as the nozzle detaches or a second tire leaves the hands.
            bool canThrow = CanThrow;
            bool blockedPress = input.ThrowHeld && !canThrow;
            if (blockedPress || (input.CancelDown && (Charging || input.ThrowHeld)))
            {
                _throwCancelled = true;
                Charging = false;
                ThrowCharge = 0f;
            }
            if (canThrow && !_throwCancelled && input.ThrowHeld)
            {
                if (!Charging) { Charging = true; ThrowCharge = 0; }
                ThrowCharge = Mathf.Min(1f, ThrowCharge + dt / chargeTime);
            }
            else if (canThrow && !_throwCancelled && Charging && input.ThrowUp)
            {
                Throw();
            }
            else if (!canThrow || !input.ThrowHeld) { Charging = false; ThrowCharge = Mathf.MoveTowards(ThrowCharge, 0, dt * 6f); }
            if (!input.ThrowHeld) _throwCancelled = false;
            stack.ThrowPull = stack.Count != 1 ? 0f :
                Charging ? ThrowCharge : Mathf.MoveTowards(stack.ThrowPull, 0, dt * 6f);
            cam.FovOffset = Charging ? -3f * ThrowCharge : 0f;

            // Release, loss of aim, dropping the gun and completion all use the same return.
            if (!Gun) _gunJob = null;
            _gunEngage = Mathf.MoveTowards(_gunEngage, _gunJob ? 1f : 0f, dt / (_gunJob ? 0.36f : 0.40f));
            motor.GunCrouch = Mathf.SmoothStep(0f, 1f, _gunEngage);
            if (_gunJob)
            {
                Vector3 outwards = -_gunJob.transform.right;
                cam.GunFocus = _gunJob.NutPosition;
                motor.GunEye = cam.GunFocus + outwards * 0.69f + Vector3.up * 0.51f + Vector3.Cross(Vector3.up, outwards) * 0.12f;
            }
            var car = FindCar();
            // Decay each shared hub only once, even with a guest.
            var session = PitStopSession.I;
            if (car && (!session || session.hands == this))
            {
                var guest = session ? session.Guest : null;
                foreach (var h in car.hubs)
                    if (h && !(GunEngaged && h == _gunJob) && !(guest && guest.GunEngaged && h == guest.GunJob))
                        h.DecayNut(dt);
            }

            // ---------------- load affects movement
            float mul = stack.SpeedMultiplier;
            if (GrabbedJack) mul *= GrabbedJack.Locked ? 0.6f : 0.82f;
            if (Gun) mul *= 0.95f;
            if (HeldWing)
            {
                var teammate = GetComponent<Teammate>();
                mul *= teammate && teammate.Assistant ? 1.12f : .95f;
            }
            if (HeldFuel) mul *= .91f;
            motor.SpeedMultiplier = mul;
            motor.AllowJump = !GrabbedJack && _gunEngage <= 0f;
            cam.LookScale = GrabbedJack && !GrabbedJack.Locked ? 0.8f : stack.Count >= 2 ? 0.85f : 1f;
            // Docked: stay near the lifting point. Steering: stay at the handle,
            // so a blocked jack never lets the player walk off or climb onto it.
            var j = GrabbedJack;
            bool steering = j && !j.DockedAt;
            motor.TetherCenter = !j ? null : steering ? j.GripPoint : j.TetherPoint;
            motor.TetherRadius = steering ? j.holdDistance + j.gripSlack : 0.85f;
            motor.TetherMin = steering ? j.minHoldDistance : 0f;
            // The handle side (+Z) faces the player: stay on that side.
            Vector3 side = steering ? j.transform.forward : Vector3.zero; side.y = 0;
            motor.TetherSide = side.normalized;

            // Publish the resulting state this frame, including cancelled throws and
            // completed jobs. Never retain the old pickup through a change of hands.
            if (interacting || input.UseDown || input.ThrowUp)
            {
                _lastFound = null;
                FindTarget();
            }
            BuildPrompts();
            PlacementMessage = _placementWarning.Read(Time.unscaledTime, ReachTime,
                GunJob || Charging || (HeldFuel && HeldFuel.Connected) || (HeldPressure && HeldPressure.Spraying));
        }

        // ------------------------------------------------------------ targeting
        void FindTarget()
        {
            _gunHint = null;
            if (_contact.Busy)
            {
                // Don't replace the in-flight grip with a second E action.
                if (_lit) _lit.Set(false);
                _lit=null;
                _lastFound=Target=null;
                GunTarget=null;
                return;
            }
            IInteractable found = null;
            Vector3 origin = _camT.position, dir = _camT.forward;

            // airborne tires get a generous cone so catching feels fair
            if (CanTakeTire)
            {
                // Unlike a sweep this also finds a returning wheel already near the eye.
                int n = Physics.OverlapCapsuleNonAlloc(origin, origin + dir * catchReach, .54f,
                    _catchHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float best = catchReach * catchReach;
                for (int i = 0; i < n; i++)
                {
                    var t = _catchHits[i].GetComponentInParent<Tire>();
                    if (!t || !t.IsAirborne) continue;
                    var offset = t.transform.position - origin;
                    if (offset.sqrMagnitude > best || Vector3.Dot(dir, offset) < 0f) continue;
                    if (Physics.Linecast(origin, t.transform.position, out var obstruction, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) && obstruction.rigidbody != t.body) continue;
                    best = offset.sqrMagnitude;
                    found = t;
                }
            }

            // Existing tire priority first. Only the two registered tools
            // can be offered, independently of collider order in a busy bay.
            var game=PitStopSession.I;
            if(found==null && game && game.Guest && CanCatchGun)
            {
                float best=float.PositiveInfinity;
                if(game.gun && game.gun.CatchTarget(this,out best)) found=game.gun;
                if(game.Air.Shared && game.Air.Spare.CatchTarget(this,out float other) && (found==null || other<best))
                    found=game.Air.Spare;
            }
            if (found == null && Physics.SphereCast(origin, 0.04f, dir, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                found = hit.collider.GetComponentInParent<IInteractable>();
                if(found is WheelGun { Flying:true }) found=null; // no fallback through the short pickup ray
            }

            if (HandsFree && !(found is Tire airborne && airborne.IsAirborne))
            {
                var partner = Teammate.Aim(this,origin,dir,reach);
                if (partner)
                {
                    var action=partner.ActionFor(this);
                    if(action!=MechanicAction.None && !(action==MechanicAction.Push && found is WheelGun { Flying:true }))
                        found=partner;
                }
            }

            // Keep still targets briefly through camera bob. A flying wheel or
            // teammate needs a fresh visibility check, even during that grace.
            if (found != null) { _lastFound = found; _lastFoundTime = Time.time; }
            else if (_lastFound is Component lc && lc && _lastFound is not Teammate && _lastFound is not WheelGun &&
                     _lastFound is not Tire { IsAirborne: true } && Time.time - _lastFoundTime < 0.18f
                     && Vector3.Angle(dir, lc.transform.position - origin) < 14f && Vector3.Distance(origin, lc.transform.position) < reach + 0.6f)
                found = _lastFound;

            if (found is Tire flying && (flying.JustThrown || flying.State == TireState.OnHelmet)) found = null;

            // Acquire from the outside face only. Once seated the camera itself
            // is looking at the nut, so lock validation uses the player's body.
            GunTarget = null;
            if (Gun && FindCar() && _car.Phase == CarPhase.Stopped)
            {
                if (_gunJob)
                {
                    if (InGunRange(_gunJob, true, out _) && Mathf.Abs(cam.Pitch - _gunStartPitch) < 28f)
                        GunTarget = _gunJob;
                }
                else if (_gunEngage <= 0f)
                {
                    float best = 0.43f;
                    var aimed = found is Tire tire ? tire.MountedOn : found as WheelHub;
                    foreach (var h in _car.hubs)
                    {
                        if (!h) continue;
                        if (!InGunRange(h, false, out string hint))
                        {
                            if (aimed == h) _gunHint = hint;
                            continue;
                        }
                        Vector3 to = h.NutPosition - origin;
                        float along = Vector3.Dot(to, dir);
                        float off = (to - dir * along).magnitude;
                        if (along > 0f && off < best) { best = off; GunTarget = h; }
                    }
                }
            }

            if (HeldPressure || Gun || HeldFuel || GrabbedJack || (HeldWing && found is not WingSocket && found is not GarageStation)) found = null;
            if (found is WingSocket && !HandsFree && !HeldWing) found = null;
            // Nor may a stray E take off the wing that was just fitted.
            if (found is WingSocket && !HeldWing && FindCar() && _car.WorkDone) found = null;
            // A secured wheel needs nothing during the wing stop or once the car
            // is ready to leave, so it gets neither an outline nor a hint.
            var wheel = found as WheelHub;
            if (!wheel && found is Tire mounted) wheel = mounted.MountedOn;
            if (wheel && wheel.NutTight && wheel.car &&
                (!wheel.car.NeedsWheel(wheel) || wheel.car.WingStop || wheel.car.WorkDone || wheel.car.Phase != CarPhase.Stopped)) found = null;
            if (found != Target)
            {
                if (_lit) _lit.Set(false);
                Target = found;
                _lit = null;
            }
            var hl = Gun ? GunTarget?.Highlight : Target?.Highlight;
            if (hl != _lit)
            {
                if (_lit) _lit.Set(false);
                _lit = hl;
            }
            if (_lit) _lit.Set(true);
        }

        bool InGunRange(WheelHub h, bool locked, out string hint)
        {
            hint = null;
            if (h.GunAction == 0 || !motor.Grounded) return false;
            Vector3 toPlayer = transform.position - h.NutPosition;
            if (Mathf.Abs(toPlayer.y) > 0.75f) return false;
            toPlayer.y = 0;
            float range = toPlayer.magnitude;
            Vector3 outward = -h.transform.right;
            Vector3 radial = range > 0f ? toPlayer / range : Vector3.zero;
            hint = PitServiceRules.GunPosition(range, Vector3.Dot(radial, outward),
                Vector3.Dot(transform.forward, -outward), Vector3.Dot(transform.forward, -radial), locked);
            if (hint != null) return false;
            if (Physics.Linecast(_camT.position, h.NutPosition, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(h.transform)) return false;
            return true;
        }

        IInteractable _lastFound; float _lastFoundTime;

        PitCar _car;
        PitCar FindCar() { if (_car == null) _car = FindAnyObjectByType<PitCar>(); return _car; }

        enum PrimaryAction { None, Target, DropGun, DropFuel, SnapJack, ReleaseJack, ReturnPressure }
        PrimaryAction _primary;

        bool CanThrow => Mode switch
        {
            HoldMode.Tires => PitServiceRules.CanThrowWheel(stack.Count, Placement),
            HoldMode.Gun => !_gunJob && _gunEngage <= 0f,
            HoldMode.Fuel => HeldFuel.CanThrow,
            _ => false
        };

        void BuildPrompts()
        {
            if (_contact.Busy)
            {
                _primary=PrimaryAction.None;
                PrimaryPrompt=MainPrompt=UsePrompt=ExtraPrompt=Prompt.None;
                HintCount=0;
                return;
            }
            PrimaryPrompt = Target != null ? Target.GetInteractPrompt(this) : Prompt.None;
            // The hands are still seating a part: no refusals about something else.
            if (Placement && !PrimaryPrompt.enabled) PrimaryPrompt = Prompt.None;
            _primary = PrimaryPrompt.IsValid && PrimaryPrompt.enabled ? PrimaryAction.Target : PrimaryAction.None;
            UsePrompt = Prompt.None;
            ExtraPrompt = CanThrow && !_throwCancelled ? new Prompt("Q", "BASILI TUT · FIRLAT") : Prompt.None;
            HintCount = 0;
            if (Charging)
            {
                _primary = PrimaryAction.None;
                PrimaryPrompt = Prompt.None;
                MainPrompt = new Prompt("Q", "TUŞU BIRAK · FIRLAT");
                ExtraPrompt = new Prompt("SAĞ TIK", "İPTAL");
                AddHint(ExtraPrompt);
                return;
            }
            switch (Mode)
            {
                case HoldMode.Jack:
                    bool snap = GrabbedJack.SnapTarget;
                    PrimaryPrompt = new Prompt("E", snap ? "KRİKOYU HİZALA" : "KRİKOYU BIRAK");
                    _primary = snap ? PrimaryAction.SnapJack : PrimaryAction.ReleaseJack;
                    UsePrompt = GrabbedJack.UsePrompt;
                    break;
                case HoldMode.Gun:
                    if (PitStopSession.I && PitStopSession.I.Air.Tripped)
                        UsePrompt = new Prompt("SOL TIK","KOMPRESÖR KAPALI",false);
                    else if (GunTarget && GunTarget.GunAction != 0 && !Gun.Overheated)
                        UsePrompt = _gunLatched || _useBlocked ? new Prompt("SOL TIK", "BIRAK, TEKRAR BAS", false)
                                                : new Prompt("SOL TIK", GunTarget.GunAction < 0 ? "SÖK" : "SIK");
                    else if (!GunTarget && !Gun.Overheated && _gunHint != null)
                        UsePrompt = new Prompt("SOL TIK", _gunHint, false);
                    PrimaryPrompt = new Prompt("E", "TABANCAYI BIRAK");
                    _primary = PrimaryAction.DropGun;
                    break;
                case HoldMode.Pressure:
                    PrimaryPrompt = new Prompt("E", "TEZGÂHA KOY");
                    _primary = PrimaryAction.ReturnPressure;
                    UsePrompt = HeldPressure.UsePrompt;
                    break;
                case HoldMode.Fuel:
                    if (!HeldFuel.Connected)
                    {
                        PrimaryPrompt = new Prompt("E", "BİDONU BIRAK");
                        _primary = PrimaryAction.DropFuel;
                    }
                    if (HeldFuel.OnTarget && !HeldFuel.Full)
                        UsePrompt = new Prompt("SOL TIK", HeldFuel.Filling ? "DOLDURULUYOR" : "BASILI TUT · YAKIT DOLDUR");
                    break;
                case HoldMode.Wing:
                    UsePrompt = new Prompt("SOL TIK", "KANADI BIRAK");
                    break;
                case HoldMode.Tires:
                    UsePrompt = new Prompt("SOL TIK", "BIRAK");
                    break;
            }

            // ---- one main action, the rest as small hints
            switch (Mode)
            {
                case HoldMode.Jack when _primary == PrimaryAction.SnapJack:
                    MainPrompt = PrimaryPrompt;
                    break;
                case HoldMode.Pressure:
                case HoldMode.Jack:
                    MainPrompt = UsePrompt;
                    AddHint(PrimaryPrompt);
                    break;
                case HoldMode.Gun:
                case HoldMode.Fuel:
                    MainPrompt = UsePrompt;
                    AddHint(PrimaryPrompt);
                    AddHint(ExtraPrompt);
                    break;
                case HoldMode.Wing:
                case HoldMode.Tires:
                    MainPrompt = _primary == PrimaryAction.Target ? PrimaryPrompt : (PrimaryPrompt.IsValid ? PrimaryPrompt : Prompt.None);
                    AddHint(UsePrompt);
                    AddHint(ExtraPrompt);
                    break;
                default:
                    MainPrompt = PrimaryPrompt;
                    break;
            }
        }

        void AddHint(Prompt p) { if (p.IsValid && HintCount < Hints.Length) Hints[HintCount++] = p; }

        // ------------------------------------------------------------ fuel
        internal void TakePressure(PressureTool tool)
        {
            HeldPressure = tool;
            BeginPickup(tool.transform.position);
            tool.PickUp(this);
        }

        void ReturnPressure()
        {
            if (!HeldPressure) return;
            HeldPressure.ReturnToStand();
            HeldPressure = null;
        }

        internal void TakeFuel(FuelCan can)
        {
            HeldFuel = can;
            BeginPickup(can.transform.position);
            can.PickUp(_camT);
        }

        void DropFuel()
        {
            if (!HeldFuel.TryDrop(transform))
            {
                Warn("BİDON İÇİN YER AÇ");
                return;
            }
            FollowPlacement(HeldFuel);
            HeldFuel = null;
        }

        // ------------------------------------------------------------ wings

        internal void TakeWing(PitWing part)
        {
            _dropWing = false;
            _wingSway = Vector2.zero;
            HeldWing = part;
            BeginPickup(part.transform.position);
            part.Carry(_camT);
            Sfx.Play(SfxId.WingRelease, ReachPoint, .39f, part.End == Axle.Front ? 1.04f : .93f);
        }

        internal void RetireDamagedWing()
        {
            if (HeldWing && HeldWing.Damaged)
            {
                HeldWing=null;
                _dropWing=false;
                ReachTime=-9f;
            }
            if (Placement is PitWing part && part.Damaged)
            {
                Placement=null;
                _contact=default;
            }
        }

        internal PitWing ReleaseWing()
        {
            var part = HeldWing;
            HeldWing = null;
            _dropWing = false;
            FollowPlacement(part);
            return part;
        }

        // ------------------------------------------------------------ tires
        public void TakeTire(Tire t, bool caught, bool pullFromCar = false)
        {
            if (!CanTakeTire || t.State == TireState.Carried || t.State == TireState.OnHelmet) return;
            Vector3 v = t.body && !t.body.isKinematic ? t.body.linearVelocity : Vector3.zero;
            BeginPickup(t.transform.position, !caught);
            stack.Add(t, caught ? v : Vector3.zero, pullFromCar);
            if (caught)
            {
                Sfx.Play(SfxId.RubberThud, t.transform.position, 0.9f, 0.9f);
                cam.AddKick(new Vector3(Mathf.Clamp(v.magnitude * 0.45f, 1f, 5f), 0, Random.Range(-1.5f, 1.5f)));
                cam.AddTrauma(Mathf.Clamp01(v.magnitude * 0.03f));
            }
            else if (!pullFromCar) Sfx.Play(SfxId.RubberBounce, t.transform.position, 0.5f, 0.85f);
            TireTaken?.Invoke(t);
        }

        /// <summary>Removes the top tire for mounting / racking (caller re-parents it).</summary>
        public Tire TakeTopTireForPlacement()
        {
            var t = stack.RemoveTop();
            if (t) FollowPlacement(t);
            return t;
        }

        void DropTopTire()
        {
            if (!stack.Top.TryPrepareRelease(transform, false))
            {
                Warn("LASTİK İÇİN YER AÇ");
                return;
            }
            int i = stack.Count - 1;
            Vector3 v = stack.VelocityOf(i);
            var t = stack.RemoveTop();
            if (!t) return;
            ReachPoint = t.transform.position; ReachTime = Time.time;
            t.SetFree(motor.Velocity * 0.9f + v * 0.5f + transform.forward * 1.1f + Vector3.down * 0.3f,
                      transform.right * Random.Range(-2f, 2f));
            Sfx.Play(SfxId.Whoosh, t.transform.position, 0.25f, 1.3f);
        }

        void Throw()
        {
            Charging = false;
            float speed = Mathf.Lerp(minThrowSpeed, maxThrowSpeed, ThrowCharge * ThrowCharge);
            Vector3 dir = (_camT.forward + Vector3.up * 0.12f).normalized;
            if ((stack.Count == 1 && !stack.Top.TryPrepareRelease(transform, true)) ||
                (Gun && !Gun.TryPrepareThrow(transform)) ||
                (HeldFuel && !HeldFuel.TryThrow(transform, motor.Velocity + dir * speed * .8f)))
            {
                ThrowCharge = 0f;
                Warn("FIRLATMAK İÇİN YER AÇ");
                return;
            }
            ReachPoint = _camT.position + _camT.forward * 1.25f; ReachTime = Time.time;
            if (stack.Count == 1)
            {
                var t = stack.RemoveTop();
                // thrown flat like a frisbee-wheel: spin around its axle for a stable flight
                Vector3 axle = t.transform.right;
                t.SetFree(motor.Velocity + dir * speed, axle * Random.Range(-6f, 6f) + _camT.up * 4f,
                          thrown: true, thrower: GetComponent<CharacterController>());
                Sfx.Play(SfxId.Whoosh, t.transform.position, 0.6f, 0.9f);
                cam.AddKick(new Vector3(2.5f, 0, 0));
            }
            else if (Gun)
            {
                var g = Gun; Gun = null;
                g.SetFree(motor.Velocity + dir * speed * 0.8f, Random.insideUnitSphere * 8f,this);
                Sfx.Play(SfxId.Whoosh, g.transform.position, 0.5f, 1.2f);
            }
            else if (HeldFuel)
            {
                Sfx.Play(SfxId.Whoosh, HeldFuel.transform.position, .5f, 1f);
                HeldFuel = null;
                cam.AddKick(new Vector3(1.6f, 0f, 0f));
            }
            ThrowCharge = 0;
        }

        // ------------------------------------------------------------ gun
        public void TakeGun(WheelGun g)
        {
            if (!g || !g.TryHold(this)) return;
            Gun = g;
            BeginPickup(g.transform.position,!g.JustCaught);
            if(g.JustCaught) PitStopSession.I.Feedback("TABANCA YAKALANDI");
            _gunFromPos = gunHold.InverseTransformPoint(g.transform.position);
            _gunFromRot = Quaternion.Inverse(gunHold.rotation) * g.transform.rotation;
            _gunPickT = 0f; _gunLatched = motor.Controls && motor.Controls.UseHeld; _gunJob = null;
            _gunPos = CarryPos(); _gunRot = CarryRot();
            Sfx.Play(SfxId.MetalClank, g.transform.position, 0.35f, 1.5f);
        }

        void UseGun(bool held, float dt)
        {
            var session = PitStopSession.I;
            var air = session ? session.Air : null;
            var partner = session && air.Shared ? (session.hands == this ? session.Guest : session.hands) : null;
            bool blocked = air?.Tripped == true || (partner && GunTarget && partner.GunJob == GunTarget);
            if (!held) _gunLatched = false;
            else if (blocked || Gun.Overheated || (!motor.Controls.UseDown && !_gunJob)) _gunLatched = true;
            if (held && !_gunLatched && !_gunJob && GunTarget && _gunEngage <= 0f && !Charging)
            {
                _gunJob = GunTarget;
                _gunJobDir = _gunJob.GunAction;
                _gunStartPitch = cam.Pitch;
                Gun.Direction = _gunJobDir;
            }
            if (_gunJob && (blocked || Gun.Overheated || !held || GunTarget != _gunJob || _gunJob.GunAction != _gunJobDir))
            {
                _gunJob = null;
                _gunLatched = held;
            }

            // Check the actual socket left by LateUpdate. No torque, sparks or motor
            // noise while approaching, retracting or aiming into empty space.
            bool seated = _gunJob && _gunEngage >= 1f && _gunPickT >= 1f && Gun.socketTip
                && Vector3.Distance(Gun.socketTip.position, _gunJob.NutPosition) < 0.022f;
            Gun.Running = Gun.Working = seated;
            bool completed = seated && _gunJob.WorkNut(dt * (air?.Torque ?? 1f));
            Gun.Progress = seated ? _gunJob.NutProgress : 0f;
            if (!completed) return;
            Gun.Recoil(_gunJobDir);
            Gun.Running = Gun.Working = false;
            Gun.Progress = 0f;
            _gunLatched = true;
            _gunJob = null;
            GunTarget = null;
        }

        // ------------------------------------------------------------ gun pose
        [Header("Gun carry (camera space)")]
        public Vector3 gunCarryPos = new Vector3(0.235f, -0.275f, 0.43f);
        public Vector3 gunAimPoint = new Vector3(-0.02f, -0.07f, 1.5f);
        public float gunCant = -9f;

        bool _gunLatched;
        WheelHub _gunJob;
        int _gunJobDir;
        float _gunStartPitch;
        Vector3 _seatPos;
        Quaternion _seatRot = Quaternion.identity;
        float _gunEngage;              // 0 carry .. 1 socket on the nut
        float _gunPickT = 1f;
        Vector3 _gunFromPos; Quaternion _gunFromRot;
        Vector3 _gunPos; Quaternion _gunRot;   // smoothed carry pose (camera space, gives weight/inertia)
        Vector2 _gunSway;

        Vector3 CarryPos() => gunCarryPos;
        Quaternion CarryRot()
        {
            // the gun's barrel is its local -Z: point it at a spot ahead of the crosshair
            Vector3 aim = gunAimPoint - gunCarryPos;
            return Quaternion.LookRotation(-aim.normalized, Vector3.up) * Quaternion.AngleAxis(gunCant, Vector3.forward);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            TrackPlacement();
            if (!Gun && !HeldWing && !HeldFuel) return;
            var look = motor.Controls ? motor.Controls.Look : Vector2.zero;
            float bob = Mathf.Sin(motor.StepPhase * 2f) * .008f * Mathf.Clamp01(motor.Velocity.magnitude / 4f);
            if (HeldFuel)
            {
                HeldFuel.Pose(_camT, bob, dt, Charging ? ThrowCharge : 0f);
                return;
            }
            if (HeldWing)
            {
                if (HeldWing.Moving) return;
                var sway = Vector2.ClampMagnitude(-look * (.00004f / dt), .024f);
                _wingSway = Vector2.Lerp(_wingSway, sway, 1f - Mathf.Exp(-13f * dt));
                var p = HeldWing.CarryPosition + new Vector3(_wingSway.x, _wingSway.y + bob, 0);
                var r = Quaternion.Euler(_wingSway.y * 70f, -_wingSway.x * 85f, _wingSway.x * 55f + bob * 58f);
                HeldWing.transform.SetLocalPositionAndRotation(p, r * HeldWing.CarryRotation);
                return;
            }
            if (!Gun || Gun.transform.parent != gunHold) return;
            // weight: the carry pose lags behind look and walk a little
            _gunSway = Vector2.Lerp(_gunSway, Vector2.ClampMagnitude(-look * 0.0022f, 0.035f), 1f - Mathf.Exp(-9f * dt));
            Vector3 carryP = CarryPos() + new Vector3(_gunSway.x, _gunSway.y + bob, 0);
            Quaternion carryR = Quaternion.Euler(_gunSway.y * 120f, -_gunSway.x * 120f, 0) * CarryRot();
            _gunPos = Vector3.Lerp(_gunPos, carryP, 1f - Mathf.Exp(-16f * dt));
            _gunRot = Quaternion.Slerp(_gunRot, carryR, 1f - Mathf.Exp(-16f * dt));

            // Save the engaged pose in camera space. Retraction can then continue
            // smoothly even after the job has finished or the player looks away.
            if (_gunJob)
            {
                Vector3 outward = -_gunJob.transform.right;
                Quaternion wr = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.AngleAxis(gunCant * 0.5f, Vector3.forward);
                Vector3 tip = Gun.transform.InverseTransformPoint(Gun.socketTip.position);
                Vector3 wp = _gunJob.NutPosition + outward * 0.008f - wr * Vector3.Scale(tip, Gun.transform.localScale);
                _seatPos = gunHold.InverseTransformPoint(wp);
                _seatRot = Quaternion.Inverse(gunHold.rotation) * wr;
            }
            float e = motor.GunCrouch;
            Vector3 lp = Vector3.Lerp(_gunPos, _seatPos, e);
            Quaternion lr = Quaternion.Slerp(_gunRot, _seatRot, e);
            // pick-up: slide from where it lay into the hands
            if (_gunPickT < 1f)
            {
                _gunPickT = Mathf.Min(1f, _gunPickT + dt / 0.28f);
                float k = 1f - Mathf.Pow(1f - _gunPickT, 3f);
                lp = Vector3.Lerp(_gunFromPos, lp, k);
                lr = Quaternion.Slerp(_gunFromRot, lr, k);
            }
            Gun.transform.localPosition = lp + lr * Gun.RecoilOffset;
            Gun.transform.localRotation = lr * Quaternion.Euler(Gun.RecoilTilt, 0, Gun.RecoilRoll);
        }

        void DropGun()
        {
            // Lay the barrel across the worktop. If we hit a drawer front,
            // look just past its edge for the worktop directly above it.
            Quaternion rotation = Quaternion.LookRotation(transform.right, Vector3.up);
            Vector3 above = transform.position + Vector3.up * (motor.standEye + 0.1f);
            Vector3 point = above + transform.forward * 0.65f;
            if (Physics.Raycast(_camT.position, _camT.forward, out var hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.rigidbody && !hit.collider.GetComponentInParent<PitCar>())
            {
                point = hit.point;
                if (hit.normal.y < 0.5f) point -= hit.normal * 0.14f;
                point.y = above.y;
            }
            // When against the car, find free floor beside the player. Never
            // enable physics inside furniture just because no surface was found.
            if (!Gun.TryPlace(point, rotation) &&
                !Gun.TryPlace(point + transform.forward * 0.1f, rotation) &&
                !Gun.TryPlace(above + transform.right * 0.63f, transform.rotation) &&
                !Gun.TryPlace(above - transform.right * 0.63f, transform.rotation) &&
                !Gun.TryPlace(above - transform.forward * 0.55f, rotation))
            {
                Warn("TABANCA İÇİN YER AÇ");
                return;
            }
            ReachPoint = Gun.transform.position; ReachTime = Time.time;
            Gun = null;
            _gunJob = null;
            GunTarget = null;
        }

        // ------------------------------------------------------------ jack
        public void GrabJack(FloorJack j)
        {
            if (!HandsFree || j.IsGrabbed) return;
            GrabbedJack = j;
            j.OnGrabbed(this);
            BeginPickup(j.GripPoint, false);
        }

        public void ReleaseJack()
        {
            if (!GrabbedJack) return;
            ReachPoint = GrabbedJack.GripPoint; ReachTime = Time.time;
            GrabbedJack.OnReleased();
            GrabbedJack = null;
            motor.TetherCenter = null;
            motor.TetherMin = 0f;
            motor.TetherSide = Vector3.zero;
        }

        // The guest may leave while using a tool, even halfway through a fill.
        // Keep every shared item in the running round and preserve fuel and heat.
        internal void LeavePit()
        {
            if (HeldWing) HeldWing.ReturnToBay();
            if (HeldFuel)
            {
                if (!PitStopSession.ReturnSpot(out var spot)) spot = transform.position;
                HeldFuel.PutDown(spot, Quaternion.identity);
            }
            while (stack.Count > 0)
            {
                var t = stack.RemoveTop();
                if (!PitStopSession.ReturnSpot(out var spot)) spot = transform.position;
                t.transform.SetPositionAndRotation(spot + Vector3.up * .25f, Quaternion.Euler(0, 0, 90));
                t.SetFree(Vector3.zero, Vector3.zero);
            }
            if (Gun)
            {
                if (!PitStopSession.ReturnSpot(out var spot)) spot = transform.position;
                Gun.transform.SetPositionAndRotation(spot + Vector3.up * .3f, Quaternion.identity);
            }
            ClearHands();
        }

        /// <summary>Drop everything (reset).</summary>
        public void ClearHands()
        {
            _placementWarning = default;
            PlacementMessage = _gunHint = null;
            _primary = PrimaryAction.None;
            PrimaryPrompt = MainPrompt = UsePrompt = ExtraPrompt = Prompt.None;
            HintCount = 0;
            ReleaseJack();
            ReturnPressure();
            _useBlocked = false;
            HeldWing = null; // PitCar.ResetAway returns both pairs to their starting positions.
            HeldFuel = null;
            _dropWing = false;
            _lastFound = null;
            Placement = null;
            _contact=default;
            _throwCancelled = false;
            stack.ThrowPull = 0f;
            cam.FovOffset = 0f;
            ReachTime = -9f;
            if (_lit) _lit.Set(false);
            _lit = null;
            Target = null;
            GunTarget = null;
            if (Gun) { Gun.SetFree(Vector3.zero, Vector3.zero); Gun = null; }
            while (stack.Count > 0) stack.RemoveTop();
            stack.Clear();
            Charging = false; ThrowCharge = 0;
            _gunJob = null; _gunLatched = false; _gunEngage = 0f;
            motor.GunCrouch = 0f;
        }
    }
}
