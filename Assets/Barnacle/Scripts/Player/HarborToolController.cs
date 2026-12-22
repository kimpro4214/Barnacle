using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Player
{
    public class HarborToolController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private Transform toolVisualPivot;
        [SerializeField] private GameObject[] tierVisuals;
        [SerializeField] private LayerMask scrapeSurfaceMask = ~0;

        private WorkToolView _view;
        private float _collectCooldown;
        private float _collectDuration;
        private int _shown = -1;
        public int LastRemoved { get; private set; }
        public double LastGathered { get; private set; }
        public int StrokeVersion { get; private set; }

        private InputAction _attackAction;
        private readonly List<ScrapedBarnacleDrop> _dropsBuffer = new(26000);

        private int _currentTierIndex;
        private float _tickCooldown;
        private float _scrapeStrokePhase;
        private bool _isHoldingScrape;
        private bool _wasScrapingSurface;
        private float _popFlickTimer;
        private float _fovKick;
        private Vector3 _restPos;
        private Quaternion _restRot;

        // 4-Layer Reference-Based Barnacle Scraping VFX:
        // 1) Two-tone 3D broken barnacle cone walls, sharp calcite splinters & fouled calcium base-plate flakes
        // 2) High-drag fine angular calcite micro-grit
        // 3) Irregular non-circular chalky calcium dust wisps
        // 4) Rebounding pressurized hydro-jet splash streaks (Pressure Jet & Deck Washer)
        private ParticleSystem _shardParticles;
        private ParticleSystem _gritParticles;
        private ParticleSystem _dustMistParticles;
        private ParticleSystem _hydroSprayParticles;
        private Material _shardMat;
        private Material _dustMat;
        private Material _sprayMat;
        private Texture2D _dustWispTex;
        private Texture2D _sprayDropTex;
        private Mesh[] _shellFragments;
        private Mesh[] _gritFragments;

        public int CurrentTierIndex => _currentTierIndex;
        public int TierCount => WorkshopCatalog.Scrapers;
        public bool AimingAtBarnacle { get; private set; }
        public float AimedBarnacleHp01 { get; private set; } = 1f;
        public int AimedBayIndex { get; private set; } = -1;
        public float HitMarkerAlpha { get; private set; }
        public bool LastHitWasBreak { get; private set; }

        public Transform EquipmentModel(int index) =>
            index < 2 ? tierVisuals[index].transform : _view?.Model(index);

        public string GetShortLabel(int i) => WorkshopCatalog.Current.gear[i].Tag;
        public WorkshopCatalog.Gear GetToolSpec(int i) => economy.Gear(i);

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
        }

        private void Start()
        {
            if (toolVisualPivot != null)
            {
                _view = new WorkToolView(toolVisualPivot);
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
            if (_gritParticles != null) Destroy(_gritParticles.gameObject);
            if (_dustMistParticles != null) Destroy(_dustMistParticles.gameObject);
            if (_hydroSprayParticles != null) Destroy(_hydroSprayParticles.gameObject);
            if (_shardMat != null) Destroy(_shardMat);
            if (_dustMat != null) Destroy(_dustMat);
            if (_sprayMat != null) Destroy(_sprayMat);
            if (_dustWispTex != null) Destroy(_dustWispTex);
            if (_sprayDropTex != null) Destroy(_sprayDropTex);
            if (_shellFragments != null)
                foreach (var mesh in _shellFragments) if (mesh != null) Destroy(mesh);
            _view?.Dispose();
        }

        private void HandleToolUnlocked(int tier) => TryEquipTier(tier);

        public bool TryEquipTier(int index)
        {
            if (index < 0 || index >= WorkshopCatalog.Scrapers) return false;
            if (economy != null && !economy.IsToolUnlocked(index)) return false;
            _currentTierIndex = index;
            ApplyToolVisual();
            return true;
        }

        private void ApplyToolVisual()
        {
            int index = _collectCooldown > 0 && economy != null ? economy.CollectorIndex : _currentTierIndex;
            if (_shown == index || tierVisuals == null) return;
            _shown = index;
            _view?.Show(index);
            for (int i = 0; i < tierVisuals.Length; i++)
                if (tierVisuals[i] != null) tierVisuals[i].SetActive(i < 2 && i == index);
        }

        private void Update()
        {
            _collectCooldown = Mathf.Max(0, _collectCooldown - Time.deltaTime);
            ApplyToolVisual();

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
                bool shouldShow = !blocked;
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
                    for (int step = 1; step <= WorkshopCatalog.Scrapers; step++)
                        if (TryEquipTier((_currentTierIndex + dir * step + WorkshopCatalog.Scrapers) % WorkshopCatalog.Scrapers)) break;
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

            if (economy == null) return;
            var spec = economy.Gear(_currentTierIndex);
            float dmg = spec.Power * economy.ZonePowerBonus;
            float rad = spec.Radius;
            int maxBay = economy != null ? economy.MaxUnlockedBayIndex : 0;

            Camera cam = playerController.PlayerCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            bool hitSurface = Physics.SphereCast(ray, 0.18f, out RaycastHit hit, spec.Range, scrapeSurfaceMask, QueryTriggerInteraction.Ignore);

            if (hitSurface)
            {
                AimingAtBarnacle = barnacleField.HasBarnacleNear(hit.point, rad, maxBay, out float hp01, out int bayIdx);
                AimedBarnacleHp01 = hp01;
                AimedBayIndex = bayIdx;
            }

            if (Cursor.lockState != CursorLockMode.Locked) return;

            Mouse mouse = Mouse.current;
            bool gather = mouse?.rightButton.isPressed == true || Gamepad.current?.leftTrigger.isPressed == true;
            if (gather || _collectCooldown > 0)
            {
                var collector = economy.Gear(economy.CollectorIndex);
                _view?.SetPerformance(collector.Radius,1f/collector.Interval);
                if (_collectCooldown <= 0 && pickupSystem != null)
                {
                    _collectDuration = _collectCooldown = collector.Interval;
                    double taken = pickupSystem.CollectStroke(ray, collector.Range, collector.Radius, collector.Capacity, vitalsAndBag);
                    if (taken > 0) { LastGathered = taken; StrokeVersion++; }
                    ApplyToolVisual();
                }
                return;
            }

            _view?.SetPerformance(spec.Radius,1f/spec.Interval);
            bool holding = mouse?.leftButton.isPressed == true || Gamepad.current?.rightTrigger.isPressed == true ||
                           (_attackAction != null && _attackAction.IsPressed());
            _isHoldingScrape = holding;
            _wasScrapingSurface = holding && hitSurface;
            if (holding && _currentTierIndex >= 3)
                _view?.Target(hitSurface ? hit.point : ray.GetPoint(spec.Range));
            float hasteMult = vitalsAndBag != null ? vitalsAndBag.DrinkScrapeSpeedMult : 1f;
            _tickCooldown -= Time.deltaTime * hasteMult;
            if (!holding || _tickCooldown > 0f) return;

            _tickCooldown = spec.Interval;
            _scrapeStrokePhase = 0.001f;

            if (!hitSurface) return;

            int destroyed = barnacleField.Scrape(hit.point, rad, dmg, maxBay, _dropsBuffer, out bool hitPearl, precision: _currentTierIndex == 0);
            if (destroyed > 0)
            {
                LastRemoved = destroyed;
                StrokeVersion++;
                _popFlickTimer = 0.16f;
                HitMarkerAlpha = 1f;
                LastHitWasBreak = true;
                _fovKick = Mathf.Min(3.4f, _fovKick + (hitPearl ? 2.4f : 1.35f));

                EmitJuiceBurst(hit.point,hit.normal,Mathf.Clamp(Mathf.RoundToInt(12+18*Mathf.Log10(1+destroyed)),14,76),hitPearl,isBreak:true);
                if (pickupSystem != null) pickupSystem.SpawnScrapedDrops(_dropsBuffer, hitPearl, playAudio: true);
                if (playerController != null) playerController.AddTrauma(0.20f + (hitPearl ? 0.22f : 0f));
            }
            else if (AimingAtBarnacle)
            {
                // Crunchy crack feedback even before barnacle breaks off!
                HitMarkerAlpha = 0.62f;
                LastHitWasBreak = false;
                EmitJuiceBurst(hit.point, hit.normal, 7, false, isBreak: false);
                pickupSystem?.PlayToolContact(_currentTierIndex);
                if (playerController != null) playerController.AddTrauma(0.20f * 0.45f);
            }
        }

        private void UpdateToolAnim()
        {
            if (toolVisualPivot == null || !toolVisualPivot.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            _view?.Animate(_isHoldingScrape || (_collectCooldown>0 && economy.CollectorIndex==7),dt);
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

            if (_collectCooldown > 0)
            {
                float phase = 1 - _collectCooldown / _collectDuration;
                float reach = Mathf.Sin(phase * Mathf.PI);
                float lift = -Mathf.Sin(phase * Mathf.PI * 2);
                float amount = economy.CollectorIndex == 7 ? .18f : 1f;
                offset += amount * new Vector3(-.18f * reach, .085f * lift, .24f * reach);
                rotEuler += amount * new Vector3(-24 * lift, -12 * reach, 15 * lift);
            }
            else if (_currentTierIndex <= 1)
            {
                float p = _scrapeStrokePhase;
                float intensity = 1f;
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
                float kick = Mathf.Sin(_scrapeStrokePhase * Mathf.PI) * 1f;
                offset += new Vector3(vib, press * 0.015f - kick * 0.025f, _currentTierIndex == 2 ? press * 0.06f : -kick * 0.11f);
                rotEuler += new Vector3(-kick * 16f, vib * 150f, 0f);
            }

            float lerp = 1f - Mathf.Exp(-26f * dt);
            toolVisualPivot.localPosition = Vector3.Lerp(toolVisualPivot.localPosition, _restPos + offset, lerp);
            toolVisualPivot.localRotation = Quaternion.Slerp(toolVisualPivot.localRotation, Quaternion.Normalize(_restRot * Quaternion.Euler(rotEuler)), lerp);
        }

        private void CreateJuiceParticles()
        {
            // 4 anatomically distinct non-round 3D barnacle fracture meshes:
            // [0] Curved ribbed barnacle cone wall wedge (bright outer ribs + dark concave inner shell)
            // [1] Sharp elongated calcite splinter dagger (high aspect ratio, jagged spine)
            // [2] Broken volcano aperture rim crescent (jagged C-shaped lip teeth)
            // [3] Flat irregular calcified base-plate flake (chalk-white ring + dark bio-fouled underside)
            _shellFragments = new[]
            {
                CreateRibbedConeWedgeMesh(),
                CreateSharpCalciteSplinterMesh(),
                CreateVolcanoRimCrescentMesh(),
                CreateCalcifiedBaseRingArcMesh()
            };
            _gritFragments = new[] { _shellFragments[1], _shellFragments[3] };

            Shader vertexLit = Resources.Load<Shader>("MaritimeVertexLit") ??
                               Shader.Find("Barnacle/MaritimeVertexLit") ??
                               Shader.Find("Universal Render Pipeline/Lit");
            Shader particleAlpha = Resources.Load<Shader>("MaritimeParticleAlpha") ??
                                   Shader.Find("Barnacle/MaritimeParticleAlpha") ??
                                   vertexLit;

            _shardMat = new Material(vertexLit) { name = "BarnacleShellFragments_Mat" };
            _shardMat.SetColor("_BaseColor", Color.white);
            _shardMat.SetFloat("_Smoothness", 0.34f);

            _dustWispTex = CreateIrregularDustWispTexture();
            _dustMat = new Material(particleAlpha) { name = "BarnacleChalkWisp_Mat" };
            _dustMat.SetTexture("_MainTex", _dustWispTex);
            _dustMat.SetColor("_BaseColor", Color.white);

            _sprayDropTex = CreateHydroSplatterTexture();
            _sprayMat = new Material(particleAlpha) { name = "BarnacleHydroSpray_Mat" };
            _sprayMat.SetTexture("_MainTex", _sprayDropTex);
            _sprayMat.SetColor("_BaseColor", Color.white);

            _shardParticles = CreateMeshFragmentEmitter("ScrapeShellShards_3D", _shardMat, _shellFragments, fineGrit: false);
            _gritParticles = CreateMeshFragmentEmitter("ScrapeCalciteGrit_3D", _shardMat, _gritFragments, fineGrit: true);
            _dustMistParticles = CreateChalkWispEmitter("ScrapeChalkDustWisp_FX", _dustMat);
            _hydroSprayParticles = CreateHydroSprayEmitter("ScrapeHydroJetSpray_FX", _sprayMat);
        }

        private static ParticleSystem CreateMeshFragmentEmitter(string name, Material material, Mesh[] meshes, bool fineGrit)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = fineGrit ? 0.34f : 0.68f;
            main.startSpeed = 0f;
            main.startSize = fineGrit ? 0.026f : 0.115f;
            main.startRotation3D = true;
            main.gravityModifier = fineGrit ? 0.92f : 1.48f;
            main.maxParticles = fineGrit ? 260 : 320;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            if (fineGrit)
            {
                var drag = particles.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.limit = 1.6f;
                drag.dampen = 0.24f;
            }

            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(fineGrit ? -13f : -9f, fineGrit ? 13f : 9f);
            spin.y = new ParticleSystem.MinMaxCurve(fineGrit ? -11f : -7f, fineGrit ? 11f : 7f);
            spin.z = new ParticleSystem.MinMaxCurve(fineGrit ? -15f : -11f, fineGrit ? 15f : 11f);

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.74f, 0.96f), new Keyframe(1f, 0f)));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.enableGPUInstancing = false;
            renderer.SetMeshes(meshes);
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color
            });
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return particles;
        }

        private static ParticleSystem CreateChalkWispEmitter(string name, Material material)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.36f;
            main.startSpeed = 0f;
            main.startSize = 0.14f;
            main.gravityModifier = -0.08f;
            main.maxParticles = 96;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.55f;
            drag.dampen = 0.36f;

            var rot = particles.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.62f), new Keyframe(0.45f, 1.12f), new Keyframe(1f, 1.42f)));

            var col = particles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.90f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.16f), new GradientAlphaKey(0.42f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.enableGPUInstancing = false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV
            });
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return particles;
        }

        private static ParticleSystem CreateHydroSprayEmitter(string name, Material material)
        {
            var particles = new GameObject(name).AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.30f;
            main.startSpeed = 0f;
            main.startSize = 0.13f;
            main.gravityModifier = 1.05f;
            main.maxParticles = 180;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 2.2f;
            drag.dampen = 0.20f;

            var col = particles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.78f, 0.95f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.enableGPUInstancing = false;
            renderer.velocityScale = 0.058f;
            renderer.lengthScale = 2.25f;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV
            });
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return particles;
        }

        private static void AddFacetedTri(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            n = n.sqrMagnitude > 1e-7f ? n.normalized : Vector3.up;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            cols.Add(ca); cols.Add(cb); cols.Add(cc);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static void AddFacetedQuad(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color cab, Color ccd)
        {
            AddFacetedTri(verts, norms, cols, tris, a, b, c, cab, cab, ccd);
            AddFacetedTri(verts, norms, cols, tris, a, c, d, cab, ccd, ccd);
        }

        private static Mesh FinishFragmentMesh(string name, List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris)
        {
            // Unity's ParticleSystem CPU mesh batcher reads vertex colors strictly as Color32 (UNorm8x4).
            var cols32 = new Color32[cols.Count];
            for (int i = 0; i < cols.Count; i++) cols32[i] = cols[i];
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols32);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // [0] Curved 115-degree broken acorn-barnacle cone wall with bright outer ribs & dark inner shell cavity
        private static Mesh CreateRibbedConeWedgeMesh()
        {
            var v = new List<Vector3>(96); var n = new List<Vector3>(96); var c = new List<Color>(96); var t = new List<int>(96);
            const int segs = 4;
            Vector3[] outBot = new Vector3[segs + 1], outTop = new Vector3[segs + 1];
            Vector3[] inBot = new Vector3[segs + 1], inTop = new Vector3[segs + 1];
            float[] topJagged = { 0.36f, 0.56f, 0.44f, 0.62f, 0.30f };
            float[] botJagged = { -0.34f, -0.44f, -0.36f, -0.46f, -0.28f };

            for (int i = 0; i <= segs; i++)
            {
                float ang = Mathf.Lerp(-1.02f, 1.02f, i / (float)segs);
                float rib = (i % 2 == 0) ? 1.14f : 0.88f;
                float rBot = 0.62f * rib, rTop = 0.34f * rib;
                Vector2 dir = new(Mathf.Sin(ang), Mathf.Cos(ang));
                outBot[i] = new Vector3(dir.x * rBot, botJagged[i], dir.y * rBot - 0.34f);
                outTop[i] = new Vector3(dir.x * rTop, topJagged[i], dir.y * rTop - 0.20f);
                inBot[i] = new Vector3(dir.x * (rBot - 0.13f), botJagged[i] + 0.03f, dir.y * (rBot - 0.13f) - 0.34f);
                inTop[i] = new Vector3(dir.x * (rTop - 0.09f), topJagged[i] - 0.02f, dir.y * (rTop - 0.09f) - 0.20f);
            }

            Color ribBright = new(1.00f, 0.99f, 0.95f, 1f);
            Color ribBase = new(0.82f, 0.79f, 0.73f, 1f);
            Color snapEdge = new(1.00f, 1.00f, 0.98f, 1f);
            Color cavityDark = new(0.32f, 0.35f, 0.38f, 1f);

            for (int i = 0; i < segs; i++)
            {
                Color outerC = (i % 2 == 0) ? ribBright : ribBase;
                AddFacetedQuad(v, n, c, t, outBot[i], outBot[i + 1], outTop[i + 1], outTop[i], ribBase, outerC);
                AddFacetedQuad(v, n, c, t, inBot[i + 1], inBot[i], inTop[i], inTop[i + 1], cavityDark, cavityDark);
                AddFacetedQuad(v, n, c, t, outTop[i], outTop[i + 1], inTop[i + 1], inTop[i], snapEdge, cavityDark);
                AddFacetedQuad(v, n, c, t, inBot[i], inBot[i + 1], outBot[i + 1], outBot[i], cavityDark, snapEdge);
            }
            AddFacetedQuad(v, n, c, t, inBot[0], outBot[0], outTop[0], inTop[0], snapEdge, snapEdge);
            AddFacetedQuad(v, n, c, t, outBot[segs], inBot[segs], inTop[segs], outTop[segs], snapEdge, snapEdge);
            return FinishFragmentMesh("BarnacleConeWallWedge", v, n, c, t);
        }

        // [1] Elongated jagged calcite splinter (high aspect ratio ~3:1 so it NEVER reads as round)
        private static Mesh CreateSharpCalciteSplinterMesh()
        {
            var v = new List<Vector3>(36); var n = new List<Vector3>(36); var c = new List<Color>(36); var t = new List<int>(36);
            Vector3 tipTop = new(0.06f, 0.74f, 0.03f);
            Vector3 tipBot = new(-0.08f, -0.72f, -0.04f);
            Vector3 midL = new(-0.26f, 0.08f, 0.06f);
            Vector3 midR = new(0.24f, -0.14f, 0.05f);
            Vector3 spineF = new(0.02f, 0.02f, 0.21f);
            Vector3 backC = new(-0.02f, -0.04f, -0.11f);

            Color bright = new(1.00f, 0.99f, 0.96f, 1f);
            Color mid = new(0.86f, 0.84f, 0.78f, 1f);
            Color inner = new(0.46f, 0.48f, 0.46f, 1f);

            AddFacetedTri(v, n, c, t, tipTop, midL, spineF, bright, mid, bright);
            AddFacetedTri(v, n, c, t, tipTop, spineF, midR, bright, bright, mid);
            AddFacetedTri(v, n, c, t, spineF, midL, tipBot, bright, mid, bright);
            AddFacetedTri(v, n, c, t, spineF, tipBot, midR, bright, bright, mid);
            AddFacetedTri(v, n, c, t, tipTop, backC, midL, bright, inner, mid);
            AddFacetedTri(v, n, c, t, tipTop, midR, backC, bright, mid, inner);
            AddFacetedTri(v, n, c, t, backC, tipBot, midL, inner, bright, mid);
            AddFacetedTri(v, n, c, t, backC, midR, tipBot, inner, mid, bright);
            return FinishFragmentMesh("BarnacleCalciteSplinter", v, n, c, t);
        }

        // [2] Jagged V-crescent broken off a barnacle volcano's toothed upper aperture
        private static Mesh CreateVolcanoRimCrescentMesh()
        {
            var v = new List<Vector3>(72); var n = new List<Vector3>(72); var c = new List<Color>(72); var t = new List<int>(72);
            Vector3[] front =
            {
                new(-0.58f, -0.18f, 0.06f),
                new(-0.34f,  0.46f, 0.14f),
                new(-0.04f,  0.14f, 0.18f),
                new( 0.28f,  0.54f, 0.12f),
                new( 0.56f, -0.12f, 0.04f),
                new( 0.16f, -0.32f, 0.08f),
                new(-0.22f, -0.28f, 0.09f)
            };
            Vector3 depth = new(0f, -0.04f, -0.16f);
            Color outer = new(0.97f, 0.95f, 0.90f, 1f);
            Color tooth = new(1.00f, 1.00f, 0.98f, 1f);
            Color throat = new(0.28f, 0.31f, 0.35f, 1f);

            int[][] tris2D = { new[]{0,1,6}, new[]{1,2,6}, new[]{2,5,6}, new[]{2,3,5}, new[]{3,4,5} };
            foreach (var tri in tris2D)
            {
                AddFacetedTri(v, n, c, t, front[tri[0]], front[tri[1]], front[tri[2]], outer, tooth, outer);
                AddFacetedTri(v, n, c, t, front[tri[2]] + depth, front[tri[1]] + depth, front[tri[0]] + depth, throat, throat, throat);
            }
            for (int i = 0; i < front.Length; i++)
            {
                int nx = (i + 1) % front.Length;
                AddFacetedQuad(v, n, c, t, front[nx], front[i], front[i] + depth, front[nx] + depth, tooth, throat);
            }
            return FinishFragmentMesh("BarnacleRimCrescent", v, n, c, t);
        }

        // [3] Curved white calcified base-ring scar chip pried off the hull (bright white calcium ring top, bio-fouled dark underside)
        private static Mesh CreateCalcifiedBaseRingArcMesh()
        {
            var v = new List<Vector3>(96); var n = new List<Vector3>(96); var c = new List<Color>(96); var t = new List<int>(96);
            const int segs = 4;
            Vector3[] outer = new Vector3[segs + 1];
            Vector3[] inner = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float ang = Mathf.Lerp(-1.35f, 1.35f, i / (float)segs);
                float jagOut = (i % 2 == 0) ? 0.64f : 0.54f;
                float jagIn = (i % 2 == 0) ? 0.24f : 0.31f;
                outer[i] = new Vector3(Mathf.Cos(ang) * jagOut, Mathf.Sin(ang) * jagOut, 0.045f);
                inner[i] = new Vector3(Mathf.Cos(ang) * jagIn, Mathf.Sin(ang) * jagIn, 0.055f);
            }
            Vector3 thick = new(0f, 0f, -0.095f);
            Color chalkRing = new(1.00f, 0.99f, 0.96f, 1f);
            Color chalkEdge = new(0.91f, 0.89f, 0.83f, 1f);
            Color fouledBase = new(0.26f, 0.32f, 0.24f, 1f);

            for (int i = 0; i < segs; i++)
            {
                AddFacetedQuad(v, n, c, t, inner[i], outer[i], outer[i + 1], inner[i + 1], chalkEdge, chalkRing);
                AddFacetedQuad(v, n, c, t, outer[i] + thick, inner[i] + thick, inner[i + 1] + thick, outer[i + 1] + thick, fouledBase, fouledBase);
                AddFacetedQuad(v, n, c, t, outer[i + 1], outer[i], outer[i] + thick, outer[i + 1] + thick, chalkRing, fouledBase);
                AddFacetedQuad(v, n, c, t, inner[i], inner[i + 1], inner[i + 1] + thick, inner[i] + thick, chalkEdge, fouledBase);
            }
            AddFacetedQuad(v, n, c, t, outer[0], inner[0], inner[0] + thick, outer[0] + thick, chalkRing, fouledBase);
            AddFacetedQuad(v, n, c, t, inner[segs], outer[segs], outer[segs] + thick, inner[segs] + thick, chalkRing, fouledBase);
            return FinishFragmentMesh("BarnacleCalciumBaseRingArc", v, n, c, t);
        }

        // Non-circular multi-lobed irregular chalk-dust wisp + micro-specks texture
        private static Texture2D CreateIrregularDustWispTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "IrregularChalkDustWisp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            Vector2[] lobes =
            {
                new(-0.22f,  0.08f), new( 0.26f, -0.12f), new(-0.04f, -0.26f),
                new( 0.14f,  0.24f), new(-0.34f, -0.18f), new( 0.35f,  0.14f)
            };
            float[] radii = { 0.36f, 0.30f, 0.28f, 0.26f, 0.20f, 0.19f };

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                Vector2 p = new(u, v);

                float density = 0f;
                for (int l = 0; l < lobes.Length; l++)
                {
                    Vector2 d = p - lobes[l];
                    // Asymmetric stretched lobe so it never forms a round circle
                    float angle = l * 1.15f;
                    float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                    Vector2 rot = new(d.x * ca - d.y * sa, (d.x * sa + d.y * ca) * 1.55f);
                    float falloff = Mathf.Clamp01(1f - rot.magnitude / radii[l]);
                    density = Mathf.Max(density, falloff * falloff);
                }

                float rawSin = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
                float hash = rawSin - Mathf.Floor(rawSin);
                float grain = 0.72f + 0.28f * hash;
                float edgeMask = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 3.2f);
                float speck = (hash > 0.965f && p.sqrMagnitude < 0.72f) ? 0.55f * edgeMask : 0f;
                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(density * grain * 0.52f, speck) * edgeMask * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 252, 244, alpha);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        // Sharp irregular water-jet droplet streak & foam splatter texture
        private static Texture2D CreateHydroSplatterTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HydroSpraySplatter",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                // Teardrop / tapered streak shape with irregular breakup
                float width = Mathf.Lerp(0.22f, 0.58f, (u + 1f) * 0.5f);
                float streak = Mathf.Clamp01(1f - Mathf.Abs(v) / width) * Mathf.Clamp01(1f - Mathf.Abs(u));
                float breakup = 0.65f + 0.35f * Mathf.Sin(u * 9.5f + v * 7.2f);
                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(streak * streak * breakup * 255f), 0, 255);
                pixels[y * size + x] = new Color32(235, 250, 255, alpha);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        public void EmitBotScrapeBurst(List<ScrapedBarnacleDrop> botDrops, bool isPearl)
        {
            if (botDrops == null || botDrops.Count == 0 || _shardParticles == null) return;
            var first = botDrops[0];
            EmitFractureBurstInternal(first.Position, first.Normal, botDrops, Mathf.Clamp(botDrops.Count, 4, 8), isPearl, isBreak: true, toolTier: 2);
        }

        private void EmitJuiceBurst(Vector3 point, Vector3 normal, int count, bool isPearl, bool isBreak)
        {
            EmitFractureBurstInternal(point, normal, isBreak ? _dropsBuffer : null, count, isPearl, isBreak, _currentTierIndex);
        }

        private void EmitFractureBurstInternal(
            Vector3 point, Vector3 normal, List<ScrapedBarnacleDrop> drops, int count, bool isPearl, bool isBreak, int toolTier)
        {
            if (_shardParticles == null) return;
            int dropCount = drops != null ? drops.Count : 0;
            bool rotaryBrush = toolTier == 2;
            bool hydroJet = toolTier >= 3;

            for (int i = 0; i < count; i++)
            {
                Vector3 origin = point;
                Vector3 outward = normal;
                Color shellTint = new(0.88f, 0.85f, 0.78f, 1f);
                bool dropPearl = isPearl;

                if (dropCount > 0)
                {
                    var drop = drops[Mathf.Min(dropCount - 1, i * dropCount / count)];
                    origin = drop.Position;
                    outward = drop.Normal;
                    shellTint = Color.Lerp(drop.Color, new Color(0.97f, 0.95f, 0.90f, 1f), 0.38f);
                    dropPearl |= drop.IsPearl;
                }

                outward = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.up;
                Vector3 sweep = Vector3.ProjectOnPlane(
                    playerController != null ? playerController.PlayerCamera.transform.forward : Vector3.down, outward);
                if (sweep.sqrMagnitude < 0.05f) sweep = Vector3.ProjectOnPlane(Vector3.down, outward);
                sweep.Normalize();
                Vector3 lateral = Vector3.Cross(outward, sweep).normalized;

                // Real 30-45 degree scraper pry wedge vs rotary brush tangential fling vs hydro-jet rebound!
                Vector3 velocity;
                if (rotaryBrush)
                {
                    float spinSign = (i % 2 == 0) ? 1f : -1f;
                    velocity = outward * Random.Range(0.9f, 2.5f)
                             + lateral * (spinSign * Random.Range(1.8f, 3.8f))
                             + sweep * Random.Range(-1.2f, 1.8f);
                }
                else if (hydroJet)
                {
                    velocity = outward * Random.Range(1.6f, 4.2f)
                             + lateral * Random.Range(-2.8f, 2.8f)
                             + sweep * Random.Range(-1.8f, 2.6f);
                }
                else
                {
                    velocity = outward * Random.Range(0.85f, 2.6f)
                             + sweep * Random.Range(0.45f, 2.35f)
                             + lateral * Random.Range(-1.35f, 1.35f);
                }

                Color chipColor = (dropPearl && (i % 2 == 0 || isPearl))
                    ? Color.Lerp(new Color(1f, 0.84f, 0.34f, 1f), new Color(1f, 0.96f, 0.76f, 1f), Random.value)
                    : Color.Lerp(shellTint * 0.86f, Color.Lerp(shellTint, Color.white, 0.55f), Random.value);

                var shardEmit = new ParticleSystem.EmitParams
                {
                    position = origin + outward * 0.035f,
                    velocity = velocity,
                    startSize = Random.Range(isBreak ? 0.068f : 0.044f, isBreak ? 0.145f : 0.082f),
                    startLifetime = Random.Range(0.38f, 0.74f),
                    rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    startColor = chipColor
                };
                _shardParticles.Emit(shardEmit, 1);

                // Layer 2: Crunchy angular calcite micro-grit
                if (_gritParticles != null && (i % 2 == 0 || !isBreak))
                {
                    var gritEmit = new ParticleSystem.EmitParams
                    {
                        position = origin + outward * 0.03f,
                        velocity = velocity * Random.Range(1.15f, 1.75f) + Random.insideUnitSphere * 0.65f,
                        startSize = Random.Range(0.018f, 0.038f),
                        startLifetime = Random.Range(0.22f, 0.44f),
                        rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                        startColor = Color.Lerp(chipColor, Color.white, 0.6f)
                    };
                    _gritParticles.Emit(gritEmit, 1);
                }

                // Layer 3: Irregular wispy chalk dust puff (kept sparse & crisp so vision stays 100% clear)
                if (_dustMistParticles != null && i % 5 == 0)
                {
                    var dustEmit = new ParticleSystem.EmitParams
                    {
                        position = origin + outward * 0.06f,
                        velocity = outward * Random.Range(0.35f, 1.05f) + lateral * Random.Range(-0.55f, 0.55f),
                        startSize = Random.Range(0.09f, isBreak ? 0.20f : 0.13f),
                        startLifetime = Random.Range(0.24f, 0.42f),
                        rotation = Random.Range(0f, 360f),
                        startColor = new Color(0.96f, 0.94f, 0.88f, hydroJet ? 0.30f : 0.44f)
                    };
                    _dustMistParticles.Emit(dustEmit, 1);
                }

                // Layer 4: Rebounding pressurized hydro-jet splash streaks for Pressure Jet & Deck Washer!
                if (hydroJet && _hydroSprayParticles != null)
                {
                    Vector3 splashVel = outward * Random.Range(2.6f, 6.2f)
                                      + lateral * Random.Range(-3.8f, 3.8f)
                                      + Vector3.up * Random.Range(0.5f, 2.4f);
                    var sprayEmit = new ParticleSystem.EmitParams
                    {
                        position = origin + outward * 0.06f,
                        velocity = splashVel,
                        startSize = Random.Range(0.085f, toolTier == 4 ? 0.22f : 0.16f),
                        startLifetime = Random.Range(0.18f, 0.34f),
                        startColor = new Color(0.86f, 0.97f, 1.0f, 0.82f)
                    };
                    _hydroSprayParticles.Emit(sprayEmit, 1);
                }
            }
        }
    }
}