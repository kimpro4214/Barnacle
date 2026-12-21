using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Barnacle.Prototypes.Step1.Editor
{
    /// <summary>
    /// Builds and saves the Harbor Cleaning Bay Main Prototype scene:
    /// - Walkable Wooden Harbor Dock + Swim-Up Ramp + Dock Shack (rpgpp_lt_shed_wood_01) + Merchant NPC (KayKit Barbarian)
    /// - Dockside Auto-Suction Sell Hopper & Underwater Beacon
    /// - HarborShipDirector with Cinemachine 3 Sail-In / Sail-Out Cutscenes:
    ///   Contract #1: Coastal Yacht (200 barnacles, Bare Hands start!)
    ///   Contract #2: Harbor Freighter (2,000 barnacles, giant hull!)
    ///   Contract #3: Mega Container Ship (8,000 barnacles, ~50m colossal hull!)
    /// </summary>
    public static class HarborPrototypeBuilder
    {
        public const string ScenePath = "Assets/Prototypes/Step1_BarnacleCore/Harbor_MainPrototype.unity";
        private const string MaterialsFolder = "Assets/Prototypes/Step1_BarnacleCore/Materials";

        [MenuItem("Barnacle/Prototypes/Build Harbor Cleaning Bay Main Scene")]
        public static string BuildHarborScene()
        {
            EnsureFolder("Assets/Prototypes");
            EnsureFolder("Assets/Prototypes/Step1_BarnacleCore");
            EnsureFolder(MaterialsFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & Sky
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.96f, 0.87f);
            dirLight.intensity = 1.5f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.74f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.48f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.24f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.66f, 0.86f, 0.94f);
            RenderSettings.fogDensity = 0.0028f;

            // 2. Stylized Low-Poly Materials
            Material sandMat = CreateOrUpdateUrpMaterial("M_SeabedSand", new Color(0.76f, 0.68f, 0.48f), 0.12f);
            Material dockWoodMat = CreateOrUpdateUrpMaterial("M_PierWoodDeck", new Color(0.62f, 0.39f, 0.20f), 0.16f);
            Material dockPilingMat = CreateOrUpdateUrpMaterial("M_PierWoodPillar", new Color(0.42f, 0.26f, 0.15f), 0.14f);
            Material hullRedMat = CreateOrUpdateUrpMaterial("M_ShipHullAntiFoulingRed", new Color(0.76f, 0.20f, 0.16f), 0.22f);
            Material gloveMat = CreateOrUpdateUrpMaterial("M_DiverGlove", new Color(0.18f, 0.72f, 0.74f), 0.35f);
            Material waterMat = CreateOrUpdateTransparentMaterial("M_WaterSurface", new Color(0.12f, 0.76f, 0.82f, 0.44f), 0.85f);
            Material beaconMat = CreateOrUpdateEmissiveMaterial("M_BargeBeaconGold", new Color(1.0f, 0.82f, 0.24f), new Color(1.0f, 0.76f, 0.18f) * 1.8f);
            Material beamMat = CreateOrUpdateTransparentMaterial("M_BargeBeaconBeam", new Color(0.24f, 0.96f, 0.84f, 0.20f), 0.1f);
            Material barnacleMat = CreateOrUpdateBarnacleInstancedMaterial("M_BarnacleInstanced");

            // 3. Environment & Ocean
            var envRoot = new GameObject("HarborEnvironment");

            var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            seabed.name = "Seabed";
            seabed.transform.SetParent(envRoot.transform);
            seabed.transform.position = new Vector3(10f, -12f, 0f);
            seabed.transform.localScale = new Vector3(36f, 1f, 36f);
            seabed.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

            var waterSurface = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterSurface.name = "WaterSurface";
            waterSurface.transform.SetParent(envRoot.transform);
            waterSurface.transform.position = new Vector3(10f, 0f, 0f);
            waterSurface.transform.localScale = new Vector3(45f, 1f, 45f);
            Object.DestroyImmediate(waterSurface.GetComponent<Collider>());
            waterSurface.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            var waterUnderside = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterUnderside.name = "WaterSurfaceUnderside";
            waterUnderside.transform.SetParent(envRoot.transform);
            waterUnderside.transform.position = new Vector3(10f, -0.02f, 0f);
            waterUnderside.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
            waterUnderside.transform.localScale = new Vector3(45f, 1f, 45f);
            Object.DestroyImmediate(waterUnderside.GetComponent<Collider>());
            waterUnderside.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            // 4. Walkable Wooden Harbor Dock + Swim-Up Ramp
            var dockRoot = new GameObject("WalkableHarborDock");
            dockRoot.transform.SetParent(envRoot.transform);

            // Main Dock Deck: top surface at Y = 1.35, X from -16 to -4, Z from -18 to +18
            var mainDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mainDeck.name = "HarborDockDeck";
            mainDeck.transform.SetParent(dockRoot.transform);
            mainDeck.transform.position = new Vector3(-10f, 1.15f, 0f);
            mainDeck.transform.localScale = new Vector3(12f, 0.40f, 36f);
            mainDeck.GetComponent<MeshRenderer>().sharedMaterial = dockWoodMat;

            // Support Pilings beneath the dock
            for (int z = -16; z <= 16; z += 8)
            {
                for (int x = -15; x <= -5; x += 5)
                {
                    var piling = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    piling.name = $"DockPiling_{x}_{z}";
                    piling.transform.SetParent(dockRoot.transform);
                    piling.transform.position = new Vector3(x, -5.5f, z);
                    piling.transform.localScale = new Vector3(0.75f, 6.6f, 0.75f);
                    piling.GetComponent<MeshRenderer>().sharedMaterial = dockPilingMat;
                }
            }

            // Gentle Swim-Up Wooden Ramp (from Y = -1.6 in water up to Y = +1.35 on dock!)
            var swimRamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swimRamp.name = "SwimUpDockRamp";
            swimRamp.transform.SetParent(dockRoot.transform);
            swimRamp.transform.position = new Vector3(-1.35f, -0.25f, -5.0f);
            swimRamp.transform.rotation = Quaternion.Euler(0f, 0f, 25f);
            swimRamp.transform.localScale = new Vector3(6.6f, 0.30f, 4.6f);
            swimRamp.GetComponent<MeshRenderer>().sharedMaterial = dockWoodMat;

            // 5. Harbor Buildings, Dock Shack, Props & Merchant NPC (Owned Low-Poly URP Assets!)
            var propsRoot = new GameObject("HarborProps");
            propsRoot.transform.SetParent(envRoot.transform);

            // Background Harbor Port Building behind the dock
            InstantiateAssetPrefab(
                "Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Port_02.prefab",
                propsRoot.transform,
                "HarborPortBuilding",
                new Vector3(-24f, 1.2f, 14f),
                Quaternion.Euler(0f, 90f, 0f),
                Vector3.one * 1.25f);

            // Wooden Dock Shack on the walkable dock
            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab",
                propsRoot.transform,
                "DockMerchantShack",
                new Vector3(-12.2f, 1.35f, -3.5f),
                Quaternion.Euler(0f, 90f, 0f),
                Vector3.one * 1.15f);

            // Dock barrels & crates framing the shack and sell hopper
            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab",
                propsRoot.transform,
                "DockBarrel_01",
                new Vector3(-10.2f, 1.35f, -0.5f),
                Quaternion.Euler(0f, 18f, 0f),
                Vector3.one * 1.05f);

            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab",
                propsRoot.transform,
                "DockCrate_01",
                new Vector3(-5.2f, 1.35f, 0.2f),
                Quaternion.Euler(0f, -15f, 0f),
                Vector3.one * 1.15f);

            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab",
                propsRoot.transform,
                "DockBarrel_02",
                new Vector3(-5.4f, 1.35f, -9.2f),
                Quaternion.Euler(0f, 45f, 0f),
                Vector3.one * 1.0f);

            // Seafloor low-poly rocks in the harbor bay
            Vector3[] rockCoords =
            {
                new( 4.0f, -11.8f, -12.0f),
                new(16.0f, -11.8f, -16.0f),
                new(22.0f, -11.8f,   6.0f),
                new( 5.0f, -11.8f,  15.0f),
                new(14.0f, -11.8f,  20.0f),
                new(25.0f, -11.8f,  -8.0f),
            };
            float[] rockScales = { 2.6f, 3.2f, 2.8f, 2.2f, 3.4f, 2.5f };
            for (int i = 0; i < rockCoords.Length; i++)
            {
                InstantiateAssetPrefab(
                    "Assets/RPGPP_LT/Prefabs/Nature/Rocks/rpgpp_lt_rock_01.prefab",
                    propsRoot.transform,
                    $"SeafloorRock_{i + 1:00}",
                    rockCoords[i],
                    Quaternion.Euler(0f, i * 61f, 0f),
                    Vector3.one * rockScales[i]);
            }

            // Dock Merchant NPC standing right outside the Dock Shack!
            var merchantRoot = new GameObject("DockMerchantNPC");
            merchantRoot.transform.position = new Vector3(-8.8f, 1.35f, -3.5f);
            merchantRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject merchantModel = InstantiateAssetPrefab(
                "Assets/KayKit/Characters/KayKit - Adventurers (for Unity)/Prefabs/Characters/Barbarian.prefab",
                merchantRoot.transform,
                "MerchantVisual",
                new Vector3(0f, 0.12f, 0f),
                Quaternion.identity,
                Vector3.one * 0.78f);

            if (merchantModel == null)
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fallback.transform.SetParent(merchantRoot.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            }

            // 6. Dockside Sell Hopper & Glowing Beacon (beside the ramp!)
            var sellZoneGo = new GameObject("DockSellHopperZone");
            sellZoneGo.transform.position = new Vector3(-5.0f, 1.35f, -1.2f);

            var beaconVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beaconVisual.name = "SellHopperBeacon";
            beaconVisual.transform.SetParent(sellZoneGo.transform, false);
            beaconVisual.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            beaconVisual.transform.localScale = new Vector3(1.0f, 0.18f, 1.0f);
            Object.DestroyImmediate(beaconVisual.GetComponent<Collider>());
            beaconVisual.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            // Subtle underwater guide beam near the ramp so divers spot the exit & sell hopper instantly
            var underwaterBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            underwaterBeam.name = "RampUnderwaterGuideBeam";
            underwaterBeam.transform.SetParent(sellZoneGo.transform, false);
            underwaterBeam.transform.localPosition = new Vector3(4.2f, -4.5f, -3.8f);
            underwaterBeam.transform.localScale = new Vector3(2.2f, 4.5f, 2.2f);
            Object.DestroyImmediate(underwaterBeam.GetComponent<Collider>());
            underwaterBeam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;

            var receiverPoint = new GameObject("HopperSuctionPoint");
            receiverPoint.transform.SetParent(sellZoneGo.transform, false);
            receiverPoint.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            var dockReturnPoint = new GameObject("DockReturnVantagePoint");
            dockReturnPoint.transform.SetParent(sellZoneGo.transform, false);
            dockReturnPoint.transform.position = new Vector3(-6.2f, 2.35f, -5.2f);
            dockReturnPoint.transform.rotation = Quaternion.Euler(0f, 75f, 0f);

            // 7. Core Gameplay Systems
            var systemsRoot = new GameObject("HarborSystems");

            var fieldGo = new GameObject("BarnacleField");
            fieldGo.transform.SetParent(systemsRoot.transform);
            var barnacleField = fieldGo.AddComponent<BarnacleField>();
            var fieldSo = new SerializedObject(barnacleField);
            fieldSo.FindProperty("instancedMaterial").objectReferenceValue = barnacleMat;
            fieldSo.ApplyModifiedPropertiesWithoutUndo();

            var feedbackGo = new GameObject("BarnaclePopFeedback");
            feedbackGo.transform.SetParent(systemsRoot.transform);
            var popFeedback = feedbackGo.AddComponent<BarnaclePopFeedback>();
            AudioClip waterClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Footsteps Pack Expanded/Loops/Water/Water05Jump.wav");
            popFeedback.SetWaterSplashClip(waterClip);

            var shopGo = new GameObject("UpgradeShopManager");
            shopGo.transform.SetParent(systemsRoot.transform);
            var shopManager = shopGo.AddComponent<UpgradeShopManager>();
            shopManager.WireReferences(popFeedback);

            // 8. 1st-Person Player Rig (starts standing on the Wooden Harbor Dock watching Ship #1 arrive!)
            var playerGo = new GameObject("PlayerRig");
            playerGo.transform.position = new Vector3(-6.5f, 2.35f, -5.8f);
            playerGo.transform.rotation = Quaternion.Euler(0f, 72f, 0f);

            var charCtrl = playerGo.AddComponent<CharacterController>();
            charCtrl.radius = 0.42f;
            charCtrl.height = 1.75f;
            charCtrl.stepOffset = 0.45f;
            charCtrl.slopeLimit = 50f;
            charCtrl.center = Vector3.zero;

            var pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.60f, 0f);

            // Main Camera with CinemachineBrain (1.0s EaseInOut blend between 1st-person & Ship Cutscene!)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = pivotGo.transform.position;
            camGo.transform.rotation = pivotGo.transform.rotation;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 320f;
            cam.fieldOfView = 85f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.86f, 0.94f);
            camGo.AddComponent<AudioListener>();

            var urpCamDataType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamDataType != null && camGo.GetComponent(urpCamDataType) == null)
            {
                camGo.AddComponent(urpCamDataType);
            }

            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.0f);

            // Cinemachine Virtual Camera 1: 1st-Person Player Camera (child of CameraPivot for zero-latency FPS!)
            var cmPlayerGo = new GameObject("CM_PlayerCam");
            cmPlayerGo.transform.SetParent(pivotGo.transform, false);
            cmPlayerGo.transform.localPosition = Vector3.zero;
            cmPlayerGo.transform.localRotation = Quaternion.identity;
            var cmPlayer = cmPlayerGo.AddComponent<CinemachineCamera>();
            cmPlayer.Priority = 10;
            cmPlayer.Lens.FieldOfView = 85f;
            cmPlayer.Lens.NearClipPlane = 0.08f;
            cmPlayer.Lens.FarClipPlane = 320f;

            // Cinemachine Virtual Camera 2: Wide Harbor Sail-In / Sail-Out Cutscene Camera!
            var cutsceneLookGo = new GameObject("CutsceneShipLookTarget");
            cutsceneLookGo.transform.position = new Vector3(8.5f, 2.5f, 0f);

            var cmCutsceneGo = new GameObject("CM_HarborCutsceneCam");
            cmCutsceneGo.transform.position = new Vector3(-13.5f, 10.8f, -21.0f);
            cmCutsceneGo.transform.rotation = Quaternion.LookRotation((cutsceneLookGo.transform.position - cmCutsceneGo.transform.position).normalized);
            var cmCutscene = cmCutsceneGo.AddComponent<CinemachineCamera>();
            cmCutscene.Priority = 5;
            cmCutscene.Lens.FieldOfView = 52f;
            cmCutscene.Lens.NearClipPlane = 0.2f;
            cmCutscene.Lens.FarClipPlane = 380f;
            cmCutscene.LookAt = cutsceneLookGo.transform;
            var rotComposer = cmCutsceneGo.AddComponent<CinemachineRotationComposer>();
            rotComposer.Damping = new Vector2(0.8f, 0.8f);

            // 1st-Person Tool Pivot attached to Main Camera so it's hidden cleanly during cutscenes
            var toolPivot = new GameObject("ToolVisualPivot");
            toolPivot.transform.SetParent(camGo.transform, false);
            toolPivot.transform.localPosition = new Vector3(0.36f, -0.28f, 0.56f);
            toolPivot.transform.localRotation = Quaternion.Euler(66f, -16f, 10f);

            // Tier 0: Stylized Low-Poly Bare Diving Hand visual
            var handVisual = new GameObject("Tier0_BareHandVisual");
            handVisual.transform.SetParent(toolPivot.transform, false);
            var palm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            palm.name = "GlovePalm";
            palm.transform.SetParent(handVisual.transform, false);
            palm.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            palm.transform.localScale = new Vector3(0.14f, 0.22f, 0.07f);
            Object.DestroyImmediate(palm.GetComponent<Collider>());
            palm.GetComponent<MeshRenderer>().sharedMaterial = gloveMat;

            var thumb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            thumb.name = "GloveThumb";
            thumb.transform.SetParent(handVisual.transform, false);
            thumb.transform.localPosition = new Vector3(-0.08f, 0.02f, 0.02f);
            thumb.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            thumb.transform.localScale = new Vector3(0.055f, 0.11f, 0.055f);
            Object.DestroyImmediate(thumb.GetComponent<Collider>());
            thumb.GetComponent<MeshRenderer>().sharedMaterial = gloveMat;

            // Tier 1+: Imported KayKit Dagger styled as Low-Poly Scraper
            GameObject bladeVisual = InstantiateAssetPrefab(
                "Assets/KayKit/Characters/KayKit - Adventurers (for Unity)/Prefabs/Accessories/dagger.prefab",
                toolPivot.transform,
                "Tier1_ScraperBladeVisual",
                Vector3.zero,
                Quaternion.identity,
                new Vector3(0.75f, 0.75f, 0.75f));

            if (bladeVisual != null)
            {
                foreach (Collider col in bladeVisual.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(col);
                }
                bladeVisual.SetActive(false); // Start at Tier 0 Bare Hands!
            }

            // Wire Player & Vitals & Scraper
            var playerController = playerGo.AddComponent<UnderwaterPlayerController>();
            playerController.WireReferences(pivotGo.transform, cam, popFeedback, shopManager);

            var vitalsAndBag = playerGo.AddComponent<DiverVitalsAndBag>();
            vitalsAndBag.WireReferences(playerController, shopManager, popFeedback, dockReturnPoint.transform);

            var scraperTool = playerGo.AddComponent<ScraperToolController>();
            scraperTool.WireReferences(playerController, barnacleField, popFeedback, toolPivot.transform, shopManager, vitalsAndBag, handVisual, bladeVisual);

            popFeedback.SetCollector(playerGo.transform);

            var dockSellZone = sellZoneGo.AddComponent<BargeSellZone>();
            dockSellZone.WireReferences(
                playerGo.transform,
                vitalsAndBag,
                shopManager,
                popFeedback,
                beaconVisual.transform,
                receiverPoint.transform);

            var merchantNpc = merchantRoot.AddComponent<MerchantNpcInteractable>();
            merchantNpc.WireReferences(playerGo.transform, shopManager, merchantRoot.transform);

            // 9. Harbor Ship Director (Contract #1 Yacht 200 -> #2 Freighter 2,000 -> #3 Mega Cargo Ship 8,000!)
            GameObject yachtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_ Yacht.prefab");
            GameObject cargoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_Cargo_ship_01.prefab");

            var shipContracts = new[]
            {
                new HarborShipDirector.ShipContractSpec
                {
                    ShipName = "Coastal Yacht",
                    ShipPrefab = yachtPrefab,
                    PrefabScale = 0.80f,
                    PrefabYOffset = 0.52f,
                    DockedPosition = new Vector3(8.5f, 0f, 0f),
                    HullHalfWidth = 2.35f,
                    HullDepth = 2.85f,
                    HullHalfLength = 7.2f,
                    BarnacleCount = 200,
                    BarnacleHp = 1.0f,
                    BarnacleGold = 1,
                    BarnacleScaleBoost = 1.15f,
                    ClearBonusGold = 120,
                    FoghornPitch = 1.32f
                },
                new HarborShipDirector.ShipContractSpec
                {
                    ShipName = "Harbor Freighter",
                    ShipPrefab = cargoPrefab,
                    PrefabScale = 0.72f,
                    PrefabYOffset = 0.45f,
                    DockedPosition = new Vector3(12.2f, 0f, 0f),
                    HullHalfWidth = 4.85f,
                    HullDepth = 4.6f,
                    HullHalfLength = 16.2f,
                    BarnacleCount = 2000,
                    BarnacleHp = 1.45f,
                    BarnacleGold = 2,
                    BarnacleScaleBoost = 1.25f,
                    ClearBonusGold = 850,
                    FoghornPitch = 0.96f
                },
                new HarborShipDirector.ShipContractSpec
                {
                    ShipName = "Mega Container Ship",
                    ShipPrefab = cargoPrefab,
                    PrefabScale = 1.05f,
                    PrefabYOffset = 0.60f,
                    DockedPosition = new Vector3(15.2f, 0f, 0f),
                    HullHalfWidth = 7.05f,
                    HullDepth = 5.9f,
                    HullHalfLength = 23.6f,
                    BarnacleCount = 8000,
                    BarnacleHp = 2.2f,
                    BarnacleGold = 4,
                    BarnacleScaleBoost = 1.38f,
                    ClearBonusGold = 3500,
                    FoghornPitch = 0.72f
                }
            };

            var directorGo = new GameObject("HarborShipDirector");
            directorGo.transform.SetParent(systemsRoot.transform);
            var shipDirector = directorGo.AddComponent<HarborShipDirector>();
            shipDirector.WireReferences(
                shipContracts,
                hullRedMat,
                cmPlayer,
                cmCutscene,
                cutsceneLookGo.transform,
                barnacleField,
                popFeedback,
                shopManager,
                playerController,
                dockReturnPoint.transform);

            var hudGo = new GameObject("PrototypeHud");
            var hud = hudGo.AddComponent<PrototypeHud>();
            hud.WireReferences(barnacleField, scraperTool, popFeedback, vitalsAndBag, shopManager, dockSellZone, shipDirector, merchantNpc);

            EditorUtility.SetDirty(barnacleField);
            EditorUtility.SetDirty(popFeedback);
            EditorUtility.SetDirty(shopManager);
            EditorUtility.SetDirty(playerController);
            EditorUtility.SetDirty(vitalsAndBag);
            EditorUtility.SetDirty(scraperTool);
            EditorUtility.SetDirty(dockSellZone);
            EditorUtility.SetDirty(merchantNpc);
            EditorUtility.SetDirty(shipDirector);
            EditorUtility.SetDirty(hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return ScenePath;
        }

        private static GameObject InstantiateAssetPrefab(
            string assetPath,
            Transform parent,
            string instanceName,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[HarborPrototypeBuilder] Prefab not found at '{assetPath}', skipping.");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = instanceName;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = scale;
            return instance;
        }

        private static Material CreateOrUpdateUrpMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateEmissiveMaterial(string name, Color color, Color emission)
        {
            Material mat = CreateOrUpdateUrpMaterial(name, color, 0.55f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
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

        private static Material CreateOrUpdateBarnacleInstancedMaterial(string name)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Barnacle/LowPolyInstancedURP");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int idx = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, idx);
            string child = folderPath.Substring(idx + 1);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
