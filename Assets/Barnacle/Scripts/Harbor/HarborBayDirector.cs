using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    public enum VesselVisualKind
    {
        PrefabWithUnderwaterHull = 0,
        SunkenSubmarine = 1,
        ModeledWhale = 2,
        MegaCruiseLiner = 3
    }

    /// <summary>
    /// Fixed Handcrafted Coastal Boatyard & 5-Zone Harbor Director:
    /// - All 5 Zones exist permanently in believable, grounded physical locations on one handcrafted map:
    ///   Zone 1 (Dry-Dock Slipway Boatyard): Starter Coastal Yacht hoisted on timber cradles + Pier Pilings
    ///   Zone 2 (Timber Pier & Trawler Basin): Moored Harbor Freighter alongside wooden walkways
    ///   Zone 3 (Industrial Container Quay): Mega Container Ship + Steel Terminal Pilings
    ///   Zone 4 (Deep-Sea Cove): Sunken Submarine wreck resting on the seafloor
    ///   Zone 5 (Outer Reef Sanctuary): Ancient Leviathan Giant Whale
    /// - NO unrealistic ships sliding out of water onto wooden docks!
    /// - Cinemachine is used for grounded Zone-Unlock landmark reveal pans when HQ upgrades open a new bay.
    /// - When a Zone reaches 100% clean, ringing the [E] Tide Bell claims the Clear Bonus & triggers a richer new barnacle bloom!
    /// </summary>
    public class HarborBayDirector : MonoBehaviour
    {
        [Serializable]
        public struct BayConfig
        {
            public string BayName;
            public string VesselName;
            public VesselVisualKind VisualKind;
            public GameObject ShipPrefab;
            public float PrefabScale;
            public float PrefabYOffset;
            public Vector3 DockedPosition;
            public float HullHalfWidth;
            public float HullDepth;
            public float HullHalfLength;
            public int VisualBarnacleCount;
            public int CrustLayers;
            public double CountWeightPerBarnacle;
            public double GoldPerBarnacle;
            public float BarnacleHp;
            public float ScaleMin;
            public float ScaleMax;
            public double ClearBonusGold;
            public float FoghornPitch;
            public bool CanSailInAndOut;
            public GameObject LockedBuoyBarrier;
            public DockSellHopper BaySellHopper;
            public Transform[] ExtraPillarTargets;
            public int PillarBarnacleCount;
            public Vector3[] ExtraVesselOffsets; // e.g., Twin Trawlers side-by-side in Zone 2!
        }

        [Header("5 Fixed Harbor Map Zones")]
        [SerializeField] private BayConfig[] bays;

        [Header("Materials")]
        [SerializeField] private Material hullRedMaterial;
        [SerializeField] private Material submarineMaterial;
        [SerializeField] private Material whaleMaterial;
        [SerializeField] private Material cruiseWhiteMaterial;
        [SerializeField] private Material cruiseNavyMaterial;
        [SerializeField] private Material cruiseGoldMaterial;

        [Header("Cinemachine Zone Reveal Camera")]
        [SerializeField] private CinemachineCamera playerCinemachineCam;
        [SerializeField] private CinemachineCamera cutsceneCinemachineCam;
        [SerializeField] private Transform cutsceneLookTarget;
        [SerializeField] private Transform dockSafeVantage;

        [Header("References")]
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;

        private EastHarbor _east;
        public bool CanSellEast => _east != null && _east.CanSell;
        public string WorkSite => _east?.Label;
        public int WorkSiteRemaining => _east?.LocalRemaining ?? -1;

        private GameObject[] _activeVessels;
        private MeshFilter[] _vesselMeshFilters;
        private SkinnedMeshRenderer[] _vesselSkinnedRenderers;
        private MeshFilter[][] _extraVesselMeshFilters;
        private bool[] _vesselSkipTopCap;
        private int[] _vesselHostIds;
        private int[][] _extraHostIds;
        private int[] _pillarHostIds;
        private int[] _bayCycleCounts;
        private bool[] _clearedBannerShown;

        private bool _isCutscenePlaying;
        private bool _skipRequested;

        public int BayCount => bays != null ? bays.Length : 0;
        public bool IsCutsceneActive => _isCutscenePlaying;
        public string CutsceneHeadline { get; private set; }
        public string CutsceneSubtitle { get; private set; }
        public int FocusedBayIndex { get; private set; }

        public void WireReferences(
            BayConfig[] bayConfigs,
            Material hullRed,
            Material subMat,
            Material leviathanMat,
            CinemachineCamera playerCam,
            CinemachineCamera cutsceneCam,
            Transform lookTarget,
            Transform dockVantage,
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            HarborPlayerController player,
            HarborVitalsAndBag vitals,
            Material cruiseWhite = null,
            Material cruiseNavy = null,
            Material cruiseGold = null)
        {
            bays = bayConfigs;
            hullRedMaterial = hullRed;
            submarineMaterial = subMat;
            whaleMaterial = leviathanMat;
            cruiseWhiteMaterial = cruiseWhite;
            cruiseNavyMaterial = cruiseNavy;
            cruiseGoldMaterial = cruiseGold;
            playerCinemachineCam = playerCam;
            cutsceneCinemachineCam = cutsceneCam;
            cutsceneLookTarget = lookTarget;
            dockSafeVantage = dockVantage;
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            playerController = player;
            vitalsAndBag = vitals;
        }

        private void Start()
        {
            if (bays == null || bays.Length == 0) return;

            _activeVessels = new GameObject[bays.Length];
            _vesselMeshFilters = new MeshFilter[bays.Length];
            _vesselSkinnedRenderers = new SkinnedMeshRenderer[bays.Length];
            _extraVesselMeshFilters = new MeshFilter[bays.Length][];
            _vesselSkipTopCap = new bool[bays.Length];
            _vesselHostIds = new int[bays.Length];
            _extraHostIds = new int[bays.Length][];
            _pillarHostIds = new int[bays.Length];
            _bayCycleCounts = new int[bays.Length];
            _clearedBannerShown = new bool[bays.Length];

            // Spawn all 5 handcrafted Harbor Zones permanently in place from frame 1 (zero weird sliding boats!)
            for (int i = 0; i < bays.Length; i++)
            {
                _bayCycleCounts[i] = 1;
                SpawnStaticZoneVessel(i);
                PopulateZoneBarnacles(i);
            }

            _east = new EastHarbor(transform, bays, _activeVessels, _vesselMeshFilters, barnacleField);
            UpdateBuoyBarriers();
            if (economy != null) economy.OnZoneClearedAndNextUnlocked += HandleZoneUnlocked;

            if (vitalsAndBag != null)
            {
                vitalsAndBag.ShowBanner("LMB Scrape · RMB Gather · [Ctrl/C] Crouch · [E] Sell · [Tab] Workshop", 5.5f);
            }
        }

        private void OnDestroy()
        {
            _east?.Dispose();
            if (economy != null) economy.OnZoneClearedAndNextUnlocked -= HandleZoneUnlocked;
        }

        private void HandleZoneUnlocked(int newlyUnlockedZone)
        {
            UpdateBuoyBarriers();
            if (newlyUnlockedZone >= 0 && newlyUnlockedZone < bays.Length)
            {
                StartCoroutine(PlayZoneUnlockReveal(newlyUnlockedZone));
            }
            else if (newlyUnlockedZone >= bays.Length)
            {
                StartCoroutine(PlayGrandEndingCelebration());
            }
        }

        private void UpdateBuoyBarriers()
        {
            int maxUnlocked = economy != null ? economy.MaxUnlockedBayIndex : 0;
            for (int i = 0; i < bays.Length; i++)
            {
                if (bays[i].LockedBuoyBarrier != null)
                {
                    bays[i].LockedBuoyBarrier.SetActive(i > maxUnlocked);
                }
            }
        }

        public string GetBayDisplayName(int bayIndex) =>
            bays != null && bayIndex >= 0 && bayIndex < bays.Length ? bays[bayIndex].BayName : $"Zone {bayIndex + 1}";

        public string GetBayVesselName(int bayIndex)
        {
            if (bays == null || bayIndex < 0 || bayIndex >= bays.Length) return "";
            int cycle = _bayCycleCounts != null ? _bayCycleCounts[bayIndex] : 1;
            return cycle > 1 ? $"{bays[bayIndex].VesselName} (Tier {cycle})" : bays[bayIndex].VesselName;
        }

        public Vector3 GetBayCenter(int bayIndex) =>
            bays != null && bayIndex >= 0 && bayIndex < bays.Length ? bays[bayIndex].DockedPosition : Vector3.zero;

        public Vector3 GetBaySellReceiver(int bayIndex)
        {
            if (bays != null && bayIndex >= 0 && bayIndex < bays.Length && bays[bayIndex].BaySellHopper != null)
            {
                return bays[bayIndex].BaySellHopper.ReceiverPosition;
            }
            return bays != null && bays.Length > 0 && bays[0].BaySellHopper != null
                ? bays[0].BaySellHopper.ReceiverPosition
                : Vector3.zero;
        }

        public bool TryGetClearedBayReadyForDeparture(out int bayIndex, out string vesselName)
        {
            bayIndex = -1;
            vesselName = null;
            if (barnacleField == null || bays == null) return false;

            int maxUnlocked = economy != null ? economy.MaxUnlockedBayIndex : 0;
            for (int i = 0; i <= maxUnlocked && i < bays.Length; i++)
            {
                var st = barnacleField.GetBayStats(i);
                if (st.IsCleared)
                {
                    bayIndex = i;
                    vesselName = GetBayVesselName(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Claims the 100% Clear Bonus & triggers a richer new Barnacle Tide Bloom on the static map!
        /// </summary>
        public void TriggerManualDepartureOfClearedBay()
        {
            if (_isCutscenePlaying) return;
            if (TryGetClearedBayReadyForDeparture(out int bayIdx, out _))
            {
                RefreshZoneBarnacleTide(bayIdx);
            }
        }

        private void RefreshZoneBarnacleTide(int bayIndex)
        {
            BayConfig cfg = bays[bayIndex];
            int cycle = _bayCycleCounts[bayIndex];
            double bonus = Math.Round(cfg.ClearBonusGold * Math.Pow(1.45, cycle - 1));
            if (economy != null) economy.AddGold(bonus);

            if (pickupSystem != null)
            {
                pickupSystem.PlayContractComplete();
                pickupSystem.PlayShipFoghorn(cfg.FoghornPitch);
            }

            if (barnacleField != null)
            {
                if (_vesselHostIds[bayIndex] > 0) barnacleField.RemoveHost(_vesselHostIds[bayIndex]);
                if (_pillarHostIds[bayIndex] > 0) barnacleField.RemoveHost(_pillarHostIds[bayIndex]);
                if (_extraHostIds[bayIndex] != null)
                {
                    for (int k = 0; k < _extraHostIds[bayIndex].Length; k++)
                        if (_extraHostIds[bayIndex][k] > 0) barnacleField.RemoveHost(_extraHostIds[bayIndex][k]);
                }
            }

            _bayCycleCounts[bayIndex]++;
            _clearedBannerShown[bayIndex] = false;
            PopulateZoneBarnacles(bayIndex);

            if (vitalsAndBag != null)
            {
                vitalsAndBag.ShowBanner(
                    $"{cfg.VesselName} 100% CLEAN! +{BigNumberFormatter.Format(bonus)} G Bonus — Richer Tier {_bayCycleCounts[bayIndex]} Barnacles Ready!",
                    4.5f);
            }
        }

        private void Update()
        {
            if (_isCutscenePlaying)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.spaceKey.wasPressedThisFrame) _skipRequested = true;
                return;
            }

            UpdateFocusedBay();
            CheckNewlyClearedBays();

#if UNITY_EDITOR || DEBUG
            HandleDevHotkeys();
#endif
        }

        private void UpdateFocusedBay()
        {
            if (playerController == null || bays == null) return;
            Vector3 pPos = playerController.transform.position;
            int maxUnlocked = economy != null ? economy.MaxUnlockedBayIndex : 0;

            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i <= maxUnlocked && i < bays.Length; i++)
            {
                float d = Vector3.Distance(pPos, bays[i].DockedPosition);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            FocusedBayIndex = _east.Update(pPos, maxUnlocked, best, economy);
            if (Keyboard.current?.fKey.wasPressedThisFrame == true && economy != null &&
                !economy.IsShopOpen && Cursor.lockState == CursorLockMode.Locked)
            {
                int zone = maxUnlocked;
                if (!_east.MoveToWork(zone, playerController))
                {
                    var bin = bays[zone].BaySellHopper;
                    if (bin != null) playerController.TeleportTo(bin.transform.position + new Vector3(2, 1.1f, 0), 0);
                }
            }
        }

        private void CheckNewlyClearedBays()
        {
            if (barnacleField == null || _clearedBannerShown == null) return;
            int maxUnlocked = economy != null ? economy.MaxUnlockedBayIndex : 0;

            for (int i = 0; i <= maxUnlocked && i < bays.Length; i++)
            {
                if (_clearedBannerShown[i]) continue;
                var st = barnacleField.GetBayStats(i);
                if (st.IsCleared)
                {
                    _clearedBannerShown[i] = true;
                    double bonus = bays[i].ClearBonusGold;
                    if (economy != null)
                    {
                        economy.AddBonusGoldFlat(bonus);
                        economy.MarkZoneCleared(i);
                    }
                    if (vitalsAndBag != null)
                    {
                        string reward = economy != null ? economy.GetZoneMasteryReward(i) : "";
                        vitalsAndBag.ShowBanner(
                            $"{GetBayVesselName(i)} 100% CLEAN! +{BigNumberFormatter.Format(bonus)}G · {reward}",
                            5.5f);
                    }
                }
            }
        }

#if UNITY_EDITOR || DEBUG
        private void HandleDevHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f9Key.wasPressedThisFrame && barnacleField != null)
            {
                int bay = FocusedBayIndex;
                var st = barnacleField.GetBayStats(bay);
                if (!st.IsCleared)
                {
                    barnacleField.DevClearBay(bay, out double gold);
                    if (economy != null && gold > 0) economy.AddGold(gold);
                    if (vitalsAndBag != null)
                    {
                        vitalsAndBag.ShowBanner($"[DEV] {GetBayVesselName(bay)} Cleared! Ring [E] Bell or Press F9 Again for Next Tier!", 4.0f);
                    }
                }
                else
                {
                    TriggerManualDepartureOfClearedBay();
                }
            }

            if (kb.f10Key.wasPressedThisFrame && economy != null)
            {
                double grant = 1000.0 * Math.Pow(8.0, economy.DockHqLevel - 1);
                economy.AddGold(grant);
                if (pickupSystem != null) pickupSystem.PlayUpgradeSound();
                if (vitalsAndBag != null) vitalsAndBag.ShowBanner($"[DEV] +{BigNumberFormatter.Format(grant)} G", 1.8f);
            }
        }
#endif

        private IEnumerator PlayZoneUnlockReveal(int bayIndex)
        {
            _isCutscenePlaying = true;
            _skipRequested = false;
            BayConfig cfg = bays[bayIndex];

            Vector3 camStart = cfg.DockedPosition + new Vector3(-26f, 14f, -24f);
            Vector3 camEnd = cfg.DockedPosition + new Vector3(-18f, 10.5f, -18f);
            SetCutsceneMode(true, camStart);
            if (cutsceneLookTarget != null) cutsceneLookTarget.position = cfg.DockedPosition + Vector3.up * 2.2f;

            CutsceneHeadline = $"ZONE {bayIndex + 1} GATE OPENED — {cfg.BayName.ToUpper()}!";
            CutsceneSubtitle = $"{cfg.VesselName} ({BigNumberFormatter.Format(HarborWorkload.Current.districts[bayIndex].Total)} Barnacles) · Permanent Mastery Buff Unlocked!";

            if (pickupSystem != null) pickupSystem.PlayShipFoghorn(cfg.FoghornPitch);

            float t = 0f;
            const float dur = 2.6f;
            while (t < dur && !_skipRequested)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                if (cutsceneCinemachineCam != null)
                {
                    cutsceneCinemachineCam.transform.position = Vector3.Lerp(camStart, camEnd, u);
                }
                yield return null;
            }

            SetCutsceneMode(false, Vector3.zero);
            _isCutscenePlaying = false;
        }

        private IEnumerator PlayGrandEndingCelebration()
        {
            _isCutscenePlaying = true;
            _skipRequested = false;
            BayConfig finalCfg = bays[bays.Length - 1];

            Vector3 camStart = finalCfg.DockedPosition + new Vector3(-36f, 24f, -34f);
            Vector3 camEnd = finalCfg.DockedPosition + new Vector3(36f, 26f, -34f);
            SetCutsceneMode(true, camStart);
            if (cutsceneLookTarget != null) cutsceneLookTarget.position = finalCfg.DockedPosition + Vector3.up * 8.0f;

            CutsceneHeadline = "GRAND SHIPYARD MASTER — ALL 5 DRY-DOCK ZONES 100% CLEAN!";
            CutsceneSubtitle = $"Total Barnacles Sold: {BigNumberFormatter.Format(economy != null ? economy.LifetimeBarnaclesSold : 0)} · Figurines: {(economy != null ? economy.FigurinesFound : 0)}/{HarborEconomyManager.TotalFigurines}";

            if (pickupSystem != null)
            {
                pickupSystem.PlayContractComplete();
                pickupSystem.PlayShipFoghorn(0.55f);
            }

            float t = 0f;
            const float dur = 5.0f;
            while (t < dur && !_skipRequested)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, t / dur);
                if (cutsceneCinemachineCam != null)
                {
                    cutsceneCinemachineCam.transform.position = Vector3.Lerp(camStart, camEnd, u);
                }
                yield return null;
            }

            SetCutsceneMode(false, Vector3.zero);
            _isCutscenePlaying = false;
        }

        private void SpawnStaticZoneVessel(int bayIndex)
        {
            BayConfig cfg = bays[bayIndex];
            var root = new GameObject($"Zone{bayIndex + 1}_{cfg.VesselName}");
            root.transform.position = cfg.DockedPosition;

            MeshFilter barnacleTargetMeshFilter;
            bool skipTopCap = true;

            if (cfg.VisualKind == VesselVisualKind.SunkenSubmarine)
            {
                Mesh subMesh = VesselMeshGenerator.CreateSubmarineMesh(cfg.HullHalfWidth, cfg.HullHalfLength, $"SubmarineMesh_{bayIndex}");
                barnacleTargetMeshFilter = CreateHullObject(root.transform, "SubmarineHull", subMesh, submarineMaterial);
                skipTopCap = false;
            }
            else if (cfg.VisualKind == VesselVisualKind.ModeledWhale && cfg.ShipPrefab != null)
            {
                // REAL MODELED 3D LOW-POLY WHALE (Whale_LowPoly.prefab — ZERO primitive cubes!)
                GameObject whaleVis = Instantiate(cfg.ShipPrefab, root.transform);
                whaleVis.name = "ModeledWhaleVisual";
                // The imported bounding box blocked the back and intercepted the scraping ray.
                if (whaleVis.TryGetComponent<BoxCollider>(out var box)) box.enabled = false;
                whaleVis.transform.localPosition = new Vector3(0f, cfg.PrefabYOffset, 0f);
                whaleVis.transform.localRotation = Quaternion.identity;
                whaleVis.transform.localScale = Vector3.one * cfg.PrefabScale;

                // Pause idle swim animation slightly or keep calm dry-dock pose so baked barnacles stay aligned cleanly
                var anim = whaleVis.GetComponentInChildren<Animator>();
                if (anim != null) anim.enabled = false;

                var smr = whaleVis.GetComponentInChildren<SkinnedMeshRenderer>();
                _vesselSkinnedRenderers[bayIndex] = smr;
                if (smr != null) BuildWhaleAccess(smr);
                barnacleTargetMeshFilter = smr == null ? whaleVis.GetComponentInChildren<MeshFilter>() : null;
                skipTopCap = false;
            }
            else if (cfg.VisualKind == VesselVisualKind.MegaCruiseLiner)
            {
                // REAL 27,542-TRI MODELED CRUISE LINER PREFAB + outward red lower hull skin for dense barnacles!
                if (cfg.ShipPrefab != null)
                {
                    GameObject cruiseVis = Instantiate(cfg.ShipPrefab, root.transform);
                    cruiseVis.name = "ModeledCruiseLinerVisual";
                    cruiseVis.transform.localPosition = new Vector3(0f, cfg.PrefabYOffset, 0f);
                    cruiseVis.transform.localRotation = Quaternion.identity;
                    cruiseVis.transform.localScale = Vector3.one * cfg.PrefabScale;
                    foreach (var mf in cruiseVis.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                        {
                            var mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                        }
                    }
                }

                Mesh hullMesh = VesselMeshGenerator.CreateUnderwaterHullMesh(cfg.HullHalfWidth, cfg.HullDepth, cfg.HullHalfLength, $"MegaCruiseHull_{bayIndex}");
                barnacleTargetMeshFilter = CreateHullObject(root.transform, "MegaCruiseLowerHull", hullMesh, hullRedMaterial);
                skipTopCap = true;
            }
            else
            {
                if (cfg.ShipPrefab != null)
                {
                    GameObject visual = Instantiate(cfg.ShipPrefab, root.transform);
                    visual.name = "ShipSuperstructure";
                    visual.transform.localPosition = new Vector3(0f, cfg.PrefabYOffset, 0f);
                    visual.transform.localRotation = Quaternion.identity;
                    visual.transform.localScale = Vector3.one * cfg.PrefabScale;
                }

                Mesh hullMesh = VesselMeshGenerator.CreateUnderwaterHullMesh(cfg.HullHalfWidth, cfg.HullDepth, cfg.HullHalfLength, $"ShipHull_{bayIndex}");
                barnacleTargetMeshFilter = CreateHullObject(root.transform, "UnderwaterHull", hullMesh, hullRedMaterial);
                skipTopCap = true;
            }

            // Optional Extra Vessels in the same Dry-Dock Zone (e.g., Twin Fishing Trawlers in Zone 2!)
            if (cfg.ExtraVesselOffsets != null && cfg.ExtraVesselOffsets.Length > 0)
            {
                _extraVesselMeshFilters[bayIndex] = new MeshFilter[cfg.ExtraVesselOffsets.Length];
                _extraHostIds[bayIndex] = new int[cfg.ExtraVesselOffsets.Length];
                for (int e = 0; e < cfg.ExtraVesselOffsets.Length; e++)
                {
                    var extraRoot = new GameObject($"ExtraVessel_{e + 1}");
                    extraRoot.transform.SetParent(root.transform, false);
                    extraRoot.transform.localPosition = cfg.ExtraVesselOffsets[e];
                    if (cfg.ShipPrefab != null)
                    {
                        GameObject ev = Instantiate(cfg.ShipPrefab, extraRoot.transform);
                        ev.transform.localPosition = new Vector3(0f, cfg.PrefabYOffset, 0f);
                        ev.transform.localScale = Vector3.one * cfg.PrefabScale;
                    }
                    Mesh eh = VesselMeshGenerator.CreateUnderwaterHullMesh(cfg.HullHalfWidth, cfg.HullDepth, cfg.HullHalfLength, $"ExtraShipHull_{bayIndex}_{e}");
                    _extraVesselMeshFilters[bayIndex][e] = CreateHullObject(extraRoot.transform, "UnderwaterHull", eh, hullRedMaterial);
                }
            }

            _activeVessels[bayIndex] = root;
            _vesselMeshFilters[bayIndex] = barnacleTargetMeshFilter;
            _vesselSkipTopCap[bayIndex] = skipTopCap;
        }

        private static void BuildWhaleAccess(SkinnedMeshRenderer whale)
        {
            var scaffold = GameObject.Find("Z5_WhaleCareScaffolding");
            if (scaffold == null) return;
            var deck = scaffold.transform.Find("WalkDeck_F3_L");
            if (deck == null) return;
            Bounds bounds = whale.bounds;
            Vector3 start = deck.position + Vector3.right * (deck.localScale.x * .4f);
            // Land on the broad shoulder, clear of the steep tail.
            start.z -= bounds.extents.z * .484f;
            Vector3 end = new Vector3(bounds.center.x - 2f, bounds.max.y + .25f, start.z);
            Vector3 span = end - start;
            var bridge = Instantiate(deck, deck.parent);
            bridge.name = "WhaleBackGangway";
            bridge.SetPositionAndRotation((start + end) * .5f, Quaternion.LookRotation(span));
            bridge.localScale = new Vector3(2.4f, .16f, span.magnitude + .25f);
        }

        private void PopulateZoneBarnacles(int bayIndex)
        {
            BayConfig cfg = bays[bayIndex];
            int cycle = _bayCycleCounts[bayIndex];
            double weightScale = Math.Pow(1.5, cycle - 1);
            double goldScale = Math.Pow(1.6, cycle - 1);
            float shellHp = WorkshopCatalog.Current.shellHealth;

            if (barnacleField == null) return;

            var district = HarborWorkload.Current.districts[bayIndex];
            int crustLayers = district.Layers;

            if (_vesselSkinnedRenderers[bayIndex] != null)
            {
                _vesselHostIds[bayIndex] = barnacleField.RegisterSkinnedMeshHost(
                    bayIndex,
                    _vesselSkinnedRenderers[bayIndex],
                    district.Patches,
                    cfg.CountWeightPerBarnacle * weightScale,
                    cfg.GoldPerBarnacle * goldScale,
                    shellHp,
                    cfg.ScaleMin,
                    cfg.ScaleMax,
                    seed: 4214 + bayIndex * 311 + cycle * 47,
                    crustLayers: crustLayers);
                return;
            }

            if (_vesselMeshFilters[bayIndex] == null) return;

            int extraCount = _extraVesselMeshFilters[bayIndex] != null ? _extraVesselMeshFilters[bayIndex].Length : 0;
            int perVesselVisual = Mathf.Max(200, district.Patches / (1 + extraCount));

            _vesselHostIds[bayIndex] = barnacleField.RegisterMeshHost(
                bayIndex,
                _vesselMeshFilters[bayIndex],
                perVesselVisual,
                cfg.CountWeightPerBarnacle * weightScale,
                cfg.GoldPerBarnacle * goldScale,
                shellHp,
                cfg.ScaleMin,
                cfg.ScaleMax,
                seed: 4214 + bayIndex * 311 + cycle * 47,
                skipUpwardTopCap: _vesselSkipTopCap[bayIndex],
                startMoving: false,
                crustLayers: crustLayers);

            if (extraCount > 0)
            {
                for (int e = 0; e < extraCount; e++)
                {
                    if (_extraVesselMeshFilters[bayIndex][e] == null) continue;
                    _extraHostIds[bayIndex][e] = barnacleField.RegisterMeshHost(
                        bayIndex,
                        _extraVesselMeshFilters[bayIndex][e],
                        perVesselVisual,
                        cfg.CountWeightPerBarnacle * weightScale,
                        cfg.GoldPerBarnacle * goldScale,
                        shellHp,
                        cfg.ScaleMin,
                        cfg.ScaleMax,
                        seed: 6214 + bayIndex * 311 + e * 97 + cycle * 47,
                        skipUpwardTopCap: _vesselSkipTopCap[bayIndex],
                        startMoving: false,
                        crustLayers: crustLayers);
                }
            }

            if (cfg.ExtraPillarTargets != null && cfg.ExtraPillarTargets.Length > 0 && cfg.PillarBarnacleCount > 0)
            {
                _pillarHostIds[bayIndex] = barnacleField.RegisterPillarHosts(
                    bayIndex,
                    cfg.ExtraPillarTargets,
                    cfg.PillarBarnacleCount,
                    cfg.CountWeightPerBarnacle * weightScale,
                    cfg.GoldPerBarnacle * goldScale,
                    shellHp,
                    minY: 1.25f,
                    maxY: 4.85f,
                    seed: 9001 + bayIndex * 71 + cycle * 19);
            }
        }

        private static MeshFilter CreateHullObject(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return mf;
        }

        private void SetCutsceneMode(bool active, Vector3 cutsceneCamPosition)
        {
            if (playerController != null) playerController.IsControlLocked = active;
            if (economy != null) economy.IsCutscenePlaying = active;

            if (cutsceneCinemachineCam != null)
            {
                if (active && cutsceneCamPosition != Vector3.zero)
                {
                    cutsceneCinemachineCam.transform.position = cutsceneCamPosition;
                }
                cutsceneCinemachineCam.Priority = active ? 25 : 5;
                if (active && cutsceneLookTarget != null) cutsceneCinemachineCam.LookAt = cutsceneLookTarget;
            }
            if (playerCinemachineCam != null) playerCinemachineCam.Priority = 10;
        }
    }
}
