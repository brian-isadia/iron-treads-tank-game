using UnityEngine;
using UnityEngine.InputSystem;

namespace IronTreads.Runtime.Input
{
    public readonly struct TankControlFrame
    {
        public readonly Vector2 MoveAxis;
        public readonly Vector2 AimAxis;
        public readonly bool HasPointerWorldAim;
        public readonly Vector3 PointerWorldAim;
        public readonly bool FireHeld;
        public readonly bool SwitchShellPressed;
        public readonly bool PausePressed;

        public TankControlFrame(
            Vector2 moveAxis,
            Vector2 aimAxis,
            bool hasPointerWorldAim,
            Vector3 pointerWorldAim,
            bool fireHeld,
            bool switchShellPressed,
            bool pausePressed)
        {
            MoveAxis = moveAxis;
            AimAxis = aimAxis;
            HasPointerWorldAim = hasPointerWorldAim;
            PointerWorldAim = pointerWorldAim;
            FireHeld = fireHeld;
            SwitchShellPressed = switchShellPressed;
            PausePressed = pausePressed;
        }
    }

    /// <summary>
    /// Unifies Unity Input System actions (Gamepad / Keyboard & Mouse) with Android dual on-screen joysticks
    /// and HUD fire/shell-toggle buttons into a single per-frame TankControlFrame.
    /// </summary>
    public sealed class TankInputRouter : MonoBehaviour
    {
        [Header("Unity Input System")]
        public InputActionAsset inputActions;
        public Camera aimCamera;

        [Header("Mobile On-Screen Controls")]
        public VirtualJoystick leftMoveStick;
        public VirtualJoystick rightAimStick;

        private InputAction _moveAction;
        private InputAction _aimAction;
        private InputAction _pointerAimAction;
        private InputAction _fireAction;
        private InputAction _switchShellAction;
        private InputAction _pauseAction;

        private bool _uiFireHeld;
        private bool _uiSwitchShellQueued;
        private bool _uiPauseQueued;
        private Vector2 _lastPointerPos;
        private bool _pointerMovedRecently;
        private Plane _groundPlane = new Plane(Vector3.up, Vector3.zero);

        public TankControlFrame CurrentFrame { get; private set; }

        private void Awake()
        {
            if (aimCamera == null)
            {
                aimCamera = Camera.main;
            }

            BindActions();
        }

        private void OnEnable()
        {
            if (inputActions != null)
            {
                inputActions.Enable();
            }
        }

        private void OnDisable()
        {
            if (inputActions != null)
            {
                inputActions.Disable();
            }
        }

        public void SetUiFireHeld(bool held)
        {
            _uiFireHeld = held;
        }

        public void QueueUiSwitchShell()
        {
            _uiSwitchShellQueued = true;
        }

        public void QueueUiPause()
        {
            _uiPauseQueued = true;
        }

        private void BindActions()
        {
            if (inputActions == null)
            {
                return;
            }

            InputActionMap combat = inputActions.FindActionMap("Combat", throwIfNotFound: false);
            if (combat == null)
            {
                return;
            }

            _moveAction = combat.FindAction("Move", throwIfNotFound: false);
            _aimAction = combat.FindAction("Aim", throwIfNotFound: false);
            _pointerAimAction = combat.FindAction("PointerAim", throwIfNotFound: false);
            _fireAction = combat.FindAction("Fire", throwIfNotFound: false);
            _switchShellAction = combat.FindAction("SwitchShell", throwIfNotFound: false);
            _pauseAction = combat.FindAction("Pause", throwIfNotFound: false);
        }

        private void Update()
        {
            Vector2 move = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            if (leftMoveStick != null && leftMoveStick.Value.sqrMagnitude > 0.001f)
            {
                move = leftMoveStick.Value;
            }

            Vector2 aim = _aimAction != null ? _aimAction.ReadValue<Vector2>() : Vector2.zero;
            bool stickAimActive = false;
            if (rightAimStick != null && rightAimStick.Value.sqrMagnitude > 0.001f)
            {
                aim = rightAimStick.Value;
                stickAimActive = true;
                _pointerMovedRecently = false;
            }
            else if (aim.sqrMagnitude > 0.001f)
            {
                stickAimActive = true;
                _pointerMovedRecently = false;
            }

            bool hasWorldAim = false;
            Vector3 worldAim = Vector3.zero;
            if (!stickAimActive && _pointerAimAction != null && !Application.isMobilePlatform)
            {
                Vector2 pointerPos = _pointerAimAction.ReadValue<Vector2>();
                if ((pointerPos - _lastPointerPos).sqrMagnitude > 4f)
                {
                    _lastPointerPos = pointerPos;
                    _pointerMovedRecently = true;
                }

                if (_pointerMovedRecently)
                {
                    if (aimCamera == null)
                    {
                        aimCamera = Camera.main;
                    }

                    if (aimCamera != null)
                    {
                        Ray ray = aimCamera.ScreenPointToRay(new Vector3(pointerPos.x, pointerPos.y, 0f));
                        if (_groundPlane.Raycast(ray, out float enter))
                        {
                            worldAim = ray.GetPoint(enter);
                            hasWorldAim = true;
                        }
                    }
                }
            }

            bool actionFire = _fireAction != null && _fireAction.IsPressed();
            bool autoFire = rightAimStick != null && rightAimStick.IsAutoFireActive;
            bool fireHeld = actionFire || _uiFireHeld || autoFire;

            bool switchShell = (_switchShellAction != null && _switchShellAction.WasPressedThisFrame()) || _uiSwitchShellQueued;
            bool pause = (_pauseAction != null && _pauseAction.WasPressedThisFrame()) || _uiPauseQueued;

            _uiSwitchShellQueued = false;
            _uiPauseQueued = false;

            CurrentFrame = new TankControlFrame(
                Vector2.ClampMagnitude(move, 1f),
                Vector2.ClampMagnitude(aim, 1f),
                hasWorldAim,
                worldAim,
                fireHeld,
                switchShell,
                pause);
        }
    }
}
