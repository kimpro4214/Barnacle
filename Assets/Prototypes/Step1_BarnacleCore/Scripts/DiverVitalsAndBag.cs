using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Tracks diver Oxygen, Collection Bag (count + pending gold), low-O2 warnings,
    /// emergency surface penalty (lose 15% undelivered haul only), and Hold-R quick barge return.
    /// </summary>
    public class DiverVitalsAndBag : MonoBehaviour
    {
        [Header("Oxygen Tuning")]
        [SerializeField] private float baseDrainPerSec = 1.0f;
        [SerializeField] private float boostDrainPerSec = 0.65f;
        [SerializeField] private float surfaceRechargePerSec = 28.0f;
        [SerializeField] private float lowOxygenThreshold = 0.22f;
        [SerializeField] private float emergencyLossRatio = 0.15f;

        [Header("Quick Return (Hold R)")]
        [SerializeField] private float holdReturnDuration = 1.5f;

        [Header("References")]
        [SerializeField] private UnderwaterPlayerController playerController;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private Transform bargeReturnPoint;

        private float _beepCooldown;
        private float _bannerTimer;
        private string _bannerMessage;

        public float CurrentOxygen { get; private set; } = 45f;
        public float MaxOxygen => shopManager != null ? shopManager.MaxOxygen : 45f;
        public float OxygenRatio => MaxOxygen > 0.01f ? Mathf.Clamp01(CurrentOxygen / MaxOxygen) : 1f;
        public bool IsLowOxygen => OxygenRatio <= lowOxygenThreshold;

        public int BagCount { get; private set; }
        public double PendingGold { get; private set; }
        public int MaxBagCapacity => shopManager != null ? shopManager.MaxBagCapacity : 35;
        public float BagRatio => MaxBagCapacity > 0 ? Mathf.Clamp01(BagCount / (float)MaxBagCapacity) : 0f;
        public bool IsBagNearFull => BagRatio >= 0.80f;
        public bool IsBagFull => BagCount >= MaxBagCapacity;

        public float ReturnHoldProgress { get; private set; }
        public string ActiveBanner => _bannerTimer > 0f ? _bannerMessage : null;
        public bool InSafeRechargeZone { get; set; }

        public event Action<string> OnStatusNotification;

        public void WireReferences(
            UnderwaterPlayerController controller,
            UpgradeShopManager shop,
            BarnaclePopFeedback feedback,
            Transform returnPoint)
        {
            playerController = controller;
            shopManager = shop;
            popFeedback = feedback;
            bargeReturnPoint = returnPoint;
        }

        private void Start()
        {
            CurrentOxygen = MaxOxygen;
            if (shopManager != null)
            {
                shopManager.OnUpgradesChanged += OnUpgradesChanged;
            }
        }

        private void OnDestroy()
        {
            if (shopManager != null)
            {
                shopManager.OnUpgradesChanged -= OnUpgradesChanged;
            }
        }

        private void OnUpgradesChanged()
        {
            // Top up newly gained oxygen capacity when upgrading tank at the barge
            if (InSafeRechargeZone || (playerController != null && !playerController.IsUnderwater))
            {
                CurrentOxygen = MaxOxygen;
            }
        }

        /// <summary>
        /// Attempts to store scraped barnacles in the collection bag.
        /// Returns how many were actually stored (0 if bag is full).
        /// </summary>
        public int TryAddToBag(int count, int totalGoldValue)
        {
            if (count <= 0) return 0;

            int space = Mathf.Max(0, MaxBagCapacity - BagCount);
            if (space <= 0)
            {
                ShowBanner("Collection Bag Full! Swim to Barge or Hold [R] to Sell", 1.8f);
                return 0;
            }

            int accepted = Mathf.Min(count, space);
            double acceptedGold = accepted == count
                ? totalGoldValue
                : Math.Round(totalGoldValue * (accepted / (double)count));

            BagCount += accepted;
            PendingGold += acceptedGold;

            if (IsBagFull)
            {
                ShowBanner("Bag 100% Full! Return to Barge (or Hold [R]) to Deliver", 2.6f);
            }

            return accepted;
        }

        /// <summary>
        /// Drains a portion of the bag during Barge automatic suction delivery.
        /// Returns gold delivered in this step.
        /// </summary>
        public double DrainBagStep(int maxItemsToDrain, out int itemsDrained)
        {
            itemsDrained = 0;
            if (BagCount <= 0 || maxItemsToDrain <= 0) return 0;

            itemsDrained = Mathf.Min(BagCount, maxItemsToDrain);
            double goldStep;
            if (itemsDrained >= BagCount)
            {
                goldStep = PendingGold;
                BagCount = 0;
                PendingGold = 0;
            }
            else
            {
                double fraction = itemsDrained / (double)BagCount;
                goldStep = Math.Floor(PendingGold * fraction);
                BagCount -= itemsDrained;
                PendingGold = Math.Max(0, PendingGold - goldStep);
            }

            return goldStep;
        }

        public void ShowBanner(string message, float duration = 2.8f)
        {
            _bannerMessage = message;
            _bannerTimer = duration;
            OnStatusNotification?.Invoke(message);
        }

        private void Update()
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer = Mathf.Max(0f, _bannerTimer - Time.unscaledDeltaTime);
            }

            if (shopManager != null && shopManager.IsShopOpen)
            {
                ReturnHoldProgress = 0f;
                return;
            }

            UpdateOxygen();
            UpdateQuickReturnHold();
        }

        private void UpdateOxygen()
        {
            bool underwater = playerController != null && playerController.IsUnderwater;
            bool recharging = !underwater || InSafeRechargeZone;

            if (recharging)
            {
                CurrentOxygen = Mathf.Min(MaxOxygen, CurrentOxygen + surfaceRechargePerSec * Time.deltaTime);
                _beepCooldown = 0f;
                return;
            }

            float drain = baseDrainPerSec;
            if (playerController != null && playerController.IsBoosting)
            {
                drain += boostDrainPerSec;
            }

            CurrentOxygen = Mathf.Max(0f, CurrentOxygen - drain * Time.deltaTime);

            if (IsLowOxygen && CurrentOxygen > 0f)
            {
                _beepCooldown -= Time.deltaTime;
                if (_beepCooldown <= 0f)
                {
                    if (popFeedback != null) popFeedback.PlayOxygenBeep(OxygenRatio);
                    _beepCooldown = Mathf.Lerp(0.32f, 0.95f, OxygenRatio / lowOxygenThreshold);
                }
            }

            if (CurrentOxygen <= 0f)
            {
                TriggerEmergencySurface();
            }
        }

        private void TriggerEmergencySurface()
        {
            int lostCount = Mathf.RoundToInt(BagCount * emergencyLossRatio);
            double lostGold = Math.Round(PendingGold * emergencyLossRatio);

            BagCount = Mathf.Max(0, BagCount - lostCount);
            PendingGold = Math.Max(0, PendingGold - lostGold);
            CurrentOxygen = MaxOxygen;

            TeleportToBarge();
            ShowBanner($"O2 Depleted! Emergency Surface (-{lostCount} barnacles / 15% haul lost)", 3.8f);
        }

        private void UpdateQuickReturnHold()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool holdingR = (kb != null && kb.rKey.isPressed) || (pad != null && pad.selectButton.isPressed);

            if (holdingR)
            {
                ReturnHoldProgress = Mathf.Clamp01(ReturnHoldProgress + Time.deltaTime / holdReturnDuration);
                if (ReturnHoldProgress >= 1f)
                {
                    ReturnHoldProgress = 0f;
                    TeleportToBarge();
                    ShowBanner("Returned to Work Barge!", 1.8f);
                }
            }
            else
            {
                ReturnHoldProgress = Mathf.Max(0f, ReturnHoldProgress - Time.deltaTime * 3.5f);
            }
        }

        private void TeleportToBarge()
        {
            if (playerController == null) return;
            if (bargeReturnPoint != null)
            {
                playerController.TeleportTo(bargeReturnPoint.position, bargeReturnPoint.eulerAngles.y);
            }
            else
            {
                playerController.TeleportToSpawn();
            }
        }
    }
}
