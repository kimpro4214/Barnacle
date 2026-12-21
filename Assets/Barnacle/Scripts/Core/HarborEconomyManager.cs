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
        OxygenTank,
        MagnetAndFins
    }

    /// <summary>
    /// Central Steam-ready economy manager:
    /// - Player Gold & GPS (Gold Per Second)
    /// - Dock HQ Upgrades (Lv.1 -> Lv.5) that visually upgrade the Harbor Shack & unlock Bays 1..5!
    /// - Diver & Tool Stat Upgrades (Cost = Base * r^n)
    /// - 4 Tool Tiers (Tier 0: Bare Hands -> Tier 1: Rusty Scraper -> Tier 2: Wire Brush -> Tier 3: High-Pressure Water Jet)
    /// - Per-Bay Automation Units (Cleaner Bots & Collector Drones)
    /// </summary>
    public class HarborEconomyManager : MonoBehaviour
    {
        public const int MaxDockHqLevel = 5;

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

        [Header("Stat Upgrades")]
        [SerializeField] private StatConfig[] statConfigs =
        {
            new() { Type = DiverStatType.ScrapePower,   Name = "Grip & Power",        Effect = "+40% Scrape Damage",       BaseCost = 35, GrowthRate = 1.24, MaxLevel = 20 },
            new() { Type = DiverStatType.ScrapeRadius,  Name = "Sweep Radius",        Effect = "+18% Scrape Radius",       BaseCost = 50, GrowthRate = 1.26, MaxLevel = 12 },
            new() { Type = DiverStatType.BagCapacity,   Name = "Collection Net",      Effect = "x1.65 Bag Capacity",       BaseCost = 25, GrowthRate = 1.22, MaxLevel = 18 },
            new() { Type = DiverStatType.OxygenTank,    Name = "Oxygen Tank",         Effect = "+18s Max Oxygen",          BaseCost = 35, GrowthRate = 1.20, MaxLevel = 12 },
            new() { Type = DiverStatType.MagnetAndFins, Name = "Magnet & Dive Fins",  Effect = "+20% Pickup Range & Swim", BaseCost = 40, GrowthRate = 1.23, MaxLevel = 14 }
        };

        [Header("Tool Unlocks (0: Rounded Putty Scraper '껌칼' -> 3: Water Jet)")]
        [SerializeField] private double[] toolCosts = { 0, 80, 420, 2200 };
        [SerializeField] private string[] toolNames = { "Rounded Putty Scraper", "Wide Steel Scraper", "Rotary Wire Brush", "Hydro-Jet Cannon" };
        [SerializeField] private string[] toolDescs =
        {
            "Curved steel putty blade ('껌칼') — slides right under barnacle mats.",
            "Broad 34cm flared steel blade that peels wide cobblestone sheets.",
            "Motorized spinning wire brush for fast heavy-duty hull stripping.",
            "High-pressure underwater hydro-jet cannon for colossal vessels."
        };

        [Header("Dock HQ Upgrade Costs (Unlocks Next Harbor Bay & Bigger Vessels!)")]
        [SerializeField] private double[] dockHqUpgradeCosts = { 0, 220, 1800, 18000, 250000 };
        [SerializeField] private string[] dockHqTierTitles =
        {
            "Lv.1 Wooden Shack (Bay 1: Coastal Yacht & Pier Pilings)",
            "Lv.2 Repair Dock (Bay 2: Harbor Freighter + Bots!)",
            "Lv.3 Container Terminal (Bay 3: Mega Container Ship)",
            "Lv.4 Deep-Sea Station (Bay 4: Sunken Submarine)",
            "Lv.5 Leviathan HQ (Bay 5: Ancient Giant Whale)"
        };

        [Header("Automation Bots")]
        [SerializeField] private double cleanerBotBaseCost = 180;
        [SerializeField] private double collectorDroneBaseCost = 240;

        [Header("References")]
        [SerializeField] private BarnaclePickupSystem pickupSystem;

        private int[] _statLevels;
        private bool[] _toolsUnlocked;
        private int[] _cleanerBotsPerBay = new int[MaxDockHqLevel];
        private int[] _collectorDronesPerBay = new int[MaxDockHqLevel];

        public double Gold { get; private set; }
        public double LifetimeGold { get; private set; }
        public int DockHqLevel { get; private set; } = 1; // 1..5 (MaxUnlockedBayIndex = DockHqLevel - 1)
        public int MaxUnlockedBayIndex => DockHqLevel - 1;
        public bool IsShopOpen { get; private set; }
        public bool IsCutscenePlaying { get; set; }

        // Rolling Gold-Per-Second estimate
        private double _gpsAccum;
        private float _gpsTimer;
        public double CurrentGps { get; private set; }

        public event Action<int> OnToolUnlocked;
        public event Action<int> OnDockHqUpgraded;
        public event Action<int, bool> OnBotPurchased; // (bayIndex, isCleanerBot)
        public event Action OnUpgradesChanged;

        public StatConfig[] StatConfigs => statConfigs;
        public int ToolCount => toolCosts.Length;

        // Live multipliers
        public float DamageMultiplier => 1f + GetStatLevel(DiverStatType.ScrapePower) * 0.40f;
        public float RadiusMultiplier => 1f + GetStatLevel(DiverStatType.ScrapeRadius) * 0.18f;
        public float MaxOxygen => 50f + GetStatLevel(DiverStatType.OxygenTank) * 18f;
        public double MaxBagCapacity => Math.Round(45.0 * Math.Pow(1.65, GetStatLevel(DiverStatType.BagCapacity)));
        public float SwimSpeedMultiplier => 1f + GetStatLevel(DiverStatType.MagnetAndFins) * 0.12f;
        public float PickupRadiusMultiplier => 1f + GetStatLevel(DiverStatType.MagnetAndFins) * 0.22f;
        public float MagnetSpeedMultiplier => 1f + GetStatLevel(DiverStatType.MagnetAndFins) * 0.18f;

        public void WireReferences(BarnaclePickupSystem pickup) => pickupSystem = pickup;

        private void Awake()
        {
            _statLevels = new int[Enum.GetValues(typeof(DiverStatType)).Length];
            _toolsUnlocked = new bool[toolCosts.Length];
            _toolsUnlocked[0] = true; // Bare Hands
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

        public void AddGold(double amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            LifetimeGold += amount;
            _gpsAccum += amount;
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

        // --- Dock HQ Level (Unlocks Bigger Bays & Visually Upgrades the Dock Shack!) ---
        public bool CanUpgradeDockHq => DockHqLevel < MaxDockHqLevel;
        public double GetNextDockHqCost() => DockHqLevel < MaxDockHqLevel ? dockHqUpgradeCosts[DockHqLevel] : 0;
        public string GetDockHqTitle(int level) => dockHqTierTitles[Mathf.Clamp(level - 1, 0, dockHqTierTitles.Length - 1)];

        public bool TryUpgradeDockHq()
        {
            if (!CanUpgradeDockHq) return false;
            double cost = GetNextDockHqCost();
            if (Gold < cost) return false;

            Gold -= cost;
            DockHqLevel++;
            if (pickupSystem != null) pickupSystem.PlayContractComplete();
            OnDockHqUpgraded?.Invoke(DockHqLevel);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Per-Bay Automation Bots ---
        public int GetCleanerBots(int bay) => _cleanerBotsPerBay[Mathf.Clamp(bay, 0, MaxDockHqLevel - 1)];
        public int GetCollectorDrones(int bay) => _collectorDronesPerBay[Mathf.Clamp(bay, 0, MaxDockHqLevel - 1)];
        public int TotalBotsDeployed()
        {
            int sum = 0;
            for (int i = 0; i < MaxDockHqLevel; i++) sum += _cleanerBotsPerBay[i] + _collectorDronesPerBay[i];
            return sum;
        }

        public double GetCleanerBotCost(int bay)
        {
            int count = GetCleanerBots(bay);
            double bayMult = Math.Pow(4.0, bay);
            return Math.Round(cleanerBotBaseCost * bayMult * Math.Pow(1.45, count));
        }

        public double GetCollectorDroneCost(int bay)
        {
            int count = GetCollectorDrones(bay);
            double bayMult = Math.Pow(4.0, bay);
            return Math.Round(collectorDroneBaseCost * bayMult * Math.Pow(1.45, count));
        }

        public bool TryBuyBot(int bay, bool isCleanerBot)
        {
            if (bay < 0 || bay > MaxUnlockedBayIndex) return false;
            double cost = isCleanerBot ? GetCleanerBotCost(bay) : GetCollectorDroneCost(bay);
            if (Gold < cost) return false;

            Gold -= cost;
            if (isCleanerBot) _cleanerBotsPerBay[bay]++;
            else _collectorDronesPerBay[bay]++;

            if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
            OnBotPurchased?.Invoke(bay, isCleanerBot);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        // --- Affordability Helpers for Quadrillion Carrots-style Red Dots ---
        public bool HasAffordableStat()
        {
            for (int i = 0; i < statConfigs.Length; i++)
            {
                if (!IsStatMaxed(i) && Gold >= GetStatCost(i)) return true;
            }
            return false;
        }

        public bool HasAffordableTool()
        {
            for (int i = 0; i < toolCosts.Length; i++)
            {
                if (!IsToolUnlocked(i) && Gold >= toolCosts[i]) return true;
            }
            return false;
        }

        public bool HasAffordableDockHq()
        {
            return CanUpgradeDockHq && Gold >= GetNextDockHqCost();
        }

        public bool HasAffordableBot()
        {
            for (int b = 0; b <= MaxUnlockedBayIndex && b < MaxDockHqLevel; b++)
            {
                if (Gold >= GetCleanerBotCost(b) || Gold >= GetCollectorDroneCost(b)) return true;
            }
            return false;
        }

        public bool HasAnyAffordableUpgrade() =>
            HasAffordableStat() || HasAffordableTool() || HasAffordableDockHq() || HasAffordableBot();
    }
}
