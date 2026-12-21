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

        private Vector3 _baseScale = Vector3.one;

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
            if (bellBeaconVisual != null) _baseScale = bellBeaconVisual.localScale;
        }

        private void Update()
        {
            bool ready = HasClearedShipReady;
            if (bellBeaconVisual != null)
            {
                bellBeaconVisual.gameObject.SetActive(ready);
                if (ready)
                {
                    float pulse = 1f + 0.16f * Mathf.Sin(Time.time * 6f);
                    bellBeaconVisual.localScale = _baseScale * pulse;
                    bellBeaconVisual.Rotate(Vector3.up, 70f * Time.deltaTime, Space.Self);
                }
            }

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
