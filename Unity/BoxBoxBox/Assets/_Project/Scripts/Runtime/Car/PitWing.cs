using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>A complete, interchangeable assembly, centred between the two hand grips.</summary>
    public sealed class PitWing : MonoBehaviour, IInteractable
    {
        public Axle End { get; private set; }
        public Highlight Highlight { get; private set; }
        public Transform PromptAnchor => transform;
        public bool Damaged { get; private set; }
        internal bool Reversed { get; private set; }
        internal Quaternion CarryRotation => Reversed ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity;
        internal Vector3 CarryPosition => new Vector3(0f, End == Axle.Front
            ? (Reversed ? -.26f : -.347f) : (Reversed ? -.345f : -.415f), .68f);
        internal MeshRenderer Model { get; private set; }
        internal Mesh Shape => _loose.sharedMesh;
        public bool Moving => _travel < 1f;
        internal bool BeingLifted => Moving && _motion==Motion.Lift;
        public bool Loose => _loose.enabled;

        MeshCollider _loose;
        enum Motion { Lift, Seat, Lower }
        Motion _motion;
        Vector3 _half, _center, _from, _to;
        internal const float TravelTime = .17f;
        Quaternion _rotation, _targetRotation;
        float _travel;
        float _retryReturn;

        public static PitWing Create(MeshRenderer model, Axle end, bool damaged = false)
        {
            var wing = new GameObject(model.name).AddComponent<PitWing>();
            wing.End = end;
            wing.Model = model;
            wing.Damaged = damaged;
            var filter = model.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            var pivot = mesh.bounds.center;
            if (damaged)
            {
                // The outboard row of the three foils starts after the .467 m
                // rib. Fold it and the endplate together about the same crease.
                // Retain the original mount and grip coordinates.
                mesh = Instantiate(mesh);
                mesh.name = end == Axle.Front ? "BentFrontWing" : "BentRearWing";
                var hinge = new Vector3(end == Axle.Front ? .47f : pivot.x + mesh.bounds.extents.x * .62f, pivot.y, pivot.z);
                var fold = Quaternion.Euler(-16f, 18f, 54f);
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    if (verts[i].x > hinge.x) verts[i] = hinge + fold * (verts[i] - hinge);
                mesh.vertices = verts;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                filter.sharedMesh = mesh;
            }
            wing._half = mesh.bounds.extents;
            wing._center = mesh.bounds.center - pivot;
            model.transform.SetParent(wing.transform, false);
            model.transform.localPosition = -pivot;
            wing._loose = model.gameObject.AddComponent<MeshCollider>();
            wing._loose.sharedMesh = mesh;
            wing.Highlight = wing.gameObject.AddComponent<Highlight>();
            wing.Highlight.renderers = new Renderer[] { model };
            return wing;
        }

        void OnDestroy()
        {
            if (Damaged && Model) Destroy(Model.GetComponent<MeshFilter>().sharedMesh);
        }

        public void Place(Transform parent, Vector3 position, Quaternion rotation, bool loose)
        {
            _retryReturn = 0f;
            _travel = 1f;
            Reversed = false;
            _loose.enabled = false;
            transform.SetParent(parent, false);
            transform.SetLocalPositionAndRotation(position, rotation);
            _loose.enabled = loose;
            Highlight.Set(false);
        }

        internal void Carry(Transform camera)
        {
            // Use the nearer edge. Turning a wide wing 180° on a front-on
            // pickup would cross both arms and sweep an endplate through the lens.
            Reversed = Vector3.Dot(transform.right, camera.right) < 0;
            MoveTo(camera, CarryPosition, CarryRotation, Motion.Lift);
        }

        internal void Seat(Transform socket) => MoveTo(socket, Vector3.zero, Quaternion.identity, Motion.Seat);

        void MoveTo(Transform parent, Vector3 target, Quaternion rotation, Motion motion)
        {
            _motion = motion;
            _targetRotation = rotation;
            _loose.enabled = false;
            Highlight.Set(false);
            transform.SetParent(parent, true);
            _from = transform.localPosition;
            _rotation = transform.localRotation;
            _to = target;
            _travel = 0f;
        }

        // A disconnected mechanic can be outside the bay. The wing has no
        // rigidbody, so the loose-body recovery pass cannot bring it back.
        internal void ReturnToBay()
        {
            bool retrying = _retryReturn > 0f;
            if (PitStopSession.ReturnSpot(out var spot, wingHalf: _half))
            {
                Place(null, spot + Vector3.up * _half.y - _center, Quaternion.identity, true);
                if (retrying && PitStopSession.I) PitStopSession.I.Feedback("KANAT GARAJA DÖNDÜ");
                return;
            }
            if (!retrying)
            {
                Place(null, Vector3.down * 2f, Quaternion.identity, false);
                if (PitStopSession.I) PitStopSession.I.Feedback("KANAT İÇİN GARAJDA YER AÇ");
            }
            _retryReturn = Time.time + .4f;
        }

        void Update()
        {
            if (_retryReturn > 0f && Time.time >= _retryReturn) ReturnToBay();
            if (!Moving) return;
            float duration = _motion == Motion.Seat ? .30f : _motion == Motion.Lower ? .20f : TravelTime;
            _travel = Mathf.Min(1f, _travel + Time.deltaTime / duration);
            float u = Mathf.SmoothStep(0f, 1f, _travel);
            Vector3 p = Vector3.Lerp(_from, _to, u);
            if (_motion == Motion.Lift)
            {
                // Pull the lip clear first, then bring the assembly against the body.
                p += new Vector3(0f, .055f, -.07f) * (4f * u * (1f - u));
            }
            else if (_motion == Motion.Seat)
            {
                // Line up outside the car. The last stroke runs toward the chassis.
                u = Mathf.SmoothStep(0f, 1f, _travel / .72f);
                var aligned = new Vector3(0f, .035f, End == Axle.Front ? .115f : -.115f);
                p = Vector3.Lerp(_from, aligned, u) + Vector3.up * (.2f * u * (1f - u));
                p = Vector3.Lerp(p, _to, Mathf.SmoothStep(0f, 1f, (_travel - .72f) / .28f));
            }
            transform.SetLocalPositionAndRotation(p, Quaternion.Slerp(_rotation, _targetRotation, u));
            if (Moving) return;
            if (_motion == Motion.Seat)
                Sfx.Play(SfxId.WingSeat, transform.position, .52f, End == Axle.Front ? 1.04f : .92f);
            else if (_motion == Motion.Lower)
            {
                _loose.enabled = true;
                Sfx.Play(SfxId.WingDrop, transform.position, .42f, .95f);
            }
        }

        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (!Loose || !hands.HandsFree) return Prompt.None;
            if (Damaged) return new Prompt("E", "HASARLI KANADI AL");
            return new Prompt("E", End == Axle.Front ? "ÖN KANADI AL" : "ARKA KANADI AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (GetInteractPrompt(hands).enabled) hands.TakeWing(this);
        }

        // Set down flat and check the entire span before restoring collision.
        // Never drop on a player, jack, other part or the moving car.
        public bool TryDrop(Transform player)
        {
            var ahead = player.forward;
            var side = player.right;
            var origin = player.position + Vector3.up * .86f;
            bool FreeFloor(Vector3 direction)
            {
                var turn = Quaternion.LookRotation(direction);
                var start = origin + direction * .89f;
                if (!Physics.Raycast(start, Vector3.down, out var hit, 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < .98f || hit.rigidbody || Mathf.Abs(hit.point.y) > .08f
                    || hit.collider.GetComponentInParent<PitWing>()) return false;
                var p = hit.point + Vector3.up * (_half.y + .008f);
                if (PitStopSession.OutsideGarage(p) || !ReleaseSpace.Reachable(player, p, _half, turn) ||
                    Physics.CheckBox(p, _half, turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                MoveTo(null, p - turn * _center, turn, Motion.Lower);
                return true;
            }
            return FreeFloor(ahead) || FreeFloor(side) || FreeFloor(-side);
        }
    }
}
