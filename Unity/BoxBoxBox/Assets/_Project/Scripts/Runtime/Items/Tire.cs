using UnityEngine;

namespace BoxBoxBox
{
    public enum TireState { Free, Carried, Mounted, Racked }

    /// <summary>
    /// A complete wheel (tire + rim + centre lock). Rolls, bounces and can be
    /// carried, thrown, caught, mounted on a hub or put into a rack slot.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Tire : MonoBehaviour, IInteractable
    {
        public Rigidbody body;
        public Collider[] colliders;
        public Highlight highlight;
        public MeshRenderer tireRenderer;
        public Transform centerLock;
        public Material freshMaterial;   // legacy single pair (tread)
        public Material wornMaterial;
        [Tooltip("Materials of a new tire (tread, sidewall, stripe...) and their worn counterparts, same order.")]
        public Material[] freshMaterials;
        public Material[] wornMaterials;
        public Transform contactShadow;

        public TireState State { get; private set; } = TireState.Free;
        public bool IsWorn { get; private set; }
        public WheelHub MountedOn { get; private set; }
        public RackSlot Rack { get; private set; }
        public float LastThrownTime { get; private set; } = -99f;

        public Highlight Highlight => highlight;
        public Transform PromptAnchor => transform;

        float _lastImpact;
        Vector3 _nutRestPos; Quaternion _nutRestRot;
        int _groundContacts;
        float _lastGroundTime;
        Collider _ignoredPlayer;

        public bool IsAirborne => State == TireState.Free && Time.time - _lastGroundTime > 0.12f && body.linearVelocity.sqrMagnitude > 2.5f;

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody>();
            body.maxAngularVelocity = 45f;
            if (centerLock) { _nutRestPos = centerLock.localPosition; _nutRestRot = centerLock.localRotation; }
        }

        /// <summary>Centre nut visual: turned by <paramref name="angle"/> about the axle and backed out by out01 (0 tight, 1 loose).</summary>
        public void SetNut(float angle, float out01)
        {
            if (!centerLock) return;
            centerLock.localRotation = _nutRestRot * Quaternion.AngleAxis(angle, Vector3.right);
            centerLock.localPosition = _nutRestPos + Vector3.left * (0.016f * out01);
        }

        public void SetWorn(bool worn)
        {
            IsWorn = worn;
            if (!tireRenderer) return;
            var mats = tireRenderer.sharedMaterials;
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (freshMaterials != null && wornMaterials != null)
                    for (int k = 0; k < freshMaterials.Length && k < wornMaterials.Length; k++)
                        if (mats[i] == freshMaterials[k] || mats[i] == wornMaterials[k]) { mats[i] = worn ? wornMaterials[k] : freshMaterials[k]; any = true; }
                if (!any && freshMaterial && wornMaterial && (mats[i] == freshMaterial || mats[i] == wornMaterial)) mats[i] = worn ? wornMaterial : freshMaterial;
            }
            tireRenderer.sharedMaterials = mats;
        }

        void SetPhysics(bool dynamic, bool collide)
        {
            if (_ignoredPlayer) IgnorePlayer(_ignoredPlayer, false);
            if (!dynamic) body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = !dynamic;
            body.interpolation = dynamic ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            body.collisionDetectionMode = dynamic ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            foreach (var c in colliders) if (c) c.enabled = collide;
            if (contactShadow) contactShadow.gameObject.SetActive(dynamic);
        }

        void IgnorePlayer(Collider thrower, bool ignore)
        {
            foreach (var c in colliders)
                if (c) Physics.IgnoreCollision(c, thrower, ignore);
            _ignoredPlayer = ignore ? thrower : null;
        }

        public void SetFree(Vector3 velocity, Vector3 angularVelocity, bool thrown = false, Collider thrower = null)
        {
            DetachEverything();
            transform.SetParent(null, true);
            State = TireState.Free;
            // Start simulation at the visible wind-up pose. Its rear edge may
            // overlap the player's capsule until the tire has moved forwards.
            body.position = transform.position;
            body.rotation = transform.rotation;
            SetPhysics(true, true);
            if (thrown && thrower) IgnorePlayer(thrower, true);
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;
            _lastGroundTime = thrown ? Time.time : _lastGroundTime;
            if (thrown) LastThrownTime = Time.time;
        }

        public void SetCarried(Transform holder)
        {
            DetachEverything();
            State = TireState.Carried;
            SetPhysics(false, false);
            transform.SetParent(holder, true);
        }

        public void SetMounted(WheelHub hub, bool sliding = false)
        {
            DetachEverything();
            State = TireState.Mounted;
            MountedOn = hub;
            SetPhysics(false, false);
            transform.SetParent(hub.transform, true);
            if (!sliding) SeatOn(hub);
        }

        // A carried wheel can overlap the player. Restore solid contact only
        // after reaching the hub, with the rigidbody already at its final pose.
        public void SeatOn(WheelHub hub, CharacterController fitter = null)
        {
            if (!hub || MountedOn != hub) return;
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.position = transform.position;
            body.rotation = transform.rotation;
            foreach (var c in colliders) if (c) c.enabled = true;
            // At point-blank range the seated tire may still touch the mechanic.
            // Keep its other collisions and let the player step clear first.
            if (fitter) IgnorePlayer(fitter, true);
        }

        public void SetRacked(RackSlot slot)
        {
            DetachEverything();
            State = TireState.Racked;
            Rack = slot;
            SetPhysics(false, true);
            transform.SetParent(slot.transform, true);
        }

        void DetachEverything()
        {
            if (MountedOn) { MountedOn.ClearTire(this); MountedOn = null; }
            if (Rack) { Rack.Clear(this); Rack = null; }
        }

        // ------------------------------------------------------------ interaction
        public Prompt GetInteractPrompt(PlayerHands hands)
        {
            if (State == TireState.Mounted) return MountedOn ? MountedOn.GetInteractPrompt(hands) : Prompt.None;
            if (State == TireState.Carried) return Prompt.None;
            if (hands.HoldsGun) return new Prompt("E", "ELLERİN DOLU", false);
            if (hands.GrabbedJack) return Prompt.None;
            if (!hands.CanTakeTire) return new Prompt("E", "EN FAZLA 3 LASTİK", false);
            if (IsAirborne) return new Prompt("E", "YAKALA");
            return new Prompt("E", IsWorn ? "ESKİ LASTİĞİ AL" : "YENİ LASTİĞİ AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (State == TireState.Mounted) { if (MountedOn) MountedOn.Interact(hands); return; }
            if (hands.CanTakeTire && !hands.HoldsGun) hands.TakeTire(this, IsAirborne);
        }

        // ------------------------------------------------------------ sounds / ground
        void OnCollisionEnter(Collision c)
        {
            if (State != TireState.Free) return;
            float v = c.relativeVelocity.magnitude;
            if (v > 1.2f && Time.time - _lastImpact > 0.08f)
            {
                _lastImpact = Time.time;
                Sfx.Play(v > 4f ? SfxId.RubberThud : SfxId.RubberBounce, c.GetContact(0).point, Mathf.Clamp01(v / 9f), Random.Range(0.9f, 1.15f));
                // tires hitting the player rattle the camera a bit
                var cam = c.collider.GetComponentInParent<PlayerCamera>();
                if (!cam && c.collider.GetComponentInParent<PlayerMotor>()) cam = FindAnyObjectByType<PlayerCamera>();
                if (cam) { cam.AddTrauma(Mathf.Clamp01(v * 0.06f)); cam.AddKick(new Vector3(-v * 0.4f, Random.Range(-1f, 1f) * v * 0.3f, 0)); }
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (c.GetContact(0).normal.y > 0.4f) _lastGroundTime = Time.time;
        }

        void LateUpdate()
        {
            if (_ignoredPlayer)
            {
                bool overlap = false;
                foreach (var c in colliders) if (c && c.bounds.Intersects(_ignoredPlayer.bounds)) { overlap = true; break; }
                if (!overlap || (State == TireState.Free && Time.time - LastThrownTime > 0.4f))
                    IgnorePlayer(_ignoredPlayer, false);
            }
            if (contactShadow && contactShadow.gameObject.activeSelf)
            {
                // blob shadow under the free tire, fades with height
                if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    contactShadow.position = hit.point + Vector3.up * 0.004f;
                    contactShadow.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Euler(90, 0, 0);
                    float h = Mathf.Max(0, transform.position.y - hit.point.y - 0.16f);
                    contactShadow.localScale = Vector3.one * (0.8f + h * 0.5f);
                }
            }
        }
    }
}
