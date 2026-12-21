using System;
using UnityEngine;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Quadrillion-Carrots-inspired Barge auto-suction sell zone.
    /// Swim near the glowing buoy beside the work boat to vacuum your collection bag
    /// straight into the barge for live gold + coin-chime audio + oxygen refill.
    /// </summary>
    public class BargeSellZone : MonoBehaviour
    {
        [Header("Zone Tuning")]
        [SerializeField] private float sellRadius = 6.5f;
        [SerializeField] private float sellTickInterval = 0.065f;
        [SerializeField] private int baseDrainPerTick = 4;

        [Header("Visual Beacon")]
        [SerializeField] private Transform beaconVisual;
        [SerializeField] private Transform suctionReceiverPoint;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private DiverVitalsAndBag vitalsAndBag;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private BarnaclePopFeedback popFeedback;

        private float _sellCooldown;
        private float _sessionSoldGold;
        private float _popupBatchTimer;
        private Vector3 _beaconBasePos;

        public bool IsPlayerInZone { get; private set; }
        public float DistanceToPlayer { get; private set; }

        public event Action<double> OnGoldDeliveredBurst;

        public void WireReferences(
            Transform player,
            DiverVitalsAndBag vitals,
            UpgradeShopManager shop,
            BarnaclePopFeedback feedback,
            Transform beacon,
            Transform receiver)
        {
            playerTransform = player;
            vitalsAndBag = vitals;
            shopManager = shop;
            popFeedback = feedback;
            beaconVisual = beacon;
            suctionReceiverPoint = receiver;
        }

        private void Start()
        {
            if (beaconVisual != null)
            {
                _beaconBasePos = beaconVisual.localPosition;
            }
        }

        private void Update()
        {
            AnimateBeacon();

            if (playerTransform == null || vitalsAndBag == null || shopManager == null) return;

            DistanceToPlayer = Vector3.Distance(playerTransform.position, transform.position);
            IsPlayerInZone = DistanceToPlayer <= sellRadius;
            vitalsAndBag.InSafeRechargeZone = IsPlayerInZone;

            if (!IsPlayerInZone)
            {
                FlushPopupBatch();
                return;
            }

            if (vitalsAndBag.BagCount > 0)
            {
                _sellCooldown -= Time.deltaTime;
                if (_sellCooldown <= 0f)
                {
                    _sellCooldown = sellTickInterval;
                    // Scale drain chunk with bag size so giant bags still sell briskly (~1.2s total)
                    int dynamicStep = Mathf.Max(baseDrainPerTick, Mathf.CeilToInt(vitalsAndBag.MaxBagCapacity / 18f));
                    double earned = vitalsAndBag.DrainBagStep(dynamicStep, out int drainedCount);

                    if (drainedCount > 0)
                    {
                        shopManager.AddGold(earned);
                        _sessionSoldGold += (float)earned;
                        _popupBatchTimer = 0.28f;

                        if (popFeedback != null)
                        {
                            Vector3 fromPos = playerTransform.position + Vector3.down * 0.15f;
                            Vector3 toPos = suctionReceiverPoint != null ? suctionReceiverPoint.position : transform.position;
                            popFeedback.EmitSellStream(fromPos, toPos, Mathf.Min(drainedCount, 6));
                        }
                    }
                }
            }

            if (_popupBatchTimer > 0f)
            {
                _popupBatchTimer -= Time.deltaTime;
                if (_popupBatchTimer <= 0f)
                {
                    FlushPopupBatch();
                }
            }
        }

        private void FlushPopupBatch()
        {
            if (_sessionSoldGold > 0.5f)
            {
                OnGoldDeliveredBurst?.Invoke(Math.Round(_sessionSoldGold));
                _sessionSoldGold = 0f;
            }
        }

        private void AnimateBeacon()
        {
            if (beaconVisual == null) return;
            float bob = Mathf.Sin(Time.time * 2.4f) * 0.16f;
            beaconVisual.localPosition = _beaconBasePos + new Vector3(0f, bob, 0f);
            beaconVisual.Rotate(Vector3.up, 38f * Time.deltaTime, Space.Self);
        }
    }
}
