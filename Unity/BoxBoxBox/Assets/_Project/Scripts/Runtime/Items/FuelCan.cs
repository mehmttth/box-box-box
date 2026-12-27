using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>One portable can and the matching coupling on the second car.</summary>
    public sealed class FuelCan : MonoBehaviour, IInteractable
    {
        public Highlight Highlight { get; private set; }
        public Transform PromptAnchor => transform;
        public Transform Inlet { get; private set; }
        public float Level { get; private set; }
        public bool Full => Level >= 1f;
        public bool Connected => _coupling > 0f;
        public bool Filling => _coupling >= 1f && !Full;
        public bool OnTarget { get; private set; }
        internal float PourWeight => Mathf.SmoothStep(0f, 1f, _coupling);
        internal bool Lowering => _lower < 1f;
        internal bool CanThrow => !_box.enabled && _pickup >= 1f && !Connected && !Lowering;

        const float FillSeconds = 3.2f;
        static readonly Vector3 Tip = new(-.335f, .485f, 0);
        static readonly Quaternion Pour = Quaternion.Euler(0, 140f, 56f);
        PitCar _car;
        BoxCollider _box;
        Rigidbody _body;
        float _coupling, _pickup, _nextFlow, _pull, _lastImpact;
        float _lower = 1f;
        Vector3 _from, _floor;
        Quaternion _fromRotation, _floorRotation;

        internal static FuelCan Install(PitCar car)
        {
            var kit = Resources.Load<GameObject>("FuelKit");
            var body = car.chassis.Find("Body");
            if (!kit || !body)
            {
                Debug.LogError("[BBB] Yakıt bidonu modeli bulunamadı.");
                return null;
            }

            // Keep the imported geometry on the same URP shader as the car.
            var paint = body.GetComponent<MeshRenderer>().sharedMaterial;
            MeshRenderer MakePart(string name)
            {
                var source = kit.transform.Find(name);
                var part = new GameObject(name);
                part.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var renderer = part.AddComponent<MeshRenderer>();
                var slots = source.GetComponent<MeshRenderer>().sharedMaterials;
                renderer.sharedMaterials = slots;
                var block = new MaterialPropertyBlock();
                for (int i = 0; i < slots.Length; i++)
                {
                    var color = slots[i].name switch
                    {
                        "Red" => new Color(.93f, .095f, .055f),
                        "Gold" => new Color(1f, .72f, .04f),
                        "Ivory" => new Color(1f, .97f, .86f),
                        "Metal" => new Color(.64f, .70f, .78f),
                        _ => new Color(.075f, .09f, .13f)
                    };
                    slots[i] = paint;
                    block.SetColor("_BaseColor", color);
                    renderer.SetPropertyBlock(block, i);
                }
                renderer.sharedMaterials = slots;
                return renderer;
            }

            var model = MakePart("FuelCan");
            var can = model.gameObject.AddComponent<FuelCan>();
            can._car = car;
            can._box = model.gameObject.AddComponent<BoxCollider>();
            var bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            can._box.center = bounds.center;
            can._box.size = bounds.size;
            can._body = model.gameObject.AddComponent<Rigidbody>();
            can._body.mass = 8f;
            can._body.angularDamping = .45f;
            can._body.maxDepenetrationVelocity = 3f;
            can._body.isKinematic = true;
            can.Highlight = model.gameObject.AddComponent<Highlight>();
            can.Highlight.renderers = new Renderer[] { model };

            can.Inlet = MakePart("FuelPort").transform;
            can.Inlet.SetParent(car.chassis, false);
            can.Inlet.SetLocalPositionAndRotation(new Vector3(-.655f, .573f, -.54f),
                Quaternion.LookRotation(Pour * Vector3.right, Vector3.up));
            can.ResetCan();
            return can;
        }

        internal void ResetCan()
        {
            Inlet.gameObject.SetActive(false);
            Level = _coupling = _nextFlow = _pull = _pickup = 0f;
            OnTarget = false;
            PutDown(new Vector3(2.8f, .008f, -3.6f), Quaternion.Euler(0, 155f, 0));
        }

        internal void SetLevel(int percent, bool show)
        {
            Level = Mathf.Clamp01(percent / 100f);
            Inlet.gameObject.SetActive(show);
        }

        internal void ShowInlet() => Inlet.gameObject.SetActive(true);

        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (!_box.enabled || !hands.HandsFree) return Prompt.None;
            return new Prompt("E", Full ? "BİDONU AL" : "YAKIT BİDONUNU AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (GetInteractPrompt(hands).enabled) hands.TakeFuel(this);
        }

        void StopFlight()
        {
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.isKinematic = true;
        }

        internal void PickUp(Transform camera)
        {
            StopFlight();
            _pull = 0f;
            _box.enabled = false;
            Highlight.Set(false);
            transform.SetParent(camera, true);
            _from = transform.localPosition;
            _fromRotation = transform.localRotation;
            _pickup = 0f;
            Sfx.Play(SfxId.Snap, transform.position, .32f);
        }

        bool Aiming(Transform camera)
        {
            if (!_car.NeedsFuel || _car.Phase != CarPhase.Stopped || Full) return false;
            var to = Inlet.position - camera.position;
            float depth = Vector3.Dot(to, camera.forward);
            if (depth <= 0f || to.sqrMagnitude > 1.85f * 1.85f || Vector3.Dot(to, _car.chassis.right) < .25f)
                return false;
            float radius = Connected ? .35f : .25f;
            return (to - camera.forward * depth).sqrMagnitude < radius * radius &&
                !Physics.Linecast(camera.position, Inlet.position + Inlet.forward * .025f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal void Tick(Transform camera, bool held, float dt)
        {
            OnTarget = Aiming(camera);
            bool connect = held && OnTarget && _pickup >= 1f;
            float previous = _coupling;
            _coupling = Mathf.MoveTowards(_coupling, connect ? 1f : 0f, dt / .27f);
            if (previous >= 1f && !connect && !Full) Sfx.Play(SfxId.FuelStop, Inlet.position, .42f);
            if (!Filling || !connect) return;
            if (previous < 1f)
            {
                Sfx.Play(SfxId.FuelCouple, Inlet.position, .45f);
                _nextFlow = 0f;
            }
            _nextFlow -= dt;
            if (_nextFlow <= 0f)
            {
                Sfx.Play(SfxId.FuelFlow, Inlet.position, .4f, .9f + .2f * Level);
                _nextFlow = .34f;
            }
            Level = Mathf.Min(1f, Level + dt / FillSeconds);
            if (Full)
            {
                Sfx.Play(SfxId.FuelStop, Inlet.position, .42f);
                PitStopSession.I.Say("DEPO DOLDU");
                Sfx.Play2D(SfxId.UiTick, .55f, 1.24f);
            }
        }

        internal void Pose(Transform camera, float bob, float dt, float charge)
        {
            _pickup = Mathf.Min(1f, _pickup + dt / .24f);
            float t = Mathf.SmoothStep(0f, 1f, _pickup);
            _pull = Mathf.MoveTowards(_pull, charge, dt * 6f);
            var carry = new Vector3(.16f, -.47f + bob, .67f) + new Vector3(.035f, -.032f, -.1f) * _pull;
            var p = Vector3.Lerp(_from, carry, t);
            var r = Quaternion.Slerp(_fromRotation, Quaternion.Euler(-8f * _pull, 8f, 14f + 6f * _pull), t);
            if (Connected)
            {
                // Guide the nozzle up to the port, then insert it along the coupling.
                // The return stroke retraces this path even if interrupted partway.
                float align = Mathf.SmoothStep(0f, 1f, _coupling / .8f);
                float seat = Mathf.SmoothStep(0f, 1f, (_coupling - .8f) / .2f);
                Vector3 port = camera.InverseTransformPoint(Inlet.position + Inlet.forward * (.055f * (1f - seat)));
                Vector3 tip = Vector3.Lerp(p + r * Tip, port, align);
                r = Quaternion.Slerp(r, Quaternion.Inverse(camera.rotation) * _car.chassis.rotation * Pour, align);
                p = tip - r * Tip;
            }
            transform.SetLocalPositionAndRotation(p, r);
        }

        void Update()
        {
            if (!Lowering) return;
            _lower = Mathf.Min(1f, _lower + Time.deltaTime / .2f);
            float t = Mathf.SmoothStep(0f, 1f, _lower);
            transform.SetPositionAndRotation(Vector3.Lerp(_from, _floor, t),
                Quaternion.Slerp(_fromRotation, _floorRotation, t));
            if (!Lowering)
            {
                PutDown(_floor, _floorRotation);
                Sfx.Play(SfxId.ToolDrop, _floor, .35f);
            }
        }

        internal void PutDown(Vector3 position, Quaternion rotation)
        {
            StopFlight();
            _coupling = 0f;
            _lower = 1f;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            _body.position = position;
            _body.rotation = rotation;
            _box.enabled = true;
            OnTarget = false;
        }

        internal bool TryThrow(Transform player, Vector3 velocity)
        {
            if (!CanThrow) return false;
            // Keep the real mesh pivot at the base. The collision box also
            // includes the protruding nozzle, so its centre is offset.
            var rotation = transform.rotation;
            var center = transform.TransformPoint(_box.center);
            var half = _box.size * .5f + Vector3.one * .008f;
            for (int i = 0; i <= 3; i++)
            {
                // When aiming down the rear edge can touch the player's capsule.
                // Only advance into a clear pose reachable from this side of a wall.
                var p = center + player.forward * (.095f * i);
                if (!ReleaseSpace.Reachable(player, p, half, rotation) ||
                    Physics.CheckBox(p, half, rotation, ~0, QueryTriggerInteraction.Ignore)) continue;

                transform.SetParent(null, true);
                transform.position = p - rotation * _box.center;
                _body.position = transform.position;
                _body.rotation = rotation;
                _box.enabled = true;
                _body.isKinematic = false;
                _body.interpolation = RigidbodyInterpolation.Interpolate;
                _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                _body.linearVelocity = velocity;
                _body.angularVelocity = player.right * 4f + player.up * 1.5f;
                OnTarget = false;
                return true;
            }
            return false;
        }

        void OnCollisionEnter(Collision c)
        {
            if (_body.isKinematic || c.contactCount == 0 || Time.time - _lastImpact < .12f) return;
            var hit = c.GetContact(0);
            float speed = Mathf.Abs(Vector3.Dot(c.relativeVelocity, hit.normal));
            if (speed < 1f) return;
            _lastImpact = Time.time;
            Sfx.Play(SfxId.ToolDrop, hit.point, Mathf.Clamp01(speed / 8f), .85f);
        }

        internal bool TryDrop(Transform player)
        {
            if (Connected) return false;
            bool Clear(Vector3 direction)
            {
                var start = player.position + Vector3.up * .9f + direction * .73f;
                if (!Physics.Raycast(start, Vector3.down, out var hit, 1.1f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || hit.normal.y < .98f || Mathf.Abs(hit.point.y) > .08f ||
                    hit.rigidbody || hit.collider.GetComponentInParent<PitCar>()) return false;
                var p = hit.point + Vector3.up * .008f;
                var r = Quaternion.LookRotation(direction);
                if (!ReleaseSpace.Reachable(player, p + r * _box.center, _box.size * .5f, r) ||
                    Physics.CheckBox(p + r * _box.center, _box.size * .5f, r, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) return false;
                transform.SetParent(null, true);
                _from = transform.position;
                _fromRotation = transform.rotation;
                _floor = p;
                _floorRotation = r;
                _lower = 0f;
                OnTarget = false;
                return true;
            }
            return Clear(player.forward) || Clear(player.right) || Clear(-player.right);
        }
    }
}
