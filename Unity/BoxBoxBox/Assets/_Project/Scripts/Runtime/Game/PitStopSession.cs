using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    public enum SessionPhase { WaitingForCar, Service, Leaving, Results, Paused }

    /// <summary>
    /// Classic two-stop practice and optional garage drills. Only the first
    /// classic stop can set the four-tire record.
    /// </summary>
    public sealed class PitStopSession : MonoBehaviour
    {
        public static PitStopSession I { get; private set; }
        /// <summary>Automated tests set this so they never touch the player's saved record.</summary>
        public static bool NoSave;

        [Header("Scene refs")]
        public PitCar car;
        public PlayerMotor player;
        public PlayerCamera playerCamera;
        public PlayerHands hands;
        internal bool ViewingGuestStream { get; set; }
        internal bool LocalCrewService { get; set; }
        internal PlayerHands Guest { get; set; }
        CoopRig _coop;
        public FloorJack[] jacks;
        public WheelGun gun;
        public Tire tirePrefab;
        public RackSlot[] rackSlots;

        [Header("Round")]
        public float targetTime = 45f;
        public float arriveDelay = 2.5f;

        public SessionPhase Phase { get; private set; } = SessionPhase.WaitingForCar;
        public float PitTime { get; private set; }
        public float TireTime { get; private set; }
        public float BestTime { get; private set; }
        public bool NewBest { get; private set; }
        public int TiresChanged { get; private set; }
        public bool Paused { get; private set; }
        public string Notice { get; private set; }
        public string ActionNotice => !_exitWarning && Time.unscaledTime - NoticeTime < 1.4f &&
            (_warning || _feedback) ? Notice : null;
        public float NoticeTime { get; private set; } = -9f;

        readonly List<Tire> _spawned = new();
        internal IReadOnlyList<Tire> SpawnedTires => _spawned;
        internal uint BayGeneration { get; private set; }
        Vector3 _playerStart; float _playerYaw;
        readonly List<(Vector3 p, Quaternion r)> _jackStart = new();
        Vector3 _gunStart; Quaternion _gunStartRot;
        float _timer;
        bool _nextCar;
        ServicePlan _first;
        internal readonly BayAir Air = new();
        internal GarageBoard Board { get; private set; }
        internal int SeriesLength { get; private set; }
        internal int CarNumber { get; private set; }
        internal int JobsDone { get; private set; }
        internal float SeriesTime { get; private set; }
        internal bool AnotherCar => _first != null && (SeriesLength == 0 || CarNumber < SeriesLength);
        internal float Intermission => Mathf.Max(0, _timer);
        internal string SeriesLabel => SeriesLength == 0 ? $"PİT {CarNumber}" : $"PİT {CarNumber}/{SeriesLength}";

        internal void StartPractice(ServicePlan chosen, int length)
        {
            if (chosen != null && chosen.Jobs == 0) return;
            _first = chosen?.Copy();
            SeriesLength = Mathf.Max(0, length);
            ResetRound();
        }
        bool _warning, _exitWarning, _feedback;
        float _nextRecovery;
        float _warningReach;
        const string BestKey = "bbb.best.4tires";

        void Awake()
        {
            I = this;
            _coop = gameObject.AddComponent<CoopRig>();
            if (!TryGetComponent<OilSpill>(out _)) gameObject.AddComponent<OilSpill>();
            BestTime = NoSave ? 0f : PlayerPrefs.GetFloat(BestKey, 0f);
        }

        void Start()
        {
            _playerStart = player.transform.position;
            _playerYaw = player.transform.eulerAngles.y;
            foreach (var j in jacks) _jackStart.Add((j.transform.position, j.transform.rotation));
            if (gun) { _gunStart = gun.transform.position; _gunStartRot = gun.transform.rotation; }
            car.Stopped += OnCarStopped;
            car.Released += OnCarReleased;
            car.Gone += OnCarGone;
            GameInput.LockCursor(true);
            ResetRound();
        }

        public void Say(string text)
        {
            _feedback = _warning = _exitWarning = false;
            Notice = text; NoticeTime = Time.unscaledTime;
        }

        // Short physical feedback can coexist with the persistent service checklist.
        public void Feedback(string text)
        {
            Say(text);
            _feedback = true;
        }

        // A blocked placement belongs to the current action. Service instructions
        // and completion notices use Say and survive the next pickup.
        public void Warn(string text)
        {
            Say(text);
            _warning = true;
            _warningReach = hands.ReachTime;
        }

        void LateUpdate()
        {
            if (!_warning || Paused) return;
            bool newAction = hands.ReachTime > _warningReach || hands.GunJob || hands.Charging
                || (hands.HeldFuel && hands.HeldFuel.Connected) || (hands.HeldPressure && hands.HeldPressure.Spraying);
            if (!newAction && (!_exitWarning || (car.ExitBlocked && car.ExitReason == Notice))) return;
            _warning = _exitWarning = false;
            Notice = string.Empty;
            NoticeTime = -9f;
        }

        void Update()
        {
            var input = GameInput.I;
            if (input == null) return;

            if (ViewingGuestStream) return;
            if (input.PauseDown && !GetComponent("PitMenu")) SetPaused(!Paused);
            if (Paused) return;
            if (!LocalCrewService && input.ResetDown) { ResetRound(); return; }
            Air.Tick(this,Time.deltaTime);
            if (Time.time >= _nextRecovery)
            {
                _nextRecovery = Time.time + .4f;
                RecoverLooseItems();
            }

            switch (Phase)
            {
                case SessionPhase.Results:
                    if (AnotherCar && (_timer -= Time.deltaTime) <= 0f)
                    {
                        CarNumber++;
                        PrepareBay(ServicePlan.Shuffle(car.Plan));
                    }
                    break;
                case SessionPhase.WaitingForCar:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0 && car.Phase == CarPhase.Away)
                    {
                        if (_nextCar)
                        {
                            _nextCar = false;
                            if (!car.PrepareSecondCar())
                            {
                                Phase = SessionPhase.Results;
                                Say("İKİNCİ ARAÇ İÇİN MODEL EKSİK");
                                return;
                            }
                            PitTime = 0f;
                        }
                        car.BeginApproach();
                        Say(car.Plan != null ? car.Plan.Summary() : car.WingStop ? "2/2  ·  KANAT VE YAKIT" : "1/2  ·  ARAÇ GELİYOR");
                    }
                    break;
                case SessionPhase.Service:
                    PitTime += Time.deltaTime;
                    // The banner is the only exit warning: let the last completion
                    // notice be read, then keep the reason up without fading.
                    if (car.ExitBlocked && Time.unscaledTime - NoticeTime > 1.4f)
                    {
                        Warn(car.ExitReason);
                        _exitWarning = true;
                    }
                    break;
            }
        }

        // PitGarage's work lane ends at the divider and the closed neighbouring
        // garages. A high lob inside this area is recoverable until it settles.
        internal static bool OutsideGarage(Vector3 p) => p.y < -1f || p.z > 5.55f || p.z < -7f || Mathf.Abs(p.x) > 13f;

        static bool Lost(Rigidbody body)
        {
            var p = body.position;
            return OutsideGarage(p) || (p.y > 3f && body.IsSleeping());
        }

        // Keep returned items apart, clear of the player and out of the car's path.
        internal static bool ReturnSpot(out Vector3 spot, bool jack = false, bool wing = false)
        {
            for (int i = 0; i < 20; i++)
            {
                spot = new Vector3((i % 4 - 1.5f) * 1.1f, .02f, -1.35f - i / 4 * .95f);
                var half = jack ? new Vector3(.45f, .75f, 1.25f)
                    : wing ? new Vector3(1.1f, .5f, .55f) : Vector3.one * .47f;
                if (!Physics.CheckBox(spot + Vector3.up * half.y, half, Quaternion.identity,
                        ~0, QueryTriggerInteraction.Ignore)) return true;
            }
            spot = default;
            return false;
        }

        void RecoverLooseItems()
        {
            foreach (var jack in jacks)
            {
                if (jack.Locked || jack.IsGrabbed || !Lost(jack.body) || !ReturnSpot(out var home, true)) continue;
                jack.ResetTo(home, Quaternion.identity);
                Feedback("KRİKO GARAJA DÖNDÜ");
            }
            if (gun && !gun.IsHeld && Lost(gun.body) && ReturnSpot(out var p))
            {
                gun.transform.SetPositionAndRotation(p + Vector3.up * .25f, Quaternion.identity);
                gun.SetFree(Vector3.zero, Vector3.zero);
                Feedback("TABANCA GARAJA DÖNDÜ");
            }
            if (Air.Shared && !Air.Spare.IsHeld && Lost(Air.Spare.body) && ReturnSpot(out p))
            {
                Air.Spare.transform.SetPositionAndRotation(p + Vector3.up * .25f, Quaternion.identity);
                Air.Spare.SetFree(Vector3.zero,Vector3.zero);
                Feedback("İKİNCİ TABANCA GARAJA DÖNDÜ");
            }
            var fuel = car.Fuel;
            if (fuel && !hands.HeldFuel && !(Guest && Guest.HeldFuel) && !fuel.Lowering && Lost(fuel.GetComponent<Rigidbody>()) && ReturnSpot(out p))
            {
                fuel.PutDown(p, Quaternion.identity);
                Feedback("BİDON GARAJA DÖNDÜ");
            }
            foreach (var t in _spawned)
            {
                if (!t || t.State != TireState.Free || !Lost(t.body) || !ReturnSpot(out p)) continue;
                t.transform.SetPositionAndRotation(p + Vector3.up * .23f, Quaternion.Euler(0, 0, 90));
                t.SetFree(Vector3.zero, Vector3.zero);
                Feedback("LASTİK GARAJA DÖNDÜ");
            }
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            GameInput.LockCursor(!p);
            AudioListener.pause = p;
        }

        void OnCarStopped(PitCar c)
        {
            Phase = SessionPhase.Service;
            PitTime = 0;
            Say(car.Plan != null ? car.Plan.Summary() : car.WingStop ? "ÖN KANADI DEĞİŞTİR VE YAKIT DOLDUR" : "LASTİKLERİ DEĞİŞTİR");
            Sfx.Play2D(SfxId.UiTick, 0.6f, 0.8f);
        }

        void OnCarReleased(PitCar c)
        {
            Phase = SessionPhase.Leaving;
            if (c.Plan != null)
            {
                SeriesTime += PitTime;
                JobsDone += c.Plan.Completed(c);
                TiresChanged = c.Plan.TireCount;
                Say("SERVİS TAMAM");
            }
            else if (!c.WingStop)
            {
                TireTime = PitTime;
                TiresChanged = c.NewTireCount;
                NewBest = TiresChanged == 4 && (BestTime <= 0f || TireTime < BestTime);
                if (NewBest)
                {
                    BestTime = TireTime;
                    if (!NoSave) { PlayerPrefs.SetFloat(BestKey, BestTime); PlayerPrefs.Save(); }
                }
                Say("İLK ARAÇ ÇIKIYOR  ·  SIRADA KANAT VE YAKIT");
            }
            else Say("İKİNCİ ARAÇ ÇIKIYOR");
            Sfx.Play2D(SfxId.Success, 0.7f);
        }

        void OnCarGone(PitCar c)
        {
            if (c.Plan != null || c.WingStop)
            {
                _timer = AnotherCar ? 5f : 0f;
                Phase = SessionPhase.Results;
                return;
            }

            // Reuse the lane controller after the first car merges. Only the
            // departing assemblies change. The garage and player stay live.
            _nextCar = true;
            Phase = SessionPhase.WaitingForCar;
            _timer = .45f;
        }

        /// <summary>Puts everything back: car out of sight with four worn tires, tools in the garage.</summary>
        public void ResetRound()
        {
            CarNumber = 1;
            SeriesTime = 0;
            JobsDone = 0;
            PrepareBay(_first?.Copy());
        }

        // A drill starts with a stocked rack and one secured wheel per corner.
        // Clearing both mechanics first avoids stale held objects on R or a new car.
        void PrepareBay(ServicePlan plan)
        {
            ++BayGeneration;
            if (Paused) SetPaused(false);
            hands.ClearHands();
            if (Guest) Guest.ClearHands();
            PressureStation.ResetProps();
            foreach (var t in _spawned) if (t) Destroy(t.gameObject);
            _spawned.Clear();

            // car: four old tires, tight
            foreach (var h in car.hubs)
            {
                var t = Instantiate(tirePrefab);
                t.SetWorn(true);
                h.InstallInstant(t, true);
                _spawned.Add(t);
            }
            // rack: fresh tires
            for (int slot = 0; slot < rackSlots.Length; slot++)
            {
                var s = rackSlots[slot];
                var t = Instantiate(tirePrefab);
                t.SetWorn(false);
                if (plan != null && plan.PrepareTires) t.Preparation = new WheelPreparation(plan, slot);
                s.Put(t, true);
                _spawned.Add(t);
            }
            for (int i = 0; i < jacks.Length; i++) jacks[i].ResetTo(_jackStart[i].p, _jackStart[i].r);
            if (gun)
            {
                gun.ResetHeat();
                gun.SetFree(Vector3.zero, Vector3.zero);
                gun.transform.SetPositionAndRotation(_gunStart, _gunStartRot);
                gun.body.position = _gunStart; gun.body.rotation = _gunStartRot;
            }
            player.Teleport(_playerStart, _playerYaw);
            playerCamera.SetYawPitch(_playerYaw, 4f);
            if (Guest) _coop.Respawn();

            _nextCar = false;
            car.ResetAway();
            if (plan != null)
            {
                car.ConfigureService(plan);
                if (!Board) Board = GarageBoard.Create(this);
            }
            Air.Configure(plan,gun);
            if (Board) Board.Configure(plan);
            Phase = SessionPhase.WaitingForCar;
            // Count the added approach from the circuit as preparation time.
            _timer = Mathf.Max(Mathf.Min(arriveDelay, 0.5f), arriveDelay - car.ApproachLeadTime);
            PitTime = 0;
            TireTime = 0;
            TiresChanged = 0;
            NewBest = false;
            Say(plan != null ? plan.Summary() : "İLK ARAÇ GELİYOR");
        }

        /// <summary>Count of hubs that already carry a new, tight tire (live, for the HUD).</summary>
        public int LiveNewTires => car ? car.NewTireCount : 0;
    }
}
