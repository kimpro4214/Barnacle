using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Dock Shack Merchant NPC standing on the walkable wooden harbor dock.
    /// Turns gently toward nearby players and opens UpgradeShopManager when pressing [E].
    /// </summary>
    public class MerchantNpcInteractable : MonoBehaviour
    {
        [Header("Interaction Tuning")]
        [SerializeField] private float interactDistance = 4.2f;
        [SerializeField] private string merchantName = "Harbor Dock Merchant";
        [SerializeField] private Transform visualRoot;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private UpgradeShopManager shopManager;

        public bool IsPlayerInRange { get; private set; }
        public string MerchantName => merchantName;

        public void WireReferences(Transform player, UpgradeShopManager shop, Transform visual = null)
        {
            playerTransform = player;
            shopManager = shop;
            visualRoot = visual != null ? visual : transform;
        }

        private void Update()
        {
            if (playerTransform == null || shopManager == null)
            {
                IsPlayerInRange = false;
                return;
            }

            if (shopManager.IsCutscenePlaying)
            {
                IsPlayerInRange = false;
                return;
            }

            Vector3 toPlayer = playerTransform.position - transform.position;
            float dist = toPlayer.magnitude;
            IsPlayerInRange = dist <= interactDistance && !shopManager.IsShopOpen;

            // Gently face the player on the dock
            if (dist <= interactDistance * 2.2f && visualRoot != null)
            {
                Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, targetRot, 1f - Mathf.Exp(-6f * Time.deltaTime));
                }
            }

            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool interactPressed = (kb != null && kb.eKey.wasPressedThisFrame) ||
                                   (pad != null && pad.buttonNorth.wasPressedThisFrame);

            if (interactPressed)
            {
                shopManager.SetShopOpen(true);
            }
        }
    }
}
