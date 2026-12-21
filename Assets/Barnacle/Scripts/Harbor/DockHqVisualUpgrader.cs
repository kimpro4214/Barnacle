using UnityEngine;
using Barnacle.Core;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Visually upgrades the Main Harbor Dock HQ as DockHqLevel climbs from Lv.1 to Lv.5!
    /// Lv.1: Wooden Shack -> Lv.2: Cargo Containers -> Lv.3: Harbor Tower Crane -> Lv.4: Industrial Warehouse -> Lv.5: Port Terminal HQ!
    /// </summary>
    public class DockHqVisualUpgrader : MonoBehaviour
    {
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private GameObject[] level2UnlockObjects;
        [SerializeField] private GameObject[] level3UnlockObjects;
        [SerializeField] private GameObject[] level4UnlockObjects;
        [SerializeField] private GameObject[] level5UnlockObjects;

        public void WireReferences(
            HarborEconomyManager econ,
            GameObject[] lv2,
            GameObject[] lv3,
            GameObject[] lv4,
            GameObject[] lv5)
        {
            economy = econ;
            level2UnlockObjects = lv2;
            level3UnlockObjects = lv3;
            level4UnlockObjects = lv4;
            level5UnlockObjects = lv5;
        }

        private void Start()
        {
            if (economy != null)
            {
                economy.OnZoneClearedAndNextUnlocked += HandleZoneUnlocked;
                ApplyVisualLevel(economy.DockHqLevel);
            }
        }

        private void OnDestroy()
        {
            if (economy != null) economy.OnZoneClearedAndNextUnlocked -= HandleZoneUnlocked;
        }

        private void HandleZoneUnlocked(int _)
        {
            if (economy != null) ApplyVisualLevel(economy.DockHqLevel);
        }

        private void ApplyVisualLevel(int level)
        {
            SetActiveAll(level2UnlockObjects, level >= 2);
            SetActiveAll(level3UnlockObjects, level >= 3);
            SetActiveAll(level4UnlockObjects, level >= 4);
            SetActiveAll(level5UnlockObjects, level >= 5);
        }

        private static void SetActiveAll(GameObject[] arr, bool active)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] != null) arr[i].SetActive(active);
            }
        }
    }
}
