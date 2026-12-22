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
        private GameObject _model;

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
            bool water = drinkName == "Cold Spring Water";
            _model = HarborPropModel.Replace(transform, water ? HarborPropModel.Kind.Water : HarborPropModel.Kind.Vending);
            if (_model == null) return;
            _model.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var label = new GameObject("Refill sign").AddComponent<TextMesh>();
            label.transform.SetParent(_model.transform, false);
            label.transform.localPosition = new Vector3(0, 1.73f, .384f);
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            label.text = water ? "WATER" : "DRINKS";
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 52;
            label.characterSize = .023f;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(.025f,.16f,.23f);
        }

        private void OnDestroy() => HarborPropModel.Release(_model);

        private void Update()
        {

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
