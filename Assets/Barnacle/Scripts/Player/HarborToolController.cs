using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    /// <summary>
    /// 5-Tool Real-Modeled Shipyard Arsenal with HARD Early-Game Pacing + High-Impact Scraping Juice:
    /// - 0: Putty Knife (Real 3D Model) — tight 0.34m precision radius, gritty multi-hit crust cracking!
    /// - 1: Wide Putty Scraper (Real 3D Model) — broad steel hull blade
    /// - 2: Barnacle Vacuum (Real 3D Model) — dedicated floor suction cone
    /// - 3: Hydro-Jet Blaster (Real 3D URP Model) — rapid wide hull stripping
    /// - 4: Blast Air Launcher (Real 3D URP Model) — AoE crust explosion + Blast-Jumping!
    /// Multi-layer Juice: shell chunks + chalky calcium dust cloud + golden pearl sparks + crosshair hit-marker X + FOV kick!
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
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        [Header("5 Tools — Gritty Early Start -> Instant-Pop High-Volume Shredding!")]
        [SerializeField] private ToolSpec[] tiers =
        {
            new() { ShortLabel = "Putty",  Range = 3.6f,  Radius = 0.26f, DamagePerTick = 0.50f, TickInterval = 0.28f, StrokeIntensity = 1.00f, ShakeTrauma = 0.22f },
            new() { ShortLabel = "Wide",   Range = 4.4f,  Radius = 0.56f, DamagePerTick = 1.80f, TickInterval = 0.22f, StrokeIntensity = 1.15f, ShakeTrauma = 0.26f },
            new() { ShortLabel = "Vacuum", Range = 8.8f,  Radius = 2.60f, DamagePerTick = 0.35f, TickInterval = 0.12f, StrokeIntensity = 0.40f, ShakeTrauma = 0.10f },
            new() { ShortLabel = "Jet",    Range = 11.5f, Radius = 1.75f, DamagePerTick = 7.50f, TickInterval = 0.16f, StrokeIntensity = 0.65f, ShakeTrauma = 0.26f },
            new() { ShortLabel = "Blast",  Range = 28.0f, Radius = 3.80f, DamagePerTick = 38.0f, TickInterval = 0.52f, StrokeIntensity = 1.35f, ShakeTrauma = 0.50f }
        };

        private struct BlastCanister
        {
            public Transform Visual;
            public Vector3 Velocity;
            public float Age;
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
        private float _fovKick;
        private Vector3 _restPos;
        private Quaternion _restRot;

        // Multi-layer Juice Particle Systems (Shell Shards + Chalky Dust Mist + Golden Sparkles!)
        private ParticleSystem _shardParticles;
        private ParticleSystem _dustMistParticles;
        private Material _shardMat;
        private Material _dustMat;
        private Material _canisterMat;

        public int CurrentTierIndex => _currentTierIndex;
        public int TierCount => tiers.Length;
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public int AimedBayIndex { get; private set; } = -1;
        public float HitMarkerAlpha { get; private set; }
        public bool LastHitWasBreak { get; private set; }

        public string GetShortLabel(int i) => tiers[Mathf.Clamp(i, 0, tiers.Length - 1)].ShortLabel;
        public ToolSpec GetToolSpec(int i) => tiers[Mathf.Clamp(i, 0, tiers.Length - 1)];

        public void WireReferences(
            HarborPlayerController controller,
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            Transform pivot,
            GameObject[] visuals,
            HarborVitalsAndBag vitals = null)
        {
            playerController = controller;
            vitalsAndBag = vitals;
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            toolVisualPivot = pivot;
            tierVisuals = visuals;
        }

        private void Awake()
        {
            if (vitalsAndBag == null) vitalsAndBag = GetComponent<HarborVitalsAndBag>();
            if (InputSystem.actions != null) _attackAction = InputSystem.actions.FindAction("Player/Attack");
            CreateJuiceParticles();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null)
            {
                _canisterMat = new Material(sh);
                _canisterMat.SetColor("_BaseColor", new Color(1.0f, 0.52f, 0.12f));
                _canisterMat.EnableKeyword("_EMISSION");
                _canisterMat.SetColor("_EmissionColor", new Color(1.0f, 0.45f, 0.08f) * 1.4f);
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
            if (_shardParticles != null) Destroy(_shardParticles.gameObject);
            if (_dustMistParticles != null) Destroy(_dustMistParticles.gameObject);
            if (_shardMat != null) Destroy(_shardMat);
            if (_dustMat != null) Destroy(_dustMat);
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

            if (HitMarkerAlpha > 0f) HitMarkerAlpha = Mathf.Max(0f, HitMarkerAlpha - Time.unscaledDeltaTime * 4.8f);
            if (_fovKick > 0f)
            {
                _fovKick = Mathf.Max(0f, _fovKick - Time.unscaledDeltaTime * 16f);
                if (playerController != null && playerController.PlayerCamera != null)
                    playerController.PlayerCamera.fieldOfView = 82f + _fovKick;
            }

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
            bool hitSurface = Physics.SphereCast(ray, 0.18f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, Mathf.Max(0.42f, rad * 0.90f), maxBay, out float hp01, out int bayIdx);
                AimedBarnacleHp01 = hp01;
                AimedBayIndex = bayIdx;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Mouse mouse = Mouse.current;
            bool holding = (mouse != null && mouse.leftButton.isPressed) || (_attackAction != null && _attackAction.IsPressed());
            _isHoldingScrape = holding;
            _wasScrapingSurface = holding && hitSurface;

            if (_currentTierIndex == 2 && holding && pickupSystem != null)
            {
                Vector3 nozzle = cam.transform.position + cam.transform.forward * 0.65f + Vector3.down * 0.15f;
                int sucked = pickupSystem.VacuumPullCone(nozzle, cam.transform.forward, spec.Range, rad, Time.deltaTime);
                if (sucked > 0 && playerController != null) playerController.AddTrauma(0.05f);
            }

            float hasteMult = vitalsAndBag != null ? vitalsAndBag.DrinkScrapeSpeedMult : 1f;
            _tickCooldown -= Time.deltaTime * hasteMult;
            if (!holding || _tickCooldown > 0f) return;

            _tickCooldown = spec.TickInterval;
            _scrapeStrokePhase = 0.001f;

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
                _popFlickTimer = 0.16f;
                HitMarkerAlpha = 1f;
                LastHitWasBreak = true;
                _fovKick = Mathf.Min(3.4f, _fovKick + (hitPearl ? 2.4f : 1.35f));

                EmitJuiceBurst(hit.point, hit.normal, Mathf.Clamp(10 + destroyed * 3, 14, 34), hitPearl, isBreak: true);
                if (pickupSystem != null) pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma + (hitPearl ? 0.22f : 0f));
            }
            else if (AimingAtBarnacle)
            {
                // Crunchy crack feedback even before barnacle breaks off!
                HitMarkerAlpha = 0.62f;
                LastHitWasBreak = false;
                EmitJuiceBurst(hit.point, hit.normal, 7, false, isBreak: false);
                if (playerController != null) playerController.AddTrauma(spec.ShakeTrauma * 0.45f);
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

            _canisters.Add(new BlastCanister { Visual = go.transform, Velocity = forward * 24f + Vector3.up * 2.8f, Age = 0f });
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
                            pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                    }

                    EmitJuiceBurst(blastPos, blastNorm, 48, true, isBreak: true);
                    pickupSystem?.PlayBlastBoom();
                    _fovKick = 4.2f;

                    if (playerController != null)
                    {
                        Vector3 toPlayer = playerController.transform.position - blastPos;
                        float dist = toPlayer.magnitude;
                        if (dist < 4.5f)
                        {
                            float boost = Mathf.Lerp(14.0f, 4.0f, dist / 4.5f);
                            playerController.AddImpulse((toPlayer.normalized * 0.45f + Vector3.up * 0.95f).normalized * boost);
                        }
                        playerController.AddTrauma(0.60f);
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
                float speed = Mathf.Lerp(5.4f, 7.6f, _currentTierIndex / 4f);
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
                        pushForward = Mathf.Lerp(0.05f, 0.24f, s);
                        scoopUp = Mathf.Lerp(-0.055f, 0.050f, s);
                        pitchDip = Mathf.Lerp(18f, -12f, s);
                        yawSweep = Mathf.Lerp(6f, -14f, s);
                        rollTilt = Mathf.Lerp(-8f, 12f, s);
                    }
                    else
                    {
                        float u = (p - 0.72f) / 0.28f;
                        float flick = Mathf.Sin(u * Mathf.PI);
                        pushForward = Mathf.Lerp(0.24f, 0f, u);
                        scoopUp = Mathf.Lerp(0.050f, 0f, u) + flick * 0.05f;
                        pitchDip = Mathf.Lerp(-12f, 0f, u) - flick * 16f;
                        yawSweep = Mathf.Lerp(-14f, 0f, u);
                        rollTilt = Mathf.Lerp(12f, 0f, u);
                    }
                    offset += new Vector3(-yawSweep * 0.004f * intensity, scoopUp * intensity, pushForward * intensity);
                    rotEuler += new Vector3(pitchDip * intensity, yawSweep * intensity, rollTilt * intensity);
                }
                if (_wasScrapingSurface && AimingAtBarnacle)
                {
                    offset.x += Mathf.Sin(Time.time * 82f) * 0.011f;
                    offset.y += Mathf.Cos(Time.time * 96f) * 0.009f;
                }
                if (_popFlickTimer > 0f)
                {
                    float f = _popFlickTimer / 0.16f;
                    offset.y += f * 0.032f;
                    rotEuler.x -= f * 10f;
                }
            }
            else
            {
                float press = _isHoldingScrape ? 1f : 0f;
                float vib = _isHoldingScrape ? Mathf.Sin(Time.time * 72f) * 0.012f : 0f;
                float kick = Mathf.Sin(_scrapeStrokePhase * Mathf.PI) * spec.StrokeIntensity;
                offset += new Vector3(vib, press * 0.015f - kick * 0.025f, _currentTierIndex == 2 ? press * 0.06f : -kick * 0.11f);
                rotEuler += new Vector3(-kick * 16f, vib * 150f, 0f);
            }

            float lerp = 1f - Mathf.Exp(-26f * dt);
            toolVisualPivot.localPosition = Vector3.Lerp(toolVisualPivot.localPosition, _restPos + offset, lerp);
            toolVisualPivot.localRotation = Quaternion.Slerp(toolVisualPivot.localRotation, Quaternion.Normalize(_restRot * Quaternion.Euler(rotEuler)), lerp);
        }

        private void CreateJuiceParticles()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");

            // Layer 1: Flying Crunchy Shell Shards (spinning faceted chunks!)
            var go1 = new GameObject("ScrapeShellShards_FX");
            _shardParticles = go1.AddComponent<ParticleSystem>();
            var m1 = _shardParticles.main;
            m1.playOnAwake = false; m1.loop = false;
            m1.simulationSpace = ParticleSystemSimulationSpace.World;
            m1.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
            m1.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 6.2f);
            m1.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
            m1.startRotation3D = true;
            m1.gravityModifier = 1.25f;
            m1.maxParticles = 450;
            var em1 = _shardParticles.emission; em1.enabled = false;
            var s1 = _shardParticles.shape; s1.shapeType = ParticleSystemShapeType.Hemisphere; s1.radius = 0.22f;
            var sol1 = _shardParticles.sizeOverLifetime; sol1.enabled = true; sol1.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r1 = go1.GetComponent<ParticleSystemRenderer>();
            r1.renderMode = ParticleSystemRenderMode.Mesh;
            GameObject tc = GameObject.CreatePrimitive(PrimitiveType.Cube); r1.mesh = tc.GetComponent<MeshFilter>().sharedMesh; Destroy(tc);
            _shardMat = new Material(urpLit); _shardMat.SetColor("_BaseColor", new Color(0.96f, 0.94f, 0.88f, 1f));
            r1.sharedMaterial = _shardMat;

            // Layer 2: Puffing Chalky Calcium Dust Cloud (tactile impact mist!)
            var go2 = new GameObject("ScrapeCalciumDust_FX");
            _dustMistParticles = go2.AddComponent<ParticleSystem>();
            var m2 = _dustMistParticles.main;
            m2.playOnAwake = false; m2.loop = false;
            m2.simulationSpace = ParticleSystemSimulationSpace.World;
            m2.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            m2.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            m2.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            m2.gravityModifier = -0.18f; // rises gently like dust!
            m2.maxParticles = 240;
            var em2 = _dustMistParticles.emission; em2.enabled = false;
            var s2 = _dustMistParticles.shape; s2.shapeType = ParticleSystemShapeType.Sphere; s2.radius = 0.20f;
            var sol2 = _dustMistParticles.sizeOverLifetime; sol2.enabled = true; sol2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
            var r2 = go2.GetComponent<ParticleSystemRenderer>();
            r2.renderMode = ParticleSystemRenderMode.Mesh;
            GameObject ts = GameObject.CreatePrimitive(PrimitiveType.Sphere); r2.mesh = ts.GetComponent<MeshFilter>().sharedMesh; Destroy(ts);
            _dustMat = new Material(urpLit); _dustMat.SetColor("_BaseColor", new Color(0.98f, 0.96f, 0.90f, 0.85f));
            r2.sharedMaterial = _dustMat;
        }

        private void EmitJuiceBurst(Vector3 point, Vector3 normal, int count, bool isPearl, bool isBreak)
        {
            Vector3 n = normal.sqrMagnitude > 0.001f ? normal : Vector3.up;
            Quaternion q = Quaternion.LookRotation(n);

            if (_shardParticles != null)
            {
                _shardParticles.transform.position = point + n * 0.06f;
                _shardParticles.transform.rotation = q;
                var main = _shardParticles.main;
                main.startColor = isPearl
                    ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.25f), new Color(1f, 0.98f, 0.70f))
                    : (isBreak
                        ? new ParticleSystem.MinMaxGradient(new Color(0.98f, 0.96f, 0.90f), new Color(0.78f, 0.84f, 0.86f))
                        : new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.88f, 0.82f), new Color(0.72f, 0.70f, 0.65f)));
                _shardParticles.Emit(count);
            }

            if (_dustMistParticles != null)
            {
                _dustMistParticles.transform.position = point + n * 0.10f;
                _dustMistParticles.transform.rotation = q;
                _dustMistParticles.Emit(isBreak ? Mathf.Max(5, count / 3) : 3);
            }
        }
    }
}
