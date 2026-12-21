using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// 100% Land First-Person Shipyard Controller (Quadrillion Carrots feel):
    /// - Crisp walking, sprinting (Shift), jumping (Space), and smooth Crouch (Ctrl hold / C toggle)
    ///   with overhead headroom check so you can crawl cleanly underneath every dry-docked keel!
    /// - Supports Drink Speed/Jump Buffs AND Blast Cannon impulse jumping onto upper scaffolding!
    /// - Zero underwater/oxygen friction: falling into the scenic harbor water smoothly returns you to dry land.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HarborPlayerController : MonoBehaviour
    {
        [Header("Shipyard Walk, Jump & Crouch")]
        [SerializeField] private float walkSpeed = 6.8f;
        [SerializeField] private float crouchWalkSpeed = 3.8f;
        [SerializeField] private float sprintWalkMultiplier = 1.52f;
        [SerializeField] private float gravity = -20.0f;
        [SerializeField] private float jumpVelocity = 7.8f;
        [SerializeField] private float standingHeight = 1.75f;
        [SerializeField] private float crouchingHeight = 0.88f;
        [SerializeField] private float standingEyeY = 0.58f;
        [SerializeField] private float crouchingEyeY = -0.18f;
        [SerializeField] private float waterRescueY = -2.2f;

        [Header("Camera & Feel")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float gamepadLookSensitivity = 135f;
        [SerializeField] private float baseFov = 82f;
        [SerializeField, Range(0f, 1f)] private float shakeStrength = 0.65f;
        [SerializeField] private float shakeDecay = 8.5f;
        [SerializeField] private float maxShakeOffset = 0.028f;
        [SerializeField] private float maxShakeRoll = 1.1f;

        [Header("References")]
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;

        private CharacterController _controller;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _crouchAction;
        private InputAction _sprintAction;

        private Vector3 _velocity;
        private Vector3 _lastSafeGroundedPos;
        private float _yaw;
        private float _pitch;
        private float _trauma;
        private float _shakeClock;
        private Vector3 _pivotRestLocalPos;
        private bool _crouchToggled;
        private float _currentHeight = 1.75f;
        private float _currentEyeY = 0.58f;

        public bool IsCrouching { get; private set; }
        public bool IsControlLocked { get; set; }
        public Camera PlayerCamera => playerCamera;

        public void WireReferences(Transform pivot, Camera cam, BarnaclePickupSystem pickup, HarborEconomyManager econ, HarborVitalsAndBag vitals = null)
        {
            cameraPivot = pivot;
            playerCamera = cam;
            pickupSystem = pickup;
            economy = econ;
            vitalsAndBag = vitals;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (vitalsAndBag == null) vitalsAndBag = GetComponent<HarborVitalsAndBag>();
            if (InputSystem.actions != null)
            {
                _moveAction = InputSystem.actions.FindAction("Player/Move");
                _lookAction = InputSystem.actions.FindAction("Player/Look");
                _jumpAction = InputSystem.actions.FindAction("Player/Jump");
                _crouchAction = InputSystem.actions.FindAction("Player/Crouch");
                _sprintAction = InputSystem.actions.FindAction("Player/Sprint");
            }
        }

        private void Start()
        {
            _yaw = transform.eulerAngles.y;
            _lastSafeGroundedPos = transform.position;
            if (cameraPivot != null)
            {
                _pitch = cameraPivot.localEulerAngles.x;
                if (_pitch > 180f) _pitch -= 360f;
                _pivotRestLocalPos = cameraPivot.localPosition;
                _currentEyeY = standingEyeY;
            }
            _currentHeight = _controller != null ? _controller.height : standingHeight;
            if (playerCamera != null) playerCamera.fieldOfView = baseFov;

            LockCursor(true);
        }

        public void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));

        /// <summary>Supports Blast Cannon rocket-jumping & shipyard jump pads!</summary>
        public void AddImpulse(Vector3 impulse)
        {
            _velocity += impulse;
            _velocity.y = Mathf.Clamp(_velocity.y, -25f, 18f);
        }

        public void TeleportTo(Vector3 targetPos, float targetYaw)
        {
            _controller.enabled = false;
            transform.position = targetPos;
            _yaw = targetYaw;
            _pitch = 4f;
            _velocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _controller.enabled = true;
            _lastSafeGroundedPos = targetPos;
        }

        private void Update()
        {
            bool blocked = (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)) || IsControlLocked;

            if (!blocked)
            {
                HandleCursorToggle();
                HandleLook();
                HandleMovement();
            }
            else
            {
                _velocity = Vector3.zero;
            }

            UpdateCameraShake();
        }

        private void HandleCursorToggle()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            else if (Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor(true);
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 lookDelta = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (mouse != null) lookDelta += mouse.delta.ReadValue() * mouseSensitivity;

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.sqrMagnitude > 0.01f) lookDelta += stick * (gamepadLookSensitivity * Time.deltaTime);
            }
            else if (mouse == null && _lookAction != null)
            {
                lookDelta += _lookAction.ReadValue<Vector2>() * mouseSensitivity;
            }

            _yaw += lookDelta.x;
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Keyboard kb = Keyboard.current;
            bool jumpPressed = (_jumpAction != null && _jumpAction.WasPressedThisFrame()) || (kb != null && kb.spaceKey.wasPressedThisFrame);
            bool ctrlHeld = (_crouchAction != null && _crouchAction.IsPressed()) || (kb != null && kb.leftCtrlKey.isPressed);
            if (kb != null && kb.cKey.wasPressedThisFrame) _crouchToggled = !_crouchToggled;
            if (jumpPressed) _crouchToggled = false;
            bool sprintHeld = (_sprintAction != null && _sprintAction.IsPressed()) || (kb != null && kb.leftShiftKey.isPressed);

            bool wantCrouch = ctrlHeld || _crouchToggled;
            UpdateCrouchHeight(wantCrouch);

            float econSpeed = economy != null ? economy.MoveSpeedMultiplier : 1f;
            float drinkSpeed = vitalsAndBag != null ? vitalsAndBag.DrinkMoveSpeedMult : 1f;
            float speed = (IsCrouching ? crouchWalkSpeed : walkSpeed * (sprintHeld ? sprintWalkMultiplier : 1f)) * econSpeed * drinkSpeed;

            Vector3 horiz = transform.forward * moveInput.y + transform.right * moveInput.x;
            if (horiz.sqrMagnitude > 1f) horiz.Normalize();

            Vector3 targetHoriz = horiz * speed;
            float accel = _controller.isGrounded ? 18f : 7f;
            _velocity.x = Mathf.Lerp(_velocity.x, targetHoriz.x, 1f - Mathf.Exp(-accel * Time.deltaTime));
            _velocity.z = Mathf.Lerp(_velocity.z, targetHoriz.z, 1f - Mathf.Exp(-accel * Time.deltaTime));

            if (_controller.isGrounded)
            {
                if (transform.position.y > 0.6f) _lastSafeGroundedPos = transform.position;
                if (_velocity.y < 0f) _velocity.y = -2.4f;
                if (jumpPressed && !IsCrouching)
                {
                    float jumpMult = (economy != null ? economy.JumpMultiplier : 1f) * (vitalsAndBag != null ? vitalsAndBag.DrinkJumpMult : 1f);
                    _velocity.y = jumpVelocity * jumpMult;
                }
            }
            else
            {
                _velocity.y += gravity * Time.deltaTime;
            }

            _controller.Move(_velocity * Time.deltaTime);

            // Safety rescue if the player accidentally hops off a dock edge into the scenic bay
            if (transform.position.y < waterRescueY)
            {
                if (pickupSystem != null) pickupSystem.PlayWaterSplash();
                TeleportTo(_lastSafeGroundedPos + Vector3.up * 0.4f, _yaw);
                vitalsAndBag?.ShowBanner("Splashed into the bay — climbed right back onto the dock!", 2.0f);
            }
        }

        private void UpdateCrouchHeight(bool wantCrouch)
        {
            if (_controller == null) return;

            if (!wantCrouch && IsCrouching)
            {
                Vector3 feetPos = transform.position - Vector3.up * (standingHeight * 0.5f);
                Vector3 headProbe = feetPos + Vector3.up * (standingHeight - 0.30f);
                if (Physics.CheckSphere(headProbe, 0.30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    wantCrouch = true;
                }
            }

            IsCrouching = wantCrouch;
            float targetH = wantCrouch ? crouchingHeight : standingHeight;
            float targetEye = wantCrouch ? crouchingEyeY : standingEyeY;
            float lerp = 1f - Mathf.Exp(-14f * Time.deltaTime);

            _currentHeight = Mathf.Lerp(_currentHeight, targetH, lerp);
            _currentEyeY = Mathf.Lerp(_currentEyeY, targetEye, lerp);

            _controller.height = _currentHeight;
            _controller.center = new Vector3(0f, -(standingHeight - _currentHeight) * 0.5f, 0f);
            _pivotRestLocalPos.y = _currentEyeY;
        }

        private void UpdateCameraShake()
        {
            if (cameraPivot == null) return;
            float dt = Time.unscaledDeltaTime;
            if (_trauma > 0f) _trauma = Mathf.Max(0f, _trauma - shakeDecay * dt);

            float shake = _trauma * _trauma * shakeStrength;
            _shakeClock += dt * 42f;

            Vector3 offset = new Vector3(
                Mathf.Sin(_shakeClock * 1.7f) * maxShakeOffset * shake,
                Mathf.Sin(_shakeClock * 2.3f) * maxShakeOffset * shake,
                0f);

            cameraPivot.localPosition = _pivotRestLocalPos + offset;
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, Mathf.Sin(_shakeClock * 1.3f) * maxShakeRoll * shake);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnDisable()
        {
            _trauma = 0f;
            if (cameraPivot != null) cameraPivot.localPosition = _pivotRestLocalPos;
        }
    }
}
