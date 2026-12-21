using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// 1st-person barnacle scraper tool controller.
    /// Supports hold-to-scrape continuous action with tactile recoil animation
    /// and prototype tier switching (1: Rusty Scraper, 2: Wire Brush, 3: High-Pressure Water Jet).
    /// </summary>
    public class ScraperToolController : MonoBehaviour
    {
        [System.Serializable]
        public struct ToolTierSpec
        {
            public string Name;
            public float Range;
            public float Radius;
            public float DamagePerTick;
            public float TickInterval;
            public float RecoilKick;
            public float ShakeTrauma;
        }

        [Header("References")]
        [SerializeField] private UnderwaterPlayerController playerController;
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("Prototype Tool Tiers (Press 1 / 2 / 3)")]
        [SerializeField] private ToolTierSpec[] tiers =
        {
            new()
            {
                Name = "Tier 1: Rusty Scraper",
                Range = 3.6f,
                Radius = 0.42f,
                DamagePerTick = 0.85f,
                TickInterval = 0.14f,
                RecoilKick = 1.0f,
                ShakeTrauma = 0.22f
            },
            new()
            {
                Name = "Tier 2: Wire Brush",
                Range = 4.4f,
                Radius = 0.92f,
                DamagePerTick = 1.15f,
                TickInterval = 0.10f,
                RecoilKick = 0.72f,
                ShakeTrauma = 0.18f
            },
            new()
            {
                Name = "Tier 3: High-Pressure Water Jet",
                Range = 6.8f,
                Radius = 1.65f,
                DamagePerTick = 1.60f,
                TickInterval = 0.075f,
                RecoilKick = 0.55f,
                ShakeTrauma = 0.26f
            }
        };

        private InputAction _attackAction;
        private readonly List<PoppedBarnacle> _poppedBuffer = new(128);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _recoilPhase;
        private Vector3 _toolRestPos;
        private Quaternion _toolRestRot;

        public int CurrentTierIndex => _currentTierIndex;
        public string CurrentToolName => tiers != null && tiers.Length > 0 ? tiers[_currentTierIndex].Name : "Scraper";
        public double TotalGold { get; private set; }
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public bool IsScraping { get; private set; }

        public void WireReferences(
            UnderwaterPlayerController controller,
            BarnacleField field,
            BarnaclePopFeedback feedback,
            Transform visualPivot)
        {
            playerController = controller;
            barnacleField = field;
            popFeedback = feedback;
            toolVisualPivot = visualPivot;
        }

        private void Awake()
        {
            if (InputSystem.actions != null)
            {
                _attackAction = InputSystem.actions.FindAction("Player/Attack");
            }
        }

        private void Start()
        {
            if (toolVisualPivot != null)
            {
                _toolRestPos = toolVisualPivot.localPosition;
                _toolRestRot = toolVisualPivot.localRotation;
            }
        }

        private void Update()
        {
            HandleTierSwitch();
            UpdateAimAndScrape();
            UpdateToolAnimation();
        }

        private void HandleTierSwitch()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || tiers == null || tiers.Length == 0) return;

            if (kb.digit1Key.wasPressedThisFrame) _currentTierIndex = 0;
            else if (kb.digit2Key.wasPressedThisFrame && tiers.Length > 1) _currentTierIndex = 1;
            else if (kb.digit3Key.wasPressedThisFrame && tiers.Length > 2) _currentTierIndex = 2;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) _currentTierIndex = (_currentTierIndex + tiers.Length - 1) % tiers.Length;
                else if (scroll < -0.1f) _currentTierIndex = (_currentTierIndex + 1) % tiers.Length;
            }
        }

        private void UpdateAimAndScrape()
        {
            AimingAtBarnacle = false;
            AimedBarnacleHp01 = 1f;
            IsScraping = false;

            if (playerController == null || playerController.PlayerCamera == null || barnacleField == null) return;
            if (tiers == null || tiers.Length == 0) return;

            ToolTierSpec spec = tiers[_currentTierIndex];
            Camera cam = playerController.PlayerCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);

            // Surface Soft Lock: SphereCast makes aiming at curved underwater pillars forgiving and smooth
            bool hitSurface = Physics.SphereCast(ray, 0.16f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.45f, spec.Radius * 0.8f), out float hp01);
                AimedBarnacleHp01 = hp01;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Mouse mouse = Mouse.current;
            bool holdingAttack = (mouse != null && mouse.leftButton.isPressed) ||
                                 (_attackAction != null && _attackAction.IsPressed());

            _tickCooldown -= Time.deltaTime;

            if (!holdingAttack) return;

            IsScraping = true;
            if (_tickCooldown > 0f) return;
            _tickCooldown = spec.TickInterval;
            _recoilPhase = 1.0f;

            if (!hitSurface) return;

            int destroyed = barnacleField.Scrape(
                hit.point,
                spec.Radius,
                spec.DamagePerTick,
                _poppedBuffer,
                out int goldEarned,
                out bool hitPearl);

            if (destroyed > 0)
            {
                TotalGold += goldEarned;
                if (popFeedback != null)
                {
                    popFeedback.EmitPopped(_poppedBuffer, hitPearl);
                }

                if (playerController != null)
                {
                    float bonus = hitPearl ? 0.18f : 0f;
                    playerController.AddTrauma(spec.ShakeTrauma + bonus);
                }
            }
            else if (AimingAtBarnacle && playerController != null)
            {
                // Tiny tactile tap when chipping an armored/pearl barnacle before it breaks
                playerController.AddTrauma(spec.ShakeTrauma * 0.35f);
            }
        }

        private void UpdateToolAnimation()
        {
            if (toolVisualPivot == null) return;

            if (_recoilPhase > 0f)
            {
                _recoilPhase = Mathf.Max(0f, _recoilPhase - Time.deltaTime * 7.5f);
            }

            ToolTierSpec spec = tiers[_currentTierIndex];
            // Snappy jab + settle ease
            float swing = Mathf.Sin(_recoilPhase * Mathf.PI) * spec.RecoilKick;
            float idleSwayX = Mathf.Sin(Time.time * 1.7f) * 0.012f;
            float idleSwayY = Mathf.Cos(Time.time * 2.2f) * 0.010f;

            Vector3 targetPos = _toolRestPos + new Vector3(
                idleSwayX - swing * 0.06f,
                idleSwayY + swing * 0.03f,
                swing * 0.11f);

            Quaternion targetRot = _toolRestRot * Quaternion.Euler(-swing * 22f, -swing * 12f, swing * 10f);

            toolVisualPivot.localPosition = Vector3.Lerp(toolVisualPivot.localPosition, targetPos, 1f - Mathf.Exp(-24f * Time.deltaTime));
            toolVisualPivot.localRotation = Quaternion.Slerp(toolVisualPivot.localRotation, targetRot, 1f - Mathf.Exp(-24f * Time.deltaTime));
        }
    }
}
