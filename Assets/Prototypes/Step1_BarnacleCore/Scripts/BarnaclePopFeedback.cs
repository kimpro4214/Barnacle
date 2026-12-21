using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Zero-GC pooled low-poly shell fragments (burst outward then magnetically pull into the player)
    /// + Procedural ASMR popping SFX with combo pitch escalation and strict Voice Limiting.
    /// </summary>
    public class BarnaclePopFeedback : MonoBehaviour
    {
        private const int MaxActiveFragments = 320;
        private const int VoicePoolSize = 6;
        private const float MinPopSoundInterval = 0.036f;

        [Header("Fragment Motion")]
        [SerializeField] private Transform collectorTarget;
        [SerializeField] private float popOutSpeed = 2.6f;
        [SerializeField] private float magnetDelay = 0.16f;
        [SerializeField] private float magnetSpeed = 14.5f;
        [SerializeField] private float collectDistance = 0.55f;

        [Header("Audio")]
        [SerializeField] private AudioClip waterSplashClip;
        [SerializeField, Range(0f, 1f)] private float popVolume = 0.55f;
        [SerializeField] private float comboResetSeconds = 0.65f;

        private struct Fragment
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Quaternion Rotation;
            public Vector3 AngularVelocity;
            public float Scale;
            public float Age;
            public Vector4 Color;
            public bool Active;
        }

        private readonly Fragment[] _fragments = new Fragment[MaxActiveFragments];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[MaxActiveFragments];
        private readonly Vector4[] _colors = new Vector4[MaxActiveFragments];
        private int _nextFragmentSlot;

        private Mesh _fragmentMesh;
        private Material _fragmentMaterial;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        // Voice-limited procedural ASMR audio pool
        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioClip _popClip;
        private AudioClip _pearlClip;
        private float _lastPopTime;
        private float _lastComboTime;

        public int ComboCount { get; private set; }
        public int CollectedCount { get; private set; }

        public void SetCollector(Transform target) => collectorTarget = target;
        public void SetWaterSplashClip(AudioClip clip) => waterSplashClip = clip;

        private void Awake()
        {
            _fragmentMesh = BarnacleMeshGenerator.CreateLowPolyBarnacleMesh();
            _mpb = new MaterialPropertyBlock();

            Shader shader = Shader.Find("Barnacle/LowPolyInstancedURP");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            _fragmentMaterial = new Material(shader) { enableInstancing = true };

            _renderParams = new RenderParams(_fragmentMaterial)
            {
                matProps = _mpb,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 200f)
            };

            _popClip = SynthesizeShellPopClip(isPearl: false);
            _pearlClip = SynthesizeShellPopClip(isPearl: true);

            _voices = new AudioSource[VoicePoolSize];
            for (int i = 0; i < VoicePoolSize; i++)
            {
                var go = new GameObject($"ASMRVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = popVolume;
                _voices[i] = src;
            }
        }

        public void PlayWaterSplash()
        {
            if (waterSplashClip == null || _voices == null) return;
            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = Random.Range(0.92f, 1.06f);
            voice.PlayOneShot(waterSplashClip, 0.45f);
        }

        public void EmitPopped(List<PoppedBarnacle> popped, bool hitPearl)
        {
            if (popped == null || popped.Count == 0) return;

            float now = Time.unscaledTime;
            if (now - _lastComboTime <= comboResetSeconds)
            {
                ComboCount += popped.Count;
            }
            else
            {
                ComboCount = popped.Count;
            }
            _lastComboTime = now;

            // Spawn visual fragments (cap per frame to stay ultra-smooth during huge blasts)
            int toSpawn = Mathf.Min(popped.Count, 24);
            for (int i = 0; i < toSpawn; i++)
            {
                PoppedBarnacle b = popped[i];
                ref Fragment f = ref _fragments[_nextFragmentSlot];
                _nextFragmentSlot = (_nextFragmentSlot + 1) % MaxActiveFragments;

                Vector3 jitter = new Vector3(
                    Random.Range(-0.55f, 0.55f),
                    Random.Range(-0.35f, 0.65f),
                    Random.Range(-0.55f, 0.55f));

                f.Position = b.Position + b.Normal * 0.05f;
                f.Velocity = (b.Normal + jitter).normalized * (popOutSpeed * Random.Range(0.75f, 1.35f));
                f.Rotation = Random.rotation;
                f.AngularVelocity = new Vector3(
                    Random.Range(-360f, 360f),
                    Random.Range(-360f, 360f),
                    Random.Range(-360f, 360f));
                f.Scale = b.Scale * 0.85f;
                f.Age = 0f;
                f.Color = new Vector4(b.Color.r, b.Color.g, b.Color.b, b.IsPearl ? 0.95f : 0.12f);
                f.Active = true;
            }

            // Voice-limited ASMR pop sound with combo pitch escalation
            if (hitPearl)
            {
                PlayVoice(_pearlClip, Random.Range(1.05f, 1.18f), popVolume * 1.15f);
                _lastPopTime = now;
            }
            else if (now - _lastPopTime >= MinPopSoundInterval)
            {
                float comboStep = Mathf.Clamp(ComboCount, 0, 28) * 0.022f;
                float pitch = Mathf.Clamp(0.92f + comboStep + Random.Range(-0.04f, 0.04f), 0.85f, 1.72f);
                PlayVoice(_popClip, pitch, popVolume);
                _lastPopTime = now;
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
            if (ComboCount > 0 && Time.unscaledTime - _lastComboTime > comboResetSeconds)
            {
                ComboCount = 0;
            }

            float dt = Time.deltaTime;
            Vector3 targetPos = collectorTarget != null
                ? collectorTarget.position + Vector3.down * 0.35f
                : Vector3.zero;

            int activeCount = 0;

            for (int i = 0; i < MaxActiveFragments; i++)
            {
                if (!_fragments[i].Active) continue;

                ref Fragment f = ref _fragments[i];
                f.Age += dt;

                if (f.Age < magnetDelay || collectorTarget == null)
                {
                    // Initial underwater pop + water drag
                    f.Velocity *= Mathf.Exp(-4.2f * dt);
                    f.Position += f.Velocity * dt;
                }
                else
                {
                    // Magnetic vacuum pull into the player's collection net
                    Vector3 toPlayer = targetPos - f.Position;
                    float dist = toPlayer.magnitude;
                    if (dist <= collectDistance || f.Age > 1.6f)
                    {
                        f.Active = false;
                        CollectedCount++;
                        continue;
                    }

                    Vector3 desiredVel = (toPlayer / dist) * (magnetSpeed + f.Age * 8f);
                    f.Velocity = Vector3.Lerp(f.Velocity, desiredVel, 1f - Mathf.Exp(-14f * dt));
                    f.Position += f.Velocity * dt;
                }

                f.Rotation = Quaternion.Euler(f.AngularVelocity * dt) * f.Rotation;
                float shrink = f.Age > magnetDelay ? Mathf.Lerp(1f, 0.35f, (f.Age - magnetDelay) * 1.4f) : 1f;
                float s = Mathf.Max(0.03f, f.Scale * shrink);

                _matrices[activeCount] = Matrix4x4.TRS(f.Position, f.Rotation, new Vector3(s, s, s));
                _colors[activeCount] = f.Color;
                activeCount++;
            }

            if (activeCount > 0 && _fragmentMesh != null && _fragmentMaterial != null)
            {
                _mpb.Clear();
                _mpb.SetVectorArray(BaseColorPropId, _colors);
                Graphics.RenderMeshInstanced(_renderParams, _fragmentMesh, 0, _matrices, activeCount);
            }
        }

        /// <summary>
        /// Synthesizes a tactile shell "pop/crack" ASMR clip at runtime (zero external audio dependency).
        /// </summary>
        private static AudioClip SynthesizeShellPopClip(bool isPearl)
        {
            const int sampleRate = 44100;
            float duration = isPearl ? 0.24f : 0.085f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];

            var rng = new System.Random(isPearl ? 999 : 123);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                if (!isPearl)
                {
                    // Hollow underwater "Tok / Pasak" pop: downward resonant chirp + crisp shell crack burst
                    float env = Mathf.Exp(-t * 48f);
                    float freq = Mathf.Lerp(620f, 190f, Mathf.Clamp01(t * 24f));
                    float body = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
                    float clickEnv = Mathf.Exp(-t * 170f);
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * clickEnv * 0.55f;
                    data[i] = Mathf.Clamp((body * 0.85f + crack) * 0.85f, -1f, 1f);
                }
                else
                {
                    // Sparkling pearl chime + crisp pop
                    float env = Mathf.Exp(-t * 11f);
                    float chime = (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.55f +
                                   Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.35f +
                                   Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.25f) * env;
                    float pop = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 45f) * 0.5f;
                    data[i] = Mathf.Clamp((chime + pop) * 0.75f, -1f, 1f);
                }
            }

            AudioClip clip = AudioClip.Create(isPearl ? "BarnaclePearlPop" : "BarnacleShellPop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_fragmentMesh != null) Destroy(_fragmentMesh);
            if (_fragmentMaterial != null) Destroy(_fragmentMaterial);
            if (_popClip != null) Destroy(_popClip);
            if (_pearlClip != null) Destroy(_pearlClip);
        }
    }
}
