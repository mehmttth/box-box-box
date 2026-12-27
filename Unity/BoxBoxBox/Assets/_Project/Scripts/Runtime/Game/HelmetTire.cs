using UnityEngine;

namespace BoxBoxBox
{
    // A temporary pose of the actual thrown wheel, independent of both hands.
    // Only the teammate sees the tyre; the wearer's camera stays unobstructed.
    internal sealed class HelmetTire
    {
        readonly PlayerHands _wearer;
        readonly int _layer;
        Tire _wheel;
        Transform _rim;
        Vector3 _from;
        Quaternion _rotation;
        float _started, _duration;
        internal bool Occupied => _wheel;
        int _oldLayer;

        internal HelmetTire(PlayerHands wearer, int layer)
        {
            _wearer = wearer;
            _layer = layer;
        }

        internal void TryLand(Tire tire, bool longWait)
        {
            if (_wheel || !tire || tire.State != TireState.Free) return;
            var head = _wearer.motor.head.position;
            var offset = tire.body.position - head;
            if (offset.y < -.44f || offset.y > .48f || offset.x * offset.x + offset.z * offset.z > .76f * .76f) return;
            var relative = tire.body.linearVelocity - _wearer.motor.Velocity;
            if (Vector3.Dot(relative, offset) >= 0f || relative.sqrMagnitude < 2f) return;
            if (Physics.Linecast(head, tire.body.position, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && hit.rigidbody != tire.body) return;

            _wheel = tire;
            _started = Time.time;
            _duration = longWait ? 5f : 2.04f;
            _from = tire.transform.position - head;
            _rotation = tire.transform.rotation;
            tire.LandOnHelmet();
            _oldLayer = tire.tireRenderer.gameObject.layer;
            tire.tireRenderer.gameObject.layer = _layer;
            // Open up the hub while the helmet passes through the tyre.
            _rim = tire.transform.Find("Rim");
            if (_rim) _rim.gameObject.SetActive(false);
            if (tire.centerLock) tire.centerLock.gameObject.SetActive(false);
            _wearer.cam.AddKick(new Vector3(1.4f, 0, 1.8f));
            Sfx.Play(SfxId.RubberBounce, head, .55f, 1.35f);
            PitStopSession.I.Feedback("LASTİK KASKA TAKILDI!");
        }

        internal void Tick()
        {
            if (!_wheel) return;
            float age = Time.time - _started;
            float land = Mathf.Clamp01(age / .26f);
            float bounce = Mathf.Max(0f, age - .26f);
            float pop = Mathf.SmoothStep(0, 1, (age - (_duration - .32f)) / .32f);
            float spring = Mathf.Exp(-4f * bounce);
            float height = -.295f + Mathf.Sin(land * Mathf.PI) * .55f
                + Mathf.Abs(Mathf.Sin(bounce * 16f)) * .18f * spring + pop * .755f;
            var body = _wearer.transform;
            var position = _wearer.motor.head.position + Vector3.Lerp(_from, Vector3.up * height, land)
                + body.right * (.86f * pop * pop);
            float roll = Mathf.Sin(bounce * 22f) * (3f + spring * 17f) + pop * 26f;
            var rotation = body.rotation * Quaternion.Euler(Mathf.Sin(age * 13f) * 6f, age * 92f, 90f + roll);
            _wheel.transform.SetPositionAndRotation(position, Quaternion.Slerp(_rotation, rotation, land));
            if (age >= _duration) Release();
        }

        internal void Release()
        {
            if (!_wheel) return;
            var tire = _wheel;
            _wheel = null;
            tire.tireRenderer.gameObject.layer = _oldLayer;
            if (_rim) _rim.gameObject.SetActive(true);
            if (tire.centerLock) tire.centerLock.gameObject.SetActive(true);
            var player = _wearer.transform;
            if (!tire.TryPrepareRelease(player, false))
            {
                // A corner can block every normal drop pose. Park in the garage
                // rather than enabling a solid collider inside the player.
                if (!PitStopSession.ReturnSpot(out var spot)) spot = Vector3.down * 2f;
                tire.transform.SetPositionAndRotation(spot + Vector3.up * .25f, Quaternion.Euler(0, 0, 90));
                tire.SetFree(Vector3.zero, Vector3.zero);
                return;
            }
            var away = Vector3.ProjectOnPlane(tire.transform.position - player.position, Vector3.up).normalized;
            tire.SetFree(away * 1.2f + Vector3.up * 1.55f, player.forward * 4f);
            Sfx.Play(SfxId.Whoosh, tire.transform.position, .42f, 1.35f);
        }
    }
}
