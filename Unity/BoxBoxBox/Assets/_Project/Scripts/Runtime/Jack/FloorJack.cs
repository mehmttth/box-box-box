using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// Rolling floor jack. Both jacks in the garage use this same component.
    ///
    /// E on the jack grabs the handle; walking drags it on its rollers like a
    /// trailer (the body swings in behind with some lag). Near a car lifting
    /// point an alignment marker appears and the jack settles into place.
    /// Holding LMB pumps it up; when it is up, a click on LMB opens the valve
    /// and the axle comes down under its own weight. A lifted jack cannot be
    /// dragged.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FloorJack : MonoBehaviour, IInteractable
    {
        [Header("Parts")]
        public Rigidbody body;
        public Transform handle;
        public Transform liftArm;
        public Transform saddle;
        public Transform rollerL, rollerR;
        public Collider[] colliders;
        public Highlight highlight;

        [Header("Tuning")]
        public float maxLiftAngle = 47f;
        public float strokesToFull = 4f;
        public float strokeRate = 3.3f;        // pump strokes per second
        public float lowerTime = 0.85f;
        public float dockRange = 0.75f;
        public float snapRange = 0.24f;
        public float rollerRadius = 0.054f;

        [Header("Final alignment")]
        [Tooltip("Only while pushing towards an open lifting point. Set strength to zero for manual steering.")]
        [Range(0f, 1f)] public float assistStrength = 0.95f;
        [Range(0.25f, 1f)] public float assistRange = 0.78f;

        public float Lift01 { get; private set; }
        public bool IsGrabbed => Holder != null;
        public PlayerHands Holder { get; private set; }
        public JackPoint DockedAt { get; private set; }
        public bool Down => !Lowering && Lift01 <= 0f;
        public bool Locked => DockedAt != null || !Down;
        public bool Lowering { get; private set; }
        public Highlight Highlight => highlight;
        public Transform PromptAnchor => handle;

        /// <summary>World height of the saddle's top face (pushes the car).</summary>
        public float SaddleTopHeight => saddle.position.y + _saddleTopOffset;
        /// <summary>World point the hands hold (end of the handle).</summary>
        public Vector3 GripPoint => handle.TransformPoint(_gripLocal);
        public Vector3 GripRight => handle.right;

        Vector3 _gripLocal;
        float _saddleTopOffset;
        float _liftSign = 1f;
        Quaternion _liftArmRest, _handleRest;
        // Distal hinge in the imported LiftArm mesh. Its pin is 231 mm
        // from the chassis pivot, not at the exported Saddle child origin.
        static readonly Vector3 SaddlePin = new(0f, -0.020f, -0.231f);
        const float SaddleSeat = 0.012f;
        float _handleRestElev;              // elevation of the handle axis at rest (deg)
        float _handleElev;                  // current elevation (deg)
        Vector3 _handleAxisLocal;           // pivot->grip direction, handle local
        float _pumpPhase;                   // 0..1 per stroke
        bool _waitForTap;
        bool Pumping => _pressing && !Lowering && Lift01 < .995f && (!_waitForTap || _pressTime >= .2f);
        float _lowerFrom;
        float _lowerT;
        float _pressTime;
        bool _pressing;
        Vector3 _lastPos;
        float _rollAngle;
        float _dockBlend;
        Vector3 _dockFromPos; Quaternion _dockFromRot;
        AudioSource _rollLoop;
        Vector3 _prevVel;
        Collider[] _carColliders;
        bool _ignoringCar;
        float _armMax;                      // lift-arm angle at full travel for the current dock
        readonly JackPoint[] _points = new JackPoint[2];
        Vector3 _tetherPoint;
        JackPoint _clearing;      // ignore the old snap zone until the saddle is outside it

        /// <summary>Fixed point the holder is tethered to while the jack is locked (does not move with pumping).</summary>
        public Vector3 TetherPoint => _tetherPoint;

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            body.maxAngularVelocity = 6f;

            _liftArmRest = liftArm.localRotation;
            _armMax = maxLiftAngle;
            _handleRest = handle.localRotation;
            // The square frame snags on millimetre-high seams in the garage
            // mesh. Let two round axles carry the jack across them instead.
            if (TryGetComponent<BoxCollider>(out var frame))
            {
                float r = Mathf.Min(rollerRadius, frame.size.x * 0.5f);
                float gap = r * 0.75f;
                var size = frame.size;
                var center = frame.center;
                frame.size = new Vector3(size.x, size.y - gap, size.z);
                frame.center = new Vector3(center.x, (size.y + gap) * 0.5f, center.z);
                int first = colliders.Length;
                System.Array.Resize(ref colliders, first + 2);
                for (int i = 0; i < 2; i++)
                {
                    var axle = gameObject.AddComponent<CapsuleCollider>();
                    axle.direction = 0;
                    axle.radius = r;
                    axle.height = size.x;
                    axle.sharedMaterial = frame.sharedMaterial;
                    float z = center.z + (i == 0 ? -1f : 1f) * (size.z * 0.5f - r);
                    axle.center = new Vector3(center.x, r, z);
                    colliders[first + i] = axle;
                }
            }
            LevelSaddle();

            // Use the centre of the end ring, not one vertex on the side of the shaft.
            var mf = handle.GetComponent<MeshFilter>();
            _gripLocal = new Vector3(-0.029f, 0.764f, 0.422f);
            if (mf && mf.sharedMesh && mf.sharedMesh.isReadable)
            {
                var vertices = mf.sharedMesh.vertices;
                float far = 0;
                foreach (var v in vertices) far = Mathf.Max(far, v.magnitude);
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (var v in vertices)
                    if (v.magnitude >= far - 0.004f) { sum += v; n++; }
                if (n > 0) _gripLocal = sum / n;
            }
            _gripLocal *= 0.95f;
            _handleAxisLocal = _gripLocal.normalized;
            Vector3 axisRoot = transform.InverseTransformDirection(handle.TransformDirection(_handleAxisLocal));
            _handleRestElev = Mathf.Atan2(axisRoot.y, new Vector2(axisRoot.x, axisRoot.z).magnitude) * Mathf.Rad2Deg;
            _handleElev = _handleRestElev;

            var smf = saddle.GetComponent<MeshFilter>();
            _saddleTopOffset = smf ? smf.sharedMesh.bounds.max.y : 0.042f;

            float h0 = liftArm.TransformPoint(SaddlePin).y;
            liftArm.localRotation = _liftArmRest * Quaternion.Euler(20f, 0, 0);
            _liftSign = liftArm.TransformPoint(SaddlePin).y > h0 ? 1f : -1f;
            liftArm.localRotation = _liftArmRest;
            _lastPos = transform.position;
        }

        void Start()
        {
            if (Sfx.I) _rollLoop = Sfx.AttachLoop(gameObject, Sfx.I.RollLoop, 15f);
        }

        // ------------------------------------------------------------ interaction
        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (IsGrabbed) return Holder == hands ? new Prompt("E", "KRİKOYU BIRAK") : Prompt.None;
            if (!hands.HandsFree) return new Prompt("E", "ELLERİN DOLU", false);
            return new Prompt("E", "KRİKOYU TUT");
        }

        public void Interact(PlayerHands hands)
        {
            if (IsGrabbed) { if (Holder == hands) hands.ReleaseJack(); return; }
            if (hands.HandsFree) hands.GrabJack(this);
        }

        public void OnGrabbed(PlayerHands h)
        {
            Holder = h;
            _prevVel = body.isKinematic ? Vector3.zero : Flat3(body.linearVelocity);
            Sfx.Play(SfxId.MetalClank, GripPoint, .35f, 1.4f);
        }
        public void OnReleased() { Holder = null; _pressing = false; }

        /// <summary>LMB prompt while holding the handle.</summary>
        public Prompt UsePrompt
        {
            get
            {
                if (Lowering) return new Prompt("SOL TIK", "İNİYOR", false);
                if (Lift01 >= 0.995f) return new Prompt("SOL TIK", "İNDİR");
                if (DockedAt == null) return new Prompt("SOL TIK", "ARACIN ALTINA YERLEŞTİR", false);
                return new Prompt("SOL TIK", Lift01 > .005f && !_pressing
                    ? "TIKLA İNDİR · BASILI TUT KALDIR" : "BASILI TUT · KALDIR");
            }
        }

        /// <summary>Called by the holder every frame with the LMB state.</summary>
        public void TickUse(bool down, bool held, bool up, float dt)
        {
            if (Lowering) return;
            if (DockedAt == null && Lift01 <= 0.005f) { _pressing = false; return; }   // nothing to lift
            if (down)
            {
                if (Lift01 >= .995f) { StartLowering(); return; }
                _pressing = true;
                _pressTime = 0f;
                _waitForTap = Lift01 > .005f;
            }
            if (!_pressing) return;
            _pressTime += dt;
            if (up)
            {
                _pressing = false;
                if (_pressTime < 0.2f && Lift01 > 0.005f) StartLowering();
                return;
            }
            if (held && Pumping) Pump(dt);
        }

        // The check valve retains pressure on the return stroke. Integrate across
        // the phase wrap so a long frame cannot lose any of the previous stroke.
        static float Stroke(float phase) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.1f, .66f, phase));

        void Pump(float dt)
        {
            float before = _pumpPhase;
            float rate = strokeRate * Mathf.Lerp(1f, .88f, Lift01);
            float after = before + dt * rate;
            float complete = Mathf.Floor(after);
            _pumpPhase = after - complete;
            float gain = complete + Stroke(_pumpPhase) - Stroke(before);

            // Start the hydraulic squeeze once per stroke. The piston knock in the
            // clip is 170 ms later, when the handle reaches the bottom of its arc.
            if (Mathf.Floor(after - .1f) > Mathf.Floor(before - .1f))
                Sfx.PlayExact(SfxId.Pump, saddle.position, .47f + .18f * Lift01, rate * .17f / .56f);
            if (Holder && Mathf.Floor(after - .66f) > Mathf.Floor(before - .66f))
                Holder.Cam.AddKick(new Vector3(.08f, 0, 0));
            Lift01 = Mathf.Min(1f, Lift01 + gain / Mathf.Max(1f, strokesToFull));
            if (Lift01 >= .995f)
            {
                Lift01 = 1f;
                Sfx.Play(SfxId.Snap, saddle.position, .68f, .78f);
                _pumpPhase = 0f;
            }
        }

        void StartLowering()
        {
            _pressing = false;
            _pumpPhase = 0f;
            Lowering = true;
            _lowerFrom = Lift01;
            _lowerT = 0f;
            Sfx.PlayExact(SfxId.JackRelease, saddle.position, Mathf.Lerp(.35f, .83f, Lift01),
                Mathf.Lerp(1.4f, 1f, Lift01));
        }

        // ------------------------------------------------------------ simulation
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (Locked || (Holder == null))
            {
                // parked: let gravity/friction act, kill drift
                if (!body.isKinematic)
                {
                    Vector3 v = body.linearVelocity;
                    v.x *= 0.85f; v.z *= 0.85f;
                    body.linearVelocity = v;
                    body.angularVelocity *= 0.8f;
                }
                if (Holder == null || DockedAt == null) return;
            }

            if (Holder != null && !Locked)
            {
                // rigid two-hand hold: the handle only pitches, so the jack sits in
                // front of the player and points where they face; the angular
                // spring below makes the body swing in late on turns (weight).
                Vector3 g = Holder.JackAnchor;
                Vector3 pivot = handle.position;
                float elevRad = Mathf.Clamp(_handleElev, 5f, 80f) * Mathf.Deg2Rad;
                float reach = _gripLocal.magnitude * Mathf.Cos(elevRad);
                Vector3 toG = g - pivot; toG.y = 0;
                float dist = toG.magnitude;
                Vector3 dir = -Flat(Holder.transform.forward);
                JackPoint guide = null;
                float weight = 0f;
                if (assistStrength > 0f && Down && _car && _car.Phase == CarPhase.Stopped)
                {
                    foreach (var point in _points)
                    {
                        if (!CanPushInto(point)) continue;
                        float distance = Flat3(point.transform.position - saddle.position).magnitude;
                        if (distance >= assistRange) continue;
                        guide = point;
                        float near = Mathf.InverseLerp(assistRange, Mathf.Min(snapRange + 0.18f, assistRange * 0.6f), distance);
                        weight = assistStrength * Mathf.SmoothStep(0f, 1f, near);
                        dir = Vector3.Slerp(dir, -Flat(point.DockForward), weight);
                        break;
                    }
                }
                Vector3 targetPivot = g - dir * reach;
                Vector3 err = targetPivot - pivot; err.y = 0;

                Vector3 v = body.linearVelocity;
                Vector3 want = Vector3.ClampMagnitude(err * 9f, 5.5f);
                if (guide)
                {
                    // Steer the saddle onto the lifting axis through the existing
                    // velocity spring. Slow down near the socket to let yaw catch up.
                    Vector3 inward = Flat(guide.DockForward);
                    Vector3 toPoint = Flat3(guide.transform.position - saddle.position);
                    float along = Vector3.Dot(toPoint, inward);
                    Vector3 side = toPoint - inward * along;
                    float advance = Mathf.Clamp(Vector3.Dot(want, inward), 0.5f * GameInput.I.Move.y, 2.5f);
                    var guided = Vector3.ClampMagnitude(side * 7f, 1.55f) + inward * Mathf.Clamp(along * 5f, 0f, advance);
                    want = Vector3.Lerp(want, guided, weight);
                }
                // Build momentum on the move, keep the original quick final approach.
                float response = 1f - Mathf.Exp(-Mathf.Lerp(24f, 35f, weight) * dt);
                v.x = Mathf.Lerp(v.x, want.x, response);
                v.z = Mathf.Lerp(v.z, want.z, response);
                body.linearVelocity = v;

                // yaw: the handle side (+Z) faces the player
                float yawErr = Vector3.SignedAngle(Flat(transform.forward), dir, Vector3.up);
                Vector3 av = body.angularVelocity;
                av.y = Mathf.Lerp(av.y, Mathf.Clamp(yawErr * Mathf.Deg2Rad * 5.5f, -3.5f, 3.5f), 0.35f);
                body.angularVelocity = av;

                // weight transfer feel on sudden direction changes
                Vector3 dv = Vector3.ClampMagnitude(Flat3(v) - _prevVel, 1.3f);
                if (dv.sqrMagnitude > .09f)
                    Holder.Cam.AddKick(new Vector3(-dv.magnitude * .17f, 0, -Vector3.Dot(dv, Holder.transform.right) * .32f));
                _prevVel = Flat3(v);

                // too far (stuck behind something): let go
                if (dist > 1.6f) Holder.ReleaseJack();
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        void Update()
        {
            float dt = Time.deltaTime;

            if (Lowering)
            {
                // A partial lift empties sooner. Crack the valve before the loaded
                // part of the descent, then cushion the last part of the travel.
                float duration = Mathf.Max(.1f, lowerTime * Mathf.Lerp(.7f, 1f, _lowerFrom));
                _lowerT = Mathf.Min(1f, _lowerT + dt / duration);
                float flow = Mathf.InverseLerp(.055f, 1f, _lowerT);
                Lift01 = Mathf.SmoothStep(_lowerFrom, 0f, flow);
                if (_lowerT >= 1f)
                {
                    Lift01 = 0; Lowering = false;
                    Sfx.Play(SfxId.MetalClank, saddle.position, .24f, .69f);
                }
            }

            // lift arm + level saddle
            liftArm.localRotation = _liftArmRest * Quaternion.Euler(_liftSign * _armMax * Lift01, 0, 0);
            LevelSaddle();

            UpdateDocking(dt);
            UpdateHandle(dt);

            // rollers turn with distance travelled
            Vector3 delta = transform.position - _lastPos; _lastPos = transform.position;
            float along = Vector3.Dot(delta, transform.forward);
            _rollAngle += along / rollerRadius * Mathf.Rad2Deg;
            if (rollerL) rollerL.localRotation = Quaternion.Euler(-_rollAngle, 0, 0);
            if (rollerR) rollerR.localRotation = Quaternion.Euler(-_rollAngle, 0, 0);
            if (_rollLoop)
            {
                float sp = dt > 0 ? delta.magnitude / dt : 0;
                _rollLoop.volume = Mathf.Lerp(_rollLoop.volume, Mathf.Clamp01(sp * 0.45f), dt * 10f);
                _rollLoop.pitch = 0.8f + Mathf.Clamp01(sp * 0.3f) * 0.6f;
            }
        }

        void LevelSaddle()
        {
            saddle.SetPositionAndRotation(liftArm.TransformPoint(SaddlePin) + Vector3.up * SaddleSeat, transform.rotation);
        }

        void UpdateHandle(float dt)
        {
            float target;
            if (Holder != null)
            {
                Vector3 g = Holder.JackAnchor;
                Vector3 pivot = handle.position;
                Vector3 local = transform.InverseTransformPoint(g) - transform.InverseTransformPoint(pivot);
                target = Mathf.Atan2(local.y, Mathf.Max(0.05f, new Vector2(local.x, local.z).magnitude)) * Mathf.Rad2Deg;
                target = Mathf.Clamp(target, 8f, 78f);
                // pump strokes push the handle down and back up
                if (Pumping)
                {
                    float press = Stroke(_pumpPhase) - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.66f, 1f, _pumpPhase));
                    target -= press * Mathf.Lerp(22f, 19f, Lift01);
                }
            }
            else target = Mathf.Max(_handleRestElev, 35f);
            _handleElev = Mathf.Lerp(_handleElev, target, 1f - Mathf.Exp(-(Holder ? 22f : 3f) * dt));
            handle.localRotation = _handleRest * Quaternion.AngleAxis(-(_handleElev - _handleRestElev), HandleHingeLocal());
        }

        Vector3 HandleHingeLocal()
        {
            // hinge = jack's right axis, expressed in the handle's rest frame
            return Quaternion.Inverse(_handleRest) * (Quaternion.Inverse(handle.parent.rotation) * transform.right);
        }

        bool CanPushInto(JackPoint p)
        {
            if (!p || p.Docked || p == _clearing || !Holder || !GameInput.I || !Down || Time.timeScale <= 0f) return false;
            Vector2 input = GameInput.I.Move;
            if (input.y <= 0.15f || input.y < Mathf.Abs(input.x) * 0.75f) return false;
            Vector3 inward = Flat(p.DockForward);
            Vector3 toPoint = Flat3(p.transform.position - saddle.position);
            Vector3 wish = Holder.transform.forward * input.y + Holder.transform.right * input.x;
            return Vector3.Dot(wish, inward) > 0.1f &&
                   Vector3.Dot(Holder.transform.forward, inward) > 0.5f &&
                   Vector3.Dot(-Flat(transform.forward), inward) > 0.3f &&
                   Vector3.Dot(p.transform.position - Holder.transform.position, inward) > 0.35f &&
                   Vector3.Dot(toPoint, inward) >= -0.04f;
        }

        void UpdateDocking(float dt)
        {
            var car = FindCar();
            if (car == null) return;
            if (_clearing && Vector3.Distance(Flat3(saddle.position), Flat3(_clearing.transform.position)) > snapRange + 0.18f)
                _clearing = null;
            JackPoint best = null; float bestD = 99f;
            _points[0] = car.frontPoint; _points[1] = car.rearPoint;
            foreach (var p in _points)
            {
                if (p == null || (p.Docked != null && p.Docked != this)) continue;
                float d = Vector3.Distance(Flat3(saddle.position), Flat3(p.transform.position));
                if (d < bestD) { bestD = d; best = p; }
            }

            // collisions with the car body are ignored near a lifting point so
            // the low saddle can slide under the nose / rear structure
            bool near = best != null && bestD < 1.3f;
            SetIgnoreCar(car, near || DockedAt != null);

            if (DockedAt != null)
            {
                DockedAt.ShowMarker(IsGrabbed ? 0.9f : 0f, 1f);
                if (_dockBlend < 1f)
                {
                    _dockBlend = Mathf.Min(1f, _dockBlend + dt / 0.22f);
                    float e = 1f - (1f - _dockBlend) * (1f - _dockBlend);
                    GetDockPose(DockedAt, out var pos, out var rot);
                    transform.SetPositionAndRotation(Vector3.Lerp(_dockFromPos, pos, e), Quaternion.Slerp(_dockFromRot, rot, e));
                    if (_dockBlend >= 1f) Sfx.Play(SfxId.MetalClank, saddle.position, 0.6f, 1.05f);
                }
                else
                {
                    GetDockPose(DockedAt, out var pos, out var rot);
                    transform.SetPositionAndRotation(pos, rot);
                }
                // Pull intent works even at the motor tether limit. The handle also
                // moves while pumping, so its distance alone cannot signal a pull.
                if (IsGrabbed && Down && GameInput.I && Time.timeScale > 0f)
                {
                    Vector2 move = GameInput.I.Move;
                    Vector3 wish = Holder.transform.forward * move.y + Holder.transform.right * move.x;
                    if (Vector3.Dot(wish, -DockedAt.DockForward) > 0.2f) Undock();
                }
                return;
            }

            if (!IsGrabbed || best == null || best == _clearing || car.Phase != CarPhase.Stopped) return;
            float align = Vector3.Dot(Flat(-transform.forward), Flat(best.DockForward));
            if (bestD < dockRange && align > 0.3f)
            {
                float good = Mathf.Clamp01(1f - (bestD - snapRange) / (dockRange - snapRange));
                best.ShowMarker(0.9f, good * Mathf.Clamp01((align - 0.3f) / 0.5f));
                if (bestD < snapRange && align > 0.6f && CanPushInto(best)) Dock(best);
            }
        }

        void Dock(JackPoint p)
        {
            DockedAt = p;
            p.Docked = this;
            body.isKinematic = true;
            _dockBlend = 0;
            _dockFromPos = transform.position; _dockFromRot = transform.rotation;
            // full travel must lift this point by its clearance, whatever its height:
            // the rear lifting structure sits ~11 cm higher than the nose
            float want = p.contactHeight + p.liftClearance;
            _armMax = SolveArmAngle(want, out float reached);
            if (reached < want - 0.01f) Debug.LogWarning($"[BBB] {name}: {p.name} icin kaldirma yetersiz ({reached:0.000} < {want:0.000})");
            GetDockPose(p, out var dpos, out _);
            _tetherPoint = dpos + Flat(-p.DockForward) * 0.95f;
            Holder?.Cam.AddKick(new Vector3(0.3f, 0, 0));
        }

        /// <summary>Lift-arm angle whose saddle top reaches <paramref name="targetTop"/> (world y).</summary>
        float SolveArmAngle(float targetTop, out float reached)
        {
            Quaternion keep = liftArm.localRotation;
            float best = maxLiftAngle, bestErr = float.MaxValue, top = 0f; reached = 0f;
            for (float a = 0f; a <= 80f; a += 0.5f)
            {
                liftArm.localRotation = _liftArmRest * Quaternion.Euler(_liftSign * a, 0, 0);
                top = liftArm.TransformPoint(SaddlePin).y + SaddleSeat + _saddleTopOffset;
                float err = Mathf.Abs(top - targetTop);
                if (err < bestErr) { bestErr = err; best = a; reached = top; }
            }
            liftArm.localRotation = keep;
            return best;
        }

        void Undock()
        {
            if (!Down || !DockedAt) return;
            _clearing = DockedAt;
            _pressing = false;
            _pumpPhase = 0f;
            _armMax = maxLiftAngle;
            if (DockedAt) DockedAt.Docked = null;
            DockedAt = null;
            if (Holder) Holder.motor.TetherCenter = null;
            body.position = transform.position;
            body.rotation = transform.rotation;
            body.isKinematic = false;
            body.linearVelocity = _prevVel = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Sfx.Play(SfxId.MetalClank, saddle.position, 0.3f, 1.3f);
        }

        void GetDockPose(JackPoint p, out Vector3 pos, out Quaternion rot)
        {
            // jack forward (-Z local) points under the car along DockForward,
            // saddle centred under the point
            rot = Quaternion.LookRotation(-p.DockForward, Vector3.up);
            Vector3 saddleOffsetRoot = Quaternion.Inverse(transform.rotation) * (saddle.position - transform.position);
            Vector3 s = rot * saddleOffsetRoot; s.y = 0;
            pos = Flat3(p.transform.position) - s + Vector3.up * transform.position.y;
        }

        static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0, v.z);

        PitCar _car;
        PitCar FindCar()
        {
            if (_car == null) _car = FindAnyObjectByType<PitCar>();
            return _car;
        }

        void SetIgnoreCar(PitCar car, bool ignore)
        {
            if (ignore == _ignoringCar) return;
            _ignoringCar = ignore;
            _carColliders ??= car.GetComponentsInChildren<Collider>();
            foreach (var a in colliders)
                foreach (var b in _carColliders)
                    if (a && b && !b.isTrigger && !b.GetComponentInParent<PitWing>())
                        Physics.IgnoreCollision(a, b, ignore);
        }

        // Unity resets per-collider exceptions when an assembly is re-enabled.
        internal void RefreshWingCollision(Collider wing)
        {
            if (!_ignoringCar) return;
            foreach (var a in colliders) if (a) Physics.IgnoreCollision(a, wing);
        }

        /// <summary>Reset for a new round.</summary>
        public void ResetTo(Vector3 pos, Quaternion rot)
        {
            if (DockedAt) { DockedAt.Docked = null; DockedAt = null; }
            Lift01 = 0; Lowering = false; _pressing = false;
            _clearing = null; _pumpPhase = 0f; _prevVel = Vector3.zero;
            _armMax = maxLiftAngle;
            _handleElev = _handleRestElev;
            handle.localRotation = _handleRest;
            liftArm.localRotation = _liftArmRest;
            if (_rollLoop) _rollLoop.volume = 0f;
            body.isKinematic = false;
            transform.SetPositionAndRotation(pos, rot);
            body.position = pos; body.rotation = rot;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            _lastPos = pos;
            LevelSaddle();
        }
    }
}
