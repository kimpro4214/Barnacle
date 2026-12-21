using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Orchestrates the Harbor Cleaning Bay contract cycle:
    /// Spawns incoming ships (with sculpted underwater red hulls + GPU-instanced barnacles in local space),
    /// plays Cinemachine Sail-In and Sail-Out cutscenes with Foghorn SFX, awards clear bonuses,
    /// and cycles smoothly into progressively colossal vessels.
    /// </summary>
    public class HarborShipDirector : MonoBehaviour
    {
        [Serializable]
        public struct ShipContractSpec
        {
            public string ShipName;
            public GameObject ShipPrefab;
            public float PrefabScale;
            public float PrefabYOffset;
            public Vector3 DockedPosition;
            public float HullHalfWidth;
            public float HullDepth;
            public float HullHalfLength;
            public int BarnacleCount;
            public float BarnacleHp;
            public int BarnacleGold;
            public float BarnacleScaleBoost;
            public double ClearBonusGold;
            public float FoghornPitch;
        }

        [Header("Ship Contract Queue")]
        [SerializeField] private ShipContractSpec[] contracts;
        [SerializeField] private float sailInStartZ = -62f;
        [SerializeField] private float sailOutEndZ = 72f;
        [SerializeField] private float sailInDuration = 3.2f;
        [SerializeField] private float sailOutDuration = 3.2f;

        [Header("Underwater Hull Material")]
        [SerializeField] private Material hullAntiFoulingMaterial;

        [Header("Cinemachine Cutscene Cameras")]
        [SerializeField] private CinemachineCamera playerCinemachineCam;
        [SerializeField] private CinemachineCamera cutsceneCinemachineCam;
        [SerializeField] private Transform cutsceneLookTarget;

        [Header("References")]
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private UnderwaterPlayerController playerController;
        [SerializeField] private Transform dockSafeVantagePoint;

        private GameObject _activeShipRoot;
        private int _contractNumber; // 1-based display counter
        private bool _isTransitioning;
        private bool _skipRequested;

        public bool IsCutsceneActive => _isTransitioning;
        public string CutsceneHeadline { get; private set; }
        public string CutsceneSubtitle { get; private set; }
        public string CurrentShipName { get; private set; } = "Coastal Yacht";
        public int CurrentContractNumber => _contractNumber;

        public void WireReferences(
            ShipContractSpec[] shipContracts,
            Material hullMat,
            CinemachineCamera playerCam,
            CinemachineCamera cutsceneCam,
            Transform lookTarget,
            BarnacleField field,
            BarnaclePopFeedback feedback,
            UpgradeShopManager shop,
            UnderwaterPlayerController player,
            Transform dockVantage)
        {
            contracts = shipContracts;
            hullAntiFoulingMaterial = hullMat;
            playerCinemachineCam = playerCam;
            cutsceneCinemachineCam = cutsceneCam;
            cutsceneLookTarget = lookTarget;
            barnacleField = field;
            popFeedback = feedback;
            shopManager = shop;
            playerController = player;
            dockSafeVantagePoint = dockVantage;
        }

        private void Start()
        {
            if (contracts == null || contracts.Length == 0) return;
            StartCoroutine(RunOpeningArrival());
        }

        private void Update()
        {
            if (_isTransitioning)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.spaceKey.wasPressedThisFrame)
                {
                    _skipRequested = true;
                }
                return;
            }

#if UNITY_EDITOR || DEBUG
            HandleDevHotkeys();
#endif

            // Detect 100% barnacle clear on the docked ship!
            if (_activeShipRoot != null && barnacleField != null && barnacleField.TotalCount > 0 && barnacleField.RemainingCount == 0)
            {
                StartCoroutine(RunDepartureAndNextArrival());
            }
        }

#if UNITY_EDITOR || DEBUG
        private void HandleDevHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // F9: Instantly clear all remaining barnacles on the current ship (triggers departure -> next arrival cutscene)
            if (kb.f9Key.wasPressedThisFrame && _activeShipRoot != null && barnacleField != null && barnacleField.RemainingCount > 0)
            {
                barnacleField.ClearAllRemaining(out int cleared, out int goldEarned);
                if (shopManager != null && goldEarned > 0)
                {
                    shopManager.AddGold(goldEarned);
                }
            }

            // F10: Add +1,000 G for fast tool/upgrade testing
            if (kb.f10Key.wasPressedThisFrame && shopManager != null)
            {
                shopManager.AddGold(1000);
                if (popFeedback != null) popFeedback.PlayUpgradeSound();
            }
        }
#endif

        private IEnumerator RunOpeningArrival()
        {
            _contractNumber = 1;
            ShipContractSpec spec = GetContractForNumber(_contractNumber);
            yield return SailInShipRoutine(spec, isFirstArrival: true);
        }

        private IEnumerator RunDepartureAndNextArrival()
        {
            _isTransitioning = true;
            _skipRequested = false;

            ShipContractSpec finishedSpec = GetContractForNumber(_contractNumber);

            // Award clear bonus gold
            if (shopManager != null)
            {
                shopManager.AddGold(finishedSpec.ClearBonusGold);
            }

            SetCutsceneMode(true);

            // Move player safely to dock vantage if they were deep under the hull
            if (playerController != null && dockSafeVantagePoint != null && playerController.IsSwimming)
            {
                playerController.TeleportTo(dockSafeVantagePoint.position, dockSafeVantagePoint.eulerAngles.y);
            }

            CutsceneHeadline = $"SHIP #{_contractNumber} CLEANED!  +{UpgradeShopManager.FormatNumber(finishedSpec.ClearBonusGold)} G BONUS";
            CutsceneSubtitle = $"{finishedSpec.ShipName} is departing the harbor...";

            if (popFeedback != null)
            {
                popFeedback.PlayContractComplete();
                popFeedback.PlayShipFoghorn(finishedSpec.FoghornPitch);
            }

            // Sail Out clean ship!
            if (_activeShipRoot != null)
            {
                if (barnacleField != null) barnacleField.ClearField();
                Vector3 startPos = _activeShipRoot.transform.position;
                Vector3 endPos = new Vector3(startPos.x, startPos.y, sailOutEndZ);
                yield return AnimateShipMove(_activeShipRoot.transform, startPos, endPos, sailOutDuration, easeOut: false);

                Destroy(_activeShipRoot);
                _activeShipRoot = null;
            }

            // Advance to next contract!
            _contractNumber++;
            ShipContractSpec nextSpec = GetContractForNumber(_contractNumber);
            yield return SailInShipRoutine(nextSpec, isFirstArrival: false);
        }

        private IEnumerator SailInShipRoutine(ShipContractSpec spec, bool isFirstArrival)
        {
            _isTransitioning = true;
            _skipRequested = false;
            CurrentShipName = spec.ShipName;

            SetCutsceneMode(true);

            CutsceneHeadline = $"CONTRACT #{_contractNumber} ARRIVING: {spec.ShipName.ToUpper()}";
            CutsceneSubtitle = $"{spec.BarnacleCount:N0} Barnacles on Hull  |  Clear Bonus: +{UpgradeShopManager.FormatNumber(spec.ClearBonusGold)} G";

            // Spawn the ship offshore + build its sculpted red underwater hull + populate local-space barnacles!
            _activeShipRoot = BuildShipInstance(spec, out MeshFilter hullMeshFilter);
            Vector3 startPos = new Vector3(spec.DockedPosition.x, spec.DockedPosition.y, sailInStartZ);
            Vector3 dockedPos = spec.DockedPosition;
            _activeShipRoot.transform.position = startPos;

            if (cutsceneLookTarget != null)
            {
                cutsceneLookTarget.position = startPos + Vector3.up * 2.5f;
            }

            if (barnacleField != null && hullMeshFilter != null)
            {
                barnacleField.GenerateOnShipHull(
                    hullMeshFilter,
                    spec.BarnacleCount,
                    seed: 4214 + _contractNumber * 97,
                    baseBarnacleHp: spec.BarnacleHp,
                    baseGoldValue: spec.BarnacleGold,
                    scaleBoost: spec.BarnacleScaleBoost,
                    startMoving: true);
            }

            if (popFeedback != null)
            {
                popFeedback.PlayShipFoghorn(spec.FoghornPitch);
            }

            float duration = isFirstArrival ? sailInDuration * 0.85f : sailInDuration;
            yield return AnimateShipMove(_activeShipRoot.transform, startPos, dockedPos, duration, easeOut: true);

            // Lock barnacles into fast spatial chunks now that the ship is docked
            if (barnacleField != null)
            {
                barnacleField.SetHostMoving(false);
            }

            // Brief beat after docking before returning camera to 1st-person
            if (!_skipRequested)
            {
                yield return new WaitForSeconds(0.45f);
            }

            SetCutsceneMode(false);
            _isTransitioning = false;
        }

        private IEnumerator AnimateShipMove(Transform ship, Vector3 from, Vector3 to, float duration, bool easeOut)
        {
            float elapsed = 0f;
            while (elapsed < duration && !_skipRequested)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                // Smooth nautical deceleration on arrival, acceleration on departure
                float eased = easeOut
                    ? 1f - Mathf.Pow(1f - u, 3f)
                    : u * u * (3f - 2f * u);

                if (ship != null)
                {
                    Vector3 pos = Vector3.Lerp(from, to, eased);
                    // Subtle sea swell rock while sailing
                    pos.y += Mathf.Sin(Time.time * 2.2f) * 0.08f * (1f - (easeOut ? u : 0f));
                    ship.position = pos;

                    if (cutsceneLookTarget != null)
                    {
                        cutsceneLookTarget.position = pos + Vector3.up * 2.8f;
                    }
                }
                yield return null;
            }

            if (ship != null)
            {
                ship.position = to;
                if (cutsceneLookTarget != null)
                {
                    cutsceneLookTarget.position = to + Vector3.up * 2.8f;
                }
            }
        }

        private GameObject BuildShipInstance(ShipContractSpec spec, out MeshFilter hullMeshFilter)
        {
            var root = new GameObject($"ContractShip_{_contractNumber:00}_{spec.ShipName}");

            // 1. Visual Ship Superstructure Prefab (Asset Store Low Poly Yacht / Cargo Ship)
            if (spec.ShipPrefab != null)
            {
                GameObject visual = Instantiate(spec.ShipPrefab, root.transform);
                visual.name = "ShipSuperstructure";
                visual.transform.localPosition = new Vector3(0f, spec.PrefabYOffset, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * spec.PrefabScale;
            }

            // 2. Sculpted Watertight Low-Poly Red Anti-Fouling Underwater Hull (for swimming under & scraping!)
            var hullGo = new GameObject("UnderwaterHull");
            hullGo.transform.SetParent(root.transform, false);
            hullGo.transform.localPosition = Vector3.zero;

            Mesh hullMesh = ShipHullMeshGenerator.CreateUnderwaterHullMesh(
                spec.HullHalfWidth,
                spec.HullDepth,
                spec.HullHalfLength,
                $"HullMesh_{_contractNumber}");

            hullMeshFilter = hullGo.AddComponent<MeshFilter>();
            hullMeshFilter.sharedMesh = hullMesh;

            var mr = hullGo.AddComponent<MeshRenderer>();
            if (hullAntiFoulingMaterial != null)
            {
                mr.sharedMaterial = hullAntiFoulingMaterial;
            }

            var mc = hullGo.AddComponent<MeshCollider>();
            mc.sharedMesh = hullMesh;

            return root;
        }

        private ShipContractSpec GetContractForNumber(int number)
        {
            int idx = Mathf.Clamp(number - 1, 0, contracts.Length - 1);
            ShipContractSpec spec = contracts[idx];

            // Endless scaling beyond defined contracts
            if (number > contracts.Length)
            {
                int extra = number - contracts.Length;
                spec.ShipName = $"Mega Freighter Mk.{extra + 1}";
                spec.BarnacleCount = Mathf.Min(15000, spec.BarnacleCount + extra * 2500);
                spec.BarnacleHp *= 1f + extra * 0.45f;
                spec.BarnacleGold = Mathf.RoundToInt(spec.BarnacleGold * (1f + extra * 0.7f));
                spec.ClearBonusGold = Math.Round(spec.ClearBonusGold * Math.Pow(1.65, extra));
            }

            return spec;
        }

        private void SetCutsceneMode(bool active)
        {
            if (playerController != null) playerController.IsControlLocked = active;
            if (shopManager != null) shopManager.IsCutscenePlaying = active;

            if (cutsceneCinemachineCam != null)
            {
                cutsceneCinemachineCam.Priority = active ? 25 : 5;
                if (active && cutsceneLookTarget != null)
                {
                    cutsceneCinemachineCam.LookAt = cutsceneLookTarget;
                }
            }

            if (playerCinemachineCam != null)
            {
                playerCinemachineCam.Priority = 10;
            }
        }
    }
}
