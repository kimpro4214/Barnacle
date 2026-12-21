using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// 1st-person barnacle scraping tool controller:
    /// - Tier 0: Rounded Putty-Knife Scraper ("껌칼") — unlocked from start, crisp flat-angled shave motion!
    /// - Tier 1: Wide Steel Hull Scraper — broad flared metal blade peeling wide barnacle sheets.
    /// - Tier 2: Rotary Wire Brush — motorized spinning wire disc.
    /// - Tier 3: Hydro-Jet Cannon — high-pressure underwater blaster.
    /// Features tactile 3-phase push-shave-flick animation + surface shell-chip/dust particle bursts.
    /// </summary>
    public class HarborToolController : MonoBehaviour
    {
        [System.Serializable]
        public struct ToolSpec
        {
            public string ShortLabel;
            public float Range;
            public float Radius;
            public float DamagePerTick;
            public float TickInterval;
            public float StrokeIntensity;
            public float ShakeTrauma;
        }

        [Header("References")]
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private GameObject[] tierVisuals;
        [SerializeField] private Transform spinningBrushDisc;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("Tools (0: Putty Scraper '껌칼' -> 1: Wide Scraper -> 2: Wire Brush -> 3: Hydro-Jet)")]
        [SerializeField] private ToolSpec[] tiers =
        {
            new() { ShortLabel = "Putty",    Range = 4.2f, Radius = 0.78f, DamagePerTick = 1.15f, TickInterval = 0.14f, StrokeIntensity = 1.00f, ShakeTrauma = 0.17f },
            new() { ShortLabel = "Scraper",  Range = 4.8f, Radius = 1.25f, DamagePerTick = 1.75f, TickInterval = 0.11f, StrokeIntensity = 1.15f, ShakeTrauma = 0.21f },
            new() { ShortLabel = "Brush",    Range = 5.6f, Radius = 1.75f, DamagePerTick = 2.40f, TickInterval = 0.085f, StrokeIntensity = 0.65f, ShakeTrauma = 0.20f },
            new() { ShortLabel = "HydroJet", Range = 8.6f, Radius = 2.75f, DamagePerTick = 3.60f, TickInterval = 0.068f, StrokeIntensity = 0.48f, ShakeTrauma = 0.24f }
        };

        private InputAction _attackAction;
        private readonly List<ScrapedBarnacleDrop> _dropsBuffer = new(256);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _scrapeStrokePhase;   // 0..1 active shave cycle
        private bool _isHoldingScrape;
        private bool _wasScrapingSurface;
        private float _popFlickTimer;
        private Vector3 _restPos;
        private Quaternion _restRot;

        // Lightweight pooled surface calcium-chip particle burst
        private ParticleSystem _chipParticles;
        private Material _chipMaterial;

        public int CurrentTierIndex => _currentTierIndex;
        public int TierCount => tiers.Length;
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public int AimedBayIndex { get; private set; } = -1;

        public string GetShortLabel(int i) => tiers[Mathf.Clamp(i, 0, tiers.Length - 1)].ShortLabel;

        public void WireReferences(
            HarborPlayerController controller,
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            Transform pivot,
            GameObject[] visuals,
            Transform brushDisc)
        {
            playerController = controller;
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            toolVisualPivot = pivot;
            tierVisuals = visuals;
            spinningBrushDisc = brushDisc;
        }

        private void Awake()
        {
            if (InputSystem.actions != null) _attackAction = InputSystem.actions.FindAction("Player/Attack");
            CreateChipBurstParticles();
        }

        private void Start()
        {
            if (toolVisualPivot != null)
            {
                _restPos = toolVisualPivot.localPosition;
                _restRot = toolVisualPivot.localRotation;
            }
            if (economy != null) economy.OnToolUnlocked += HandleToolUnlocked;
            ApplyToolVisual();
        }

        private void OnDestroy()
        {
            if (economy != null) economy.OnToolUnlocked -= HandleToolUnlocked;
            if (_chipParticles != null) Destroy(_chipParticles.gameObject);
            if (_chipMaterial != null) Destroy(_chipMaterial);
        }

        private void HandleToolUnlocked(int tier) => TryEquipTier(tier);

        public bool TryEquipTier(int index)
        {
            if (index < 0 || index >= tiers.Length) return false;
            if (economy != null && !economy.IsToolUnlocked(index)) return false;
            _currentTierIndex = index;
            ApplyToolVisual();
            return true;
        }

        private void ApplyToolVisual()
        {
            if (tierVisuals == null) return;
            for (int i = 0; i < tierVisuals.Length; i++)
            {
                if (tierVisuals[i] != null)
                {
                    tierVisuals[i].SetActive(i == _currentTierIndex);
                }
            }
        }

        private void Update()
        {
            bool blocked = (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)) ||
                           (playerController != null && playerController.IsControlLocked);

            if (toolVisualPivot != null)
            {
                bool shouldShow = !(playerController != null && playerController.IsControlLocked);
                if (toolVisualPivot.gameObject.activeSelf != shouldShow) toolVisualPivot.gameObject.SetActive(shouldShow);
            }

            if (blocked)
            {
                AimingAtBarnacle = false;
                _isHoldingScrape = false;
                _wasScrapingSurface = false;
                return;
            }

            HandleTierSwitch();
            UpdateAimAndScrape();
            UpdateToolAnim();
        }

        private void HandleTierSwitch()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) TryEquipTier(0);
            else if (kb.digit2Key.wasPressedThisFrame) TryEquipTier(1);
            else if (kb.digit3Key.wasPressedThisFrame) TryEquipTier(2);
            else if (kb.digit4Key.wasPressedThisFrame) TryEquipTier(3);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    int dir = scroll > 0f ? -1 : 1;
                    for (int step = 1; step <= tiers.Length; step++)
                    {
                        if (TryEquipTier((_currentTierIndex + dir * step + tiers.Length) % tiers.Length)) break;
                    }
                }
            }
        }

        private void UpdateAimAndScrape()
        {
            AimingAtBarnacle = false;
            AimedBarnacleHp01 = 1f;
            AimedBayIndex = -1;
            _isHoldingScrape = false;
            _wasScrapingSurface = false;

            if (playerController == null || playerController.PlayerCamera == null || barnacleField == null) return;

            ToolSpec spec = tiers[_currentTierIndex];
            float dmg = spec.DamagePerTick * (economy != null ? economy.DamageMultiplier : 1f);
            float rad = spec.Radius * (economy != null ? economy.RadiusMultiplier : 1f);
            int maxBay = economy != null ? economy.MaxUnlockedBayIndex : 0;

            Camera cam = playerController.PlayerCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            bool hitSurface = Physics.SphereCast(ray, 0.22f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.55f, rad * 0.90f), maxBay, out float hp01, out int bayIdx);
                AimedBarnacleHp01 = hp01;
                AimedBayIndex = bayIdx;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Mouse mouse = Mouse.current;
            bool holding = (mouse != null && mouse.leftButton.isPressed) || (_attackAction != null && _attackAction.IsPressed());
            _isHoldingScrape = holding;
            _wasScrapingSurface = holding && hitSurface;

            _tickCooldown -= Time.deltaTime;
            if (!holding || _tickCooldown > 0f) return;

            _tickCooldown = spec.TickInterval;
            _scrapeStrokePhase = 0.001f;

            if (!hitSurface) return;

            int destroyed = barnacleField.Scrape(hit.point, rad, dmg, maxBay, _dropsBuffer, out bool hitPearl);
            if (destroyed > 0)
            {
                _popFlickTimer = 0.14f;
                EmitShellChips(hit.point, hit.normal, Mathf.Clamp(6 + destroyed * 2, 8, 22), hitPearl);

                if (pickupSystem != null)
                {
                    pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                }

                if (playerController != null)
                {
                    playerController.AddTrauma(spec.ShakeTrauma + (hitPearl ? 0.16f : 0f));
                }
            }
            else if (AimingAtBarnacle)
            {
                EmitShellChips(hit.point, hit.normal, 4, false);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma * 0.35f);
            }
        }

        private void UpdateToolAnim()
        {
            if (toolVisualPivot == null || !toolVisualPivot.gameObject.activeSelf) return;

            float dt = Time.deltaTime;
            ToolSpec spec = tiers[_currentTierIndex];

            // Spin the rotary wire brush disc when Tier 2 is equipped
            if (spinningBrushDisc != null && _currentTierIndex == 2)
            {
                float spinSpeed = _isHoldingScrape ? 920f : 140f;
                spinningBrushDisc.Rotate(Vector3.up, spinSpeed * dt, Space.Self);
            }

            if (_popFlickTimer > 0f) _popFlickTimer = Mathf.Max(0f, _popFlickTimer - dt);

            // Advance 3-phase push-shave-flick stroke (0 -> 1)
            if (_scrapeStrokePhase > 0f)
            {
                float speed = Mathf.Lerp(5.8f, 7.6f, _currentTierIndex / 3f);
                _scrapeStrokePhase += dt * speed;
                if (_scrapeStrokePhase >= 1f) _scrapeStrokePhase = 0f;
            }

            float swayX = Mathf.Sin(Time.time * 1.6f) * 0.010f;
            float swayY = Mathf.Cos(Time.time * 2.1f) * 0.008f;

            Vector3 offset = new Vector3(swayX, swayY, 0f);
            Vector3 rotEuler = Vector3.zero;

            if (_currentTierIndex <= 1)
            {
                // AUTHENTIC PUTTY-KNIFE ("껌칼") TANGENTIAL PUSH-SHAVE-FLICK MOTION!
                float p = _scrapeStrokePhase;
                float intensity = spec.StrokeIntensity;
                if (p > 0f)
                {
                    float pushForward;
                    float scoopUp;
                    float pitchDip;
                    float yawSweep;
                    float rollTilt;

                    if (p < 0.25f)
                    {
                        // Phase 1: Drop & wedge flat blade edge underneath barnacle base
                        float u = p / 0.25f;
                        pushForward = Mathf.Lerp(0f, 0.05f, u);
                        scoopUp = Mathf.Lerp(0f, -0.055f, u);
                        pitchDip = Mathf.Lerp(0f, 18f, u);
                        yawSweep = Mathf.Lerp(0f, 6f, u);
                        rollTilt = Mathf.Lerp(0f, -8f, u);
                    }
                    else if (p < 0.72f)
                    {
                        // Phase 2: Drive blade forward flat along hull with crunchy tactile resistance!
                        float u = (p - 0.25f) / 0.47f;
                        float s = u * u * (3f - 2f * u);
                        pushForward = Mathf.Lerp(0.05f, 0.22f, s);
                        scoopUp = Mathf.Lerp(-0.055f, 0.045f, s);
                        pitchDip = Mathf.Lerp(18f, -10f, s);
                        yawSweep = Mathf.Lerp(6f, -12f, s);
                        rollTilt = Mathf.Lerp(-8f, 10f, s);
                    }
                    else
                    {
                        // Phase 3: Crisp upward peel flick & smooth recovery
                        float u = (p - 0.72f) / 0.28f;
                        float flick = Mathf.Sin(u * Mathf.PI);
                        pushForward = Mathf.Lerp(0.22f, 0f, u);
                        scoopUp = Mathf.Lerp(0.045f, 0f, u) + flick * 0.04f;
                        pitchDip = Mathf.Lerp(-10f, 0f, u) - flick * 14f;
                        yawSweep = Mathf.Lerp(-12f, 0f, u);
                        rollTilt = Mathf.Lerp(10f, 0f, u);
                    }

                    offset += new Vector3(-yawSweep * 0.004f * intensity, scoopUp * intensity, pushForward * intensity);
                    rotEuler += new Vector3(pitchDip * intensity, yawSweep * intensity, rollTilt * intensity);
                }

                // Micro-vibration crunch while pressing blade against crust
                if (_wasScrapingSurface && AimingAtBarnacle)
                {
                    offset.x += Mathf.Sin(Time.time * 78f) * 0.009f;
                    offset.y += Mathf.Cos(Time.time * 92f) * 0.007f;
                }
                if (_popFlickTimer > 0f)
                {
                    float f = _popFlickTimer / 0.14f;
                    offset.y += f * 0.025f;
                    rotEuler.x -= f * 8f;
                }
            }
            else
            {
                // Rotary Brush / Hydro-Jet steady press + kickback vibration
                float press = _isHoldingScrape ? 1f : 0f;
                float vib = _isHoldingScrape ? Mathf.Sin(Time.time * 68f) * 0.011f : 0f;
                float kick = Mathf.Sin(_scrapeStrokePhase * Mathf.PI) * spec.StrokeIntensity;
                offset += new Vector3(vib, press * 0.02f - kick * 0.015f, (_currentTierIndex == 2 ? press * 0.08f : -kick * 0.07f));
                rotEuler += new Vector3(-kick * 10f, vib * 160f, 0f);
            }

            Vector3 targetPos = _restPos + offset;
            Quaternion targetRot = Quaternion.Normalize(_restRot * Quaternion.Euler(rotEuler));

            float lerp = 1f - Mathf.Exp(-26f * dt);
            toolVisualPivot.localPosition = Vector3.Lerp(toolVisualPivot.localPosition, targetPos, lerp);
            toolVisualPivot.localRotation = Quaternion.Slerp(toolVisualPivot.localRotation, targetRot, lerp);
        }

        private void CreateChipBurstParticles()
        {
            var go = new GameObject("ScrapeShellChips_FX");
            _chipParticles = go.AddComponent<ParticleSystem>();
            var main = _chipParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
            main.gravityModifier = 0.85f;
            main.maxParticles = 240;

            var emission = _chipParticles.emission;
            emission.enabled = false;

            var shape = _chipParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.16f;

            var sizeOverLife = _chipParticles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rend.mesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tempCube);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            _chipMaterial = new Material(sh);
            _chipMaterial.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.84f, 1f));
            rend.sharedMaterial = _chipMaterial;
        }

        private void EmitShellChips(Vector3 point, Vector3 normal, int count, bool isPearl)
        {
            if (_chipParticles == null) return;
            _chipParticles.transform.position = point + normal * 0.05f;
            _chipParticles.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
            var main = _chipParticles.main;
            main.startColor = isPearl
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.35f), new Color(1f, 0.98f, 0.72f))
                : new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.90f, 0.84f), new Color(0.76f, 0.74f, 0.68f));
            _chipParticles.Emit(count);
        }
    }
}
