using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Harbor;
using Barnacle.Player;
using Barnacle.UI;

namespace Barnacle.Editor
{
    /// <summary>
    /// Builds the handcrafted Coastal Boatyard & 5-Zone Open Harbor scene (`Assets/Barnacle/Scenes/Harbor_Main.unity`):
    /// - Stylized maritime skybox, animated coastal turquoise-to-sapphire water shader, coastal cliffs,
    ///   pine forest, red-and-white Lighthouse, stone breakwaters, horizon islands, and fluffy clouds
    /// - Detailed multi-plank Timber Boatyard Pier with workshop awning, glowing lanterns, mooring bollards,
    ///   tire bumpers, life rings, wooden pier extensions, and moored rowboats
    /// - Physically grounded Dry-Dock Slipway (haul-out rails, winch drum, keel cribbing with 1.10m crouch clearance!)
    /// - 5 permanently placed Zones (no absurd water-to-dock sliding ships!) with ultra-dense edge-to-edge
    ///   4-volcano fused barnacle carpets!
    /// </summary>
    public static class HarborMainSceneBuilder
    {
        public const string ScenePath = "Assets/Barnacle/Scenes/Harbor_Main.unity";
        private const string MaterialsFolder = "Assets/Barnacle/Materials";

        [MenuItem("Barnacle/Build Production Harbor Main Scene")]
        public static string BuildProductionHarborScene()
        {
            EnsureFolder("Assets/Barnacle");
            EnsureFolder("Assets/Barnacle/Scenes");
            EnsureFolder("Assets/Barnacle/Meshes");
            EnsureFolder(MaterialsFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Stylized Maritime Sunlit Skybox & Warm Coastal Lighting
            var lightGo = new GameObject("Directional Light");
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.85f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(42f, 58f, 0f);

            Material skyMat = CreateShaderMat("M_StylizedMaritimeSky", "Barnacle/StylizedMaritimeSky");
            if (skyMat != null)
            {
                Vector3 sunDir = -lightGo.transform.forward;
                skyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.80f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.56f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.30f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.89f, 0.94f);
            RenderSettings.fogDensity = 0.0018f;

            // 2. Cohesive Stylized Low-Poly URP Material Palette
            Material sandMat = CreateMat("M_HarborSeabed", new Color(0.84f, 0.76f, 0.56f), 0.12f);
            Material dockWoodMat = CreateMat("M_DockPlanks", new Color(0.62f, 0.42f, 0.24f), 0.16f);
            Material plankWeatheredMat = CreateMat("M_DockPlanksWeathered", new Color(0.54f, 0.37f, 0.23f), 0.14f);
            Material pilingWoodMat = CreateMat("M_DockPilings", new Color(0.38f, 0.24f, 0.14f), 0.14f);
            Material ironDarkMat = CreateMetallicMat("M_IronDark", new Color(0.18f, 0.20f, 0.23f), 0.55f, 0.38f);
            Material steelPilingMat = CreateMetallicMat("M_SteelPilings", new Color(0.38f, 0.44f, 0.50f), 0.65f, 0.50f);
            Material ladderYellowMat = CreateMat("M_LadderYellow", new Color(0.95f, 0.74f, 0.16f), 0.35f);
            Material ropeTanMat = CreateMat("M_RopeTan", new Color(0.76f, 0.64f, 0.42f), 0.10f);
            Material lifeRingRedMat = CreateMat("M_MaritimeRed", new Color(0.86f, 0.24f, 0.18f), 0.25f);
            Material whitePaintMat = CreateMat("M_MaritimeWhite", new Color(0.95f, 0.94f, 0.90f), 0.22f);
            Material cliffRockMat = CreateMat("M_CoastalCliffRock", new Color(0.56f, 0.53f, 0.48f), 0.10f);
            Material grassMat = CreateMat("M_CoastalGrass", new Color(0.36f, 0.64f, 0.32f), 0.12f);
            Material concreteMat = CreateMat("M_HarborConcrete", new Color(0.66f, 0.65f, 0.62f), 0.14f);
            Material cloudWhiteMat = CreateEmissiveMat("M_CloudWhite", new Color(0.98f, 0.98f, 0.97f), new Color(0.35f, 0.35f, 0.38f));
            Material lanternGlowMat = CreateEmissiveMat("M_LanternGlow", new Color(1.0f, 0.92f, 0.62f), new Color(1.0f, 0.80f, 0.35f) * 2.2f);
            Material greenBeaconMat = CreateEmissiveMat("M_BeaconGreen", new Color(0.24f, 0.92f, 0.46f), new Color(0.20f, 0.90f, 0.42f) * 1.8f);
            Material hullRedMat = CreateMat("M_HullAntiFoulingRed", new Color(0.80f, 0.24f, 0.18f), 0.26f);
            Material submarineMat = CreateMat("M_SunkenSubmarine", new Color(0.20f, 0.29f, 0.34f), 0.32f);
            Material whaleMat = CreateMat("M_LeviathanWhale", new Color(0.14f, 0.36f, 0.54f), 0.28f);
            Material waterMat = CreateShaderMat("M_StylizedHarborWater", "Barnacle/StylizedHarborWaterURP")
                ?? CreateTransparentMat("M_HarborWater", new Color(0.12f, 0.76f, 0.82f, 0.52f), 0.85f);
            Material goldBeaconMat = CreateEmissiveMat("M_GoldBeacon", new Color(1.0f, 0.82f, 0.24f), new Color(1.0f, 0.76f, 0.18f) * 1.6f);
            Material lockedBuoyMat = CreateEmissiveMat("M_LockedBuoyRed", new Color(0.95f, 0.28f, 0.18f), new Color(0.95f, 0.22f, 0.12f) * 1.4f);
            Material cleanerBotMat = CreateEmissiveMat("M_CleanerBotOrange", new Color(1.0f, 0.48f, 0.08f), new Color(1.0f, 0.42f, 0.06f) * 0.65f);
            Material droneMat = CreateEmissiveMat("M_CollectorDroneCyan", new Color(0.20f, 0.88f, 0.94f), new Color(0.16f, 0.80f, 0.88f) * 0.75f);
            Material toolWoodMat = CreateMat("M_ToolHandleWood", new Color(0.68f, 0.42f, 0.22f), 0.28f);
            Material toolSteelMat = CreateMetallicMat("M_ToolBladeSteel", new Color(0.84f, 0.87f, 0.90f), 0.82f, 0.72f);
            Material toolBrassMat = CreateMetallicMat("M_ToolAccentOrange", new Color(0.95f, 0.52f, 0.14f), 0.35f, 0.55f);
            Material toolBristleMat = CreateMat("M_ToolWireBristle", new Color(0.32f, 0.30f, 0.28f), 0.20f);
            Material barnacleMat = CreateBarnacleInstancedMat("M_BarnacleProductionInstanced");

            // 3. Expansive Stylized Ocean & Seabed
            var envRoot = new GameObject("OpenHarborEnvironment");

            var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            seabed.name = "HarborSeabed";
            seabed.transform.SetParent(envRoot.transform);
            seabed.transform.position = new Vector3(36f, -12f, 4f);
            seabed.transform.localScale = new Vector3(60f, 1f, 60f);
            seabed.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

            var waterTop = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterTop.name = "WaterSurface";
            waterTop.transform.SetParent(envRoot.transform);
            waterTop.transform.position = new Vector3(45f, 0f, 4f);
            waterTop.transform.localScale = new Vector3(70f, 1f, 70f);
            Object.DestroyImmediate(waterTop.GetComponent<Collider>());
            waterTop.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            // 4. Main Boatyard Pier Base Collider + Swim-Up Ramp + Handcrafted Environment Architecture!
            var dockRoot = new GameObject("MainHarborDock");
            dockRoot.transform.SetParent(envRoot.transform);

            var mainDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mainDeck.name = "DockDeckFloor";
            mainDeck.transform.SetParent(dockRoot.transform);
            mainDeck.transform.position = new Vector3(-11f, 0.85f, 0f);
            mainDeck.transform.localScale = new Vector3(14f, 0.40f, 36f); // Top Y = 1.05, Edge X = -4.0
            mainDeck.GetComponent<MeshRenderer>().sharedMaterial = pilingWoodMat;

            var swimRamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swimRamp.name = "GentleSwimUpRamp";
            swimRamp.transform.SetParent(dockRoot.transform);
            swimRamp.transform.position = new Vector3(0.25f, -0.18f, -4.5f);
            swimRamp.transform.rotation = Quaternion.Euler(0f, 0f, 14.5f);
            swimRamp.transform.localScale = new Vector3(9.4f, 0.30f, 5.2f);
            swimRamp.GetComponent<MeshRenderer>().sharedMaterial = dockWoodMat;

            // Build the entire rich Steam-indie Coastal Headland, Lighthouse, Breakwaters, Clouds,
            // Slatted Timber Pier, Workshop Awning, Lanterns, Bollards, Dry-Dock Slipway Cradle & Rowboats!
            var envPalette = new HarborEnvironmentBuilder.Palette
            {
                PlankWarm = dockWoodMat,
                PlankWeathered = plankWeatheredMat,
                TimberDark = pilingWoodMat,
                IronDark = ironDarkMat,
                SteelRail = steelPilingMat,
                BrassGold = ladderYellowMat,
                RopeTan = ropeTanMat,
                LifeRingRed = lifeRingRedMat,
                WhitePaint = whitePaintMat,
                LanternGlow = lanternGlowMat,
                SandMat = sandMat,
                CliffRockMat = cliffRockMat,
                GrassMat = grassMat,
                ConcreteMat = concreteMat,
                CloudWhite = cloudWhiteMat,
                GreenBeacon = greenBeaconMat,
                RedBeacon = lockedBuoyMat
            };
            HarborEnvironmentBuilder.BuildFullBoatyardAndHarbor(envRoot.transform, dockRoot.transform, envPalette);

            // Zone 1 Underwater Barnacle-Covered Wooden Pier Pilings (원기둥!)
            var bay0Pilings = new List<Transform>();
            Vector3[] bay0PilingCoords =
            {
                new(-4.2f, -5.0f, -15.5f),
                new(-4.2f, -5.0f, -12.0f),
                new(-4.2f, -5.0f, -8.5f),
                new(-4.2f, -5.0f, -1.2f),
                new(14.0f, -5.0f, 3.5f),
                new(14.0f, -5.0f, 14.5f)
            };
            for (int i = 0; i < bay0PilingCoords.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                p.name = $"Bay0_WoodenPiling_{i + 1:00}";
                p.transform.SetParent(dockRoot.transform);
                p.transform.position = bay0PilingCoords[i];
                p.transform.localScale = new Vector3(1.15f, 6.2f, 1.15f);
                p.GetComponent<MeshRenderer>().sharedMaterial = pilingWoodMat;
                bay0Pilings.Add(p.transform);
            }

            // Zone 3 Steel Container Terminal Pilings (원기둥!)
            var bay2Pilings = new List<Transform>();
            Vector3[] bay2PilingCoords =
            {
                new(25f, -5.0f, -38f),
                new(25f, -5.0f, -18f),
                new(47f, -5.0f, -38f),
                new(47f, -5.0f, -18f),
            };
            for (int i = 0; i < bay2PilingCoords.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                p.name = $"Bay2_SteelPiling_{i + 1:00}";
                p.transform.SetParent(dockRoot.transform);
                p.transform.position = bay2PilingCoords[i];
                p.transform.localScale = new Vector3(1.6f, 7.0f, 1.6f);
                p.GetComponent<MeshRenderer>().sharedMaterial = steelPilingMat;
                bay2Pilings.Add(p.transform);
            }

            // 5. Dock HQ Visual Expansion Tiers (Lv.1 Cozy Shack -> Lv.5 Mega Port Terminal)
            var hqRoot = new GameObject("DockHQ_Buildings");
            hqRoot.transform.SetParent(envRoot.transform);

            InstantiatePrefab("Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab", hqRoot.transform, "HQ_Lv1_WoodShack",
                new Vector3(-12.5f, 1.05f, -2.5f), Quaternion.Euler(0, 90, 0), Vector3.one * 1.15f);
            InstantiatePrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab", hqRoot.transform, "DockBarrel_01",
                new Vector3(-9.5f, 1.05f, 0.8f), Quaternion.Euler(0, 15, 0), Vector3.one * 1.05f);
            InstantiatePrefab("Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab", hqRoot.transform, "DockCrate_01",
                new Vector3(-5.8f, 1.05f, 0.5f), Quaternion.Euler(0, -12, 0), Vector3.one * 1.10f);

            var lv2Objs = new List<GameObject>();
            AddIfNotNull(lv2Objs, InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_ShippingContainer_01.prefab", hqRoot.transform, "HQ_Lv2_Container01",
                new Vector3(-14.5f, 1.05f, 8.5f), Quaternion.Euler(0, 0, 0), Vector3.one * 0.9f));
            AddIfNotNull(lv2Objs, InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_ShippingContainer_02.prefab", hqRoot.transform, "HQ_Lv2_Container02",
                new Vector3(-14.5f, 1.05f, -11.5f), Quaternion.Euler(0, 12, 0), Vector3.one * 0.9f));

            var lv3Objs = new List<GameObject>();
            AddIfNotNull(lv3Objs, InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/IndustrialProps/SM_IndustrialProps_TowerCrane_01.prefab", hqRoot.transform, "HQ_Lv3_TowerCrane",
                new Vector3(-16.0f, 1.05f, 14.0f), Quaternion.Euler(0, 45, 0), Vector3.one * 0.72f));

            var lv4Objs = new List<GameObject>();
            AddIfNotNull(lv4Objs, InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Warehouse_01.prefab", hqRoot.transform, "HQ_Lv4_Warehouse",
                new Vector3(-22.0f, 1.05f, -12.0f), Quaternion.Euler(0, 90, 0), Vector3.one * 0.95f));

            var lv5Objs = new List<GameObject>();
            AddIfNotNull(lv5Objs, InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Port_04.prefab", hqRoot.transform, "HQ_Lv5_PortTerminal",
                new Vector3(-23.0f, 1.05f, 12.0f), Quaternion.Euler(0, 90, 0), Vector3.one * 1.05f));

            InstantiatePrefab("Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Port_02.prefab", envRoot.transform, "HorizonHarborPort",
                new Vector3(-18.0f, 0.5f, 56.0f), Quaternion.Euler(0, 145, 0), Vector3.one * 1.15f);

            // Underwater Seafloor Boulders
            Vector3[] rockCoords =
            {
                new(6, -11.8f, -15), new(22, -11.8f, -8), new(18, -11.8f, 18),
                new(42, -11.8f, 6),  new(60, -11.8f, -24), new(68, -11.8f, 16)
            };
            for (int i = 0; i < rockCoords.Length; i++)
            {
                InstantiatePrefab("Assets/RPGPP_LT/Prefabs/Nature/Rocks/rpgpp_lt_rock_01.prefab", envRoot.transform, $"SeafloorRock_{i + 1:00}",
                    rockCoords[i], Quaternion.Euler(0, i * 63f, 0), Vector3.one * (2.4f + (i % 3) * 0.6f));
            }

            // 6. Core Systems
            var sysRoot = new GameObject("HarborSystems");

            var fieldGo = new GameObject("BarnacleClusterField");
            fieldGo.transform.SetParent(sysRoot.transform);
            var barnacleField = fieldGo.AddComponent<BarnacleClusterField>();
            var fSo = new SerializedObject(barnacleField);
            fSo.FindProperty("instancedMaterial").objectReferenceValue = barnacleMat;
            fSo.ApplyModifiedPropertiesWithoutUndo();

            var pickupGo = new GameObject("BarnaclePickupSystem");
            pickupGo.transform.SetParent(sysRoot.transform);
            var pickupSystem = pickupGo.AddComponent<BarnaclePickupSystem>();
            pickupSystem.SetWaterSplashClip(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Footsteps Pack Expanded/Loops/Water/Water05Jump.wav"));

            var econGo = new GameObject("HarborEconomyManager");
            econGo.transform.SetParent(sysRoot.transform);
            var economy = econGo.AddComponent<HarborEconomyManager>();
            economy.WireReferences(pickupSystem);

            var hqUpgrader = hqRoot.AddComponent<DockHqVisualUpgrader>();
            hqUpgrader.WireReferences(economy, lv2Objs.ToArray(), lv3Objs.ToArray(), lv4Objs.ToArray(), lv5Objs.ToArray());

            // 7. Player Rig & Cinemachine 3 Setup (Spawns on the sunlit Boatyard Pier facing the Dry-Docked Yacht!)
            var playerGo = new GameObject("PlayerRig");
            playerGo.transform.position = new Vector3(-4.2f, 2.0f, 1.5f);
            playerGo.transform.rotation = Quaternion.Euler(0, 48, 0);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.radius = 0.40f;
            cc.height = 1.75f;
            cc.stepOffset = 0.50f;
            cc.slopeLimit = 50f;

            var pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0, 0.58f, 0);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = pivotGo.transform.position;
            camGo.transform.rotation = pivotGo.transform.rotation;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 82f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.68f, 0.87f, 0.96f);
            camGo.AddComponent<AudioListener>();

            var urpCamType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamType != null && camGo.GetComponent(urpCamType) == null) camGo.AddComponent(urpCamType);

            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.85f);

            var cmPlayerGo = new GameObject("CM_PlayerCam");
            cmPlayerGo.transform.SetParent(pivotGo.transform, false);
            var cmPlayer = cmPlayerGo.AddComponent<CinemachineCamera>();
            cmPlayer.Priority = 10;
            cmPlayer.Lens.FieldOfView = 82f;
            cmPlayer.Lens.NearClipPlane = 0.08f;
            cmPlayer.Lens.FarClipPlane = 500f;

            var lookTargetGo = new GameObject("CutsceneLookTarget");
            lookTargetGo.transform.position = new Vector3(6.2f, 4.0f, 9.0f);

            var cmCutsceneGo = new GameObject("CM_HarborCutsceneCam");
            cmCutsceneGo.transform.position = new Vector3(-12f, 11f, -20f);
            var cmCutscene = cmCutsceneGo.AddComponent<CinemachineCamera>();
            cmCutscene.Priority = 5;
            cmCutscene.Lens.FieldOfView = 52f;
            cmCutscene.Lens.NearClipPlane = 0.2f;
            cmCutscene.Lens.FarClipPlane = 500f;
            cmCutscene.LookAt = lookTargetGo.transform;
            var composer = cmCutsceneGo.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.8f, 0.8f);

            // Tool Pivot with 4 Custom Low-Poly Scraping Tools (Tier 0: Rounded Putty Scraper '껌칼' -> Tier 3: Hydro-Jet!)
            var toolPivot = new GameObject("ToolVisualPivot");
            toolPivot.transform.SetParent(camGo.transform, false);
            toolPivot.transform.localPosition = new Vector3(0.30f, -0.24f, 0.54f);
            toolPivot.transform.localRotation = Quaternion.Euler(10f, -24f, 14f);

            GameObject puttyVis = ScraperMeshGenerator.CreateRoundedPuttyScraper(
                toolPivot.transform, toolWoodMat, toolSteelMat, toolBrassMat, bladeWidth: 0.21f, name: "Tier0_RoundedPuttyScraper");
            PersistChildBladeMesh(puttyVis, "Assets/Barnacle/Meshes/PuttyBlade_Small.asset");
            GameObject wideVis = ScraperMeshGenerator.CreateRoundedPuttyScraper(
                toolPivot.transform, toolWoodMat, toolSteelMat, toolBrassMat, bladeWidth: 0.34f, name: "Tier1_WideSteelScraper");
            PersistChildBladeMesh(wideVis, "Assets/Barnacle/Meshes/PuttyBlade_Wide.asset");
            GameObject vacuumVis = ScraperMeshGenerator.CreateVacuumTool(
                toolPivot.transform, toolBrassMat, toolSteelMat, droneMat);
            GameObject jetVis = ScraperMeshGenerator.CreateWaterJetTool(
                toolPivot.transform, toolBrassMat, toolSteelMat, droneMat);
            GameObject blastVis = ScraperMeshGenerator.CreateBlastCannonTool(
                toolPivot.transform, lifeRingRedMat, toolSteelMat, goldBeaconMat);

            GameObject[] tierVisuals = { puttyVis, wideVis, vacuumVis, jetVis, blastVis };
            for (int i = 0; i < tierVisuals.Length; i++) tierVisuals[i].SetActive(i == 0);

            var dockReturnPoint = new GameObject("DockReturnPoint");
            dockReturnPoint.transform.position = new Vector3(-4.2f, 2.0f, 1.5f);
            dockReturnPoint.transform.rotation = Quaternion.Euler(0, 48, 0);

            var playerCtrl = playerGo.AddComponent<HarborPlayerController>();
            var vitals = playerGo.AddComponent<HarborVitalsAndBag>();
            playerCtrl.WireReferences(pivotGo.transform, cam, pickupSystem, economy, vitals);
            vitals.WireReferences(playerCtrl, economy, pickupSystem, dockReturnPoint.transform);

            var toolCtrl = playerGo.AddComponent<HarborToolController>();
            toolCtrl.WireReferences(playerCtrl, barnacleField, pickupSystem, economy, toolPivot.transform, tierVisuals, null, vitals);

            // 8. KayKit Engineer Harbor Mechanic under Workshop Awning, Dock Ladders, Sell Chute & Brass Bell
            var merchantGo = new GameObject("HarborMechanic_MerchantNPC");
            merchantGo.transform.position = new Vector3(-8.8f, 1.05f, -2.5f);
            merchantGo.transform.rotation = Quaternion.Euler(0, 90, 0);
            InstantiatePrefab(
                "Assets/KayKit/Characters/KayKit - Adventurers (for Unity)/Prefabs/Characters/Engineer.prefab",
                merchantGo.transform, "EngineerVisual", new Vector3(0, 0.10f, 0), Quaternion.identity, Vector3.one * 0.78f);
            var merchantNpc = merchantGo.AddComponent<DockMerchantNpc>();
            merchantNpc.WireReferences(playerGo.transform, economy, merchantGo.transform);

            // 2 Yellow Dockside Climb Ladders ([E] climb straight onto dock from water!)
            var ladders = new List<DockLadderTrigger>();
            Vector3[] ladderCoords = { new(-3.85f, -0.35f, -11.5f), new(14.45f, -0.35f, 9.0f) };
            Vector3[] ladderExits = { new(-5.6f, 2.0f, -11.5f), new(12.6f, 2.0f, 9.0f) };
            for (int i = 0; i < ladderCoords.Length; i++)
            {
                var ladGo = new GameObject($"DockLadder_{i + 1:00}");
                ladGo.transform.position = ladderCoords[i];

                for (int r = -1; r <= 1; r += 2)
                {
                    var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.transform.SetParent(ladGo.transform, false);
                    rail.transform.localPosition = new Vector3(0f, -0.4f, r * 0.35f);
                    rail.transform.localScale = new Vector3(0.10f, 3.6f, 0.10f);
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                    rail.GetComponent<MeshRenderer>().sharedMaterial = ladderYellowMat;
                }
                for (int step = 0; step < 6; step++)
                {
                    var rung = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rung.transform.SetParent(ladGo.transform, false);
                    rung.transform.localPosition = new Vector3(0f, -1.6f + step * 0.52f, 0f);
                    rung.transform.localScale = new Vector3(0.08f, 0.08f, 0.70f);
                    Object.DestroyImmediate(rung.GetComponent<Collider>());
                    rung.GetComponent<MeshRenderer>().sharedMaterial = ladderYellowMat;
                }

                var topDest = new GameObject("TopExit");
                topDest.transform.SetParent(ladGo.transform, false);
                topDest.transform.position = ladderExits[i];
                topDest.transform.rotation = Quaternion.Euler(0, i == 0 ? 90 : -90, 0);

                var trig = ladGo.AddComponent<DockLadderTrigger>();
                trig.WireReferences(topDest.transform, playerCtrl, economy);
                ladders.Add(trig);
            }

            // Detailed Wooden Sell Chute Hopper (Zone 1) + Field Sell Buoys (Zones 2..5)
            DockSellHopper mainSellHopper = CreateDetailedDockSellHopper("MainDockSellHopper", new Vector3(-5.2f, 1.05f, -0.8f), 0, 5.5f,
                playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);

            DockSellHopper bay1Sell = CreateSellBuoy("Bay1_FieldSellBuoy", new Vector3(8.5f, 0.2f, 30.0f), 1, 7.0f, playerGo.transform, vitals, economy, pickupSystem, goldBeaconMat, whitePaintMat);
            DockSellHopper bay2Sell = CreateSellBuoy("Bay2_FieldSellBuoy", new Vector3(22.0f, 0.2f, -20.0f), 2, 8.0f, playerGo.transform, vitals, economy, pickupSystem, goldBeaconMat, whitePaintMat);
            DockSellHopper bay3Sell = CreateSellBuoy("Bay3_FieldSellBuoy", new Vector3(40.0f, 0.2f, 16.0f), 3, 8.5f, playerGo.transform, vitals, economy, pickupSystem, goldBeaconMat, whitePaintMat);
            DockSellHopper bay4Sell = CreateSellBuoy("Bay4_FieldSellBuoy", new Vector3(58.0f, 0.2f, -6.0f), 4, 10.0f, playerGo.transform, vitals, economy, pickupSystem, goldBeaconMat, whitePaintMat);

            // Detailed Brass Harbor Bell Stand on the Dock!
            var bellGo = new GameObject("DepartureApprovalBell");
            bellGo.transform.position = new Vector3(-5.2f, 1.05f, -7.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.SetParent(bellGo.transform, false);
                post.transform.localPosition = new Vector3(0, 0.95f, side * 0.45f);
                post.transform.localScale = new Vector3(0.18f, 1.9f, 0.18f);
                post.GetComponent<MeshRenderer>().sharedMaterial = pilingWoodMat;
            }
            var bellBeam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bellBeam.transform.SetParent(bellGo.transform, false);
            bellBeam.transform.localPosition = new Vector3(0, 1.95f, 0);
            bellBeam.transform.localScale = new Vector3(0.24f, 0.20f, 1.25f);
            bellBeam.GetComponent<MeshRenderer>().sharedMaterial = pilingWoodMat;

            var bellBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bellBeacon.name = "BrassShipBell";
            bellBeacon.transform.SetParent(bellGo.transform, false);
            bellBeacon.transform.localPosition = new Vector3(0, 1.56f, 0);
            bellBeacon.transform.localScale = new Vector3(0.42f, 0.26f, 0.42f);
            Object.DestroyImmediate(bellBeacon.GetComponent<Collider>());
            bellBeacon.GetComponent<MeshRenderer>().sharedMaterial = goldBeaconMat;

            // 9. Locked Buoy Gates for Zones 2..5
            GameObject gate1 = CreateBuoyBarrier("Bay1_LockedBuoyGate", new Vector3(12f, 0.1f, 22f), 22f, 0f, lockedBuoyMat);
            GameObject gate2 = CreateBuoyBarrier("Bay2_LockedBuoyGate", new Vector3(24f, 0.1f, -14f), 26f, 35f, lockedBuoyMat);
            GameObject gate3 = CreateBuoyBarrier("Bay3_LockedBuoyGate", new Vector3(38f, 0.1f, 14f), 28f, -25f, lockedBuoyMat);
            GameObject gate4 = CreateBuoyBarrier("Bay4_LockedBuoyGate", new Vector3(58f, 0.1f, -6f), 36f, 0f, lockedBuoyMat);

            // 10. Fixed 5-Zone Harbor Director (Edge-to-Edge Ultra-Dense Barnacle Carpets!)
            GameObject yachtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_ Yacht.prefab");
            GameObject cargoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_Cargo_ship_01.prefab");

            var bayConfigs = new[]
            {
                // ZONE 1 (HQ Lv.1): Dry-Docked Coastal Yacht on Boatyard Slipway Cradle
                // DockedPosition Y = 4.65 -> Keel bottom at Y = 2.15 (1.10m clear crouch space over Y=1.05 deck!)
                // 2,200 x 4-volcano fused cluster instances = ~8,800 visible barnacles blanketed shoulder-to-shoulder!
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 1 (Boatyard Dry-Dock)",
                    VesselName = "Coastal Yacht",
                    VisualKind = VesselVisualKind.PrefabWithUnderwaterHull,
                    ShipPrefab = yachtPrefab,
                    PrefabScale = 0.80f,
                    PrefabYOffset = 0.52f,
                    DockedPosition = new Vector3(6.2f, 4.65f, 9.0f),
                    HullHalfWidth = 2.35f,
                    HullDepth = 2.50f,
                    HullHalfLength = 7.0f,
                    VisualBarnacleCount = 2200,
                    CountWeightPerBarnacle = 1,
                    GoldPerBarnacle = 1,
                    BarnacleHp = 0.65f,
                    ScaleMin = 0.22f,
                    ScaleMax = 0.34f,
                    ClearBonusGold = 250,
                    FoghornPitch = 1.32f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = null,
                    BaySellHopper = mainSellHopper,
                    ExtraPillarTargets = bay0Pilings.ToArray(),
                    PillarBarnacleCount = 260
                },
                // ZONE 2 (HQ Lv.2): Harbor Freighter moored in north basin
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 2 (Freighter Basin)",
                    VesselName = "Harbor Freighter",
                    VisualKind = VesselVisualKind.PrefabWithUnderwaterHull,
                    ShipPrefab = cargoPrefab,
                    PrefabScale = 0.72f,
                    PrefabYOffset = 0.45f,
                    DockedPosition = new Vector3(18.0f, 0f, 38.0f),
                    HullHalfWidth = 4.85f,
                    HullDepth = 4.5f,
                    HullHalfLength = 16.0f,
                    VisualBarnacleCount = 2400,
                    CountWeightPerBarnacle = 10,
                    GoldPerBarnacle = 12,
                    BarnacleHp = 1.6f,
                    ScaleMin = 0.28f,
                    ScaleMax = 0.44f,
                    ClearBonusGold = 1500,
                    FoghornPitch = 0.96f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = gate1,
                    BaySellHopper = bay1Sell
                },
                // ZONE 3 (HQ Lv.3): Mega Container Ship + Steel Terminal Pilings
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 3 (Container Quay)",
                    VesselName = "Mega Container Ship",
                    VisualKind = VesselVisualKind.PrefabWithUnderwaterHull,
                    ShipPrefab = cargoPrefab,
                    PrefabScale = 1.05f,
                    PrefabYOffset = 0.60f,
                    DockedPosition = new Vector3(36.0f, 0f, -28.0f),
                    HullHalfWidth = 7.05f,
                    HullDepth = 5.8f,
                    HullHalfLength = 23.4f,
                    VisualBarnacleCount = 3000,
                    CountWeightPerBarnacle = 200,
                    GoldPerBarnacle = 150,
                    BarnacleHp = 3.0f,
                    ScaleMin = 0.34f,
                    ScaleMax = 0.54f,
                    ClearBonusGold = 18000,
                    FoghornPitch = 0.74f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = gate2,
                    BaySellHopper = bay2Sell,
                    ExtraPillarTargets = bay2Pilings.ToArray(),
                    PillarBarnacleCount = 360
                },
                // ZONE 4 (HQ Lv.4): Sunken Deep-Sea Submarine Wreck
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 4 (Deep-Sea Cove)",
                    VesselName = "Sunken Submarine",
                    VisualKind = VesselVisualKind.SunkenSubmarine,
                    ShipPrefab = null,
                    DockedPosition = new Vector3(52.0f, -5.0f, 22.0f),
                    HullHalfWidth = 3.8f,
                    HullDepth = 3.8f,
                    HullHalfLength = 18.0f,
                    VisualBarnacleCount = 2600,
                    CountWeightPerBarnacle = 10000,
                    GoldPerBarnacle = 2500,
                    BarnacleHp = 5.2f,
                    ScaleMin = 0.36f,
                    ScaleMax = 0.58f,
                    ClearBonusGold = 200000,
                    FoghornPitch = 0.60f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = gate3,
                    BaySellHopper = bay3Sell
                },
                // ZONE 5 (HQ Lv.5): Ancient Leviathan Giant Whale
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 5 (Outer Reef)",
                    VesselName = "Ancient Leviathan Whale",
                    VisualKind = VesselVisualKind.LeviathanWhale,
                    ShipPrefab = null,
                    DockedPosition = new Vector3(76.0f, -4.4f, -10.0f),
                    HullHalfWidth = 6.5f,
                    HullDepth = 6.0f,
                    HullHalfLength = 28.0f,
                    VisualBarnacleCount = 3200,
                    CountWeightPerBarnacle = 3333334,
                    GoldPerBarnacle = 50000,
                    BarnacleHp = 8.5f,
                    ScaleMin = 0.42f,
                    ScaleMax = 0.70f,
                    ClearBonusGold = 5000000,
                    FoghornPitch = 0.45f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = gate4,
                    BaySellHopper = bay4Sell
                }
            };

            var directorGo = new GameObject("HarborBayDirector");
            directorGo.transform.SetParent(sysRoot.transform);
            var bayDirector = directorGo.AddComponent<HarborBayDirector>();
            bayDirector.WireReferences(
                bayConfigs, hullRedMat, submarineMat, whaleMat,
                cmPlayer, cmCutscene, lookTargetGo.transform, dockReturnPoint.transform,
                barnacleField, pickupSystem, economy, playerCtrl, vitals);

            var departureBell = bellGo.AddComponent<DepartureBellInteractable>();
            departureBell.WireReferences(playerGo.transform, bayDirector, economy, bellBeacon.transform);

            var botGo = new GameObject("AutomationBotManager");
            botGo.transform.SetParent(sysRoot.transform);
            var botMgr = botGo.AddComponent<AutomationBotManager>();
            botMgr.WireReferences(barnacleField, pickupSystem, economy, bayDirector, cleanerBotMat, droneMat);

            var eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<EventSystem>();
            eventSysGo.AddComponent<InputSystemUIInputModule>();

            var hudGo = new GameObject("HarborHud");
            var hud = hudGo.AddComponent<HarborHud>();
            hud.WireReferences(barnacleField, pickupSystem, economy, vitals, toolCtrl, playerCtrl, bayDirector, merchantNpc, departureBell, ladders.ToArray(),
                new[] { mainSellHopper, bay1Sell, bay2Sell, bay3Sell, bay4Sell });

            EditorUtility.SetDirty(barnacleField);
            EditorUtility.SetDirty(pickupSystem);
            EditorUtility.SetDirty(economy);
            EditorUtility.SetDirty(hqUpgrader);
            EditorUtility.SetDirty(playerCtrl);
            EditorUtility.SetDirty(vitals);
            EditorUtility.SetDirty(toolCtrl);
            EditorUtility.SetDirty(merchantNpc);
            EditorUtility.SetDirty(departureBell);
            EditorUtility.SetDirty(bayDirector);
            EditorUtility.SetDirty(botMgr);
            EditorUtility.SetDirty(hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return ScenePath;
        }

        private static DockSellHopper CreateDetailedDockSellHopper(
            string name, Vector3 pos, int bayIdx, float radius,
            Transform player, HarborVitalsAndBag vitals, HarborEconomyManager econ, BarnaclePickupSystem pickup,
            Material woodMat, Material steelMat, Material beaconMat)
        {
            var go = new GameObject(name);
            go.transform.position = pos;

            // Sturdy wooden collection bin + steel weighing chute + brass rim beacon
            var baseBin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBin.name = "WoodenBin";
            baseBin.transform.SetParent(go.transform, false);
            baseBin.transform.localPosition = new Vector3(0, 0.45f, 0);
            baseBin.transform.localScale = new Vector3(1.55f, 0.90f, 1.55f);
            baseBin.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            var funnel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            funnel.name = "MetalChute";
            funnel.transform.SetParent(go.transform, false);
            funnel.transform.localPosition = new Vector3(0, 0.98f, 0);
            funnel.transform.localScale = new Vector3(1.25f, 0.16f, 1.25f);
            Object.DestroyImmediate(funnel.GetComponent<Collider>());
            funnel.GetComponent<MeshRenderer>().sharedMaterial = steelMat;

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "SellBeaconRim";
            beacon.transform.SetParent(go.transform, false);
            beacon.transform.localPosition = new Vector3(0, 1.20f, 0);
            beacon.transform.localScale = new Vector3(0.88f, 0.08f, 0.88f);
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            var recv = new GameObject("SuctionReceiver");
            recv.transform.SetParent(go.transform, false);
            recv.transform.localPosition = new Vector3(0, 1.15f, 0);

            var hopper = go.AddComponent<DockSellHopper>();
            hopper.WireReferences(bayIdx, radius, player, vitals, econ, pickup, beacon.transform, recv.transform);
            EditorUtility.SetDirty(hopper);
            return hopper;
        }

        private static DockSellHopper CreateSellBuoy(
            string name, Vector3 pos, int bayIdx, float radius,
            Transform player, HarborVitalsAndBag vitals, HarborEconomyManager econ, BarnaclePickupSystem pickup,
            Material beaconMat, Material whiteMat)
        {
            var go = new GameObject(name);
            go.transform.position = pos;

            var floatRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floatRing.transform.SetParent(go.transform, false);
            floatRing.transform.localPosition = new Vector3(0, 0.10f, 0);
            floatRing.transform.localScale = new Vector3(1.6f, 0.26f, 1.6f);
            Object.DestroyImmediate(floatRing.GetComponent<Collider>());
            floatRing.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "SellBeacon";
            beacon.transform.SetParent(go.transform, false);
            beacon.transform.localPosition = new Vector3(0, 1.35f, 0);
            beacon.transform.localScale = Vector3.one * 0.72f;
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            var recv = new GameObject("SuctionReceiver");
            recv.transform.SetParent(go.transform, false);
            recv.transform.localPosition = new Vector3(0, 0.95f, 0);

            var hopper = go.AddComponent<DockSellHopper>();
            hopper.WireReferences(bayIdx, radius, player, vitals, econ, pickup, beacon.transform, recv.transform);
            EditorUtility.SetDirty(hopper);
            return hopper;
        }

        private static GameObject CreateBuoyBarrier(string name, Vector3 center, float width, float yaw, Material mat)
        {
            var root = new GameObject(name);
            root.transform.position = center;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);

            int buoys = 5;
            for (int i = 0; i < buoys; i++)
            {
                float t = (i / (float)(buoys - 1)) - 0.5f;
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                b.transform.SetParent(root.transform, false);
                b.transform.localPosition = new Vector3(0f, 0.2f, t * width);
                b.transform.localScale = Vector3.one * 1.15f;
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.transform.SetParent(root.transform, false);
            line.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            line.transform.localScale = new Vector3(0.22f, 0.22f, width);
            Object.DestroyImmediate(line.GetComponent<Collider>());
            line.GetComponent<MeshRenderer>().sharedMaterial = mat;

            return root;
        }

        private static GameObject InstantiatePrefab(string path, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[HarborMainSceneBuilder] Missing prefab: {path}");
                return null;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            inst.transform.localScale = scale;
            return inst;
        }

        private static void AddIfNotNull(List<GameObject> list, GameObject go) { if (go != null) list.Add(go); }

        private static Material CreateMat(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateMetallicMat(string name, Color color, float metallic, float smoothness)
        {
            Material mat = CreateMat(name, color, smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMat(string name, Color color, Color emission)
        {
            Material mat = CreateMat(name, color, 0.55f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateShaderMat(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) return null;
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentMat(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateBarnacleInstancedMat(string name)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Barnacle/ProductionInstancedURP");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.shader = shader;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void PersistChildBladeMesh(GameObject scraperRoot, string assetPath)
        {
            Transform bladeTf = scraperRoot != null ? scraperRoot.transform.Find("RoundedMetalBlade") : null;
            if (bladeTf == null) return;
            var mf = bladeTf.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mf.sharedMesh, assetPath);
            mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int idx = folder.LastIndexOf('/');
            AssetDatabase.CreateFolder(folder.Substring(0, idx), folder.Substring(idx + 1));
        }
    }
}
