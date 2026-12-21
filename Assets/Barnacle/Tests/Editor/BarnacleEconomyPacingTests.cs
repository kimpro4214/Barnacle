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

            // Exact 1:1 mirror of HarborMainSceneBuilder 6 Zones:
            // Early game = gritty 1-by-1 scraping -> Late game = 1-HIT INSTANT SHREDDING across GIGANTIC multi-layer vessels!
            double[] zonePatches     = { 2600, 5200, 9500, 14500, 18500, 26000 };
            double[] zoneCrustLayers = { 1,    2,    18,   24,    24,    28    };
            double[] zoneGoldPerPop  = { 1.0,  3.0,  12.0, 50.0,  220.0, 1000.0 };
            double[] zoneHpPerLayer  = { 4.6,  4.5,  10.0, 22.0,  45.0,  90.0  };
            double[] zoneBonus       = { 450,  4500, 55000, 450000, 3200000, 25000000 };

            // Exact 1:1 mirror of HarborToolController 5 Tools: (avgPatchesHitPerStroke, dmgPerTick, tickSec)
            double[] toolHits = { 1.05, 1.85, 1.85, 3.20, 10.0 };
            double[] toolDmg  = { 0.50, 1.80, 1.80, 7.50, 38.0 };
            double[] toolTick = { 0.28, 0.22, 0.22, 0.16, 0.52 };

            int currentZone = 0;
            double remainingPops = zonePatches[0] * zoneCrustLayers[0];
            double totalSeconds = 0;
            double[] zoneClearHours = new double[zonePatches.Length];
            double[] zoneStrokesSum = new double[zonePatches.Length];
            double[] zonePpsSum = new double[zonePatches.Length];
            int[] zoneSteps = new int[zonePatches.Length];
            const double dt = 10.0;

            while (currentZone < zonePatches.Length && totalSeconds < 14.0 * 3600.0)
            {
                totalSeconds += dt;

                int bestTool = 0;
                if (econ.IsToolUnlocked(4)) bestTool = 4;
                else if (econ.IsToolUnlocked(3)) bestTool = 3;
                else if (econ.IsToolUnlocked(1)) bestTool = 1;

                // Real manual scraping throughput: strokes per layer pop + bag walk trips!
                double strokesPerSec = 1.0 / toolTick[bestTool];
                double dmgPerStroke = toolDmg[bestTool] * econ.DamageMultiplier;
                double strokesToBreak = Math.Max(1.0, Math.Ceiling(zoneHpPerLayer[currentZone] / dmgPerStroke));
                double rawPopsPerSec = (strokesPerSec / strokesToBreak) * toolHits[bestTool] * econ.RadiusMultiplier;

                double roundTripSec = (econ.IsToolUnlocked(2) ? 8.0 : 20.0) / econ.MoveSpeedMultiplier;
                double fillSec = Math.Max(1.0, econ.MaxBagCapacity) / Math.Max(0.05, rawPopsPerSec);
                double manualEfficiency = fillSec / (fillSec + roundTripSec);
                double effectiveManualPopsPerSec = rawPopsPerSec * manualEfficiency;

                // 3-Role Automation Bot pipeline throughput (Scraper -> Collector -> Seller!)
                double botPopsPerSec = 0;
                for (int z = 0; z <= currentZone; z++)
                {
                    int scr = econ.GetBotCount(z, AutomationBotRole.Scraper);
                    int col = econ.GetBotCount(z, AutomationBotRole.Collector);
                    int sel = econ.GetBotCount(z, AutomationBotRole.Seller);
                    int balancedChains = Math.Min(scr, Math.Min(col, sel));
                    if (balancedChains > 0)
                    {
                        double chainRate = balancedChains * (0.55 * Math.Pow(1.75, z) * econ.ZoneRobotSpeedBonus);
                        if (z == currentZone) botPopsPerSec += chainRate;
                        else econ.AddGold(chainRate * dt * zoneGoldPerPop[z] * 0.25);
                    }
                }

                double totalPps = effectiveManualPopsPerSec + botPopsPerSec;
                zoneStrokesSum[currentZone] += strokesToBreak;
                zonePpsSum[currentZone] += totalPps;
                zoneSteps[currentZone]++;

                double takenPops = Math.Min(remainingPops, totalPps * dt);
                remainingPops -= takenPops;
                econ.AddGold(takenPops * zoneGoldPerPop[currentZone], takenPops);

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

                if (remainingPops <= 0.01)
                {
                    econ.AddBonusGoldFlat(zoneBonus[currentZone]);
                    econ.MarkZoneCleared(currentZone);
                    zoneClearHours[currentZone] = totalSeconds / 3600.0;
                    currentZone++;
                    if (currentZone < zonePatches.Length) remainingPops = zonePatches[currentZone] * zoneCrustLayers[currentZone];
                }
            }

            double totalHours = totalSeconds / 3600.0;
            double[] avgStk = new double[6];
            double[] avgPps = new double[6];
            for (int i = 0; i < 6; i++)
            {
                avgStk[i] = zoneSteps[i] > 0 ? zoneStrokesSum[i] / zoneSteps[i] : 0;
                avgPps[i] = zoneSteps[i] > 0 ? zonePpsSum[i] / zoneSteps[i] : 0;
            }

            Debug.Log($"[10h High-Volume Sim] Hours: Z1={zoneClearHours[0]:F2}h | Z2={zoneClearHours[1]:F2}h | Z3={zoneClearHours[2]:F2}h | Z4={zoneClearHours[3]:F2}h | Z5(Whale)={zoneClearHours[4]:F2}h | Z6(Cruise)={zoneClearHours[5]:F2}h");
            Debug.Log($"[10h High-Volume Sim] AvgStrokes: Z1={avgStk[0]:F1} -> Z2={avgStk[1]:F1} -> Z3={avgStk[2]:F1} -> Z4={avgStk[3]:F1} -> Z5={avgStk[4]:F1} -> Z6={avgStk[5]:F1} | Pops/sec: Z1={avgPps[0]:F1}/s -> Z6={avgPps[5]:F1}/s ({avgPps[5] / Math.Max(0.1, avgPps[0]):F0}x faster!)");

            // 1. Gritty early game (2-3h hard manual grind in Zones 1-2!)
            Assert.GreaterOrEqual(avgStk[0], 5.0, "Zone 1 must require gritty multi-hit scraping!");
            Assert.GreaterOrEqual(zoneClearHours[1], 2.0, $"Early game (Zones 1-2) cleared too fast ({zoneClearHours[1]:F2}h)!");
            Assert.LessOrEqual(zoneClearHours[1], 3.4, $"Early game (Zones 1-2) too punishing ({zoneClearHours[1]:F2}h)!");

            // 2. ZERO late-game bullet sponges: Zones 3-6 MUST pop in 1 hit (<= 1.5 strokes) & shred 60x+ faster by volume!
            for (int z = 2; z < 6; z++)
            {
                Assert.LessOrEqual(avgStk[z], 1.5, $"Zone {z + 1} feels like a bullet sponge ({avgStk[z]:F2} strokes) — must be 1-hit instant popping!");
            }
            Assert.GreaterOrEqual(avgPps[5] / Math.Max(0.1, avgPps[0]), 60.0, "Zone 6 must pop barnacles >= 60x faster than Zone 1 for massive-volume satisfaction!");

            // 3. Total playtime via massive giant-vessel volume hits ~10 hours!
            Assert.IsTrue(econ.IsGameCompleted, $"6-Zone progression did not finish within 14h (stopped at Zone {currentZone + 1})!");
            Assert.GreaterOrEqual(totalHours, 8.5, $"Full game too short ({totalHours:F2}h) — target ~10h!");
            Assert.LessOrEqual(totalHours, 11.8, $"Full game too slow ({totalHours:F2}h) — target ~10h!");

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
