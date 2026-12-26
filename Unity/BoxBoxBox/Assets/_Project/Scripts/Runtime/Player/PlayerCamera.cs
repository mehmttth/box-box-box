using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Mouse look plus small, comfortable camera motion: head bob, strafe
    /// roll, landing dip and trauma shake. All offsets are kept subtle.
    /// </summary>
    public sealed class PlayerCamera : MonoBehaviour
    {
        public PlayerMotor motor;
        public Transform head;       // pitch pivot
        public Camera cam;           // child of head, receives offsets
        public float minPitch = -85f, maxPitch = 85f;
        public float baseFov = 72f;

        [Header("Comfort")]
        public float bobAmount = 0.022f;
        public float bobRoll = 0.35f;
        public float strafeRoll = 1.2f;
        public float shakeStrength = 1f;

        public float Pitch { get; private set; }
        public float LookScale { get; set; } = 1f;   // heavy loads slow turning a bit
        public float FovOffset { get; set; }
        public Vector3 GunFocus { get; set; }

        float _yaw;
        float _trauma;
        Vector3 _kick, _kickVel;
        float _dip, _dipVel;
        float _roll;
        float _bobWeight;

        void Start()
        {
            _yaw = motor.transform.eulerAngles.y;
            if (motor) motor.Landed += v => { _dipVel -= Mathf.Clamp(v * 0.06f, 0.1f, 0.6f); AddTrauma(Mathf.Clamp01((v - 6f) * 0.05f)); };
        }

        public void SetYawPitch(float yaw, float pitch)
        {
            _yaw = yaw;
            Pitch = pitch;
            _kick = _kickVel = Vector3.zero;
            _dip = _dipVel = _roll = _bobWeight = _trauma = 0f;
        }

        // Low pickups use the existing damped spring. The capsule and aim are unchanged.
        internal void DipForPickup(Vector3 point)
        {
            if (!motor.Grounded || motor.GunCrouch > 0f) return;
            float low = Mathf.InverseLerp(.82f, .18f, point.y - motor.transform.position.y);
            float posture = Mathf.InverseLerp(motor.crouchEye, motor.standEye, motor.EyeHeight);
            if (low > 0f) _dipVel = Mathf.Min(_dipVel, -1.55f * low * posture);
        }

        public void AddTrauma(float t) => _trauma = Mathf.Clamp01(_trauma + t * shakeStrength);

        /// <summary>Angular kick in degrees (x = pitch up negative), springs back.</summary>
        public void AddKick(Vector3 euler) => _kickVel = Vector3.ClampMagnitude(_kickVel + euler * 12f, 40f);

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector2 look = motor.Controls ? motor.Controls.Look * LookScale : Vector2.zero;
            if (Time.timeScale > 0f)
            {
                _yaw += look.x;
                Pitch = Mathf.Clamp(Pitch - look.y, minPitch, maxPitch);
            }
            motor.transform.rotation = Quaternion.Euler(0, _yaw, 0);
            motor.PositionHead();
            head.localRotation = Quaternion.Euler(Pitch, 0, 0);
            if (motor.GunCrouch > 0f)
            {
                // Aim the view without overwriting the player's yaw or pitch.
                Vector3 toNut = GunFocus - head.position;
                if (toNut.sqrMagnitude > 0.001f)
                    head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(toNut, Vector3.up), motor.GunCrouch);
            }

            // head bob, weighted by planar speed and grounded state
            Vector3 v = motor.Velocity; v.y = 0;
            float speed01 = Mathf.Clamp01(v.magnitude / motor.sprintSpeed);
            _bobWeight = Mathf.Lerp(_bobWeight, motor.Grounded ? speed01 : 0f, 1f - Mathf.Exp(-8f * dt));
            float ph = motor.StepPhase;
            Vector3 bob = new Vector3(Mathf.Cos(ph) * bobAmount * 0.6f, -Mathf.Abs(Mathf.Sin(ph)) * bobAmount, 0) * _bobWeight;
            float bobR = Mathf.Cos(ph) * bobRoll * _bobWeight;

            // strafe roll
            float side = Vector3.Dot(motor.Velocity, motor.transform.right) / motor.walkSpeed;
            _roll = Mathf.Lerp(_roll, -side * strafeRoll, 1f - Mathf.Exp(-6f * dt));

            // landing and pickup dip spring
            for (int i = 0; i < Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8); i++)
            {
                float hh = dt / Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
                _dipVel += (-_dip * 120f - _dipVel * 14f) * hh; _dip += _dipVel * hh;
            }

            // kick spring (sub-stepped: same feel at any frame rate), capped to a few degrees
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8); float h = dt / n;
            for (int i = 0; i < n; i++) { _kickVel += (-_kick * 160f - _kickVel * 18f) * h; _kick += _kickVel * h; }
            _kick = Vector3.ClampMagnitude(_kick, 3f);

            // trauma shake (perlin, squared falloff)
            _trauma = Mathf.Max(0, _trauma - dt * 1.6f);
            float s = _trauma * _trauma;
            float tt = Time.time * 24f;
            Vector3 shake = new Vector3(
                (Mathf.PerlinNoise(tt, 1.3f) - 0.5f) * 2.2f,
                (Mathf.PerlinNoise(4.1f, tt) - 0.5f) * 2.2f,
                (Mathf.PerlinNoise(tt, 7.7f) - 0.5f) * 1.6f) * s;

            // A downward glance should still move the eye vertically, never into the part.
            cam.transform.localPosition = bob + head.InverseTransformDirection(Vector3.up * _dip);
            cam.transform.localRotation = Quaternion.Euler(_kick.x + shake.x, _kick.y + shake.y, _roll + bobR + _kick.z + shake.z);
            float targetFov = baseFov + FovOffset + (motor.IsSprinting ? 4f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-6f * dt));
        }
    }
}
