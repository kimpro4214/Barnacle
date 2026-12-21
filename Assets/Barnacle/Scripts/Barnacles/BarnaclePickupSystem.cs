using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Barnacles
{
    public struct ScrapedBarnacleDrop
    {
        public Vector3 Position;
        public Vector3 Normal;
        public float Scale;
        public Color Color;
        public double CountWeight;
        public double GoldValue;
        public bool IsPearl;
    }

    /// <summary>
    /// 100% Land Dry-Dock Physical Barnacle Drop & Collection System + ASMR SFX Synthesizer:
    /// - Scraped barnacles fall with gravity and settle cleanly onto ANY walkable floor/scaffolding/basin
    ///   using a one-shot raycast floor snap, staying piled right where they fell!
    /// - STRICT BAG CAP: Checks CanAcceptPickup() BEFORE pulling or collecting. When the bag hits
    ///   45/45 (or current max), drops stay right on the ground until the player sells & returns!
    /// - Tight manual walk-over pickup radius (1.45m base) so players genuinely walk back to scoop piles,
    ///   PLUS a dedicated VacuumPullCone() API for the Industrial Barnacle Vacuum tool!
    /// </summary>
    public class BarnaclePickupSystem : MonoBehaviour
    {
        private const int MaxPickups = 1800;
        private const int MaxDeliverStreams = 280;
        private const int VoicePoolSize = 10;
        private const float MinPopSoundInterval = 0.036f;
        private const float MinPickupSoundInterval = 0.042f;
        private const float MinSellSoundInterval = 0.055f;

        [Header("Dry-Dock Drop Physics")]
        [SerializeField] private float popOutSpeed = 2.6f;
        [SerializeField] private float basePickupRadius = 1.48f; // Tight manual pickup — must walk right over pile!
        [SerializeField] private float baseMagnetSpeed = 13.5f;
        [SerializeField] private float collectDistance = 0.85f;
        [SerializeField] private float maxLifetimeSeconds = 600f; // Stay piled on the floor for 10 full minutes!

        [Header("Audio")]
        [SerializeField] private AudioClip waterSplashClip;
        [SerializeField, Range(0f, 1f)] private float masterSfxVolume = 0.56f;
        [SerializeField] private float comboResetSeconds = 0.7f;

        private struct GroundPickup
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Quaternion Rotation;
            public Vector3 AngularVel;
            public float Scale;
            public float Age;
            public float FloorY;
            public bool HasFloor;
            public bool Settled;
            public Vector4 Color;
            public double CountWeight;
            public double GoldValue;
            public bool IsPearl;
            public bool Active;
        }

        private struct DeliverParticle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 Target;
            public Quaternion Rotation;
            public float Scale;
            public float Age;
            public Vector4 Color;
            public bool Active;
        }

        private readonly GroundPickup[] _pickups = new GroundPickup[MaxPickups];
        private readonly DeliverParticle[] _deliverParticles = new DeliverParticle[MaxDeliverStreams];
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[1023];
        private readonly Vector4[] _batchColors = new Vector4[1023];
        private int _nextPickupSlot;
        private int _nextDeliverSlot;

        private Mesh _mesh;
        private Material _material;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioClip _popClip;
        private AudioClip _pearlClip;
        private AudioClip _pickupBlipClip;
        private AudioClip _sellCoinClip;
        private AudioClip _upgradeClip;
        private AudioClip _foghornClip;
        private AudioClip _fanfareClip;
        private AudioClip _blastClip;
        private AudioClip _gulpClip;

        private float _lastPopTime;
        private float _lastPickupTime;
        private float _lastSellTime;
        private float _lastComboTime;

        private Transform _playerTransform;
        private System.Func<bool> _canAcceptToBag;
        private System.Func<double, double, bool> _tryAddToPlayerBag;
        private float _pickupRadiusMult = 1f;
        private float _magnetSpeedMult = 1f;

        public int ComboCount { get; private set; }
        public int ActiveFloatingCount { get; private set; }

        public void SetWaterSplashClip(AudioClip clip) => waterSplashClip = clip;

        public void ConfigureCollector(
            Transform playerTransform,
            System.Func<bool> canAcceptCallback,
            System.Func<double, double, bool> tryAddToPlayerBagCallback)
        {
            _playerTransform = playerTransform;
            _canAcceptToBag = canAcceptCallback;
            _tryAddToPlayerBag = tryAddToPlayerBagCallback;
        }

        public void SetMagnetMultipliers(float radiusMult, float speedMult)
        {
            _pickupRadiusMult = Mathf.Max(0.5f, radiusMult);
            _magnetSpeedMult = Mathf.Max(0.5f, speedMult);
        }

        private void Awake()
        {
            _mesh = BarnacleMeshGenerator.CreateLowPolyBarnacleMesh();
            _mpb = new MaterialPropertyBlock();

            Shader shader = Shader.Find("Barnacle/ProductionInstancedURP");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            _material = new Material(shader) { enableInstancing = true };

            _renderParams = new RenderParams(_material)
            {
                matProps = _mpb,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 800f)
            };

            _popClip = SynthesizeShellPopClip(false);
            _pearlClip = SynthesizeShellPopClip(true);
            _pickupBlipClip = SynthesizePickupBlipClip();
            _sellCoinClip = SynthesizeCoinClip();
            _upgradeClip = SynthesizeUpgradeClip();
            _foghornClip = SynthesizeFoghornClip();
            _fanfareClip = SynthesizeFanfareClip();
            _blastClip = SynthesizeBlastClip();
            _gulpClip = SynthesizeGulpClip();

            _voices = new AudioSource[VoicePoolSize];
            for (int i = 0; i < VoicePoolSize; i++)
            {
                var go = new GameObject($"AudioVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = masterSfxVolume;
                _voices[i] = src;
            }
        }

        public void SpawnScrapedDrops(List<ScrapedBarnacleDrop> drops, bool hitPearl, bool playAudio = true)
        {
            if (drops == null || drops.Count == 0) return;

            float now = Time.unscaledTime;
            if (playAudio)
            {
                ComboCount = (now - _lastComboTime <= comboResetSeconds) ? ComboCount + drops.Count : drops.Count;
                _lastComboTime = now;
            }

            int spawnCount = Mathf.Min(drops.Count, 36);
            double mergeScale = drops.Count > spawnCount ? drops.Count / (double)spawnCount : 1.0;

            for (int i = 0; i < spawnCount; i++)
            {
                ScrapedBarnacleDrop d = drops[i];
                ref GroundPickup p = ref _pickups[_nextPickupSlot];
                _nextPickupSlot = (_nextPickupSlot + 1) % MaxPickups;

                Vector3 jitter = new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(0.05f, 0.55f), Random.Range(-0.55f, 0.55f));
                Vector3 startPos = d.Position + d.Normal * 0.12f;

                // One-shot downward raycast to find the exact dry-dock/basin/scaffolding floor below!
                float floorY = 1.12f;
                bool hasFloor = false;
                if (Physics.Raycast(startPos + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 32f, ~0, QueryTriggerInteraction.Ignore))
                {
                    floorY = hit.point.y + 0.08f;
                    hasFloor = true;
                }

                p.Position = startPos;
                p.Velocity = (d.Normal + jitter).normalized * (popOutSpeed * Random.Range(0.65f, 1.35f));
                p.Rotation = Random.rotation;
                p.AngularVel = new Vector3(Random.Range(-240f, 240f), Random.Range(-240f, 240f), Random.Range(-240f, 240f));
                p.Scale = d.Scale * 0.78f;
                p.Age = 0f;
                p.FloorY = floorY;
                p.HasFloor = hasFloor;
                p.Settled = false;
                p.Color = new Vector4(d.Color.r, d.Color.g, d.Color.b, d.IsPearl ? 0.95f : 0.25f);
                p.CountWeight = d.CountWeight * mergeScale;
                p.GoldValue = d.GoldValue * mergeScale;
                p.IsPearl = d.IsPearl;
                p.Active = true;
            }

            if (!playAudio) return;

            if (hitPearl)
            {
                PlayVoice(_pearlClip, Random.Range(1.04f, 1.16f), masterSfxVolume * 1.15f);
                _lastPopTime = now;
            }
            else if (now - _lastPopTime >= MinPopSoundInterval)
            {
                float step = Mathf.Clamp(ComboCount, 0, 28) * 0.022f;
                float pitch = Mathf.Clamp(0.92f + step + Random.Range(-0.04f, 0.04f), 0.86f, 1.72f);
                PlayVoice(_popClip, pitch, masterSfxVolume);
                _lastPopTime = now;
            }
        }

        /// <summary>
        /// Dedicated Industrial Barnacle Vacuum suction cone!
        /// Pulls fallen floor piles rapidly toward the player's nozzle from long range (respects strict bag cap!).
        /// </summary>
        public int VacuumPullCone(Vector3 nozzlePos, Vector3 forward, float range, float coneRadius, float dt)
        {
            if (_canAcceptToBag != null && !_canAcceptToBag()) return 0;

            int pulled = 0;
            float rangeSq = range * range;
            for (int i = 0; i < MaxPickups; i++)
            {
                if (!_pickups[i].Active) continue;
                ref GroundPickup p = ref _pickups[i];
                Vector3 toDrop = p.Position - nozzlePos;
                float dSq = toDrop.sqrMagnitude;
                if (dSq > rangeSq) continue;

                float along = Vector3.Dot(toDrop, forward);
                if (along < -1.0f) continue;
                Vector3 perp = toDrop - forward * along;
                if (perp.sqrMagnitude > coneRadius * coneRadius) continue;

                p.Settled = false;
                Vector3 pullDir = (nozzlePos - p.Position).normalized;
                p.Velocity = Vector3.Lerp(p.Velocity, pullDir * 24f, 1f - Mathf.Exp(-14f * dt));
                p.Position += p.Velocity * dt;
                pulled++;

                if ((p.Position - nozzlePos).sqrMagnitude <= 1.25f * 1.25f && _tryAddToPlayerBag != null)
                {
                    if (_tryAddToPlayerBag(p.CountWeight, p.GoldValue))
                    {
                        p.Active = false;
                        PlayPickupBlip();
                    }
                    else
                    {
                        break; // Bag hit strict cap!
                    }
                }
            }
            return pulled;
        }

        public int CollectPickupsNearPoint(Vector3 point, float radius, int maxCount, out double goldCollected, out double itemsCollected, out Vector3 lastPos)
        {
            goldCollected = 0;
            itemsCollected = 0;
            lastPos = point;
            int collected = 0;
            float rSq = radius * radius;

            for (int i = 0; i < MaxPickups && collected < maxCount; i++)
            {
                if (!_pickups[i].Active) continue;
                if ((_pickups[i].Position - point).sqrMagnitude <= rSq)
                {
                    goldCollected += _pickups[i].GoldValue;
                    itemsCollected += _pickups[i].CountWeight;
                    lastPos = _pickups[i].Position;
                    _pickups[i].Active = false;
                    collected++;
                }
            }

            return collected;
        }

        public bool TryFindNearestFloatingPickup(Vector3 fromPos, float maxRadius, out Vector3 pickupPos)
        {
            pickupPos = Vector3.zero;
            float bestSq = maxRadius * maxRadius;
            bool found = false;

            for (int i = 0; i < MaxPickups; i++)
            {
                if (!_pickups[i].Active) continue;
                float dSq = (_pickups[i].Position - fromPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    pickupPos = _pickups[i].Position;
                    found = true;
                }
            }
            return found;
        }

        public void EmitSellStream(Vector3 fromPos, Vector3 toPos, int visualCount, bool playCoinSfx = true)
        {
            int count = Mathf.Clamp(visualCount, 1, 20);
            for (int i = 0; i < count; i++)
            {
                ref DeliverParticle d = ref _deliverParticles[_nextDeliverSlot];
                _nextDeliverSlot = (_nextDeliverSlot + 1) % MaxDeliverStreams;

                Vector3 spread = new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(0.2f, 1.0f), Random.Range(-0.55f, 0.55f));
                d.Position = fromPos + spread * 0.35f;
                d.Velocity = Vector3.up * 5.2f + spread * 3.0f;
                d.Target = toPos + Vector3.up * 0.35f;
                d.Rotation = Random.rotation;
                d.Scale = Random.Range(0.16f, 0.24f);
                d.Age = 0f;
                d.Color = new Vector4(1.0f, 0.88f, 0.34f, 0.92f);
                d.Active = true;
            }

            if (!playCoinSfx) return;
            float now = Time.unscaledTime;
            if (now - _lastSellTime >= MinSellSoundInterval)
            {
                PlayVoice(_sellCoinClip, 1.06f, 0.65f);
                _lastSellTime = now;
            }
        }

        public void PlayWaterSplash() { if (waterSplashClip != null) PlayVoice(waterSplashClip, Random.Range(0.92f, 1.06f), 0.45f); }
        public void PlayUpgradeSound() => PlayVoice(_upgradeClip, Random.Range(0.98f, 1.04f), 0.65f);
        public void PlayShipFoghorn(float pitch = 1.0f) => PlayVoice(_foghornClip, pitch, 0.72f);
        public void PlayContractComplete() => PlayVoice(_fanfareClip, 1.0f, 0.78f);
        public void PlayBlastBoom() => PlayVoice(_blastClip, Random.Range(0.92f, 1.08f), 0.78f);
        public void PlayDrinkGulp() => PlayVoice(_gulpClip, Random.Range(0.96f, 1.05f), 0.68f);

        private void PlayPickupBlip()
        {
            float now = Time.unscaledTime;
            if (now - _lastPickupTime >= MinPickupSoundInterval)
            {
                PlayVoice(_pickupBlipClip, Random.Range(0.96f, 1.24f), 0.34f);
                _lastPickupTime = now;
            }
        }

        private void PlayVoice(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _voices == null) return;
            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            if (ComboCount > 0 && Time.unscaledTime - _lastComboTime > comboResetSeconds) ComboCount = 0;

            float dt = Time.deltaTime;
            float pickupRadius = basePickupRadius * _pickupRadiusMult;
            float pickupRadiusSq = pickupRadius * pickupRadius;
            float pullSpeed = baseMagnetSpeed * _magnetSpeedMult;
            Vector3 playerPos = _playerTransform != null ? _playerTransform.position + Vector3.down * 0.30f : Vector3.zero;
            bool hasPlayer = _playerTransform != null && _tryAddToPlayerBag != null;
            bool bagHasRoom = _canAcceptToBag == null || _canAcceptToBag();

            int aliveCount = 0;
            int batchIdx = 0;

            for (int i = 0; i < MaxPickups; i++)
            {
                if (!_pickups[i].Active) continue;

                ref GroundPickup p = ref _pickups[i];
                p.Age += dt;
                if (p.Age > maxLifetimeSeconds)
                {
                    p.Active = false;
                    continue;
                }

                // STRICT BAG CAP CHECK: Only pull or collect when the player's bag actually has room!
                bool pulled = false;
                if (hasPlayer && p.Age > 0.22f)
                {
                    Vector3 toPlayer = playerPos - p.Position;
                    float distSq = toPlayer.sqrMagnitude;
                    if (distSq <= pickupRadiusSq)
                    {
                        if (bagHasRoom)
                        {
                            float dist = Mathf.Sqrt(distSq);
                            if (dist <= collectDistance)
                            {
                                if (_tryAddToPlayerBag(p.CountWeight, p.GoldValue))
                                {
                                    p.Active = false;
                                    PlayPickupBlip();
                                    bagHasRoom = _canAcceptToBag == null || _canAcceptToBag();
                                    continue;
                                }
                                bagHasRoom = false;
                            }
                            else
                            {
                                p.Settled = false;
                                Vector3 desired = (toPlayer / dist) * pullSpeed;
                                p.Velocity = Vector3.Lerp(p.Velocity, desired, 1f - Mathf.Exp(-14f * dt));
                                pulled = true;
                            }
                        }
                        else if (distSq <= collectDistance * collectDistance)
                        {
                            // Trigger gentle "Bag Full!" reminder if player stands right on uncollected piles
                            _tryAddToPlayerBag(p.CountWeight, p.GoldValue);
                        }
                    }
                }

                if (!pulled && !p.Settled)
                {
                    p.Velocity.y -= 16.5f * dt;
                    p.Velocity.x *= Mathf.Exp(-1.6f * dt);
                    p.Velocity.z *= Mathf.Exp(-1.6f * dt);

                    Vector3 nextPos = p.Position + p.Velocity * dt;
                    float stopY = p.HasFloor ? p.FloorY : 1.12f;
                    if (nextPos.y <= stopY)
                    {
                        nextPos.y = stopY;
                        if (Mathf.Abs(p.Velocity.y) < 1.3f)
                        {
                            p.Velocity = Vector3.zero;
                            p.AngularVel = Vector3.zero;
                            p.Settled = true;
                        }
                        else
                        {
                            p.Velocity.y = Mathf.Abs(p.Velocity.y) * 0.24f;
                            p.Velocity.x *= 0.52f;
                            p.Velocity.z *= 0.52f;
                            p.AngularVel *= 0.65f;
                        }
                    }
                    p.Position = nextPos;
                    p.Rotation = Quaternion.Normalize(Quaternion.Euler(p.AngularVel * dt) * p.Rotation);
                }
                else if (pulled)
                {
                    p.Position += p.Velocity * dt;
                    p.Rotation = Quaternion.Normalize(Quaternion.Euler(p.AngularVel * dt) * p.Rotation);
                }

                aliveCount++;
                float glow = p.IsPearl ? 0.95f : (0.18f + 0.10f * Mathf.Sin(Time.time * 4f + i));
                Vector4 col = p.Color;
                col.w = glow;

                _batchMatrices[batchIdx] = Matrix4x4.TRS(p.Position, p.Rotation, new Vector3(p.Scale, p.Scale, p.Scale));
                _batchColors[batchIdx] = col;
                batchIdx++;

                if (batchIdx == 1023)
                {
                    FlushBatch(batchIdx);
                    batchIdx = 0;
                }
            }

            for (int i = 0; i < MaxDeliverStreams; i++)
            {
                if (!_deliverParticles[i].Active) continue;
                ref DeliverParticle d = ref _deliverParticles[i];
                d.Age += dt;

                Vector3 toTarget = d.Target - d.Position;
                float dist = toTarget.magnitude;
                if (dist <= 0.65f || d.Age > 1.3f)
                {
                    d.Active = false;
                    continue;
                }

                Vector3 desired = (toTarget / dist) * (18f + d.Age * 10f);
                d.Velocity = Vector3.Lerp(d.Velocity, desired, 1f - Mathf.Exp(-12f * dt));
                d.Position += d.Velocity * dt;
                d.Rotation = Quaternion.Normalize(Quaternion.Euler(300f * dt, 420f * dt, 220f * dt) * d.Rotation);

                _batchMatrices[batchIdx] = Matrix4x4.TRS(d.Position, d.Rotation, new Vector3(d.Scale, d.Scale, d.Scale));
                _batchColors[batchIdx] = d.Color;
                batchIdx++;

                if (batchIdx == 1023)
                {
                    FlushBatch(batchIdx);
                    batchIdx = 0;
                }
            }

            if (batchIdx > 0) FlushBatch(batchIdx);
            ActiveFloatingCount = aliveCount;
        }

        private void FlushBatch(int count)
        {
            if (_mesh == null || _material == null || count <= 0) return;
            _mpb.Clear();
            _mpb.SetVectorArray(BaseColorPropId, _batchColors);
            Graphics.RenderMeshInstanced(_renderParams, _mesh, 0, _batchMatrices, count);
        }

        // --- Procedural SFX Synthesizers ---
        private static AudioClip SynthesizeShellPopClip(bool isPearl)
        {
            const int sr = 44100;
            float dur = isPearl ? 0.24f : 0.085f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            var rng = new System.Random(isPearl ? 999 : 123);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                if (!isPearl)
                {
                    float env = Mathf.Exp(-t * 48f);
                    float f = Mathf.Lerp(620f, 190f, Mathf.Clamp01(t * 24f));
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 170f) * 0.55f;
                    data[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.85f + crack) * 0.85f, -1f, 1f);
                }
                else
                {
                    float env = Mathf.Exp(-t * 11f);
                    float chime = (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.55f +
                                   Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.35f +
                                   Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.25f) * env;
                    data[i] = Mathf.Clamp((chime + Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 45f) * 0.5f) * 0.75f, -1f, 1f);
                }
            }
            AudioClip c = AudioClip.Create(isPearl ? "PearlPop" : "ShellPop", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizePickupBlipClip()
        {
            const int sr = 44100;
            const float dur = 0.065f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = Mathf.Lerp(540f, 1180f, t / dur);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 36f) * 0.65f;
            }
            AudioClip c = AudioClip.Create("PickupBlip", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeCoinClip()
        {
            const int sr = 44100;
            const float dur = 0.22f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = t < 0.055f ? 987.77f : (t < 0.11f ? 1318.51f : 1567.98f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 14f) * 0.80f;
            }
            AudioClip c = AudioClip.Create("SellCoin", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeUpgradeClip()
        {
            const int sr = 44100;
            const float dur = 0.28f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = t < 0.08f ? 523.25f : (t < 0.16f ? 659.25f : 1046.5f);
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.2f) * Mathf.Exp(-t * 9.5f);
            }
            AudioClip c = AudioClip.Create("UpgradeChime", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeFoghornClip()
        {
            const int sr = 44100;
            const float dur = 1.55f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.18f) * Mathf.Clamp01((dur - t) / 0.42f);
                float s = Mathf.Sin(2f * Mathf.PI * 73.4f * t) * 0.55f +
                          Mathf.Sin(2f * Mathf.PI * 110.0f * t) * 0.32f +
                          Mathf.Sin(2f * Mathf.PI * 146.8f * t) * 0.22f;
                data[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.45) * env * 0.65f, -1f, 1f);
            }
            AudioClip c = AudioClip.Create("ShipFoghorn", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeFanfareClip()
        {
            const int sr = 44100;
            const float dur = 0.68f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / 0.12f));
                float lt = t - idx * 0.12f;
                float env = Mathf.Exp(-lt * 6.5f) * Mathf.Clamp01((dur - t) / 0.12f);
                float f = notes[idx];
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.72f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.20f) * env * 0.7f;
            }
            AudioClip c = AudioClip.Create("ContractFanfare", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeBlastClip()
        {
            const int sr = 44100;
            const float dur = 0.36f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            var rng = new System.Random(777);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 38f, Mathf.Clamp01(t * 4f)) * t) * Mathf.Exp(-t * 10f);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 16f) * 0.65f;
                data[i] = Mathf.Clamp((boom + noise) * 0.85f, -1f, 1f);
            }
            AudioClip c = AudioClip.Create("BlastBoom", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip SynthesizeGulpClip()
        {
            const int sr = 44100;
            const float dur = 0.30f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float cycle = (t % 0.14f) / 0.14f;
                float f = Mathf.Lerp(260f, 680f, cycle);
                float env = Mathf.Sin(cycle * Mathf.PI) * Mathf.Exp(-t * 2.5f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.70f;
            }
            AudioClip c = AudioClip.Create("DrinkGulp", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
            if (_popClip != null) Destroy(_popClip);
            if (_pearlClip != null) Destroy(_pearlClip);
            if (_pickupBlipClip != null) Destroy(_pickupBlipClip);
            if (_sellCoinClip != null) Destroy(_sellCoinClip);
            if (_upgradeClip != null) Destroy(_upgradeClip);
            if (_foghornClip != null) Destroy(_foghornClip);
            if (_fanfareClip != null) Destroy(_fanfareClip);
            if (_blastClip != null) Destroy(_blastClip);
            if (_gulpClip != null) Destroy(_gulpClip);
        }
    }
}
