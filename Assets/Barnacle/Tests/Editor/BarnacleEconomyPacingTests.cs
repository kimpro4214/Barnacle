using System;
using NUnit.Framework;
using UnityEngine;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Tests.Editor
{
    /// <summary>
    /// Mathematical Playtime & Economy Simulation Unit Tests (10-Hour Target Pacing!):
    /// Proves via deterministic EditMode tests that:
    /// 1. Early manual scraping (Zone 1 + Zone 2 start) genuinely requires gritty 2-3 hours of hard manual effort.
    /// 2. Full 6-Zone progression (~1.41M barnacles -> Modeled Whale + Modeled Mega Cruise Liner) lands in the ~8-12h (~10h) band!
    /// 3. Strict 45-item bag capacity NEVER overflows.
    /// 4. 3-Role Automation Pipeline (Scraper -> Floor -> Collector -> Zone Crate -> Seller Truck -> Gold) conserves 100% of value!
    /// </summary>
    public class BarnacleEconomyPacingTests
    {
        [Test]
        public void StrictBagCapacity_RefusesExcessPickups_AndSellsInstantlyInOneShot()
        {
            var go = new GameObject("TestPlayer");
            var econ = go.AddComponent<HarborEconomyManager>();
            econ.InitializeForTests();
            var bag = go.AddComponent<HarborVitalsAndBag>();
            bag.WireReferences(null, econ, null, null);

            Assert.AreEqual(45.0, bag.MaxBagCapacity, 0.01, "Starter bag capacity must start at exactly 45.");

            // Fill 45 barnacles strictly
            for (int i = 0; i < 45; i++)
            {
                Assert.IsTrue(bag.TryCollectPickupIntoBag(1, 1), $"Pickup #{i + 1} should fit.");
            }
            Assert.IsTrue(bag.IsBagFull, "Bag must report FULL at 45/45.");
            Assert.IsFalse(bag.CanAcceptPickup(), "CanAcceptPickup() must strictly return false at 45/45.");
            Assert.IsFalse(bag.TryCollectPickupIntoBag(1, 1), "46th barnacle must be rejected until player sells!");
            Assert.AreEqual(45.0, bag.BagCount, 0.01);

            // Instant [E] one-shot sale drains 45 -> 0 in a single frame
            double rawGold = bag.DrainAllBagInstant(out double sold, out int burst);
            Assert.AreEqual(45.0, sold, 0.01);
            Assert.AreEqual(45.0, rawGold, 0.01);
            Assert.Greater(burst, 0);
            Assert.AreEqual(0.0, bag.BagCount, 0.01);
            Assert.IsTrue(bag.CanAcceptPickup(), "Bag must accept pickups again immediately after [E] sell.");

            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void ThreeRoleRobotPipeline_ScraperCollectorSeller_ConservesValue()
        {
            var go = new GameObject("TestEcon");
            var econ = go.AddComponent<HarborEconomyManager>();
            econ.InitializeForTests();
            econ.AddBonusGoldFlat(100000);

            Assert.IsTrue(econ.TryBuyBot(0, AutomationBotRole.Scraper));
            Assert.IsTrue(econ.TryBuyBot(0, AutomationBotRole.Collector));
            Assert.IsTrue(econ.TryBuyBot(0, AutomationBotRole.Seller));
            Assert.AreEqual(1, econ.GetBotCount(0, AutomationBotRole.Scraper));
            Assert.AreEqual(1, econ.GetBotCount(0, AutomationBotRole.Collector));
            Assert.AreEqual(1, econ.GetBotCount(0, AutomationBotRole.Seller));

            // Collector deposits 30 items (60 raw gold) into Zone 0 Crate -> Gold should NOT increase yet!
            double goldBefore = econ.Gold;
            econ.DepositIntoZoneCrate(0, 30, 60);
            Assert.AreEqual(goldBefore, econ.Gold, 0.01, "Collector Bot must deposit to Zone Crate, NOT print gold directly!");
            Assert.AreEqual(30.0, econ.GetZoneCrateItems(0), 0.01);

            // Seller Truck withdraws & delivers to Market -> Gold increases!
            Assert.IsTrue(econ.WithdrawFromZoneCrate(0, 60, out double items, out double rawGold));
            Assert.AreEqual(0.0, econ.GetZoneCrateItems(0), 0.01);
            econ.AddGold(rawGold, items);
            Assert.Greater(econ.Gold, goldBefore + 59.0, "Seller Truck delivery must convert crate haul to Gold!");

            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void TenHourProgressionCurve_HasHardEarlyGame_AndRealisticFullClearTime()
        {
            var go = new GameObject("SimEcon");
            var econ = go.AddComponent<HarborEconomyManager>();
            econ.InitializeForTests();

            // Exact 1:1 mirror of HarborMainSceneBuilder 6 Zones (Total = 29,100 visual clusters / 1.89M barnacles!)
            double[] zoneVisualClusters = { 2500, 3400, 4600, 5400, 6000, 7200 };
            double[] zoneWeight         = { 1,    5,    20,   50,   90,   135  };
            double[] zoneGoldPerUnit    = { 1.0,  3.0,  14.0, 60.0, 280.0, 1400.0 };
            double[] zoneHp             = { 5.5,  22.0, 1000.0, 35000.0, 210000.0, 1200000.0 };
            double[] zoneBonus          = { 450,  4500, 55000, 450000, 3200000, 25000000 };

            // Exact 1:1 mirror of HarborToolController 5 Tools: (avgClustersHitPerStroke, dmgPerTick, tickSec)
            double[] toolHits = { 1.05, 1.90, 1.90, 4.20, 9.00 };
            double[] toolDmg  = { 0.48, 1.35, 1.35, 5.40, 22.0 };
            double[] toolTick = { 0.30, 0.23, 0.23, 0.14, 0.62 };

            int currentZone = 0;
            double remainingClusters = zoneVisualClusters[0];
            double totalSeconds = 0;
            double[] zoneClearHours = new double[zoneVisualClusters.Length];
            const double dt = 10.0; // 10-second deterministic simulation step

            // Simulate realistic human player + 3-role robot chains up to 14 hours max
            while (currentZone < zoneVisualClusters.Length && totalSeconds < 14.0 * 3600.0)
            {
                totalSeconds += dt;

                int bestTool = 0;
                if (econ.IsToolUnlocked(4)) bestTool = 4;
                else if (econ.IsToolUnlocked(3)) bestTool = 3;
                else if (econ.IsToolUnlocked(1)) bestTool = 1;

                // Real manual scraping throughput (strokes to crack each cluster + bag walk trips to Sell Bin!)
                double strokesPerSec = 1.0 / toolTick[bestTool];
                double dmgPerStroke = toolDmg[bestTool] * econ.DamageMultiplier;
                double strokesToBreak = Math.Max(1.0, Math.Ceiling(zoneHp[currentZone] / dmgPerStroke));
                double rawClustersPerSec = (strokesPerSec / strokesToBreak) * toolHits[bestTool] * econ.RadiusMultiplier;

                // Bag haul & floor pickup overhead (strict 45-cap bag means frequent walks to Sell Bin until upgraded!)
                double roundTripSec = (econ.IsToolUnlocked(2) ? 10.0 : 22.0) / econ.MoveSpeedMultiplier;
                double itemsPerCluster = zoneWeight[currentZone];
                double clustersPerBag = Math.Max(1.0, econ.MaxBagCapacity / itemsPerCluster);
                double fillSec = clustersPerBag / Math.Max(0.05, rawClustersPerSec);
                double manualEfficiency = fillSec / (fillSec + roundTripSec);
                double effectiveManualClustersPerSec = rawClustersPerSec * manualEfficiency;

                // 3-Role Automation Bot pipeline throughput (mirrors AutomationBotManager: Scraper -> Collector -> Seller!)
                double botClustersPerSec = 0;
                for (int z = 0; z <= currentZone; z++)
                {
                    int scr = econ.GetBotCount(z, AutomationBotRole.Scraper);
                    int col = econ.GetBotCount(z, AutomationBotRole.Collector);
                    int sel = econ.GetBotCount(z, AutomationBotRole.Seller);
                    int balancedChains = Math.Min(scr, Math.Min(col, sel));
                    if (balancedChains > 0)
                    {
                        double botDmgPerSec = (2.4 * Math.Pow(3.2, z) * (econ.DamageMultiplier * 0.45)) / (0.72 / econ.ZoneRobotSpeedBonus);
                        double botClusterRate = balancedChains * (botDmgPerSec / zoneHp[z]) * 1.8;
                        if (z == currentZone) botClustersPerSec += botClusterRate;
                        else econ.AddGold(botClusterRate * dt * zoneWeight[z] * zoneGoldPerUnit[z] * 0.25);
                    }
                }

                double clearedClusters = (effectiveManualClustersPerSec + botClustersPerSec) * dt;
                double takenClusters = Math.Min(remainingClusters, clearedClusters);
                remainingClusters -= takenClusters;

                double barnaclesTaken = takenClusters * zoneWeight[currentZone];
                econ.AddGold(barnaclesTaken * zoneGoldPerUnit[currentZone], barnaclesTaken);

                // Greedy realistic player purchasing upgrades, tools & balanced 3-robot chains
                for (int buys = 0; buys < 4; buys++)
                {
                    bool bought = false;
                    for (int t = 1; t < econ.ToolCount; t++)
                    {
                        if (!econ.IsToolUnlocked(t) && econ.TryUnlockTool(t)) { bought = true; break; }
                    }
                    if (bought) continue;

                    int sC = econ.GetBotCount(currentZone, AutomationBotRole.Scraper);
                    int cC = econ.GetBotCount(currentZone, AutomationBotRole.Collector);
                    int lC = econ.GetBotCount(currentZone, AutomationBotRole.Seller);
                    AutomationBotRole nextRole = (sC <= cC && sC <= lC) ? AutomationBotRole.Scraper : (cC <= lC ? AutomationBotRole.Collector : AutomationBotRole.Seller);
                    if (sC < 5 && econ.TryBuyBot(currentZone, nextRole)) { bought = true; continue; }

                    int bestStat = -1;
                    double cheapest = double.MaxValue;
                    for (int s = 0; s < econ.StatConfigs.Length; s++)
                    {
                        if (!econ.IsStatMaxed(s))
                        {
                            double c = econ.GetStatCost(s);
                            if (c <= econ.Gold && c < cheapest) { cheapest = c; bestStat = s; }
                        }
                    }
                    if (bestStat >= 0 && econ.TryBuyStat(bestStat)) bought = true;
                    if (!bought) break;
                }

                if (remainingClusters <= 0.01)
                {
                    econ.AddBonusGoldFlat(zoneBonus[currentZone]);
                    econ.MarkZoneCleared(currentZone);
                    zoneClearHours[currentZone] = totalSeconds / 3600.0;
                    currentZone++;
                    if (currentZone < zoneVisualClusters.Length) remainingClusters = zoneVisualClusters[currentZone];
                }
            }

            double totalHours = totalSeconds / 3600.0;
            Debug.Log($"[10h Pacing Sim] Z1={zoneClearHours[0]:F2}h | Z2={zoneClearHours[1]:F2}h | Z3={zoneClearHours[2]:F2}h | Z4={zoneClearHours[3]:F2}h | Z5(Whale)={zoneClearHours[4]:F2}h | Z6(Cruise)={zoneClearHours[5]:F2}h | LifetimeGold={BigNumberFormatter.Format(econ.LifetimeGold)}");

            Assert.GreaterOrEqual(zoneClearHours[1], 2.0, $"Early game (Zones 1-2) cleared too fast ({zoneClearHours[1]:F2}h) — user requires 2-3h gritty manual start!");
            Assert.LessOrEqual(zoneClearHours[1], 3.6, $"Early game (Zones 1-2) too punishing ({zoneClearHours[1]:F2}h) — keep within 2-3.5h!");
            Assert.IsTrue(econ.IsGameCompleted, $"6-Zone progression did not finish within 14h (stopped at Zone {currentZone + 1})!");
            Assert.GreaterOrEqual(totalHours, 8.5, $"Full game too short ({totalHours:F2}h) — target ~10h!");
            Assert.LessOrEqual(totalHours, 11.8, $"Full game too slow ({totalHours:F2}h) — target ~10h!");

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
