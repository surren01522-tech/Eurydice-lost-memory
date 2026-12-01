using UnityEngine;
using UnityEngine.InputSystem;
using Eurydice.Gameplay.UI;

namespace Eurydice.Gameplay.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInput))]
    public sealed class EurydiceInputReader : MonoBehaviour
    {
        private PlayerInput _playerInput;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _interactAction;
        private InputAction _seatTalk, _seatDrink, _seatEat;

        public Vector2 Move => _moveAction?.ReadValue<Vector2>() ?? Vector2.zero;
        public Vector2 Look => _lookAction?.ReadValue<Vector2>() ?? Vector2.zero;
        public bool JumpPressedThisFrame => _jumpAction?.WasPressedThisFrame() ?? false;
        public bool JumpHeld => _jumpAction?.IsPressed() ?? false;
        public bool SprintHeld => _sprintAction?.IsPressed() ?? false;
        public bool InteractPressedThisFrame => _interactAction?.WasPressedThisFrame() ?? false;

        public int SeatedReactionThisFrame
        {
            get
            {
                if (_seatTalk?.WasPressedThisFrame() == true) return 1;
                if (_seatDrink?.WasPressedThisFrame() == true) return 2;
                return _seatEat?.WasPressedThisFrame() == true ? 3 : 0;
            }
        }

        private void OnEnable()
        {
            SetCursorLocked(!GameOverlay.IsPaused);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && isActiveAndEnabled)
            {
                SetCursorLocked(!GameOverlay.IsPaused);
            }
        }

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
            _moveAction = FindRequiredAction("Move");
            _lookAction = FindRequiredAction("Look");
            _jumpAction = FindRequiredAction("Jump");
            _sprintAction = FindRequiredAction("Sprint");
            _interactAction = FindRequiredAction("Interact");
            _seatTalk = _playerInput.actions?.FindAction("SeatTalk");
            _seatDrink = _playerInput.actions?.FindAction("SeatDrink");
            _seatEat = _playerInput.actions?.FindAction("SeatEat");
        }

        private InputAction FindRequiredAction(string actionName)
        {
            InputAction action = _playerInput.actions?.FindAction(actionName, false);
            if (action == null)
            {
                Debug.LogError($"Input action '{actionName}' is missing on {name}.", this);
            }

            return action;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
