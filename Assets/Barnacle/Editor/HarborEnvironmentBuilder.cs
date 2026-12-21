using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Barnacle.Editor
{
    /// <summary>
    /// Crafts a rich, lived-in Steam-indie Coastal Boatyard & Harbor environment
    /// (inspired by Dredge, Moonglow Bay, A Short Hike, and Quadrillion Carrots):
    /// - Sculpted coastal sandy cove, rocky cliffs, grassy pine headland, and red-white Lighthouse
    /// - Stone harbor breakwater seawalls, distant archipelago islands, and fluffy stylized clouds
    /// - Multi-plank timber boatyard pier with bollards, tire bumpers, glowing lanterns, life rings,
    ///   workshop porch awning, workbench, wooden pier extensions, and moored rowboats
    /// - Realistic Dry-Dock Slipway with haul-out steel rails, winch drum, keel blocks, and crouch headroom!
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

        public static void BuildFullBoatyardAndHarbor(Transform envRoot, Transform dockRoot, Palette p)
        {
            BuildCoastalHeadlandAndLighthouse(envRoot, p);
            BuildHarborBreakwatersAndDistantIslands(envRoot, p);
            BuildStylizedSkyClouds(envRoot, p);
            BuildDetailedTimberBoatyardPier(dockRoot, p);
            BuildWorkshopAwningAndProps(dockRoot, p);
            BuildDryDockSlipwayCradle(dockRoot, p);
            BuildScenicPierExtensionsAndRowboats(dockRoot);
        }

        // -------------------------------------------------------------------------
        // 1. SCULPTED COASTAL HEADLAND, SANDY BEACH, PINE FOREST & LIGHTHOUSE
        // -------------------------------------------------------------------------
        private static void BuildCoastalHeadlandAndLighthouse(Transform parent, Palette p)
        {
            var coast = new GameObject("CoastalHeadland");
            coast.transform.SetParent(parent, false);

            // Sloped sandy shoreline beach behind the wooden pier (X = -32 .. -12)
            CreateBox(coast.transform, "SandyBeachSlope", new Vector3(-22f, -0.45f, 2f), Quaternion.Euler(0, 0, -14f), new Vector3(22f, 2.2f, 96f), p.SandMat, collider: true);
            CreateBox(coast.transform, "SandyBeachNorth", new Vector3(-16f, -0.25f, 44f), Quaternion.Euler(10f, 22f, -10f), new Vector3(26f, 2.4f, 34f), p.SandMat, collider: true);
            CreateBox(coast.transform, "SandyBeachSouth", new Vector3(-18f, -0.35f, -38f), Quaternion.Euler(-8f, -18f, -12f), new Vector3(24f, 2.4f, 32f), p.SandMat, collider: true);

            // Layered faceted low-poly coastal rocky cliffs rising behind the boatyard
            Vector3[] cliffPos =
            {
                new(-35f, 3.2f, -24f), new(-38f, 4.8f, -4f), new(-36f, 4.2f, 16f),
                new(-30f, 5.4f, 34f),  new(-24f, 3.6f, 46f), new(-32f, 3.8f, -40f)
            };
            Vector3[] cliffScale =
            {
                new(22f, 8.5f, 24f), new(24f, 11.5f, 26f), new(22f, 10.5f, 24f),
                new(20f, 12.2f, 22f), new(18f, 8.2f, 18f), new(20f, 9.0f, 22f)
            };
            float[] cliffYaw = { 12f, -8f, 15f, -14f, 22f, -18f };
            for (int i = 0; i < cliffPos.Length; i++)
            {
                CreateBox(coast.transform, $"CoastalCliff_{i + 1:00}", cliffPos[i], Quaternion.Euler(0, cliffYaw[i], 0), cliffScale[i], p.CliffRockMat, collider: true);
                // Lush green grassy cap sitting atop each rocky headland tier
                Vector3 capPos = cliffPos[i] + new Vector3(-0.6f, cliffScale[i].y * 0.5f + 0.55f, 0f);
                Vector3 capScale = new Vector3(cliffScale[i].x * 1.04f, 1.35f, cliffScale[i].z * 1.04f);
                CreateBox(coast.transform, $"HeadlandGrassCap_{i + 1:00}", capPos, Quaternion.Euler(0, cliffYaw[i], 0), capScale, p.GrassMat, collider: false);
            }

            // Coastal Pine Forest crowning the grassy cliffs (using cohesive RPGPP_LT pine tree prefab!)
            Vector3[] pineCoords =
            {
                new(-30f, 8.0f, -26f), new(-36f, 8.2f, -19f), new(-32f, 10.8f, -9f), new(-40f, 10.9f, -1f),
                new(-34f, 10.8f, 5f),  new(-31f, 9.8f, 14f),  new(-38f, 9.9f, 21f),  new(-24f, 8.1f, 43f),
                new(-20f, 8.0f, 48f),  new(-28f, 8.8f, -38f), new(-35f, 8.9f, -44f), new(-25f, 1.4f, -22f),
                new(-22f, 1.2f, 24f),  new(-26f, 11.6f, 38f), new(-34f, 11.6f, 31f)
            };
            for (int i = 0; i < pineCoords.Length; i++)
            {
                float sc = 1.25f + (i % 4) * 0.35f;
                SpawnPrefab("Assets/RPGPP_LT/Prefabs/Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01.prefab",
                    coast.transform, $"CoastalPine_{i + 1:00}", pineCoords[i], Quaternion.Euler(0, i * 47f, 0), Vector3.one * sc);
            }

            // Shoreline Boulders framing the sandy beach & pier edges
            Vector3[] shoreRocks =
            {
                new(-18f, 0.3f, -20f), new(-16f, 0.2f, 20f), new(-14f, 0.1f, 27f), new(-18f, 0.4f, -28f),
                new(-20f, 0.5f, 35f), new(-10f, -0.4f, -22f), new(-8f, -0.3f, 24f)
            };
            for (int i = 0; i < shoreRocks.Length; i++)
            {
                SpawnPrefab("Assets/RPGPP_LT/Prefabs/Nature/Rocks/rpgpp_lt_rock_01.prefab",
                    coast.transform, $"ShoreBoulder_{i + 1:00}", shoreRocks[i], Quaternion.Euler(0, i * 71f, 0), Vector3.one * (1.8f + (i % 3) * 0.7f));
            }

            // Iconic Red-and-White Striped Coastal Lighthouse on the northern headland point!
            BuildCoastalLighthouse(coast.transform, new Vector3(-24.5f, 11.8f, 30.5f), p);
        }

        private static void BuildCoastalLighthouse(Transform parent, Vector3 basePos, Palette p)
        {
            var lh = new GameObject("HarborLighthouse");
            lh.transform.SetParent(parent, false);
            lh.transform.position = basePos;

            // Stone foundation plinth
            CreateCylinder(lh.transform, "StoneBase", new Vector3(0, 0.8f, 0), new Vector3(4.8f, 0.9f, 4.8f), p.ConcreteMat);

            // Alternating white & red tapered lighthouse tower segments
            float y = 1.6f;
            float[] radii = { 3.6f, 3.25f, 2.90f, 2.58f, 2.28f };
            for (int i = 0; i < radii.Length; i++)
            {
                Material mat = (i % 2 == 0) ? p.WhitePaint : p.LifeRingRed;
                CreateCylinder(lh.transform, $"TowerBand_{i}", new Vector3(0, y + 1.3f, 0), new Vector3(radii[i], 1.35f, radii[i]), mat);
                y += 2.65f;
            }

            // Observation gallery deck + dark railing ring
            CreateCylinder(lh.transform, "GalleryDeck", new Vector3(0, y + 0.25f, 0), new Vector3(3.1f, 0.28f, 3.1f), p.IronDark);
            // Warm glowing lantern glass house
            CreateCylinder(lh.transform, "LanternGlass", new Vector3(0, y + 1.45f, 0), new Vector3(1.95f, 1.05f, 1.95f), p.LanternGlow);
            // Red conical lighthouse roof cap
            CreateCylinder(lh.transform, "RoofCap", new Vector3(0, y + 2.65f, 0), new Vector3(2.35f, 0.35f, 2.35f), p.LifeRingRed);
            CreateSphere(lh.transform, "RoofFinial", new Vector3(0, y + 3.2f, 0), new Vector3(1.3f, 1.0f, 1.3f), p.LifeRingRed);

            // Small keeper's cottage beside the lighthouse
            CreateBox(lh.transform, "KeeperCottage", new Vector3(-3.6f, 1.8f, 2.2f), Quaternion.Euler(0, 18f, 0), new Vector3(4.2f, 3.2f, 3.4f), p.WhitePaint, false);
            CreateBox(lh.transform, "KeeperRoof", new Vector3(-3.6f, 3.8f, 2.2f), Quaternion.Euler(0, 18f, 0), new Vector3(4.7f, 0.9f, 3.9f), p.LifeRingRed, false);
        }

        // -------------------------------------------------------------------------
        // 2. HARBOR BREAKWATER SEAWALLS & DISTANT ARCHIPELAGO ISLANDS
        // -------------------------------------------------------------------------
        private static void BuildHarborBreakwatersAndDistantIslands(Transform parent, Palette p)
        {
            var harbor = new GameObject("BreakwatersAndIslands");
            harbor.transform.SetParent(parent, false);

            // North & South Stone Harbor Breakwater Seawalls with Channel Beacons
            CreateBox(harbor.transform, "Breakwater_North", new Vector3(22f, 0.4f, 64f), Quaternion.Euler(0, -14f, 0), new Vector3(54f, 3.4f, 5.2f), p.ConcreteMat, true);
            CreateBox(harbor.transform, "Breakwater_South", new Vector3(18f, 0.4f, -54f), Quaternion.Euler(0, 12f, 0), new Vector3(52f, 3.4f, 5.2f), p.ConcreteMat, true);

            // Channel entrance beacons on breakwater tips
            BuildChannelBeacon(harbor.transform, new Vector3(47f, 2.1f, 57f), p.GreenBeacon, p.WhitePaint, "Beacon_Green");
            BuildChannelBeacon(harbor.transform, new Vector3(42f, 2.1f, -48f), p.RedBeacon, p.WhitePaint, "Beacon_Red");

            // 4 Distant Scenic Low-Poly Islands framing the outer horizon (zero empty void!)
            (Vector3 pos, Vector3 scale, float yaw)[] islands =
            {
                (new Vector3(135f, 3.5f, 88f),  new Vector3(48f, 12f, 36f), 22f),
                (new Vector3(155f, 4.5f, -18f), new Vector3(42f, 15f, 52f), -16f),
                (new Vector3(118f, 3.2f, -108f), new Vector3(56f, 11f, 38f), 34f),
                (new Vector3(52f, 4.0f, 128f),  new Vector3(46f, 13f, 32f), -28f)
            };

            for (int i = 0; i < islands.Length; i++)
            {
                var isl = new GameObject($"HorizonIsland_{i + 1:00}");
                isl.transform.SetParent(harbor.transform, false);
                isl.transform.position = islands[i].pos;
                isl.transform.rotation = Quaternion.Euler(0, islands[i].yaw, 0);

                Vector3 sc = islands[i].scale;
                CreateBox(isl.transform, "SandRim", new Vector3(0, -3.2f, 0), Quaternion.identity, new Vector3(sc.x * 1.15f, 2.2f, sc.z * 1.15f), p.SandMat, false);
                CreateBox(isl.transform, "RockMass", Vector3.zero, Quaternion.identity, sc, p.CliffRockMat, false);
                CreateBox(isl.transform, "GreenCrown", new Vector3(0, sc.y * 0.5f + 0.8f, 0), Quaternion.identity, new Vector3(sc.x * 0.92f, 2.0f, sc.z * 0.92f), p.GrassMat, false);
                CreateBox(isl.transform, "Peak", new Vector3(sc.x * 0.12f, sc.y * 0.5f + 3.4f, -sc.z * 0.08f), Quaternion.Euler(0, 20f, 0), new Vector3(sc.x * 0.48f, 4.5f, sc.z * 0.45f), p.GrassMat, false);

                // Trees on distant island silhouettes
                for (int t = 0; t < 4; t++)
                {
                    float ox = (t - 1.5f) * sc.x * 0.18f;
                    float oz = ((t % 2) * 2 - 1) * sc.z * 0.16f;
                    SpawnPrefab("Assets/RPGPP_LT/Prefabs/Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01.prefab",
                        isl.transform, $"IslandPine_{t}", new Vector3(ox, sc.y * 0.5f + 1.6f, oz), Quaternion.Euler(0, t * 80f, 0), Vector3.one * 2.4f);
                }
            }
        }

        private static void BuildChannelBeacon(Transform parent, Vector3 pos, Material lightMat, Material whiteMat, string name)
        {
            var b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = pos;
            CreateCylinder(b.transform, "Post", new Vector3(0, 2.2f, 0), new Vector3(1.1f, 2.2f, 1.1f), whiteMat);
            CreateSphere(b.transform, "Lamp", new Vector3(0, 4.8f, 0), Vector3.one * 1.1f, lightMat);
        }

        // -------------------------------------------------------------------------
        // 3. FLUFFY LOW-POLY SKY CLOUDS
        // -------------------------------------------------------------------------
        private static void BuildStylizedSkyClouds(Transform parent, Palette p)
        {
            var clouds = new GameObject("StylizedSkyClouds");
            clouds.transform.SetParent(parent, false);
            var rng = new System.Random(2026);
            for (int i = 0; i < 14; i++)
            {
                var c = new GameObject($"Cloud_{i + 1:00}");
                c.transform.SetParent(clouds.transform, false);
                float ang = (i / 14f) * Mathf.PI * 2f;
                float dist = 95f + (float)rng.NextDouble() * 90f;
                float y = 42f + (float)rng.NextDouble() * 26f;
                c.transform.position = new Vector3(Mathf.Cos(ang) * dist + 20f, y, Mathf.Sin(ang) * dist);
                c.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);

                for (int puff = 0; puff < 3; puff++)
                {
                    Vector3 offset = new Vector3((puff - 1) * 5.2f, puff == 1 ? 1.4f : 0f, ((puff % 2) - 0.5f) * 2.4f);
                    Vector3 scale = puff == 1 ? new Vector3(11f, 4.6f, 7.5f) : new Vector3(8f, 3.4f, 6.2f);
                    CreateBox(c.transform, $"Puff_{puff}", offset, Quaternion.identity, scale, p.CloudWhite, false);
                }
            }
        }

        // -------------------------------------------------------------------------
        // 4. MULTI-PLANK TIMBER BOATYARD PIER WITH BOLLARDS, TIRES & LANTERNS
        // -------------------------------------------------------------------------
        private static void BuildDetailedTimberBoatyardPier(Transform dockRoot, Palette p)
        {
            var detail = new GameObject("BoatyardPierArchitecture");
            detail.transform.SetParent(dockRoot, false);

            // Individual alternating timber deck planks along Main Harbor Pier (X = -18..-4, Z = -18..+18, top Y = 1.055)
            // Gives rich striped wood craftsmanship instead of a single flat plastic rectangle!
            for (int z = -17; z <= 17; z += 1)
            {
                Material mat = (Mathf.Abs(z) % 3 == 0) ? p.PlankWeathered : p.PlankWarm;
                float slightJitter = ((z * 37) % 5) * 0.002f;
                CreateBox(detail.transform, $"MainPlank_{z + 18:00}",
                    new Vector3(-11.0f, 1.052f + slightJitter, z), Quaternion.identity,
                    new Vector3(13.8f, 0.04f, 0.86f), mat, collider: false);
            }

            // Heavy dark timber curbing / edge stringer beams framing the Main Pier perimeter
            CreateBox(detail.transform, "PierCurb_FrontNorth", new Vector3(-4.15f, 1.12f, 14.5f), Quaternion.identity, new Vector3(0.32f, 0.16f, 7.0f), p.TimberDark, false);
            CreateBox(detail.transform, "PierCurb_FrontSouth", new Vector3(-4.15f, 1.12f, -12.8f), Quaternion.identity, new Vector3(0.32f, 0.16f, 10.2f), p.TimberDark, false);
            CreateBox(detail.transform, "PierCurb_SouthEnd", new Vector3(-11.0f, 1.12f, -17.85f), Quaternion.identity, new Vector3(14.0f, 0.16f, 0.32f), p.TimberDark, false);
            CreateBox(detail.transform, "PierCurb_NorthEnd", new Vector3(-11.0f, 1.12f, 17.85f), Quaternion.identity, new Vector3(14.0f, 0.16f, 0.32f), p.TimberDark, false);

            // Under-pier heavy structural cross-beams & supporting timber legs down into the seabed
            for (float z = -16f; z <= 16f; z += 6.4f)
            {
                CreateBox(detail.transform, $"UnderBeam_{z:F0}", new Vector3(-11f, 0.45f, z), Quaternion.identity, new Vector3(14.2f, 0.42f, 0.42f), p.TimberDark, false);
                for (float x = -16.5f; x <= -5.5f; x += 5.5f)
                {
                    CreateCylinder(detail.transform, $"SupportPost_{x:F0}_{z:F0}", new Vector3(x, -4.5f, z), new Vector3(0.55f, 5.2f, 0.55f), p.TimberDark);
                }
            }

            // Wooden Fences (RPGPP_LT prefab!) framing the landward & south edges of the pier
            for (float z = -15.5f; z <= 15.5f; z += 4.2f)
            {
                SpawnPrefab("Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_fence_wood_02c.prefab",
                    detail.transform, $"PierFenceBack_{z:F0}", new Vector3(-17.4f, 1.05f, z), Quaternion.Euler(0, 90f, 0), Vector3.one * 1.15f);
            }
            for (float x = -15.5f; x <= -6.0f; x += 4.2f)
            {
                SpawnPrefab("Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_fence_wood_02c.prefab",
                    detail.transform, $"PierFenceSouth_{x:F0}", new Vector3(x, 1.05f, -17.4f), Quaternion.identity, Vector3.one * 1.15f);
            }

            // Cast-iron Mooring Bollards + Black Rubber Tire Fenders along the waterfront edge
            float[] bollardZs = { -16.2f, -9.8f, -1.5f, 15.8f };
            for (int i = 0; i < bollardZs.Length; i++)
            {
                BuildMooringBollard(detail.transform, new Vector3(-4.65f, 1.05f, bollardZs[i]), p);
                // Rubber tire bumper hanging on the dock wall
                CreateCylinder(detail.transform, $"TireBumper_{i}", new Vector3(-3.88f, 0.55f, bollardZs[i] + 1.1f),
                    new Vector3(0.75f, 0.16f, 0.75f), p.IronDark, Quaternion.Euler(0, 0, 90f));
            }

            // Warm Glowing Harbor Lantern Posts casting cozy golden light across the pier & dry-dock!
            Vector3[] lanternSpots =
            {
                new(-4.8f, 1.05f, -7.2f),
                new(-4.8f, 1.05f, 1.2f),
                new(0.2f,  1.05f, 16.5f),
                new(13.2f, 1.05f, 1.6f),
                new(13.2f, 1.05f, 16.5f)
            };
            for (int i = 0; i < lanternSpots.Length; i++)
            {
                BuildDockLanternPost(detail.transform, lanternSpots[i], p, addPointLight: i < 3);
            }

            // Red-and-White Life Preserver Rings mounted on prominent posts
            BuildLifeRing(detail.transform, new Vector3(-4.5f, 2.25f, -7.2f), Quaternion.Euler(0, 90f, 0), p);
            BuildLifeRing(detail.transform, new Vector3(1.6f, 2.45f, 1.6f), Quaternion.Euler(0, 0f, 0), p);
        }

        private static void BuildMooringBollard(Transform parent, Vector3 pos, Palette p)
        {
            var b = new GameObject("MooringBollard");
            b.transform.SetParent(parent, false);
            b.transform.position = pos;
            CreateBox(b.transform, "BasePlate", new Vector3(0, 0.06f, 0), Quaternion.identity, new Vector3(0.62f, 0.12f, 0.62f), p.IronDark, false);
            CreateCylinder(b.transform, "Shaft", new Vector3(0, 0.34f, 0), new Vector3(0.32f, 0.28f, 0.32f), p.IronDark);
            CreateCylinder(b.transform, "Cap", new Vector3(0, 0.60f, 0), new Vector3(0.44f, 0.08f, 0.44f), p.IronDark);
            // Coiled rope ring around bollard base
            CreateCylinder(b.transform, "RopeCoil", new Vector3(0, 0.18f, 0), new Vector3(0.50f, 0.07f, 0.50f), p.RopeTan);
        }

        private static void BuildDockLanternPost(Transform parent, Vector3 pos, Palette p, bool addPointLight)
        {
            var lp = new GameObject("HarborLanternPost");
            lp.transform.SetParent(parent, false);
            lp.transform.position = pos;

            CreateBox(lp.transform, "TimberPost", new Vector3(0, 1.75f, 0), Quaternion.identity, new Vector3(0.22f, 3.5f, 0.22f), p.TimberDark, false);
            CreateBox(lp.transform, "CrossArm", new Vector3(0.35f, 3.35f, 0), Quaternion.identity, new Vector3(0.95f, 0.14f, 0.16f), p.TimberDark, false);
            CreateBox(lp.transform, "LanternCap", new Vector3(0.68f, 3.16f, 0), Quaternion.identity, new Vector3(0.34f, 0.10f, 0.34f), p.IronDark, false);
            CreateBox(lp.transform, "LanternGlass", new Vector3(0.68f, 2.94f, 0), Quaternion.identity, new Vector3(0.24f, 0.34f, 0.24f), p.LanternGlow, false);
            CreateBox(lp.transform, "LanternBase", new Vector3(0.68f, 2.74f, 0), Quaternion.identity, new Vector3(0.30f, 0.08f, 0.30f), p.IronDark, false);

            if (addPointLight)
            {
                var lGo = new GameObject("WarmLanternLight");
                lGo.transform.SetParent(lp.transform, false);
                lGo.transform.localPosition = new Vector3(0.68f, 2.85f, 0);
                var pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.80f, 0.45f);
                pt.intensity = 5.5f;
                pt.range = 14f;
            }
        }

        private static void BuildLifeRing(Transform parent, Vector3 pos, Quaternion rot, Palette p)
        {
            var ring = new GameObject("LifePreserverRing");
            ring.transform.SetParent(parent, false);
            ring.transform.position = pos;
            ring.transform.rotation = rot;

            const int segs = 8;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                Material mat = (i % 2 == 0) ? p.LifeRingRed : p.WhitePaint;
                CreateBox(ring.transform, $"Seg_{i}", new Vector3(Mathf.Cos(a) * 0.28f, Mathf.Sin(a) * 0.28f, 0),
                    Quaternion.Euler(0, 0, a * Mathf.Rad2Deg), new Vector3(0.14f, 0.24f, 0.14f), mat, false);
            }
        }

        // -------------------------------------------------------------------------
        // 5. COZY BOATYARD WORKSHOP AWNING, WORKBENCH & LIVED-IN PROPS
        // -------------------------------------------------------------------------
        private static void BuildWorkshopAwningAndProps(Transform dockRoot, Palette p)
        {
            var shop = new GameObject("BoatyardWorkshopArea");
            shop.transform.SetParent(dockRoot, false);

            // Extended Wooden Awning Porch over the KayKit Engineer Mechanic (-9.2, 1.05, -2.5)
            CreateBox(shop.transform, "AwningPost_FL", new Vector3(-7.4f, 2.55f, -0.4f), Quaternion.identity, new Vector3(0.20f, 3.0f, 0.20f), p.TimberDark, false);
            CreateBox(shop.transform, "AwningPost_FR", new Vector3(-7.4f, 2.55f, -4.6f), Quaternion.identity, new Vector3(0.20f, 3.0f, 0.20f), p.TimberDark, false);
            CreateBox(shop.transform, "AwningRoof", new Vector3(-8.8f, 4.05f, -2.5f), Quaternion.Euler(0, 0, -10f), new Vector3(3.6f, 0.16f, 4.8f), p.LifeRingRed, false);
            CreateBox(shop.transform, "AwningTrim", new Vector3(-7.15f, 3.74f, -2.5f), Quaternion.identity, new Vector3(0.18f, 0.26f, 4.9f), p.WhitePaint, false);

            // Craftsman Boatyard Workbench with Paint Cans & Oil Drums beside Mechanic
            CreateBox(shop.transform, "WorkbenchTop", new Vector3(-8.2f, 1.92f, -5.8f), Quaternion.identity, new Vector3(1.1f, 0.12f, 2.4f), p.PlankWarm, true);
            CreateBox(shop.transform, "WorkbenchLegL", new Vector3(-8.2f, 1.48f, -4.8f), Quaternion.identity, new Vector3(0.9f, 0.85f, 0.14f), p.TimberDark, false);
            CreateBox(shop.transform, "WorkbenchLegR", new Vector3(-8.2f, 1.48f, -6.8f), Quaternion.identity, new Vector3(0.9f, 0.85f, 0.14f), p.TimberDark, false);
            CreateCylinder(shop.transform, "RedHullPaintCan", new Vector3(-8.1f, 2.15f, -5.3f), new Vector3(0.28f, 0.18f, 0.28f), p.LifeRingRed);
            CreateCylinder(shop.transform, "BrassOilCan", new Vector3(-8.3f, 2.12f, -6.1f), new Vector3(0.22f, 0.15f, 0.22f), p.BrassGold);

            // Cozy cluster of barrels, crates & timber planks giving workshop warmth
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab", shop.transform, "WorkshopBarrel_02", new Vector3(-10.2f, 1.05f, -6.2f), Quaternion.Euler(0, 42f, 0), Vector3.one * 1.10f);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab", shop.transform, "WorkshopCrate_02", new Vector3(-11.4f, 1.05f, -7.2f), Quaternion.Euler(0, 18f, 0), Vector3.one * 1.15f);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab", shop.transform, "SlipwayBarrel_01", new Vector3(-2.5f, 1.05f, 15.2f), Quaternion.Euler(0, -25f, 0), Vector3.one * 1.05f);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab", shop.transform, "SlipwayCrate_01", new Vector3(-1.2f, 1.05f, 15.5f), Quaternion.Euler(0, 12f, 0), Vector3.one * 1.05f);
            SpawnPrefab("Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_wood_path_01a.prefab", shop.transform, "WalkwayPlank_01", new Vector3(-6.2f, 1.07f, -2.5f), Quaternion.Euler(0, 90f, 0), Vector3.one * 1.25f);
        }

        // -------------------------------------------------------------------------
        // 6. AUTHENTIC DRY-DOCK SLIPWAY CRADLE WITH HAUL-OUT RAILS, WINCH & HEADROOM
        // -------------------------------------------------------------------------
        private static void BuildDryDockSlipwayCradle(Transform dockRoot, Palette p)
        {
            var dryDock = new GameObject("Bay1_DryDockSlipway");
            dryDock.transform.SetParent(dockRoot, false);

            // Solid walkable foundation floor (X = -4.0..+14.4, Z = +0.75..+17.25, Top Y = 1.05)
            CreateBox(dryDock.transform, "DryDockFloorCollider", new Vector3(5.2f, 0.85f, 9.0f), Quaternion.identity, new Vector3(18.4f, 0.40f, 16.5f), p.TimberDark, collider: true);

            // Slatted timber plank deck overlay on the Dry-Dock Slipway
            for (int x = -3; x <= 14; x += 1)
            {
                Material mat = (Mathf.Abs(x) % 3 == 0) ? p.PlankWeathered : p.PlankWarm;
                CreateBox(dryDock.transform, $"SlipPlank_{x + 4:00}", new Vector3(x, 1.052f, 9.0f), Quaternion.identity, new Vector3(0.86f, 0.04f, 16.2f), mat, collider: false);
            }

            // Dual Steel Boatyard Haul-Out Slipway Rails running under the cradle & sloping down into the water!
            for (int side = -1; side <= 1; side += 2)
            {
                // Flat rails on the slipway floor
                CreateBox(dryDock.transform, $"SlipwayRail_Deck_{(side < 0 ? "L" : "R")}",
                    new Vector3(6.2f + side * 1.45f, 1.11f, 9.0f), Quaternion.identity, new Vector3(0.18f, 0.12f, 16.0f), p.SteelRail, false);
                // Inclined rails dipping into the harbor water on the North end (Z = +17 .. +24) so it's 100% physically believable!
                CreateBox(dryDock.transform, $"SlipwayRail_Water_{(side < 0 ? "L" : "R")}",
                    new Vector3(6.2f + side * 1.45f, 0.05f, 20.6f), Quaternion.Euler(16f, 0f, 0f), new Vector3(0.20f, 0.14f, 8.2f), p.SteelRail, false);
            }

            // Timber Winch House & Steel Cable Drum at the South head of the slipway (Z = +1.35)
            CreateBox(dryDock.transform, "WinchBase", new Vector3(6.2f, 1.40f, 1.45f), Quaternion.identity, new Vector3(3.2f, 0.70f, 1.15f), p.TimberDark, true);
            CreateCylinder(dryDock.transform, "WinchDrum", new Vector3(6.2f, 1.95f, 1.45f), new Vector3(0.70f, 1.15f, 0.70f), p.IronDark, Quaternion.Euler(0, 0, 90f));
            CreateCylinder(dryDock.transform, "WinchRopeWrap", new Vector3(6.2f, 1.95f, 1.45f), new Vector3(0.76f, 0.75f, 0.76f), p.RopeTan, Quaternion.Euler(0, 0, 90f));

            // 3 Heavy Timber Keel Cribbing Blocks supporting the Coastal Yacht cleanly at Keel Y = 2.15m
            // (Leaves 1.10m clear crouchable headroom between blocks so player ducks underneath with [Ctrl / C]!)
            float[] blockZs = { 4.2f, 9.0f, 13.8f };
            for (int i = 0; i < blockZs.Length; i++)
            {
                // Stepped pyramid timber cribbing block
                CreateBox(dryDock.transform, $"KeelCribbingBase_{i + 1}", new Vector3(6.2f, 1.32f, blockZs[i]), Quaternion.identity, new Vector3(1.65f, 0.54f, 1.05f), p.TimberDark, true);
                CreateBox(dryDock.transform, $"KeelCribbingTop_{i + 1}", new Vector3(6.2f, 1.86f, blockZs[i]), Quaternion.identity, new Vector3(1.15f, 0.56f, 0.80f), p.PlankWeathered, true);

                // Wide-spaced angled boatyard bilge shores (placed further out at +/-2.55 so crouching under the keel is wide open!)
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(dryDock.transform, $"BilgeShore_{i + 1}_{(side < 0 ? "L" : "R")}",
                        new Vector3(6.2f + side * 2.55f, 2.02f, blockZs[i]), Quaternion.Euler(0, 0, side * 19f),
                        new Vector3(0.26f, 2.05f, 0.26f), p.TimberDark, true);
                }
            }

            // Heavy Timber & Yellow Steel Boatyard Hoist Gantry Frame straddling the dry-dock
            float[] gantryZs = { 2.0f, 16.0f };
            for (int i = 0; i < gantryZs.Length; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(dryDock.transform, $"GantryPost_{i + 1}_{(side < 0 ? "L" : "R")}",
                        new Vector3(6.2f + side * 4.7f, 4.95f, gantryZs[i]), Quaternion.identity, new Vector3(0.55f, 7.8f, 0.55f), p.TimberDark, true);
                    // Diagonal knee brace
                    CreateBox(dryDock.transform, $"GantryBrace_{i + 1}_{(side < 0 ? "L" : "R")}",
                        new Vector3(6.2f + side * 3.85f, 7.85f, gantryZs[i]), Quaternion.Euler(0, 0, -side * 42f), new Vector3(0.32f, 2.2f, 0.32f), p.TimberDark, false);
                }
                CreateBox(dryDock.transform, $"GantryBeam_{i + 1}", new Vector3(6.2f, 8.85f, gantryZs[i]), Quaternion.identity, new Vector3(10.2f, 0.62f, 0.62f), p.BrassGold, false);
            }

            // Overhead Hoist Trolley & Chain Straps connecting the two gantry beams
            CreateBox(dryDock.transform, "GantryRail_L", new Vector3(2.2f, 8.85f, 9.0f), Quaternion.identity, new Vector3(0.34f, 0.38f, 14.2f), p.IronDark, false);
            CreateBox(dryDock.transform, "GantryRail_R", new Vector3(10.2f, 8.85f, 9.0f), Quaternion.identity, new Vector3(0.34f, 0.38f, 14.2f), p.IronDark, false);

            // Under-slipway perimeter timber pilings
            for (float z = 2.0f; z <= 16.0f; z += 4.6f)
            {
                CreateCylinder(dryDock.transform, $"SlipPiling_L_{z:F0}", new Vector3(-3.6f, -4.5f, z), new Vector3(0.58f, 5.2f, 0.58f), p.TimberDark);
                CreateCylinder(dryDock.transform, $"SlipPiling_R_{z:F0}", new Vector3(14.0f, -4.5f, z), new Vector3(0.58f, 5.2f, 0.58f), p.TimberDark);
            }
        }

        // -------------------------------------------------------------------------
        // 7. IMPORTED URP WOODEN PIER EXTENSIONS & MOORED ROWBOATS
        // -------------------------------------------------------------------------
        private static void BuildScenicPierExtensionsAndRowboats(Transform dockRoot)
        {
            var props = new GameObject("ScenicPierAndRowboats");
            props.transform.SetParent(dockRoot, false);

            // Authentic low-poly wooden pier finger extending south-east beside the boatyard
            SpawnPrefab("Assets/Meadow Forest Props/Prefabs/NF_Prop_WoodenPier_01.prefab",
                props.transform, "ScenicWoodenPier_South", new Vector3(-2.0f, 0.95f, -15.5f), Quaternion.Euler(0, 90f, 0), Vector3.one * 1.45f);
            SpawnPrefab("Assets/EmaceArt/Roadside Tales Bridges/Prefabs/EA03_Prop_Pier_End_01a_PRE.prefab",
                props.transform, "ScenicPierEnd_Zone2", new Vector3(4.5f, 0.95f, 26.0f), Quaternion.Euler(0, 15f, 0), Vector3.one * 1.55f);

            // Cozy moored wooden rowboats bobbing near the shore & piers
            SpawnPrefab("Assets/Meadow Forest Props/Prefabs/NF_Prop_Boat_01.prefab",
                props.transform, "MooredRowboat_01", new Vector3(1.5f, 0.08f, -11.8f), Quaternion.Euler(0, 32f, 0), Vector3.one * 1.25f);
            SpawnPrefab("Assets/Meadow Forest Props/Prefabs/NF_Prop_Boat_01.prefab",
                props.transform, "MooredRowboat_02", new Vector3(-11.0f, 0.08f, 21.5f), Quaternion.Euler(0, -48f, 0), Vector3.one * 1.18f);
        }

        // -------------------------------------------------------------------------
        // PRIMITIVE & PREFAB HELPERS
        // -------------------------------------------------------------------------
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

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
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

        private static GameObject SpawnPrefab(string path, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            inst.transform.localScale = scale;
            return inst;
        }
    }
}
