using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Prototypes.Step1
{
    public struct PoppedBarnacle
    {
        public Vector3 Position;
        public Vector3 Normal;
        public float Scale;
        public Color Color;
        public bool IsPearl;
    }

    /// <summary>
    /// GPU-Instanced mass barnacle field with spatial hash chunks.
    /// Renders 5,000+ barnacles in a handful of Graphics.RenderMeshInstanced batches
    /// with zero per-barnacle GameObjects and zero per-frame GC allocations.
    /// </summary>
    public class BarnacleField : MonoBehaviour
    {
        private const int BatchSize = 1023;
        private const float CellSize = 1.25f;

        [Header("Generation Settings")]
        [SerializeField] private Transform[] pillarTargets;
        [SerializeField] private int targetBarnacleCount = 5000;
        [SerializeField] private int randomSeed = 4214;
        [SerializeField, Range(0f, 0.15f)] private float pearlChance = 0.035f;
        [SerializeField] private float minY = -9.2f;
        [SerializeField] private float maxY = -0.35f;
        [SerializeField] private float minScale = 0.12f;
        [SerializeField] private float maxScale = 0.30f;

        [Header("Rendering")]
        [SerializeField] private Material instancedMaterial;

        private struct BarnacleData
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Quaternion Rotation;
            public float BaseScale;
            public float Hp;
            public float MaxHp;
            public float WobbleTimer;
            public Vector4 BaseColor; // rgb = tint, a = emissive glow (0 normal, 1 pearl)
            public bool IsPearl;
            public bool Alive;
            public int GoldValue;
        }

        private BarnacleData[] _barnacles;
        private readonly Dictionary<Vector3Int, List<int>> _chunks = new();
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BatchSize];
        private readonly Vector4[] _batchColors = new Vector4[BatchSize];
        private readonly List<int> _wobblingIndices = new(256);

        private Mesh _barnacleMesh;
        private Material _runtimeMaterial;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private bool _matricesDirty = true;

        // Cached packed alive lists for ultra-fast GPU submission
        private Matrix4x4[] _aliveMatrices;
        private Vector4[] _aliveColors;
        private int _aliveCount;

        public int TotalCount { get; private set; }
        public int RemainingCount => _aliveCount;
        public float ClearedPercent => TotalCount > 0 ? (1f - (_aliveCount / (float)TotalCount)) * 100f : 100f;

        private static readonly Color[] NormalPalette =
        {
            new Color(0.79f, 0.77f, 0.72f, 0f), // Chalky shell
            new Color(0.68f, 0.67f, 0.65f, 0f), // Wet limestone
            new Color(0.60f, 0.56f, 0.64f, 0f), // Dusty barnacle violet
            new Color(0.73f, 0.70f, 0.63f, 0f), // Sandy bone
        };

        private static readonly Vector4 PearlColor = new(1.0f, 0.86f, 0.34f, 0.95f);
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            _barnacleMesh = BarnacleMeshGenerator.CreateLowPolyBarnacleMesh();
            _mpb = new MaterialPropertyBlock();

            if (instancedMaterial != null)
            {
                _runtimeMaterial = new Material(instancedMaterial) { enableInstancing = true };
            }
            else
            {
                Shader shader = Shader.Find("Barnacle/LowPolyInstancedURP");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Lit");
                }
                _runtimeMaterial = new Material(shader) { enableInstancing = true };
            }

            _renderParams = new RenderParams(_runtimeMaterial)
            {
                matProps = _mpb,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 200f)
            };
        }

        private void Start()
        {
            if (pillarTargets != null && pillarTargets.Length > 0)
            {
                GenerateOnPillars(pillarTargets);
            }
        }

        public void SetPillars(Transform[] pillars)
        {
            pillarTargets = pillars;
        }

        public void GenerateOnPillars(Transform[] pillars)
        {
            pillarTargets = pillars;
            _chunks.Clear();
            _wobblingIndices.Clear();

            var rng = new System.Random(randomSeed);
            var list = new List<BarnacleData>(targetBarnacleCount);

            int perPillar = Mathf.Max(1, targetBarnacleCount / pillars.Length);

            for (int p = 0; p < pillars.Length; p++)
            {
                Transform pillar = pillars[p];
                if (pillar == null) continue;

                // Support cylindrical pier pillars (local scale x/z = diameter, y = height or Capsule/Cylinder)
                float radius = pillar.lossyScale.x * 0.5f;
                Vector3 center = pillar.position;
                float pMinY = Mathf.Max(minY, center.y - pillar.lossyScale.y + 0.25f);
                float pMaxY = Mathf.Min(maxY, center.y + pillar.lossyScale.y - 0.15f);
                if (pMaxY <= pMinY)
                {
                    pMinY = minY;
                    pMaxY = maxY;
                }

                // Create organic dense barnacle clusters (multi-cluster noise bias)
                int clusterCount = 12;
                float[] clusterAngle = new float[clusterCount];
                float[] clusterY = new float[clusterCount];
                for (int c = 0; c < clusterCount; c++)
                {
                    clusterAngle[c] = (float)rng.NextDouble() * Mathf.PI * 2f;
                    clusterY[c] = Mathf.Lerp(pMinY, pMaxY, (float)rng.NextDouble());
                }

                for (int i = 0; i < perPillar; i++)
                {
                    float angle;
                    float y;

                    // 72% clustered around colonies, 28% scattered evenly across the pillar
                    if (rng.NextDouble() < 0.72)
                    {
                        int cIdx = rng.Next(clusterCount);
                        angle = clusterAngle[cIdx] + ((float)rng.NextDouble() - 0.5f) * 1.35f;
                        y = Mathf.Clamp(clusterY[cIdx] + ((float)rng.NextDouble() - 0.5f) * 2.2f, pMinY, pMaxY);
                    }
                    else
                    {
                        angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                        y = Mathf.Lerp(pMinY, pMaxY, (float)rng.NextDouble());
                    }

                    Vector3 normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 pos = new Vector3(center.x, y, center.z) + normal * (radius - 0.015f);

                    bool isPearl = rng.NextDouble() < pearlChance;
                    float scale = isPearl
                        ? Mathf.Lerp(maxScale * 0.95f, maxScale * 1.25f, (float)rng.NextDouble())
                        : Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());

                    Quaternion alignUp = Quaternion.FromToRotation(Vector3.up, normal);
                    Quaternion spin = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, normal);

                    Vector4 col;
                    if (isPearl)
                    {
                        col = PearlColor;
                    }
                    else
                    {
                        Color baseC = NormalPalette[rng.Next(NormalPalette.Length)];
                        float jitter = Mathf.Lerp(0.90f, 1.10f, (float)rng.NextDouble());
                        col = new Vector4(baseC.r * jitter, baseC.g * jitter, baseC.b * jitter, 0f);
                    }

                    int idx = list.Count;
                    list.Add(new BarnacleData
                    {
                        Position = pos,
                        Normal = normal,
                        Rotation = spin * alignUp,
                        BaseScale = scale,
                        Hp = isPearl ? 2.6f : 1.0f,
                        MaxHp = isPearl ? 2.6f : 1.0f,
                        WobbleTimer = 0f,
                        BaseColor = col,
                        IsPearl = isPearl,
                        Alive = true,
                        GoldValue = isPearl ? 50 : 1
                    });

                    Vector3Int cell = WorldToCell(pos);
                    if (!_chunks.TryGetValue(cell, out List<int> bucket))
                    {
                        bucket = new List<int>(32);
                        _chunks.Add(cell, bucket);
                    }
                    bucket.Add(idx);
                }
            }

            _barnacles = list.ToArray();
            TotalCount = _barnacles.Length;
            _aliveMatrices = new Matrix4x4[TotalCount];
            _aliveColors = new Vector4[TotalCount];
            RebuildAliveBuffers();
        }

        /// <summary>
        /// Checks if any live barnacle lies near a ray hit point (used for crosshair ring feedback).
        /// </summary>
        public bool HasBarnacleNear(Vector3 point, float radius, out float normalizedHp)
        {
            normalizedHp = 1f;
            if (_barnacles == null || _aliveCount == 0) return false;

            float rSq = radius * radius;
            Vector3Int minCell = WorldToCell(point - Vector3.one * radius);
            Vector3Int maxCell = WorldToCell(point + Vector3.one * radius);

            float closestSq = rSq;
            bool found = false;

            for (int x = minCell.x; x <= maxCell.x; x++)
            for (int y = minCell.y; y <= maxCell.y; y++)
            for (int z = minCell.z; z <= maxCell.z; z++)
            {
                if (!_chunks.TryGetValue(new Vector3Int(x, y, z), out List<int> bucket)) continue;
                for (int i = 0; i < bucket.Count; i++)
                {
                    int idx = bucket[i];
                    if (!_barnacles[idx].Alive) continue;
                    float dSq = (_barnacles[idx].Position - point).sqrMagnitude;
                    if (dSq < closestSq)
                    {
                        closestSq = dSq;
                        normalizedHp = Mathf.Clamp01(_barnacles[idx].Hp / _barnacles[idx].MaxHp);
                        found = true;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Damages all barnacles within radius of hitPoint. Zero-GC via caller-supplied poppedBuffer.
        /// </summary>
        public int Scrape(
            Vector3 hitPoint,
            float radius,
            float damage,
            List<PoppedBarnacle> poppedBuffer,
            out int goldEarned,
            out bool hitPearl)
        {
            poppedBuffer.Clear();
            goldEarned = 0;
            hitPearl = false;
            if (_barnacles == null || _aliveCount == 0) return 0;

            float rSq = radius * radius;
            Vector3Int minCell = WorldToCell(hitPoint - Vector3.one * radius);
            Vector3Int maxCell = WorldToCell(hitPoint + Vector3.one * radius);

            int destroyed = 0;
            bool anyChanged = false;

            for (int x = minCell.x; x <= maxCell.x; x++)
            for (int y = minCell.y; y <= maxCell.y; y++)
            for (int z = minCell.z; z <= maxCell.z; z++)
            {
                if (!_chunks.TryGetValue(new Vector3Int(x, y, z), out List<int> bucket)) continue;
                for (int i = 0; i < bucket.Count; i++)
                {
                    int idx = bucket[i];
                    if (!_barnacles[idx].Alive) continue;

                    float dSq = (_barnacles[idx].Position - hitPoint).sqrMagnitude;
                    if (dSq > rSq) continue;

                    // Soft radial falloff so center pops first, edges crack next
                    float dist01 = Mathf.Sqrt(dSq) / Mathf.Max(0.001f, radius);
                    float falloff = Mathf.Lerp(1.0f, 0.55f, dist01);

                    _barnacles[idx].Hp -= damage * falloff;
                    _barnacles[idx].WobbleTimer = 0.14f;
                    anyChanged = true;

                    if (_barnacles[idx].Hp <= 0f)
                    {
                        _barnacles[idx].Alive = false;
                        destroyed++;
                        goldEarned += _barnacles[idx].GoldValue;
                        if (_barnacles[idx].IsPearl) hitPearl = true;

                        Vector4 c = _barnacles[idx].BaseColor;
                        poppedBuffer.Add(new PoppedBarnacle
                        {
                            Position = _barnacles[idx].Position,
                            Normal = _barnacles[idx].Normal,
                            Scale = _barnacles[idx].BaseScale,
                            Color = new Color(c.x, c.y, c.z, 1f),
                            IsPearl = _barnacles[idx].IsPearl
                        });
                    }
                    else if (!_wobblingIndices.Contains(idx))
                    {
                        _wobblingIndices.Add(idx);
                    }
                }
            }

            if (anyChanged)
            {
                _matricesDirty = true;
            }

            return destroyed;
        }

        private void Update()
        {
            if (_barnacles == null || _barnacleMesh == null || _runtimeMaterial == null) return;

            if (_wobblingIndices.Count > 0)
            {
                float dt = Time.deltaTime;
                for (int i = _wobblingIndices.Count - 1; i >= 0; i--)
                {
                    int idx = _wobblingIndices[i];
                    if (!_barnacles[idx].Alive)
                    {
                        _wobblingIndices.RemoveAt(i);
                        continue;
                    }

                    _barnacles[idx].WobbleTimer -= dt;
                    if (_barnacles[idx].WobbleTimer <= 0f)
                    {
                        _barnacles[idx].WobbleTimer = 0f;
                        _wobblingIndices.RemoveAt(i);
                    }
                    _matricesDirty = true;
                }
            }

            if (_matricesDirty)
            {
                RebuildAliveBuffers();
            }

            RenderAliveBatches();
        }

        private void RebuildAliveBuffers()
        {
            _matricesDirty = false;
            int write = 0;

            for (int i = 0; i < _barnacles.Length; i++)
            {
                if (!_barnacles[i].Alive) continue;

                ref BarnacleData b = ref _barnacles[i];
                float hpRatio = Mathf.Clamp01(b.Hp / b.MaxHp);
                float scale = b.BaseScale * Mathf.Lerp(0.72f, 1.0f, hpRatio);

                Vector3 pos = b.Position;
                if (b.WobbleTimer > 0f)
                {
                    float wobble = Mathf.Sin(b.WobbleTimer * 75f) * 0.035f;
                    pos += b.Normal * (0.025f * (b.WobbleTimer / 0.14f));
                    scale *= 1f + wobble;
                }

                _aliveMatrices[write] = Matrix4x4.TRS(pos, b.Rotation, new Vector3(scale, scale, scale));

                // Brighten slightly while damaged for crisp hit flash feedback
                Vector4 col = b.BaseColor;
                if (b.WobbleTimer > 0f)
                {
                    float flash = (b.WobbleTimer / 0.14f) * 0.35f;
                    col.x = Mathf.Min(1f, col.x + flash);
                    col.y = Mathf.Min(1f, col.y + flash);
                    col.z = Mathf.Min(1f, col.z + flash);
                    col.w = Mathf.Min(1f, col.w + flash);
                }
                _aliveColors[write] = col;
                write++;
            }

            _aliveCount = write;
        }

        private void RenderAliveBatches()
        {
            if (_aliveCount == 0) return;

            int offset = 0;
            while (offset < _aliveCount)
            {
                int count = Mathf.Min(BatchSize, _aliveCount - offset);
                System.Array.Copy(_aliveMatrices, offset, _batchMatrices, 0, count);
                System.Array.Copy(_aliveColors, offset, _batchColors, 0, count);

                _mpb.Clear();
                _mpb.SetVectorArray(BaseColorPropId, _batchColors);

                Graphics.RenderMeshInstanced(_renderParams, _barnacleMesh, 0, _batchMatrices, count);
                offset += count;
            }
        }

        private static Vector3Int WorldToCell(Vector3 pos)
        {
            return new Vector3Int(
                Mathf.FloorToInt(pos.x / CellSize),
                Mathf.FloorToInt(pos.y / CellSize),
                Mathf.FloorToInt(pos.z / CellSize));
        }

        private void OnDestroy()
        {
            if (_barnacleMesh != null) Destroy(_barnacleMesh);
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
        }
    }
}
