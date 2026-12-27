using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// First person movement on a CharacterController with acceleration,
    /// sprint, jump and crouch. Exposes the body-space acceleration and turn
    /// rate that carried loads (tire stack) react to.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("Speed")]
        public float walkSpeed = 3.9f;
        public float sprintSpeed = 6.3f;
        public float crouchSpeed = 1.9f;
        public float acceleration = 16f;
        public float deceleration = 20f;
        public float airAcceleration = 4f;

        [Header("Jump / crouch")]
        public float jumpHeight = 1.0f;
        public float gravity = 22f;
        public float standHeight = 1.8f;
        public float crouchHeight = 1.15f;
        public float standEye = 1.62f;
        public float crouchEye = 1.0f;

        public Transform head;

        // Set by gameplay (carried load, grabbed jack...)
        public float SpeedMultiplier { get; set; } = 1f;
        public bool AllowSprint { get; set; } = true;
        public bool AllowJump { get; set; } = true;

        public Vector3 Velocity { get; private set; }
        public Vector3 LocalAcceleration { get; private set; }
        public float YawRate { get; private set; }
        public bool Grounded => _cc.isGrounded;
        internal GameInput Controls => _input ? _input : GameInput.I;
        GameInput _input;
        public Vector3 PressureRecoil { get; set; }
        float fallenUntil;
        Vector3 shove;
        internal bool Fallen => Time.time < fallenUntil;
        internal void Recover() { fallenUntil = _slipEnd = 0; shove = Vector3.zero; }
        internal void Nudge(Vector3 direction, float speed)
        {
            shove = Vector3.ProjectOnPlane(direction,Vector3.up).normalized * speed;
        }
        public bool IsSlipping => Time.time < _slipEnd;
        float _slipEnd, _nextImpact;
        PlayerCamera _camera;
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public float EyeHeight => head ? head.localPosition.y : _eye;
        public float GunCrouch { get; set; }
        public Vector3 GunEye { get; set; }
        public float StepPhase { get; private set; }
        public event System.Action<float> Landed; // impact speed

        // Optional tether: keeps the player near a point (grabbed, locked jack)
        public Vector3? TetherCenter { get; set; }
        public float TetherRadius { get; set; } = 0.8f;
        /// <summary>Keeps the player on one side of the tether point (a blocked jack's handle), at least TetherMin behind it.</summary>
        public float TetherMin { get; set; }
        public Vector3 TetherSide { get; set; }

        CharacterController _cc;
        BoxCollider _tireCatch;
        Vector3 _planar;
        float _vy;
        float _eye;
        Vector3 _lastVel;
        float _lastYaw;
        bool _wasGrounded;
        float _stepAccum;

        void Awake()
        {
            _input = GetComponent<GameInput>();
            _cc = GetComponent<CharacterController>();
            _camera = GetComponentInChildren<PlayerCamera>();
            _eye = standEye;
            _lastYaw = transform.eulerAngles.y;
        }

        // Keep the item backstop solid for all bodies except this player controller.
        // Resolve in the player's scene, including the inactive guest when it first joins.
        void OnEnable()
        {
            var scene = gameObject.scene;
            if (!scene.IsValid()) return;
            if (!_tireCatch || _tireCatch.gameObject.scene != scene)
            {
                _tireCatch = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name != "Surroundings") continue;
                    var fence = root.transform.Find("TireCatch");
                    if (!fence || !fence.TryGetComponent(out BoxCollider box) ||
                        box.isTrigger || box.attachedRigidbody || fence.TryGetComponent<Renderer>(out _)) continue;
                    _tireCatch = box;
                    break;
                }
            }
            AllowPitPassage();
        }

        void AllowPitPassage()
        {
            if (_tireCatch && _cc.enabled && _tireCatch.enabled && _tireCatch.gameObject.activeInHierarchy &&
                !Physics.GetIgnoreCollision(_cc, _tireCatch))
                Physics.IgnoreCollision(_cc, _tireCatch, true);
        }

        public void SlipOnOil()
        {
            if (IsSlipping) return;
            _slipEnd = Time.time + .6f;
            if (PitStopSession.I && PitStopSession.I.Guest) fallenUntil = Time.time + 2.1f;
            // Slide in the direction of travel, even if the player turns mid-skid.
            _planar = Vector3.ProjectOnPlane(Velocity, Vector3.up);
            if (_camera) _camera.AddKick(new Vector3(-1f, 0, 2.5f));
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            _cc.enabled = true;
            AllowPitPassage();
            _planar = Vector3.zero; _vy = 0; Velocity = Vector3.zero; _lastVel = Vector3.zero;
            _lastYaw = yaw;
            Recover();
            _nextImpact = 0f;
            PressureRecoil = Vector3.zero;
            _eye = standEye;
            LocalAcceleration = Vector3.zero;
            YawRate = 0f;
        }

        // Called after movement and this frame's gun input, with the final body yaw.
        internal void PositionHead()
        {
            if (head) head.localPosition = Vector3.Lerp(new Vector3(0f, _eye, 0f), transform.InverseTransformPoint(GunEye), GunCrouch);
        }

        void Update()
        {
            if (Time.timeScale == 0f) return;
            var input = Controls;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector2 move = input ? input.Move : Vector2.zero;

            // crouch
            bool wantCrouch = Fallen || (input && input.Crouch);
            if (!wantCrouch && IsCrouching && Physics.SphereCast(transform.position + Vector3.up * (crouchHeight - 0.3f), 0.3f, Vector3.up, out _, standHeight - crouchHeight + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                wantCrouch = true; // no room to stand
            IsCrouching = wantCrouch || GunCrouch > 0f;
            float targetH = Mathf.Lerp(wantCrouch ? crouchHeight : standHeight, crouchHeight, GunCrouch);
            _cc.height = Mathf.MoveTowards(_cc.height, targetH, dt * 4f);
            _cc.center = new Vector3(0, _cc.height * 0.5f, 0);
            // Keep manual crouch independent so releasing the gun returns to the player's posture.
            _eye = Mathf.Lerp(_eye, wantCrouch ? crouchEye : standEye, 1f - Mathf.Exp(-12f * dt));

            // planar movement
            IsSprinting = AllowSprint && !IsCrouching && input && input.Sprint && move.y > 0.1f;
            float speed = (IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed) * SpeedMultiplier;
            if (Fallen) move *= .13f;
            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
            float accel = _cc.isGrounded ? (wish.sqrMagnitude > 0.01f ? acceleration : deceleration) : airAcceleration;
            if (IsSlipping) accel *= Mathf.Lerp(1f, .04f, Mathf.Clamp01((_slipEnd - Time.time) / .2f));
            _planar = Vector3.MoveTowards(_planar, wish, accel * dt);

            // gravity / jump
            if (_cc.isGrounded)
            {
                if (_vy < -2f) Landed?.Invoke(-_vy);
                _vy = -2f;
                if (AllowJump && !IsSlipping && input && input.JumpDown && !IsCrouching)
                    _vy = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
            else _vy -= gravity * dt;

            Vector3 delta = (_planar + shove + PressureRecoil + Vector3.up * _vy) * dt;
            shove *= Mathf.Exp(-7f*dt);
            if (TetherCenter.HasValue)
            {
                Vector3 next = transform.position + delta;
                Vector3 off = next - TetherCenter.Value; off.y = 0;
                if (off.magnitude > TetherRadius)
                {
                    Vector3 clamped = TetherCenter.Value + off.normalized * TetherRadius;
                    delta.x = clamped.x - transform.position.x;
                    delta.z = clamped.z - transform.position.z;
                    _planar *= 0.5f;
                }
                if (TetherSide.sqrMagnitude > .01f && Vector3.Dot(off, TetherSide) < TetherMin)
                {
                    // Slide along the limit behind the handle, never jump onto it
                    // and never walk round to the far side of the jack.
                    Vector3 step = new Vector3(delta.x, 0f, delta.z);
                    step -= TetherSide * Mathf.Min(0f, Vector3.Dot(step, TetherSide));
                    delta.x = step.x; delta.z = step.z;
                }
            }
            // A controller can be re-enabled independently of the motor component.
            AllowPitPassage();
            var flags = _cc.Move(delta);
            if ((flags & CollisionFlags.Above) != 0 && _vy > 0) _vy = 0;

            // outputs
            Vector3 vel = _cc.velocity;
            Vector3 acc = (vel - _lastVel) / dt;
            acc.y = 0;
            LocalAcceleration = Vector3.Lerp(LocalAcceleration, transform.InverseTransformDirection(acc), 1f - Mathf.Exp(-14f * dt));
            _lastVel = vel;
            Velocity = vel;
            float yaw = transform.eulerAngles.y;
            YawRate = Mathf.Lerp(YawRate, Mathf.DeltaAngle(_lastYaw, yaw) / dt, 1f - Mathf.Exp(-12f * dt));
            _lastYaw = yaw;

            // footsteps
            float planarSpeed = new Vector3(vel.x, 0, vel.z).magnitude;
            if (_cc.isGrounded && planarSpeed > 0.5f)
            {
                float stride = IsSprinting ? 1.45f : 1.15f;
                _stepAccum += planarSpeed * dt;
                StepPhase += planarSpeed * dt / stride * Mathf.PI;
                if (_stepAccum > stride)
                {
                    _stepAccum = 0;
                    Sfx.Play(SfxId.Step, transform.position, IsSprinting ? 0.55f : 0.35f, Random.Range(0.85f, 1.1f));
                }
            }
            if (!_wasGrounded && _cc.isGrounded) Sfx.Play(SfxId.Step, transform.position, 0.6f, 0.8f);
            _wasGrounded = _cc.isGrounded;
        }

        // Kick loose physics objects (tires!) when walking into them.
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Use actual entry speed so pushing against the same wall cannot repeat the kick.
            float impact = -Vector3.Dot(Velocity, hit.normal);
            if (Mathf.Abs(hit.normal.y) < .45f && impact > 3.6f && Time.time >= _nextImpact)
            {
                _nextImpact = Time.time + .45f;
                _planar = Vector3.ProjectOnPlane(_planar, hit.normal);
                _planar.y = 0f;
                if (_camera)
                {
                    _camera.AddKick(new Vector3(1.6f, 0, Vector3.Dot(hit.normal, transform.right)));
                    _camera.AddTrauma(.12f);
                }
            }
            var rb = hit.rigidbody;
            if (rb == null || rb.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return;
            Vector3 push = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);
            float speed = new Vector3(Velocity.x, 0, Velocity.z).magnitude;
            rb.AddForceAtPosition(push * Mathf.Clamp(speed, 0.5f, 6f) * 18f, hit.point, ForceMode.Force);
        }
    }
}
