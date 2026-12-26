using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Up to two tires carried flat in front of the player.
    ///
    /// Balance is an inverted pendulum per axis. More tires make it more
    /// unstable; sprinting, turning, sudden stops and hits push it over.
    /// The player corrects by moving under the lean: leaning right -> step
    /// right (D), leaning left -> step left (A), leaning forward -> walk on.
    /// Each tire also follows its slot through its own spring, so the stack
    /// wobbles with independent, heavy-feeling lag.
    /// </summary>
    public sealed class TireStack : MonoBehaviour
    {
        public const int MaxTires = 2;

        [Header("Layout (camera space, metres)")]
        public Vector3 baseOffset = new Vector3(0f, -0.52f, 0.62f);   // legacy (obstacle probe length)
        [Tooltip("Base for one or two tires. The second tire rises into the centre of the view.")]
        public Vector3[] baseByCount = { new(0f, -0.42f, 0.66f), new(0f, -0.42f, 0.63f) };
        public float tireThickness = 0.32f;
        public float singleTireLift = 0f;
        public float attachTime = 0.24f;

        [Header("Balance")]
        public float[] instability = { 0f, 0f, 2.2f };     // pendulum gain by count
        public float[] handHold = { 0f, 9f, 6.5f };        // stabilising stiffness by count
        public float damping = 2.4f;
        public float accelCoupling = 0.085f;
        public float turnCoupling = 0.0016f;
        public float sprintNoise = 1.4f;
        public float fallAngle = 0.55f;                          // radians at the top of the stack
        [Range(0f, 1f)] public float speedInfluence = .2f;
        public float playerCorrection = 0.05f;

        public PlayerMotor motor;
        public PlayerCamera playerCamera;
        public Transform anchor; // usually the camera

        readonly List<Tire> _tires = new();
        readonly List<Vector3> _pos = new();
        readonly List<Vector3> _vel = new();
        readonly List<Quaternion> _rot = new();
        readonly List<Vector3> _angVel = new();
        const float PullTime = .08f;
        readonly List<float> _attach = new();          // seconds, negative during extraction from a hub
        readonly List<Vector3> _fromPos = new();
        readonly List<Quaternion> _fromRot = new();

        public Vector2 Lean;        // x: roll (+ right), y: pitch (+ forward)
        Vector2 _leanVel;
        float _noiseT, _nextImpact;

        public int Count => _tires.Count;
        public IReadOnlyList<Tire> Tires => _tires;
        public Tire Top => _tires.Count > 0 ? _tires[^1] : null;
        /// <summary>0..1 how close to toppling (for the HUD gauge).</summary>
        public float Danger => Count < 2 ? 0f : Mathf.Clamp01(Lean.magnitude / fallAngle);
        public float SpeedMultiplier => Count switch { 0 => 1f, 1 => 0.94f, _ => 0.86f };
        public float ThrowPull { get; set; } // 0..1 wind-up for the throw pose

        public event System.Action<List<Tire>> Toppled;

        public void Add(Tire t, Vector3 incomingVelocity, bool pullFromCar = false)
        {
            if (Count >= MaxTires) return;
            t.SetCarried(transform);
            _tires.Add(t);
            _pos.Add(t.transform.position);
            _vel.Add(Vector3.zero);
            _rot.Add(t.transform.rotation);
            _angVel.Add(Vector3.zero);
            _attach.Add(pullFromCar ? -PullTime : incomingVelocity.sqrMagnitude > 1f ? attachTime * .6f : 0f);
            _fromPos.Add(t.transform.position - (pullFromCar ? t.transform.right * .19f : Vector3.zero));
            _fromRot.Add(t.transform.rotation);
            // a caught tire hits the stack: shove the balance
            Vector3 local = anchor.InverseTransformDirection(incomingVelocity);
            _leanVel += new Vector2(local.x, local.z) * 0.12f;
        }

        public Tire RemoveTop()
        {
            if (Count == 0) return null;
            int i = Count - 1;
            var t = _tires[i];
            _tires.RemoveAt(i); _pos.RemoveAt(i); _vel.RemoveAt(i); _rot.RemoveAt(i); _angVel.RemoveAt(i);
            _attach.RemoveAt(i); _fromPos.RemoveAt(i); _fromRot.RemoveAt(i);
            if (Count < 2) { Lean *= 0.3f; _leanVel *= 0.3f; }
            return t;
        }

        /// <summary>Velocity of a carried tire (for drops and throws).</summary>
        public Vector3 VelocityOf(int i) => _vel[i];

        public void Impulse(Vector2 lean) => _leanVel += lean;

        Vector3 SlotPosition(int i, out Quaternion rot)
        {
            if (i == 0)
            {
                // The bottom tire's spring eases the small depth change when
                // taking or removing the second one.
                var offset = baseByCount[Count - 1] + (Count == 1 ? Vector3.up * singleTireLift : Vector3.zero)
                    + Vector3.back * ThrowPull * .18f + Vector3.down * ThrowPull * .05f;
                var lean = Quaternion.AngleAxis(-Lean.x * Mathf.Rad2Deg, anchor.forward)
                    * Quaternion.AngleAxis(Lean.y * Mathf.Rad2Deg, anchor.right);
                rot = lean * anchor.rotation * Quaternion.Euler(0, 0, 90f);
                return anchor.TransformPoint(offset);
            }

            // The upper tire follows the actual moving face below it.
            rot = _rot[0];
            Vector3 up = rot * Vector3.right;
            Vector3 slide = (anchor.right * Lean.x + anchor.forward * Lean.y) * Mathf.Lerp(.05f, .32f, Danger * Danger);
            return _pos[0] + up * tireThickness + Vector3.ProjectOnPlane(slide, up);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Count == 0) return;
            int n = Mathf.Min(Count, MaxTires);

            // ---------------- balance dynamics
            if (n >= 2)
            {
                Vector3 acc = motor.LocalAcceleration;
                Vector3 vel = motor.transform.InverseTransformDirection(motor.Velocity);
                float speed = new Vector2(vel.x, vel.z).magnitude;
                float fullSpeed = Mathf.Max(.01f, motor.sprintSpeed * SpeedMultiplier);
                float pace = Mathf.Clamp01(speed / fullSpeed);
                // Only the pair can topple. Speed accounts for the last fifth of the
                // disturbance, so a slow, sharp turn can still slide the upper tire.
                float gain = Mathf.Lerp(1f - speedInfluence, 1f, pace);
                _noiseT += dt * 2f;
                var noise = new Vector2(Mathf.PerlinNoise(_noiseT, 3.1f) - .5f, Mathf.PerlinNoise(9.2f, _noiseT) - .5f);
                Vector2 acceleration = Vector2.ClampMagnitude(new Vector2(acc.x, acc.z), 24f);
                Vector2 a = Lean * (instability[n] - handHold[n]) - _leanVel * damping;
                // A right turn leaves the load behind on the left. A small step
                // under the lean or slowing to a stop helps arrest that motion.
                float yaw = Mathf.Clamp(motor.YawRate, -850f, 850f);
                Vector2 inertia = -acceleration * accelCoupling - Vector2.right * (yaw * turnCoupling * fullSpeed * 1.65f);
                a += gain * (inertia + noise * (sprintNoise * .35f));
                float catchUp = Mathf.Max(0f, Vector2.Dot(acceleration, Lean.normalized));
                a -= Lean.normalized * (catchUp * playerCorrection);
                if (speed < .8f && acceleration.sqrMagnitude < 4f)
                    a -= Lean * 7f + _leanVel * 2f;
                if (!motor.Grounded) a += new Vector2(0, -.6f);
                _leanVel += a * dt;
                Lean += _leanVel * dt;

                if (Lean.magnitude > fallAngle) { Topple(onlyTop: true); return; }
            }
            else
            {
                // single tire: purely cosmetic sway, always recovers
                Vector3 acc = motor.LocalAcceleration;
                Vector2 a = -Lean * 40f - _leanVel * 9f - new Vector2(acc.x, acc.z) * 0.02f;
                _leanVel += a * dt;
                Lean += _leanVel * dt;
            }

            // ---------------- obstacles in front of the stack push it back
            if (Time.time >= _nextImpact && Physics.SphereCast(anchor.position, 0.18f, anchor.forward, out var hit, baseOffset.z + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null && motor.Velocity.magnitude > 1.5f && Vector3.Dot(motor.Velocity, anchor.forward) > 1f)
            {
                _nextImpact = Time.time + .35f;
                _leanVel += new Vector2(Random.Range(-0.4f, 0.4f), -0.9f) * (n >= 2 ? 1f : 0.3f);
                Sfx.Play(SfxId.RubberThud, hit.point, 0.5f, 0.9f);
                playerCamera.AddKick(new Vector3(-2f, 0, Random.Range(-2f, 2f)));
            }

            // ---------------- each tire springs to its slot
            for (int i = 0; i < Count; i++)
            {
                if (_attach[i] < attachTime)
                {
                    _attach[i] = Mathf.Min(attachTime, _attach[i] + dt);
                    if (_attach[i] < 0f)
                    {
                        // Clear the hub along the axle before turning the wheel flat.
                        float pull = Mathf.SmoothStep(0f, 1f, 1f + _attach[i] / PullTime);
                        var extracted = Vector3.Lerp(_pos[i], _fromPos[i], pull);
                        _tires[i].transform.SetPositionAndRotation(extracted, _fromRot[i]);
                        continue;
                    }
                    float u = _attach[i] / attachTime, e = 1f - (1f - u) * (1f - u) * (1f - u);
                    Vector3 tgt = SlotPosition(i, out var tr0);
                    Vector3 p = Vector3.Lerp(_fromPos[i], tgt, e) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.08f;
                    Quaternion q = Quaternion.Slerp(_fromRot[i], tr0, e);
                    if (i > 0)
                    {
                        // Raise and flatten an incoming tire before sliding it
                        // across the stack, then settle it onto the moving rim.
                        var up = tr0 * Vector3.right;
                        float lift = Mathf.SmoothStep(0f, 1f, u / .48f);
                        float slide = Mathf.SmoothStep(0f, 1f, (u - .32f) / .68f);
                        float rise = Mathf.Max(0f, Vector3.Dot(tgt - _fromPos[i], up));
                        p = Vector3.Lerp(_fromPos[i], tgt, slide)
                            + up * (rise * (lift - slide) + Mathf.Sin(u * Mathf.PI) * .12f);
                        q = Quaternion.Slerp(_fromRot[i], tr0, lift);
                    }
                    _pos[i] = p; _vel[i] = Vector3.zero; _rot[i] = q;
                    _tires[i].transform.SetPositionAndRotation(p, q);
                    continue;
                }
                Vector3 target = SlotPosition(i, out var trot);
                float freq = i == 0 ? 15f : 10f;     // higher tires lag more
                float zeta = 0.62f;
                Vector3 x = _pos[i], v = _vel[i];
                float w = freq;
                // Damp the carried tire mostly against the walking body. Against the
                // world it trails the camera and sinks below the view on the move.
                Vector3 carry = i == 0 ? motor.Velocity * .75f : Vector3.zero;
                v += (-(x - target) * w * w - (v - carry) * 2f * zeta * w) * dt;
                x += v * dt;
                Quaternion r;
                if (i == 0)
                {
                    x = target + Vector3.ClampMagnitude(x - target, .25f);
                    r = Quaternion.Slerp(_rot[i], trot, 1f - Mathf.Exp(-18f * dt));
                }
                else
                {
                    // Allow inertial slip along the tread, never a gap along
                    // its axle. Share the lower tire's motion along that axle.
                    Vector3 up = trot * Vector3.right;
                    Vector3 slip = Vector3.ProjectOnPlane(x - target, up);
                    x = target + Vector3.ClampMagnitude(slip, .045f);
                    v += up * Vector3.Dot(_vel[i - 1] - v, up);
                    r = trot;
                }
                _pos[i] = x; _vel[i] = v;

                _rot[i] = r;
                _tires[i].transform.SetPositionAndRotation(x, r);
            }
        }

        public void Topple() => Topple(onlyTop: false);

        void Topple(bool onlyTop)
        {
            var fallen = new List<Tire>(Count);
            Vector3 leanDir = (anchor.right * Lean.x + anchor.forward * Lean.y).normalized;
            for (int i = Count - 1; i >= 0; i--)
            {
                var t = _tires[i];
                if (!t.TryPrepareRelease(motor.transform, false)) break;
                Vector3 v = motor.Velocity + _vel[i] + leanDir * (1.2f + i * 1.1f) + Vector3.up * (0.6f + i * 0.4f);
                Vector3 spin = Random.insideUnitSphere * 7f;
                fallen.Add(RemoveTop());
                t.SetFree(v, spin);
                if (onlyTop) break;
            }
            Lean = Vector2.zero; _leanVel = Vector2.zero;
            if (fallen.Count == 0) return;
            Sfx.Play(SfxId.RubberThud, anchor.position + anchor.forward * 0.6f, 1f, 0.8f);
            playerCamera.AddTrauma(0.35f);
            if (onlyTop && PitStopSession.I) PitStopSession.I.Feedback("ÜST LASTİK KAYDI");
            Toppled?.Invoke(fallen);
        }

        public void Clear()
        {
            _noiseT = _nextImpact = 0f;
            _tires.Clear(); _pos.Clear(); _vel.Clear(); _rot.Clear(); _angVel.Clear();
            _attach.Clear(); _fromPos.Clear(); _fromRot.Clear();
            Lean = Vector2.zero; _leanVel = Vector2.zero;
        }
    }
}
