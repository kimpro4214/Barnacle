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
    /// Supports both arbitrary 3D Ship Hull Meshes (sampled area-weighted on submerged hull triangles
    /// and moving WITH the ship during Sail-In / Sail-Out cutscenes!) and legacy cylinder pillars.
    /// </summary>
    public class BarnacleField : MonoBehaviour
    {
        private const int BatchSize = 1023;
        private const float CellSize = 1.35f;

        [Header("Generation Settings")]
        [SerializeField] private Transform[] pillarTargets;
        [SerializeField] private int targetBarnacleCount = 200;
        [SerializeField] private int randomSeed = 4214;
        [SerializeField, Range(0f, 0.15f)] private float pearlChance = 0.04f;
        [SerializeField] private float minScale = 0.16f;
        [SerializeField] private float maxScale = 0.34f;

        [Header("Rendering")]
        [SerializeField] private Material instancedMaterial;

        private struct BarnacleData
        {
            public Vector3 LocalPos;
            public Vector3 LocalNormal;
            public Quaternion LocalRot;
            public Vector3 WorldPos;
            public Vector3 WorldNormal;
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
        private Transform _attachedHost;
        private bool _hostIsMoving;

        private readonly Dictionary<Vector3Int, List<int>> _chunks = new();
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BatchSize];
        private readonly Vector4[] _batchColors = new Vector4[BatchSize];
        private readonly List<int> _wobblingIndices = new(256);

        private Mesh _barnacleMesh;
        private Material _runtimeMaterial;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private bool _matricesDirty = true;

        private Matrix4x4[] _aliveMatrices;
        private Vector4[] _aliveColors;
        private int _aliveCount;

        public int TotalCount { get; private set; }
        public int RemainingCount => _aliveCount;
        public float ClearedPercent => TotalCount > 0 ? (1f - (_aliveCount / (float)TotalCount)) * 100f : 100f;

        private static readonly Color[] NormalPalette =
        {
            new Color(0.80f, 0.78f, 0.73f, 0f), // Chalky shell
            new Color(0.68f, 0.67f, 0.65f, 0f), // Wet limestone
            new Color(0.62f, 0.58f, 0.66f, 0f), // Dusty barnacle violet
            new Color(0.74f, 0.71f, 0.64f, 0f), // Sandy bone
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
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                _runtimeMaterial = new Material(shader) { enableInstancing = true };
            }

            _renderParams = new RenderParams(_runtimeMaterial)
            {
                matProps = _mpb,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 400f)
            };
        }

        private void Start()
        {
            if (_barnacles == null && pillarTargets != null && pillarTargets.Length > 0)
            {
                GenerateOnPillars(pillarTargets);
            }
        }

        public void SetPillars(Transform[] pillars) => pillarTargets = pillars;

        public void SetHostMoving(bool moving)
        {
            _hostIsMoving = moving;
            if (!moving && _barnacles != null && _barnacles.Length > 0)
            {
                RebuildWorldPositionsAndChunks();
            }
        }

        public void ClearField()
        {
            _barnacles = null;
            _attachedHost = null;
            _chunks.Clear();
            _wobblingIndices.Clear();
            TotalCount = 0;
            _aliveCount = 0;
        }

        /// <summary>
        /// Dev/testing helper: marks every remaining barnacle on the current ship as cleared
        /// while keeping TotalCount intact so 100% completion triggers cleanly.
        /// </summary>
        public void ClearAllRemaining(out int clearedCount, out int totalGold)
        {
            clearedCount = 0;
            totalGold = 0;
            if (_barnacles == null || _aliveCount == 0) return;

            for (int i = 0; i < _barnacles.Length; i++)
            {
                if (!_barnacles[i].Alive) continue;
                _barnacles[i].Alive = false;
                clearedCount++;
                totalGold += _barnacles[i].GoldValue;
            }

            _wobblingIndices.Clear();
            _aliveCount = 0;
            _matricesDirty = true;
        }

        /// <summary>
        /// Samples barnacles across the submerged outer hull triangles of a 3D ship hull mesh.
        /// Stores local coordinates relative to hullTransform so barnacles ride along during Sail-In cutscenes!
        /// </summary>
        public void GenerateOnShipHull(
            MeshFilter hullMeshFilter,
            int count,
            int seed,
            float baseBarnacleHp = 1.0f,
            int baseGoldValue = 1,
            float scaleBoost = 1.0f,
            bool startMoving = false)
        {
            _chunks.Clear();
            _wobblingIndices.Clear();

            if (hullMeshFilter == null || hullMeshFilter.sharedMesh == null)
            {
                ClearField();
                return;
            }

            Mesh mesh = hullMeshFilter.sharedMesh;
            Transform host = hullMeshFilter.transform;
            _attachedHost = host;
            _hostIsMoving = startMoving;

            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;

            // Filter to submerged bottom & side hull faces (exclude top waterline cap normal.y > 0.45)
            var validTris = new List<int>(tris.Length / 3);
            var cumulativeAreas = new List<float>(tris.Length / 3);
            var triCenters = new List<Vector3>(tris.Length / 3);
            float totalArea = 0f;

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 v0 = verts[tris[i]];
                Vector3 v1 = verts[tris[i + 1]];
                Vector3 v2 = verts[tris[i + 2]];

                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                float area = cross.magnitude * 0.5f;
                if (area < 0.0005f) continue;

                Vector3 n = cross.normalized;
                Vector3 center = (v0 + v1 + v2) / 3f;

                // Keep only submerged hull belly & sides (local y < -0.05 and not upward top-cap)
                if (n.y > 0.45f || center.y > -0.05f) continue;

                totalArea += area;
                validTris.Add(i);
                cumulativeAreas.Add(totalArea);
                triCenters.Add(center);
            }

            if (validTris.Count == 0 || totalArea <= 0f)
            {
                ClearField();
                return;
            }

            var rng = new System.Random(seed);

            // Pick organic colony seeds on the hull so barnacles form realistic dense patches
            int colonyCount = Mathf.Clamp(count / 25, 6, 36);
            int[] colonyTriIndices = new int[colonyCount];
            for (int c = 0; c < colonyCount; c++)
            {
                colonyTriIndices[c] = PickWeightedTriangle(cumulativeAreas, totalArea, (float)rng.NextDouble());
            }

            var list = new BarnacleData[count];
            float sMin = minScale * scaleBoost;
            float sMax = maxScale * scaleBoost;

            for (int i = 0; i < count; i++)
            {
                int pickedSlot;
                if (rng.NextDouble() < 0.65)
                {
                    // Bias near a colony triangle or its neighbor
                    int baseSlot = colonyTriIndices[rng.Next(colonyCount)];
                    int offset = rng.Next(-6, 7);
                    pickedSlot = Mathf.Clamp(baseSlot + offset, 0, validTris.Count - 1);
                }
                else
                {
                    pickedSlot = PickWeightedTriangle(cumulativeAreas, totalArea, (float)rng.NextDouble());
                }

                int triStart = validTris[pickedSlot];
                Vector3 v0 = verts[tris[triStart]];
                Vector3 v1 = verts[tris[triStart + 1]];
                Vector3 v2 = verts[tris[triStart + 2]];

                // Uniform barycentric point inside triangle
                float r1 = (float)rng.NextDouble();
                float r2 = (float)rng.NextDouble();
                if (r1 + r2 > 1f)
                {
                    r1 = 1f - r1;
                    r2 = 1f - r2;
                }
                Vector3 localPos = v0 + r1 * (v1 - v0) + r2 * (v2 - v0);
                Vector3 localNormal = Vector3.Cross(v1 - v0, v2 - v0).normalized;

                // Embed base slightly into hull so zero floating gap
                localPos -= localNormal * 0.02f;

                bool isPearl = rng.NextDouble() < pearlChance;
                float scale = isPearl
                    ? Mathf.Lerp(sMax * 0.95f, sMax * 1.25f, (float)rng.NextDouble())
                    : Mathf.Lerp(sMin, sMax, (float)rng.NextDouble());

                Quaternion alignUp = Quaternion.FromToRotation(Vector3.up, localNormal);
                Quaternion spin = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, localNormal);

                Vector4 col;
                if (isPearl)
                {
                    col = PearlColor;
                }
                else
                {
                    Color baseC = NormalPalette[rng.Next(NormalPalette.Length)];
                    float jitter = Mathf.Lerp(0.88f, 1.12f, (float)rng.NextDouble());
                    col = new Vector4(baseC.r * jitter, baseC.g * jitter, baseC.b * jitter, 0f);
                }

                float hp = isPearl ? baseBarnacleHp * 2.5f : baseBarnacleHp;
                list[i] = new BarnacleData
                {
                    LocalPos = localPos,
                    LocalNormal = localNormal,
                    LocalRot = spin * alignUp,
                    BaseScale = scale,
                    Hp = hp,
                    MaxHp = hp,
                    WobbleTimer = 0f,
                    BaseColor = col,
                    IsPearl = isPearl,
                    Alive = true,
                    GoldValue = isPearl ? baseGoldValue * 25 : baseGoldValue
                };
            }

            _barnacles = list;
            TotalCount = _barnacles.Length;
            _aliveMatrices = new Matrix4x4[TotalCount];
            _aliveColors = new Vector4[TotalCount];

            RebuildWorldPositionsAndChunks();
        }

        public void GenerateOnPillars(Transform[] pillars)
        {
            pillarTargets = pillars;
            _attachedHost = null;
            _hostIsMoving = false;
            _chunks.Clear();
            _wobblingIndices.Clear();

            var rng = new System.Random(randomSeed);
            var list = new List<BarnacleData>(targetBarnacleCount);
            int perPillar = Mathf.Max(1, targetBarnacleCount / pillars.Length);

            for (int p = 0; p < pillars.Length; p++)
            {
                Transform pillar = pillars[p];
                if (pillar == null) continue;

                float radius = pillar.lossyScale.x * 0.5f;
                Vector3 center = pillar.position;
                float pMinY = Mathf.Max(-9.2f, center.y - pillar.lossyScale.y + 0.25f);
                float pMaxY = Mathf.Min(-0.35f, center.y + pillar.lossyScale.y - 0.15f);

                for (int i = 0; i < perPillar; i++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float y = Mathf.Lerp(pMinY, pMaxY, (float)rng.NextDouble());
                    Vector3 normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 pos = new Vector3(center.x, y, center.z) + normal * (radius - 0.015f);

                    bool isPearl = rng.NextDouble() < pearlChance;
                    float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                    Quaternion rot = Quaternion.AngleAxis((float)rng.NextDouble() * 360f, normal) * Quaternion.FromToRotation(Vector3.up, normal);
                    Color baseC = NormalPalette[rng.Next(NormalPalette.Length)];

                    list.Add(new BarnacleData
                    {
                        LocalPos = pos,
                        LocalNormal = normal,
                        LocalRot = rot,
                        WorldPos = pos,
                        WorldNormal = normal,
                        BaseScale = scale,
                        Hp = isPearl ? 2.6f : 1.0f,
                        MaxHp = isPearl ? 2.6f : 1.0f,
                        BaseColor = isPearl ? PearlColor : new Vector4(baseC.r, baseC.g, baseC.b, 0f),
                        IsPearl = isPearl,
                        Alive = true,
                        GoldValue = isPearl ? 50 : 1
                    });
                }
            }

            _barnacles = list.ToArray();
            TotalCount = _barnacles.Length;
            _aliveMatrices = new Matrix4x4[TotalCount];
            _aliveColors = new Vector4[TotalCount];
            RebuildWorldPositionsAndChunks();
        }

        public void RebuildWorldPositionsAndChunks()
        {
            _chunks.Clear();
            if (_barnacles == null) return;

            bool hasHost = _attachedHost != null;
            for (int i = 0; i < _barnacles.Length; i++)
            {
                if (!_barnacles[i].Alive) continue;

                if (hasHost)
                {
                    _barnacles[i].WorldPos = _attachedHost.TransformPoint(_barnacles[i].LocalPos);
                    _barnacles[i].WorldNormal = _attachedHost.TransformDirection(_barnacles[i].LocalNormal).normalized;
                }
                else
                {
                    _barnacles[i].WorldPos = _barnacles[i].LocalPos;
                    _barnacles[i].WorldNormal = _barnacles[i].LocalNormal;
                }

                Vector3Int cell = WorldToCell(_barnacles[i].WorldPos);
                if (!_chunks.TryGetValue(cell, out List<int> bucket))
                {
                    bucket = new List<int>(24);
                    _chunks.Add(cell, bucket);
                }
                bucket.Add(i);
            }

            _matricesDirty = true;
            RebuildAliveBuffers();
        }

        public bool HasBarnacleNear(Vector3 point, float radius, out float normalizedHp)
        {
            normalizedHp = 1f;
            if (_barnacles == null || _aliveCount == 0 || _hostIsMoving) return false;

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
                    float dSq = (_barnacles[idx].WorldPos - point).sqrMagnitude;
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
            if (_barnacles == null || _aliveCount == 0 || _hostIsMoving) return 0;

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

                    float dSq = (_barnacles[idx].WorldPos - hitPoint).sqrMagnitude;
                    if (dSq > rSq) continue;

                    float dist01 = Mathf.Sqrt(dSq) / Mathf.Max(0.001f, radius);
                    float falloff = Mathf.Lerp(1.0f, 0.58f, dist01);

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
                            Position = _barnacles[idx].WorldPos,
                            Normal = _barnacles[idx].WorldNormal,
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

            if (anyChanged) _matricesDirty = true;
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

            if (_matricesDirty || _hostIsMoving)
            {
                RebuildAliveBuffers();
            }

            RenderAliveBatches();
        }

        private void RebuildAliveBuffers()
        {
            _matricesDirty = false;
            int write = 0;

            bool hasHost = _attachedHost != null;
            Matrix4x4 hostMatrix = hasHost ? _attachedHost.localToWorldMatrix : Matrix4x4.identity;
            Quaternion hostRot = hasHost ? _attachedHost.rotation : Quaternion.identity;

            for (int i = 0; i < _barnacles.Length; i++)
            {
                if (!_barnacles[i].Alive) continue;

                ref BarnacleData b = ref _barnacles[i];
                float hpRatio = Mathf.Clamp01(b.Hp / b.MaxHp);
                float scale = b.BaseScale * Mathf.Lerp(0.72f, 1.0f, hpRatio);

                Vector3 worldPos = hasHost ? hostMatrix.MultiplyPoint3x4(b.LocalPos) : b.LocalPos;
                Vector3 worldNormal = hasHost ? (hostRot * b.LocalNormal).normalized : b.LocalNormal;
                Quaternion worldRot = hasHost ? Quaternion.Normalize(hostRot * b.LocalRot) : Quaternion.Normalize(b.LocalRot);

                if (b.WobbleTimer > 0f)
                {
                    float wobble = Mathf.Sin(b.WobbleTimer * 75f) * 0.035f;
                    worldPos += worldNormal * (0.025f * (b.WobbleTimer / 0.14f));
                    scale *= 1f + wobble;
                }

                _aliveMatrices[write] = Matrix4x4.TRS(worldPos, worldRot, new Vector3(scale, scale, scale));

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

        private static int PickWeightedTriangle(List<float> cumulativeAreas, float totalArea, float rand01)
        {
            float target = rand01 * totalArea;
            int lo = 0;
            int hi = cumulativeAreas.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cumulativeAreas[mid] < target) lo = mid + 1;
                else hi = mid;
            }
            return lo;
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
