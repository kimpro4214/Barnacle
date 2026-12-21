using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// 1st-person barnacle scraper tool controller.
    /// Integrates with UpgradeShopManager (stat multipliers + tool tier unlocks)
    /// and DiverVitalsAndBag (stores harvested barnacles in the bag; overflows drop away).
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
            public Vector3 VisualScale;
        }

        [Header("References")]
        [SerializeField] private UnderwaterPlayerController playerController;
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private DiverVitalsAndBag vitalsAndBag;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("Tool Tiers (Unlock via Barge Shop, Switch 1/2/3)")]
        [SerializeField] private ToolTierSpec[] tiers =
        {
            new()
            {
                Name = "Tier 1: Rusty Scraper",
                Range = 3.6f,
                Radius = 0.44f,
                DamagePerTick = 0.85f,
                TickInterval = 0.14f,
                RecoilKick = 1.0f,
                ShakeTrauma = 0.22f,
                VisualScale = new Vector3(1.0f, 1.0f, 1.0f)
            },
            new()
            {
                Name = "Tier 2: Wire Brush",
                Range = 4.6f,
                Radius = 0.95f,
                DamagePerTick = 1.25f,
                TickInterval = 0.095f,
                RecoilKick = 0.72f,
                ShakeTrauma = 0.19f,
                VisualScale = new Vector3(1.25f, 1.05f, 1.15f)
            },
            new()
            {
                Name = "Tier 3: High-Pressure Water Jet",
                Range = 7.0f,
                Radius = 1.70f,
                DamagePerTick = 1.80f,
                TickInterval = 0.072f,
                RecoilKick = 0.55f,
                ShakeTrauma = 0.25f,
                VisualScale = new Vector3(1.15f, 1.35f, 1.35f)
            }
        };

        private InputAction _attackAction;
        private readonly List<PoppedBarnacle> _poppedBuffer = new(128);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _recoilPhase;
        private Vector3 _toolRestPos;
        private Quaternion _toolRestRot;
        private Vector3 _toolBaseScale = Vector3.one;

        public int CurrentTierIndex => _currentTierIndex;
        public int TierCount => tiers != null ? tiers.Length : 0;
        public string CurrentToolName => tiers != null && tiers.Length > 0 ? tiers[_currentTierIndex].Name : "Scraper";
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public bool IsScraping { get; private set; }

        public string GetTierName(int index)
        {
            return tiers != null && index >= 0 && index < tiers.Length ? tiers[index].Name : $"Tier {index + 1}";
        }

        public void WireReferences(
            UnderwaterPlayerController controller,
            BarnacleField field,
            BarnaclePopFeedback feedback,
            Transform visualPivot,
            UpgradeShopManager shop = null,
            DiverVitalsAndBag vitals = null)
        {
            playerController = controller;
            barnacleField = field;
            popFeedback = feedback;
            toolVisualPivot = visualPivot;
            shopManager = shop;
            vitalsAndBag = vitals;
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
                _toolBaseScale = toolVisualPivot.localScale;
            }

            if (shopManager != null)
            {
                shopManager.OnToolUnlocked += HandleToolUnlocked;
            }

            ApplyToolVisualScale();
        }

        private void OnDestroy()
        {
            if (shopManager != null)
            {
                shopManager.OnToolUnlocked -= HandleToolUnlocked;
            }
        }

        private void HandleToolUnlocked(int tierIndex)
        {
            TryEquipTier(tierIndex);
        }

        public bool TryEquipTier(int index)
        {
            if (tiers == null || index < 0 || index >= tiers.Length) return false;
            if (shopManager != null && !shopManager.IsToolUnlocked(index)) return false;

            _currentTierIndex = index;
            ApplyToolVisualScale();
            return true;
        }

        private void ApplyToolVisualScale()
        {
            if (toolVisualPivot == null || tiers == null || tiers.Length == 0) return;
            Vector3 mult = tiers[_currentTierIndex].VisualScale;
            if (mult == Vector3.zero) mult = Vector3.one;
            toolVisualPivot.localScale = Vector3.Scale(_toolBaseScale, mult);
        }

        private void Update()
        {
            if (shopManager != null && shopManager.IsShopOpen)
            {
                IsScraping = false;
                return;
            }

            HandleTierSwitch();
            UpdateAimAndScrape();
            UpdateToolAnimation();
        }

        private void HandleTierSwitch()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || tiers == null || tiers.Length == 0) return;

            if (kb.digit1Key.wasPressedThisFrame) TryEquipTier(0);
            else if (kb.digit2Key.wasPressedThisFrame) TryEquipTier(1);
            else if (kb.digit3Key.wasPressedThisFrame) TryEquipTier(2);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    int dir = scroll > 0f ? -1 : 1;
                    for (int step = 1; step <= tiers.Length; step++)
                    {
                        int candidate = (_currentTierIndex + dir * step + tiers.Length) % tiers.Length;
                        if (TryEquipTier(candidate)) break;
                    }
                }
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
            float dmgMult = shopManager != null ? shopManager.DamageMultiplier : 1f;
            float radMult = shopManager != null ? shopManager.RadiusMultiplier : 1f;
            float effectiveRadius = spec.Radius * radMult;
            float effectiveDamage = spec.DamagePerTick * dmgMult;

            Camera cam = playerController.PlayerCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);

            bool hitSurface = Physics.SphereCast(ray, 0.16f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.45f, effectiveRadius * 0.8f), out float hp01);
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
                effectiveRadius,
                effectiveDamage,
                _poppedBuffer,
                out int goldEarned,
                out bool hitPearl);

            if (destroyed > 0)
            {
                bool overflowDrop = false;
                if (vitalsAndBag != null)
                {
                    int accepted = vitalsAndBag.TryAddToBag(destroyed, goldEarned);
                    overflowDrop = accepted == 0;
                }
                else if (shopManager != null)
                {
                    shopManager.AddGold(goldEarned);
                }

                if (popFeedback != null)
                {
                    popFeedback.EmitPopped(_poppedBuffer, hitPearl, overflowDrop);
                }

                if (playerController != null)
                {
                    float bonus = hitPearl ? 0.18f : 0f;
                    playerController.AddTrauma(spec.ShakeTrauma + bonus);
                }
            }
            else if (AimingAtBarnacle && playerController != null)
            {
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
