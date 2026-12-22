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
            if (beaconVisual != null) beaconVisual.gameObject.SetActive(false);
            if (transform.Find("Market sign") == null)
            {
                CreateSellLabel(0);
                CreateSellLabel(180);
            }
        }

        private void CreateSellLabel(float yaw)
        {
            var label = new GameObject("Market sign").AddComponent<TextMesh>();
            label.transform.SetParent(transform,false);
            label.transform.localRotation = Quaternion.Euler(0,yaw,0);
            label.transform.localPosition = Quaternion.Euler(0,yaw,0)*new Vector3(0,.96f,-.62f);
            label.text = "SELL";
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 48;
            label.characterSize = .037f;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(.97f,.83f,.38f);
        }

        private void Update()
        {
            bool unlocked = IsUnlocked;
            if (!unlocked || playerTransform == null || vitalsAndBag == null || economy == null || economy.IsShopOpen || economy.IsCutscenePlaying)
            {
                IsPlayerInZone = false;
                return;
            }

            DistanceToPlayer = Vector3.Distance(playerTransform.position, transform.position);
            IsPlayerInZone = DistanceToPlayer <= sellRadius;

            if (!CanSellNow) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame && !HarborSecrets.ClaimsUse())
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
