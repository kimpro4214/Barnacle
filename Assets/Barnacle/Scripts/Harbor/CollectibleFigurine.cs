using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// 10 Hidden Collectible Barnacle Mascot Figurines scattered across all 5 Dry-Dock Zones!
    /// (Inspired by Quadrillion Carrots's hidden Ninja/Pirate/Chef Carrot Figurines.)
    /// Each figurine found grants a PERMANENT +10% Gold Value Bonus + Gold Prize!
    /// </summary>
    public class CollectibleFigurine : MonoBehaviour
    {
        [SerializeField] private string figurineTitle = "Captain Barnacle";
        [SerializeField] private double bonusGold = 150;
        [SerializeField] private float interactRadius = 3.2f;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private Transform visualSpin;

        private GameObject _model;
        private bool _collected;
        private Vector3 _baseLocalPos;

        public string FigurineTitle => figurineTitle;
        public bool IsCollected => _collected;
        public bool IsPlayerInRange { get; private set; }

        public void WireReferences(
            string title, double gold,
            Transform player, HarborEconomyManager econ, HarborVitalsAndBag vitals, BarnaclePickupSystem pickup, Transform visual)
        {
            figurineTitle = title;
            bonusGold = gold;
            playerTransform = player;
            economy = econ;
            vitalsAndBag = vitals;
            pickupSystem = pickup;
            visualSpin = visual;
        }

        private void Start()
        {
            if (visualSpin == null) return;
            _baseLocalPos = visualSpin.localPosition;
            _model = HarborPropModel.Replace(visualSpin, HarborPropModel.Kind.Trophy);
        }

        private void OnDestroy() => HarborPropModel.Release(_model);

        private void Update()
        {
            if (_collected)
            {
                IsPlayerInRange = false;
                return;
            }

            if (visualSpin != null)
            {
                visualSpin.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                visualSpin.localPosition = _baseLocalPos + new Vector3(0f, Mathf.Sin(Time.time * 3.0f) * 0.12f, 0f);
            }

            if (playerTransform == null || (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)))
            {
                IsPlayerInRange = false;
                return;
            }

            IsPlayerInRange = Vector3.Distance(playerTransform.position, transform.position) <= interactRadius;
            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                _collected = true;
                IsPlayerInRange = false;
                if (visualSpin != null) visualSpin.gameObject.SetActive(false);

                economy?.RegisterFigurineFound(bonusGold);
                pickupSystem?.EmitSellStream(transform.position, playerTransform.position + Vector3.up * 1.2f, 10, playCoinSfx: true);
                int count = economy != null ? economy.FigurinesFound : 1;
                vitalsAndBag?.ShowBanner(
                    $"Found Secret Figurine: {figurineTitle}! ({count}/{HarborEconomyManager.TotalFigurines}) · Permanent +10% Gold!",
                    4.2f);
            }
        }
    }
}
