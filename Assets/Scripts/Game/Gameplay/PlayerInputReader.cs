using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.Game.Gameplay
{
    /// <summary>
    /// Keyboard + mouse via the Input System: WASD/arrows move, cursor aims, left click attacks, Shift (or Caps Lock) shifts,
    /// right click or Q drops a bomb, SPACE dashes (Space Bar). Gamepad: left stick, right trigger fires, left trigger shifts,
    /// B (east) bombs, right shoulder dashes.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour, IPlayerInput
    {
        [SerializeField] private Camera aimCamera;

        private InputAction _move, _aim, _fire, _shift, _bomb, _dash;

        // 2026-12-01: on a touch screen the sticks and buttons of TouchControls stand in (the keyboard still works beside them).
        private static bool Touching => TouchControls.Active;

        public Vector2 Move => Touching && TouchControls.Move != Vector2.zero
            ? TouchControls.Move
            : Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
        /// <summary>
        /// The mouse is over a UI panel that takes clicks (the LAB's card list, milestone 12): clicks there don't fire or bomb.
        /// Set by that panel every frame; nothing else uses it.
        /// </summary>
        public static bool PointerOverUi { get; set; }

        public bool FireHeld => Touching ? TouchControls.AimHeld : _fire.IsPressed() && !PointerOverUi;
        public bool ShiftHeld => _shift.IsPressed() || Touching && TouchControls.ShiftHeld;
        public bool BombHeld => Touching ? TouchControls.BombHeld || _bomb.IsPressed() : _bomb.IsPressed() && !PointerOverUi;
        public bool DashHeld => _dash.IsPressed() || Touching && TouchControls.DashHeld;
        public Vector2 ScreenAim => _aim.ReadValue<Vector2>();

        public Vector2 AimWorld
        {
            get
            {
                // Touch: the aim stick points the way from your letter (it keeps the last way it pointed).
                if (Touching) return (Vector2)transform.position + TouchControls.Aim * 6f;
                Camera cam = aimCamera != null ? aimCamera : Camera.main;
                if (cam == null) return (Vector2)transform.position + (Vector2)transform.up;
                // Milestone 23: on the CRT's bent picture, the cursor points at what's drawn under it.
                Vector3 sp = Feel.CrtScreen.ScreenToPicture(ScreenAim);
                sp.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
                return cam.ScreenToWorldPoint(sp);
            }
        }

        private void Awake()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _aim = new InputAction("Aim", InputActionType.PassThrough, "<Pointer>/position", expectedControlType: "Vector2");
            _fire = new InputAction("Fire", InputActionType.Button, "<Mouse>/leftButton");
            _fire.AddBinding("<Gamepad>/rightTrigger");
            _shift = new InputAction("Shift", InputActionType.Button, "<Keyboard>/shift");
            _shift.AddBinding("<Gamepad>/leftTrigger");
            _bomb = new InputAction("Bomb", InputActionType.Button, "<Mouse>/rightButton");
            _bomb.AddBinding("<Keyboard>/q");
            _bomb.AddBinding("<Gamepad>/buttonEast");
            _dash = new InputAction("Dash", InputActionType.Button, "<Keyboard>/space");
            _dash.AddBinding("<Gamepad>/rightShoulder");
        }

        private void OnEnable()
        {
            _move.Enable();
            _aim.Enable();
            _fire.Enable();
            _shift.Enable();
            _bomb.Enable();
            _dash.Enable();
        }

        private void OnDisable()
        {
            _move.Disable();
            _aim.Disable();
            _fire.Disable();
            _shift.Disable();
            _bomb.Disable();
            _dash.Disable();
        }

        private void OnDestroy()
        {
            _move.Dispose();
            _aim.Dispose();
            _fire.Dispose();
            _shift.Dispose();
            _bomb.Dispose();
            _dash.Dispose();
        }
    }
}
