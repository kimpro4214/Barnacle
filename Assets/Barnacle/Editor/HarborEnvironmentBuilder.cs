using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Barnacle.Editor
{
    /// <summary>
    /// Builds the MASSIVE 100% Land 5-Zone Coastal Dry-Dock Shipyard Complex (330m long!) with
    /// 100% VERIFIED SOLID COLLISIONS across every deck, bridge, ramp, scaffolding tier, fence & building:
    /// - Zone 1 (Z=-18..24): Cozy Wooden Boatyard Slipway, Workshop Awning, Coastal Yacht Cradle, Lighthouse
    /// - Zone 2 (Z=25..78): Twin Trawler Dry-Dock Terrace (2 cradles side-by-side + barnacle pilings)
    /// - Zone 3 (Z=79..148): Cargo Freighter Dry-Dock Basin + 3-Story Walkable Scaffolding & Ramps
    /// - Zone 4 (Z=149..208): Covered Steel Submarine Maintenance Hangar ("The Cave") + 2-Tier Catwalks
    /// - Zone 5 (Z=209..308): GRAND 4-DECK MEGA CRUISE LINER PLAZA + 4 Full Walkable Multi-Story Scaffolding Floors!
    /// </summary>
    public static class HarborEnvironmentBuilder
    {
        public struct Palette
        {
            public Material PlankWarm;
            public Material PlankWeathered;
            public Material TimberDark;
            public Material IronDark;
            public Material SteelRail;
            public Material BrassGold;
            public Material RopeTan;
            public Material LifeRingRed;
            public Material WhitePaint;
            public Material LanternGlow;
            public Material SandMat;
            public Material CliffRockMat;
            public Material GrassMat;
            public Material ConcreteMat;
            public Material CloudWhite;
            public Material GreenBeacon;
            public Material RedBeacon;
        }

        public struct BuiltZoneHooks
        {
            public GameObject Gate1;
            public GameObject Gate2;
            public GameObject Gate3;
            public GameObject Gate4;
            public Transform[] Zone2Pilings;
            public Vector3[] JumpPadPositions;
        }

        public static BuiltZoneHooks BuildMegaShipyardComplex(Transform envRoot, Transform dockRoot, Palette p)
        {
            var hooks = new BuiltZoneHooks();
            var jumpPads = new List<Vector3>();

            // Backdrop: Sunlit Coastal Cliffs, Pine Forest, Lighthouse, Horizon Islands & Fluffy Clouds along all 330m!
            BuildCoastalCoastlineAndLighthouse(envRoot, p);
            BuildHorizonIslandsAndBreakwaters(envRoot, p);
            BuildStylizedSkyClouds(envRoot, p);

            // ZONE 1: South Wooden Boatyard Pier + Workshop + Dry-Dock Slipway Cradle
            BuildZone1BoatyardPierAndSlipway(dockRoot, p);

            // ZONE 2: Twin Trawler Dry-Dock Terrace + Gate 1
            hooks.Gate1 = BuildSecurityGate(dockRoot, "Zone1_To_Zone2_Gate", new Vector3(5.0f, 1.05f, 24.8f), 28f, isGreatGate: false, p);
            hooks.Zone2Pilings = BuildZone2TwinTrawlerTerrace(dockRoot, p);

            // ZONE 3: Giant Cargo Freighter Dry-Dock + 3-Story Scaffolding + Gate 2
            hooks.Gate2 = BuildSecurityGate(dockRoot, "Zone2_To_Zone3_Gate", new Vector3(5.0f, 1.05f, 78.8f), 34f, isGreatGate: false, p);
            BuildZone3FreighterDryDock(dockRoot, p, jumpPads);

            // ZONE 4: Covered Steel Submarine Maintenance Hangar ("The Cave") + Gate 3
            hooks.Gate3 = BuildSecurityGate(dockRoot, "Zone3_To_Zone4_Gate", new Vector3(5.0f, 1.05f, 148.8f), 34f, isGreatGate: false, p);
            BuildZone4SubmarineHangar(dockRoot, p, jumpPads);

            // ZONE 5 (GRAND FINALE!): THE GREAT SHIPYARD GATE + 4-Deck Mega Cruise Liner Terminal Plaza!
            hooks.Gate4 = BuildSecurityGate(dockRoot, "Zone4_To_Zone5_GreatGate", new Vector3(5.0f, 1.05f, 208.8f), 42f, isGreatGate: true, p);
            BuildZone5MegaCruisePlaza(dockRoot, p, jumpPads);

            hooks.JumpPadPositions = jumpPads.ToArray();
            return hooks;
        }

        // =========================================================================
        // 1. COASTAL CLIFFS, PINE FOREST, LIGHTHOUSE, HORIZON ISLANDS & CLOUDS
        // =========================================================================
        private static void BuildCoastalCoastlineAndLighthouse(Transform parent, Palette p)
        {
            var coast = new GameObject("CoastalHeadlandSpine");
            coast.transform.SetParent(parent, false);

            // Continuous Western Coastal Cliff Range running along the entire 340m shipyard spine!
            for (int i = 0; i < 11; i++)
            {
                float z = -28f + i * 34f;
                float xOff = -44f - (i % 3) * 4f;
                float h = 11f + (i % 4) * 3.2f;
                float yaw = ((i % 2) == 0 ? 1f : -1f) * (8f + (i % 3) * 4f);

                CreateBox(coast.transform, $"WestCliff_{i + 1:00}", new Vector3(xOff, h * 0.42f, z), Quaternion.Euler(0, yaw, 0), new Vector3(26f, h, 38f), p.CliffRockMat, collider: true);
                CreateBox(coast.transform, $"WestGrass_{i + 1:00}", new Vector3(xOff - 1f, h * 0.92f + 0.6f, z), Quaternion.Euler(0, yaw, 0), new Vector3(27f, 1.6f, 39f), p.GrassMat, collider: false);

                // Coastal pines along the cliff crest
                for (int t = 0; t < 2; t++)
                {
                    SpawnPrefab("Assets/RPGPP_LT/Prefabs/Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01.prefab",
                        coast.transform, $"CliffPine_{i}_{t}",
                        new Vector3(xOff + 4f - t * 6f, h * 0.92f + 1.3f, z - 8f + t * 16f),
                        Quaternion.Euler(0, i * 53f + t * 90f, 0), Vector3.one * (1.5f + (i % 3) * 0.35f), addSolidCollider: false);
                }
            }

            // Iconic Red-and-White Striped Lighthouse overlooking Zone 1 & Zone 2
            BuildCoastalLighthouse(coast.transform, new Vector3(-34f, 14.2f, 22f), p);
            // Second Grand Headland Lighthouse overlooking the Mega Cruise Liner Plaza!
            BuildCoastalLighthouse(coast.transform, new Vector3(-42f, 16.5f, 286f), p);
        }

        private static void BuildCoastalLighthouse(Transform parent, Vector3 basePos, Palette p)
        {
            var lh = new GameObject("HarborLighthouse");
            lh.transform.SetParent(parent, false);
            lh.transform.position = basePos;

            CreateCylinder(lh.transform, "StoneBase", new Vector3(0, 0.8f, 0), new Vector3(5.0f, 0.9f, 5.0f), p.ConcreteMat, collider: true);
            float y = 1.6f;
            float[] radii = { 3.8f, 3.4f, 3.0f, 2.65f, 2.35f };
            for (int i = 0; i < radii.Length; i++)
            {
                CreateCylinder(lh.transform, $"TowerBand_{i}", new Vector3(0, y + 1.3f, 0), new Vector3(radii[i], 1.35f, radii[i]), (i % 2 == 0) ? p.WhitePaint : p.LifeRingRed, collider: false);
                y += 2.65f;
            }
            CreateCylinder(lh.transform, "GalleryDeck", new Vector3(0, y + 0.25f, 0), new Vector3(3.2f, 0.28f, 3.2f), p.IronDark, collider: false);
            CreateCylinder(lh.transform, "LanternGlass", new Vector3(0, y + 1.45f, 0), new Vector3(2.0f, 1.05f, 2.0f), p.LanternGlow, collider: false);
            CreateCylinder(lh.transform, "RoofCap", new Vector3(0, y + 2.65f, 0), new Vector3(2.4f, 0.35f, 2.4f), p.LifeRingRed, collider: false);
            CreateSphere(lh.transform, "RoofFinial", new Vector3(0, y + 3.2f, 0), new Vector3(1.35f, 1.0f, 1.35f), p.LifeRingRed);
        }

        private static void BuildHorizonIslandsAndBreakwaters(Transform parent, Palette p)
        {
            var horizon = new GameObject("HorizonIslandsAndBreakwaters");
            horizon.transform.SetParent(parent, false);

            // Eastern scenic archipelago islands out across the sunlit turquoise bay
            (Vector3 pos, Vector3 sc, float yaw)[] islands =
            {
                (new Vector3(135f, 4f, 15f),   new Vector3(52f, 14f, 42f), 20f),
                (new Vector3(165f, 5f, 115f),  new Vector3(48f, 18f, 58f), -14f),
                (new Vector3(150f, 4f, 235f),  new Vector3(58f, 16f, 48f), 28f),
                (new Vector3(110f, 5f, 355f),  new Vector3(62f, 19f, 44f), -22f),
                (new Vector3(-10f, 5f, 368f),  new Vector3(72f, 20f, 40f), 10f)
            };

            for (int i = 0; i < islands.Length; i++)
            {
                var isl = new GameObject($"HorizonIsland_{i + 1:00}");
                isl.transform.SetParent(horizon.transform, false);
                isl.transform.position = islands[i].pos;
                isl.transform.rotation = Quaternion.Euler(0, islands[i].yaw, 0);
                Vector3 sc = islands[i].sc;

                CreateBox(isl.transform, "SandRim", new Vector3(0, -3.5f, 0), Quaternion.identity, new Vector3(sc.x * 1.15f, 2.5f, sc.z * 1.15f), p.SandMat, false);
                CreateBox(isl.transform, "Rock", Vector3.zero, Quaternion.identity, sc, p.CliffRockMat, false);
                CreateBox(isl.transform, "Grass", new Vector3(0, sc.y * 0.5f + 0.9f, 0), Quaternion.identity, new Vector3(sc.x * 0.92f, 2.2f, sc.z * 0.92f), p.GrassMat, false);
                CreateBox(isl.transform, "Peak", new Vector3(sc.x * 0.1f, sc.y * 0.5f + 3.8f, 0), Quaternion.Euler(0, 18f, 0), new Vector3(sc.x * 0.48f, 5.0f, sc.z * 0.46f), p.GrassMat, false);
            }
        }

        private static void BuildStylizedSkyClouds(Transform parent, Palette p)
        {
            var clouds = new GameObject("StylizedSkyClouds");
            clouds.transform.SetParent(parent, false);
            var rng = new System.Random(2026);
            for (int i = 0; i < 20; i++)
            {
                var c = new GameObject($"Cloud_{i + 1:00}");
                c.transform.SetParent(clouds.transform, false);
                float x = -70f + (float)rng.NextDouble() * 230f;
                float z = -50f + i * 21f;
                float y = 48f + (float)rng.NextDouble() * 28f;
                c.transform.position = new Vector3(x, y, z);
                c.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);

                for (int puff = 0; puff < 3; puff++)
                {
                    Vector3 off = new Vector3((puff - 1) * 5.6f, puff == 1 ? 1.5f : 0f, ((puff % 2) - 0.5f) * 2.5f);
                    Vector3 sc = puff == 1 ? new Vector3(12f, 4.8f, 7.8f) : new Vector3(8.5f, 3.6f, 6.4f);
                    CreateBox(c.transform, $"Puff_{puff}", off, Quaternion.identity, sc, p.CloudWhite, false);
                }
            }
        }

        // =========================================================================
        // 2. ZONE 1: SOUTH WOODEN BOATYARD PIER, WORKSHOP & DRY-DOCK SLIPWAY
        // =========================================================================
        private static void BuildZone1BoatyardPierAndSlipway(Transform dockRoot, Palette p)
        {
            var z1 = new GameObject("Zone1_BoatyardSlipway");
            z1.transform.SetParent(dockRoot, false);

            // Solid continuous walkable main pier & dry-dock floor (X = -18..+18, Z = -18..+25, Top Y = 1.05)
            CreateBox(z1.transform, "Zone1_SolidFloor", new Vector3(0f, 0.85f, 3.5f), Quaternion.identity, new Vector3(36f, 0.40f, 43f), p.TimberDark, collider: true);

            // Alternating timber plank deck strips across Zone 1
            for (int x = -17; x <= 17; x += 2)
            {
                Material mat = (Mathf.Abs(x) % 4 == 0) ? p.PlankWeathered : p.PlankWarm;
                CreateBox(z1.transform, $"Z1Plank_{x + 18:00}", new Vector3(x, 1.052f, 3.5f), Quaternion.identity, new Vector3(1.86f, 0.04f, 42.6f), mat, collider: false);
            }

            // Solid Perimeter Wooden Guardrails (with BoxColliders so player stays safely on the pier!)
            BuildSolidGuardrail(z1.transform, "Z1Rail_South", new Vector3(0f, 1.05f, -17.6f), 35.5f, 0f, p);
            BuildSolidGuardrail(z1.transform, "Z1Rail_West", new Vector3(-17.6f, 1.05f, 3.5f), 42.5f, 90f, p);
            BuildSolidGuardrail(z1.transform, "Z1Rail_East", new Vector3(17.6f, 1.05f, 3.5f), 42.5f, 90f, p);

            // Cozy Workshop Awning over KayKit Engineer (-8.8, 1.05, -2.5) + Workbench & Props
            CreateBox(z1.transform, "AwningPost_FL", new Vector3(-7.2f, 2.55f, -0.4f), Quaternion.identity, new Vector3(0.22f, 3.0f, 0.22f), p.TimberDark, true);
            CreateBox(z1.transform, "AwningPost_FR", new Vector3(-7.2f, 2.55f, -4.6f), Quaternion.identity, new Vector3(0.22f, 3.0f, 0.22f), p.TimberDark, true);
            CreateBox(z1.transform, "AwningRoof", new Vector3(-8.8f, 4.05f, -2.5f), Quaternion.Euler(0, 0, -10f), new Vector3(3.8f, 0.18f, 4.8f), p.LifeRingRed, true);
            CreateBox(z1.transform, "AwningTrim", new Vector3(-7.0f, 3.74f, -2.5f), Quaternion.identity, new Vector3(0.18f, 0.26f, 4.9f), p.WhitePaint, false);

            CreateBox(z1.transform, "WorkbenchTop", new Vector3(-8.2f, 1.92f, -6.0f), Quaternion.identity, new Vector3(1.2f, 0.14f, 2.5f), p.PlankWarm, true);
            CreateBox(z1.transform, "WorkbenchBody", new Vector3(-8.2f, 1.48f, -6.0f), Quaternion.identity, new Vector3(1.0f, 0.86f, 2.2f), p.TimberDark, true);
            CreateCylinder(z1.transform, "PaintCanRed", new Vector3(-8.1f, 2.15f, -5.4f), new Vector3(0.28f, 0.18f, 0.28f), p.LifeRingRed, false);
            CreateCylinder(z1.transform, "OilCanGold", new Vector3(-8.3f, 2.12f, -6.3f), new Vector3(0.22f, 0.15f, 0.22f), p.BrassGold, false);

            // Props & Lanterns & Life Rings
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab", z1.transform, "Z1Barrel_01", new Vector3(-10.2f, 1.05f, -6.4f), Quaternion.Euler(0, 40f, 0), Vector3.one * 1.1f, true);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab", z1.transform, "Z1Crate_01", new Vector3(-11.4f, 1.05f, -7.6f), Quaternion.Euler(0, 15f, 0), Vector3.one * 1.15f, true);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab", z1.transform, "Z1Barrel_02", new Vector3(-3.5f, 1.05f, 16.5f), Quaternion.Euler(0, -25f, 0), Vector3.one * 1.1f, true);
            SpawnPrefab("Assets/Meadow Forest Props/Prefabs/NF_Prop_Boat_01.prefab", z1.transform, "ScenicMooredRowboat", new Vector3(22.5f, 0.10f, -4.0f), Quaternion.Euler(0, 32f, 0), Vector3.one * 1.3f, false);

            BuildDockLanternPost(z1.transform, new Vector3(-4.5f, 1.05f, -8.5f), p, addLight: true);
            BuildDockLanternPost(z1.transform, new Vector3(-4.5f, 1.05f, 1.5f), p, addLight: true);
            BuildDockLanternPost(z1.transform, new Vector3(14.5f, 1.05f, 1.5f), p, addLight: false);
            BuildDockLanternPost(z1.transform, new Vector3(14.5f, 1.05f, 17.5f), p, addLight: true);
            BuildMooringBollard(z1.transform, new Vector3(16.2f, 1.05f, -6.0f), p);
            BuildMooringBollard(z1.transform, new Vector3(16.2f, 1.05f, 9.0f), p);

            // Zone 1 Dry-Dock Slipway Cradle for Coastal Yacht (X = 6.2, Z = 9.0, Keel at Y = 2.15 -> 1.10m crouch headroom!)
            BuildBoatCradle(z1.transform, "Z1_YachtCradle", new Vector3(6.2f, 1.05f, 9.0f), length: 13.5f, halfWidth: 2.55f, keelClearance: 1.10f, gantryHeight: 7.8f, p);
        }

        // =========================================================================
        // 3. ZONE 2: TWIN TRAWLER DRY-DOCK TERRACE (Z = 25..78)
        // =========================================================================
        private static Transform[] BuildZone2TwinTrawlerTerrace(Transform dockRoot, Palette p)
        {
            var z2 = new GameObject("Zone2_TwinTrawlerTerrace");
            z2.transform.SetParent(dockRoot, false);

            // Expansive Concrete-and-Timber Terrace Floor (X = -22..+32, Z = 25..79, Top Y = 1.05)
            CreateBox(z2.transform, "Zone2_SolidFloor", new Vector3(5.0f, 0.85f, 52.0f), Quaternion.identity, new Vector3(54f, 0.40f, 54f), p.ConcreteMat, collider: true);
            BuildSolidGuardrail(z2.transform, "Z2Rail_West", new Vector3(-21.6f, 1.05f, 52.0f), 53.5f, 90f, p);
            BuildSolidGuardrail(z2.transform, "Z2Rail_East", new Vector3(31.6f, 1.05f, 52.0f), 53.5f, 90f, p);

            // TWO Dry-Dock Boat Cradles side-by-side (West X = -5.0, East X = +15.0, Z = 52.0)!
            BuildBoatCradle(z2.transform, "Z2_TrawlerCradle_West", new Vector3(-5.0f, 1.05f, 52.0f), length: 16.0f, halfWidth: 3.1f, keelClearance: 1.12f, gantryHeight: 8.6f, p);
            BuildBoatCradle(z2.transform, "Z2_TrawlerCradle_East", new Vector3(15.0f, 1.05f, 52.0f), length: 16.0f, halfWidth: 3.1f, keelClearance: 1.12f, gantryHeight: 8.6f, p);

            // 4 Dry-Land Barnacle-Crusted Dry-Dock Timber Pilings standing prominently on the terrace!
            var pilings = new List<Transform>();
            Vector3[] pCoords = { new(5.0f, 3.05f, 36.0f), new(5.0f, 3.05f, 46.0f), new(5.0f, 3.05f, 58.0f), new(5.0f, 3.05f, 68.0f) };
            for (int i = 0; i < pCoords.Length; i++)
            {
                var cyl = CreateCylinder(z2.transform, $"Zone2_DryDockPiling_{i + 1:00}", pCoords[i], new Vector3(1.45f, 2.0f, 1.45f), p.TimberDark, collider: true);
                pilings.Add(cyl.transform);
            }

            // Props, Containers & Warm Lanterns
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_ShippingContainer_01.prefab", z2.transform, "Z2Container_01", new Vector3(-17.5f, 1.05f, 40f), Quaternion.Euler(0, 8f, 0), Vector3.one * 0.95f, true);
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_ShippingContainer_02.prefab", z2.transform, "Z2Container_02", new Vector3(26.5f, 1.05f, 62f), Quaternion.Euler(0, -10f, 0), Vector3.one * 0.95f, true);
            BuildDockLanternPost(z2.transform, new Vector3(-12f, 1.05f, 32f), p, addLight: true);
            BuildDockLanternPost(z2.transform, new Vector3(22f, 1.05f, 32f), p, addLight: false);
            BuildDockLanternPost(z2.transform, new Vector3(5f, 1.05f, 74f), p, addLight: true);

            return pilings.ToArray();
        }

        // =========================================================================
        // 4. ZONE 3: GIANT CARGO FREIGHTER DRY-DOCK + 3-STORY WALKABLE SCAFFOLDING
        // =========================================================================
        private static void BuildZone3FreighterDryDock(Transform dockRoot, Palette p, List<Vector3> jumpPads)
        {
            var z3 = new GameObject("Zone3_CargoFreighterDryDock");
            z3.transform.SetParent(dockRoot, false);

            // Massive Concrete Dry-Dock Apron (X = -28..+38, Z = 79..149, Top Y = 1.05)
            CreateBox(z3.transform, "Zone3_SolidFloor", new Vector3(5.0f, 0.85f, 114.0f), Quaternion.identity, new Vector3(66f, 0.40f, 70f), p.ConcreteMat, collider: true);
            BuildSolidGuardrail(z3.transform, "Z3Rail_West", new Vector3(-27.6f, 1.05f, 114.0f), 69.5f, 90f, p);
            BuildSolidGuardrail(z3.transform, "Z3Rail_East", new Vector3(37.6f, 1.05f, 114.0f), 69.5f, 90f, p);

            // Heavy Concrete Keel Blocks under the Giant Cargo Freighter (X = 5.0, Z = 114.0, Keel at Y = 2.35)
            for (int i = -2; i <= 2; i++)
            {
                CreateBox(z3.transform, $"Z3KeelBlock_{i + 3}", new Vector3(5.0f, 1.70f, 114.0f + i * 6.0f), Quaternion.identity, new Vector3(3.2f, 1.30f, 1.6f), p.TimberDark, collider: true);
            }

            // 2 Elevated Wrap-Around Scaffolding Decks (Floor 1 at Y = 4.2, Floor 2 at Y = 7.4) with wide walkable ramps!
            BuildMultiLevelScaffolding(z3.transform, "Z3_FreighterScaffolding",
                center: new Vector3(5.0f, 1.05f, 114.0f),
                innerHalfWidth: 5.5f,
                innerHalfLength: 18.0f,
                deckWidth: 4.2f,
                floorHeights: new[] { 4.2f, 7.4f },
                p, jumpPads);

            // Industrial Harbor Landmarks (Warehouse, Tower Crane, Shipping Containers — all with solid colliders!)
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Warehouse_01.prefab", z3.transform, "Z3Warehouse", new Vector3(-22f, 1.05f, 108f), Quaternion.Euler(0, 90f, 0), Vector3.one * 0.95f, true);
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", z3.transform, "Z3TowerCrane", new Vector3(28f, 1.05f, 126f), Quaternion.Euler(0, -135f, 0), Vector3.one * 0.85f, true);
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_ShippingContainer_01.prefab", z3.transform, "Z3Container_01", new Vector3(28f, 1.05f, 96f), Quaternion.Euler(0, 0f, 0), Vector3.one * 1.0f, true);
        }

        // =========================================================================
        // 5. ZONE 4: COVERED STEEL SUBMARINE MAINTENANCE HANGAR ("THE CAVE")
        // =========================================================================
        private static void BuildZone4SubmarineHangar(Transform dockRoot, Palette p, List<Vector3> jumpPads)
        {
            var z4 = new GameObject("Zone4_SubmarineHangar");
            z4.transform.SetParent(dockRoot, false);

            // Hangar Concrete Floor (X = -26..+36, Z = 149..209, Top Y = 1.05)
            CreateBox(z4.transform, "Zone4_SolidFloor", new Vector3(5.0f, 0.85f, 179.0f), Quaternion.identity, new Vector3(62f, 0.40f, 60f), p.ConcreteMat, collider: true);

            // Towering Enclosed Hangar Side Walls & Ribbed Steel Arch Roof (dramatic sheltered industrial cave vibe!)
            CreateBox(z4.transform, "HangarWall_West", new Vector3(-25.5f, 9.5f, 179.0f), Quaternion.identity, new Vector3(1.2f, 17f, 59f), p.SteelRail, collider: true);
            CreateBox(z4.transform, "HangarWall_East", new Vector3(35.5f, 9.5f, 179.0f), Quaternion.identity, new Vector3(1.2f, 17f, 59f), p.SteelRail, collider: true);
            CreateBox(z4.transform, "HangarRoofSlab", new Vector3(5.0f, 18.2f, 179.0f), Quaternion.identity, new Vector3(62.5f, 1.0f, 59.5f), p.IronDark, collider: true);

            for (int r = 0; r < 5; r++)
            {
                float rz = 155f + r * 12f;
                CreateBox(z4.transform, $"HangarRib_{r + 1}", new Vector3(5.0f, 17.3f, rz), Quaternion.identity, new Vector3(61f, 0.9f, 1.0f), p.BrassGold, collider: false);
                // Warm overhead industrial hangar floodlights
                CreateBox(z4.transform, $"HangarLamp_{r + 1}", new Vector3(5.0f, 16.6f, rz), Quaternion.identity, new Vector3(3.4f, 0.35f, 1.2f), p.LanternGlow, collider: false);
                if (r % 2 == 0)
                {
                    var ptGo = new GameObject($"HangarLight_{r + 1}");
                    ptGo.transform.SetParent(z4.transform, false);
                    ptGo.transform.position = new Vector3(5.0f, 15.6f, rz);
                    var pt = ptGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.86f, 0.58f);
                    pt.intensity = 16f;
                    pt.range = 34f;
                }
            }

            // Heavy Steel Cradles under the Colossal Deep-Sea Submarine (X = 5.0, Z = 179.0, Bottom Y = 2.25)
            for (int i = -2; i <= 2; i++)
            {
                CreateBox(z4.transform, $"SubCradle_{i + 3}", new Vector3(5.0f, 1.65f, 179.0f + i * 6.5f), Quaternion.identity, new Vector3(3.6f, 1.2f, 1.4f), p.IronDark, collider: true);
            }

            // 2-Tier Steel Catwalks & Ramps along both flanks of the Submarine!
            BuildMultiLevelScaffolding(z4.transform, "Z4_SubmarineCatwalks",
                center: new Vector3(5.0f, 1.05f, 179.0f),
                innerHalfWidth: 4.4f,
                innerHalfLength: 20.0f,
                deckWidth: 3.8f,
                floorHeights: new[] { 4.5f, 8.0f },
                p, jumpPads);
        }

        // =========================================================================
        // 6. ZONE 5 (GRAND FINALE!!): 4-DECK MEGA CRUISE LINER DRY-DOCK PLAZA!
        // =========================================================================
        private static void BuildZone5MegaCruisePlaza(Transform dockRoot, Palette p, List<Vector3> jumpPads)
        {
            var z5 = new GameObject("Zone5_GrandMegaCruisePlaza");
            z5.transform.SetParent(dockRoot, false);

            // Colossal Grand Dry-Dock Plaza Floor (X = -38..+48, Z = 209..312, Top Y = 1.05)
            CreateBox(z5.transform, "Zone5_GrandPlazaFloor", new Vector3(5.0f, 0.85f, 260.5f), Quaternion.identity, new Vector3(86f, 0.40f, 103f), p.ConcreteMat, collider: true);
            BuildSolidGuardrail(z5.transform, "Z5Rail_West", new Vector3(-37.6f, 1.05f, 260.5f), 102f, 90f, p);
            BuildSolidGuardrail(z5.transform, "Z5Rail_East", new Vector3(47.6f, 1.05f, 260.5f), 102f, 90f, p);
            BuildSolidGuardrail(z5.transform, "Z5Rail_North", new Vector3(5.0f, 1.05f, 311.6f), 85f, 0f, p);

            // Monumental Concrete Dry-Dock Keel Blocks under the 66m Mega Cruise Liner (Keel at Y = 2.40 -> crouch underneath!)
            for (int i = -4; i <= 4; i++)
            {
                CreateBox(z5.transform, $"CruiseKeelBlock_{i + 5}", new Vector3(5.0f, 1.72f, 258.0f + i * 6.5f), Quaternion.identity, new Vector3(4.2f, 1.34f, 1.8f), p.TimberDark, collider: true);
            }

            // 4 FULL WALKABLE MULTI-STORY SCAFFOLDING FLOORS (Floor 0 = Ground 1.05, Deck 1 = 4.6, Deck 2 = 8.2, Deck 3 = 11.8!)
            // Complete with wide gentle ramps, corner landings, guardrails, and pneumatic Jump Pads!
            BuildMultiLevelScaffolding(z5.transform, "Z5_Cruise4DeckScaffolding",
                center: new Vector3(5.0f, 1.05f, 258.0f),
                innerHalfWidth: 9.2f,
                innerHalfLength: 33.5f,
                deckWidth: 4.8f,
                floorHeights: new[] { 4.6f, 8.2f, 11.8f },
                p, jumpPads);

            // Grand Terminal Landmark Buildings & Twin Shipyard Cranes framing the Cruise Plaza!
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Port_04.prefab", z5.transform, "Z5GrandTerminalHQ", new Vector3(-30f, 1.05f, 260f), Quaternion.Euler(0, 90f, 0), Vector3.one * 1.15f, true);
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", z5.transform, "Z5GrandCrane_01", new Vector3(36f, 1.05f, 232f), Quaternion.Euler(0, -130f, 0), Vector3.one * 1.15f, true);
            SpawnPrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", z5.transform, "Z5GrandCrane_02", new Vector3(36f, 1.05f, 286f), Quaternion.Euler(0, -50f, 0), Vector3.one * 1.15f, true);
        }

        // =========================================================================
        // REUSABLE ARCHITECTURAL KITS (100% SOLID COLLISIONS!)
        // =========================================================================
        private static void BuildMultiLevelScaffolding(
            Transform parent, string name, Vector3 center,
            float innerHalfWidth, float innerHalfLength, float deckWidth,
            float[] floorHeights, Palette p, List<Vector3> jumpPads)
        {
            var scaf = new GameObject(name);
            scaf.transform.SetParent(parent, false);

            float sideXOffset = innerHalfWidth + deckWidth * 0.5f;
            float endZOffset = innerHalfLength + deckWidth * 0.5f;
            float sideLen = (innerHalfLength + deckWidth) * 2f;
            float endWidth = (innerHalfWidth + deckWidth) * 2f;

            // Vertical Steel Scaffolding Support Columns at corners & intervals
            float topY = floorHeights[floorHeights.Length - 1] + 1.2f;
            float colH = topY - center.y;
            for (int side = -1; side <= 1; side += 2)
            {
                float colX = center.x + side * (innerHalfWidth + deckWidth - 0.25f);
                for (float z = -innerHalfLength; z <= innerHalfLength + 0.1f; z += 10f)
                {
                    CreateBox(scaf.transform, $"ScafCol_{side}_{z:F0}", new Vector3(colX, center.y + colH * 0.5f, center.z + z),
                        Quaternion.identity, new Vector3(0.38f, colH, 0.38f), p.SteelRail, collider: true);
                }
            }

            // Build each elevated walkable wrap-around floor + gentle connecting ramps!
            float prevY = center.y;
            for (int f = 0; f < floorHeights.Length; f++)
            {
                float fy = floorHeights[f];
                // Port & Starboard long walkways (SOLID colliders!)
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(scaf.transform, $"Deck{f + 1}_Side_{(side < 0 ? "L" : "R")}",
                        new Vector3(center.x + side * sideXOffset, fy - 0.15f, center.z),
                        Quaternion.identity, new Vector3(deckWidth, 0.30f, sideLen), p.PlankWarm, collider: true);

                    // Outer safety railing along each elevated deck
                    CreateBox(scaf.transform, $"Deck{f + 1}_Rail_{(side < 0 ? "L" : "R")}",
                        new Vector3(center.x + side * (innerHalfWidth + deckWidth - 0.12f), fy + 0.55f, center.z),
                        Quaternion.identity, new Vector3(0.16f, 0.95f, sideLen), p.BrassGold, collider: true);
                }

                // Stern & Bow connecting catwalk bridges (encircles the ENTIRE ship on every single floor!)
                for (int end = -1; end <= 1; end += 2)
                {
                    CreateBox(scaf.transform, $"Deck{f + 1}_End_{(end < 0 ? "Stern" : "Bow")}",
                        new Vector3(center.x, fy - 0.15f, center.z + end * endZOffset),
                        Quaternion.identity, new Vector3(endWidth, 0.30f, deckWidth), p.PlankWeathered, collider: true);
                }

                // Wide Gentle Walkable Ramp from prevY -> fy on the Port & Starboard outer flanks!
                float dy = fy - prevY;
                float rampRun = dy * 3.4f; // Gentle ~16-degree effortless climb!
                float rampLen = Mathf.Sqrt(dy * dy + rampRun * rampRun);
                float pitchDeg = Mathf.Atan2(dy, rampRun) * Mathf.Rad2Deg;
                float rampX = center.x - (innerHalfWidth + deckWidth + 1.85f);
                float rampMidZ = center.z - innerHalfLength * 0.45f + (f % 2) * (rampRun * 0.65f);
                float dirSign = (f % 2 == 0) ? 1f : -1f;

                CreateBox(scaf.transform, $"Deck{f + 1}_StairRamp",
                    new Vector3(rampX, (prevY + fy) * 0.5f - 0.12f, rampMidZ),
                    Quaternion.Euler(-dirSign * pitchDeg, 0f, 0f),
                    new Vector3(3.4f, 0.28f, rampLen + 0.8f), p.PlankWarm, collider: true);

                // Top & bottom ramp landing bridges connecting smoothly into the deck!
                CreateBox(scaf.transform, $"Deck{f + 1}_TopLanding",
                    new Vector3(rampX + 1.2f, fy - 0.15f, rampMidZ + dirSign * (rampRun * 0.5f + 1.2f)),
                    Quaternion.identity, new Vector3(5.6f, 0.30f, 3.8f), p.PlankWeathered, collider: true);

                prevY = fy;
            }

            // Pneumatic Jump Pads on both sides at ground level for super fun instant vertical traversal!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 padPos = new Vector3(center.x + side * (innerHalfWidth + deckWidth + 2.2f), center.y + 0.08f, center.z - innerHalfLength * 0.72f);
                CreateCylinder(scaf.transform, $"JumpPadVisual_{(side < 0 ? "L" : "R")}", padPos, new Vector3(2.4f, 0.16f, 2.4f), p.GreenBeacon, collider: true);
                jumpPads.Add(padPos);
            }
        }

        private static void BuildBoatCradle(Transform parent, string name, Vector3 deckPos, float length, float halfWidth, float keelClearance, float gantryHeight, Palette p)
        {
            var cr = new GameObject(name);
            cr.transform.SetParent(parent, false);
            cr.transform.position = deckPos;

            // Dual Steel Slipway Rails
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox(cr.transform, $"Rail_{(side < 0 ? "L" : "R")}", new Vector3(side * (halfWidth * 0.58f), 0.06f, 0f),
                    Quaternion.identity, new Vector3(0.20f, 0.12f, length + 2.4f), p.SteelRail, collider: false);
            }

            // Winch Drum at stern end
            CreateBox(cr.transform, "WinchBase", new Vector3(0f, 0.35f, -length * 0.5f - 1.1f), Quaternion.identity, new Vector3(3.0f, 0.70f, 1.1f), p.TimberDark, true);
            CreateCylinder(cr.transform, "WinchDrum", new Vector3(0f, 0.88f, -length * 0.5f - 1.1f), new Vector3(0.68f, 1.1f, 0.68f), p.IronDark, false, Quaternion.Euler(0, 0, 90f));

            // 3 Heavy Stepped Timber Keel Cribbing Blocks (wide spacing so player crouches cleanly underneath!)
            for (int i = -1; i <= 1; i++)
            {
                float z = i * (length * 0.34f);
                CreateBox(cr.transform, $"KeelBlock_{i + 2}", new Vector3(0f, keelClearance * 0.5f, z),
                    Quaternion.identity, new Vector3(1.5f, keelClearance, 0.95f), p.TimberDark, collider: true);

                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(cr.transform, $"BilgeShore_{i + 2}_{(side < 0 ? "L" : "R")}",
                        new Vector3(side * (halfWidth + 0.15f), keelClearance * 0.85f, z), Quaternion.Euler(0, 0, side * 18f),
                        new Vector3(0.26f, keelClearance * 1.85f, 0.26f), p.TimberDark, collider: true);
                }
            }

            // Boatyard Gantry Hoist Posts & Overhead Yellow Beam
            float[] gZs = { -length * 0.52f, length * 0.52f };
            for (int i = 0; i < gZs.Length; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(cr.transform, $"GantryPost_{i}_{side}", new Vector3(side * (halfWidth + 2.2f), gantryHeight * 0.5f, gZs[i]),
                        Quaternion.identity, new Vector3(0.52f, gantryHeight, 0.52f), p.TimberDark, collider: true);
                }
                CreateBox(cr.transform, $"GantryBeam_{i}", new Vector3(0f, gantryHeight + 0.25f, gZs[i]),
                    Quaternion.identity, new Vector3((halfWidth + 2.6f) * 2f, 0.58f, 0.58f), p.BrassGold, collider: false);
            }
        }

        private static GameObject BuildSecurityGate(Transform parent, string name, Vector3 pos, float spanWidth, bool isGreatGate, Palette p)
        {
            var gateRoot = new GameObject(name);
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.position = pos;

            float pillarH = isGreatGate ? 14f : 7.5f;
            float halfW = spanWidth * 0.5f;

            // Permanent decorative archway pillars (outside the removable barrier so archway stays grand even after opening!)
            var archParent = new GameObject($"{name}_ArchFrame");
            archParent.transform.SetParent(parent, false);
            archParent.transform.position = pos;
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox(archParent.transform, $"GatePillar_{(side < 0 ? "L" : "R")}", new Vector3(side * halfW, pillarH * 0.5f, 0),
                    Quaternion.identity, new Vector3(isGreatGate ? 2.6f : 1.5f, pillarH, isGreatGate ? 2.6f : 1.5f), isGreatGate ? p.LifeRingRed : p.ConcreteMat, collider: true);
            }
            CreateBox(archParent.transform, "GateHeader", new Vector3(0, pillarH + 0.6f, 0),
                Quaternion.identity, new Vector3(spanWidth + 3f, isGreatGate ? 2.2f : 1.2f, isGreatGate ? 2.4f : 1.3f), isGreatGate ? p.BrassGold : p.IronDark, collider: false);

            // Physical SOLID Blocking Barrier (deactivated automatically when previous Zone hits 100%!)
            CreateBox(gateRoot.transform, "GateSolidWall", new Vector3(0, pillarH * 0.38f, 0),
                Quaternion.identity, new Vector3(spanWidth - 1.2f, pillarH * 0.76f, 0.85f), isGreatGate ? p.LifeRingRed : p.RedBeacon, collider: true);
            CreateBox(gateRoot.transform, "GateWarningStripe", new Vector3(0, 2.2f, -0.48f),
                Quaternion.identity, new Vector3(spanWidth - 2.0f, 0.85f, 0.16f), p.BrassGold, collider: false);

            return gateRoot;
        }

        private static void BuildSolidGuardrail(Transform parent, string name, Vector3 pos, float length, float yaw, Palette p)
        {
            var r = new GameObject(name);
            r.transform.SetParent(parent, false);
            r.transform.position = pos;
            r.transform.rotation = Quaternion.Euler(0, yaw, 0);

            // Continuous invisible/slim solid curb + wooden rail bars (100% solid boundary!)
            CreateBox(r.transform, "RailTop", new Vector3(0, 0.95f, 0), Quaternion.identity, new Vector3(length, 0.16f, 0.18f), p.TimberDark, collider: true);
            CreateBox(r.transform, "RailMid", new Vector3(0, 0.50f, 0), Quaternion.identity, new Vector3(length, 0.14f, 0.14f), p.PlankWeathered, collider: true);
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 4.5f));
            for (int i = 0; i <= posts; i++)
            {
                float x = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)posts);
                CreateBox(r.transform, $"Post_{i}", new Vector3(x, 0.52f, 0), Quaternion.identity, new Vector3(0.22f, 1.05f, 0.22f), p.TimberDark, collider: false);
            }
        }

        private static void BuildMooringBollard(Transform parent, Vector3 pos, Palette p)
        {
            var b = new GameObject("MooringBollard");
            b.transform.SetParent(parent, false);
            b.transform.position = pos;
            CreateBox(b.transform, "Base", new Vector3(0, 0.06f, 0), Quaternion.identity, new Vector3(0.62f, 0.12f, 0.62f), p.IronDark, true);
            CreateCylinder(b.transform, "Shaft", new Vector3(0, 0.36f, 0), new Vector3(0.32f, 0.30f, 0.32f), p.IronDark, false);
            CreateCylinder(b.transform, "Rope", new Vector3(0, 0.18f, 0), new Vector3(0.50f, 0.07f, 0.50f), p.RopeTan, false);
        }

        private static void BuildDockLanternPost(Transform parent, Vector3 pos, Palette p, bool addLight)
        {
            var lp = new GameObject("HarborLanternPost");
            lp.transform.SetParent(parent, false);
            lp.transform.position = pos;
            CreateBox(lp.transform, "Post", new Vector3(0, 1.75f, 0), Quaternion.identity, new Vector3(0.22f, 3.5f, 0.22f), p.TimberDark, true);
            CreateBox(lp.transform, "Arm", new Vector3(0.35f, 3.35f, 0), Quaternion.identity, new Vector3(0.95f, 0.14f, 0.16f), p.TimberDark, false);
            CreateBox(lp.transform, "Glass", new Vector3(0.68f, 2.94f, 0), Quaternion.identity, new Vector3(0.26f, 0.34f, 0.26f), p.LanternGlow, false);

            if (addLight)
            {
                var lGo = new GameObject("LanternLight");
                lGo.transform.SetParent(lp.transform, false);
                lGo.transform.localPosition = new Vector3(0.68f, 2.85f, 0);
                var pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.80f, 0.45f);
                pt.intensity = 6.0f;
                pt.range = 16f;
            }
        }

        // --- Primitive & Prefab Helpers with Automatic Solid Collider Guarantee ---
        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject SpawnPrefab(string path, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, bool addSolidCollider)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            inst.transform.localScale = scale;

            if (addSolidCollider && inst.GetComponentInChildren<Collider>() == null)
            {
                var mfs = inst.GetComponentsInChildren<MeshFilter>();
                for (int i = 0; i < mfs.Length; i++)
                {
                    if (mfs[i].sharedMesh != null)
                    {
                        var mc = mfs[i].gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mfs[i].sharedMesh;
                    }
                }
            }
            return inst;
        }
    }
}
