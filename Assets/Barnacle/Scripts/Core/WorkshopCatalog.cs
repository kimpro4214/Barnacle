using UnityEngine;

namespace Barnacle.Core
{
    [CreateAssetMenu(menuName = "Barnacle/Workshop")]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class WorkshopCatalog : ScriptableObject
    {
        public const int Scrapers = 5;
        public const int MaxRank = 8;
        public const int StatCount = 4;
        public enum GearStat { Output, Area, Speed, Reach }

        [System.Serializable]
        public struct UpgradeSet
        {
            public string Output, Area, Speed, Reach;
            public StatUpgrade OutputUpgrade, AreaUpgrade, SpeedUpgrade, ReachUpgrade;
            public UpgradeSet(string output, string area, string speed, string reach, bool collector = false, float outputGrowth = .25f, int outputMax = MaxRank)
            {
                Output = output; Area = area; Speed = speed; Reach = reach;
                OutputUpgrade = new(collector ? 1.65f : outputGrowth, .40) { MaxLevel = outputMax };
                AreaUpgrade = new(.13f, .25);
                SpeedUpgrade = new(.08f, .20);
                ReachUpgrade = new(.045f, .15);
            }

            public StatUpgrade Upgrade(GearStat stat) => stat switch
            {
                GearStat.Output => OutputUpgrade, GearStat.Area => AreaUpgrade,
                GearStat.Speed => SpeedUpgrade, _ => ReachUpgrade
            };

            public string Name(GearStat stat) => stat switch
            {
                GearStat.Output => Output, GearStat.Area => Area,
                GearStat.Speed => Speed, _ => Reach
            };
        }

        public UpgradeSet[] upgrades =
        {
            new("Prying force", "Blade radius", "Stroke rate", "Working reach", outputGrowth: 0.50f),
            new("Prying force", "Sweep radius", "Stroke rate", "Working reach", outputMax: 0),
            new("Scrubbing force", "Brush radius", "Rotation rate", "Working reach", outputMax: 0),
            new("Water pressure", "Spray radius", "Pulse rate", "Jet distance", outputMax: 0),
            new("Pump output", "Wash radius", "Wash rate", "Jet distance", outputMax: 0),
            new("Gather amount", "Gather radius", "Pickup rate", "Pickup reach", true),
            new("Scoop capacity", "Scoop radius", "Scoop rate", "Scoop reach", true),
            new("Suction amount", "Suction radius", "Suction rate", "Hose reach", true)
        };

        [System.Serializable]
        public struct StatUpgrade
        {
            public float Growth;
            public double CostShare, CostGrowth;
            public int MaxLevel;
            public StatUpgrade(float growth, double share)
            { Growth = growth; CostShare = share; CostGrowth = 1.85; MaxLevel = MaxRank; }
        }

        public StatUpgrade UpgradeFor(int index, GearStat stat) => upgrades[index].Upgrade(stat);

        public string StatUnit(int index, GearStat stat) => stat switch
        {
            GearStat.Output => index < Scrapers ? "HP" : "shells",
            GearStat.Speed => "/s",
            _ => "m"
        };
        private static WorkshopCatalog _instance;
        public static WorkshopCatalog Current => _instance != null ? _instance :
            (_instance = Resources.Load<WorkshopCatalog>("Workshop"));

        public float shellHealth = 100f;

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

            public Gear Apply(GearStat stat, int rank, float growth)
            {
                var result = this;
                switch (stat)
                {
                    case GearStat.Output:
                        if (Capacity > 0) result.Capacity = Mathf.CeilToInt(Capacity * Mathf.Pow(growth, rank));
                        else result.Power *= 1 + rank * growth;
                        break;
                    case GearStat.Area: result.Radius *= 1 + rank * growth; break;
                    case GearStat.Speed: result.Interval /= 1 + rank * growth; break;
                    case GearStat.Reach: result.Range *= 1 + rank * growth; break;
                }
                return result;
            }

            public float Value(GearStat stat) => stat switch
            {
                GearStat.Output => Capacity > 0 ? Capacity : Power,
                GearStat.Area => Radius, GearStat.Speed => 1f / Interval, _ => Range
            };
        }

        public Gear[] gear =
        {
            new("Putty knife", "Knife", "Pry off individual shells.", 0, 65, 3.6f, .26f, .25f, 20f),
            new("Wide blade", "Blade", "Strip a band of shells with each push.", 1250, 330, 4.4f, .30f, .22f, 100),
            new("Power brush", "Brush", "Scour dense clusters at close range.", 48000, 11000, 6.5f, .56f, .13f, 100),
            new("Pressure jet", "Jet", "Wash a wide hull section in one hit.", 8500000, 1400000, 14, 1.02f, .13f, 100),
            new("Deck washer", "Wash", "Clear enormous hull sections in one hit.", 480000000, 75000000, 26, 1.68f, .15f, 100),
            new("Work glove", "Glove", "Reach down and pick up loose shells.", 0, 40, 3.4f, .65f, .30f, 0, 1),
            new("Scoop", "Scoop", "Sweep a pile into your bag in one stroke.", 620, 180, 4.8f, 1.5f, .32f, 0, 24),
            new("Suction hose", "Hose", "Draw in distant piles while holding RMB.", 160000, 28000, 11, 2.9f, .13f, 0, 480)
        };
    }
}
