using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Up to three tires carried flat in front of the player.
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
        public const int MaxTires = 3;

        [Header("Layout (camera space, metres)")]
        public Vector3 baseOffset = new Vector3(0f, -0.52f, 0.62f);   // legacy (obstacle probe length)
        [Tooltip("Base of the stack by tire count (1, 2, 3). One tire rides higher so it is seen; " +
                 "two sit low enough to see over; three block the view on purpose.")]
        public Vector3[] baseByCount = { new(0f, -0.42f, 0.66f), new(0f, -0.70f, 0.66f), new(0f, -0.74f, 0.63f) };
        public float tireThickness = 0.32f;
        public float singleTireLift = 0f;
        public float attachTime = 0.24f;

        [Header("Balance")]
        public float[] instability = { 0f, 0f, 2.2f, 5.2f };     // pendulum gain by count
        public float[] handHold = { 0f, 9f, 6.5f, 3.6f };        // stabilising stiffness by count
        public float damping = 2.4f;
        public float accelCoupling = 0.085f;
        public float turnCoupling = 0.0016f;
        public float sprintNoise = 1.4f;
        public float fallAngle = 0.55f;                          // radians at the top of the stack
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
        Vector3 _base, _baseVel;                       // the stack base springs between count layouts

        public Vector2 Lean;        // x: roll (+ right), y: pitch (+ forward)
        Vector2 _leanVel;
        float _noiseT;

        public int Count => _tires.Count;
        public IReadOnlyList<Tire> Tires => _tires;
        public Tire Top => _tires.Count > 0 ? _tires[^1] : null;
        /// <summary>0..1 how close to toppling (for the HUD gauge).</summary>
        public float Danger => Count < 2 ? 0f : Mathf.Clamp01(Lean.magnitude / fallAngle);
        public float SpeedMultiplier => Count switch { 0 => 1f, 1 => 0.94f, 2 => 0.86f, _ => 0.8f };
        public float ThrowPull { get; set; } // 0..1 wind-up for the throw pose

        public event System.Action<List<Tire>> Toppled;

        public void Add(Tire t, Vector3 incomingVelocity, bool pullFromCar = false)
        {
            t.SetCarried(transform);
            _tires.Add(t);
            _pos.Add(t.transform.position);
            _vel.Add(Vector3.zero);
            _rot.Add(t.transform.rotation);
            _angVel.Add(Vector3.zero);
            _attach.Add(pullFromCar ? -PullTime : incomingVelocity.sqrMagnitude > 1f ? attachTime * .6f : 0f);
            _fromPos.Add(t.transform.position - (pullFromCar ? t.transform.right * .19f : Vector3.zero));
            _fromRot.Add(t.transform.rotation);
            if (_tires.Count == 1) { _base = baseByCount[0]; _baseVel = Vector3.zero; }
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
            // flat tire: axle along the anchor's up. Our wheel mesh axle is local X.
            Quaternion flat = anchor.rotation * Quaternion.Euler(0, 0, 90f);
            Vector3 basePos = anchor.TransformPoint(_base + (Count == 1 ? Vector3.up * singleTireLift : Vector3.zero)
                                                    + Vector3.back * ThrowPull * 0.18f + Vector3.down * ThrowPull * 0.05f);
            float h = i * tireThickness;
            // lean rotates the stack around its base
            Quaternion leanRot = Quaternion.AngleAxis(-Lean.x * Mathf.Rad2Deg, anchor.forward) * Quaternion.AngleAxis(Lean.y * Mathf.Rad2Deg, anchor.right);
            Vector3 up = leanRot * anchor.up;
            rot = leanRot * flat;
            // upper tires also slide a little relative to the one below
            Vector3 slide = (anchor.right * Lean.x + anchor.forward * Lean.y) * (i * i * 0.05f);
            return basePos + up * h + slide;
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
                _noiseT += dt * (1.2f + speed * 0.6f);
                float noise = (motor.IsSprinting ? sprintNoise : 0.35f) * (0.25f + speed * 0.25f) * (n - 1);
                Vector2 rnd = new Vector2(Mathf.PerlinNoise(_noiseT, 3.1f) - 0.5f, Mathf.PerlinNoise(9.2f, _noiseT) - 0.5f) * noise;

                Vector2 a = Vector2.zero;
                a += Lean * instability[n];                     // gravity tips it further
                a -= Lean * handHold[n];                        // hands fight back (strong for 2)
                a -= _leanVel * damping;
                a -= new Vector2(acc.x, acc.z) * accelCoupling; // inertia: accelerate under it to recover
                a += new Vector2(motor.YawRate * speed * turnCoupling, 0f); // centrifugal on turns
                a += rnd;
                if (!motor.Grounded) a += new Vector2(0, -0.6f);
                _leanVel += a * dt;
                Lean += _leanVel * dt;

                if (Lean.magnitude > fallAngle) { Topple(); return; }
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
            if (Physics.SphereCast(anchor.position, 0.18f, anchor.forward, out var hit, baseOffset.z + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null && motor.Velocity.magnitude > 1.5f && Vector3.Dot(motor.Velocity, anchor.forward) > 1f)
            {
                _leanVel += new Vector2(Random.Range(-0.4f, 0.4f), -0.9f) * (n >= 2 ? 1f : 0.3f);
                Sfx.Play(SfxId.RubberThud, hit.point, 0.5f, 0.9f);
                playerCamera.AddKick(new Vector3(-2f, 0, Random.Range(-2f, 2f)));
            }

            // ---------------- base layout eases between 1 / 2 / 3 tire positions
            Vector3 baseTarget = baseByCount[Mathf.Clamp(Count, 1, 3) - 1];
            _baseVel += (-(_base - baseTarget) * 120f - _baseVel * 20f) * dt;
            _base += _baseVel * dt;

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
                    _pos[i] = p; _vel[i] = Vector3.zero; _rot[i] = q;
                    _tires[i].transform.SetPositionAndRotation(p, q);
                    continue;
                }
                Vector3 target = SlotPosition(i, out var trot);
                float freq = i == 0 ? 15f : i == 1 ? 10f : 8f;     // higher tires lag more
                float zeta = 0.62f;
                Vector3 x = _pos[i], v = _vel[i];
                float w = freq;
                v += (-(x - target) * w * w - v * 2f * zeta * w) * dt;
                x += v * dt;
                // never let the hands lose the tire completely
                Vector3 off = x - target;
                if (off.magnitude > 0.25f) x = target + off.normalized * 0.25f;
                // tires never sink into the one below
                if (i > 0)
                {
                    Vector3 up = _rot[i - 1] * Vector3.right;           // flat tire: axle (local X) points up
                    if (Vector3.Dot(up, Vector3.up) < 0) up = -up;
                    float gap = Vector3.Dot(x - _pos[i - 1], up);
                    float min = tireThickness * 0.97f;
                    if (gap < min) { x += up * (min - gap); float vn = Vector3.Dot(v, up); if (vn < 0) v -= up * vn; }
                }
                _pos[i] = x; _vel[i] = v;

                Quaternion r = Quaternion.Slerp(_rot[i], trot, 1f - Mathf.Exp(-(i == 0 ? 18f : 11f) * dt));
                _rot[i] = r;
                _tires[i].transform.SetPositionAndRotation(x, r);
            }
        }

        public void Topple()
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
            }
            Lean = Vector2.zero; _leanVel = Vector2.zero;
            if (fallen.Count == 0) return;
            Sfx.Play(SfxId.RubberThud, anchor.position + anchor.forward * 0.6f, 1f, 0.8f);
            playerCamera.AddTrauma(0.35f);
            Toppled?.Invoke(fallen);
        }

        public void Clear()
        {
            _tires.Clear(); _pos.Clear(); _vel.Clear(); _rot.Clear(); _angVel.Clear();
            _attach.Clear(); _fromPos.Clear(); _fromRot.Clear();
            Lean = Vector2.zero; _leanVel = Vector2.zero;
        }
    }
}
