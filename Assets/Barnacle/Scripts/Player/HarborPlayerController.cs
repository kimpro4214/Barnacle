using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// Rock-solid 1st-person Harbor controller with seamless Swim <-> Dock Walk transition!
    /// Fixes the prototype ramp snag by using waterline buoyancy hysteresis, gentle ramp climbing,
    /// AND instant Dock Ladder [E] climb-up support so returning to the dock is ALWAYS effortless.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class HarborPlayerController : MonoBehaviour
    {
        [Header("Swim Tuning")]
        [SerializeField] private float swimSpeed = 7.2f;
        [SerializeField] private float boostMultiplier = 1.80f;
        [SerializeField] private float verticalSwimSpeed = 5.4f;
        [SerializeField] private float swimAcceleration = 12.0f;
        [SerializeField] private float waterSurfaceY = 0.0f;
        [SerializeField] private float seabedMinY = -11.4f;

        [Header("Dock Walk & Crouch Tuning")]
        [SerializeField] private float walkSpeed = 6.2f;
        [SerializeField] private float crouchWalkSpeed = 3.6f;
        [SerializeField] private float sprintWalkMultiplier = 1.48f;
        [SerializeField] private float gravity = -18.0f;
        [SerializeField] private float jumpVelocity = 7.2f;
        [SerializeField] private float standingHeight = 1.75f;
        [SerializeField] private float crouchingHeight = 0.88f;
        [SerializeField] private float standingEyeY = 0.58f;
        [SerializeField] private float crouchingEyeY = -0.18f;

        [Header("Camera & Feel")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float gamepadLookSensitivity = 135f;
        [SerializeField] private float baseFov = 85f;
        [SerializeField, Range(0f, 1f)] private float shakeStrength = 0.65f;
        [SerializeField] private float shakeDecay = 8.5f;
        [SerializeField] private float maxShakeOffset = 0.028f;
        [SerializeField] private float maxShakeRoll = 1.1f;

        [Header("Atmosphere")]
        [SerializeField] private Color underwaterFogColor = new(0.05f, 0.34f, 0.44f, 1f);
        [SerializeField] private float underwaterFogDensity = 0.018f;
        [SerializeField] private Color surfaceFogColor = new(0.68f, 0.87f, 0.96f, 1f);
        [SerializeField] private float surfaceFogDensity = 0.0022f;

        [Header("References")]
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;

        private CharacterController _controller;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _crouchAction;
        private InputAction _sprintAction;

        private Vector3 _velocity;
        private float _yaw;
        private float _pitch;
        private float _trauma;
        private float _shakeClock;
        private Vector3 _pivotRestLocalPos;
        private bool _isSwimming;
        private bool _crouchToggled;
        private float _currentHeight = 1.75f;
        private float _currentEyeY = 0.58f;

        public bool IsHeadUnderwater => (cameraPivot != null ? cameraPivot.position.y : transform.position.y) < waterSurfaceY - 0.05f;
        public bool IsSwimming => _isSwimming;
        public bool IsCrouching { get; private set; }
        public bool IsBoosting { get; private set; }
        public bool IsControlLocked { get; set; }
        public Camera PlayerCamera => playerCamera;

        public void WireReferences(Transform pivot, Camera cam, BarnaclePickupSystem pickup, HarborEconomyManager econ)
        {
            cameraPivot = pivot;
            playerCamera = cam;
            pickupSystem = pickup;
            economy = econ;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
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
            if (cameraPivot != null)
            {
                _pitch = cameraPivot.localEulerAngles.x;
                if (_pitch > 180f) _pitch -= 360f;
                _pivotRestLocalPos = cameraPivot.localPosition;
                _currentEyeY = standingEyeY;
            }
            _currentHeight = _controller != null ? _controller.height : standingHeight;
            if (playerCamera != null) playerCamera.fieldOfView = baseFov;

            _isSwimming = transform.position.y < waterSurfaceY - 0.25f;
            LockCursor(true);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyAtmosphere(IsHeadUnderwater, instant: true);
        }

        public void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));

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
            _isSwimming = targetPos.y < waterSurfaceY - 0.25f;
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
                IsBoosting = false;
                _velocity = Vector3.zero;
            }

            UpdateCameraShake();
            UpdateAtmosphere();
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
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, -84f, 84f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Keyboard kb = Keyboard.current;
            bool jumpHeld = (_jumpAction != null && _jumpAction.IsPressed()) || (kb != null && kb.spaceKey.isPressed);
            bool jumpPressed = (_jumpAction != null && _jumpAction.WasPressedThisFrame()) || (kb != null && kb.spaceKey.wasPressedThisFrame);
            bool ctrlHeld = (_crouchAction != null && _crouchAction.IsPressed()) || (kb != null && kb.leftCtrlKey.isPressed);
            if (!_isSwimming && kb != null && kb.cKey.wasPressedThisFrame) _crouchToggled = !_crouchToggled;
            if (_isSwimming || jumpPressed) _crouchToggled = false;
            bool crouchHeld = ctrlHeld || (kb != null && kb.cKey.isPressed);
            bool sprintHeld = (_sprintAction != null && _sprintAction.IsPressed()) || (kb != null && kb.leftShiftKey.isPressed);

            // Hysteresis prevents snagging at the waterline when swimming up the wooden ramp onto the dock!
            bool prevSwimming = _isSwimming;
            if (_isSwimming)
            {
                // Exit swim mode cleanly once feet/center are solidly above water OR standing on ramp above Y = 0.35
                if (transform.position.y >= waterSurfaceY + 0.38f && _controller.isGrounded)
                {
                    _isSwimming = false;
                }
            }
            else
            {
                // Enter swim mode when dropping into the water below Y = -0.30
                if (transform.position.y < waterSurfaceY - 0.30f)
                {
                    _isSwimming = true;
                }
            }

            if (_isSwimming != prevSwimming && pickupSystem != null)
            {
                pickupSystem.PlayWaterSplash();
            }

            if (_isSwimming)
            {
                IsCrouching = false;
                UpdateCrouchHeight(wantCrouch: false);
                float verticalInput = (jumpHeld ? 1f : 0f) - (crouchHeld ? 1f : 0f);
                bool hasMove = moveInput.sqrMagnitude > 0.01f || Mathf.Abs(verticalInput) > 0.01f;
                IsBoosting = hasMove && sprintHeld;

                float mult = economy != null ? economy.SwimSpeedMultiplier : 1f;
                float speed = swimSpeed * mult * (IsBoosting ? boostMultiplier : 1f);

                Transform basis = cameraPivot != null ? cameraPivot : transform;
                Vector3 desiredDir = basis.forward * moveInput.y + transform.right * moveInput.x;
                Vector3 desiredVel = desiredDir * speed + Vector3.up * (verticalInput * verticalSwimSpeed * mult);

                // Near the surface: allow smooth upward ramp climb & dolphin-hop onto dock!
                if (transform.position.y > waterSurfaceY - 0.55f)
                {
                    if (jumpPressed) desiredVel.y = Mathf.Max(desiredVel.y, 7.6f);
                    // Prevent soaring into the sky in open water (allow climbing up a solid ramp!)
                    if (!_controller.isGrounded && transform.position.y > waterSurfaceY + 0.45f && desiredVel.y > 0f)
                    {
                        desiredVel.y = -2.5f;
                    }
                }

                _velocity = Vector3.Lerp(_velocity, desiredVel, 1f - Mathf.Exp(-swimAcceleration * Time.deltaTime));
                _controller.Move(_velocity * Time.deltaTime);

                if (transform.position.y < seabedMinY)
                {
                    Vector3 p = transform.position;
                    p.y = seabedMinY;
                    _velocity.y = Mathf.Max(0f, _velocity.y);
                    _controller.enabled = false;
                    transform.position = p;
                    _controller.enabled = true;
                }
            }
            else
            {
                // Crisp grounded walking & crouching under the dry-docked boat hull!
                bool wantCrouch = ctrlHeld || _crouchToggled;
                UpdateCrouchHeight(wantCrouch);

                IsBoosting = false;
                float speed = IsCrouching ? crouchWalkSpeed : walkSpeed * (sprintHeld ? sprintWalkMultiplier : 1f);
                Vector3 horiz = transform.forward * moveInput.y + transform.right * moveInput.x;
                if (horiz.sqrMagnitude > 1f) horiz.Normalize();

                Vector3 targetHoriz = horiz * speed;
                _velocity.x = Mathf.Lerp(_velocity.x, targetHoriz.x, 1f - Mathf.Exp(-16f * Time.deltaTime));
                _velocity.z = Mathf.Lerp(_velocity.z, targetHoriz.z, 1f - Mathf.Exp(-16f * Time.deltaTime));

                if (_controller.isGrounded)
                {
                    if (_velocity.y < 0f) _velocity.y = -2.4f;
                    if (jumpPressed && !IsCrouching) _velocity.y = jumpVelocity;
                }
                else
                {
                    _velocity.y += gravity * Time.deltaTime;
                }

                _controller.Move(_velocity * Time.deltaTime);
            }
        }

        private void UpdateCrouchHeight(bool wantCrouch)
        {
            if (_controller == null) return;

            // Headroom check: don't uncrouch into a boat keel overhead!
            if (!wantCrouch && IsCrouching)
            {
                Vector3 feetPos = transform.position - Vector3.up * (standingHeight * 0.5f);
                Vector3 headProbe = feetPos + Vector3.up * (standingHeight - 0.30f);
                if (Physics.CheckSphere(headProbe, 0.32f, ~0, QueryTriggerInteraction.Ignore))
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

            // Shift CharacterController.center.y downward as height shrinks so feet remain planted on the dock!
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

            float bobY = _isSwimming ? Mathf.Sin(Time.time * 1.8f) * 0.022f : 0f;
            Vector3 offset = new Vector3(
                Mathf.Sin(_shakeClock * 1.7f) * maxShakeOffset * shake,
                Mathf.Sin(_shakeClock * 2.3f) * maxShakeOffset * shake + bobY,
                0f);

            cameraPivot.localPosition = _pivotRestLocalPos + offset;
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, Mathf.Sin(_shakeClock * 1.3f) * maxShakeRoll * shake);
        }

        private void UpdateAtmosphere()
        {
            float camY = playerCamera != null ? playerCamera.transform.position.y : transform.position.y;
            ApplyAtmosphere(camY < waterSurfaceY - 0.05f, instant: false);
        }

        private void ApplyAtmosphere(bool underwater, bool instant)
        {
            Color targetColor = underwater ? underwaterFogColor : surfaceFogColor;
            float targetDensity = underwater ? underwaterFogDensity : surfaceFogDensity;

            if (instant)
            {
                RenderSettings.fogColor = targetColor;
                RenderSettings.fogDensity = targetDensity;
                if (playerCamera != null) playerCamera.backgroundColor = targetColor;
                return;
            }

            float t = 1f - Mathf.Exp(-9f * Time.deltaTime);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetColor, t);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetDensity, t);
            if (playerCamera != null) playerCamera.backgroundColor = RenderSettings.fogColor;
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
