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

    /// <summary>
    /// Central Steam-ready economy & progression manager (Quadrillion Carrots style):
    /// - 100%-Clear Zone Progression: clearing Zone N to 100% opens the physical Gate to Zone N+1
    ///   AND grants a permanent Zone Mastery Stat Buff (never gated by paying gold to skip!).
    /// - 5 Distinct Tools: Putty Scraper -> Wide Scraper -> Barnacle Vacuum -> Hydro-Jet -> Blast Cannon!
    /// - Separate per-zone Automation Robots: Hull Scraper Bots (knock to floor) & Floor Collector Bots (scoop & sell).
    /// - Tracks Hidden Collectible Figurines (10) & Unique Drink Station Milestones for permanent bonuses.
    /// </summary>
    public class HarborEconomyManager : MonoBehaviour
    {
        public const int MaxZones = 5;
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

        [Header("Worker Upgrades")]
        [SerializeField] private StatConfig[] statConfigs =
        {
            new() { Type = DiverStatType.ScrapePower,   Name = "Grip & Leverage",   Effect = "+45% Scrape Damage",         BaseCost = 30, GrowthRate = 1.24, MaxLevel = 22 },
            new() { Type = DiverStatType.ScrapeRadius,  Name = "Sweep Width",       Effect = "+18% Scrape & Vacuum Area",  BaseCost = 45, GrowthRate = 1.26, MaxLevel = 14 },
            new() { Type = DiverStatType.BagCapacity,   Name = "Collection Bag",    Effect = "x1.70 Max Bag Capacity",     BaseCost = 25, GrowthRate = 1.24, MaxLevel = 20 },
            new() { Type = DiverStatType.WorkBoots,     Name = "Shipyard Boots",    Effect = "+14% Walk Speed & Jump",     BaseCost = 35, GrowthRate = 1.22, MaxLevel = 12 },
            new() { Type = DiverStatType.ScoopAndValue, Name = "Gold Appraisal",    Effect = "+30% Sell Value & Pickup",   BaseCost = 50, GrowthRate = 1.27, MaxLevel = 16 }
        };

        [Header("5 Tools (Putty -> Wide -> Vacuum -> Hydro-Jet -> Blast Cannon)")]
        [SerializeField] private double[] toolCosts = { 0, 85, 280, 1600, 9500 };
        [SerializeField] private string[] toolNames =
        {
            "Rounded Putty Scraper",
            "Wide Steel Scraper",
            "Barnacle Vacuum",
            "Hydro-Jet Washer",
            "Blast Air Cannon"
        };
        [SerializeField] private string[] toolDescs =
        {
            "Curved steel putty knife ('껌칼') for precision dry-dock scraping.",
            "Broad 34cm flared hull blade that shears wide cobblestone sheets.",
            "Dedicated heavy-duty suction vacuum! Pulls fallen floor piles fast.",
            "High-pressure shipyard washer that strips giant hulls from afar.",
            "Fires pressurized air canisters that blast massive crust areas & boost jumps!"
        };

        [Header("Zone Mastery Rewards (Unlocked by 100% Clearing Previous Zone!)")]
        [SerializeField] private string[] zoneMasteryRewardLabels =
        {
            "+25% Permanent Scrape Power",
            "+30% Permanent Move & Sprint Speed",
            "+50% Permanent Bag Capacity",
            "+40% Permanent Gold Sell Value",
            "GRAND SHIPYARD MASTER! (All Zones Cleared!)"
        };

        [Header("Automation Robots (Scraper & Collector Purchased Separately!)")]
        [SerializeField] private double cleanerBotBaseCost = 160;
        [SerializeField] private double collectorDroneBaseCost = 200;

        [Header("References")]
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private int[] _statLevels;
        private bool[] _toolsUnlocked;
        private bool[] _zonesCleared = new bool[MaxZones];
        private int[] _cleanerBotsPerZone = new int[MaxZones];
        private int[] _collectorBotsPerZone = new int[MaxZones];

        public double Gold { get; private set; }
        public double LifetimeGold { get; private set; }
        public double LifetimeBarnaclesSold { get; private set; }
        public int MaxUnlockedBayIndex { get; private set; } = 0; // 0..4, unlocked ONLY by clearing previous zone 100%!
        public int DockHqLevel => MaxUnlockedBayIndex + 1;        // 1..5 for compatibility
        public int FigurinesFound { get; private set; }
        public int UniqueDrinksTasted { get; private set; }
        public int CrabsCaught { get; private set; }
        public bool IsGameCompleted => _zonesCleared[MaxZones - 1];

        public bool IsShopOpen { get; private set; }
        public bool IsCutscenePlaying { get; set; }

        // Rolling Gold-Per-Second estimate
        private double _gpsAccum;
        private float _gpsTimer;
        public double CurrentGps { get; private set; }

        public event Action<int> OnToolUnlocked;
        public event Action<int> OnZoneClearedAndNextUnlocked; // passes newly unlocked zone index (or MaxZones on grand ending)
        public event Action<int, bool> OnBotPurchased;
        public event Action OnUpgradesChanged;

        public StatConfig[] StatConfigs => statConfigs;
        public int ToolCount => toolCosts.Length;

        // Permanent Mastery & Collectible Multipliers
        public float ZonePowerBonus => _zonesCleared[0] ? 1.25f : 1.0f;
        public float ZoneSpeedBonus => _zonesCleared[1] ? 1.30f : 1.0f;
        public float ZoneBagBonus => _zonesCleared[2] ? 1.50f : 1.0f;
        public float ZoneGoldBonus => _zonesCleared[3] ? 1.40f : 1.0f;
        public float FigurineGoldBonus => 1.0f + FigurinesFound * 0.10f;
        public float DrinkPermanentSpeedBonus => 1.0f + UniqueDrinksTasted * 0.05f;

        // Live Stats
        public float DamageMultiplier => (1f + GetStatLevel(DiverStatType.ScrapePower) * 0.45f) * ZonePowerBonus;
        public float RadiusMultiplier => 1f + GetStatLevel(DiverStatType.ScrapeRadius) * 0.18f;
        public double MaxBagCapacity => Math.Round(45.0 * Math.Pow(1.70, GetStatLevel(DiverStatType.BagCapacity)) * ZoneBagBonus);
        public float MoveSpeedMultiplier => (1f + GetStatLevel(DiverStatType.WorkBoots) * 0.14f) * ZoneSpeedBonus * DrinkPermanentSpeedBonus;
        public float JumpMultiplier => 1f + GetStatLevel(DiverStatType.WorkBoots) * 0.06f;
        public float GoldValueMultiplier => (1f + GetStatLevel(DiverStatType.ScoopAndValue) * 0.30f) * ZoneGoldBonus * FigurineGoldBonus;
        public float PickupRadiusMultiplier => 1f + GetStatLevel(DiverStatType.ScoopAndValue) * 0.16f;
        public float MagnetSpeedMultiplier => 1f + GetStatLevel(DiverStatType.ScoopAndValue) * 0.14f;

        public void WireReferences(BarnaclePickupSystem pickup) => pickupSystem = pickup;

        private void Awake()
        {
            _statLevels = new int[Enum.GetValues(typeof(DiverStatType)).Length];
            _toolsUnlocked = new bool[toolCosts.Length];
            _toolsUnlocked[0] = true; // Starter Rounded Putty Scraper ("껌칼")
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
            {
                SetShopOpen(false);
            }
            else if (!IsShopOpen && (kb.bKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
            {
                SetShopOpen(true);
            }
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

        public bool IsZoneCleared(int zoneIndex) => zoneIndex >= 0 && zoneIndex < MaxZones && _zonesCleared[zoneIndex];
        public string GetZoneMasteryReward(int zoneIndex) => zoneMasteryRewardLabels[Mathf.Clamp(zoneIndex, 0, zoneMasteryRewardLabels.Length - 1)];

        /// <summary>
        /// Called automatically when a Zone reaches 100% cleared!
        /// Grants permanent Mastery Reward and opens the physical Gate to Zone + 1 (NO gold fee!).
        /// </summary>
        public bool MarkZoneCleared(int zoneIndex)
        {
            if (zoneIndex < 0 || zoneIndex >= MaxZones || _zonesCleared[zoneIndex]) return false;

            _zonesCleared[zoneIndex] = true;
            int nextZone = zoneIndex + 1;
            if (nextZone < MaxZones && nextZone > MaxUnlockedBayIndex)
            {
                MaxUnlockedBayIndex = nextZone;
            }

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
                pickupSystem.SetMagnetMultipliers(PickupRadiusMultiplier, MagnetSpeedMultiplier);
                pickupSystem.PlayUpgradeSound();
            }
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Tool Unlocks ---
        public bool IsToolUnlocked(int i) => i >= 0 && i < _toolsUnlocked.Length && _toolsUnlocked[i];
        public double GetToolCost(int i) => toolCosts[i];
        public string GetToolName(int i) => toolNames[i];
        public string GetToolDesc(int i) => toolDescs[i];

        public bool TryUnlockTool(int i)
        {
            if (IsToolUnlocked(i)) return false;
            double cost = toolCosts[i];
            if (Gold < cost) return false;
            Gold -= cost;
            _toolsUnlocked[i] = true;
            if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
            OnToolUnlocked?.Invoke(i);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Per-Zone Automation Bots (Scraper Bots & Collector Bots are SEPARATE!) ---
        public int GetCleanerBots(int zone) => _cleanerBotsPerZone[Mathf.Clamp(zone, 0, MaxZones - 1)];
        public int GetCollectorDrones(int zone) => _collectorBotsPerZone[Mathf.Clamp(zone, 0, MaxZones - 1)];
        public int TotalBotsDeployed()
        {
            int sum = 0;
            for (int i = 0; i < MaxZones; i++) sum += _cleanerBotsPerZone[i] + _collectorBotsPerZone[i];
            return sum;
        }

        public double GetCleanerBotCost(int zone)
        {
            int count = GetCleanerBots(zone);
            return Math.Round(cleanerBotBaseCost * Math.Pow(3.5, zone) * Math.Pow(1.42, count));
        }

        public double GetCollectorDroneCost(int zone)
        {
            int count = GetCollectorDrones(zone);
            return Math.Round(collectorDroneBaseCost * Math.Pow(3.5, zone) * Math.Pow(1.42, count));
        }

        public bool TryBuyBot(int zone, bool isCleanerBot)
        {
            if (zone < 0 || zone > MaxUnlockedBayIndex) return false;
            double cost = isCleanerBot ? GetCleanerBotCost(zone) : GetCollectorDroneCost(zone);
            if (Gold < cost) return false;

            Gold -= cost;
            if (isCleanerBot) _cleanerBotsPerZone[zone]++;
            else _collectorBotsPerZone[zone]++;

            if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
            OnBotPurchased?.Invoke(zone, isCleanerBot);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Affordability Helpers for Quadrillion Carrots-style Red Dots ---
        public bool HasAffordableStat()
        {
            for (int i = 0; i < statConfigs.Length; i++)
                if (!IsStatMaxed(i) && Gold >= GetStatCost(i)) return true;
            return false;
        }

        public bool HasAffordableTool()
        {
            for (int i = 0; i < toolCosts.Length; i++)
                if (!IsToolUnlocked(i) && Gold >= toolCosts[i]) return true;
            return false;
        }

        public bool HasAffordableBot()
        {
            for (int b = 0; b <= MaxUnlockedBayIndex && b < MaxZones; b++)
                if (Gold >= GetCleanerBotCost(b) || Gold >= GetCollectorDroneCost(b)) return true;
            return false;
        }

        public bool HasAnyAffordableUpgrade() => HasAffordableStat() || HasAffordableTool() || HasAffordableBot();
    }
}
