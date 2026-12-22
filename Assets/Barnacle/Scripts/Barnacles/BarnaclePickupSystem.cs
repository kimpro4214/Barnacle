using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Barnacles
{
    public struct ScrapedBarnacleDrop
    {
        public int Zone;
        public Vector3 Position;
        public Vector3 Normal;
        public float Scale;
        public Color Color;
        public double CountWeight;
        public double GoldValue;
        public bool IsPearl;
    }

    public class BarnaclePickupSystem : MonoBehaviour
    {
        private const int SlotsPerZone = 400;
        private const int MaxPickups = SlotsPerZone * Barnacle.Core.HarborEconomyManager.MaxZones;
        private const int MaxDeliverStreams = 280;
        private const int VoicePoolSize = 10;
        private const float MinPopSoundInterval = 0.036f;
        private const float MinPickupSoundInterval = 0.042f;
        private const float MinSellSoundInterval = 0.055f;

        [Header("Dry-Dock Drop Physics")]
        [SerializeField] private float popOutSpeed = 2.6f;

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
            public float UnitScale;
            public float Age;
            public int Zone;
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
        private readonly int[] _zoneNextSlot = new int[Barnacle.Core.HarborEconomyManager.MaxZones];
        private readonly List<ScrapedBarnacleDrop>[] _zoneDrops = CreateZoneBuffers();
        private static List<ScrapedBarnacleDrop>[] CreateZoneBuffers()
        {
            var buffers=new List<ScrapedBarnacleDrop>[Barnacle.Core.HarborEconomyManager.MaxZones];
            for(int i=0;i<buffers.Length;i++) buffers[i]=new List<ScrapedBarnacleDrop>(512);
            return buffers;
        }
        private int _nextDeliverSlot;

        private Mesh _mesh;
        private Material _material;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioClip _popClip;
        private AudioClip _contactClip;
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

        public int ComboCount { get; private set; }
        public double LooseCount { get; private set; }
        public int ActiveFloatingCount { get; private set; }

        public void SetWaterSplashClip(AudioClip clip) => waterSplashClip = clip;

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
                worldBounds = new Bounds(new Vector3(850f, 15f, 230f), new Vector3(2000f, 160f, 650f))
            };

            _popClip = SynthesizeShellPopClip(false);
            _contactClip = SynthesizeShellContact();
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

            foreach(var buffer in _zoneDrops) buffer.Clear();
            foreach(var drop in drops)
                _zoneDrops[Mathf.Clamp(drop.Zone,0,_zoneDrops.Length-1)].Add(drop);
            foreach(var buffer in _zoneDrops)
                if (buffer.Count>0) SpawnZonePiles(buffer);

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

        private static void UpdatePileScale(ref GroundPickup pile)
        {
            pile.Scale = Mathf.Clamp(pile.UnitScale*(.80f+.34f*Mathf.Log10(1f+(float)pile.CountWeight)),.055f,1.8f);
        }

        private void SpawnZonePiles(List<ScrapedBarnacleDrop> drops)
        {
            int spawnCount = Mathf.Min(drops.Count, Mathf.RoundToInt(20+12*Mathf.Log10(1+drops.Count)));

            for (int i = 0; i < spawnCount; i++)
            {
                int start = i * drops.Count / spawnCount;
                int end = (i + 1) * drops.Count / spawnCount;
                ScrapedBarnacleDrop d = drops[start];
                for (int j = start + 1; j < end; j++)
                {
                    d.CountWeight += drops[j].CountWeight;
                    d.GoldValue += drops[j].GoldValue;
                    d.IsPearl |= drops[j].IsPearl;
                }

                // At capacity, merge into the closest pile instead of overwriting unsold loot.
                int zone = Mathf.Clamp(d.Zone,0,_zoneDrops.Length-1);
                int slot = zone*SlotsPerZone+_zoneNextSlot[zone];
                float best = float.PositiveInfinity;
                for (int j = 0; j < SlotsPerZone; j++)
                {
                    int candidate = zone*SlotsPerZone+(_zoneNextSlot[zone]+j)%SlotsPerZone;
                    ref var other = ref _pickups[candidate];
                    if (!other.Active) { slot = candidate; break; }
                    float distance = (other.Position - d.Position).sqrMagnitude;
                    if (distance < best) { best = distance; slot = candidate; }
                }
                ref GroundPickup p = ref _pickups[slot];
                if (p.Active)
                {
                    p.CountWeight += d.CountWeight;
                    p.GoldValue += d.GoldValue;
                    p.IsPearl |= d.IsPearl;
                    UpdatePileScale(ref p);
                    continue;
                }
                _zoneNextSlot[zone] = (slot+1)%SlotsPerZone;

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
                p.UnitScale = d.Scale;
                p.Age = 0f;
                p.Zone = zone;
                p.FloorY = floorY;
                p.HasFloor = hasFloor;
                p.Settled = false;
                p.Color = new Vector4(d.Color.r, d.Color.g, d.Color.b, d.IsPearl ? 0.95f : 0.25f);
                p.CountWeight = d.CountWeight;
                p.GoldValue = d.GoldValue;
                p.IsPearl = d.IsPearl;
                p.Active = true;
                UpdatePileScale(ref p);
            }

        }

        public double CollectStroke(Ray ray, float range, float radius, int capacity, Barnacle.Player.HarborVitalsAndBag bag)
        {
            if (bag == null || capacity <= 0) return 0;
            if (bag.IsBagFull) { bag.NotifyBagFull(); return 0; }

            double taken = 0;
            int trails = 0;
            for (int i = 0; i < MaxPickups && taken < capacity && !bag.IsBagFull; i++)
            {
                ref var p = ref _pickups[i];
                if (!p.Active) continue;
                Vector3 offset = p.Position - ray.origin;
                float depth = Vector3.Dot(offset, ray.direction);
                if (depth < 0 || offset.sqrMagnitude > range * range) continue;
                if ((offset - ray.direction * depth).sqrMagnitude > radius * radius) continue;
                if (Physics.Raycast(ray.origin, offset, offset.magnitude - .12f, ~0, QueryTriggerInteraction.Ignore)) continue;

                double count = System.Math.Min(p.CountWeight, System.Math.Min(capacity - taken, bag.RemainingBagSpace));
                double value = p.GoldValue * (count / p.CountWeight);
                if (!bag.TryCollectPickupIntoBag(count, value)) break;
                if (trails++ < 8)
                {
                    ref var trail = ref _deliverParticles[_nextDeliverSlot];
                    _nextDeliverSlot = (_nextDeliverSlot + 1) % MaxDeliverStreams;
                    trail.Position = p.Position;
                    trail.Target = ray.GetPoint(.25f) + Vector3.down * .12f;
                    trail.Velocity = Vector3.up * 3;
                    trail.Scale = Mathf.Min(.16f, p.Scale);
                    trail.Rotation = p.Rotation;
                    trail.Color = p.Color;
                    trail.Age = 0;
                    trail.Active = true;
                }
                taken += count;
                p.CountWeight -= count;
                p.GoldValue -= value;
                p.Active = p.CountWeight > 0;
                if (p.Active) UpdatePileScale(ref p);
            }
            if (taken > 0) PlayPickupBlip();
            return taken;
        }

        public int CollectPickupsNearPoint(Vector3 point, float radius, int maxCount, out double goldCollected, out double itemsCollected, out Vector3 lastPos, int zone = -1, double capacity = double.PositiveInfinity)
        {
            goldCollected = 0;
            itemsCollected = 0;
            lastPos = point;
            int collected = 0;
            float rSq = radius * radius;

            for (int i = 0; i < MaxPickups && collected < maxCount && itemsCollected < capacity; i++)
            {
                ref var p = ref _pickups[i];
                if (!p.Active || zone >= 0 && p.Zone != zone) continue;
                if ((p.Position-point).sqrMagnitude > rSq) continue;
                double count = System.Math.Min(p.CountWeight,capacity-itemsCollected);
                double value = p.GoldValue*count/p.CountWeight;
                goldCollected += value;
                itemsCollected += count;
                lastPos = p.Position;
                p.CountWeight -= count;
                p.GoldValue -= value;
                p.Active = p.CountWeight > .0001;
                if (p.Active) UpdatePileScale(ref p);
                collected++;
            }

            return collected;
        }

        public bool TryFindNearestFloatingPickup(Vector3 fromPos, float maxRadius, out Vector3 pickupPos, int zone = -1)
        {
            pickupPos = Vector3.zero;
            float bestSq = maxRadius * maxRadius;
            bool found = false;

            for (int i = 0; i < MaxPickups; i++)
            {
                if (!_pickups[i].Active) continue;
                if (zone >= 0 && _pickups[i].Zone != zone) continue;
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
        public void PlayToolContact(int tier)
        {
            float now=Time.unscaledTime;
            if (now-_lastPopTime < .055f) return;
            _lastPopTime=now;
            PlayVoice(_contactClip,tier == 0 ? 1f : .84f,masterSfxVolume*.40f);
        }

        private static AudioClip SynthesizeShellContact()
        {
            const int rate=22050;
            var data=new float[rate/14];
            var rng=new System.Random(327);
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;
                float crunch=(float)rng.NextDouble()*2-1;
                data[i]=.6f*crunch*Mathf.Exp(-t*120)+.25f*Mathf.Sin(t*2*Mathf.PI*920)*Mathf.Exp(-t*65);
            }
            var clip=AudioClip.Create("Shell scrape and fracture",data.Length,1,rate,false);
            clip.SetData(data,0);
            return clip;
        }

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
            for(int i=0;i<_voices.Length;i++)
            {
                int index=(_nextVoice+i)%_voices.Length;
                AudioSource voice=_voices[index];
                if (voice.isPlaying) continue;
                _nextVoice=(index+1)%_voices.Length;
                voice.pitch=pitch;
                voice.PlayOneShot(clip,volume);
                return;
            }
        }

        private void Update()
        {
            if (ComboCount > 0 && Time.unscaledTime - _lastComboTime > comboResetSeconds) ComboCount = 0;

            float dt = Time.deltaTime;
            double loose = 0;
            int aliveCount = 0;
            int batchIdx = 0;
            var camera = Camera.main;
            Vector3 view = camera != null ? camera.transform.position : Vector3.zero;
            _renderParams.worldBounds = new Bounds(view,Vector3.one*260);

            for (int i = 0; i < MaxPickups; i++)
            {
                if (!_pickups[i].Active) continue;

                ref GroundPickup p = ref _pickups[i];
                p.Age += dt;
                if (!p.Settled)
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
                loose += p.CountWeight;
                aliveCount++;
                if ((p.Position-view).sqrMagnitude > 115*115) continue;
                float glow = p.IsPearl ? 0.95f : (0.18f + 0.10f * Mathf.Sin(Time.time * 4f + i));
                Vector4 col = p.Color;
                col.w = glow;

                int pieces = p.Settled ? Mathf.Clamp(1+(int)Mathf.Log10(1+(float)p.CountWeight),1,5) : 1;
                for (int piece=0;piece<pieces;piece++)
                {
                    float angle=(i*1.37f+piece*2.4f);
                    Vector3 offset=piece==0 ? Vector3.zero : new Vector3(Mathf.Cos(angle),.20f,Mathf.Sin(angle))*p.Scale*.65f;
                    float scale=p.Scale*(piece==0 ? 1f : .68f);
                    _batchMatrices[batchIdx]=Matrix4x4.TRS(p.Position+offset,p.Rotation,Vector3.one*scale);
                    _batchColors[batchIdx++]=col;
                    if (batchIdx==1023) { FlushBatch(batchIdx); batchIdx=0; }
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

                if ((d.Position-view).sqrMagnitude > 115*115) continue;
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
            LooseCount = loose;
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
            if (_contactClip != null) Destroy(_contactClip);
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
