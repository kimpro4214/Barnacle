using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    public enum UpgradeStatType
    {
        ScrapePower,
        ScrapeRadius,
        OxygenTank,
        BagCapacity,
        SwimAndMagnet
    }

    /// <summary>
    /// Manages player gold, exponential stat upgrades (Cost = Base * r^n),
    /// 4 tool tier unlocks starting from Tier 0 Bare Hands, and Dock Merchant Shop state.
    /// </summary>
    public class UpgradeShopManager : MonoBehaviour
    {
        [Serializable]
        public struct StatUpgradeConfig
        {
            public UpgradeStatType Type;
            public string DisplayName;
            public string EffectSummary;
            public double BaseCost;
            public double GrowthRate;
            public int MaxLevel;
        }

        [Header("Stat Upgrade Curves (GDD: Base * r^n)")]
        [SerializeField] private StatUpgradeConfig[] statConfigs =
        {
            new() { Type = UpgradeStatType.ScrapePower,   DisplayName = "Grip & Edge (Power)",    EffectSummary = "+35% Scrape Damage", BaseCost = 35, GrowthRate = 1.22, MaxLevel = 15 },
            new() { Type = UpgradeStatType.ScrapeRadius,  DisplayName = "Wide Sweep (Radius)",    EffectSummary = "+18% Scrape Radius", BaseCost = 50, GrowthRate = 1.25, MaxLevel = 10 },
            new() { Type = UpgradeStatType.BagCapacity,   DisplayName = "Collection Net (Bag)",   EffectSummary = "x1.55 Bag Capacity", BaseCost = 25, GrowthRate = 1.22, MaxLevel = 12 },
            new() { Type = UpgradeStatType.OxygenTank,    DisplayName = "Oxygen Tank (O2)",       EffectSummary = "+15s Max Oxygen",    BaseCost = 35, GrowthRate = 1.20, MaxLevel = 10 },
            new() { Type = UpgradeStatType.SwimAndMagnet, DisplayName = "Fins & Magnet",          EffectSummary = "+12% Swim & Magnet", BaseCost = 40, GrowthRate = 1.22, MaxLevel = 10 }
        };

        [Header("Tool Unlock Costs (Starts with Tier 0: Bare Hands!)")]
        [SerializeField] private double[] toolUnlockCosts = { 0, 80, 380, 1500 };
        [SerializeField] private string[] toolDescriptions =
        {
            "Bare Hands — Pull barnacles one by one",
            "Rusty Scraper — Sharp blade, faster continuous scrape",
            "Wire Brush — Broad circular hull scrubber",
            "High-Pressure Water Jet — Colossal hull-clearing blast"
        };

        [Header("References")]
        [SerializeField] private BarnaclePopFeedback popFeedback;

        private int[] _statLevels;
        private bool[] _toolUnlocked;

        public double Gold { get; private set; }
        public double LifetimeGold { get; private set; }
        public bool IsShopOpen { get; private set; }
        public bool IsCutscenePlaying { get; set; }

        public event Action<int> OnToolUnlocked;
        public event Action OnUpgradesChanged;

        public StatUpgradeConfig[] StatConfigs => statConfigs;
        public int ToolCount => toolUnlockCosts != null ? toolUnlockCosts.Length : 0;

        public float DamageMultiplier => 1f + GetStatLevel(UpgradeStatType.ScrapePower) * 0.35f;
        public float RadiusMultiplier => 1f + GetStatLevel(UpgradeStatType.ScrapeRadius) * 0.18f;
        public float MaxOxygen => 45f + GetStatLevel(UpgradeStatType.OxygenTank) * 15f;
        public int MaxBagCapacity => Mathf.RoundToInt(40f * Mathf.Pow(1.55f, GetStatLevel(UpgradeStatType.BagCapacity)));
        public float SwimSpeedMultiplier => 1f + GetStatLevel(UpgradeStatType.SwimAndMagnet) * 0.12f;
        public float MagnetSpeedMultiplier => 1f + GetStatLevel(UpgradeStatType.SwimAndMagnet) * 0.20f;

        public void WireReferences(BarnaclePopFeedback feedback)
        {
            popFeedback = feedback;
        }

        private void Awake()
        {
            _statLevels = new int[Enum.GetValues(typeof(UpgradeStatType)).Length];
            _toolUnlocked = new bool[Mathf.Max(4, ToolCount)];
            _toolUnlocked[0] = true; // Tier 0 Bare Hands starts unlocked!
        }

        private void Update()
        {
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
        }

        public int GetStatLevel(UpgradeStatType type)
        {
            int idx = (int)type;
            return _statLevels != null && idx >= 0 && idx < _statLevels.Length ? _statLevels[idx] : 0;
        }

        public double GetStatCost(int configIndex)
        {
            if (statConfigs == null || configIndex < 0 || configIndex >= statConfigs.Length) return 0;
            StatUpgradeConfig cfg = statConfigs[configIndex];
            int lv = GetStatLevel(cfg.Type);
            return Math.Round(cfg.BaseCost * Math.Pow(cfg.GrowthRate, lv));
        }

        public bool IsStatMaxed(int configIndex)
        {
            if (statConfigs == null || configIndex < 0 || configIndex >= statConfigs.Length) return true;
            StatUpgradeConfig cfg = statConfigs[configIndex];
            return GetStatLevel(cfg.Type) >= cfg.MaxLevel;
        }

        public bool TryBuyStat(int configIndex)
        {
            if (IsStatMaxed(configIndex)) return false;
            double cost = GetStatCost(configIndex);
            if (Gold < cost) return false;

            Gold -= cost;
            StatUpgradeConfig cfg = statConfigs[configIndex];
            _statLevels[(int)cfg.Type]++;

            if (popFeedback != null)
            {
                popFeedback.SetMagnetMultiplier(MagnetSpeedMultiplier);
                popFeedback.PlayUpgradeSound();
            }

            OnUpgradesChanged?.Invoke();
            return true;
        }

        public bool IsToolUnlocked(int tierIndex)
        {
            return _toolUnlocked != null && tierIndex >= 0 && tierIndex < _toolUnlocked.Length && _toolUnlocked[tierIndex];
        }

        public double GetToolCost(int tierIndex)
        {
            return toolUnlockCosts != null && tierIndex >= 0 && tierIndex < toolUnlockCosts.Length ? toolUnlockCosts[tierIndex] : 0;
        }

        public string GetToolDescription(int tierIndex)
        {
            return toolDescriptions != null && tierIndex >= 0 && tierIndex < toolDescriptions.Length ? toolDescriptions[tierIndex] : $"Tier {tierIndex}";
        }

        public bool TryUnlockTool(int tierIndex)
        {
            if (tierIndex < 0 || tierIndex >= _toolUnlocked.Length) return false;
            if (_toolUnlocked[tierIndex]) return false;

            double cost = GetToolCost(tierIndex);
            if (Gold < cost) return false;

            Gold -= cost;
            _toolUnlocked[tierIndex] = true;

            if (popFeedback != null) popFeedback.PlayUpgradeSound();
            OnToolUnlocked?.Invoke(tierIndex);
            OnUpgradesChanged?.Invoke();
            return true;
        }

        public static string FormatNumber(double value)
        {
            if (value >= 1_000_000_000_000d) return $"{value / 1_000_000_000_000d:F2}T";
            if (value >= 1_000_000_000d) return $"{value / 1_000_000_000d:F2}B";
            if (value >= 1_000_000d) return $"{value / 1_000_000d:F2}M";
            if (value >= 10_000d) return $"{value / 1_000d:F1}K";
            return $"{Math.Round(value):N0}";
        }
    }
}
