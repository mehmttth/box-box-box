using UnityEngine;

namespace BoxBoxBox
{
    // The nozzle is local +Z. Input and grip ownership stay with PlayerHands.
    [DefaultExecutionOrder(160)]
    public sealed class PressureTool : MonoBehaviour, IInteractable
    {
        public bool IsFoam { get; private set; }
        public bool Spraying { get; private set; }
        public Highlight Highlight { get; private set; }
        public Transform PromptAnchor => transform;
        public Prompt UsePrompt => Tangled ? new Prompt("SOL TIK", "HORTUM DOLAŞTI", false)
            : new Prompt("SOL TIK", IsFoam ? "BASILI TUT · KÖPÜK SIK" : "BASILI TUT · HAVA ÜFLE");

        const float Range = 5f;
        PlayerHands _owner;
        Transform _eye;
        BoxCollider _pickup;
        Vector3 _home, _start;
        Quaternion _rotation, _startRotation;
        ParticleSystem _stream, _splash;
        float _lift, _kick, _nextClean;
        readonly RaycastHit[] _hits = new RaycastHit[24];

        internal void Mount(bool foam, ParticleSystem stream, ParticleSystem splash)
        {
            IsFoam = foam;
            _stream = stream;
            _splash = splash;
            _home = transform.localPosition;
            _rotation = transform.localRotation;
            Highlight = gameObject.AddComponent<Highlight>();
            _pickup = gameObject.AddComponent<BoxCollider>();
            _pickup.center = foam ? new Vector3(.05f, -.17f, .04f) : new Vector3(0f, -.045f, .06f);
            _pickup.size = foam ? new Vector3(.31f, .49f, .38f) : new Vector3(.18f, .26f, .41f);
            _pickup.isTrigger = true;
        }

        public Prompt GetInteractPrompt(PlayerHands hands) => !hands.HandsFree || _owner
            ? Prompt.None : new Prompt("E", PitLayout.Label(IsFoam ? MechanicAction.TakeFoam : MechanicAction.TakeAir));

        public void Interact(PlayerHands hands)
        {
            if (hands.HandsFree && !_owner) hands.TakePressure(this);
        }

        internal void PickUp(PlayerHands hands)
        {
            _owner = hands;
            _eye = hands.cam.cam.transform;
            _pickup.enabled = false;
            Highlight.Set(false);
            _start = _eye.InverseTransformPoint(transform.position);
            _startRotation = Quaternion.Inverse(_eye.rotation) * transform.rotation;
            Untangle();
            _lift = _kick = _nextClean = 0f;
        }

        internal void ReturnToStand()
        {
            if (_owner) _owner.motor.PressureRecoil = Vector3.zero;
            _owner = null;
            Spraying = false;
            _pickup.enabled = true;
            transform.SetLocalPositionAndRotation(_home, _rotation);
        }

        internal void GetGrips(out Vector3 left, out Vector3 leftNormal, out Vector3 right, out Vector3 rightNormal)
        {
            left = transform.TransformPoint(IsFoam ? new(-.098f, -.032f, .075f) : new Vector3(-.029f, -.037f, .094f));
            right = transform.TransformPoint(IsFoam ? new(.14f, 0, -.043f) : new Vector3(.034f, -.081f, -.048f));
            leftNormal = (transform.up + transform.right * .48f).normalized;
            rightNormal = -transform.right;
        }

        float continuous, tangledUntil;
        internal bool Tangled => Time.time < tangledUntil;
        internal void Untangle() { continuous = tangledUntil = 0; }

        internal void Tick(bool held, float dt)
        {
            _lift = Mathf.Min(1f, _lift + dt / .26f);
            bool duo = PitStopSession.I && PitStopSession.I.Guest;
            if (!duo) Untangle();
            bool firing = held && _lift >= 1f && !Tangled;
            continuous = firing && duo ? continuous + dt : 0;
            if (continuous > 4f)
            {
                tangledUntil = Time.time + 2f;
                continuous = 0;
                firing = false;
                PitStopSession.I.Feedback("HORTUM DOLAŞTI");
            }
            if (firing && !Spraying)
            {
                _owner.cam.AddKick(new Vector3(IsFoam ? -1.65f : -.7f, 0f, .25f));
                _kick = 1f;
            }
            Spraying = firing;
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 5.5f);
            float thrust = firing ? (IsFoam ? .82f : .15f) + _kick * (IsFoam ? 1.4f : .52f) : 0f;
            var motor = _owner.motor;
            motor.PressureRecoil = Vector3.Lerp(motor.PressureRecoil, -motor.transform.forward * thrust, 1f - Mathf.Exp(-23f * dt));
            if (!firing && motor.PressureRecoil.sqrMagnitude < .0001f) motor.PressureRecoil = Vector3.zero;
        }

        void LateUpdate()
        {
            if (!_owner || Time.deltaTime <= 0f) return;
            float t = Mathf.SmoothStep(0, 1, _lift);
            Vector3 hold = IsFoam ? new(.055f, -.16f, .425f) : new Vector3(.106f, -.167f, .43f);
            hold.z -= .038f * _kick;
            hold.y += Spraying ? .003f * Mathf.Sin(53f * Time.time) : 0f;
            var aim = Quaternion.Euler(-7f - 4f * _kick, IsFoam ? 1f : -5f, 0f);
            transform.SetPositionAndRotation(_eye.TransformPoint(Vector3.Lerp(_start, hold, t)),
                _eye.rotation * Quaternion.Slerp(_startRotation, aim, t));
            if (!Spraying) return;

            // Use the reticle for gameplay but draw the jet from the actual muzzle.
            var partner = Teammate.Aim(_owner,_eye.position,_eye.forward,Range);
            if (partner) partner.Spray(_eye.forward,IsFoam);
            bool hit = Physics.Raycast(_eye.position, _eye.forward, out var contact, Range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 end = hit ? contact.point : _eye.position + _eye.forward * Range;
            Vector3 muzzle = transform.TransformPoint(IsFoam ? new(-.084f, 0, .24f) : new Vector3(0, 0, .255f));
            if (Vector3.Dot(end - muzzle, _eye.forward) > .04f)
            {
                _stream.transform.SetPositionAndRotation(muzzle, Quaternion.LookRotation(end - muzzle));
                var main = _stream.main;
                main.startLifetime = (end - muzzle).magnitude / main.startSpeed.constant;
                Emit(_stream, IsFoam ? 125 : 65, ref _jetCount);
            }
            if (!hit || !IsFoam) return;
            _splash.transform.SetPositionAndRotation(end + contact.normal * .025f, Quaternion.LookRotation(contact.normal));
            Emit(_splash, 46, ref _splashCount);
            if (Time.time >= _nextClean)
            {
                OilSpill.CleanAt(end);
                _nextClean = Time.time + .08f;
            }
        }

        float _jetCount, _splashCount;
        static void Emit(ParticleSystem particles, int rate, ref float count)
        {
            count += rate * Time.deltaTime;
            int amount = (int)count;
            if (amount > 0) particles.Emit(amount);
            count -= amount;
        }

        void FixedUpdate()
        {
            if (!Spraying || IsFoam) return;
            // A forgiving jet width, but a solid surface between the eye and the
            // target blocks the push. Only one impulse per body per physics step.
            Vector3 origin = _eye.position, aim = _eye.forward;
            int count = Physics.SphereCastNonAlloc(origin, .22f, aim, _hits, Range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                var body = _hits[i].rigidbody;
                if (!body || body.isKinematic || body.mass > 3.5f) continue;
                int j = 0;
                while (j < i && _hits[j].rigidbody != body) ++j;
                if (j < i) continue;
                var center = body.worldCenterOfMass;
                if (Physics.Linecast(origin, center, out var wall, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && wall.rigidbody != body) continue;
                var forward = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
                float force = Mathf.Lerp(36f, 11f, _hits[i].distance / Range);
                body.AddForceAtPosition((forward + Vector3.up * .32f) * force, center + Vector3.up * .065f);
            }
        }
    }
}
