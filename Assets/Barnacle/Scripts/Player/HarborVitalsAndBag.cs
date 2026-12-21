using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// 100% Land Shipyard Bag & Drink Buff Manager:
    /// - NO Oxygen / Drowning stress! Pure cozy dry-dock exploration & scraping.
    /// - STRICT Bag Capacity cap (starts at 45): once full, NO additional barnacles can be picked up
    ///   until the player brings their haul to a Sell Bin and presses [E] for an instant one-shot sale!
    /// - Tracks active Shipyard Drink Buffs (Move Speed, Scrape Haste, Jump Boost) from Water/Drink Stations.
    /// </summary>
    public class HarborVitalsAndBag : MonoBehaviour
    {
        [SerializeField] private float holdReturnDuration = 1.2f;

        [Header("References")]
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private Transform dockReturnPoint;

        private float _bannerTimer;
        private string _bannerMessage;
        private float _bagFullNoticeCooldown;

        // Active temporary Drink / Water Buff
        public string ActiveDrinkBuffName { get; private set; }
        public float DrinkBuffRemaining { get; private set; }
        public float DrinkBuffDuration { get; private set; } = 1f;
        public float DrinkMoveSpeedMult => DrinkBuffRemaining > 0f ? _drinkMoveMult : 1f;
        public float DrinkScrapeSpeedMult => DrinkBuffRemaining > 0f ? _drinkScrapeMult : 1f;
        public float DrinkJumpMult => DrinkBuffRemaining > 0f ? _drinkJumpMult : 1f;
        private float _drinkMoveMult = 1f;
        private float _drinkScrapeMult = 1f;
        private float _drinkJumpMult = 1f;

        public double BagCount { get; private set; }
        public double PendingGold { get; private set; }
        public double MaxBagCapacity => economy != null ? economy.MaxBagCapacity : 45.0;
        public double RemainingBagSpace => Math.Max(0.0, MaxBagCapacity - BagCount);
        public float BagRatio => MaxBagCapacity > 0.1 ? Mathf.Clamp01((float)(BagCount / MaxBagCapacity)) : 0f;
        public bool IsBagNearFull => BagRatio >= 0.85f;
        public bool IsBagFull => BagCount >= MaxBagCapacity - 0.001;

        public float ReturnHoldProgress { get; private set; }
        public string ActiveBanner => _bannerTimer > 0f ? _bannerMessage : null;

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
            if (pickupSystem != null)
            {
                pickupSystem.ConfigureCollector(transform, CanAcceptPickup, TryCollectPickupIntoBag);
            }
        }

        /// <summary>
        /// Strictly blocks pulling or collecting ANY more barnacles once the bag hits capacity (e.g., 45/45)!
        /// </summary>
        public bool CanAcceptPickup() => !IsBagFull;

        public bool TryCollectPickupIntoBag(double countWeight, double goldValue)
        {
            if (IsBagFull)
            {
                NotifyBagFull();
                return false;
            }

            double space = RemainingBagSpace;
            double addedCount = Math.Min(space, Math.Max(1.0, countWeight));
            BagCount = Math.Min(MaxBagCapacity, BagCount + addedCount);
            PendingGold += goldValue;

            if (IsBagFull)
            {
                ShowBanner($"Bag Full ({BigNumberFormatter.Format(MaxBagCapacity)}/{BigNumberFormatter.Format(MaxBagCapacity)})! Go to Sell Bin & Press [E]!", 3.2f);
                _bagFullNoticeCooldown = 3.0f;
            }
            return true;
        }

        public void NotifyBagFull()
        {
            if (_bagFullNoticeCooldown > 0f) return;
            ShowBanner($"Bag Full ({BigNumberFormatter.Format(MaxBagCapacity)})! Bring haul to Sell Bin & Press [E]", 2.2f);
            _bagFullNoticeCooldown = 2.6f;
        }

        /// <summary>
        /// Instant ONE-SHOT sale when pressing [E] at any Sell Bin (no slow waiting!).
        /// </summary>
        public double DrainAllBagInstant(out double itemsSold, out int visualBurstCount)
        {
            itemsSold = BagCount;
            double gold = PendingGold;
            visualBurstCount = BagCount > 0.01 ? Mathf.Clamp((int)Math.Ceiling(BagCount / 3.0), 4, 18) : 0;
            BagCount = 0;
            PendingGold = 0;
            return gold;
        }

        public void ApplyDrinkBuff(string buffName, float durationSeconds, float moveMult, float scrapeSpeedMult, float jumpMult)
        {
            ActiveDrinkBuffName = buffName;
            DrinkBuffDuration = Mathf.Max(1f, durationSeconds);
            DrinkBuffRemaining = durationSeconds;
            _drinkMoveMult = moveMult;
            _drinkScrapeMult = scrapeSpeedMult;
            _drinkJumpMult = jumpMult;
            ShowBanner($"{buffName} Active! ({durationSeconds:F0}s Boost)", 3.0f);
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
            if (DrinkBuffRemaining > 0f) DrinkBuffRemaining = Mathf.Max(0f, DrinkBuffRemaining - Time.deltaTime);

            if (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying))
            {
                ReturnHoldProgress = 0f;
                return;
            }

            UpdateQuickReturnHold();
        }

        private void UpdateQuickReturnHold()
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
                    ShowBanner("Returned to Main Shipyard Pier!", 1.8f);
                }
            }
            else
            {
                ReturnHoldProgress = Mathf.Max(0f, ReturnHoldProgress - Time.deltaTime * 3.5f);
            }
        }
    }
}
