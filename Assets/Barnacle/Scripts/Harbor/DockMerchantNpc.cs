using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Core;

namespace Barnacle.Harbor
{
    /// <summary>
    /// KayKit Engineer Harbor Mechanic / Merchant standing outside the Dock HQ Shack.
    /// Press [E] nearby to open the Harbor Shop (Upgrades, Tools, Dock HQ Upgrade, Automation Bots).
    /// </summary>
    public class DockMerchantNpc : MonoBehaviour
    {
        [SerializeField] private float interactDistance = 4.4f;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborEconomyManager economy;

        public bool IsPlayerInRange { get; private set; }

        public void WireReferences(Transform player, HarborEconomyManager econ, Transform visual)
        {
            playerTransform = player;
            economy = econ;
            visualRoot = visual;
        }

        private void Update()
        {
            if (playerTransform == null || economy == null || economy.IsCutscenePlaying)
            {
                IsPlayerInRange = false;
                return;
            }

            Vector3 toPlayer = playerTransform.position - transform.position;
            float dist = toPlayer.magnitude;
            IsPlayerInRange = dist <= interactDistance && !economy.IsShopOpen;

            if (dist <= interactDistance * 2.4f && visualRoot != null)
            {
                Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    visualRoot.rotation = Quaternion.Slerp(
                        visualRoot.rotation,
                        Quaternion.LookRotation(flat.normalized, Vector3.up),
                        1f - Mathf.Exp(-6f * Time.deltaTime));
                }
            }

            if (!IsPlayerInRange) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame && !HarborSecrets.ClaimsUse())
            {
                economy.SetShopOpen(true);
            }
        }
    }
}
