using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Zero-GC pooled low-poly shell fragments (burst outward then magnetically pull into the player,
    /// OR drop away when bag is full, OR stream from player into the Barge during delivery)
    /// + Procedural ASMR popping, coin-cash-in, upgrade chime, and low-O2 beep SFX with Voice Limiting.
    /// </summary>
    public class BarnaclePopFeedback : MonoBehaviour
    {
        private const int MaxActiveFragments = 360;
        private const int VoicePoolSize = 8;
        private const float MinPopSoundInterval = 0.036f;
        private const float MinSellSoundInterval = 0.055f;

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

        private enum FragmentMode : byte
        {
            CollectToPlayer = 0,
            OverflowDrop = 1,
            DeliverToBarge = 2
        }

        private struct Fragment
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 CustomTarget;
            public Quaternion Rotation;
            public Vector3 AngularVelocity;
            public float Scale;
            public float Age;
            public Vector4 Color;
            public FragmentMode Mode;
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

        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioClip _popClip;
        private AudioClip _pearlClip;
        private AudioClip _sellCoinClip;
        private AudioClip _upgradeClip;
        private AudioClip _oxygenBeepClip;
        private AudioClip _foghornClip;
        private AudioClip _contractFanfareClip;

        private float _lastPopTime;
        private float _lastSellTime;
        private float _lastComboTime;
        private float _sellPitchStep;
        private float _magnetMultiplier = 1f;

        public int ComboCount { get; private set; }
        public int CollectedCount { get; private set; }

        public void SetCollector(Transform target) => collectorTarget = target;
        public void SetWaterSplashClip(AudioClip clip) => waterSplashClip = clip;
        public void SetMagnetMultiplier(float mult) => _magnetMultiplier = Mathf.Max(0.5f, mult);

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
            _sellCoinClip = SynthesizeCoinClip();
            _upgradeClip = SynthesizeUpgradeClip();
            _oxygenBeepClip = SynthesizeOxygenBeepClip();
            _foghornClip = SynthesizeFoghornClip();
            _contractFanfareClip = SynthesizeContractFanfareClip();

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
            PlayVoice(waterSplashClip, Random.Range(0.92f, 1.06f), 0.45f);
        }

        public void PlayUpgradeSound()
        {
            PlayVoice(_upgradeClip, Random.Range(0.98f, 1.04f), 0.65f);
        }

        public void PlayOxygenBeep(float oxygenRatio)
        {
            float pitch = Mathf.Lerp(1.28f, 0.92f, Mathf.Clamp01(oxygenRatio / 0.25f));
            PlayVoice(_oxygenBeepClip, pitch, 0.32f);
        }

        public void PlayShipFoghorn(float pitch = 1.0f)
        {
            PlayVoice(_foghornClip, pitch, 0.72f);
        }

        public void PlayContractComplete()
        {
            PlayVoice(_contractFanfareClip, 1.0f, 0.75f);
        }

        public void EmitPopped(List<PoppedBarnacle> popped, bool hitPearl, bool overflowDrop = false)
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
                f.CustomTarget = Vector3.zero;
                f.Rotation = Random.rotation;
                f.AngularVelocity = new Vector3(
                    Random.Range(-360f, 360f),
                    Random.Range(-360f, 360f),
                    Random.Range(-360f, 360f));
                f.Scale = b.Scale * 0.85f;
                f.Age = 0f;
                f.Color = new Vector4(b.Color.r, b.Color.g, b.Color.b, b.IsPearl ? 0.95f : 0.12f);
                f.Mode = overflowDrop ? FragmentMode.OverflowDrop : FragmentMode.CollectToPlayer;
                f.Active = true;
            }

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

        /// <summary>
        /// Streams golden/shell barnacles from player into the Barge Sell Receiver with rising coin SFX.
        /// </summary>
        public void EmitSellStream(Vector3 fromPos, Vector3 toPos, int visualCount)
        {
            int count = Mathf.Clamp(visualCount, 1, 8);
            for (int i = 0; i < count; i++)
            {
                ref Fragment f = ref _fragments[_nextFragmentSlot];
                _nextFragmentSlot = (_nextFragmentSlot + 1) % MaxActiveFragments;

                Vector3 spread = new Vector3(
                    Random.Range(-0.45f, 0.45f),
                    Random.Range(0.15f, 0.75f),
                    Random.Range(-0.45f, 0.45f));

                f.Position = fromPos + spread * 0.4f;
                f.Velocity = (Vector3.up * 3.8f) + spread * 2.5f;
                f.CustomTarget = toPos + Vector3.up * 0.4f;
                f.Rotation = Random.rotation;
                f.AngularVelocity = new Vector3(320f, 440f, 260f);
                f.Scale = Random.Range(0.16f, 0.24f);
                f.Age = 0f;
                f.Color = new Vector4(1.0f, 0.86f, 0.36f, 0.85f);
                f.Mode = FragmentMode.DeliverToBarge;
                f.Active = true;
            }

            float now = Time.unscaledTime;
            if (now - _lastSellTime >= MinSellSoundInterval)
            {
                _sellPitchStep = (now - _lastSellTime < 0.35f) ? Mathf.Min(0.55f, _sellPitchStep + 0.04f) : 0f;
                PlayVoice(_sellCoinClip, 0.96f + _sellPitchStep, 0.50f);
                _lastSellTime = now;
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
            Vector3 playerTargetPos = collectorTarget != null
                ? collectorTarget.position + Vector3.down * 0.35f
                : Vector3.zero;

            int activeCount = 0;

            for (int i = 0; i < MaxActiveFragments; i++)
            {
                if (!_fragments[i].Active) continue;

                ref Fragment f = ref _fragments[i];
                f.Age += dt;

                if (f.Mode == FragmentMode.OverflowDrop)
                {
                    // Bag full: float/sink gently and fade out
                    f.Velocity.y -= 1.6f * dt;
                    f.Velocity *= Mathf.Exp(-2.2f * dt);
                    f.Position += f.Velocity * dt;
                    if (f.Age > 1.35f)
                    {
                        f.Active = false;
                        continue;
                    }
                }
                else if (f.Mode == FragmentMode.DeliverToBarge)
                {
                    // Arc cleanly into the Barge Sell Receiver
                    Vector3 toBarge = f.CustomTarget - f.Position;
                    float dist = toBarge.magnitude;
                    if (dist <= 0.65f || f.Age > 1.4f)
                    {
                        f.Active = false;
                        continue;
                    }
                    Vector3 desired = (toBarge / dist) * (15.5f + f.Age * 10f);
                    f.Velocity = Vector3.Lerp(f.Velocity, desired, 1f - Mathf.Exp(-11f * dt));
                    f.Position += f.Velocity * dt;
                }
                else
                {
                    // CollectToPlayer
                    if (f.Age < magnetDelay || collectorTarget == null)
                    {
                        f.Velocity *= Mathf.Exp(-4.2f * dt);
                        f.Position += f.Velocity * dt;
                    }
                    else
                    {
                        Vector3 toPlayer = playerTargetPos - f.Position;
                        float dist = toPlayer.magnitude;
                        if (dist <= collectDistance || f.Age > 1.6f)
                        {
                            f.Active = false;
                            CollectedCount++;
                            continue;
                        }

                        float pullSpeed = (magnetSpeed * _magnetMultiplier) + f.Age * 8f;
                        Vector3 desiredVel = (toPlayer / dist) * pullSpeed;
                        f.Velocity = Vector3.Lerp(f.Velocity, desiredVel, 1f - Mathf.Exp(-14f * dt));
                        f.Position += f.Velocity * dt;
                    }
                }

                f.Rotation = Quaternion.Normalize(Quaternion.Euler(f.AngularVelocity * dt) * f.Rotation);
                float shrink = f.Mode == FragmentMode.OverflowDrop
                    ? Mathf.Lerp(1f, 0.1f, f.Age / 1.35f)
                    : (f.Age > magnetDelay ? Mathf.Lerp(1f, 0.35f, (f.Age - magnetDelay) * 1.4f) : 1f);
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
                    float env = Mathf.Exp(-t * 48f);
                    float freq = Mathf.Lerp(620f, 190f, Mathf.Clamp01(t * 24f));
                    float body = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
                    float clickEnv = Mathf.Exp(-t * 170f);
                    float crack = ((float)rng.NextDouble() * 2f - 1f) * clickEnv * 0.55f;
                    data[i] = Mathf.Clamp((body * 0.85f + crack) * 0.85f, -1f, 1f);
                }
                else
                {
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

        private static AudioClip SynthesizeCoinClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.14f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 22f);
                float freq = t < 0.045f ? 987.77f : 1318.51f; // B5 -> E6 crisp coin chime
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.75f;
            }
            AudioClip clip = AudioClip.Create("BargeSellCoin", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeUpgradeClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.28f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 9.5f);
                float f1 = t < 0.08f ? 523.25f : (t < 0.16f ? 659.25f : 1046.5f); // C5 -> E5 -> C6
                data[i] = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) * 0.2f) * env;
            }
            AudioClip clip = AudioClip.Create("BargeUpgradeChime", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeOxygenBeepClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.09f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Sin(Mathf.PI * (t / duration));
                data[i] = Mathf.Sin(2f * Mathf.PI * 740f * t) * env * 0.55f;
            }
            AudioClip clip = AudioClip.Create("LowOxygenBeep", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeFoghornClip()
        {
            const int sampleRate = 44100;
            const float duration = 1.65f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float attack = Mathf.Clamp01(t / 0.18f);
                float release = Mathf.Clamp01((duration - t) / 0.42f);
                float env = attack * release;
                // Deep brass ship horn harmonics (C2 + G2 + C3)
                float s = Mathf.Sin(2f * Mathf.PI * 73.4f * t) * 0.55f +
                          Mathf.Sin(2f * Mathf.PI * 110.0f * t) * 0.32f +
                          Mathf.Sin(2f * Mathf.PI * 146.8f * t) * 0.22f +
                          Mathf.Sin(2f * Mathf.PI * 220.0f * t) * 0.10f;
                data[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.45) * env * 0.65f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("ShipFoghorn", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeContractFanfareClip()
        {
            const int sampleRate = 44100;
            const float duration = 0.68f;
            int samples = Mathf.CeilToInt(sampleRate * duration);
            float[] data = new float[samples];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5 E5 G5 C6
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                int nIdx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / 0.12f));
                float localT = t - nIdx * 0.12f;
                float env = Mathf.Exp(-localT * 6.5f) * Mathf.Clamp01((duration - t) / 0.12f);
                float f = notes[nIdx];
                data[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.72f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.20f) * env * 0.7f;
            }
            AudioClip clip = AudioClip.Create("ContractFanfare", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_fragmentMesh != null) Destroy(_fragmentMesh);
            if (_fragmentMaterial != null) Destroy(_fragmentMaterial);
            if (_popClip != null) Destroy(_popClip);
            if (_pearlClip != null) Destroy(_pearlClip);
            if (_sellCoinClip != null) Destroy(_sellCoinClip);
            if (_upgradeClip != null) Destroy(_upgradeClip);
            if (_oxygenBeepClip != null) Destroy(_oxygenBeepClip);
            if (_foghornClip != null) Destroy(_foghornClip);
            if (_contractFanfareClip != null) Destroy(_contractFanfareClip);
        }
    }
}
