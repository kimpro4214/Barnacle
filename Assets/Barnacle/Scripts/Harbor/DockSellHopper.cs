using System;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Auto-suction Sell Hopper (placed on the Main Harbor Dock and at each unlocked Bay's field buoy).
    /// When the player walks/swims near, vacuums their collected bag into gold with live stream particles,
    /// coin chimes, and oxygen refill.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class DockSellHopper : MonoBehaviour
    {
        [SerializeField] private int requiredBayIndex = 0;
        [SerializeField] private float sellRadius = 5.5f;
        [SerializeField] private float sellTickInterval = 0.06f;
        [SerializeField] private Transform beaconVisual;
        [SerializeField] private Transform suctionReceiver;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private float _cooldown;
        private double _batchGold;
        private float _batchTimer;
        private Vector3 _beaconBasePos;

        public bool IsUnlocked => economy == null || requiredBayIndex <= economy.MaxUnlockedBayIndex;
        public bool IsPlayerInZone { get; private set; }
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
                    beaconVisual.localPosition = _beaconBasePos + new Vector3(0f, Mathf.Sin(Time.time * 2.5f) * 0.14f, 0f);
                    beaconVisual.Rotate(Vector3.up, 42f * Time.deltaTime, Space.Self);
                }
            }

            if (!unlocked || playerTransform == null || vitalsAndBag == null || economy == null)
            {
                IsPlayerInZone = false;
                return;
            }

            DistanceToPlayer = Vector3.Distance(playerTransform.position, transform.position);
            IsPlayerInZone = DistanceToPlayer <= sellRadius;

            if (IsPlayerInZone)
            {
                vitalsAndBag.InSafeRechargeZone = true;

                if (vitalsAndBag.BagCount > 0.01)
                {
                    _cooldown -= Time.deltaTime;
                    if (_cooldown <= 0f)
                    {
                        _cooldown = sellTickInterval;
                        double step = Math.Max(3.0, vitalsAndBag.MaxBagCapacity / 16.0);
                        double earned = vitalsAndBag.DrainBagStep(step, out int visCount);

                        if (earned > 0 || visCount > 0)
                        {
                            economy.AddGold(earned);
                            _batchGold += earned;
                            _batchTimer = 0.28f;

                            if (pickupSystem != null)
                            {
                                pickupSystem.EmitSellStream(
                                    playerTransform.position + Vector3.down * 0.1f,
                                    ReceiverPosition,
                                    visCount,
                                    playCoinSfx: true);
                            }
                        }
                    }
                }
            }
            else if (requiredBayIndex == 0 && vitalsAndBag.InSafeRechargeZone && DistanceToPlayer > sellRadius + 0.5f)
            {
                vitalsAndBag.InSafeRechargeZone = false;
            }

            if (_batchTimer > 0f)
            {
                _batchTimer -= Time.deltaTime;
                if (_batchTimer <= 0f && _batchGold > 0.5)
                {
                    OnAnyGoldDelivered?.Invoke(Math.Round(_batchGold));
                    _batchGold = 0;
                }
            }
        }
    }
}
