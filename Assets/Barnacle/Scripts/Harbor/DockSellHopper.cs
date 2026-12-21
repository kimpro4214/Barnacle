using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Scripting.LifecycleManagement;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Instant [E] One-Shot Sell Bin placed in every Dry-Dock Zone!
    /// Walk up with a full bag (e.g., 45/45) and press [E] -> sells your ENTIRE haul in ONE instant golden burst!
    /// </summary>
    [AutoStaticsCleanup]
    public partial class DockSellHopper : MonoBehaviour
    {
        [SerializeField] private int requiredBayIndex = 0;
        [SerializeField] private float sellRadius = 4.8f;
        [SerializeField] private Transform beaconVisual;
        [SerializeField] private Transform suctionReceiver;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private Vector3 _beaconBasePos;

        public bool IsUnlocked => economy == null || requiredBayIndex <= economy.MaxUnlockedBayIndex;
        public bool IsPlayerInZone { get; private set; }
        public bool CanSellNow => IsPlayerInZone && vitalsAndBag != null && vitalsAndBag.BagCount > 0.01;
        public float DistanceToPlayer { get; private set; }
        public Vector3 ReceiverPosition => suctionReceiver != null ? suctionReceiver.position : transform.position;

        public static event Action<double> OnAnyGoldDelivered;

        public void WireReferences(
            int bayIndex,
            float radius,
            Transform player,
            HarborVitalsAndBag vitals,
            HarborEconomyManager econ,
            BarnaclePickupSystem pickup,
            Transform beacon,
            Transform receiver)
        {
            requiredBayIndex = bayIndex;
            sellRadius = radius;
            playerTransform = player;
            vitalsAndBag = vitals;
            economy = econ;
            pickupSystem = pickup;
            beaconVisual = beacon;
            suctionReceiver = receiver;
        }

        private void Start()
        {
            if (beaconVisual != null) _beaconBasePos = beaconVisual.localPosition;
        }

        private void Update()
        {
            bool unlocked = IsUnlocked;
            if (beaconVisual != null)
            {
                beaconVisual.gameObject.SetActive(unlocked);
                if (unlocked)
                {
                    bool hasLoot = vitalsAndBag != null && vitalsAndBag.BagCount > 0.01;
                    float bob = hasLoot ? 0.22f : 0.10f;
                    beaconVisual.localPosition = _beaconBasePos + new Vector3(0f, Mathf.Sin(Time.time * (hasLoot ? 5f : 2.2f)) * bob, 0f);
                    beaconVisual.Rotate(Vector3.up, (hasLoot ? 95f : 38f) * Time.deltaTime, Space.Self);
                }
            }

            if (!unlocked || playerTransform == null || vitalsAndBag == null || economy == null || economy.IsShopOpen || economy.IsCutscenePlaying)
            {
                IsPlayerInZone = false;
                return;
            }

            DistanceToPlayer = Vector3.Distance(playerTransform.position, transform.position);
            IsPlayerInZone = DistanceToPlayer <= sellRadius;

            if (!CanSellNow) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                double rawGold = vitalsAndBag.DrainAllBagInstant(out double itemsSold, out int burstCount);
                if (rawGold > 0 || itemsSold > 0)
                {
                    double beforeGold = economy.Gold;
                    economy.AddGold(rawGold, itemsSold);
                    double earnedFinal = Math.Round(economy.Gold - beforeGold);

                    if (pickupSystem != null)
                    {
                        pickupSystem.EmitSellStream(
                            playerTransform.position + Vector3.down * 0.1f,
                            ReceiverPosition,
                            burstCount,
                            playCoinSfx: true);
                    }
                    OnAnyGoldDelivered?.Invoke(earnedFinal);
                }
            }
        }
    }
}
