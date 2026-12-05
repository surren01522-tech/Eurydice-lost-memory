using Unity.Cinemachine;
using Eurydice.Gameplay.Interaction;
using Eurydice.Gameplay.UI;
using UnityEngine;

namespace Eurydice.Gameplay.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(EurydiceInputReader))]
    public sealed class EurydicePlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform cameraTarget;
        [SerializeField] private Animator animator;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 2f;
        [SerializeField, Min(0f)] private float runSpeed = 5.335f;
        [SerializeField, Min(0f)] private float acceleration = 16f;
        [SerializeField, Range(0.01f, 0.5f)] private float rotationSmoothTime = 0.12f;

        [Header("Air")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.0f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float glideGravity = -3.5f;
        [SerializeField, Min(0.1f)] private float glideSinkSpeed = 1.25f;
        [SerializeField, Min(1f)] private float glideRecovery = 18f;
        [SerializeField, Min(1f)] private float glideTurnSpeed = 110f;
        private Vector3 glideHeading;
        [SerializeField, Min(0f)] private float glideForwardSpeed = 7.4f;
        [SerializeField, Min(0f)] private float glideStartDelay = 0.15f;
        [SerializeField] private float terminalVelocity = -35f;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayers = ~0;
        [SerializeField] private float groundedOffset = -0.14f;
        [SerializeField, Min(0.01f)] private float groundedRadius = 0.28f;

        [Header("Grass Interaction")]
        [SerializeField, Min(0.1f)] private float grassInteractionRadius = 1.5f;
        [SerializeField, Range(0f, 0.6f)] private float grassBendStrength = 0.28f;
        [SerializeField, Range(0f, 0.2f)] private float grassRippleStrength = 0.055f;
        [SerializeField, Range(0f, 30f)] private float grassRippleSpeed = 14f;

        [Header("Camera")]
        [SerializeField] private bool rotateCameraTarget = true;
        [SerializeField, Range(0.01f, 2f)] private float lookSensitivity = 0.2f;
        [SerializeField] private float topClamp = 70f;
        [SerializeField] private float bottomClamp = -30f;

        [Header("Cross Fade States")]
        [SerializeField] private string idleState = "Idle Walk Run Blend";
        [SerializeField] private string moveState = "Idle Walk Run Blend";
        [SerializeField] private string jumpState = "JumpStart";
        [SerializeField] private string fallState = "InAir";
        [SerializeField] private string glideState = "Fly";
        [SerializeField] private string interactState = "";
        [SerializeField, Min(0f)] private float crossFadeDuration = 0.12f;

        private CharacterController _characterController;
        private EurydiceInputReader _input;
        private float _currentSpeed;
        private float _verticalVelocity;
        public Eurydice.Gameplay.Progression.EchoWindCircuit EchoCurrent { private get; set; }
        private float _rotationVelocity;
        private float _airTime;
        private float _cameraYaw;
        private float _cameraPitch;
        private bool _interactionLocked;
        private PlayerState _state;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        private static readonly int GrassInteractorPositionId = Shader.PropertyToID("_GrassInteractorPosition");
        private static readonly int GrassInteractionParamsId = Shader.PropertyToID("_GrassInteractionParams");

        public PlayerState State => _state;
        public GardenChair CurrentChair { get; private set; }
        public Animator CharacterAnimator => animator;
        public bool IsGrounded { get; private set; }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _input = GetComponent<EurydiceInputReader>();
            animator ??= GetComponentInChildren<Animator>();

            if (cameraTarget != null)
            {
                Vector3 angles = cameraTarget.rotation.eulerAngles;
                _cameraYaw = angles.y;
                _cameraPitch = angles.x;
            }
        }

        private void Start()
        {
            ChangeState(PlayerState.Idle, true);
        }

        private void Update()
        {
            if (GameOverlay.IsPaused || CurrentChair != null) return;
            CheckGrounded();
            if (_interactionLocked)
            {
                ApplyGravityAndMove(Vector3.zero);
                UpdateGrassInteraction();
                return;
            }

            Vector3 moveDirection = CalculateMoveDirection(_input.Move);
            UpdateRotation(moveDirection);
            UpdateVerticalMovement();
            UpdateMovementState(moveDirection);
            ApplyGravityAndMove(moveDirection);
            UpdateGrassInteraction();
        }

        private void UpdateGrassInteraction()
        {
            float movement = Mathf.Clamp01(_currentSpeed / Mathf.Max(walkSpeed, 0.01f));
            float groundedStrength = IsGrounded ? Mathf.Lerp(0.12f, 1f, movement) : 0.08f;
            Shader.SetGlobalVector(GrassInteractorPositionId, transform.position);
            Shader.SetGlobalVector(GrassInteractionParamsId, new Vector4(
                grassInteractionRadius,
                grassBendStrength * groundedStrength,
                grassRippleStrength * groundedStrength,
                grassRippleSpeed));
        }

        private void OnDisable()
        {
            if (CurrentChair != null) CurrentChair.Release();
            Shader.SetGlobalVector(GrassInteractionParamsId, Vector4.zero);
        }

        private void LateUpdate()
        {
            if (GameOverlay.IsPaused || !rotateCameraTarget || cameraTarget == null)
            {
                return;
            }

            Vector2 look = _input.Look;
            if (look.sqrMagnitude > 0.001f)
            {
                float sensitivity = lookSensitivity * GamePreferences.LookMultiplier;
                _cameraYaw += look.x * sensitivity;
                _cameraPitch += look.y * sensitivity * (GamePreferences.InvertY ? 1f : -1f);
            }

            _cameraPitch = Mathf.Clamp(_cameraPitch, bottomClamp, topClamp);
            cameraTarget.rotation = Quaternion.Euler(_cameraPitch, _cameraYaw, 0f);
        }

        public bool TakeSeat(GardenChair chair)
        {
            if (!chair || CurrentChair || !isActiveAndEnabled || !IsGrounded || _interactionLocked ||
                !_characterController.enabled || !animator || !animator.isActiveAndEnabled) return false;

            CurrentChair = chair;
            _currentSpeed = _verticalVelocity = _rotationVelocity = _airTime = 0f;
            _state = PlayerState.Seated;
            animator.SetFloat(SpeedId, 0f);
            animator.SetFloat(MotionSpeedId, 1f);
            _characterController.enabled = false;
            UpdateGrassInteraction();
            return true;
        }

        public void LeaveSeat(GardenChair chair, Vector3 position)
        {
            if (CurrentChair != chair) return;
            CurrentChair = null;
            transform.position = position;
            _characterController.enabled = true;
            _verticalVelocity = -2f;
            if (isActiveAndEnabled) ChangeState(PlayerState.Idle, true);
        }

        public void PlayInteraction(float lockDuration)
        {
            PlayInteraction(interactState, lockDuration);
        }

        public void PlayInteraction(string stateName, float lockDuration)
        {
            if (!isActiveAndEnabled || _interactionLocked || CurrentChair != null)
            {
                return;
            }

            StartCoroutine(InteractionRoutine(stateName, lockDuration));
        }

        private System.Collections.IEnumerator InteractionRoutine(string stateName, float duration)
        {
            _interactionLocked = true;
            _currentSpeed = 0f;
            _state = PlayerState.Interact;
            if (animator != null && !string.IsNullOrWhiteSpace(stateName))
            {
                animator.CrossFadeInFixedTime(stateName, crossFadeDuration);
            }
            yield return new WaitForSeconds(Mathf.Max(0f, duration));
            _interactionLocked = false;
            ChangeState(IsGrounded ? PlayerState.Idle : PlayerState.Fall, true);
        }

        private void CheckGrounded()
        {
            Vector3 center = transform.position + Vector3.up * groundedOffset;
            IsGrounded = Physics.CheckSphere(center, groundedRadius, groundLayers, QueryTriggerInteraction.Ignore);

            if (IsGrounded)
            {
                _airTime = 0f;
                if (_verticalVelocity < 0f)
                {
                    _verticalVelocity = -2f;
                }
            }
            else
            {
                _airTime += Time.deltaTime;
            }
        }

        private Vector3 CalculateMoveDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.001f)
            {
                return Vector3.zero;
            }

            Transform view = ResolveMovementView();
            Vector3 forward = view != null ? Vector3.ProjectOnPlane(view.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.Cross(Vector3.ProjectOnPlane(view.right, Vector3.up), Vector3.up);

            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return (forward * input.y + right * input.x).normalized;
        }

        private Transform ResolveMovementView()
        {
            if (cameraTransform != null && cameraTransform.gameObject.activeInHierarchy)
                return cameraTransform;

            Camera main = Camera.main;
            if (main != null && main.TryGetComponent(out CinemachineBrain mainBrain) && mainBrain.isActiveAndEnabled)
                return main.transform;

            for (int i = 0; i < CinemachineBrain.ActiveBrainCount; i++)
            {
                Camera output = CinemachineBrain.GetActiveBrain(i).OutputCamera;
                if (output != null && output.isActiveAndEnabled && output.gameObject.scene == gameObject.scene)
                    return output.transform;
            }

            return main != null ? main.transform : cameraTarget;
        }

        private void UpdateRotation(Vector3 moveDirection)
        {
            if (moveDirection.sqrMagnitude < 0.001f)
            {
                return;
            }

            float targetRotation = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
            float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetRotation, ref _rotationVelocity, rotationSmoothTime);
            transform.rotation = Quaternion.Euler(0f, rotation, 0f);
        }

        private void UpdateVerticalMovement()
        {
            if (IsGrounded && _input.JumpPressedThisFrame)
            {
                _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                ChangeState(PlayerState.Jump);
                return;
            }

            bool canGlide = !IsGrounded && _verticalVelocity <= 0f && _airTime >= glideStartDelay && _input.JumpHeld;
            if (canGlide)
            {
                // Ease into the slower descent only when the ground falls away under the cape.
                const float probeRadius = 0.12f;
                const float probeOffset = 0.2f;
                const float fullGlideHeight = 4f;
                Vector3 origin = transform.position + Vector3.up * (probeOffset + probeRadius);
                float clearance = Physics.SphereCast(origin, probeRadius, Vector3.down, out RaycastHit ground,
                    fullGlideHeight + probeOffset, groundLayers, QueryTriggerInteraction.Ignore)
                    ? ground.distance - probeOffset : fullGlideHeight;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, fullGlideHeight, clearance));
                float sinkSpeed = Mathf.Lerp(glideSinkSpeed, glideSinkSpeed * 0.48f, blend);
                float rate = _verticalVelocity < -sinkSpeed ? glideRecovery : Mathf.Abs(glideGravity);
                _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, -sinkSpeed, rate * Time.deltaTime);
            }
            else
            {
                _verticalVelocity = Mathf.Max(_verticalVelocity + gravity * Time.deltaTime, terminalVelocity);
            }
        }

        private void UpdateMovementState(Vector3 moveDirection)
        {
            if (!IsGrounded)
            {
                if (_verticalVelocity > 0f)
                {
                    ChangeState(PlayerState.Jump);
                }
                else if (_input.JumpHeld && _airTime >= glideStartDelay)
                {
                    ChangeState(PlayerState.Glide);
                }
                else
                {
                    ChangeState(PlayerState.Fall);
                }

                return;
            }

            ChangeState(moveDirection.sqrMagnitude > 0.001f ? PlayerState.Move : PlayerState.Idle);
        }

        private void ApplyGravityAndMove(Vector3 moveDirection)
        {
            float targetSpeed = moveDirection.sqrMagnitude > 0.001f
                ? (_input.SprintHeld ? runSpeed : walkSpeed)
                : 0f;
            if (_state == PlayerState.Glide)
            {
                targetSpeed = Mathf.Max(targetSpeed, glideForwardSpeed);
                if (moveDirection.sqrMagnitude < 0.001f)
                {
                    moveDirection = glideHeading;
                }
                glideHeading = Vector3.RotateTowards(glideHeading, moveDirection.normalized,
                    glideTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f).normalized;
                moveDirection = glideHeading;
            }

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * Time.deltaTime);
            if (animator != null)
            {
                animator.SetFloat(SpeedId, _currentSpeed, 0.1f, Time.deltaTime);
                animator.SetFloat(MotionSpeedId, targetSpeed > 0f ? 1f : 0f);
            }
            Vector3 velocity = moveDirection * _currentSpeed + Vector3.up * _verticalVelocity;
            if (_state == PlayerState.Glide)
                velocity.y = DistrictUpdraft.Lift(this, velocity.y);
            if (_state == PlayerState.Glide && EchoCurrent != null)
                velocity = EchoCurrent.CurrentVelocity(transform.position, velocity);
            _characterController.Move(velocity * Time.deltaTime);
        }

        private void ChangeState(PlayerState nextState, bool force = false)
        {
            if (!force && _state == nextState)
            {
                return;
            }

            if (nextState == PlayerState.Glide) glideHeading = transform.forward;
            _state = nextState;
            if (animator == null)
            {
                return;
            }

            string stateName = nextState switch
            {
                PlayerState.Idle => idleState,
                PlayerState.Move => moveState,
                PlayerState.Jump => jumpState,
                PlayerState.Fall => fallState,
                PlayerState.Glide => glideState,
                PlayerState.Interact => interactState,
                _ => idleState
            };

            if (!string.IsNullOrWhiteSpace(stateName))
            {
                animator.CrossFadeInFixedTime(stateName, crossFadeDuration);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * groundedOffset, groundedRadius);
        }
    }
}
