using UnityEngine;

namespace Barnacle.Core
{
    [CreateAssetMenu(menuName = "Barnacle/Workshop")]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class WorkshopCatalog : ScriptableObject
    {
        public const int Scrapers = 5;
        public const int MaxRank = 8;
        private static WorkshopCatalog _instance;
        public static WorkshopCatalog Current => _instance != null ? _instance :
            (_instance = Resources.Load<WorkshopCatalog>("Workshop"));

        public float shellHealth = 4f;

        [System.Serializable]
        public struct Gear
        {
            public string Name, Tag, Description;
            public double Price, Upgrade;
            public float Range, Radius, Interval, Power;
            public int Capacity;

            public Gear(string name, string tag, string desc, double price, double upgrade,
                float range, float radius, float interval, float power, int capacity = 0)
            {
                Name = name; Tag = tag; Description = desc;
                Price = price; Upgrade = upgrade;
                Range = range; Radius = radius; Interval = interval;
                Power = power; Capacity = capacity;
            }

            public Gear AtRank(int rank)
            {
                var result = this;
                result.Radius *= 1 + rank * .13f;
                result.Range *= 1 + rank * .045f;
                result.Interval /= 1 + rank * .08f;
                result.Power *= 1 + rank * .25f;
                result.Capacity = Mathf.CeilToInt(Capacity * Mathf.Pow(1.65f, rank));
                return result;
            }
        }

        public Gear[] gear =
        {
            new("Putty knife", "Knife", "Pry off individual shells.", 0, 65, 3.6f, .26f, .26f, .8f),
            new("Wide blade", "Blade", "Strip a band of shells with each push.", 1250, 330, 4.4f, .66f, .22f, 4),
            new("Power brush", "Brush", "Scour dense clusters at close range.", 18000, 3500, 5, 1.35f, .14f, 12),
            new("Pressure jet", "Jet", "Wash several layers off the hull at range.", 140000, 24000, 12, 2.6f, .16f, 32),
            new("Deck washer", "Wash", "Strip deep crust across a wide area.", 3800000, 420000, 24, 5.6f, .24f, 112),
            new("Work glove", "Glove", "Reach down and pick up loose shells.", 0, 40, 3.4f, .65f, .32f, 0, 1),
            new("Scoop", "Scoop", "Sweep a pile into your bag in one stroke.", 620, 180, 4.8f, 1.5f, .35f, 0, 24),
            new("Suction hose", "Hose", "Draw in distant piles while holding RMB.", 28000, 4800, 11, 2.9f, .13f, 0, 480)
        };
    }
}
