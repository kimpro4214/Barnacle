using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// 1st-person 3D underwater swimming controller using Unity's New Input System.
    /// Integrates with UpgradeShopManager (swim speed boost + shop pause) and DiverVitalsAndBag (barge teleport).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class UnderwaterPlayerController : MonoBehaviour
    {
        [Header("Movement Tuning")]
        [SerializeField] private float swimSpeed = 6.2f;
        [SerializeField] private float boostMultiplier = 1.75f;
        [SerializeField] private float verticalSpeed = 4.6f;
        [SerializeField] private float acceleration = 11.0f;
        [SerializeField] private float waterSurfaceY = 0.45f;
        [SerializeField] private float seabedMinY = -9.6f;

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
        [SerializeField] private float underwaterFogDensity = 0.026f;
        [SerializeField] private Color surfaceFogColor = new(0.62f, 0.84f, 0.92f, 1f);
        [SerializeField] private float surfaceFogDensity = 0.004f;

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
        private bool _wasUnderwater = true;

        public bool IsUnderwater => transform.position.y < waterSurfaceY - 0.15f;
        public bool IsBoosting { get; private set; }
        public Camera PlayerCamera => playerCamera;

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
            }

            if (playerCamera != null)
            {
                playerCamera.fieldOfView = baseFov;
                _cameraRestLocalPos = playerCamera.transform.localPosition;
            }

            LockCursor(true);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyAtmosphere(IsUnderwater, instant: true);
            _wasUnderwater = IsUnderwater;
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
            _pitch = 4f;
            _velocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _controller.enabled = true;
        }

        private void Update()
        {
            bool shopOpen = shopManager != null && shopManager.IsShopOpen;

            if (!shopOpen)
            {
                HandleCursorToggle();
                HandleLook();
                HandleSwimMovement();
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

        private void HandleSwimMovement()
        {
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            float verticalInput = 0f;

            Keyboard kb = Keyboard.current;
            if ((_jumpAction != null && _jumpAction.IsPressed()) || (kb != null && kb.spaceKey.isPressed))
            {
                verticalInput += 1f;
            }
            if ((_crouchAction != null && _crouchAction.IsPressed()) || (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed)))
            {
                verticalInput -= 1f;
            }

            bool hasMove = moveInput.sqrMagnitude > 0.01f || Mathf.Abs(verticalInput) > 0.01f;
            IsBoosting = hasMove && ((_sprintAction != null && _sprintAction.IsPressed()) || (kb != null && kb.leftShiftKey.isPressed));

            float upgradeMult = shopManager != null ? shopManager.SwimSpeedMultiplier : 1f;
            float speed = swimSpeed * upgradeMult * (IsBoosting ? boostMultiplier : 1f);

            Transform basis = cameraPivot != null ? cameraPivot : transform;
            Vector3 desiredDir = basis.forward * moveInput.y + transform.right * moveInput.x;
            Vector3 desiredVel = desiredDir * speed + Vector3.up * (verticalInput * verticalSpeed * upgradeMult);

            _velocity = Vector3.Lerp(_velocity, desiredVel, 1f - Mathf.Exp(-acceleration * Time.deltaTime));
            _controller.Move(_velocity * Time.deltaTime);

            Vector3 pos = transform.position;
            if (pos.y > waterSurfaceY)
            {
                pos.y = waterSurfaceY;
                _velocity.y = Mathf.Min(0f, _velocity.y);
                _controller.enabled = false;
                transform.position = pos;
                _controller.enabled = true;
            }
            else if (pos.y < seabedMinY)
            {
                pos.y = seabedMinY;
                _velocity.y = Mathf.Max(0f, _velocity.y);
                _controller.enabled = false;
                transform.position = pos;
                _controller.enabled = true;
            }
        }

        private void UpdateCameraShake()
        {
            if (playerCamera == null) return;

            float dt = Time.unscaledDeltaTime;
            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - shakeDecay * dt);
            }

            float shake = _trauma * _trauma * shakeStrength;
            _shakeClock += dt * 42f;

            float bobY = Mathf.Sin(Time.time * 1.8f) * 0.025f;
            Vector3 shakeOffset = new Vector3(
                Mathf.Sin(_shakeClock * 1.7f) * maxShakeOffset * shake,
                Mathf.Sin(_shakeClock * 2.3f) * maxShakeOffset * shake + bobY,
                0f);

            playerCamera.transform.localPosition = _cameraRestLocalPos + shakeOffset;
            playerCamera.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_shakeClock * 1.3f) * maxShakeRoll * shake);
        }

        private void UpdateAtmosphere()
        {
            bool underwater = IsUnderwater;
            if (underwater != _wasUnderwater)
            {
                _wasUnderwater = underwater;
                if (popFeedback != null) popFeedback.PlayWaterSplash();
            }

            ApplyAtmosphere(underwater, instant: false);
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

            float t = 1f - Mathf.Exp(-8f * Time.deltaTime);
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
            if (playerCamera != null)
            {
                playerCamera.transform.localPosition = _cameraRestLocalPos;
                playerCamera.transform.localRotation = Quaternion.identity;
            }
        }
    }
}
