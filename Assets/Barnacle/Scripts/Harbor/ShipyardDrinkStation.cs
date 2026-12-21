using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Quadrillion Carrots-inspired Shipyard Water / Drink Buff Dispenser!
    /// Walk up and press [E] to drink -> grants a juicy timed Speed + Scrape Haste + Jump Boost,
    /// AND drinking from each unique station for the first time grants a PERMANENT +5% Speed milestone!
    /// </summary>
    public class ShipyardDrinkStation : MonoBehaviour
    {
        [SerializeField] private string drinkName = "Cold Spring Water";
        [SerializeField] private float buffDuration = 45f;
        [SerializeField] private float moveSpeedMult = 1.25f;
        [SerializeField] private float scrapeSpeedMult = 1.25f;
        [SerializeField] private float jumpMult = 1.12f;
        [SerializeField] private float interactRadius = 3.8f;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private Transform jugVisual;

        private bool _tastedOnce;
        private Vector3 _jugBasePos;

        public string DrinkName => drinkName;
        public bool IsPlayerInRange { get; private set; }
        public bool HasTasted => _tastedOnce;

        public void WireReferences(
            string dName, float dur, float moveM, float scrapeM, float jumpM,
            Transform player, HarborVitalsAndBag vitals, HarborEconomyManager econ, BarnaclePickupSystem pickup, Transform jug)
        {
            drinkName = dName;
            buffDuration = dur;
            moveSpeedMult = moveM;
            scrapeSpeedMult = scrapeM;
            jumpMult = jumpM;
            playerTransform = player;
            vitalsAndBag = vitals;
            economy = econ;
            pickupSystem = pickup;
            jugVisual = jug;
        }

        private void Start()
        {
            if (jugVisual != null) _jugBasePos = jugVisual.localPosition;
        }

        private void Update()
        {
            if (jugVisual != null)
            {
                jugVisual.localPosition = _jugBasePos + new Vector3(0f, Mathf.Sin(Time.time * 2.4f) * 0.06f, 0f);
            }

            if (playerTransform == null || vitalsAndBag == null || (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)))
            {
                IsPlayerInRange = false;
                return;
            }

            IsPlayerInRange = Vector3.Distance(playerTransform.position, transform.position) <= interactRadius;
            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                pickupSystem?.PlayDrinkGulp();
                vitalsAndBag.ApplyDrinkBuff(drinkName, buffDuration, moveSpeedMult, scrapeSpeedMult, jumpMult);

                if (!_tastedOnce)
                {
                    _tastedOnce = true;
                    economy?.RegisterUniqueDrinkTasted();
                    vitalsAndBag.ShowBanner($"First Taste: {drinkName}! Permanent +5% Speed + {buffDuration:F0}s Mega Boost!", 3.8f);
                }
            }
        }
    }
}
