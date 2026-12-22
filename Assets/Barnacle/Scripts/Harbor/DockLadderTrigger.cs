using System.Collections.Generic;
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
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class DockLadderTrigger : MonoBehaviour
    {
        private static readonly List<DockLadderTrigger> Active = new();
        [SerializeField] private float climbRadius = 2.6f;
        [SerializeField] private int requiredBayIndex;
        [SerializeField] private string prompt = "Climb ladder";
        private float _nextUse;
        private MeshRenderer _sign;

        public static string CurrentPrompt
        {
            get
            {
                foreach (var ladder in Active)
                    if (ladder.IsPlayerInRange) return ladder.prompt;
                return null;
            }
        }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() { Active.Remove(this); IsPlayerInRange = false; }
        [SerializeField] private Transform dockTopDestination;
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborEconomyManager economy;

        public bool IsPlayerInRange { get; private set; }

        public void WireReferences(Transform topDest, HarborPlayerController player, HarborEconomyManager econ, int zone = 0, string hint = "Climb ladder")
        {
            dockTopDestination = topDest;
            playerController = player;
            economy = econ;
            requiredBayIndex = zone;
            prompt = hint;
        }

        public void SetRequiredBay(int zone) => requiredBayIndex = zone;

        private void Start() => _sign = GetComponentInChildren<TextMesh>()?.GetComponent<MeshRenderer>();

        private void Update()
        {
            if (playerController == null || dockTopDestination == null || (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying || economy.MaxUnlockedBayIndex < requiredBayIndex)))
            {
                IsPlayerInRange = false;
                if (_sign != null) _sign.enabled = false;
                return;
            }

            float dist = Vector3.Distance(playerController.transform.position, transform.position);
            IsPlayerInRange = dist <= climbRadius;
            if (_sign != null) _sign.enabled = dist < 9f;

            if (!IsPlayerInRange) return;

            Keyboard kb = Keyboard.current;
            if ((kb?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonNorth.wasPressedThisFrame == true) && !HarborSecrets.ClaimsUse())
                TryClimb();
        }

        public bool TryClimb()
        {
            if (!IsPlayerInRange || Time.unscaledTime < _nextUse) return false;
            foreach (var ladder in Active)
                ladder._nextUse = Time.unscaledTime + .5f;
            playerController.TeleportTo(dockTopDestination.position, dockTopDestination.eulerAngles.y);
            IsPlayerInRange = false;
            return true;
        }
    }
}
