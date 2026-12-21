using UnityEngine;
using Barnacle.Barnacles;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Cozy industrial pneumatic Jump Pad placed beside towering 3-deck & 4-deck dry-dock scaffolding!
    /// Stepping on it launches the player smoothly up onto upper cruise/freighter scaffolding levels.
    /// </summary>
    public class ShipyardJumpPad : MonoBehaviour
    {
        [SerializeField] private float launchVelocityY = 14.5f;
        [SerializeField] private float triggerRadius = 1.65f;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private float _cooldown;

        public void WireReferences(float launchY, Transform player, HarborPlayerController ctrl, BarnaclePickupSystem audio)
        {
            launchVelocityY = launchY;
            playerTransform = player;
            playerController = ctrl;
            pickupSystem = audio;
        }

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
            if (_cooldown > 0f || playerTransform == null || playerController == null) return;

            Vector3 diff = playerTransform.position - transform.position;
            float horizSq = diff.x * diff.x + diff.z * diff.z;
            if (horizSq <= triggerRadius * triggerRadius && diff.y >= -0.4f && diff.y <= 1.8f)
            {
                _cooldown = 0.65f;
                playerController.AddImpulse(new Vector3(0f, launchVelocityY, 0f));
                playerController.AddTrauma(0.18f);
                pickupSystem?.PlayUpgradeSound();
            }
        }
    }
}
