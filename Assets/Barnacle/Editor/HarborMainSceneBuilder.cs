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
    /// Builds the MASSIVE 100% Land 5-Zone Coastal Dry-Dock Shipyard scene (`Assets/Barnacle/Scenes/Harbor_Main.unity`):
    /// - Zone 1 (Z=-18..24): South Boatyard Slipway — Coastal Yacht (~2,200 barnacles)
    /// - Zone 2 (Z=25..78): Twin Trawler Dry-Dock Terrace — 2 Fishing Trawlers + Pilings (~14,000 barnacles)
    /// - Zone 3 (Z=79..148): Cargo Freighter Dry-Dock + 3-Story Scaffolding (~85,000 barnacles)
    /// - Zone 4 (Z=149..208): Covered Steel Submarine Hangar + 2-Tier Catwalks (~240,000 barnacles)
    /// - Zone 5 (Z=209..308): GRAND 4-DECK MEGA CRUISE LINER PLAZA (~500,000 barnacles -> Total ~841,000+!)
    /// - 100% Solid Collisions, Instant [E] Sell Bins in every Zone, 100%-Clear Physical Gates, Jump Pads!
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

            // 1. Stylized Maritime Sunlit Skybox & Lighting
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
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.80f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.56f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.30f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.89f, 0.94f);
            RenderSettings.fogDensity = 0.0012f;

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
            Material cruiseNavyMat = CreateMetallicMat("M_CruiseNavyGlass", new Color(0.10f, 0.18f, 0.30f), 0.20f, 0.82f);
            Material cliffRockMat = CreateMat("M_CoastalCliffRock", new Color(0.56f, 0.53f, 0.48f), 0.10f);
            Material grassMat = CreateMat("M_CoastalGrass", new Color(0.36f, 0.64f, 0.32f), 0.12f);
            Material concreteMat = CreateMat("M_HarborConcrete", new Color(0.66f, 0.65f, 0.62f), 0.14f);
            Material cloudWhiteMat = CreateEmissiveMat("M_CloudWhite", new Color(0.98f, 0.98f, 0.97f), new Color(0.35f, 0.35f, 0.38f));
            Material lanternGlowMat = CreateEmissiveMat("M_LanternGlow", new Color(1.0f, 0.92f, 0.62f), new Color(1.0f, 0.80f, 0.35f) * 2.2f);
            Material greenBeaconMat = CreateEmissiveMat("M_BeaconGreen", new Color(0.24f, 0.92f, 0.46f), new Color(0.20f, 0.90f, 0.42f) * 1.6f);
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
            Material barnacleMat = CreateBarnacleInstancedMat("M_BarnacleProductionInstanced");

            // 3. Expansive Scenic Ocean Backdrop bordering the East side of the 330m Shipyard
            var envRoot = new GameObject("MegaShipyardEnvironment");

            var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            seabed.name = "HarborSeabed";
            seabed.transform.SetParent(envRoot.transform);
            seabed.transform.position = new Vector3(45f, -12f, 150f);
            seabed.transform.localScale = new Vector3(90f, 1f, 95f);
            seabed.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

            var waterTop = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterTop.name = "WaterSurface";
            waterTop.transform.SetParent(envRoot.transform);
            waterTop.transform.position = new Vector3(55f, -0.35f, 150f);
            waterTop.transform.localScale = new Vector3(110f, 1f, 110f);
            Object.DestroyImmediate(waterTop.GetComponent<Collider>());
            waterTop.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            // 4. Build the 330m 100% Walkable Land 5-Zone Shipyard Complex + 4-Deck Cruise Scaffolding!
            var dockRoot = new GameObject("MegaShipyard_5Zones");
            dockRoot.transform.SetParent(envRoot.transform);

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
            var hooks = HarborEnvironmentBuilder.BuildMegaShipyardComplex(envRoot.transform, dockRoot.transform, envPalette);

            // 5. Cozy Zone 1 Workshop Shack
            var hqRoot = new GameObject("DockHQ_Buildings");
            hqRoot.transform.SetParent(envRoot.transform);
            InstantiatePrefab("Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab", hqRoot.transform, "HQ_Lv1_WoodShack",
                new Vector3(-12.5f, 1.05f, -2.5f), Quaternion.Euler(0, 90, 0), Vector3.one * 1.15f, addCollider: true);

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

            // 7. Player Rig & Cinemachine 3 Setup (Spawns on Zone 1 Wooden Pier facing the Coastal Yacht!)
            var playerGo = new GameObject("PlayerRig");
            playerGo.transform.position = new Vector3(-4.2f, 2.0f, 1.5f);
            playerGo.transform.rotation = Quaternion.Euler(0, 48, 0);

            var cc = playerGo.AddComponent<CharacterController>();
            cc.radius = 0.40f;
            cc.height = 1.75f;
            cc.stepOffset = 0.55f;
            cc.slopeLimit = 52f;

            var pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0, 0.58f, 0);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = pivotGo.transform.position;
            camGo.transform.rotation = pivotGo.transform.rotation;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 650f;
            cam.fieldOfView = 82f;
            cam.clearFlags = CameraClearFlags.Skybox;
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
            cmPlayer.Lens.FarClipPlane = 650f;

            var lookTargetGo = new GameObject("CutsceneLookTarget");
            lookTargetGo.transform.position = new Vector3(6.2f, 4.0f, 9.0f);

            var cmCutsceneGo = new GameObject("CM_HarborCutsceneCam");
            cmCutsceneGo.transform.position = new Vector3(-12f, 11f, -20f);
            var cmCutscene = cmCutsceneGo.AddComponent<CinemachineCamera>();
            cmCutscene.Priority = 5;
            cmCutscene.Lens.FieldOfView = 52f;
            cmCutscene.Lens.NearClipPlane = 0.2f;
            cmCutscene.Lens.FarClipPlane = 650f;
            cmCutscene.LookAt = lookTargetGo.transform;
            var composer = cmCutsceneGo.AddComponent<CinemachineRotationComposer>();
            composer.Damping = new Vector2(0.8f, 0.8f);

            // 5 Custom Low-Poly Shipyard Tools (Putty -> Wide -> Vacuum -> HydroJet -> Blast Cannon!)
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

            // Wire Jump Pads built on Zone 3, Zone 4 & Zone 5 scaffolding towers!
            if (hooks.JumpPadPositions != null)
            {
                for (int i = 0; i < hooks.JumpPadPositions.Length; i++)
                {
                    var jpGo = new GameObject($"ShipyardJumpPad_{i + 1:00}");
                    jpGo.transform.SetParent(sysRoot.transform);
                    jpGo.transform.position = hooks.JumpPadPositions[i];
                    var jp = jpGo.AddComponent<ShipyardJumpPad>();
                    jp.WireReferences(15.0f, playerGo.transform, playerCtrl, pickupSystem);
                    EditorUtility.SetDirty(jp);
                }
            }

            // 8. KayKit Engineer Mechanic + 5 Instant [E] Sell Bins (one per Zone!) + Harbor Bell
            var merchantGo = new GameObject("HarborMechanic_MerchantNPC");
            merchantGo.transform.position = new Vector3(-8.8f, 1.05f, -2.5f);
            merchantGo.transform.rotation = Quaternion.Euler(0, 90, 0);
            InstantiatePrefab(
                "Assets/KayKit/Characters/KayKit - Adventurers (for Unity)/Prefabs/Characters/Engineer.prefab",
                merchantGo.transform, "EngineerVisual", new Vector3(0, 0.10f, 0), Quaternion.identity, Vector3.one * 0.78f, addCollider: false);
            var merchantNpc = merchantGo.AddComponent<DockMerchantNpc>();
            merchantNpc.WireReferences(playerGo.transform, economy, merchantGo.transform);

            // Instant [E] Sell Bin in EVERY Dry-Dock Zone!
            DockSellHopper z1Sell = CreateDetailedDockSellHopper("Zone1_SellBin", new Vector3(-4.8f, 1.05f, -1.2f), 0, 5.0f, playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);
            DockSellHopper z2Sell = CreateDetailedDockSellHopper("Zone2_SellBin", new Vector3(5.0f, 1.05f, 30.5f), 1, 5.2f, playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);
            DockSellHopper z3Sell = CreateDetailedDockSellHopper("Zone3_SellBin", new Vector3(5.0f, 1.05f, 85.0f), 2, 5.5f, playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);
            DockSellHopper z4Sell = CreateDetailedDockSellHopper("Zone4_SellBin", new Vector3(5.0f, 1.05f, 155.0f), 3, 5.5f, playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);
            DockSellHopper z5Sell = CreateDetailedDockSellHopper("Zone5_SellBin", new Vector3(5.0f, 1.05f, 216.0f), 4, 6.0f, playerGo.transform, vitals, economy, pickupSystem, pilingWoodMat, steelPilingMat, goldBeaconMat);

            // Brass Harbor Bell Stand on Zone 1 Pier (for respawning richer tiers on any cleared zone)
            var bellGo = new GameObject("DepartureApprovalBell");
            bellGo.transform.position = new Vector3(-5.2f, 1.05f, -8.0f);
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

            // 9. 5-Zone Land Shipyard Configurations (~841,000+ Total Barnacles to Grand Ending!)
            GameObject yachtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_ Yacht.prefab");
            GameObject cargoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_Cargo_ship_01.prefab");

            var bayConfigs = new[]
            {
                // ZONE 1: Boatyard Slipway — Coastal Yacht (~2,200 barnacles)
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 1 (Boatyard Slipway)",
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
                    BaySellHopper = z1Sell
                },
                // ZONE 2: Twin Trawler Dry-Dock Terrace — TWO Fishing Trawlers + Dry-Dock Pilings (~14,000 barnacles!)
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 2 (Twin Trawler Yard)",
                    VesselName = "Twin Fishing Trawlers",
                    VisualKind = VesselVisualKind.PrefabWithUnderwaterHull,
                    ShipPrefab = yachtPrefab,
                    PrefabScale = 1.05f,
                    PrefabYOffset = 0.65f,
                    DockedPosition = new Vector3(-5.0f, 5.05f, 52.0f),
                    HullHalfWidth = 2.95f,
                    HullDepth = 2.85f,
                    HullHalfLength = 8.4f,
                    VisualBarnacleCount = 2600,
                    CountWeightPerBarnacle = 5,
                    GoldPerBarnacle = 6,
                    BarnacleHp = 1.35f,
                    ScaleMin = 0.25f,
                    ScaleMax = 0.38f,
                    ClearBonusGold = 1500,
                    FoghornPitch = 1.08f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = hooks.Gate1,
                    BaySellHopper = z2Sell,
                    ExtraPillarTargets = hooks.Zone2Pilings,
                    PillarBarnacleCount = 260,
                    ExtraVesselOffsets = new[] { new Vector3(20.0f, 0f, 0f) } // Second Trawler on East Cradle (X = +15.0)!
                },
                // ZONE 3: Giant Cargo Freighter Dry-Dock + 3-Story Scaffolding (~85,000 barnacles!)
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 3 (Freighter Dry-Dock)",
                    VesselName = "Cargo Freighter",
                    VisualKind = VesselVisualKind.PrefabWithUnderwaterHull,
                    ShipPrefab = cargoPrefab,
                    PrefabScale = 0.78f,
                    PrefabYOffset = 0.50f,
                    DockedPosition = new Vector3(5.0f, 6.95f, 114.0f),
                    HullHalfWidth = 5.05f,
                    HullDepth = 4.60f,
                    HullHalfLength = 16.5f,
                    VisualBarnacleCount = 2800,
                    CountWeightPerBarnacle = 30,
                    GoldPerBarnacle = 35,
                    BarnacleHp = 2.6f,
                    ScaleMin = 0.32f,
                    ScaleMax = 0.48f,
                    ClearBonusGold = 14000,
                    FoghornPitch = 0.84f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = hooks.Gate2,
                    BaySellHopper = z3Sell
                },
                // ZONE 4: Covered Steel Submarine Maintenance Hangar (~240,000 barnacles!)
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 4 (Submarine Hangar)",
                    VesselName = "Deep-Sea Submarine",
                    VisualKind = VesselVisualKind.SunkenSubmarine,
                    ShipPrefab = null,
                    DockedPosition = new Vector3(5.0f, 5.85f, 179.0f),
                    HullHalfWidth = 3.65f,
                    HullDepth = 3.65f,
                    HullHalfLength = 18.0f,
                    VisualBarnacleCount = 2800,
                    CountWeightPerBarnacle = 85,
                    GoldPerBarnacle = 120,
                    BarnacleHp = 4.8f,
                    ScaleMin = 0.34f,
                    ScaleMax = 0.52f,
                    ClearBonusGold = 95000,
                    FoghornPitch = 0.65f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = hooks.Gate3,
                    BaySellHopper = z4Sell
                },
                // ZONE 5 (GRAND FINALE!!): 4-Deck Mega Cruise Liner Terminal (~500,000 barnacles!)
                new HarborBayDirector.BayConfig
                {
                    BayName = "Zone 5 (Grand Cruise Terminal)",
                    VesselName = "Mega Cruise Liner",
                    VisualKind = VesselVisualKind.MegaCruiseLiner,
                    ShipPrefab = null,
                    DockedPosition = new Vector3(5.0f, 12.20f, 258.0f),
                    HullHalfWidth = 8.6f,
                    HullDepth = 9.8f,
                    HullHalfLength = 32.0f,
                    VisualBarnacleCount = 3400,
                    CountWeightPerBarnacle = 150,
                    GoldPerBarnacle = 450,
                    BarnacleHp = 8.2f,
                    ScaleMin = 0.44f,
                    ScaleMax = 0.68f,
                    ClearBonusGold = 1000000,
                    FoghornPitch = 0.48f,
                    CanSailInAndOut = false,
                    LockedBuoyBarrier = hooks.Gate4,
                    BaySellHopper = z5Sell
                }
            };

            var directorGo = new GameObject("HarborBayDirector");
            directorGo.transform.SetParent(sysRoot.transform);
            var bayDirector = directorGo.AddComponent<HarborBayDirector>();
            bayDirector.WireReferences(
                bayConfigs, hullRedMat, submarineMat, whaleMat,
                cmPlayer, cmCutscene, lookTargetGo.transform, dockReturnPoint.transform,
                barnacleField, pickupSystem, economy, playerCtrl, vitals,
                whitePaintMat, cruiseNavyMat, ladderYellowMat);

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
            hud.WireReferences(barnacleField, pickupSystem, economy, vitals, toolCtrl, playerCtrl, bayDirector, merchantNpc, departureBell,
                System.Array.Empty<DockLadderTrigger>(),
                new[] { z1Sell, z2Sell, z3Sell, z4Sell, z5Sell });

            EditorUtility.SetDirty(barnacleField);
            EditorUtility.SetDirty(pickupSystem);
            EditorUtility.SetDirty(economy);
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

            var baseBin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseBin.name = "WoodenBin";
            baseBin.transform.SetParent(go.transform, false);
            baseBin.transform.localPosition = new Vector3(0, 0.45f, 0);
            baseBin.transform.localScale = new Vector3(1.65f, 0.90f, 1.65f);
            baseBin.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            var funnel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            funnel.name = "MetalChute";
            funnel.transform.SetParent(go.transform, false);
            funnel.transform.localPosition = new Vector3(0, 0.98f, 0);
            funnel.transform.localScale = new Vector3(1.30f, 0.16f, 1.30f);
            Object.DestroyImmediate(funnel.GetComponent<Collider>());
            funnel.GetComponent<MeshRenderer>().sharedMaterial = steelMat;

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "SellBeaconRim";
            beacon.transform.SetParent(go.transform, false);
            beacon.transform.localPosition = new Vector3(0, 1.24f, 0);
            beacon.transform.localScale = new Vector3(0.92f, 0.08f, 0.92f);
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            var recv = new GameObject("SuctionReceiver");
            recv.transform.SetParent(go.transform, false);
            recv.transform.localPosition = new Vector3(0, 1.18f, 0);

            var hopper = go.AddComponent<DockSellHopper>();
            hopper.WireReferences(bayIdx, radius, player, vitals, econ, pickup, beacon.transform, recv.transform);
            EditorUtility.SetDirty(hopper);
            return hopper;
        }

        private static GameObject InstantiatePrefab(string path, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, bool addCollider)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            inst.transform.localScale = scale;
            if (addCollider && inst.GetComponentInChildren<Collider>() == null)
            {
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh != null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }
            return inst;
        }

        private static Material CreateMat(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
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
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentMat(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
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
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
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
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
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
