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
            new(1, 2600, 1), new(1, 5200, 2), new(16, 9500, 180),
            new(24, 14500, 224), new(30, 18500, 252), new(32, 26000, 252)
        };
    }
}
