using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Pneumatic wheel gun. A physical item: picked up with E, held in both
    /// hands, LMB held on a hub's centre nut loosens or tightens it.
    /// </summary>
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

        public bool IsHeld { get; private set; }
        public Highlight Highlight => highlight;
        public Transform PromptAnchor => transform;

        WheelGunVoice _voice;
        /// <summary>Progress of the nut job in hand (0..1), shapes the gun sound.</summary>
        public float Progress { get; set; }
        float _spin;          // socket angular speed (deg/s)
        float _triggerPull;   // 0..1
        Quaternion _socketRest, _triggerRest;
        Vector3 _triggerRestPos;
        float _lastImpact;
        Bounds _dropBounds;

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody>();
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
            if (Sfx.I) _voice = Sfx.AttachWheelGun(gameObject);
        }

        public void SetHeld(Transform holder)
        {
            IsHeld = true;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            foreach (var c in colliders) c.enabled = false;
            transform.SetParent(holder, true);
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
                || center.normal.y < 0.75f) return false;
            Vector3 boxCenter = above + Vector3.down * (support.distance - 0.015f);
            if (Physics.CheckBox(boxCenter, half, rotation, ~0, QueryTriggerInteraction.Ignore)) return false;
            transform.SetPositionAndRotation(boxCenter - rotation * _dropBounds.center, rotation);
            SetFree(Vector3.zero, Vector3.zero);
            return true;
        }

        public void SetFree(Vector3 velocity, Vector3 angular)
        {
            IsHeld = false;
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
        float _recoil, _recoilVel;
        float _hammerPhase;

        /// <summary>A nut job finished: short kick back and a spark burst.</summary>
        public void Recoil(int dir)
        {
            _recoilVel += dir > 0 ? 1.6f : 1.1f;
            if (sparks) sparks.Emit(dir > 0 ? 10 : 6);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _triggerPull = Mathf.MoveTowards(_triggerPull, Running ? 1f : 0f, dt * 14f);
            // readable socket speed (fast spins strobe into stillness on screen);
            // working on a nut it turns in hammer steps like an impact wrench
            float targetSpin = Running ? (Working ? 300f : 840f) * Direction : 0f;
            _spin = Mathf.Lerp(_spin, targetSpin, 1f - Mathf.Exp(-(Running ? 14f : 5f) * dt));
            if (socket)
            {
                float step = _spin * dt;
                if (Working)
                {
                    _hammerPhase += dt * 22f;
                    step *= 0.35f + 1.3f * Mathf.Clamp01(Mathf.Sin(_hammerPhase * Mathf.PI * 2f));
                }
                socket.localRotation *= Quaternion.AngleAxis(step, Vector3.forward);
            }
            // recoil spring + hammer buzz while working
            _recoilVel += (-_recoil * 900f - _recoilVel * 38f) * Mathf.Min(dt, 0.033f);
            _recoil += _recoilVel * Mathf.Min(dt, 0.033f);
            float buzz = Working ? Mathf.Sin(Time.time * 2f * Mathf.PI * 22f) * 0.0018f : 0f;
            RecoilOffset = new Vector3(0, 0, _recoil * 0.035f + buzz);
            RecoilTilt = -_recoil * 4f;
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
            return new Prompt("E", "BİJON TABANCASINI AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (!IsHeld && hands.HandsFree) hands.TakeGun(this);
        }

        void OnCollisionEnter(Collision c)
        {
            if (IsHeld) return;
            float v = c.relativeVelocity.magnitude;
            if (v > 1f && Time.time - _lastImpact > 0.1f)
            {
                _lastImpact = Time.time;
                Sfx.Play(SfxId.ToolDrop, c.GetContact(0).point, Mathf.Clamp01(v / 6f));
            }
        }
    }
}
