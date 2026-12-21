using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Dockside climb ladder trigger: whenever a swimmer approaches a dock ladder,
    /// pressing [E] smoothly lifts them right onto the wooden dock deck!
    /// </summary>
    public class DockLadderTrigger : MonoBehaviour
    {
        [SerializeField] private float climbRadius = 4.2f;
        [SerializeField] private Transform dockTopDestination;
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborEconomyManager economy;

        public bool IsPlayerInRange { get; private set; }

        public void WireReferences(Transform topDest, HarborPlayerController player, HarborEconomyManager econ)
        {
            dockTopDestination = topDest;
            playerController = player;
            economy = econ;
        }

        private void Update()
        {
            if (playerController == null || dockTopDestination == null || (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)))
            {
                IsPlayerInRange = false;
                return;
            }

            float dist = Vector3.Distance(playerController.transform.position, transform.position);
            IsPlayerInRange = playerController.IsSwimming && dist <= climbRadius;

            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                playerController.TeleportTo(dockTopDestination.position, dockTopDestination.eulerAngles.y);
            }
        }
    }
}
