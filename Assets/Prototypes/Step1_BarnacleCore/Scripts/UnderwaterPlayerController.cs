using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Seamless 1st-person Swim <-> Walk controller for the Harbor Cleaning Bay.
    /// - Below waterline (Y < waterSurfaceY): responsive 3D 360-degree swimming (Space up, Ctrl down).
    /// - Above waterline / on wooden dock & ramp: grounded 1st-person walking with gravity & Space jump!
    /// Also respects Shop overlay & Cinemachine cutscene lock cleanly.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class UnderwaterPlayerController : MonoBehaviour
    {
        [Header("Swim Tuning")]
        [SerializeField] private float swimSpeed = 6.4f;
        [SerializeField] private float boostMultiplier = 1.75f;
        [SerializeField] private float verticalSpeed = 4.8f;
        [SerializeField] private float swimAcceleration = 11.0f;
        [SerializeField] private float waterSurfaceY = 0.0f;
        [SerializeField] private float seabedMinY = -11.4f;

        [Header("Dock Walk Tuning")]
        [SerializeField] private float walkSpeed = 5.8f;
        [SerializeField] private float sprintWalkMultiplier = 1.45f;
        [SerializeField] private float gravity = -18.5f;
        [SerializeField] private float jumpVelocity = 6.6f;

        [Header("Camera & Feel")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float gamepadLookSensitivity = 135f;
        [SerializeField] private float baseFov = 85f;
        [SerializeField, Range(0f, 1f)] private float shakeStrength = 0.7f;
        [SerializeField] private float shakeDecay = 8.5f;
        [SerializeField] private float maxShakeOffset = 0.032f;
        [SerializeField] private float maxShakeRoll = 1.2f;

        [Header("Underwater Atmosphere")]
        [SerializeField] private Color underwaterFogColor = new(0.06f, 0.34f, 0.42f, 1f);
        [SerializeField] private float underwaterFogDensity = 0.022f;
        [SerializeField] private Color surfaceFogColor = new(0.66f, 0.86f, 0.94f, 1f);
        [SerializeField] private float surfaceFogDensity = 0.0028f;

        [Header("References")]
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private UpgradeShopManager shopManager;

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
        private Vector3 _cameraRestLocalPos;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private bool _wasCameraUnderwater;
        private bool _wasBodySwimming;

        /// <summary>True when diver's head/body is submerged (oxygen drains).</summary>
        public bool IsUnderwater => (cameraPivot != null ? cameraPivot.position.y : transform.position.y) < waterSurfaceY - 0.05f;
        /// <summary>True when in 3D swimming mode rather than grounded dock walking.</summary>
        public bool IsSwimming => transform.position.y < waterSurfaceY - 0.15f;
        public bool IsBoosting { get; private set; }
        public bool IsControlLocked { get; set; }
        public Camera PlayerCamera => playerCamera;
        public Transform CameraPivot => cameraPivot;

        public void WireReferences(Transform pivot, Camera cam, BarnaclePopFeedback feedback, UpgradeShopManager shop = null)
        {
            cameraPivot = pivot;
            playerCamera = cam;
            popFeedback = feedback;
            shopManager = shop;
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
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _yaw = transform.eulerAngles.y;

            if (cameraPivot != null)
            {
                _pitch = cameraPivot.localEulerAngles.x;
                if (_pitch > 180f) _pitch -= 360f;
                _cameraRestLocalPos = cameraPivot.localPosition;
            }

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = baseFov;
            }

            LockCursor(true);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            _wasCameraUnderwater = IsUnderwater;
            _wasBodySwimming = IsSwimming;
            ApplyAtmosphere(_wasCameraUnderwater, instant: true);
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        public void TeleportToSpawn()
        {
            TeleportTo(_spawnPosition, _spawnRotation.eulerAngles.y);
        }

        public void TeleportTo(Vector3 targetPos, float targetYaw)
        {
            _controller.enabled = false;
            transform.position = targetPos;
            _yaw = targetYaw;
            _pitch = 6f;
            _velocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _controller.enabled = true;
        }

        private void Update()
        {
            bool shopOpen = shopManager != null && shopManager.IsShopOpen;
            bool blocked = shopOpen || IsControlLocked;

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

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                LockCursor(false);
            }
            else if (Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                LockCursor(true);
            }
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Vector2 lookDelta = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                lookDelta += mouse.delta.ReadValue() * mouseSensitivity;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.rightStick.ReadValue();
                if (stick.sqrMagnitude > 0.01f)
                {
                    lookDelta += stick * (gamepadLookSensitivity * Time.deltaTime);
                }
            }
            else if (mouse == null && _lookAction != null)
            {
                lookDelta += _lookAction.ReadValue<Vector2>() * mouseSensitivity;
            }

            _yaw += lookDelta.x;
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, -82f, 82f);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMovement()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Keyboard kb = Keyboard.current;
            bool jumpHeld = (_jumpAction != null && _jumpAction.IsPressed()) || (kb != null && kb.spaceKey.isPressed);
            bool jumpPressed = (_jumpAction != null && _jumpAction.WasPressedThisFrame()) || (kb != null && kb.spaceKey.wasPressedThisFrame);
            bool crouchHeld = (_crouchAction != null && _crouchAction.IsPressed()) || (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed));
            bool sprintHeld = (_sprintAction != null && _sprintAction.IsPressed()) || (kb != null && kb.leftShiftKey.isPressed);

            // Detect swim vs walk mode: if grounded above water or standing on dock -> Walk; otherwise below waterline -> Swim!
            bool swimming = transform.position.y < waterSurfaceY - 0.12f;

            // Smooth surface step-out: if swimming near surface and pushing up/forward onto a ramp, allow gentle lift
            if (swimming)
            {
                float verticalInput = (jumpHeld ? 1f : 0f) - (crouchHeld ? 1f : 0f);
                bool hasMove = moveInput.sqrMagnitude > 0.01f || Mathf.Abs(verticalInput) > 0.01f;
                IsBoosting = hasMove && sprintHeld;

                float upgradeMult = shopManager != null ? shopManager.SwimSpeedMultiplier : 1f;
                float speed = swimSpeed * upgradeMult * (IsBoosting ? boostMultiplier : 1f);

                Transform basis = cameraPivot != null ? cameraPivot : transform;
                Vector3 desiredDir = basis.forward * moveInput.y + transform.right * moveInput.x;
                Vector3 desiredVel = desiredDir * speed + Vector3.up * (verticalInput * verticalSpeed * upgradeMult);

                // If near surface and pressing Space, give a small water-hop boost to easily hop onto the dock!
                if (transform.position.y > waterSurfaceY - 0.85f && jumpPressed)
                {
                    desiredVel.y = Mathf.Max(desiredVel.y, 6.2f);
                }

                _velocity = Vector3.Lerp(_velocity, desiredVel, 1f - Mathf.Exp(-swimAcceleration * Time.deltaTime));
                _controller.Move(_velocity * Time.deltaTime);

                // Clamp seabed floor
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
                // Grounded 1st-Person Walking on Wooden Harbor Dock / Ramp!
                IsBoosting = false;
                float speed = walkSpeed * (sprintHeld ? sprintWalkMultiplier : 1f);
                Vector3 horiz = (transform.forward * moveInput.y + transform.right * moveInput.x);
                if (horiz.sqrMagnitude > 1f) horiz.Normalize();

                Vector3 targetHoriz = horiz * speed;
                _velocity.x = Mathf.Lerp(_velocity.x, targetHoriz.x, 1f - Mathf.Exp(-16f * Time.deltaTime));
                _velocity.z = Mathf.Lerp(_velocity.z, targetHoriz.z, 1f - Mathf.Exp(-16f * Time.deltaTime));

                if (_controller.isGrounded)
                {
                    if (_velocity.y < 0f) _velocity.y = -2.2f;
                    if (jumpPressed) _velocity.y = jumpVelocity;
                }
                else
                {
                    _velocity.y += gravity * Time.deltaTime;
                }

                _controller.Move(_velocity * Time.deltaTime);
            }

            if (swimming != _wasBodySwimming)
            {
                _wasBodySwimming = swimming;
                if (popFeedback != null) popFeedback.PlayWaterSplash();
            }
        }

        private void UpdateCameraShake()
        {
            if (cameraPivot == null) return;

            float dt = Time.unscaledDeltaTime;
            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - shakeDecay * dt);
            }

            float shake = _trauma * _trauma * shakeStrength;
            _shakeClock += dt * 42f;

            float bobY = IsSwimming ? Mathf.Sin(Time.time * 1.8f) * 0.025f : 0f;
            Vector3 shakeOffset = new Vector3(
                Mathf.Sin(_shakeClock * 1.7f) * maxShakeOffset * shake,
                Mathf.Sin(_shakeClock * 2.3f) * maxShakeOffset * shake + bobY,
                0f);

            cameraPivot.localPosition = _cameraRestLocalPos + shakeOffset;
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, Mathf.Sin(_shakeClock * 1.3f) * maxShakeRoll * shake);
        }

        private void UpdateAtmosphere()
        {
            // Check active main camera's actual world Y (works cleanly during Cinemachine cutscenes too!)
            float camY = playerCamera != null ? playerCamera.transform.position.y : transform.position.y;
            bool camUnderwater = camY < waterSurfaceY - 0.05f;
            if (camUnderwater != _wasCameraUnderwater)
            {
                _wasCameraUnderwater = camUnderwater;
            }

            ApplyAtmosphere(camUnderwater, instant: false);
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
            if (playerCamera != null)
            {
                playerCamera.backgroundColor = RenderSettings.fogColor;
            }
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnDisable()
        {
            _trauma = 0f;
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = _cameraRestLocalPos;
            }
        }
    }
}
