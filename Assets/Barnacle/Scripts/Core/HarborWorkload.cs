using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace Barnacle.Core
{
    [AutoStaticsCleanup]
    [CreateAssetMenu(menuName = "Barnacle/Harbor workload")]
    public sealed partial class HarborWorkload : ScriptableObject
    {
        private static HarborWorkload _current;
        public static HarborWorkload Current => _current != null ? _current :
            (_current = Resources.Load<HarborWorkload>("HarborWorkload"));

        [System.Serializable]
        public struct District
        {
            [Min(1)] public int Berths, Patches, Layers;
            public int PerBerth => checked(Patches * Layers);
            public int Total => checked(PerBerth * Berths);

            public District(int berths, int patches, int layers)
            {
                Berths = berths;
                Patches = patches;
                Layers = layers;
            }
        }

        // The original work site (including the twin trawlers) counts as berth 1.
        public GameObject crane, container;
        public District[] districts =
        {
            new(1, 2600, 1), new(1, 22000, 1), new(40, 38000, 1),
            new(58, 50000, 1), new(72, 78000, 1), new(88, 105000, 1)
        };
    }
}
