using UnityEngine;

namespace BoxBoxBox
{
    // The host owns both controllers and the single scene of serviceable parts.
    // The second camera sends only its view to the guest.
    [DefaultExecutionOrder(220)]
    public sealed class CoopRig : MonoBehaviour
    {
        const int HostView = 28, GuestView = 29, GuestUI = 30;
        PitStopSession _session;
        GameObject _root;
        PlayerHands _guest;
        GameInput _input;
        Vector3 _start;
        int _hostMask;
        Avatar _hostBody, _guestBody;
        HelmetTire _hostTire, _guestTire;
        Material _suit, _visor, _stripe, _orange, _blue;

        void Awake()
        {
            _session = GetComponent<PitStopSession>();
            _start = _session.player.transform.position;
            // Snapshot before FPSHands builds sleeves and before any carried objects
            // are parented to the camera. No devices or camera run while inactive.
            _root = new GameObject("Guest mechanic");
            _root.SetActive(false);
            _root.transform.SetParent(transform, false);
            _guest = Instantiate(_session.hands, _root.transform, true);
            _guest.name = "Mechanic 2";
            _input = _guest.gameObject.AddComponent<GameInput>();
            _input.Remote = true;
            var eye = _guest.cam.cam;
            eye.tag = "Untagged";
            if (eye.TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
        }

        public void Connect(RenderTexture target)
        {
            if (!target) return;
            var cam = _guest.cam.cam;
            cam.targetTexture = target;
            if (_session.Guest) return;
            var main = _session.playerCamera.cam;
            _hostMask = main.cullingMask;
            main.cullingMask = (_hostMask | 1 << HostView) & ~((1 << GuestView) | (1 << GuestUI));
            cam.cullingMask = (_hostMask | 1 << GuestView | 1 << GuestUI) & ~(1 << HostView);
            _session.Guest = _guest;
            _root.SetActive(true);
            Respawn();
            if (_hostBody == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Material Paint(float r, float g, float b) => new Material(shader) { color = new Color(r, g, b) };
                _suit = Paint(.055f, .10f, .2f);
                _visor = Paint(.022f, .032f, .06f);
                _visor.SetFloat("_Smoothness", .87f);
                _stripe = Paint(.93f, .95f, .99f);
                _orange = Paint(1f, .32f, .045f);
                _blue = Paint(.08f, .52f, .98f);
                _hostBody = new Avatar(this, _session.hands, _orange, GuestView, HostView);
                _guestBody = new Avatar(this, _guest, _blue, HostView, GuestView);
                _hostTire = new HelmetTire(_session.hands, GuestView);
                _guestTire = new HelmetTire(_guest, HostView);
                CoopView.AddHUD(_guest, cam);
            }
            _hostBody.root.SetActive(true);
        }

        internal void TryLand(Tire tire, PlayerHands receiver)
        {
            if (!_session.Guest) return;
            if (receiver == _guest) _guestTire.TryLand(tire);
            else if (receiver == _session.hands) _hostTire.TryLand(tire);
        }

        internal void Respawn()
        {
            _hostTire?.Release();
            _guestTire?.Release();
            _input.Flush();
            Vector3 position = _start;
            for (int i = 0; i < 6; i++)
            {
                position = _start + new Vector3(i % 2 == 0 ? 1.05f : -1.05f, .05f, i / 2 - 1);
                if (!Physics.CheckCapsule(position + Vector3.up * .35f, position + Vector3.up * 1.5f,
                        .32f, ~0, QueryTriggerInteraction.Ignore)) break;
            }
            _guest.motor.Teleport(position, 0);
            _guest.cam.SetYawPitch(0, 4f);
        }

        public void Feed(Vector2 move, Vector2 look, int held, int pressed)
        {
            if (!_session.Guest || _session.Paused) return;
            _input.Feed(move, look, held, pressed);
        }

        public void Disconnect()
        {
            if (!_session || !_session.Guest) return;
            _hostTire.Release();
            _guestTire.Release();
            _guest.LeavePit();
            _input.Flush();
            _guest.cam.cam.targetTexture = null;
            _root.SetActive(false);
            _hostBody.root.SetActive(false);
            _session.playerCamera.cam.cullingMask = _hostMask;
            _session.Guest = null;
        }

        void LateUpdate()
        {
            if (!_session.Guest) return;
            _hostBody.Pose();
            _guestBody.Pose();
            _hostTire.Tick();
            _guestTire.Tick();
        }

        void OnDestroy()
        {
            if (_hostBody == null) return;
            Destroy(_suit); Destroy(_visor); Destroy(_stripe); Destroy(_orange); Destroy(_blue);
        }

        // Cosmetic only: the CharacterController remains the one solid body.
        // Use the real grip locations when working and a walking gait when idle.
        sealed class Avatar
        {
            internal readonly GameObject root;
            readonly PlayerHands _hands;
            readonly FPSHands _arms;
            readonly Transform _helmet, _torso;
            readonly Transform[] _legs = new Transform[2], _boots = new Transform[2],
                _upper = new Transform[2], _lower = new Transform[2], _gloves = new Transform[2];

            internal Avatar(CoopRig rig, PlayerHands hands, Material team, int layer, int pov)
            {
                _hands = hands;
                _arms = hands.GetComponentInChildren<FPSHands>();
                foreach (var renderer in _arms.GetComponentsInChildren<Renderer>(true))
                    renderer.gameObject.layer = pov;
                root = new GameObject("Pit suit");
                root.transform.SetParent(hands.transform, false);
                Transform Group(string name)
                {
                    var group = new GameObject(name).transform;
                    group.SetParent(root.transform, false);
                    return group;
                }
                Transform Part(Transform parent, Material paint, Vector3 p, Vector3 size, PrimitiveType shape = PrimitiveType.Sphere)
                {
                    var go = GameObject.CreatePrimitive(shape);
                    var solid = go.GetComponent<Collider>();
                    solid.enabled = false;
                    Destroy(solid);
                    go.layer = layer;
                    go.GetComponent<Renderer>().sharedMaterial = paint;
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = p;
                    go.transform.localScale = size;
                    return go.transform;
                }
                _helmet = Group("Helmet");
                Part(_helmet, team, Vector3.zero, new(.42f,.43f,.44f));
                Part(_helmet, rig._stripe, new(0,.05f,0), new(.085f,.355f,.45f));
                Part(_helmet, rig._visor, new(0,.006f,.083f), new(.438f,.224f,.345f));
                Part(_helmet, team, new(0,-.118f,.095f), new(.34f,.145f,.305f));
                _torso = Group("Overalls");
                Part(_torso, rig._suit, Vector3.zero, new(.5f,.86f,.35f), PrimitiveType.Sphere);
                Part(_torso, team, new(0,.178f,0), new(.57f,.26f,.335f));
                Part(_torso, rig._stripe, new(0,.095f,0), new(.495f,.065f,.36f));
                Part(_torso, rig._visor, new(0,-.18f,0), new(.466f,.095f,.333f), PrimitiveType.Cube);
                for (int i=0; i<2; ++i)
                {
                    float side = i == 0 ? -1f : 1f;
                    Part(_helmet, rig._visor, new(side*.206f,-.026f,0), new(.044f,.115f,.115f));
                    Part(_helmet, team, new(side*.224f,-.026f,0), new(.027f,.083f,.083f));
                    _legs[i] = Part(root.transform, rig._suit, default, Vector3.one, PrimitiveType.Capsule);
                    _boots[i] = Part(root.transform, rig._visor, default, new(.202f,.16f,.33f), PrimitiveType.Cube);
                    _upper[i] = Part(root.transform, team, default, Vector3.one, PrimitiveType.Capsule);
                    _lower[i] = Part(root.transform, rig._suit, default, Vector3.one, PrimitiveType.Capsule);
                    _gloves[i] = Part(root.transform, rig._stripe, default, new(.135f,.15f,.17f));
                }
            }

            static void Link(Transform part, Vector3 a, Vector3 b, float width)
            {
                part.position = (a+b)*.5f;
                part.rotation = Quaternion.FromToRotation(Vector3.up, b-a);
                part.localScale = new Vector3(width, ((b-a).magnitude + width*.7f)*.5f, width);
            }

            internal void Pose()
            {
                var m = _hands.motor;
                var body = m.transform;
                var eye = m.head;
                _helmet.SetPositionAndRotation(eye.position, Quaternion.Slerp(body.rotation, eye.rotation, .6f));
                var hip = body.position + Vector3.up * (m.EyeHeight * .51f);
                var shoulder = eye.position - Vector3.up * .29f;
                _torso.position = Vector3.Lerp(hip, shoulder, .44f);
                _torso.rotation = Quaternion.FromToRotation(Vector3.up, shoulder-hip) * body.rotation;
                float step = Mathf.Clamp01(Vector3.ProjectOnPlane(m.Velocity, Vector3.up).magnitude / 3f);
                for (int i=0; i<2; ++i)
                {
                    float side = i == 0 ? -1f : 1f;
                    float pace = side * Mathf.Sin(m.StepPhase) * step;
                    Vector3 foot = body.TransformPoint(new Vector3(side*.118f,
                        .085f + .087f * Mathf.Max(0,side*Mathf.Cos(m.StepPhase))*step, .05f + pace*.26f));
                    _boots[i].position = foot;
                    Link(_legs[i], hip + body.right*(side*.117f), foot, .19f);
                    Vector3 joint = shoulder + body.right*(side*.245f);
                    Vector3 palm = _hands.HandsFree && !_hands.Placement
                        ? joint - Vector3.up*.565f + body.forward*(.08f - pace*.18f)
                        : (i == 0 ? _arms.gripL : _arms.gripR).position;
                    Vector3 elbow = (joint+palm)*.5f + body.right*(side*.08f) - Vector3.up*.095f;
                    Link(_upper[i], joint, elbow, .16f);
                    Link(_lower[i], elbow, palm, .14f);
                    _gloves[i].position = palm;
                }
            }
        }
    }
}
