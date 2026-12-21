using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// 5-Tool 1st-Person Shipyard Arsenal (Quadrillion Carrots progression):
    /// - 0: Rounded Putty Scraper ("껌칼") — tactile 3-phase push-shave-flick scraping
    /// - 1: Wide Steel Hull Scraper — broad 34cm steel blade peeling wide barnacle sheets
    /// - 2: Industrial Barnacle Vacuum — dedicated high-speed floor-pickup suction cone (plus light scraping)
    /// - 3: Hydro-Jet Washer — rapid wide-area high-pressure hull stripping
    /// - 4: Compressed-Air Blast Cannon — launches pressurized canisters that explode on impact,
    ///      blasting massive barnacle crusts loose AND enabling Blast-Jumping onto high scaffolding!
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
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private GameObject[] tierVisuals;
        [SerializeField] private Transform spinningBrushDisc;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("5 Tools (Putty -> Wide -> Vacuum -> HydroJet -> Blast Cannon)")]
        [SerializeField] private ToolSpec[] tiers =
        {
            new() { ShortLabel = "Putty",   Range = 4.2f,  Radius = 0.80f, DamagePerTick = 1.15f, TickInterval = 0.14f, StrokeIntensity = 1.00f, ShakeTrauma = 0.17f },
            new() { ShortLabel = "Wide",    Range = 4.9f,  Radius = 1.35f, DamagePerTick = 1.85f, TickInterval = 0.11f, StrokeIntensity = 1.15f, ShakeTrauma = 0.21f },
            new() { ShortLabel = "Vacuum",  Range = 8.5f,  Radius = 2.60f, DamagePerTick = 0.35f, TickInterval = 0.10f, StrokeIntensity = 0.40f, ShakeTrauma = 0.10f },
            new() { ShortLabel = "Jet",     Range = 10.5f, Radius = 2.65f, DamagePerTick = 3.20f, TickInterval = 0.07f, StrokeIntensity = 0.55f, ShakeTrauma = 0.22f },
            new() { ShortLabel = "Blast",   Range = 24.0f, Radius = 4.60f, DamagePerTick = 8.50f, TickInterval = 0.48f, StrokeIntensity = 1.35f, ShakeTrauma = 0.42f }
        };

        private struct BlastCanister
        {
            public Transform Visual;
            public Vector3 Velocity;
            public float Age;
            public bool Active;
        }

        private InputAction _attackAction;
        private readonly List<ScrapedBarnacleDrop> _dropsBuffer = new(512);
        private readonly List<BlastCanister> _canisters = new(6);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _scrapeStrokePhase;
        private bool _isHoldingScrape;
        private bool _wasScrapingSurface;
        private float _popFlickTimer;
        private Vector3 _restPos;
        private Quaternion _restRot;

        private ParticleSystem _chipParticles;
        private Material _chipMaterial;
        private Material _canisterMat;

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
            Transform brushDisc,
            HarborVitalsAndBag vitals = null)
        {
            playerController = controller;
            vitalsAndBag = vitals;
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            toolVisualPivot = pivot;
            tierVisuals = visuals;
            spinningBrushDisc = brushDisc;
        }

        private void Awake()
        {
            if (vitalsAndBag == null) vitalsAndBag = GetComponent<HarborVitalsAndBag>();
            if (InputSystem.actions != null) _attackAction = InputSystem.actions.FindAction("Player/Attack");
            CreateChipBurstParticles();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null)
            {
                _canisterMat = new Material(sh);
                _canisterMat.SetColor("_BaseColor", new Color(1.0f, 0.52f, 0.12f));
                _canisterMat.EnableKeyword("_EMISSION");
                _canisterMat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.08f) * 1.2f);
            }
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
            if (_canisterMat != null) Destroy(_canisterMat);
            for (int i = 0; i < _canisters.Count; i++)
                if (_canisters[i].Visual != null) Destroy(_canisters[i].Visual.gameObject);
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
                if (tierVisuals[i] != null) tierVisuals[i].SetActive(i == _currentTierIndex);
        }

        private void Update()
        {
            UpdateBlastCanisters();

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
            UpdateAimAndUseTool();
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
            else if (kb.digit5Key.wasPressedThisFrame) TryEquipTier(4);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    int dir = scroll > 0f ? -1 : 1;
                    for (int step = 1; step <= tiers.Length; step++)
                        if (TryEquipTier((_currentTierIndex + dir * step + tiers.Length) % tiers.Length)) break;
                }
            }
        }

        private void UpdateAimAndUseTool()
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
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.55f, rad * 0.85f), maxBay, out float hp01, out int bayIdx);
                AimedBarnacleHp01 = hp01;
                AimedBayIndex = bayIdx;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Mouse mouse = Mouse.current;
            bool holding = (mouse != null && mouse.leftButton.isPressed) || (_attackAction != null && _attackAction.IsPressed());
            _isHoldingScrape = holding;
            _wasScrapingSurface = holding && hitSurface;

            // TIER 2: INDUSTRIAL BARNACLE VACUUM — continuous powerful floor suction cone!
            if (_currentTierIndex == 2 && holding && pickupSystem != null)
            {
                Vector3 nozzle = cam.transform.position + cam.transform.forward * 0.65f + Vector3.down * 0.15f;
                int sucked = pickupSystem.VacuumPullCone(nozzle, cam.transform.forward, spec.Range, rad, Time.deltaTime);
                if (sucked > 0 && playerController != null)
                {
                    playerController.AddTrauma(0.04f);
                }
            }

            float hasteMult = vitalsAndBag != null ? vitalsAndBag.DrinkScrapeSpeedMult : 1f;
            _tickCooldown -= Time.deltaTime * hasteMult;
            if (!holding || _tickCooldown > 0f) return;

            _tickCooldown = spec.TickInterval;
            _scrapeStrokePhase = 0.001f;

            // TIER 4: COMPRESSED-AIR BLAST CANNON — fires explosive AoE canister + Blast-Jump!
            if (_currentTierIndex == 4)
            {
                FireBlastCanister(cam.transform.position + cam.transform.forward * 0.7f, cam.transform.forward);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma * 0.65f);
                return;
            }

            if (!hitSurface) return;

            int destroyed = barnacleField.Scrape(hit.point, rad, dmg, maxBay, _dropsBuffer, out bool hitPearl);
            if (destroyed > 0)
            {
                _popFlickTimer = 0.14f;
                EmitShellChips(hit.point, hit.normal, Mathf.Clamp(6 + destroyed * 2, 8, 22), hitPearl);
                if (pickupSystem != null) pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma + (hitPearl ? 0.16f : 0f));
            }
            else if (AimingAtBarnacle)
            {
                EmitShellChips(hit.point, hit.normal, 4, false);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma * 0.35f);
            }
        }

        private void FireBlastCanister(Vector3 origin, Vector3 forward)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "BlastCanister";
            go.transform.position = origin;
            go.transform.localScale = Vector3.one * 0.26f;
            Destroy(go.GetComponent<Collider>());
            if (_canisterMat != null) go.GetComponent<MeshRenderer>().sharedMaterial = _canisterMat;

            _canisters.Add(new BlastCanister
            {
                Visual = go.transform,
                Velocity = forward * 24f + Vector3.up * 2.8f,
                Age = 0f,
                Active = true
            });
            pickupSystem?.PlayBlastBoom();
        }

        private void UpdateBlastCanisters()
        {
            if (_canisters.Count == 0) return;
            float dt = Time.deltaTime;
            ToolSpec spec = tiers[4];
            float dmg = spec.DamagePerTick * (economy != null ? economy.DamageMultiplier : 1f);
            float rad = spec.Radius * (economy != null ? economy.RadiusMultiplier : 1f);
            int maxBay = economy != null ? economy.MaxUnlockedBayIndex : 0;

            for (int i = _canisters.Count - 1; i >= 0; i--)
            {
                var c = _canisters[i];
                c.Age += dt;
                c.Velocity.y -= 15f * dt;
                Vector3 step = c.Velocity * dt;
                float stepLen = step.magnitude;

                RaycastHit rh = default;
                bool hit = stepLen > 0.001f && Physics.SphereCast(c.Visual.position, 0.18f, step / stepLen, out rh, stepLen, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);
                if (hit || c.Age > 2.2f)
                {
                    Vector3 blastPos = hit ? rh.point : c.Visual.position;
                    Vector3 blastNorm = hit ? rh.normal : Vector3.up;

                    if (barnacleField != null)
                    {
                        int destroyed = barnacleField.Scrape(blastPos, rad, dmg, maxBay, _dropsBuffer, out bool hitPearl);
                        if (destroyed > 0 && pickupSystem != null)
                        {
                            pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                        }
                    }

                    EmitShellChips(blastPos, blastNorm, 34, true);
                    pickupSystem?.PlayBlastBoom();

                    // Quadrillion Carrots Blast-Jump! Shooting near your feet launches you onto high scaffolding!
                    if (playerController != null)
                    {
                        Vector3 toPlayer = playerController.transform.position - blastPos;
                        float dist = toPlayer.magnitude;
                        if (dist < 4.5f)
                        {
                            float boost = Mathf.Lerp(13.5f, 4.0f, dist / 4.5f);
                            Vector3 impulse = (toPlayer.normalized * 0.45f + Vector3.up * 0.95f).normalized * boost;
                            playerController.AddImpulse(impulse);
                        }
                        playerController.AddTrauma(0.55f);
                    }

                    Destroy(c.Visual.gameObject);
                    _canisters.RemoveAt(i);
                }
                else
                {
                    c.Visual.position += step;
                    _canisters[i] = c;
                }
            }
        }

        private void UpdateToolAnim()
        {
            if (toolVisualPivot == null || !toolVisualPivot.gameObject.activeSelf) return;

            float dt = Time.deltaTime;
            ToolSpec spec = tiers[_currentTierIndex];

            if (_popFlickTimer > 0f) _popFlickTimer = Mathf.Max(0f, _popFlickTimer - dt);

            if (_scrapeStrokePhase > 0f)
            {
                float speed = Mathf.Lerp(6.0f, 7.8f, _currentTierIndex / 4f);
                _scrapeStrokePhase += dt * speed;
                if (_scrapeStrokePhase >= 1f) _scrapeStrokePhase = 0f;
            }

            float swayX = Mathf.Sin(Time.time * 1.6f) * 0.010f;
            float swayY = Mathf.Cos(Time.time * 2.1f) * 0.008f;

            Vector3 offset = new Vector3(swayX, swayY, 0f);
            Vector3 rotEuler = Vector3.zero;

            if (_currentTierIndex <= 1)
            {
                float p = _scrapeStrokePhase;
                float intensity = spec.StrokeIntensity;
                if (p > 0f)
                {
                    float pushForward, scoopUp, pitchDip, yawSweep, rollTilt;
                    if (p < 0.25f)
                    {
                        float u = p / 0.25f;
                        pushForward = Mathf.Lerp(0f, 0.05f, u);
                        scoopUp = Mathf.Lerp(0f, -0.055f, u);
                        pitchDip = Mathf.Lerp(0f, 18f, u);
                        yawSweep = Mathf.Lerp(0f, 6f, u);
                        rollTilt = Mathf.Lerp(0f, -8f, u);
                    }
                    else if (p < 0.72f)
                    {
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
                float press = _isHoldingScrape ? 1f : 0f;
                float vib = _isHoldingScrape ? Mathf.Sin(Time.time * 68f) * 0.011f : 0f;
                float kick = Mathf.Sin(_scrapeStrokePhase * Mathf.PI) * spec.StrokeIntensity;
                offset += new Vector3(vib, press * 0.015f - kick * 0.02f, _currentTierIndex == 2 ? press * 0.06f : -kick * 0.10f);
                rotEuler += new Vector3(-kick * 14f, vib * 140f, 0f);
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
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.gravityModifier = 0.90f;
            main.maxParticles = 320;

            var emission = _chipParticles.emission;
            emission.enabled = false;

            var shape = _chipParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.18f;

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
            _chipParticles.transform.position = point + normal * 0.06f;
            _chipParticles.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
            var main = _chipParticles.main;
            main.startColor = isPearl
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.35f), new Color(1f, 0.98f, 0.72f))
                : new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.90f, 0.84f), new Color(0.76f, 0.74f, 0.68f));
            _chipParticles.Emit(count);
        }
    }
}
