using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Pneumatic wheel gun. A physical item: picked up with E, held in both
    /// hands, LMB held on a hub's centre nut loosens or tightens it.
    /// </summary>
    [DefaultExecutionOrder(155)] // consume this frame's input before the held pose in LateUpdate
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WheelGun : MonoBehaviour, IInteractable
    {
        public Rigidbody body;
        public Collider[] colliders;
        public Highlight highlight;
        public Transform socket;
        public Transform trigger;
        public Transform socketTip;
        public ParticleSystem sparks;

        GunPass pass;
        float caughtUntil;
        public bool IsHeld => pass.Held;
        internal bool Flying => pass.Flying;
        internal uint Lifetime => pass.Lifetime;
        internal bool JustCaught => IsHeld && Time.time<caughtUntil;
        public Highlight Highlight => highlight;
        public Transform PromptAnchor => transform;

        // Four consecutive 0.85 s jobs fit in one cold start, even with no breaks.
        const float HeatSeconds = 4.5f, Warning = .72f, RestartHeat = .35f, LockoutSeconds = 2.2f;
        public float Heat { get; private set; }
        public bool Overheated { get; private set; }
        public bool HeatWarning => Heat >= Warning || Overheated;
        public float CooldownSeconds => Overheated
            ? LockoutSeconds * Mathf.InverseLerp(RestartHeat, 1f, Heat) : 0f;
        MeshRenderer _chrome;
        MaterialPropertyBlock _hotMetal;
        Color _coldColor;
        ParticleSystem _steam;
        float _nextPuff;

        public void ResetHeat()
        {
            Heat = 0f;
            Overheated = false;
            if (_chrome) _chrome.SetPropertyBlock(null, 0);
            if (_steam) _steam.Clear();
        }

        void TickHeat(float dt)
        {
            if (!Running && Heat <= 0f) return;
            bool warning = HeatWarning;
            if (Overheated)
            {
                Heat = Mathf.MoveTowards(Heat, RestartHeat, dt * (1f - RestartHeat) / LockoutSeconds);
                if (Heat <= RestartHeat)
                {
                    Overheated = false;
                    if (IsHeld) Sfx.Play(SfxId.UiTick, transform.position, .35f, 1.3f);
                }
            }
            else
            {
                Heat = Mathf.Clamp01(Heat + (Running ? dt / HeatSeconds : -dt * .18f));
                if (Heat >= 1f)
                {
                    Overheated = true;
                    Running = Working = false;
                    Sfx.Play(SfxId.AirHiss, transform.position, .72f, .75f);
                }
            }

            if (!HeatWarning)
            {
                if (warning && _chrome) _chrome.SetPropertyBlock(null, 0);
                return;
            }
            if (!warning) Sfx.Play(SfxId.UiTick, transform.position, .55f, .67f);
            if (_chrome)
            {
                float glow = Overheated ? 1f : Mathf.InverseLerp(Warning, 1f, Heat);
                _hotMetal.SetColor("_BaseColor", Color.Lerp(_coldColor, new Color(1f, .12f, .015f), .45f + .55f * glow));
                _chrome.SetPropertyBlock(_hotMetal, 0);
            }
            if (!sparks || Time.time < _nextPuff) return;
            _nextPuff = Time.time + (Overheated ? .045f : .11f);
            if (!_steam)
            {
                var vent = new GameObject("Steam");
                vent.transform.SetParent(socket ? socket : transform, false);
                _steam = vent.AddComponent<ParticleSystem>();
                var emission = _steam.emission;
                emission.enabled = false;
                var shape = _steam.shape;
                shape.enabled = false;
                var main = _steam.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 20;
                var renderer = _steam.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                var color = new MaterialPropertyBlock();
                color.SetColor("_BaseColor", Color.white);
                renderer.SetPropertyBlock(color);
                var fade = _steam.colorOverLifetime;
                fade.enabled = true;
                fade.color = new ParticleSystem.MinMaxGradient(GradientToClear());
            }
            _steam.Emit(new ParticleSystem.EmitParams
            {
                position = _steam.transform.position,
                velocity = Vector3.up * .25f + Random.insideUnitSphere * .065f,
                startLifetime = .5f, startSize = .032f, rotation = Time.time * 90f,
                startColor = new Color(.88f, .92f, 1f, .23f)
            }, 1);
        }

        static Gradient GradientToClear()
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        WheelGunVoice _voice;
        /// <summary>Progress of the nut job in hand (0..1), shapes the gun sound.</summary>
        public float Progress { get; set; }
        float _triggerPull;   // 0..1
        Quaternion _socketRest, _triggerRest;
        Vector3 _triggerRestPos;
        float _lastImpact;
        Bounds _dropBounds;

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody>();
            body.mass = 3.3f;
            body.angularDamping = .72f;
            body.maxDepenetrationVelocity = 3f;
            // Include both parts of the prefab even while their colliders are disabled in hand.
            foreach (var c in colliders)
            {
                if (!(c is BoxCollider box)) continue;
                for (int i = 0; i < 8; i++)
                {
                    var signs = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    var corner = box.center + Vector3.Scale(signs, box.size * 0.5f);
                    _dropBounds.Encapsulate(transform.InverseTransformPoint(box.transform.TransformPoint(corner)));
                }
            }
            _socketRest = socket ? socket.localRotation : Quaternion.identity;
            _triggerRest = trigger ? trigger.localRotation : Quaternion.identity;
            _triggerRestPos = trigger ? trigger.localPosition : Vector3.zero;
        }

        void Start()
        {
            if (socket && socket.TryGetComponent(out _chrome))
            {
                _coldColor = _chrome.sharedMaterial.GetColor("_BaseColor");
                _hotMetal = new MaterialPropertyBlock();
            }
            if (Sfx.I) _voice = Sfx.AttachWheelGun(gameObject);
        }

        static int Hand(PlayerHands hands)
        {
            var game=PitStopSession.I;
            return !game || !hands ? 0 : game.hands==hands ? 1 : game.Guest==hands ? 2 : 0;
        }

        internal bool CatchTarget(PlayerHands hands,out float distanceSquared)
        {
            distanceSquared=float.PositiveInfinity;
            if(!Flying || !hands || !hands.CanCatchGun || !pass.Offered(Hand(hands),Time.time)) return false;
            var game=PitStopSession.I;
            if(!game || game.Paused || !game.Guest || game.ViewingGuestStream ||
                (this!=game.gun && !(game.Air.Shared && this==game.Air.Spare))) return false;
            var eye=hands.cam.cam.transform;
            Vector3 point=body.worldCenterOfMass, delta=point-eye.position, v=body.linearVelocity;
            distanceSquared=delta.sqrMagnitude;
            bool clear=!Physics.Linecast(eye.position,point,out var hit,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.rigidbody==body;
            return GunPass.Incoming(distanceSquared,Vector3.Dot(eye.forward,delta),v.sqrMagnitude,
                -Vector3.Dot(v,delta),hands.catchReach,clear);
        }

        internal void CancelPass() => pass.End(false);

        internal bool TryHold(PlayerHands hands)
        {
            bool caught=Flying;
            if(!hands || !isActiveAndEnabled ||
                !pass.TryClaim(Hand(hands),Time.time,hands.HandsFree,caught && CatchTarget(hands,out _))) return false;
            caughtUntil=caught ? Time.time+1f : 0f;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            foreach (var c in colliders) c.enabled = false;
            transform.SetParent(hands.gunHold, true);
            return true;
        }

        public bool TryPrepareThrow(Transform player)
        {
            var center = transform.TransformPoint(_dropBounds.center);
            var half = _dropBounds.extents + Vector3.one * .008f;
            var rotation = transform.rotation;
            // Move just clear of the player's capsule when aiming down or winding up.
            for (int i = 0; i <= 3; i++)
            {
                var p = center + player.forward * (.095f * i);
                if (!ReleaseSpace.Reachable(player, p, half, rotation) ||
                    Physics.CheckBox(p, half, rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
                transform.position += p - center;
                return true;
            }
            return false;
        }

        public bool TryPlace(Vector3 above, Quaternion rotation)
        {
            // Cast the whole tool down from clear space. An eye ray can hit a
            // drawer face, the lip of a shelf or a gap between drawer meshes.
            Vector3 half = _dropBounds.extents;
            if (Physics.CheckBox(above, half, rotation, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.BoxCast(above, half, Vector3.down, out var support, rotation, 2.2f, ~0, QueryTriggerInteraction.Ignore)
                || support.normal.y < 0.75f || support.rigidbody || support.collider.GetComponentInParent<PitCar>()) return false;
            // Keep the centre of the tool over the support instead of balancing on an edge.
            if (!Physics.Raycast(above, Vector3.down, out var center, support.distance + half.y + 0.035f, ~0, QueryTriggerInteraction.Ignore)
                || center.normal.y < 0.75f || center.rigidbody || center.collider.GetComponentInParent<PitCar>()) return false;
            Vector3 boxCenter = above + Vector3.down * (support.distance - 0.015f);
            var holder = GetComponentInParent<PlayerHands>();
            if (holder && !ReleaseSpace.Reachable(holder.transform, boxCenter, half, rotation)) return false;
            if (Physics.CheckBox(boxCenter, half, rotation, ~0, QueryTriggerInteraction.Ignore)) return false;
            transform.SetPositionAndRotation(boxCenter - rotation * _dropBounds.center, rotation);
            SetFree(Vector3.zero, Vector3.zero);
            Sfx.Play(SfxId.ToolDrop, boxCenter, .23f, .92f);
            return true;
        }

        public void SetFree(Vector3 velocity, Vector3 angular,PlayerHands thrower=null)
        {
            var game=PitStopSession.I;
            pass.Release(Hand(thrower),game && game.Guest,Time.time);
            caughtUntil=0;
            transform.SetParent(null, true);
            body.position = transform.position;
            body.rotation = transform.rotation;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (var c in colliders) c.enabled = true;
            body.linearVelocity = velocity;
            body.angularVelocity = angular;
            Running = false; Working = false; Progress = 0f;
            _voice?.Silence();
            _hammerPhase = _triggerPull = 0f;
            _recoilTime = 1f;
            RecoilOffset = Vector3.zero;
            RecoilRoll = RecoilTilt = 0f;
        }

        /// <summary>Trigger pressed this frame.</summary>
        public bool Running { get; set; }
        /// <summary>The socket is engaged on a nut (sparks, heavier sound).</summary>
        public bool Working { get; set; }
        /// <summary>Direction of rotation: +1 tighten, -1 loosen.</summary>
        public float Direction { get; set; } = -1f;

        /// <summary>Kick-back applied by the holder on top of the pose (gun space).</summary>
        public Vector3 RecoilOffset { get; private set; }
        public float RecoilTilt { get; private set; }
        public float RecoilRoll { get; private set; }
        float _recoilTime = 1f, _hammerPhase;
        int _kickDirection;

        // A short breakaway when undoing the nut, a progressive load on the last turn
        // when tightening. The mixer and the hand pose share this curve.
        internal static float Load(float direction, float progress)
        {
            return direction > 0f
                ? Mathf.SmoothStep(.2f, 1f, Mathf.InverseLerp(.48f, .94f, progress))
                : Mathf.SmoothStep(1f, .08f, Mathf.InverseLerp(.12f, .66f, progress));
        }

        public void Recoil(int dir)
        {
            _kickDirection = dir;
            _recoilTime = 0f;
            if (sparks) sparks.Emit(dir > 0 ? 10 : 6);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if(Flying && body.IsSleeping()) pass.End(true);
            TickHeat(dt);
            _triggerPull = Mathf.MoveTowards(_triggerPull, Running ? 1f : 0f, dt * 14f);
            float load = Working ? Load(Direction, Progress) : 0f;
            _hammerPhase = Working ? Mathf.Repeat(_hammerPhase + dt * (Direction > 0 ? 12.7f : 10.4f), 1f) : 0f;
            float buzz = Mathf.Sin(_hammerPhase * Mathf.PI * 2f);
            if (socket)
            {
                // The barrel points down -Z, opposite the hub's inward X axis.
                float turns = Working ? WheelHub.ThreadTravel(Direction, Progress) * Direction : 0f;
                socket.localRotation = _socketRest * Quaternion.AngleAxis(turns * 720f + buzz * load * 3f, Vector3.forward);
            }

            // Swing about the socket tip, leaving the contact test independent of
            // torque. The short, damped kick begins only after WorkNut succeeds.
            _recoilTime += dt;
            float kick = _recoilTime < .2f ? Mathf.Sin(_recoilTime * 37f) * Mathf.Exp(-_recoilTime * 23f) : 0f;
            float travel = kick * (_kickDirection > 0 ? .042f : .031f);
            RecoilTilt = .48f * buzz * load - kick * 3.5f;
            RecoilRoll = Direction * load * (1.7f + 1.1f * buzz) - _kickDirection * kick * 5.4f;
            var tip = socketTip ? socketTip.localPosition : Vector3.zero;
            RecoilOffset = tip - Quaternion.Euler(RecoilTilt, 0f, RecoilRoll) * tip
                + Vector3.forward * (travel + .0028f * buzz * load);
            if (trigger)
            {
                trigger.localPosition = _triggerRestPos + new Vector3(0, 0, 0.008f * _triggerPull);
                trigger.localRotation = _triggerRest * Quaternion.Euler(-12f * _triggerPull, 0, 0);
            }
            _voice?.Tick(Running, Working, Direction, dt, Working ? Progress : 0f);
            if (sparks)
            {
                var em = sparks.emission;
                em.rateOverTime = Working ? 18f : 0f;
            }
        }

        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (IsHeld) return Prompt.None;
            if (!hands.HandsFree) return new Prompt("E", "ELLERİN DOLU", false);
            if(Flying) return CatchTarget(hands,out _) ? new Prompt("E","TABANCAYI YAKALA") : Prompt.None;
            if(!pass.CanClaim(Hand(hands),Time.time,true,false)) return Prompt.None;
            return new Prompt("E", "BİJON TABANCASINI AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (!IsHeld && hands.HandsFree) hands.TakeGun(this);
        }

        void Contact(Collision c)
        {
            if(!Flying) return;
            bool supported=false;
            for(int i=0;i<c.contactCount;i++)
                if(c.GetContact(i).normal.y>.5f) { supported=true; break; }
            pass.End(supported && body.linearVelocity.y<.7f);
        }

        void OnCollisionStay(Collision c) => Contact(c);

        void OnCollisionEnter(Collision c)
        {
            if (IsHeld) return;
            Contact(c);
            if (c.contactCount == 0) return;
            float v = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
            if (v > 1f && Time.time - _lastImpact > 0.1f)
            {
                _lastImpact = Time.time;
                Sfx.Play(SfxId.ToolDrop, c.GetContact(0).point, Mathf.Clamp01(v / 6f));
            }
        }
    }
}
