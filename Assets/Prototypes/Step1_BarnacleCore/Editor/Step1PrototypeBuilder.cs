using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Barnacle.Prototypes.Step1.Editor
{
    /// <summary>
    /// Builds and saves the Zone 1 Low-Poly Underwater Pier Prototype scene (Step 1 + Step 2 Core Loop)
    /// using the user's imported Unity Asset Store URP low-poly prefabs + GPU-instanced barnacle field
    /// + Barge Auto-Suction Sell Zone + Upgrade Shop Terminal.
    /// </summary>
    public static class Step1PrototypeBuilder
    {
        public const string ScenePath = "Assets/Prototypes/Step1_BarnacleCore/Step1_PierPrototype.unity";
        private const string MaterialsFolder = "Assets/Prototypes/Step1_BarnacleCore/Materials";

        [MenuItem("Barnacle/Prototypes/Build Zone 1 Pier Prototype Scene (Step 2)")]
        public static string BuildScene()
        {
            EnsureFolder("Assets/Prototypes");
            EnsureFolder("Assets/Prototypes/Step1_BarnacleCore");
            EnsureFolder(MaterialsFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & Sky
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.96f, 0.86f);
            dirLight.intensity = 1.45f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.44f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.22f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.06f, 0.34f, 0.42f);
            RenderSettings.fogDensity = 0.026f;

            // 2. Materials (Stylized Low-Poly URP Palette)
            Material sandMat = CreateOrUpdateUrpMaterial("M_SeabedSand", new Color(0.76f, 0.68f, 0.48f), 0.12f);
            Material woodPillarMat = CreateOrUpdateUrpMaterial("M_PierWoodPillar", new Color(0.76f, 0.44f, 0.20f), 0.18f);
            Material woodDeckMat = CreateOrUpdateUrpMaterial("M_PierWoodDeck", new Color(0.64f, 0.37f, 0.18f), 0.20f);
            Material waterMat = CreateOrUpdateTransparentMaterial("M_WaterSurface", new Color(0.12f, 0.76f, 0.82f, 0.44f), 0.85f);
            Material beaconMat = CreateOrUpdateEmissiveMaterial("M_BargeBeaconGold", new Color(1.0f, 0.82f, 0.24f), new Color(1.0f, 0.76f, 0.18f) * 1.8f);
            Material beamMat = CreateOrUpdateTransparentMaterial("M_BargeBeaconBeam", new Color(0.24f, 0.96f, 0.84f, 0.22f), 0.1f);
            Material barnacleMat = CreateOrUpdateBarnacleInstancedMaterial("M_BarnacleInstanced");

            // 3. Environment Root
            var envRoot = new GameObject("Environment");

            var seabed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            seabed.name = "Seabed";
            seabed.transform.SetParent(envRoot.transform);
            seabed.transform.position = new Vector3(0f, -10f, 0f);
            seabed.transform.localScale = new Vector3(22f, 1f, 22f);
            seabed.GetComponent<MeshRenderer>().sharedMaterial = sandMat;

            var waterSurface = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterSurface.name = "WaterSurface";
            waterSurface.transform.SetParent(envRoot.transform);
            waterSurface.transform.position = new Vector3(0f, 0f, 0f);
            waterSurface.transform.localScale = new Vector3(28f, 1f, 28f);
            Object.DestroyImmediate(waterSurface.GetComponent<Collider>());
            waterSurface.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            var waterUnderside = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterUnderside.name = "WaterSurfaceUnderside";
            waterUnderside.transform.SetParent(envRoot.transform);
            waterUnderside.transform.position = new Vector3(0f, -0.02f, 0f);
            waterUnderside.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
            waterUnderside.transform.localScale = new Vector3(28f, 1f, 28f);
            Object.DestroyImmediate(waterUnderside.GetComponent<Collider>());
            waterUnderside.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            // 4. Zone 1: Old Wooden Pier (6 Barnacle-Covered Pillars + Deck)
            var pierRoot = new GameObject("Zone1_WoodenPier");
            pierRoot.transform.SetParent(envRoot.transform);

            Vector3[] pillarCoords =
            {
                new(-3.2f, -3.75f, 4.5f),
                new( 3.2f, -3.75f, 4.5f),
                new(-3.2f, -3.75f, 10.5f),
                new( 3.2f, -3.75f, 10.5f),
                new(-3.2f, -3.75f, 16.5f),
                new( 3.2f, -3.75f, 16.5f),
            };

            var pillarTransforms = new List<Transform>(pillarCoords.Length);
            for (int i = 0; i < pillarCoords.Length; i++)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = $"PierPillar_{i + 1:00}";
                pillar.transform.SetParent(pierRoot.transform);
                pillar.transform.position = pillarCoords[i];
                pillar.transform.localScale = new Vector3(1.44f, 6.25f, 1.44f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = woodPillarMat;
                pillarTransforms.Add(pillar.transform);
            }

            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "PierDeck";
            deck.transform.SetParent(pierRoot.transform);
            deck.transform.position = new Vector3(0f, 2.35f, 11.2f);
            deck.transform.localScale = new Vector3(8.4f, 0.45f, 16.5f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = woodDeckMat;

            for (int row = 0; row < 3; row++)
            {
                float z = 4.5f + row * 6.0f;
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.name = $"PierCrossbeam_{row + 1:00}";
                beam.transform.SetParent(pierRoot.transform);
                beam.transform.position = new Vector3(0f, -1.6f, z);
                beam.transform.localScale = new Vector3(6.4f, 0.35f, 0.35f);
                beam.GetComponent<MeshRenderer>().sharedMaterial = woodDeckMat;
            }

            // 5. Place Imported Owned Low-Poly URP Asset Store Prefabs
            var propsRoot = new GameObject("AssetStore_LowPolyProps");
            propsRoot.transform.SetParent(envRoot.transform);

            InstantiateAssetPrefab(
                "Assets/JC_LP_MegaCity/Prefabs/Buildings/SM_Buildings_Port_02.prefab",
                propsRoot.transform,
                "HarborPort_Background",
                new Vector3(0f, 0.2f, 34f),
                Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * 1.15f);

            // Work Boat / Barge positioned right beside the pier entrance for fast dive-sell loops
            InstantiateAssetPrefab(
                "Assets/JC_LP_MegaCity/Prefabs/Vehicles/SM_Vehicles_ Yacht.prefab",
                propsRoot.transform,
                "WorkBoat_Barge",
                new Vector3(-9.2f, -0.35f, 1.2f),
                Quaternion.Euler(0f, 38f, 0f),
                Vector3.one * 1.05f);

            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_barrel_01.prefab",
                propsRoot.transform,
                "PierBarrel_01",
                new Vector3(-2.6f, 2.58f, 5.2f),
                Quaternion.Euler(0f, 20f, 0f),
                Vector3.one * 1.1f);

            InstantiateAssetPrefab(
                "Assets/RPGPP_LT/Prefabs/Props/Containers/rpgpp_lt_crate_01.prefab",
                propsRoot.transform,
                "PierCrate_01",
                new Vector3(2.4f, 2.58f, 6.0f),
                Quaternion.Euler(0f, -18f, 0f),
                Vector3.one * 1.1f);

            Vector3[] rockPositions =
            {
                new(-7.5f, -9.8f, 7.0f),
                new( 8.0f, -9.8f, 5.5f),
                new(-6.0f, -9.8f, 15.5f),
                new( 7.2f, -9.8f, 14.0f),
                new( 0.5f, -9.8f, 13.0f),
                new(-2.0f, -9.8f, 0.5f),
            };
            float[] rockScales = { 2.4f, 1.8f, 2.8f, 2.1f, 1.6f, 1.9f };
            for (int i = 0; i < rockPositions.Length; i++)
            {
                InstantiateAssetPrefab(
                    "Assets/RPGPP_LT/Prefabs/Nature/Rocks/rpgpp_lt_rock_01.prefab",
                    propsRoot.transform,
                    $"SeafloorRock_{i + 1:00}",
                    rockPositions[i],
                    Quaternion.Euler(0f, i * 67f, 0f),
                    Vector3.one * rockScales[i]);
            }

            // 6. Barge Auto-Suction Sell Buoy & Underwater Beacon Beam (Step 2)
            var sellZoneGo = new GameObject("BargeSellZone");
            sellZoneGo.transform.position = new Vector3(-6.4f, -0.35f, 1.8f);

            var beaconVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beaconVisual.name = "SellBuoyBeacon";
            beaconVisual.transform.SetParent(sellZoneGo.transform, false);
            beaconVisual.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            beaconVisual.transform.localScale = new Vector3(1.1f, 0.22f, 1.1f);
            Object.DestroyImmediate(beaconVisual.GetComponent<Collider>());
            beaconVisual.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            var underwaterBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            underwaterBeam.name = "UnderwaterBeaconBeam";
            underwaterBeam.transform.SetParent(sellZoneGo.transform, false);
            underwaterBeam.transform.localPosition = new Vector3(0f, -3.5f, 0f);
            underwaterBeam.transform.localScale = new Vector3(2.8f, 4.0f, 2.8f);
            Object.DestroyImmediate(underwaterBeam.GetComponent<Collider>());
            underwaterBeam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;

            var receiverPoint = new GameObject("SuctionReceiverPoint");
            receiverPoint.transform.SetParent(sellZoneGo.transform, false);
            receiverPoint.transform.localPosition = new Vector3(-1.4f, 0.9f, -0.4f);

            var bargeReturnPoint = new GameObject("BargeReturnPoint");
            bargeReturnPoint.transform.SetParent(sellZoneGo.transform, false);
            bargeReturnPoint.transform.localPosition = new Vector3(1.6f, 0.55f, 0.4f);
            bargeReturnPoint.transform.rotation = Quaternion.Euler(0f, 65f, 0f);

            // 7. Gameplay Systems (GPU-Instanced Barnacle Field + Feedback + Shop + Vitals)
            var systemsRoot = new GameObject("BarnacleSystems");

            var fieldGo = new GameObject("BarnacleField");
            fieldGo.transform.SetParent(systemsRoot.transform);
            var barnacleField = fieldGo.AddComponent<BarnacleField>();
            var fieldSo = new SerializedObject(barnacleField);
            fieldSo.FindProperty("instancedMaterial").objectReferenceValue = barnacleMat;
            fieldSo.FindProperty("targetBarnacleCount").intValue = 5000;
            fieldSo.ApplyModifiedPropertiesWithoutUndo();
            barnacleField.SetPillars(pillarTransforms.ToArray());

            var feedbackGo = new GameObject("BarnaclePopFeedback");
            feedbackGo.transform.SetParent(systemsRoot.transform);
            var popFeedback = feedbackGo.AddComponent<BarnaclePopFeedback>();
            AudioClip waterClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Footsteps Pack Expanded/Loops/Water/Water05Jump.wav");
            popFeedback.SetWaterSplashClip(waterClip);

            var shopGo = new GameObject("UpgradeShopManager");
            shopGo.transform.SetParent(systemsRoot.transform);
            var shopManager = shopGo.AddComponent<UpgradeShopManager>();
            shopManager.WireReferences(popFeedback);

            // 8. 1st-Person Underwater Player Rig (spawns underwater directly facing Pillar 1)
            var playerGo = new GameObject("PlayerRig");
            playerGo.transform.position = new Vector3(-3.2f, -2.8f, 0.2f);
            playerGo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

            var charCtrl = playerGo.AddComponent<CharacterController>();
            charCtrl.radius = 0.45f;
            charCtrl.height = 1.6f;
            charCtrl.center = Vector3.zero;

            var pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivotGo.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 260f;
            cam.fieldOfView = 85f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.34f, 0.42f);
            camGo.AddComponent<AudioListener>();

            var urpCamDataType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamDataType != null && camGo.GetComponent(urpCamDataType) == null)
            {
                camGo.AddComponent(urpCamDataType);
            }

            var toolPivot = new GameObject("ToolVisualPivot");
            toolPivot.transform.SetParent(camGo.transform, false);
            toolPivot.transform.localPosition = new Vector3(0.36f, -0.28f, 0.58f);
            toolPivot.transform.localRotation = Quaternion.Euler(68f, -18f, 12f);

            GameObject scraperModel = InstantiateAssetPrefab(
                "Assets/KayKit/Characters/KayKit - Adventurers (for Unity)/Prefabs/Accessories/dagger.prefab",
                toolPivot.transform,
                "Tier1_ScraperVisual",
                Vector3.zero,
                Quaternion.identity,
                new Vector3(0.75f, 0.75f, 0.75f));

            if (scraperModel != null)
            {
                foreach (Collider col in scraperModel.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(col);
                }
            }

            var playerController = playerGo.AddComponent<UnderwaterPlayerController>();
            playerController.WireReferences(pivotGo.transform, cam, popFeedback, shopManager);

            var vitalsAndBag = playerGo.AddComponent<DiverVitalsAndBag>();
            vitalsAndBag.WireReferences(playerController, shopManager, popFeedback, bargeReturnPoint.transform);

            var scraperTool = playerGo.AddComponent<ScraperToolController>();
            scraperTool.WireReferences(playerController, barnacleField, popFeedback, toolPivot.transform, shopManager, vitalsAndBag);

            popFeedback.SetCollector(playerGo.transform);

            var bargeSellZone = sellZoneGo.AddComponent<BargeSellZone>();
            bargeSellZone.WireReferences(
                playerGo.transform,
                vitalsAndBag,
                shopManager,
                popFeedback,
                beaconVisual.transform,
                receiverPoint.transform);

            var hudGo = new GameObject("PrototypeHud");
            var hud = hudGo.AddComponent<PrototypeHud>();
            hud.WireReferences(barnacleField, scraperTool, popFeedback, vitalsAndBag, shopManager, bargeSellZone);

            // Mark all wired components dirty so Unity serializes every field cleanly
            EditorUtility.SetDirty(barnacleField);
            EditorUtility.SetDirty(popFeedback);
            EditorUtility.SetDirty(shopManager);
            EditorUtility.SetDirty(playerController);
            EditorUtility.SetDirty(vitalsAndBag);
            EditorUtility.SetDirty(scraperTool);
            EditorUtility.SetDirty(bargeSellZone);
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
                Debug.LogWarning($"[Step1PrototypeBuilder] Prefab not found at '{assetPath}', skipping.");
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
