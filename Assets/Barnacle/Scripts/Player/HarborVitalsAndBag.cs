using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// Tracks diver Oxygen & Collection Bag (supports big-number count weights + pending gold).
    /// Pickups enter the bag ONLY when physically collected via BarnaclePickupSystem!
    /// </summary>
    public class HarborVitalsAndBag : MonoBehaviour
    {
        [Header("Oxygen Tuning")]
        [SerializeField] private float baseDrainPerSec = 1.0f;
        [SerializeField] private float boostDrainPerSec = 0.6f;
        [SerializeField] private float surfaceRechargePerSec = 32.0f;
        [SerializeField] private float lowOxygenThreshold = 0.22f;
        [SerializeField] private float emergencyLossRatio = 0.15f;
        [SerializeField] private float holdReturnDuration = 1.4f;

        [Header("References")]
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private Transform dockReturnPoint;

        private float _beepCooldown;
        private float _bannerTimer;
        private string _bannerMessage;
        private float _bagFullNoticeCooldown;

        public float CurrentOxygen { get; private set; } = 50f;
        public float MaxOxygen => economy != null ? economy.MaxOxygen : 50f;
        public float OxygenRatio => MaxOxygen > 0.01f ? Mathf.Clamp01(CurrentOxygen / MaxOxygen) : 1f;
        public bool IsLowOxygen => OxygenRatio <= lowOxygenThreshold;

        public double BagCount { get; private set; }
        public double PendingGold { get; private set; }
        public double MaxBagCapacity => economy != null ? economy.MaxBagCapacity : 45.0;
        public float BagRatio => MaxBagCapacity > 0.1 ? Mathf.Clamp01((float)(BagCount / MaxBagCapacity)) : 0f;
        public bool IsBagNearFull => BagRatio >= 0.80f;
        public bool IsBagFull => BagCount >= MaxBagCapacity - 0.01;

        public float ReturnHoldProgress { get; private set; }
        public string ActiveBanner => _bannerTimer > 0f ? _bannerMessage : null;
        public bool InSafeRechargeZone { get; set; }

        public void WireReferences(
            HarborPlayerController controller,
            HarborEconomyManager econ,
            BarnaclePickupSystem pickup,
            Transform returnPoint)
        {
            playerController = controller;
            economy = econ;
            pickupSystem = pickup;
            dockReturnPoint = returnPoint;
        }

        private void Start()
        {
            CurrentOxygen = MaxOxygen;
            if (pickupSystem != null)
            {
                pickupSystem.ConfigureCollector(transform, TryCollectPickupIntoBag);
            }
            if (economy != null)
            {
                economy.OnUpgradesChanged += OnUpgradesChanged;
            }
        }

        private void OnDestroy()
        {
            if (economy != null) economy.OnUpgradesChanged -= OnUpgradesChanged;
        }

        private void OnUpgradesChanged()
        {
            if (InSafeRechargeZone || (playerController != null && !playerController.IsHeadUnderwater))
            {
                CurrentOxygen = MaxOxygen;
            }
        }

        /// <summary>
        /// Called by BarnaclePickupSystem when a floating barnacle physically reaches the diver.
        /// Returns false if bag is completely full (so the pickup stays floating in water!).
        /// </summary>
        public bool TryCollectPickupIntoBag(double countWeight, double goldValue)
        {
            if (IsBagFull)
            {
                if (_bagFullNoticeCooldown <= 0f)
                {
                    ShowBanner("Collection Net Full! Climb onto the Dock to Sell", 2.0f);
                    _bagFullNoticeCooldown = 2.5f;
                }
                return false;
            }

            BagCount = Math.Min(MaxBagCapacity, BagCount + Math.Max(1.0, countWeight));
            PendingGold += goldValue;

            if (IsBagFull)
            {
                ShowBanner("Collection Net 100% Full! Return to Dock Hopper to Sell", 2.6f);
            }
            return true;
        }

        public double DrainBagStep(double maxItemsToDrain, out int visualSteps)
        {
            visualSteps = 0;
            if (BagCount <= 0.01) return 0;

            double drained = Math.Min(BagCount, Math.Max(1.0, maxItemsToDrain));
            double goldStep;
            if (drained >= BagCount - 0.01)
            {
                goldStep = PendingGold;
                BagCount = 0;
                PendingGold = 0;
            }
            else
            {
                double frac = drained / BagCount;
                goldStep = Math.Floor(PendingGold * frac);
                BagCount = Math.Max(0, BagCount - drained);
                PendingGold = Math.Max(0, PendingGold - goldStep);
            }

            visualSteps = Mathf.Clamp((int)Math.Ceiling(drained), 1, 6);
            return goldStep;
        }

        public void ShowBanner(string message, float duration = 2.8f)
        {
            _bannerMessage = message;
            _bannerTimer = duration;
        }

        private void Update()
        {
            if (_bannerTimer > 0f) _bannerTimer = Mathf.Max(0f, _bannerTimer - Time.unscaledDeltaTime);
            if (_bagFullNoticeCooldown > 0f) _bagFullNoticeCooldown = Mathf.Max(0f, _bagFullNoticeCooldown - Time.unscaledDeltaTime);

            if (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying))
            {
                ReturnHoldProgress = 0f;
                return;
            }

            UpdateOxygen();
            UpdateEmergencyReturnHold();
        }

        private void UpdateOxygen()
        {
            bool underwater = playerController != null && playerController.IsHeadUnderwater;
            bool recharging = !underwater || InSafeRechargeZone;

            if (recharging)
            {
                CurrentOxygen = Mathf.Min(MaxOxygen, CurrentOxygen + surfaceRechargePerSec * Time.deltaTime);
                _beepCooldown = 0f;
                return;
            }

            float drain = baseDrainPerSec + (playerController != null && playerController.IsBoosting ? boostDrainPerSec : 0f);
            CurrentOxygen = Mathf.Max(0f, CurrentOxygen - drain * Time.deltaTime);

            if (IsLowOxygen && CurrentOxygen > 0f)
            {
                _beepCooldown -= Time.deltaTime;
                if (_beepCooldown <= 0f)
                {
                    if (pickupSystem != null) pickupSystem.PlayOxygenBeep(OxygenRatio);
                    _beepCooldown = Mathf.Lerp(0.32f, 0.95f, OxygenRatio / lowOxygenThreshold);
                }
            }

            if (CurrentOxygen <= 0f)
            {
                double lostGold = Math.Round(PendingGold * emergencyLossRatio);
                BagCount = Math.Floor(BagCount * (1.0 - emergencyLossRatio));
                PendingGold = Math.Max(0, PendingGold - lostGold);
                CurrentOxygen = MaxOxygen;

                if (playerController != null && dockReturnPoint != null)
                {
                    playerController.TeleportTo(dockReturnPoint.position, dockReturnPoint.eulerAngles.y);
                }
                ShowBanner($"Oxygen Depleted! Emergency Surface (-{BigNumberFormatter.Format(lostGold)}G undelivered haul)", 3.8f);
            }
        }

        private void UpdateEmergencyReturnHold()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.isPressed)
            {
                ReturnHoldProgress = Mathf.Clamp01(ReturnHoldProgress + Time.deltaTime / holdReturnDuration);
                if (ReturnHoldProgress >= 1f)
                {
                    ReturnHoldProgress = 0f;
                    if (playerController != null && dockReturnPoint != null)
                    {
                        playerController.TeleportTo(dockReturnPoint.position, dockReturnPoint.eulerAngles.y);
                    }
                    ShowBanner("Returned to Main Harbor Dock!", 1.8f);
                }
            }
            else
            {
                ReturnHoldProgress = Mathf.Max(0f, ReturnHoldProgress - Time.deltaTime * 3.5f);
            }
        }
    }
}
