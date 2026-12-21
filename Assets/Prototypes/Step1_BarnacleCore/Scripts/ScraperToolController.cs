using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// 1st-person barnacle scraper tool controller.
    /// Starts at Tier 0: Bare Hands (visual diving glove/hand) -> unlocks Rusty Scraper, Wire Brush, Water Jet.
    /// </summary>
    public class ScraperToolController : MonoBehaviour
    {
        [System.Serializable]
        public struct ToolTierSpec
        {
            public string Name;
            public string ShortSlotLabel;
            public float Range;
            public float Radius;
            public float DamagePerTick;
            public float TickInterval;
            public float RecoilKick;
            public float ShakeTrauma;
            public Vector3 VisualScale;
            public bool UseBareHandVisual;
        }

        [Header("References")]
        [SerializeField] private UnderwaterPlayerController playerController;
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private DiverVitalsAndBag vitalsAndBag;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private GameObject bareHandVisual;
        [SerializeField] private GameObject bladeToolVisual;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("Tool Tiers (0: Bare Hands -> 1: Scraper -> 2: Brush -> 3: Water Jet)")]
        [SerializeField] private ToolTierSpec[] tiers =
        {
            new()
            {
                Name = "Bare Hands",
                ShortSlotLabel = "1: Hands",
                Range = 3.2f,
                Radius = 0.36f,
                DamagePerTick = 1.05f,
                TickInterval = 0.22f,
                RecoilKick = 1.15f,
                ShakeTrauma = 0.16f,
                VisualScale = Vector3.one,
                UseBareHandVisual = true
            },
            new()
            {
                Name = "Tier 1: Rusty Scraper",
                ShortSlotLabel = "2: Scraper",
                Range = 4.0f,
                Radius = 0.62f,
                DamagePerTick = 1.25f,
                TickInterval = 0.13f,
                RecoilKick = 0.95f,
                ShakeTrauma = 0.21f,
                VisualScale = new Vector3(1.0f, 1.0f, 1.0f),
                UseBareHandVisual = false
            },
            new()
            {
                Name = "Tier 2: Wire Brush",
                ShortSlotLabel = "3: Brush",
                Range = 5.0f,
                Radius = 1.15f,
                DamagePerTick = 1.65f,
                TickInterval = 0.09f,
                RecoilKick = 0.72f,
                ShakeTrauma = 0.20f,
                VisualScale = new Vector3(1.25f, 1.05f, 1.18f),
                UseBareHandVisual = false
            },
            new()
            {
                Name = "Tier 3: High-Pressure Water Jet",
                ShortSlotLabel = "4: WaterJet",
                Range = 7.6f,
                Radius = 2.05f,
                DamagePerTick = 2.30f,
                TickInterval = 0.07f,
                RecoilKick = 0.52f,
                ShakeTrauma = 0.26f,
                VisualScale = new Vector3(1.18f, 1.38f, 1.38f),
                UseBareHandVisual = false
            }
        };

        private InputAction _attackAction;
        private readonly List<PoppedBarnacle> _poppedBuffer = new(256);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _recoilPhase;
        private Vector3 _toolRestPos;
        private Quaternion _toolRestRot;
        private Vector3 _toolBaseScale = Vector3.one;

        public int CurrentTierIndex => _currentTierIndex;
        public int TierCount => tiers != null ? tiers.Length : 0;
        public string CurrentToolName => tiers != null && tiers.Length > 0 ? tiers[_currentTierIndex].Name : "Bare Hands";
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public bool IsScraping { get; private set; }

        public string GetTierName(int index) =>
            tiers != null && index >= 0 && index < tiers.Length ? tiers[index].Name : $"Tier {index}";

        public string GetShortSlotLabel(int index) =>
            tiers != null && index >= 0 && index < tiers.Length ? tiers[index].ShortSlotLabel : $"{index + 1}";

        public void WireReferences(
            UnderwaterPlayerController controller,
            BarnacleField field,
            BarnaclePopFeedback feedback,
            Transform visualPivot,
            UpgradeShopManager shop = null,
            DiverVitalsAndBag vitals = null,
            GameObject handVisual = null,
            GameObject bladeVisual = null)
        {
            playerController = controller;
            barnacleField = field;
            popFeedback = feedback;
            toolVisualPivot = visualPivot;
            shopManager = shop;
            vitalsAndBag = vitals;
            bareHandVisual = handVisual;
            bladeToolVisual = bladeVisual;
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

            ApplyToolVisual();
        }

        private void OnDestroy()
        {
            if (shopManager != null)
            {
                shopManager.OnToolUnlocked -= HandleToolUnlocked;
            }
        }

        private void HandleToolUnlocked(int tierIndex) => TryEquipTier(tierIndex);

        public bool TryEquipTier(int index)
        {
            if (tiers == null || index < 0 || index >= tiers.Length) return false;
            if (shopManager != null && !shopManager.IsToolUnlocked(index)) return false;

            _currentTierIndex = index;
            ApplyToolVisual();
            return true;
        }

        private void ApplyToolVisual()
        {
            if (tiers == null || tiers.Length == 0) return;
            ToolTierSpec spec = tiers[_currentTierIndex];

            if (bareHandVisual != null) bareHandVisual.SetActive(spec.UseBareHandVisual);
            if (bladeToolVisual != null) bladeToolVisual.SetActive(!spec.UseBareHandVisual);

            if (toolVisualPivot != null)
            {
                Vector3 mult = spec.VisualScale;
                if (mult == Vector3.zero) mult = Vector3.one;
                toolVisualPivot.localScale = Vector3.Scale(_toolBaseScale, mult);
            }
        }

        private void Update()
        {
            bool blocked = (shopManager != null && (shopManager.IsShopOpen || shopManager.IsCutscenePlaying)) ||
                           (playerController != null && playerController.IsControlLocked);

            if (toolVisualPivot != null)
            {
                bool showTool = !(playerController != null && playerController.IsControlLocked);
                if (toolVisualPivot.gameObject.activeSelf != showTool)
                {
                    toolVisualPivot.gameObject.SetActive(showTool);
                }
            }

            if (blocked)
            {
                IsScraping = false;
                AimingAtBarnacle = false;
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
            else if (kb.digit4Key.wasPressedThisFrame) TryEquipTier(3);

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

            bool hitSurface = Physics.SphereCast(ray, 0.18f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.45f, effectiveRadius * 0.85f), out float hp01);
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
                swing * 0.12f);

            Quaternion targetRot = _toolRestRot * Quaternion.Euler(-swing * 22f, -swing * 12f, swing * 10f);

            toolVisualPivot.localPosition = Vector3.Lerp(toolVisualPivot.localPosition, targetPos, 1f - Mathf.Exp(-24f * Time.deltaTime));
            toolVisualPivot.localRotation = Quaternion.Slerp(toolVisualPivot.localRotation, targetRot, 1f - Mathf.Exp(-24f * Time.deltaTime));
        }
    }
}
