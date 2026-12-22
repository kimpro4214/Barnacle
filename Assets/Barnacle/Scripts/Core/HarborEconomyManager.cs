using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;

namespace Barnacle.Core
{
    public enum DiverStatType
    {
        ScrapePower,
        ScrapeRadius,
        BagCapacity,
        WorkBoots,
        ScoopAndValue
    }

    public enum AutomationBotRole
    {
        Scraper = 0,   // 캐는 로봇 (Drone_Saw_Full): knocks barnacles off hull onto floor
        Collector = 1, // 줍는 로봇 (Beacon_Drone): scoops floor piles into Zone Collection Crate
        Seller = 2     // 파는 로봇 (Drone_truck): hauls Zone Crate haul to Market & sells for Gold!
    }

    /// <summary>
    /// 10-Hour Hardcore Steam Incremental Economy & 6-Zone Progression Manager:
    /// - Early game (Hours 0..3) is genuinely gritty & manual: tough barnacles, tight putty knife radius,
    ///   strict 45-item bag cap, and steep upgrade milestones so every tool & robot feels monumental!
    /// - 6 Progressive Dry-Dock Zones (~1.4M total barnacles, including Modeled Whale & Modeled Cruise Liner).
    /// - 3-Role Automation Pipeline: Scraper Bot -> Floor -> Collector Bot -> Zone Crate -> Seller Truck -> Gold!
    /// </summary>
    public class HarborEconomyManager : MonoBehaviour
    {
        public const int MaxZones = 6;
        public const int TotalFigurines = 10;

        [Serializable]
        public struct StatConfig
        {
            public DiverStatType Type;
            public string Name;
            public string Effect;
            public double BaseCost;
            public double GrowthRate;
            public int MaxLevel;
        }

        [Header("Worker Upgrades (Tuned for 10-Hour High-Volume Instant-Pop Curve)")]
        [SerializeField] private StatConfig[] statConfigs =
        {
            new() { Type = DiverStatType.BagCapacity,   Name = "Collection Bag",   Effect = "x1.48 Max Bag Capacity",    BaseCost = 85,  GrowthRate = 1.48, MaxLevel = 24 },
            new() { Type = DiverStatType.WorkBoots,     Name = "Shipyard Boots",   Effect = "+9% Walk Speed & Jump",     BaseCost = 100, GrowthRate = 1.46, MaxLevel = 16 },
            new() { Type = DiverStatType.ScoopAndValue, Name = "Gold Appraisal",   Effect = "+22% Sell Value & Scoop",   BaseCost = 150, GrowthRate = 1.66, MaxLevel = 20 }
        };

        private int[,] _ranks;
        public int CollectorIndex { get; private set; }
        public int GearCount => WorkshopCatalog.Current.gear.Length;
        public int Rank(int index, WorkshopCatalog.GearStat stat) => _ranks[index, (int)stat];
        public WorkshopCatalog.Gear Gear(int index, WorkshopCatalog.GearStat? preview = null)
        {
            var catalog = WorkshopCatalog.Current;
            var gear = catalog.gear[index];
            for (int i = 0; i < WorkshopCatalog.StatCount; i++)
            {
                var stat = (WorkshopCatalog.GearStat)i;
                var config = catalog.UpgradeFor(index, stat);
                int rank = Math.Min(config.MaxLevel, Rank(index, stat) + (preview == stat ? 1 : 0));
                gear = gear.Apply(stat, rank, config.Growth);
            }
            if(index >= ToolCount) gear.Range *= 1f+RecoveredModules*.08f;
            return gear;
        }

        public double WorkshopCost(int index, WorkshopCatalog.GearStat stat)
        {
            var catalog = WorkshopCatalog.Current;
            var config = catalog.UpgradeFor(index, stat);
            return Math.Max(1, Math.Round(catalog.gear[index].Upgrade * config.CostShare *
                Math.Pow(config.CostGrowth, Rank(index, stat))));
        }

        public bool IsGearStatMaxed(int index, WorkshopCatalog.GearStat stat) =>
            Rank(index, stat) >= WorkshopCatalog.Current.UpgradeFor(index, stat).MaxLevel;

        public bool CanUpgradeGear(int index, WorkshopCatalog.GearStat stat) =>
            IsToolUnlocked(index) && !IsGearStatMaxed(index, stat) && Gold >= WorkshopCost(index, stat);

        public bool EquipCollector(int index)
        {
            if (index < ToolCount || !IsToolUnlocked(index)) return false;
            CollectorIndex = index;
            return true;
        }

        public bool TryUpgradeGear(int index, WorkshopCatalog.GearStat stat)
        {
            if ((int)stat < 0 || (int)stat >= WorkshopCatalog.StatCount || !CanUpgradeGear(index, stat)) return false;
            Gold -= WorkshopCost(index, stat);
            _ranks[index, (int)stat]++;
            pickupSystem?.PlayUpgradeSound();
            OnUpgradesChanged?.Invoke();
            return true;
        }

        [Header("Zone Mastery Rewards (Unlocked ONLY by 100% Clearing Previous Zone!)")]
        [SerializeField] private string[] zoneMasteryRewardLabels =
        {
            "+25% Permanent Scrape Power",
            "+25% Permanent Walk & Sprint Speed",
            "+45% Permanent Bag Capacity",
            "+35% Permanent Gold Value",
            "+50% Permanent Robot Speed (Whale Rescued!)",
            "GRAND SHIPYARD MASTER! (100% Cruise Liner Cleared!)"
        };

        [Header("3-Role Automation Robot Base Costs (Scraper / Collector / Seller)")]
        [SerializeField] private double scraperBotBaseCost = 12000;
        [SerializeField] private double collectorBotBaseCost = 14500;
        [SerializeField] private double sellerBotBaseCost = 18000;

        [Header("References")]
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private int[] _statLevels;
        private bool[] _toolsUnlocked;
        private bool[] _zonesCleared = new bool[MaxZones];
        private int[,] _botsPerZoneRole = new int[MaxZones, 3];
        private double[] _zoneCrateItems = new double[MaxZones];
        private double[] _zoneCrateRawGold = new double[MaxZones];
        private readonly Vector3[] _crateDepots=new Vector3[MaxZones];
        private readonly bool[] _hasCrateDepot=new bool[MaxZones];

        public double Gold { get; private set; }
        public double LifetimeGold { get; private set; }
        public double LifetimeBarnaclesSold { get; private set; }
        public int MaxUnlockedBayIndex { get; private set; } = 0; // 0..5
        public int DockHqLevel => MaxUnlockedBayIndex + 1;
        public int FigurinesFound { get; private set; }
        public int UniqueDrinksTasted { get; private set; }
        public int CrabsCaught { get; private set; }
        private readonly bool[] _recoveredModules=new bool[MaxZones];
        public int RecoveredModules { get; private set; }
        public bool IsGameCompleted => _zonesCleared[MaxZones - 1];

        public bool IsShopOpen { get; private set; }
        public bool IsCutscenePlaying { get; set; }

        private double _gpsAccum;
        private float _gpsTimer;
        public double CurrentGps { get; private set; }

        public event Action<int> OnToolUnlocked;
        public event Action<int> OnZoneClearedAndNextUnlocked;
        public event Action<int, AutomationBotRole> OnBotPurchased;
        public event Action OnUpgradesChanged;

        public StatConfig[] StatConfigs => statConfigs;
        public int ToolCount => WorkshopCatalog.Scrapers;

        // Permanent Mastery & Collectible Multipliers
        public float ZonePowerBonus => _zonesCleared[0] ? 1.25f : 1.0f;
        public float ZoneSpeedBonus => _zonesCleared[1] ? 1.25f : 1.0f;
        public float ZoneBagBonus => _zonesCleared[2] ? 1.45f : 1.0f;
        public float ZoneGoldBonus => _zonesCleared[3] ? 1.35f : 1.0f;
        public float ZoneRobotSpeedBonus => _zonesCleared[4] ? 1.50f : 1.0f;
        public float FigurineGoldBonus => 1.0f + FigurinesFound * 0.10f;
        public float DrinkPermanentSpeedBonus => 1.0f + UniqueDrinksTasted * 0.05f;

        // Live Stats
        public double MaxBagCapacity => Math.Round(45.0 * Math.Pow(1.48, GetStatLevel(DiverStatType.BagCapacity)) * ZoneBagBonus);
        public float MoveSpeedMultiplier => (1f + GetStatLevel(DiverStatType.WorkBoots) * 0.09f) * ZoneSpeedBonus * DrinkPermanentSpeedBonus;
        public float JumpMultiplier => 1f + GetStatLevel(DiverStatType.WorkBoots) * 0.05f;
        public float GoldValueMultiplier => (1f + GetStatLevel(DiverStatType.ScoopAndValue) * 0.22f) * ZoneGoldBonus * FigurineGoldBonus;

        public void WireReferences(BarnaclePickupSystem pickup) => pickupSystem = pickup;

        public void InitializeForTests()
        {
            // Older scenes serialized two global tool bonuses. Only worker traits remain here.
            statConfigs = Array.FindAll(statConfigs, s => s.Type != DiverStatType.ScrapePower && s.Type != DiverStatType.ScrapeRadius);
            for (int i = 0; i < statConfigs.Length; i++)
                if (statConfigs[i].Type == DiverStatType.ScoopAndValue) statConfigs[i].Effect = "+22% base sell value";
            _statLevels = new int[Enum.GetValues(typeof(DiverStatType)).Length];
            _toolsUnlocked = new bool[GearCount];
            _ranks = new int[GearCount, WorkshopCatalog.StatCount];
            _toolsUnlocked[CollectorIndex = ToolCount] = true;
            _toolsUnlocked[0] = true;
            _zonesCleared = new bool[MaxZones];
            _botsPerZoneRole = new int[MaxZones, 3];
            Array.Clear(_recoveredModules,0,_recoveredModules.Length);
            Array.Clear(_hasCrateDepot,0,_hasCrateDepot.Length);
            RecoveredModules=0;
            _zoneCrateItems = new double[MaxZones];
            _zoneCrateRawGold = new double[MaxZones];
            Gold = 0;
            LifetimeGold = 0;
            LifetimeBarnaclesSold = 0;
            MaxUnlockedBayIndex = 0;
        }

        private void Awake()
        {
            if (_statLevels == null) InitializeForTests();
        }

        private void Update()
        {
            _gpsTimer += Time.unscaledDeltaTime;
            if (_gpsTimer >= 2.0f)
            {
                CurrentGps = _gpsAccum / _gpsTimer;
                _gpsAccum = 0;
                _gpsTimer = 0f;
            }

            if (IsCutscenePlaying)
            {
                if (IsShopOpen) SetShopOpen(false);
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (IsShopOpen && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame))
                SetShopOpen(false);
            else if (!IsShopOpen && (kb.bKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                SetShopOpen(true);
        }

        public void SetShopOpen(bool open)
        {
            if (IsShopOpen == open) return;
            IsShopOpen = open;
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        public void AddGold(double rawAmount, double barnaclesSold = 0)
        {
            if (rawAmount <= 0) return;
            double finalGold = Math.Round(rawAmount * GoldValueMultiplier);
            Gold += finalGold;
            LifetimeGold += finalGold;
            LifetimeBarnaclesSold += barnaclesSold;
            _gpsAccum += finalGold;
        }

        public void AddBonusGoldFlat(double amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            LifetimeGold += amount;
            _gpsAccum += amount;
        }

        // --- Zone Collection Crates (Collector Bots deposit here -> Seller Truck Bots haul & sell!) ---
        public double GetZoneCrateItems(int zone) => _zoneCrateItems[Mathf.Clamp(zone, 0, MaxZones - 1)];
        public double GetZoneCrateRawGold(int zone) => _zoneCrateRawGold[Mathf.Clamp(zone, 0, MaxZones - 1)];

        public bool TryGetCrateDepot(int zone,out Vector3 depot)
        {
            depot=_crateDepots[zone];
            return _hasCrateDepot[zone];
        }

        public void DepositIntoZoneCrate(int zone, double items, double rawGold, Vector3? depot = null)
        {
            if (zone < 0 || zone >= MaxZones) return;
            if(depot.HasValue && (!_hasCrateDepot[zone] || _zoneCrateItems[zone]<=.01))
            {
                _crateDepots[zone]=depot.Value;
                _hasCrateDepot[zone]=true;
            }
            _zoneCrateItems[zone] += items;
            _zoneCrateRawGold[zone] += rawGold;
        }

        public bool WithdrawFromZoneCrate(int zone, double maxItems, out double takenItems, out double takenRawGold)
        {
            takenItems = 0;
            takenRawGold = 0;
            if (zone < 0 || zone >= MaxZones || _zoneCrateItems[zone] <= 0.01) return false;

            if (_zoneCrateItems[zone] <= maxItems)
            {
                takenItems = _zoneCrateItems[zone];
                takenRawGold = _zoneCrateRawGold[zone];
                _zoneCrateItems[zone] = 0;
                _zoneCrateRawGold[zone] = 0;
                _hasCrateDepot[zone]=false;
            }
            else
            {
                double frac = maxItems / _zoneCrateItems[zone];
                takenItems = maxItems;
                takenRawGold = _zoneCrateRawGold[zone] * frac;
                _zoneCrateItems[zone] -= takenItems;
                _zoneCrateRawGold[zone] -= takenRawGold;
            }
            return true;
        }

        public bool IsZoneCleared(int zoneIndex) => zoneIndex >= 0 && zoneIndex < MaxZones && _zonesCleared[zoneIndex];
        public string GetZoneMasteryReward(int zoneIndex) => zoneMasteryRewardLabels[Mathf.Clamp(zoneIndex, 0, zoneMasteryRewardLabels.Length - 1)];

        public bool MarkZoneCleared(int zoneIndex)
        {
            if (zoneIndex < 0 || zoneIndex >= MaxZones || _zonesCleared[zoneIndex]) return false;

            _zonesCleared[zoneIndex] = true;
            int nextZone = zoneIndex + 1;
            if (nextZone < MaxZones && nextZone > MaxUnlockedBayIndex) MaxUnlockedBayIndex = nextZone;

            if (pickupSystem != null) pickupSystem.PlayContractComplete();
            OnZoneClearedAndNextUnlocked?.Invoke(nextZone);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        public void RegisterFigurineFound(double bonusGold)
        {
            FigurinesFound = Mathf.Min(TotalFigurines, FigurinesFound + 1);
            AddBonusGoldFlat(bonusGold);
            if (pickupSystem != null) pickupSystem.PlayContractComplete();
            OnUpgradesChanged?.Invoke();
        }

        public void RegisterUniqueDrinkTasted()
        {
            UniqueDrinksTasted++;
            OnUpgradesChanged?.Invoke();
        }

        public void RegisterGoldenCrabCaught(double bonusGold)
        {
            CrabsCaught++;
            AddBonusGoldFlat(bonusGold);
            if (pickupSystem != null) pickupSystem.PlayContractComplete();
            OnUpgradesChanged?.Invoke();
        }

        public bool RecoverSecretModule(int zone)
        {
            if(zone<0 || zone>=MaxZones || zone>MaxUnlockedBayIndex || _recoveredModules[zone]) return false;
            _recoveredModules[zone]=true;
            RecoveredModules++;
            AddBonusGoldFlat(100*Math.Pow(5,zone));
            pickupSystem?.PlayContractComplete();
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Stat Upgrades ---
        public int GetStatLevel(DiverStatType t) => _statLevels[(int)t];
        public bool IsStatMaxed(int i) => GetStatLevel(statConfigs[i].Type) >= statConfigs[i].MaxLevel;
        public double GetStatCost(int i) => Math.Round(statConfigs[i].BaseCost * Math.Pow(statConfigs[i].GrowthRate, GetStatLevel(statConfigs[i].Type)));

        public bool TryBuyStat(int i)
        {
            if (IsStatMaxed(i)) return false;
            double cost = GetStatCost(i);
            if (Gold < cost) return false;
            Gold -= cost;
            _statLevels[(int)statConfigs[i].Type]++;
            if (pickupSystem != null)
            {
                pickupSystem.PlayUpgradeSound();
            }
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Tool Unlocks ---
        public bool IsToolUnlocked(int i) => i >= 0 && i < _toolsUnlocked.Length && _toolsUnlocked[i];
        public double GetToolCost(int i) => WorkshopCatalog.Current.gear[i].Price;
        public string GetToolName(int i) => WorkshopCatalog.Current.gear[i].Name;
        public string GetToolDesc(int i) => WorkshopCatalog.Current.gear[i].Description;

        public bool TryUnlockTool(int i)
        {
            if (i < 0 || i >= GearCount || IsToolUnlocked(i)) return false;
            double cost = GetToolCost(i);
            if (Gold < cost) return false;
            Gold -= cost;
            _toolsUnlocked[i] = true;
            if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
            if (i < ToolCount) OnToolUnlocked?.Invoke(i);
            else EquipCollector(i);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- 3-Role Automation Bots (Scraper / Collector / Seller Truck) ---
        public int GetBotCount(int zone, AutomationBotRole role) => _botsPerZoneRole[Mathf.Clamp(zone, 0, MaxZones - 1), (int)role];
        public int GetCleanerBots(int zone) => GetBotCount(zone, AutomationBotRole.Scraper);
        public int GetCollectorDrones(int zone) => GetBotCount(zone, AutomationBotRole.Collector);
        public int GetSellerBots(int zone) => GetBotCount(zone, AutomationBotRole.Seller);

        public int TotalBotsDeployed()
        {
            int sum = 0;
            for (int z = 0; z < MaxZones; z++)
                for (int r = 0; r < 3; r++) sum += _botsPerZoneRole[z, r];
            return sum;
        }

        public double GetBotCost(int zone, AutomationBotRole role)
        {
            int count = GetBotCount(zone, role);
            double baseCost = role switch
            {
                AutomationBotRole.Scraper => scraperBotBaseCost,
                AutomationBotRole.Collector => collectorBotBaseCost,
                _ => sellerBotBaseCost
            };
            return Math.Round(baseCost * Math.Pow(5.2, zone) * Math.Pow(1.60, count));
        }

        public bool TryBuyBot(int zone, AutomationBotRole role)
        {
            if (zone < 0 || zone > MaxUnlockedBayIndex) return false;
            double cost = GetBotCost(zone, role);
            if (Gold < cost) return false;

            Gold -= cost;
            _botsPerZoneRole[zone, (int)role]++;
            if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
            OnBotPurchased?.Invoke(zone, role);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        public bool HasAffordableStat()
        {
            for (int i = 0; i < statConfigs.Length; i++)
                if (!IsStatMaxed(i) && Gold >= GetStatCost(i)) return true;
            return false;
        }

        public bool HasAffordableTool()
        {
            for (int i = 0; i < GearCount; i++)
                {
                    if (!IsToolUnlocked(i))
                    {
                        if (Gold >= GetToolCost(i)) return true;
                        continue;
                    }
                    for (int j = 0; j < WorkshopCatalog.StatCount; j++)
                        if (CanUpgradeGear(i, (WorkshopCatalog.GearStat)j)) return true;
                }
            return false;
        }

        public bool HasAffordableBot()
        {
            for (int z = 0; z <= MaxUnlockedBayIndex && z < MaxZones; z++)
                for (int r = 0; r < 3; r++)
                    if (Gold >= GetBotCost(z, (AutomationBotRole)r)) return true;
            return false;
        }

        public bool HasAnyAffordableUpgrade() => HasAffordableStat() || HasAffordableTool() || HasAffordableBot();
    }
}
