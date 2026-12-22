using System;
using NUnit.Framework;
using UnityEngine;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Tests.Editor
{
    public class BarnacleEconomyPacingTests
    {
        [Test]
        public void DistantBerth_ConservesWorkWhenLoadedAndScraped()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var field = go.AddComponent<Barnacle.Barnacles.BarnacleClusterField>();
                var mesh = go.GetComponent<MeshFilter>();
                const int zone = 5;
                const int patches = 100;
                int layers = HarborWorkload.Current.districts[zone].Layers;
                float hp = WorkshopCatalog.Current.shellHealth;
                Assert.AreEqual(100f, hp);
                Assert.AreEqual(1, layers);
                field.Reserve(zone, patches * layers);
                Assert.IsFalse(field.GetBayStats(zone).IsCleared);
                Assert.IsTrue(field.NeedsBotSite(zone));
                go.transform.position = new Vector3(1658, 3, 412);
                int id = field.RegisterMeshHost(zone, mesh, patches, 1, 1, hp, .2f, .4f, 42, crustLayers: layers);
                field.Reserve(zone, -patches * layers);
                Assert.AreEqual(patches * layers, field.GetBayStats(zone).VisualTotal);
                Assert.IsFalse(field.NeedsBotSite(zone));
                Assert.IsTrue(field.NearestShell(zone, go.transform.position, out var point));
                var drops = new System.Collections.Generic.List<Barnacle.Barnacles.ScrapedBarnacleDrop>();
                Assert.AreEqual(0, field.Scrape(point, 4, hp, zone - 1, drops, out _));
                Assert.AreEqual(patches, field.Scrape(point, 4, hp, zone, drops, out _));
                Assert.AreEqual(0, field.RemainingOnHost(id));
                Assert.IsTrue(field.GetBayStats(zone).IsCleared);
                Assert.IsFalse(field.NearestShell(zone, point, out _));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void SuspendedBerth_RestoresExactShellHealthAndProgress()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var field=go.AddComponent<Barnacle.Barnacles.BarnacleClusterField>();
                var mesh=go.GetComponent<MeshFilter>();
                const int zone=2, shells=300;
                int id=field.RegisterMeshHost(zone,mesh,shells,1,1,100,.2f,.3f,1242,false);
                Assert.IsTrue(field.NearestShell(zone,Vector3.zero,out var point));
                var drops=new System.Collections.Generic.List<Barnacle.Barnacles.ScrapedBarnacleDrop>();
                int removed=field.Scrape(point,.2f,100,zone,drops,out _);
                Assert.Greater(removed,0);
                Assert.Less(removed,shells);
                field.NearestShell(zone,point,out var next);
                Assert.AreEqual(0,field.Scrape(next,.1f,50,zone,drops,out _));
                var snapshot=field.CaptureHostProgress(id);
                Assert.AreEqual(shells-removed,snapshot.Remaining);
                field.RemoveHost(id);
                field.Reserve(zone,snapshot.Total,snapshot.Remaining);
                Assert.AreEqual(shells,field.GetBayStats(zone).VisualTotal);
                id=field.RegisterMeshHost(zone,mesh,shells,1,1,100,.2f,.3f,1242,false,progress:snapshot);
                field.Reserve(zone,-snapshot.Total,-snapshot.Remaining);
                Assert.AreEqual(snapshot.Remaining,field.RemainingOnHost(id));
                var restored=field.CaptureHostProgress(id);
                Assert.AreEqual(snapshot.Total,restored.Total);
                for(int j=0;j<snapshot.Shells.Length;j++)
                {
                    Assert.AreEqual(snapshot.Shells[j].Hp,restored.Shells[j].Hp);
                    Assert.AreEqual(snapshot.Shells[j].Layers,restored.Shells[j].Layers);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void SecretModule_UnlocksOnceAndImprovesEveryCollector()
        {
            var go=new GameObject("Module test");
            try
            {
                var econ=go.AddComponent<HarborEconomyManager>();
                econ.InitializeForTests();
                int collector=econ.CollectorIndex;
                float range=econ.Gear(collector).Range;
                Assert.IsFalse(econ.RecoverSecretModule(1));
                Assert.IsTrue(econ.RecoverSecretModule(0));
                Assert.IsFalse(econ.RecoverSecretModule(0));
                Assert.AreEqual(1,econ.RecoveredModules);
                Assert.AreEqual(range*1.08f,econ.Gear(collector).Range,.0001f);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void Workshop_SeparatesRanksAndCollectorFromScraper()
        {
            var go = new GameObject("Workshop test");
            try
            {
                var economy = go.AddComponent<HarborEconomyManager>();
                economy.InitializeForTests();
                int glove = economy.CollectorIndex;
                Assert.AreEqual(1, economy.Gear(glove).Capacity);
                Assert.IsFalse(economy.TryUpgradeGear(0, WorkshopCatalog.GearStat.Output));
                economy.AddBonusGoldFlat(1000000);
                Assert.IsFalse(economy.TryUpgradeGear(1, WorkshopCatalog.GearStat.Output));
                var original = economy.Gear(0);
                Assert.IsTrue(economy.TryUpgradeGear(0, WorkshopCatalog.GearStat.Output));
                Assert.Greater(economy.Gear(0).Power, original.Power);
                Assert.AreEqual(original.Radius, economy.Gear(0).Radius);
                Assert.AreEqual(original.Range, economy.Gear(0).Range);
                Assert.AreEqual(original.Interval, economy.Gear(0).Interval);
                Assert.AreEqual(0, economy.Rank(0, WorkshopCatalog.GearStat.Area));
                Assert.AreEqual(0, economy.Rank(glove, WorkshopCatalog.GearStat.Output));
                Assert.IsTrue(economy.TryUnlockTool(glove + 1));
                Assert.AreEqual(glove + 1, economy.CollectorIndex);
                Assert.IsTrue(economy.TryUnlockTool(1));
                Assert.AreEqual(glove + 1, economy.CollectorIndex);
                for (int i = 0; i < WorkshopCatalog.MaxRank; i++)
                    Assert.IsTrue(economy.TryUpgradeGear(glove, WorkshopCatalog.GearStat.Output));
                Assert.IsFalse(economy.TryUpgradeGear(glove, WorkshopCatalog.GearStat.Output));
                int count = economy.Gear(glove).Capacity;
                for (int stat = 1; stat < WorkshopCatalog.StatCount; stat++)
                    for (int level = 0; level < WorkshopCatalog.MaxRank; level++)
                        Assert.IsTrue(economy.TryUpgradeGear(glove, (WorkshopCatalog.GearStat)stat));
                Assert.AreEqual(count, economy.Gear(glove).Capacity);
                for (int stat = 0; stat < WorkshopCatalog.StatCount; stat++)
                    Assert.IsTrue(economy.IsGearStatMaxed(glove, (WorkshopCatalog.GearStat)stat));
                Assert.AreEqual(1, economy.Rank(0, WorkshopCatalog.GearStat.Output));
                Assert.AreEqual(0, economy.Rank(1, WorkshopCatalog.GearStat.Output));
                Assert.IsFalse(economy.EquipCollector(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void PartialPile_PreservesCountAndValueForSecondTrip()
        {
            var go = new GameObject("Gather test");
            try
            {
                var bag = go.AddComponent<HarborVitalsAndBag>();
                var piles = go.AddComponent<Barnacle.Barnacles.BarnaclePickupSystem>();
                var drops = new System.Collections.Generic.List<Barnacle.Barnacles.ScrapedBarnacleDrop>();
                var origin = Vector3.up * 1000;
                for (int i = 1; i <= 100; i++)
                    drops.Add(new Barnacle.Barnacles.ScrapedBarnacleDrop
                        { CountWeight = 1, GoldValue = i, Position = origin, Normal = Vector3.up });
                piles.SpawnScrapedDrops(drops, false, false);
                var ray = new Ray(origin + 2 * Vector3.up, Vector3.down);
                Assert.AreEqual(0, bag.BagCount);
                Assert.AreEqual(1, piles.CollectStroke(ray, 3, 1, 1, bag));
                Assert.AreEqual(44, piles.CollectStroke(ray, 3, 1, 100, bag));
                piles.CollectPickupsNearPoint(origin, 3, 100, out double value, out double left, out _);
                Assert.AreEqual(55, left);
                Assert.AreEqual(5050, bag.PendingGold + value, .00001);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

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
        public void FixedHealthProgression_OneHitLaterToolsAndCompleteEconomy()
        {
            var go = new GameObject("SimEcon");
            try { SimulateProgression(go); }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static void SimulateProgression(GameObject go)
        {
            var econ = go.AddComponent<HarborEconomyManager>();
            econ.InitializeForTests();

            var districts = HarborWorkload.Current.districts;
            Assert.AreEqual(HarborEconomyManager.MaxZones, districts.Length);
            double[] zoneGoldPerPop  = { 1.0,  3.0,  12.0, 50.0,  220.0, 1000.0 };
            double[] zoneBonus       = { 450,  4500, 55000, 450000, 3200000, 25000000 };

            // Measured 3D hull barnacle densities (shells/m^2 from live PlayMode hull sampling across Z1..Z6;
            // Z2 has 22,000 shells across Twin Trawlers = ~63 shells/m^2) and 0.52 sweep non-overlap coverage.
            double[] measuredHullDensity = { 22.5, 63.0, 38.4, 28.9, 36.0, 26.2 };
            double[] berthTraverseSec    = { 12.0, 30.0, 38.0, 46.0, 52.0, 62.0 };
            const double sweepCoverage = 0.52;
            double shellHp = WorkshopCatalog.Current.shellHealth;

            int currentZone = 0;
            double remainingPops = districts[0].Total;
            double totalSeconds = 0;
            double[] zoneClearHours = new double[districts.Length];
            double[] zoneStrokesSum = new double[districts.Length];
            double[] zonePpsSum = new double[districts.Length];
            int[] zoneSteps = new int[districts.Length];
            const double dt = 10.0;

            while (currentZone < districts.Length && totalSeconds < 14.0 * 3600.0)
            {
                totalSeconds += dt;

                int bestTool = 0;
                for (int i = 1; i < econ.ToolCount; i++)
                    if (econ.IsToolUnlocked(i)) bestTool = i;
                var tool = econ.Gear(bestTool);
                var collector = econ.Gear(econ.CollectorIndex);
                double damage = tool.Power * econ.ZonePowerBonus;
                double strokesToBreak = Math.Max(1, Math.Ceiling(shellHp / damage - .0001));
                double layers = Math.Clamp(Math.Floor(damage / shellHp), 1, districts[currentZone].Layers);
                double patches = bestTool == 0
                    ? 1.0
                    : Math.Clamp(measuredHullDensity[currentZone] * Math.PI * tool.Radius * tool.Radius * sweepCoverage,
                        1.0, districts[currentZone].Patches * 0.25);
                double batch = patches * layers;
                double gatherStrokes = Math.Ceiling(batch / collector.Capacity);
                double roundTripSec = 20.0 / econ.MoveSpeedMultiplier;
                double berthShareSec = (batch / districts[currentZone].PerBerth) * (berthTraverseSec[currentZone] / econ.MoveSpeedMultiplier);
                double seconds = tool.Interval * strokesToBreak + collector.Interval * gatherStrokes
                    + 0.85 / econ.MoveSpeedMultiplier + berthShareSec + batch * roundTripSec / econ.MaxBagCapacity;
                double effectiveManualPopsPerSec = batch / seconds;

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
                    if (bestTool == 0 && econ.Rank(0, WorkshopCatalog.GearStat.Output) < 4 &&
                        econ.TryUpgradeGear(0, WorkshopCatalog.GearStat.Output)) continue;
                    for (int t = 1; t < econ.GearCount; t++)
                    {
                        if (!econ.IsToolUnlocked(t) && econ.TryUnlockTool(t)) { bought = true; break; }
                    }
                    if (bought) continue;
                    // Save for the first full-power broad blade instead of buying away its price.
                    if (bestTool == 0) break;

                    // Prioritize tool Area & Speed upgrades alongside Collector & Worker stats
                    if (econ.CanUpgradeGear(bestTool, WorkshopCatalog.GearStat.Area) &&
                        econ.WorkshopCost(bestTool, WorkshopCatalog.GearStat.Area) <= econ.Gold * 0.75 &&
                        econ.TryUpgradeGear(bestTool, WorkshopCatalog.GearStat.Area)) continue;
                    if (econ.CanUpgradeGear(bestTool, WorkshopCatalog.GearStat.Speed) &&
                        econ.WorkshopCost(bestTool, WorkshopCatalog.GearStat.Speed) <= econ.Gold * 0.75 &&
                        econ.TryUpgradeGear(bestTool, WorkshopCatalog.GearStat.Speed)) continue;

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
                    if (!bought)
                        for (int stat = 0; stat < WorkshopCatalog.StatCount && !bought; stat++)
                            bought = econ.TryUpgradeGear(econ.CollectorIndex, (WorkshopCatalog.GearStat)stat);
                    if (!bought && bestTool != 0)
                        for (int stat = 0; stat < WorkshopCatalog.StatCount && !bought; stat++)
                            bought = econ.TryUpgradeGear(bestTool, (WorkshopCatalog.GearStat)stat);
                    if (!bought) break;
                }

                if (remainingPops <= 0.01)
                {
                    econ.AddBonusGoldFlat(zoneBonus[currentZone]);
                    econ.MarkZoneCleared(currentZone);
                    zoneClearHours[currentZone] = totalSeconds / 3600.0;
                    currentZone++;
                    if (currentZone < districts.Length) remainingPops = districts[currentZone].Total;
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

            Debug.Log($"[Fixed-health progression sim] Hours: Z1={zoneClearHours[0]:F2}h | Z2={zoneClearHours[1]:F2}h | Z3={zoneClearHours[2]:F2}h | Z4={zoneClearHours[3]:F2}h | Z5(Whale)={zoneClearHours[4]:F2}h | Z6(Cruise)={zoneClearHours[5]:F2}h");
            Debug.Log($"[Fixed-health progression sim] AvgStrokes: Z1={avgStk[0]:F1} -> Z2={avgStk[1]:F1} -> Z3={avgStk[2]:F1} -> Z4={avgStk[3]:F1} -> Z5={avgStk[4]:F1} -> Z6={avgStk[5]:F1} | Pops/sec: Z1={avgPps[0]:F1}/s -> Z6={avgPps[5]:F1}/s ({avgPps[5] / Math.Max(0.1, avgPps[0]):F0}x faster!)");

            // Every zone contains individual, fixed-health shells; difficulty scales by surface area.
            foreach (var district in districts) Assert.AreEqual(1, district.Layers);
            Assert.AreEqual(100f, WorkshopCatalog.Current.shellHealth);
            Assert.AreEqual(20f, WorkshopCatalog.Current.gear[0].Power);
            var knife = WorkshopCatalog.Current.gear[0];
            var output = WorkshopCatalog.Current.UpgradeFor(0, WorkshopCatalog.GearStat.Output);
            Assert.AreEqual(100f, knife.Apply(WorkshopCatalog.GearStat.Output, output.MaxLevel, output.Growth).Power, .001f);
            Assert.LessOrEqual(WorkshopCatalog.Current.gear[4].Radius, 3.0f, "Base Deck Washer radius must stay physically grounded so ships are not cleared in 2 clicks.");
            for (int i = 2; i < WorkshopCatalog.Scrapers; i++)
                Assert.GreaterOrEqual(WorkshopCatalog.Current.gear[i].Power, shellHp);
            for (int i = 1; i < WorkshopCatalog.Scrapers; i++)
                Assert.Greater(WorkshopCatalog.Current.gear[i].Radius, WorkshopCatalog.Current.gear[i-1].Radius);
            for (int zone = 2; zone < districts.Length; zone++)
                Assert.LessOrEqual(avgStk[zone], 1.5, $"Zone {zone+1} must clear each shell in one hit.");
            for (int g = 0; g < econ.GearCount; g++)
                Assert.IsTrue(econ.IsToolUnlocked(g), $"Gear #{g} ({WorkshopCatalog.Current.gear[g].Name}) was never unlocked!");
            Assert.IsTrue(econ.IsGameCompleted, $"6-Zone progression did not finish in the simulation (stopped at Zone {currentZone+1})!");
            Assert.GreaterOrEqual(totalHours,9.0,"Physical workload estimate is too short for the 10-hour target.");
            Assert.LessOrEqual(totalHours,11.5,"Physical workload estimate exceeds the target.");
        }
    }
}
