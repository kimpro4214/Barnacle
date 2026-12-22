using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Barnacle.Barnacles
{
    /// <summary>
    /// Multi-bay GPU-Instanced Barnacle Field for the Open Harbor Bay.
    /// Supports BOTH outward-normal 3D ship/sub/whale hull meshes AND harbor pier pilings (원기둥)
    /// simultaneously, with per-bay cluster count weights (1 -> 10B+ scale at 60+ FPS).
    /// </summary>
    public class BarnacleClusterField : MonoBehaviour
    {
        private const int BatchSize = 1023;
        private const float CellSize = 1.6f;

        [SerializeField] private Material instancedMaterial;

        public struct BayHostStats
        {
            public int VisualTotal;
            public int VisualRemaining;
            public double WeightedTotal;
            public double WeightedRemaining;
            public float ClearedPercent => VisualTotal > 0 ? (1f - (VisualRemaining / (float)VisualTotal)) * 100f : 100f;
            public bool IsCleared => VisualTotal > 0 && VisualRemaining == 0;
        }

        private struct BarnacleEntry
        {
            public int HostId;
            public int RenderGroup;
            public int BayIndex;
            public Transform HostTransform;
            public Vector3 LocalPos;
            public Vector3 LocalNormal;
            public Quaternion LocalRot;
            public Vector3 WorldPos;
            public Vector3 WorldNormal;
            public Quaternion WorldRot;
            public float BaseScale;
            public float Hp;
            public float MaxHp;
            public int LayersRemaining;
            public int MaxLayers;
            public float WobbleTimer;
            public Vector4 BaseColor;
            public double CountWeight;
            public double GoldValue;
            public bool IsPearl;
            public bool Alive;
        }

        private class BayRenderChunk
        {
            public readonly List<int> EntryIndices = new(4096);
            public Matrix4x4[] Matrices = System.Array.Empty<Matrix4x4>();
            public Vector4[] Colors = System.Array.Empty<Vector4>();
            public int AliveCount;
            public int Zone;
            public int Remaining;
            public Bounds Bounds;
            public bool Dirty = true;
        }

        private readonly List<BarnacleEntry> _entries = new(160000);
        private readonly Stack<int> _freeEntrySlots = new(65536);
        private readonly Dictionary<int, bool> _hostMovingFlags = new();
        private readonly Dictionary<int, BayHostStats> _bayStats = new();
        private readonly Dictionary<int, BayRenderChunk> _bayChunks = new();
        private readonly Dictionary<(int, Vector3Int),int> _renderLookup = new();
        private readonly List<BayRenderChunk> _renderGroups = new();
        private readonly Stack<int> _freeRenderGroups = new(256);
        private readonly Dictionary<Vector3Int, List<int>> _chunks = new();
        private readonly List<int> _wobblingIndices = new(512);

        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BatchSize];
        private readonly Vector4[] _batchColors = new Vector4[BatchSize];
        private readonly int[] _pendingTotal = new int[Barnacle.Core.HarborEconomyManager.MaxZones];
        private readonly int[] _pendingRemaining = new int[Barnacle.Core.HarborEconomyManager.MaxZones];
        private readonly Dictionary<int, SurfaceRestoration> _restoration = new();
        public event System.Action<int, Vector3, Vector3> OnShellPeeled;

        public sealed class HostProgress
        {
            public struct Shell { public float Hp; public int Layers; }
            public Shell[] Shells;
            public int Total, Remaining;
        }
        private readonly Plane[] _planes = new Plane[6];
        private int _aliveCount;
        private bool _anyHostMoving;
        private int _nextHostId = 1;

        private Mesh _barnacleMesh, _distantMesh;
        private Material _runtimeMaterial;
        private Shader _restorationShader;
        private MaterialPropertyBlock _mpb;
        private RenderParams _renderParams;
        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");

        private static readonly Color[][] BayPalettes =
        {
            // Zone 1 (Coastal Yacht): Chalky limestone & shell
            new[] { new Color(0.84f, 0.82f, 0.76f, 0f), new Color(0.72f, 0.71f, 0.68f, 0f), new Color(0.77f, 0.74f, 0.67f, 0f) },
            // Zone 2 (Twin Trawlers): Mossy olive-grey & crusty bronze
            new[] { new Color(0.62f, 0.66f, 0.56f, 0f), new Color(0.72f, 0.66f, 0.54f, 0f), new Color(0.55f, 0.58f, 0.54f, 0f) },
            // Zone 3 (Cargo Freighter): Armored slate-violet & heavy coral crust
            new[] { new Color(0.56f, 0.50f, 0.64f, 0f), new Color(0.66f, 0.56f, 0.62f, 0f), new Color(0.48f, 0.46f, 0.56f, 0f) },
            // Zone 4 (Giant Cargo Terminal): Deep ocean rust-teal barnacles
            new[] { new Color(0.44f, 0.64f, 0.66f, 0.12f), new Color(0.68f, 0.54f, 0.44f, 0.10f), new Color(0.50f, 0.58f, 0.62f, 0.12f) },
            // Zone 5 (Modeled Whale Sanctuary): Bioluminescent cyan-pearl whale barnacles
            new[] { new Color(0.32f, 0.84f, 0.90f, 0.35f), new Color(0.46f, 0.74f, 0.96f, 0.30f), new Color(0.36f, 0.92f, 0.78f, 0.35f) },
            // Zone 6 (Grand Modeled Mega Cruise Liner): Golden-emerald royal crust
            new[] { new Color(.31f,.37f,.41f,.03f), new Color(.22f,.31f,.29f,.04f), new Color(.39f,.34f,.3f,.05f) },
        };

        private static readonly Vector4 PearlColor = new(.92f, .46f, .035f, .6f);

        private void Awake()
        {
            _barnacleMesh = BarnacleMeshGenerator.CreateLowPolyBarnacleMesh();
            _distantMesh = BarnacleMeshGenerator.CreateLowPolyBarnacleMesh(true);
            _restorationShader = Resources.Load<Shader>("HullRestorationOverlay");
            _mpb = new MaterialPropertyBlock();

            if (instancedMaterial != null)
            {
                _runtimeMaterial = new Material(instancedMaterial) { enableInstancing = true };
            }
            else
            {
                Shader shader = Shader.Find("Barnacle/ProductionInstancedURP");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                _runtimeMaterial = new Material(shader) { enableInstancing = true };
            }

            _renderParams = new RenderParams(_runtimeMaterial)
            {
                matProps = _mpb,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(new Vector3(0f, 20f, 220f), new Vector3(450f, 160f, 1200f))
            };
        }

        public BayHostStats GetBayStats(int bayIndex)
        {
            _bayStats.TryGetValue(bayIndex, out var stats);
            if ((uint)bayIndex >= _pendingTotal.Length) return stats;
            stats.VisualTotal += _pendingTotal[bayIndex];
            stats.VisualRemaining += _pendingRemaining[bayIndex];
            stats.WeightedTotal += _pendingTotal[bayIndex];
            stats.WeightedRemaining += _pendingRemaining[bayIndex];
            return stats;
        }

        public void Reserve(int bayIndex, int count) => Reserve(bayIndex,count,count);
        public void Reserve(int bayIndex, int total, int remaining)
        {
            _pendingTotal[bayIndex] += total;
            _pendingRemaining[bayIndex] += remaining;
        }

        public HostProgress CaptureHostProgress(int hostId)
        {
            var progress = new HostProgress();
            if (!_bayChunks.TryGetValue(hostId, out var hostChunk))
            {
                progress.Shells = System.Array.Empty<HostProgress.Shell>();
                return progress;
            }
            var indices = hostChunk.EntryIndices;
            var shells = new HostProgress.Shell[indices.Count];
            for (int i = 0; i < indices.Count; i++)
            {
                var entry = _entries[indices[i]];
                shells[i] = new HostProgress.Shell { Hp = entry.Hp, Layers = entry.LayersRemaining };
                progress.Total += entry.MaxLayers;
                progress.Remaining += entry.LayersRemaining;
            }
            progress.Shells = shells;
            return progress;
        }
        public int RemainingOnHost(int id) => _bayChunks.TryGetValue(id, out var chunk) ? chunk.Remaining : 0;
        public bool HasPending(int zone) => _pendingRemaining[zone] > 0;
        public bool NeedsBotSite(int zone) => HasPending(zone) &&
            (!_bayStats.TryGetValue(zone, out var stats) || stats.VisualRemaining == 0);


        public void SetHostMoving(int hostId, bool moving)
        {
            _hostMovingFlags[hostId] = moving;
            RecalculateAnyMoving();
            if (!moving)
            {
                RebuildWorldPositionsAndChunks();
            }
        }

        public void RemoveHost(int hostId)
        {
            _hostMovingFlags.Remove(hostId);
            if (_restoration.Remove(hostId, out var surface)) surface.Dispose();
            RecalculateAnyMoving();

            if (!_bayChunks.TryGetValue(hostId, out var hostChunk)) return;
            _bayChunks.Remove(hostId);

            int zone = hostChunk.Zone;
            int remVisTotal = 0, remVisAlive = 0;
            double remWeightTotal = 0, remWeightAlive = 0;
            var indices = hostChunk.EntryIndices;

            // Remove only this host's entries in O(hostCount) without rebuilding the rest of the harbor!
            for (int i = indices.Count - 1; i >= 0; i--)
            {
                int idx = indices[i];
                BarnacleEntry e = _entries[idx];
                int maxL = Mathf.Max(1, e.MaxLayers);
                remVisTotal += maxL;
                remWeightTotal += e.CountWeight * maxL;
                if (e.Alive && e.LayersRemaining > 0)
                {
                    remVisAlive += e.LayersRemaining;
                    remWeightAlive += e.CountWeight * e.LayersRemaining;
                    _aliveCount = Mathf.Max(0, _aliveCount - 1);
                }

                if (_chunks.TryGetValue(WorldToCell(e.WorldPos), out var bucket))
                    bucket.Remove(idx);

                e.Alive = false;
                e.LayersRemaining = 0;
                e.WobbleTimer = 0f;
                e.HostId = -1;
                _entries[idx] = e;
                _freeEntrySlots.Push(idx);
            }

            if (_bayStats.TryGetValue(zone, out var st))
            {
                st.VisualTotal = Mathf.Max(0, st.VisualTotal - remVisTotal);
                st.VisualRemaining = Mathf.Max(0, st.VisualRemaining - remVisAlive);
                st.WeightedTotal = System.Math.Max(0, st.WeightedTotal - remWeightTotal);
                st.WeightedRemaining = System.Math.Max(0, st.WeightedRemaining - remWeightAlive);
                _bayStats[zone] = st;
            }

            var keysToRemove = new List<(int, Vector3Int)>(64);
            foreach (var kv in _renderLookup)
            {
                if (kv.Key.Item1 != hostId) continue;
                keysToRemove.Add(kv.Key);
                int gIdx = kv.Value;
                var grp = _renderGroups[gIdx];
                grp.EntryIndices.Clear();
                grp.AliveCount = 0;
                grp.Remaining = 0;
                grp.Dirty = false;
                _freeRenderGroups.Push(gIdx);
            }
            for (int i = 0; i < keysToRemove.Count; i++) _renderLookup.Remove(keysToRemove[i]);

            for (int w = _wobblingIndices.Count - 1; w >= 0; w--)
                if (!_entries[_wobblingIndices[w]].Alive) _wobblingIndices.RemoveAt(w);
        }

        /// <summary>
        /// Bakes a SkinnedMeshRenderer (such as the real modeled 3D Whale_LowPoly!) into a static
        /// MeshFilter + MeshCollider proxy so dense barnacles attach strictly onto the real modeled skin!
        /// </summary>
        public int RegisterSkinnedMeshHost(
            int bayIndex,
            SkinnedMeshRenderer smr,
            int visualCount,
            double countWeightPerBarnacle,
            double goldPerBarnacle,
            float baseHp,
            float scaleMin,
            float scaleMax,
            int seed,
            int crustLayers = 1)
        {
            if (smr == null) return -1;
            string proxyName = $"BakedWhaleColliderProxy_Zone{bayIndex + 1}";
            var existing = smr.transform.Find(proxyName);
            if (existing != null)
                return RegisterMeshHost(bayIndex, existing.GetComponent<MeshFilter>(), visualCount,
                    countWeightPerBarnacle, goldPerBarnacle, baseHp, scaleMin, scaleMax, seed,
                    skipUpwardTopCap: false, startMoving: false, crustLayers: crustLayers);

            Mesh baked = new Mesh { name = $"BakedWhaleSurface_{bayIndex}" };
            // The whale rig bakes in metres. Keep the proxy at unit world scale.
            smr.BakeMesh(baked, useScale: false);
            baked.RecalculateNormals();
            baked.RecalculateBounds();

            var proxy = new GameObject(proxyName);
            proxy.transform.SetParent(smr.transform, false);
            proxy.transform.localPosition = Vector3.zero;
            proxy.transform.localRotation = Quaternion.identity;
            var scale = smr.transform.lossyScale;
            proxy.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

            var mf = proxy.AddComponent<MeshFilter>();
            mf.sharedMesh = baked;
            var mc = proxy.AddComponent<MeshCollider>();
            mc.sharedMesh = baked;

            return RegisterMeshHost(bayIndex, mf, visualCount, countWeightPerBarnacle, goldPerBarnacle, baseHp, scaleMin, scaleMax, seed, skipUpwardTopCap: false, startMoving: false, crustLayers: crustLayers);
        }

        /// <summary>
        /// Spawns outward-facing barnacles across a 3D mesh surface (Ship hull, Submarine, or Leviathan Whale).
        /// Verifies outward normals so barnacles ALWAYS sit strictly on the EXTERIOR surface!
        /// </summary>
        public int RegisterMeshHost(
            int bayIndex,
            MeshFilter meshFilter,
            int visualCount,
            double countWeightPerBarnacle,
            double goldPerBarnacle,
            float baseHp,
            float scaleMin,
            float scaleMax,
            int seed,
            bool skipUpwardTopCap = true,
            bool startMoving = false,
            int crustLayers = 1, HostProgress progress = null)
        {
            if (meshFilter == null || meshFilter.sharedMesh == null) return -1;

            int hostId = _nextHostId++;
            _hostMovingFlags[hostId] = startMoving;
            RecalculateAnyMoving();

            Mesh mesh = meshFilter.sharedMesh;
            Transform host = meshFilter.transform;
            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            Vector3 boundsCenter = mesh.bounds.center;

            var validTris = new List<int>(tris.Length / 3);
            var cumulativeAreas = new List<float>(tris.Length / 3);
            float totalArea = 0f;

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 v0 = verts[tris[i]];
                Vector3 v1 = verts[tris[i + 1]];
                Vector3 v2 = verts[tris[i + 2]];

                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                float area = Vector3.Cross(Vector3.Scale(v1-v0,host.lossyScale),Vector3.Scale(v2-v0,host.lossyScale)).magnitude*.5f;
                if (area < 0.0005f) continue;

                Vector3 n = cross.normalized;
                Vector3 center = (v0 + v1 + v2) / 3f;

                if (skipUpwardTopCap && (n.y > 0.55f || center.y > -0.05f)) continue;

                totalArea += area;
                validTris.Add(i);
                cumulativeAreas.Add(totalArea);
            }

            if (validTris.Count == 0 || totalArea <= 0f) return hostId;
            if(bayIndex>=2)
            {
                float densityScale=.95f*Mathf.Sqrt(totalArea/Mathf.Max(1,visualCount));
                scaleMax=Mathf.Min(scaleMax,densityScale*1.22f);
                scaleMin=Mathf.Min(scaleMin,densityScale*.76f);
            }

            SurfaceRestoration surface = null;
            if (Application.isPlaying)
            {
                if (_restorationShader == null) _restorationShader = Resources.Load<Shader>("HullRestorationOverlay");
                if (_restorationShader != null)
                {
                    surface = new SurfaceRestoration(meshFilter, transform, visualCount, _restorationShader);
                    _restoration.Add(hostId, surface);
                }
            }
            var rng = new System.Random(seed);
            Color[] palette = BayPalettes[Mathf.Clamp(bayIndex, 0, BayPalettes.Length - 1)];

            // ULTRA-DENSE EDGE-TO-EDGE COBBLESTONE CARPET PACKING ("자글자글하게 빈틈없는 따개비 이불")!
            // Single-pass world transform + chunk registration using cached Matrix4x4 & free-slot reuse (zero frame spikes!).
            Matrix4x4 hostL2W = host.localToWorldMatrix;
            Quaternion hostRot = host.rotation;
            var hostChunk = new BayRenderChunk { Zone = bayIndex };
            bool hasHostBounds = false;
            _bayChunks[hostId] = hostChunk;
            _bayStats.TryGetValue(bayIndex, out var bayStat);

            int totalSpawned = 0;
            for (int s = 0; s < validTris.Count && totalSpawned < visualCount; s++)
            {
                int tIdx = validTris[s];
                Vector3 v0 = verts[tris[tIdx]];
                Vector3 v1 = verts[tris[tIdx + 1]];
                Vector3 v2 = verts[tris[tIdx + 2]];

                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                float area=Vector3.Cross(Vector3.Scale(v1-v0,host.lossyScale),Vector3.Scale(v2-v0,host.lossyScale)).magnitude*.5f;
                float expected = (area / totalArea) * visualCount;
                int countForTri = Mathf.FloorToInt(expected) + ((float)rng.NextDouble() < (expected - Mathf.Floor(expected)) ? 1 : 0);
                if (s == validTris.Count - 1) countForTri = Mathf.Max(countForTri, visualCount - totalSpawned);
                if (countForTri <= 0) continue;

                Vector3 triNormal = cross.normalized;
                Vector3 triCenter = (v0 + v1 + v2) * (1f / 3f);
                if (Vector3.Dot(triNormal, triCenter - boundsCenter) < 0f) triNormal = -triNormal;
                Quaternion triBaseRot = Quaternion.FromToRotation(Vector3.up, triNormal);
                Vector3 worldNormal = hostL2W.MultiplyVector(triNormal).normalized;

                for (int k = 0; k < countForTri && totalSpawned < visualCount; k++)
                {
                    float r1 = (float)rng.NextDouble();
                    float r2 = (float)rng.NextDouble();
                    if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }

                    Vector3 localPos = v0 + r1 * (v1 - v0) + r2 * (v2 - v0) + triNormal * 0.006f;

                    bool isPearl = rng.NextDouble() < 0.035;
                    double sizeRoll = rng.NextDouble();
                    float scale;
                    if (isPearl) scale = Mathf.Lerp(scaleMax * 0.95f, scaleMax * 1.18f, (float)rng.NextDouble());
                    else if (sizeRoll < 0.35) scale = Mathf.Lerp(scaleMin * 0.82f, scaleMin * 1.08f, (float)rng.NextDouble());
                    else if (sizeRoll < 0.80) scale = Mathf.Lerp(scaleMin, scaleMax * 0.96f, (float)rng.NextDouble());
                    else scale = Mathf.Lerp(scaleMax * 0.95f, scaleMax * 1.15f, (float)rng.NextDouble());

                    float halfRad = (float)rng.NextDouble() * Mathf.PI;
                    Quaternion spinY = new Quaternion(0f, Mathf.Sin(halfRad), 0f, Mathf.Cos(halfRad));
                    Quaternion localRot = triBaseRot * spinY;

                    Vector4 col = isPearl ? PearlColor : TintJitter(palette[rng.Next(palette.Length)], rng);
                    float hp = baseHp;
                    int layers = Mathf.Max(1, crustLayers);
                    int remaining = layers;
                    if (progress != null && totalSpawned < progress.Shells.Length)
                    {
                        var saved = progress.Shells[totalSpawned];
                        hp = saved.Hp;
                        remaining = saved.Layers;
                    }
                    surface?.Register(localPos, triNormal, layers, remaining);

                    Vector3 worldPos = hostL2W.MultiplyPoint3x4(localPos);
                    Quaternion worldRot = hostRot * localRot;
                    bool alive = remaining > 0;
                    double cWeight = isPearl ? countWeightPerBarnacle * 5 : countWeightPerBarnacle;

                    int entryIdx;
                    if (_freeEntrySlots.Count > 0)
                    {
                        entryIdx = _freeEntrySlots.Pop();
                    }
                    else
                    {
                        entryIdx = _entries.Count;
                        _entries.Add(default);
                    }

                    bayStat.VisualTotal += layers;
                    bayStat.WeightedTotal += cWeight * layers;

                    int renderGroupIdx = 0;
                    if (alive)
                    {
                        _aliveCount++;
                        bayStat.VisualRemaining += remaining;
                        bayStat.WeightedRemaining += cWeight * remaining;

                        Vector3Int cell = WorldToCell(worldPos);
                        if (!_chunks.TryGetValue(cell, out List<int> bucket))
                        {
                            bucket = new List<int>(24);
                            _chunks.Add(cell, bucket);
                        }
                        bucket.Add(entryIdx);

                        Vector3Int renderCell = Vector3Int.FloorToInt(worldPos / 6f);
                        var key = (hostId, renderCell);
                        if (!_renderLookup.TryGetValue(key, out renderGroupIdx))
                        {
                            if (_freeRenderGroups.Count > 0)
                            {
                                renderGroupIdx = _freeRenderGroups.Pop();
                                var reused = _renderGroups[renderGroupIdx];
                                reused.Zone = bayIndex;
                                reused.Bounds = new Bounds(worldPos, Vector3.one);
                                reused.Remaining = 0;
                                reused.AliveCount = 0;
                                reused.EntryIndices.Clear();
                                reused.Dirty = true;
                            }
                            else
                            {
                                renderGroupIdx = _renderGroups.Count;
                                _renderGroups.Add(new BayRenderChunk { Zone = bayIndex, Bounds = new Bounds(worldPos, Vector3.one) });
                            }
                            _renderLookup.Add(key, renderGroupIdx);
                        }
                        var grp = _renderGroups[renderGroupIdx];
                        grp.EntryIndices.Add(entryIdx);
                        grp.Remaining += remaining;
                        grp.Bounds.Encapsulate(worldPos);
                        grp.Dirty = true;
                    }

                    if (!hasHostBounds)
                    {
                        hostChunk.Bounds = new Bounds(worldPos, Vector3.one * 3f);
                        hasHostBounds = true;
                    }
                    else
                    {
                        hostChunk.Bounds.Encapsulate(worldPos);
                    }
                    hostChunk.EntryIndices.Add(entryIdx);
                    hostChunk.Remaining += remaining;

                    _entries[entryIdx] = new BarnacleEntry
                    {
                        HostId = hostId,
                        RenderGroup = renderGroupIdx,
                        BayIndex = bayIndex,
                        HostTransform = host,
                        LocalPos = localPos,
                        LocalNormal = triNormal,
                        LocalRot = localRot,
                        WorldPos = worldPos,
                        WorldNormal = worldNormal,
                        WorldRot = worldRot,
                        BaseScale = scale,
                        Hp = hp,
                        MaxHp = baseHp,
                        LayersRemaining = remaining,
                        MaxLayers = layers,
                        BaseColor = col,
                        CountWeight = cWeight,
                        GoldValue = isPearl ? goldPerBarnacle * 12 : goldPerBarnacle,
                        IsPearl = isPearl,
                        Alive = alive
                    };
                    totalSpawned++;
                }
            }

            _bayStats[bayIndex] = bayStat;
            surface?.Synchronize();
            return hostId;
        }

        /// <summary>
        /// Spawns outward-facing barnacles on submerged wooden/steel harbor pier pilings (원기둥)!
        /// </summary>
        public int RegisterPillarHosts(
            int bayIndex,
            Transform[] pillars,
            int totalVisualCount,
            double countWeightPerBarnacle,
            double goldPerBarnacle,
            float baseHp,
            float minY,
            float maxY,
            int seed)
        {
            if (pillars == null || pillars.Length == 0) return -1;

            int hostId = _nextHostId++;
            _hostMovingFlags[hostId] = false;

            var rng = new System.Random(seed);
            Color[] palette = BayPalettes[Mathf.Clamp(bayIndex, 0, BayPalettes.Length - 1)];
            int perPillar = Mathf.Max(1, totalVisualCount / pillars.Length);

            for (int p = 0; p < pillars.Length; p++)
            {
                Transform pillar = pillars[p];
                if (pillar == null) continue;

                float radius = pillar.lossyScale.x * 0.5f;
                Vector3 center = pillar.position;

                // Tight cobblestone bands around each pier piling
                float bandY1 = Mathf.Lerp(minY, maxY, 0.72f);
                float bandY2 = Mathf.Lerp(minY, maxY, 0.34f);

                for (int i = 0; i < perPillar; i++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float bandCenter = (i % 3 == 0) ? bandY2 : bandY1;
                    float y = Mathf.Clamp(bandCenter + ((float)rng.NextDouble() - 0.5f) * 1.45f, minY, maxY);
                    Vector3 worldNormal = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 worldPos = new Vector3(center.x, y, center.z) + worldNormal * (radius + 0.005f);

                    bool isPearl = rng.NextDouble() < 0.04;
                    float scale = Mathf.Lerp(0.14f, 0.28f, (float)rng.NextDouble());
                    Quaternion worldRot = Quaternion.Normalize(
                        Quaternion.AngleAxis((float)rng.NextDouble() * 360f, worldNormal) *
                        Quaternion.FromToRotation(Vector3.up, worldNormal));

                    Vector4 col = isPearl ? PearlColor : TintJitter(palette[rng.Next(palette.Length)], rng);
                    float hp = baseHp;

                    _entries.Add(new BarnacleEntry
                    {
                        HostId = hostId,
                        BayIndex = bayIndex,
                        HostTransform = null,
                        LocalPos = worldPos,
                        LocalNormal = worldNormal,
                        LocalRot = worldRot,
                        WorldPos = worldPos,
                        WorldNormal = worldNormal,
                        WorldRot = worldRot,
                        BaseScale = scale,
                        Hp = hp,
                        MaxHp = hp,
                        LayersRemaining = 1,
                        MaxLayers = 1,
                        BaseColor = col,
                        CountWeight = isPearl ? countWeightPerBarnacle * 5 : countWeightPerBarnacle,
                        GoldValue = isPearl ? goldPerBarnacle * 20 : goldPerBarnacle,
                        IsPearl = isPearl,
                        Alive = true
                    });
                }
            }

            RebuildBayStats();
            RebuildWorldPositionsAndChunks();
            return hostId;
        }

        public bool HasBarnacleNear(Vector3 point, float radius, int maxUnlockedBay, out float normalizedHp, out int hitBayIndex)
            => FindClosest(point, radius, maxUnlockedBay, out normalizedHp, out hitBayIndex, out _);

        private bool FindClosest(Vector3 point, float radius, int maxUnlockedBay,
            out float normalizedHp, out int hitBayIndex, out int closestIndex)
        {
            closestIndex = -1;
            normalizedHp = 1f;
            hitBayIndex = -1;
            if (_aliveCount == 0) return false;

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
                    BarnacleEntry e = _entries[idx];
                    if (!e.Alive) continue;
                    float dSq = (e.WorldPos - point).sqrMagnitude;
                    if (dSq < closestSq)
                    {
                        closestIndex = idx;
                        closestSq = dSq;
                        normalizedHp = Mathf.Clamp01(e.Hp / e.MaxHp);
                        hitBayIndex = e.BayIndex;
                        found = true;
                    }
                }
            }

            return found && hitBayIndex <= maxUnlockedBay;
        }

        /// <summary>
        /// Scrapes barnacles within radius. Populates caller's dropsBuffer with physical drops
        /// (NOT added to bag automatically — BarnaclePickupSystem spawns them in the water to be picked up!).
        /// </summary>
        public int Scrape(
            Vector3 hitPoint,
            float radius,
            float damage,
            int maxUnlockedBay,
            List<ScrapedBarnacleDrop> dropsBuffer,
            out bool hitPearl, bool precision = false, bool playerWork = true)
        {
            dropsBuffer.Clear();
            hitPearl = false;
            if (_aliveCount == 0) return 0;

            int target = -1;
            if (precision && !FindClosest(hitPoint, radius, maxUnlockedBay, out _, out _, out target)) return 0;

            float rSq = radius * radius;
            Vector3Int minCell = WorldToCell(hitPoint - Vector3.one * radius);
            Vector3Int maxCell = WorldToCell(hitPoint + Vector3.one * radius);

            int destroyed = 0;

            for (int x = minCell.x; x <= maxCell.x; x++)
            for (int y = minCell.y; y <= maxCell.y; y++)
            for (int z = minCell.z; z <= maxCell.z; z++)
            {
                if (!_chunks.TryGetValue(new Vector3Int(x, y, z), out List<int> bucket)) continue;
                for (int i = 0; i < bucket.Count; i++)
                {
                    int idx = bucket[i];
                    BarnacleEntry e = _entries[idx];
                    if (!e.Alive || e.BayIndex > maxUnlockedBay) continue;
                    if (_hostMovingFlags.TryGetValue(e.HostId, out bool moving) && moving) continue;

                    if (precision && target != idx) continue;
                    float dSq = (e.WorldPos - hitPoint).sqrMagnitude;
                    if (dSq > rSq) continue;

                    e.Hp -= damage;
                    bool wasWobbling = e.WobbleTimer > 0;
                    e.WobbleTimer = 0.14f;

                    if (e.Hp <= .0001f)
                    {
                        int removed = Mathf.Min(e.LayersRemaining, 1 + Mathf.FloorToInt(Mathf.Max(0, -e.Hp) / e.MaxHp));
                        destroyed += removed;
                        _bayChunks[e.HostId].Remaining -= removed;
                        _renderGroups[e.RenderGroup].Remaining -= removed;
                        if (e.IsPearl) hitPearl = true;
                        e.LayersRemaining -= removed;
                        if (_restoration.TryGetValue(e.HostId,out var surface)) surface.Remove(e.LocalPos,e.LocalNormal,removed);
                        if (playerWork) OnShellPeeled?.Invoke(e.BayIndex,e.WorldPos,e.WorldNormal);
                        if (e.LayersRemaining <= 0)
                        {
                            e.Alive = false;
                            _aliveCount = Mathf.Max(0, _aliveCount - 1);
                        }
                        else
                        {
                            // Instant-pop multi-layer peel! Exposes next inner barnacle layer immediately!
                            e.Hp = e.MaxHp;
                            if (!wasWobbling) _wobblingIndices.Add(idx);
                        }

                        if (_bayStats.TryGetValue(e.BayIndex, out var st))
                        {
                            st.VisualRemaining = Mathf.Max(0, st.VisualRemaining - removed);
                            st.WeightedRemaining = System.Math.Max(0, st.WeightedRemaining - e.CountWeight * removed);
                            _bayStats[e.BayIndex] = st;
                        }

                        dropsBuffer.Add(new ScrapedBarnacleDrop
                        {
                            Zone = e.BayIndex,
                            Position = e.WorldPos,
                            Normal = e.WorldNormal,
                            Scale = e.BaseScale,
                            Color = new Color(e.BaseColor.x, e.BaseColor.y, e.BaseColor.z, 1f),
                            CountWeight = e.CountWeight * removed,
                            GoldValue = e.GoldValue * removed,
                            IsPearl = e.IsPearl
                        });
                    }
                    else if (!wasWobbling)
                    {
                        _wobblingIndices.Add(idx);
                    }

                    _entries[idx] = e;
                    _renderGroups[e.RenderGroup].Dirty = true;
                }
            }

            return destroyed;
        }

        public bool NearestShell(int zone, Vector3 origin, out Vector3 point)
        {
            point = default;
            float best = float.PositiveInfinity;
            foreach (var host in _bayChunks.Values)
            {
                if (host.Zone != zone || host.Remaining == 0 || host.Bounds.SqrDistance(origin) > best) continue;
                foreach (int index in host.EntryIndices)
                {
                    var entry = _entries[index];
                    if (!entry.Alive) continue;
                    float sq = (entry.WorldPos - origin).sqrMagnitude;
                    if (sq >= best) continue;
                    best = sq;
                    point = entry.WorldPos;
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        public bool TryGetRandomAliveInBay(int bayIndex, out Vector3 worldPos, out Vector3 worldNormal)
        {
            worldPos = Vector3.zero;
            worldNormal = Vector3.up;
            if (_entries.Count == 0) return false;

            foreach (var host in _bayChunks.Values)
            {
                if (host.Zone != bayIndex || host.Remaining == 0) continue;
                int count = host.EntryIndices.Count;
                int start = Random.Range(0, count);
                for (int step = 0; step < count; step++)
                {
                    var entry = _entries[host.EntryIndices[(start + step) % count]];
                    if (!entry.Alive || _hostMovingFlags[entry.HostId]) continue;
                    worldPos = entry.WorldPos;
                    worldNormal = entry.WorldNormal;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Dev helper: clears all remaining barnacles in a given bay.</summary>
        public void DevClearBay(int bayIndex, out double totalGold)
        {
            _pendingRemaining[bayIndex] = 0;
            totalGold = 0;
            bool changed = false;
            for (int i = 0; i < _entries.Count; i++)
            {
                BarnacleEntry e = _entries[i];
                if (!e.Alive || e.BayIndex != bayIndex) continue;
                e.Alive = false;
                totalGold += e.GoldValue * Mathf.Max(1, e.LayersRemaining);
                if (_restoration.TryGetValue(e.HostId,out var surface)) surface.Remove(e.LocalPos,e.LocalNormal,e.LayersRemaining);
                e.LayersRemaining = 0;
                _entries[i] = e;
                changed = true;
            }

            if (changed)
            {
                RebuildBayStats();
                foreach (var chunk in _bayChunks.Values)
                    if (chunk.Zone == bayIndex) chunk.Remaining = 0;
                foreach (var chunk in _renderGroups)
                    if (chunk.Zone == bayIndex) { chunk.Dirty = true; chunk.Remaining = 0; }
            }
        }

        public void RebuildWorldPositionsAndChunks(int first = 0)
        {
            if (first == 0)
            {
                _chunks.Clear();
                _bayChunks.Clear();
                _renderLookup.Clear();
                _renderGroups.Clear();
                _freeRenderGroups.Clear();
                _aliveCount = 0;
            }

            for (int i = first; i < _entries.Count; i++)
            {
                BarnacleEntry e = _entries[i];
                if (e.HostId < 0 || !e.Alive) continue;
                _aliveCount++;

                if (e.HostTransform != null)
                {
                    e.WorldPos = e.HostTransform.TransformPoint(e.LocalPos);
                    e.WorldNormal = e.HostTransform.TransformDirection(e.LocalNormal).normalized;
                    e.WorldRot = Quaternion.Normalize(e.HostTransform.rotation * e.LocalRot);
                }
                else
                {
                    e.WorldPos = e.LocalPos;
                    e.WorldNormal = e.LocalNormal;
                    e.WorldRot = Quaternion.Normalize(e.LocalRot);
                }
                _entries[i] = e;

                Vector3Int cell = WorldToCell(e.WorldPos);
                if (!_chunks.TryGetValue(cell, out List<int> bucket))
                {
                    bucket = new List<int>(24);
                    _chunks.Add(cell, bucket);
                }
                bucket.Add(i);

                if (!_bayChunks.TryGetValue(e.HostId, out var bc))
                {
                    bc = new BayRenderChunk { Zone = e.BayIndex, Bounds = new Bounds(e.WorldPos, Vector3.one * 3) };
                    _bayChunks[e.HostId] = bc;
                }
                bc.EntryIndices.Add(i);
                bc.Remaining += e.LayersRemaining;
                bc.Bounds.Encapsulate(e.WorldPos);
                Vector3Int renderCell = Vector3Int.FloorToInt(e.WorldPos/6f);
                var key = (e.HostId,renderCell);
                if (!_renderLookup.TryGetValue(key,out int groupIndex))
                {
                    groupIndex = _renderGroups.Count;
                    _renderLookup.Add(key,groupIndex);
                    _renderGroups.Add(new BayRenderChunk { Zone=e.BayIndex, Bounds=new Bounds(e.WorldPos,Vector3.one) });
                }
                var group = _renderGroups[groupIndex];
                group.EntryIndices.Add(i);
                group.Remaining += e.LayersRemaining;
                group.Bounds.Encapsulate(e.WorldPos);
                group.Dirty = true;
                e.RenderGroup = groupIndex;
                _entries[i] = e;
            }
        }

        private void RebuildBayStats(int first = 0)
        {
            if (first == 0) _bayStats.Clear();
            for (int i = first; i < _entries.Count; i++)
            {
                BarnacleEntry e = _entries[i];
                if (e.HostId < 0) continue;
                _bayStats.TryGetValue(e.BayIndex, out var st);
                int maxL = Mathf.Max(1, e.MaxLayers);
                st.VisualTotal += maxL;
                st.WeightedTotal += e.CountWeight * maxL;
                if (e.Alive && e.LayersRemaining > 0)
                {
                    st.VisualRemaining += e.LayersRemaining;
                    st.WeightedRemaining += e.CountWeight * e.LayersRemaining;
                }
                _bayStats[e.BayIndex] = st;
            }
        }

        private void RecalculateAnyMoving()
        {
            _anyHostMoving = false;
            foreach (var kv in _hostMovingFlags)
            {
                if (kv.Value) { _anyHostMoving = true; break; }
            }
        }

        private void Update()
        {
            foreach (var surface in _restoration.Values) surface.Synchronize();
            if (_entries.Count == 0 || _barnacleMesh == null || _runtimeMaterial == null) return;

            if (_wobblingIndices.Count > 0)
            {
                float dt = Time.deltaTime;
                for (int i = _wobblingIndices.Count - 1; i >= 0; i--)
                {
                    int idx = _wobblingIndices[i];
                    if (idx >= _entries.Count || !_entries[idx].Alive)
                    {
                        _wobblingIndices.RemoveAt(i);
                        continue;
                    }
                    BarnacleEntry e = _entries[idx];
                    e.WobbleTimer -= dt;
                    if (e.WobbleTimer <= 0f)
                    {
                        e.WobbleTimer = 0f;
                        _wobblingIndices.RemoveAt(i);
                    }
                    _entries[idx] = e;
                    _renderGroups[e.RenderGroup].Dirty = true;
                }
            }

            RenderBatches();
        }

        private void RebuildBayRenderChunk(BayRenderChunk bc)
        {
            bc.Dirty = false;
            int needed = bc.EntryIndices.Count;
            if (bc.Matrices.Length < needed)
            {
                int cap = Mathf.NextPowerOfTwo(Mathf.Max(256, needed));
                bc.Matrices = new Matrix4x4[cap];
                bc.Colors = new Vector4[cap];
            }

            int write = 0;
            for (int k = 0; k < needed; k++)
            {
                BarnacleEntry e = _entries[bc.EntryIndices[k]];
                if (!e.Alive) continue;

                float layerFrac = e.MaxLayers > 1 ? (e.LayersRemaining / (float)e.MaxLayers) : 1f;
                float hpRatio = Mathf.Clamp01(e.Hp / e.MaxHp);
                float thicknessBoost = e.MaxLayers > 1 ? Mathf.Lerp(0.76f, 1.32f, layerFrac) : 1f;
                float scale = e.BaseScale * thicknessBoost * Mathf.Lerp(0.78f, 1.0f, hpRatio);

                Vector3 worldPos;
                Vector3 worldNormal;
                Quaternion worldRot;

                if (_anyHostMoving && e.HostTransform != null)
                {
                    worldPos = e.HostTransform.TransformPoint(e.LocalPos);
                    worldNormal = e.HostTransform.TransformDirection(e.LocalNormal).normalized;
                    worldRot = Quaternion.Normalize(e.HostTransform.rotation * e.LocalRot);
                }
                else
                {
                    worldPos = e.WorldPos;
                    worldNormal = e.WorldNormal;
                    worldRot = e.WorldRot;
                }

                // Multi-layer reefs protrude visibly thicker off the hull and shrink inward as you peel layers!
                if (e.MaxLayers > 1) worldPos += worldNormal * (0.20f * layerFrac);

                if (e.WobbleTimer > 0f)
                {
                    float wobble = Mathf.Sin(e.WobbleTimer * 75f) * 0.04f;
                    worldPos += worldNormal * (0.03f * (e.WobbleTimer / 0.14f));
                    scale *= 1f + wobble;
                }

                bc.Matrices[write] = Matrix4x4.TRS(worldPos, worldRot, new Vector3(scale, scale, scale));

                Vector4 col = e.BaseColor;
                if (e.MaxLayers > 1 && e.LayersRemaining < e.MaxLayers)
                {
                    // Freshly exposed inner layers shift slightly brighter/pearlescent so you FEEL layers peeling!
                    float peeled = 1f - layerFrac;
                    col.x = Mathf.Min(1f, col.x + peeled * 0.18f);
                    col.y = Mathf.Min(1f, col.y + peeled * 0.18f);
                    col.z = Mathf.Min(1f, col.z + peeled * 0.22f);
                }
                if (e.WobbleTimer > 0f)
                {
                    float flash = (e.WobbleTimer / 0.14f) * 0.35f;
                    col.x = Mathf.Min(1f, col.x + flash);
                    col.y = Mathf.Min(1f, col.y + flash);
                    col.z = Mathf.Min(1f, col.z + flash);
                    col.w = Mathf.Min(1f, col.w + flash);
                }
                bc.Colors[write] = col;
                write++;
            }

            bc.AliveCount = write;
        }

        private void RenderBatches()
        {
            if (_aliveCount == 0) return;
            Camera cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            if (cam != null) GeometryUtility.CalculateFrustumPlanes(cam, _planes);

            for (int g = 0; g < _renderGroups.Count; g++)
            {
                var bc = _renderGroups[g];
                if (bc.Remaining == 0) continue;
                var bounds = bc.Bounds;
                bounds.Expand(3f);
                if (!_anyHostMoving && cam != null &&
                    (bounds.SqrDistance(camPos) > 115f * 115f || !GeometryUtility.TestPlanesAABB(_planes, bounds))) continue;
                if (bc.Dirty || _anyHostMoving) RebuildBayRenderChunk(bc);
                if (bc.AliveCount <= 0) continue;

                _renderParams.worldBounds = bounds;
                Mesh mesh = bounds.SqrDistance(camPos) > 28f * 28f ? _distantMesh : _barnacleMesh;

                int offset = 0;
                while (offset < bc.AliveCount)
                {
                    int count = Mathf.Min(BatchSize, bc.AliveCount - offset);
                    System.Array.Copy(bc.Matrices, offset, _batchMatrices, 0, count);
                    System.Array.Copy(bc.Colors, offset, _batchColors, 0, count);
                    _mpb.Clear();
                    _mpb.SetVectorArray(BaseColorPropId, _batchColors);
                    Graphics.RenderMeshInstanced(_renderParams, mesh, 0, _batchMatrices, count);
                    offset += count;
                }
            }
        }

        private static Vector4 TintJitter(Color c, System.Random rng)
        {
            float j = Mathf.Lerp(0.88f, 1.12f, (float)rng.NextDouble());
            return new Vector4(c.r * j, c.g * j, c.b * j, c.a);
        }

        private static int PickWeighted(List<float> cdf, float total, float r01)
        {
            float target = r01 * total;
            int lo = 0, hi = cdf.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cdf[mid] < target) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private static Vector3Int WorldToCell(Vector3 pos) =>
            new(Mathf.FloorToInt(pos.x / CellSize), Mathf.FloorToInt(pos.y / CellSize), Mathf.FloorToInt(pos.z / CellSize));

        private void OnDestroy()
        {
            foreach (var surface in _restoration.Values) surface.Dispose();
            _restoration.Clear();
            if (_barnacleMesh != null) Destroy(_barnacleMesh);
            if (_distantMesh != null) Destroy(_distantMesh);
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
        }
    }
}
