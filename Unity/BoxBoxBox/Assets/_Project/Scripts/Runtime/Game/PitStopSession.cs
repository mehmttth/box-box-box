using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    public enum SessionPhase { WaitingForCar, Service, Leaving, Results, Paused }

    /// <summary>
    /// Two consecutive stops. Only the first counts towards the four-tire
    /// record. The second has its own service clock and two independent jobs.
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
        public float NoticeTime { get; private set; } = -9f;

        readonly List<Tire> _spawned = new();
        Vector3 _playerStart; float _playerYaw;
        readonly List<(Vector3 p, Quaternion r)> _jackStart = new();
        Vector3 _gunStart; Quaternion _gunStartRot;
        float _timer;
        bool _nextCar;
        bool _warning, _exitWarning;
        float _warningReach;
        const string BestKey = "bbb.best.4tires";

        void Awake()
        {
            I = this;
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
            _warning = _exitWarning = false;
            Notice = text; NoticeTime = Time.unscaledTime;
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
                || (hands.HeldFuel && hands.HeldFuel.Connected);
            if (!newAction && (!_exitWarning || (car.ExitBlocked && car.ExitReason == Notice))) return;
            _warning = _exitWarning = false;
            Notice = string.Empty;
            NoticeTime = -9f;
        }

        void Update()
        {
            var input = GameInput.I;
            if (input == null) return;

            if (input.PauseDown) SetPaused(!Paused);
            if (Paused) return;
            if (input.ResetDown) { ResetRound(); return; }

            switch (Phase)
            {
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
                        Say(car.WingStop ? "2/2  ·  KANAT VE YAKIT" : "1/2  ·  ARAÇ GELİYOR");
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
            Say(car.WingStop ? "ÖN KANADI DEĞİŞTİR VE YAKIT DOLDUR" : "LASTİKLERİ DEĞİŞTİR");
            Sfx.Play2D(SfxId.UiTick, 0.6f, 0.8f);
        }

        void OnCarReleased(PitCar c)
        {
            Phase = SessionPhase.Leaving;
            if (!c.WingStop)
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
            if (c.WingStop)
            {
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
            if (Paused) SetPaused(false);
            hands.ClearHands();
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
            foreach (var s in rackSlots)
            {
                var t = Instantiate(tirePrefab);
                t.SetWorn(false);
                s.Put(t, true);
                _spawned.Add(t);
            }
            for (int i = 0; i < jacks.Length; i++) jacks[i].ResetTo(_jackStart[i].p, _jackStart[i].r);
            if (gun)
            {
                gun.SetFree(Vector3.zero, Vector3.zero);
                gun.transform.SetPositionAndRotation(_gunStart, _gunStartRot);
                gun.body.position = _gunStart; gun.body.rotation = _gunStartRot;
            }
            player.Teleport(_playerStart, _playerYaw);
            playerCamera.SetYawPitch(_playerYaw, 4f);

            _nextCar = false;
            car.ResetAway();
            Phase = SessionPhase.WaitingForCar;
            // Count the added approach from the circuit as preparation time.
            _timer = Mathf.Max(Mathf.Min(arriveDelay, 0.5f), arriveDelay - car.ApproachLeadTime);
            PitTime = 0;
            TireTime = 0;
            TiresChanged = 0;
            NewBest = false;
            Say("İLK ARAÇ GELİYOR");
        }

        /// <summary>Count of hubs that already carry a new, tight tire (live, for the HUD).</summary>
        public int LiveNewTires => car ? car.NewTireCount : 0;
    }
}
