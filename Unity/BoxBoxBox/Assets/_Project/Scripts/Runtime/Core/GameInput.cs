using UnityEngine;
using UnityEngine.InputSystem;

namespace BoxBoxBox
{
    /// <summary>
    /// All player input in one place. Actions are created in code so the
    /// bindings stay readable and easy to change; later a network layer can
    /// replace this with replicated intents without touching gameplay code.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameInput : MonoBehaviour
    {
        public static GameInput I { get; private set; }

        public float mouseSensitivity = 0.075f;

        InputAction _move, _look, _sprint, _jump, _crouch, _interact, _use, _throw, _cancel, _reset, _pause;
        public bool Blocked { get; set; }

        /// <summary>Scripted input (automated play tests). When set, it replaces the devices.</summary>
        public sealed class SimInput
        {
            public Vector2 move, look;
            public bool sprint, interact, use, throwKey, cancel, reset;
        }
        public static SimInput Sim;
        internal bool Remote { get; set; }
        int _held, _pressed, _previous, _down;
        Vector2 _moveRemote, _lookPending, _lookRemote;
        float _lastPacket;
        RemoteThrowGate _remoteThrow;

        internal void Feed(Vector2 move, Vector2 look, int held, int pressed)
        {
            _moveRemote = Vector2.ClampMagnitude(move, 1f);
            _lookPending += look;
            held = _remoteThrow.Filter(held, 0, true);
            _pressed |= pressed & held;
            _held = held;
            _lastPacket = Time.unscaledTime;
        }

        internal void Flush()
        {
            _remoteThrow = default;
            ClearRemote();
        }

        internal void InterruptRemote()
        {
            if (!Remote) return;
            int buttons = _previous | _held;
            bool cancel = _eThrowUp || (buttons & RemoteThrowGate.Throw) != 0;
            _remoteThrow.Interrupt(buttons);
            ClearRemote();
            _eCancel = cancel;
        }

        void ClearRemote()
        {
            _held = _previous = _pressed = _down = 0;
            _moveRemote = _lookPending = _lookRemote = Vector2.zero;
            _eInteract = _eUseDown = _eUseUp = _eThrowUp = _eCancel = false;
        }

        void SampleRemote()
        {
            if (Time.unscaledTime - _lastPacket > .4f)
            {
                // Never replay buffered clicks or aim after a long frame.
                InterruptRemote();
                return;
            }
            _down = _pressed | (_held & ~_previous);
            int up = _previous & ~_held;
            _eInteract = (_down & 8) != 0;
            _eUseDown = (_down & 16) != 0;
            _eUseUp = (up & 16) != 0;
            _eThrowUp = (up & 32) != 0;
            _eCancel = (_down & 64) != 0;
            _previous = _held;
            _pressed = 0;
            _lookRemote = _lookPending;
            _lookPending = Vector2.zero;
        }
        bool _pInteract, _pUse, _pThrow, _pCancel, _pReset;
        bool _eInteract, _eUseDown, _eUseUp, _eThrowUp, _eCancel, _eReset;

        public Vector2 Move => Blocked ? Vector2.zero : Remote ? _moveRemote : Sim != null ? Vector2.ClampMagnitude(Sim.move, 1f) : Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
        public Vector2 Look => Blocked ? Vector2.zero : Remote ? _lookRemote : Sim != null ? Sim.look : _look.ReadValue<Vector2>() * mouseSensitivity;
        public bool Sprint => !Blocked && (Remote ? (_previous & 1) != 0 : Sim != null ? Sim.sprint : _sprint.IsPressed());
        public bool JumpDown => !Blocked && (Remote ? (_down & 2) != 0 : Sim == null && _jump.WasPressedThisFrame());
        public bool Crouch => !Blocked && (Remote ? (_previous & 4) != 0 : Sim == null && _crouch.IsPressed());
        public bool InteractDown => !Blocked && (Remote || Sim != null ? _eInteract : _interact.WasPressedThisFrame());
        public bool UseDown => !Blocked && (Remote || Sim != null ? _eUseDown : _use.WasPressedThisFrame());
        public bool UseHeld => !Blocked && (Remote ? (_previous & 16) != 0 : Sim != null ? Sim.use : _use.IsPressed());
        public bool UseUp => !Blocked && (Remote || Sim != null ? _eUseUp : _use.WasReleasedThisFrame());
        public bool ThrowHeld => !Blocked && (Remote ? (_previous & 32) != 0 : Sim != null ? Sim.throwKey : _throw.IsPressed());
        public bool ThrowUp => !Blocked && (Remote || Sim != null ? _eThrowUp : _throw.WasReleasedThisFrame());
        public bool CancelDown => !Blocked && (Remote || Sim != null ? _eCancel : _cancel.WasPressedThisFrame());
        public bool ResetDown => !Remote && (Sim != null ? _eReset : _reset.WasPressedThisFrame());
        public bool PauseDown => !Remote && Sim == null && _pause.WasPressedThisFrame();

        void Update()
        {
            if (Remote) { SampleRemote(); return; }
            if (Sim == null) return;
            _eInteract = Sim.interact && !_pInteract; _pInteract = Sim.interact;
            _eUseDown = Sim.use && !_pUse; _eUseUp = !Sim.use && _pUse; _pUse = Sim.use;
            _eThrowUp = !Sim.throwKey && _pThrow; _pThrow = Sim.throwKey;
            _eCancel = Sim.cancel && !_pCancel; _pCancel = Sim.cancel;
            _eReset = Sim.reset && !_pReset; _pReset = Sim.reset;
        }

        void Awake()
        {
            if (Remote) return;
            I = this;
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddBinding("<Gamepad>/leftStick");
            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            _sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            _jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _crouch = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            _crouch.AddBinding("<Keyboard>/c");
            _interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _use = new InputAction("Use", InputActionType.Button, "<Mouse>/leftButton");
            _throw = new InputAction("Throw", InputActionType.Button, "<Keyboard>/q");
            _cancel = new InputAction("Cancel", InputActionType.Button, "<Mouse>/rightButton");
            _reset = new InputAction("Reset", InputActionType.Button, "<Keyboard>/r");
            _pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            foreach (var a in All()) a.Enable();
        }

        InputAction[] All() => new[] { _move, _look, _sprint, _jump, _crouch, _interact, _use, _throw, _cancel, _reset, _pause };

        void OnDestroy()
        {
            if (Remote) return;
            foreach (var a in All()) { a.Disable(); a.Dispose(); }
            if (I == this) I = null;
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
