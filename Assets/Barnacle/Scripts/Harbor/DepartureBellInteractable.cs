using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Core;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Manual Ship Departure Approval Bell on the Wooden Dock!
    /// Ships NEVER abruptly leave the instant the last barnacle breaks — instead, the player
    /// finishes collecting & selling their haul, walks up to this bell, and presses [E] to
    /// approve departure & play the Cinemachine Sail-Out -> Next Ship Sail-In cutscene!
    /// </summary>
    public class DepartureBellInteractable : MonoBehaviour
    {
        [SerializeField] private float interactRadius = 4.4f;
        [SerializeField] private Transform bellBeaconVisual;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborBayDirector bayDirector;
        [SerializeField] private HarborEconomyManager economy;

        private GameObject _bellModel;

        public bool IsPlayerInRange { get; private set; }
        public bool HasClearedShipReady => bayDirector != null && bayDirector.TryGetClearedBayReadyForDeparture(out _, out _);

        public void WireReferences(Transform player, HarborBayDirector director, HarborEconomyManager econ, Transform beacon)
        {
            playerTransform = player;
            bayDirector = director;
            economy = econ;
            bellBeaconVisual = beacon;
        }

        private void Start()
        {
            if (bellBeaconVisual != null) bellBeaconVisual.gameObject.SetActive(false);
            _bellModel = HarborPropModel.CreateBell(transform);
        }

        private void OnDestroy() => HarborPropModel.Release(_bellModel);

        private void Update()
        {
            bool ready = HasClearedShipReady;
            if (!ready || playerTransform == null || economy == null || economy.IsShopOpen || economy.IsCutscenePlaying)
            {
                IsPlayerInRange = false;
                return;
            }

            IsPlayerInRange = Vector3.Distance(playerTransform.position, transform.position) <= interactRadius;
            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                bayDirector.TriggerManualDepartureOfClearedBay();
            }
        }
    }
}
