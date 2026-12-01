using UnityEngine;
using UnityEngine.InputSystem;

namespace GameOff.SmokeTest
{
    /// <summary>
    /// Moves the sprite with WASD / arrow keys and cycles its colour with Space (Input System).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SmokeTestPlayer : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _speed = 5f;

        private InputAction _move;
        private InputAction _cycleColor;
        private SpriteRenderer _renderer;
        private ColorCycler _cycler;

        public ColorCycler Cycler => _cycler;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _cycler = new ColorCycler();
            _renderer.color = _cycler.Current;

            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");

            _cycleColor = new InputAction("CycleColor", InputActionType.Button, "<Keyboard>/space");
            _cycleColor.performed += OnCycleColor;
        }

        private void OnEnable()
        {
            _move.Enable();
            _cycleColor.Enable();
        }

        private void OnDisable()
        {
            _move.Disable();
            _cycleColor.Disable();
        }

        private void OnDestroy()
        {
            _cycleColor.performed -= OnCycleColor;
            _move.Dispose();
            _cycleColor.Dispose();
        }

        private void Update()
        {
            Vector2 input = _move.ReadValue<Vector2>();
            transform.position += (Vector3)(input * (_speed * Time.deltaTime));
        }

        private void OnCycleColor(InputAction.CallbackContext _)
        {
            _renderer.color = _cycler.Next();
        }
    }
}
