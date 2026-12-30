using UnityEngine;
using static BoxBoxBox.MechanicLayers;

namespace BoxBoxBox
{
    // The host owns both controllers and the single scene of serviceable parts.
    // The second camera sends only its view to the guest.
    [DefaultExecutionOrder(220)]
    public sealed class CoopRig : MonoBehaviour
    {
        PitStopSession _session;
        GameObject _root;
        PlayerHands _guest;
        GameInput _input;
        Vector3 _start;
        int _hostMask;
        IMechanicView _hostBody, _guestBody;
        FPSHands _hostGrips, _guestGrips;
        HelmetTire _hostTire, _guestTire;
        internal bool LongRescue { get; set; }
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
            main.cullingMask = HostMask(_hostMask);
            cam.cullingMask = GuestMask(_hostMask);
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
                _hostGrips = Bind(_session.hands, HostView);
                _guestGrips = Bind(_guest, GuestView);
                var pilot = Resources.Load<GameObject>("BBB_Teammate");
                _hostBody = PilotMechanicView.Create(pilot, _session.hands.transform, _orange, GuestView, _suit, _visor, _stripe);
                _guestBody = PilotMechanicView.Create(pilot, _guest.transform, _blue, HostView, _suit, _visor, _stripe);
                _hostTire = new HelmetTire(_session.hands, GuestView);
                _guestTire = new HelmetTire(_guest, HostView);
                Teammate.Bind(_session.hands, _hostTire);
                Teammate.Bind(_guest, _guestTire);
                CoopView.AddHUD(_guest, cam);
            }
            _hostBody.Visible = true;
        }

        internal void TryLand(Tire tire, PlayerHands receiver)
        {
            if (!_session.Guest) return;
            if (receiver == _guest) _guestTire.TryLand(tire,LongRescue);
            else if (receiver == _session.hands) _hostTire.TryLand(tire,LongRescue);
        }

        internal void Respawn()
        {
            _session.hands.GetComponent<Teammate>()?.Clear();
            _guest.GetComponent<Teammate>()?.Clear();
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

        internal void InterruptGuest()
        {
            if (_session.Guest && _input) _input.InterruptRemote();
        }

        public void Disconnect()
        {
            if (!_session || !_session.Guest) return;
            if(_session.gun) _session.gun.CancelPass();
            if(_session.Air.Shared) _session.Air.Spare.CancelPass();
            _session.hands.GetComponent<Teammate>().Clear();
            _guest.GetComponent<Teammate>().Clear();
            _hostTire.Release();
            _guestTire.Release();
            _guest.LeavePit();
            _input.Flush();
            _guest.cam.cam.targetTexture = null;
            _root.SetActive(false);
            _hostBody.Visible = false;
            _session.playerCamera.cam.cullingMask = _hostMask;
            _session.Guest = null;
        }

        void LateUpdate()
        {
            if (!_session.Guest) return;
            _hostBody.Pose(new MechanicPose(_session.hands, _hostGrips));
            _guestBody.Pose(new MechanicPose(_guest, _guestGrips));
            _hostTire.Tick();
            _guestTire.Tick();
        }

        void OnDestroy()
        {
            if (_hostBody == null) return;
            Destroy(_suit); Destroy(_visor); Destroy(_stripe); Destroy(_orange); Destroy(_blue);
        }
    }
}
