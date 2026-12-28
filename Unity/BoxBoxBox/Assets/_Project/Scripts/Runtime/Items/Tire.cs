using UnityEngine;

namespace BoxBoxBox
{
    // A held item has its colliders disabled. Test the route from the player's
    // side first, even if there is space on the far side of a thin wall or drawer.
    internal static class ReleaseSpace
    {
        static readonly RaycastHit[] PathHits = new RaycastHit[24];
        static readonly Collider[] Overlaps = new Collider[24];

        internal static bool Reachable(Transform player, Vector3 center, Vector3 half, Quaternion rotation)
        {
            var from = player.position;
            from.y = Mathf.Min(center.y, from.y + 1.45f);
            var delta = center - from;
            float length = delta.magnitude;
            if (length < .001f) return true;
            int count = Physics.BoxCastNonAlloc(from, half, delta / length, PathHits, rotation, length,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == PathHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!PathHits[i].collider.transform.IsChildOf(player)) return false;
            return true;
        }

        internal static bool ClearForThrow(Transform player, Vector3 center, Vector3 half, Quaternion rotation)
        {
            // The trailing edge of a wound-up wheel may overlap the mechanic.
            // SetFree ignores just that capsule until the tire clears it.
            int count = Physics.OverlapBoxNonAlloc(center, half, Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            if (count == Overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (!Overlaps[i].transform.IsChildOf(player)) return false;
            return true;
        }
    }

    public enum TireState { Free, Carried, Mounted, Racked, OnHelmet }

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
        internal WheelPreparation Preparation { get; set; }
        public float LastThrownTime { get; private set; } = -99f;

        public Highlight Highlight => highlight;
        public Transform PromptAnchor => transform;

        float _lastImpact;
        Vector3 _nutRestPos; Quaternion _nutRestRot;
        Bounds _dropBounds;
        float _lastGroundTime;
        Collider _ignoredPlayer;
        PlayerHands _teammate;

        // A lob briefly has almost zero speed at its apex. Keep the catch window
        // open there, but wait until the wheel has cleared the throwing hand.
        internal bool JustThrown => State == TireState.Free &&
            PitServiceRules.LaunchGrace(Time.time - LastThrownTime, _teammate);
        internal bool ThrowUnlanded => LastThrownTime > _lastGroundTime;
        public bool IsAirborne => State == TireState.Free && !JustThrown &&
            PitServiceRules.Airborne(Time.time - _lastGroundTime, ThrowUnlanded, body.linearVelocity.sqrMagnitude);

        void Awake()
        {
            if (!body) body = GetComponent<Rigidbody>();
            body.mass = 13f;
            body.linearDamping = .08f;
            body.angularDamping = .28f;
            body.maxDepenetrationVelocity = 3f;
            body.maxAngularVelocity = 45f;
            // The wheel mesh and collider share the local axle and origin.
            _dropBounds = tireRenderer ? tireRenderer.localBounds : new Bounds(Vector3.zero, new Vector3(.32f, .72f, .72f));
            _dropBounds.Expand(.016f);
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

        internal bool TryPrepareRelease(Transform player, bool thrown)
        {
            var half = _dropBounds.extents;
            bool TryPose(Vector3 center, Quaternion rotation)
            {
                if (!ReleaseSpace.Reachable(player, center, half, rotation)) return false;
                if (thrown ? !ReleaseSpace.ClearForThrow(player, center, half, rotation)
                    : Physics.CheckBox(center, half, rotation, ~0, QueryTriggerInteraction.Ignore)) return false;
                transform.SetPositionAndRotation(center - rotation * _dropBounds.center, rotation);
                return true;
            }

            // Prefer the exact pose currently in the hands, including the wind-up.
            var current = transform.TransformPoint(_dropBounds.center);
            if (TryPose(current, transform.rotation)) return true;
            if (thrown) return false;
            // When looking down or into bodywork the wheel may already overlap it.
            // Try a flat, reachable set-down on either side before declining a drop.
            var flat = player.rotation * Quaternion.Euler(0f, 0f, 90f);
            var origin = player.position + Vector3.up * .7f;
            return TryPose(origin + player.forward * .8f, flat)
                || TryPose(origin + player.right * .8f, flat)
                || TryPose(origin - player.right * .8f, flat);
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
            // A sudden camera turn can otherwise launch a dropped tire like a charged throw.
            body.linearVelocity = thrown ? velocity : Vector3.ClampMagnitude(velocity, 6.5f);
            body.angularVelocity = thrown ? angularVelocity : Vector3.ClampMagnitude(angularVelocity, 5f);
            _lastGroundTime = thrown ? -99f : Time.time;
            LastThrownTime = thrown ? Time.time : -99f;
            _teammate = null;
            var session = PitStopSession.I;
            if (thrown && thrower && session && session.Guest)
            {
                if (thrower.transform == session.player.transform) _teammate = session.Guest;
                else if (thrower.transform == session.Guest.transform) _teammate = session.hands;
            }
        }

        internal void LandOnHelmet()
        {
            State = TireState.OnHelmet;
            SetPhysics(false, false);
            if (highlight) highlight.Set(false);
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
            if (State == TireState.Carried || State == TireState.OnHelmet) return Prompt.None;
            if (hands.HoldsGun) return new Prompt("E", "ELLERİN DOLU", false);
            if (hands.GrabbedJack) return Prompt.None;
            if (!hands.CanTakeTire) return new Prompt("E", $"EN FAZLA {TireStack.MaxTires} LASTİK", false);
            if (State == TireState.Racked && Preparation != null) return Preparation.Prompt();
            if (IsAirborne) return new Prompt("E", "YAKALA");
            return new Prompt("E", IsWorn ? "ESKİ LASTİĞİ AL" : "YENİ LASTİĞİ AL");
        }

        public void Interact(PlayerHands hands)
        {
            if (State == TireState.OnHelmet) return;
            if (State == TireState.Mounted) { if (MountedOn) MountedOn.Interact(hands); return; }
            if (!hands.CanTakeTire || hands.HoldsGun) return;
            if (State == TireState.Racked && Preparation != null && !Preparation.Ready)
            {
                Preparation.Advance();
                Sfx.Play(SfxId.UiTick, transform.position, .4f, 1.1f);
                return;
            }
            hands.TakeTire(this, IsAirborne);
        }

        // ------------------------------------------------------------ sounds / ground
        void OnCollisionEnter(Collision c)
        {
            if (State != TireState.Free) return;
            if (c.contactCount == 0) return;
            var hit = c.GetContact(0);
            float v = Mathf.Abs(Vector3.Dot(c.relativeVelocity, hit.normal));
            if (hit.normal.y > .4f) _lastGroundTime = Time.time;
            if (v > 1.1f && Time.time - _lastImpact > .11f)
            {
                _lastImpact = Time.time;
                float flat = Mathf.Abs(Vector3.Dot(hit.normal, transform.right));
                var sound = v > 3.8f || (flat > .72f && v > 2.3f) ? SfxId.RubberThud : SfxId.RubberBounce;
                Sfx.Play(sound, hit.point, Mathf.Clamp01(v / 6.4f), Mathf.Lerp(1.08f, .85f, flat));
                // tires hitting the player rattle the camera a bit
                var cam = c.collider.GetComponentInParent<PlayerCamera>();
                if (!cam && c.collider.GetComponentInParent<PlayerMotor>()) cam = FindAnyObjectByType<PlayerCamera>();
                if (cam) { cam.AddTrauma(Mathf.Clamp01(v * 0.06f)); cam.AddKick(new Vector3(-v * 0.4f, Random.Range(-1f, 1f) * v * 0.3f, 0)); }
            }
        }

        void OnCollisionStay(Collision c)
        {
            if (c.contactCount > 0 && c.GetContact(0).normal.y > 0.4f) _lastGroundTime = Time.time;
        }

        void LateUpdate()
        {
            // PlayerHands has already processed E this frame. A caught or grounded
            // wheel is never eligible, nor is a throw at the mechanic who sent it.
            if (_teammate)
            {
                var game = PitStopSession.I;
                if (State != TireState.Free || !game || !game.Guest || !ThrowUnlanded ||
                    Time.time - LastThrownTime > 1.5f) _teammate = null;
                else game.GetComponent<CoopRig>().TryLand(this, _teammate);
            }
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
