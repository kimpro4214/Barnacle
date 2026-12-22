using System.Collections.Generic;
using UnityEngine;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;
using static UnityEngine.Object;

namespace Barnacle.Harbor
{
    // The six original berths remain on the mainland. Each eastern quay is part of its own zone.
    internal sealed class EastHarbor
    {
        private const float FirstX = 98, Spacing = 52;
        private sealed class Site
        {
            public int Zone, Number, Host;
            public Vector3 Center;
            public GameObject Vessel;
            public MeshFilter Hull;
            public DockSellHopper Market;
            public string Label;
            public TextMesh Sign;
        }

        private readonly List<Site> _sites = new();
        private readonly HarborBayDirector.BayConfig[] _bays;
        private readonly GameObject[] _ships;
        private readonly MeshFilter[] _hulls;
        private readonly BarnacleClusterField _field;
        private readonly HarborWorkload _plan;
        private readonly Transform _deck;
        private readonly Transform _root;
        private readonly Dictionary<int, Mesh> _fittings = new();
        private readonly Material _paint = new(Shader.Find("Universal Render Pipeline/Particles/Lit"));
        private TerrainData _terrain;
        private float _nextCheck;
        private Site _near;
        public bool CanSell => _near?.Market != null && _near.Market.CanSellNow;
        public string Label => _near?.Label;
        public int LocalRemaining => _near == null ? -1 : _near.Host > 0
            ? _field.RemainingOnHost(_near.Host) : _field.HasPending(_near.Zone) ? _plan.districts[_near.Zone].PerBerth : 0;

        public EastHarbor(Transform parent, HarborBayDirector.BayConfig[] bays, GameObject[] ships,
            MeshFilter[] hulls, BarnacleClusterField field)
        {
            _bays = bays;
            _ships = ships;
            _hulls = hulls;
            _field = field;
            _plan = HarborWorkload.Current;
            _deck = GameObject.Find("Z3_ModeledScaffolding").transform.Find("WalkDeck_F1_L");
            _root = new GameObject("Eastern working harbor").transform;
            _root.SetParent(parent, false);
            ExtendSea();

            for (int zone = 2; zone < bays.Length; zone++)
            {
                var district = _plan.districts[zone];
                int count = district.Berths - 1;
                if (count <= 0) continue;
                field.Reserve(zone, count * district.PerBerth);
                float z = bays[zone].DockedPosition.z;
                float halfLength = zone == 5 ? 62 : zone == 2 ? 27 : 34;
                float end = FirstX + Spacing * (count - 1) + 20;
                float apron = z - halfLength + 3;
                Deck(_root, "Cross quay", (end + 36) / 2, apron, end - 36, 8);
                for (int j = 0; j < count; j++)
                {
                    int number = j + 2;
                    float x = FirstX + j * Spacing;
                    Deck(_root, $"Pier {zone+1}-{number:00}", x, z + 3, 39, 2 * halfLength - 6);
                    var market = Instantiate(bays[zone].BaySellHopper, new Vector3(x - 13, 1.05f, apron + 5),
                        Quaternion.identity, _root);
                    market.name = $"Dispatch {zone+1}-{number:00}";
                    _sites.Add(new Site { Zone = zone, Number = number, Center = new Vector3(x, 1.05f, z),
                        Market = market, Label = $"Pier {zone+1}-{number:00}" });
                }
            }
        }

        private void ExtendSea()
        {
            var water = GameObject.Find("CoastalOceanWater").transform;
            water.position = new Vector3(800, water.position.y, water.position.z);
            water.localScale = new Vector3(300, 1, 160);
            // Remove only the offshore island strip intersecting the new quays on a runtime copy.
            var terrain = GameObject.Find("CoastalVistaTerrain").GetComponent<Terrain>();
            _terrain = Instantiate(terrain.terrainData);
            int n = _terrain.heightmapResolution;
            int startX = Mathf.FloorToInt((170 - terrain.transform.position.x) * (n - 1) / _terrain.size.x);
            var heights = _terrain.GetHeights(startX, 0, n - startX, n);
            for (int z = 0; z < n; z++)
            {
                float worldZ = terrain.transform.position.z + z * _terrain.size.z / (n - 1);
                float blend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(38,98,worldZ)) *
                              Mathf.SmoothStep(0,1,Mathf.InverseLerp(565,480,worldZ));
                for (int x = 0; x < n - startX; x++)
                    heights[z,x] = Mathf.Lerp(heights[z,x], .05f, blend);
            }
            _terrain.SetHeights(startX, 0, heights);
            terrain.terrainData = _terrain;
            terrain.GetComponent<TerrainCollider>().terrainData = _terrain;
        }

        public void Dispose()
        {
            foreach (var mesh in _fittings.Values) Destroy(mesh);
            Destroy(_paint);
            if (_terrain != null) Destroy(_terrain);
        }

        private Transform Deck(Transform parent, string name, float x, float z, float width, float length)
        {
            var deck = Instantiate(_deck, new Vector3(x, .30f, z), Quaternion.identity, parent);
            deck.localScale = new Vector3(width, 1.5f, length);
            deck.name = name;
            return deck;
        }

        private void BuildSite(Site site)
        {
            // Rescue support vessels flank the unique whale. Alternate heavy and short cargo hulls.
            int model = site.Zone switch
            {
                4 => site.Number % 3 == 0 ? 2 : 3,
                5 when site.Number % 4 == 0 => 3,
                _ => site.Zone
            };
            var group = new GameObject(site.Label).transform;
            group.SetParent(_root, false);
            group.position = site.Center;
            site.Vessel = group.gameObject;
            var vessel = Instantiate(_ships[model], group).transform;
            vessel.localPosition = Vector3.up * (_bays[model].DockedPosition.y - 1.05f);
            vessel.localRotation = Quaternion.Euler(0, site.Number % 2 * 180, 0);
            site.Hull = vessel.Find(_hulls[model].name).GetComponent<MeshFilter>();
            float edge = site.Zone == 5 ? 56 : site.Zone == 2 ? 22 : 29;
            int layout = site.Zone * 10 + model;
            if (!_fittings.TryGetValue(layout, out var mesh))
            {
                var config = _bays[model];
                mesh = new QuayMesh().Build(site.Zone, edge, config.HullHalfLength,
                    config.DockedPosition.y - 1.05f - config.HullDepth);
                _fittings.Add(layout, mesh);
            }
            group.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            group.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _paint;
            var port = new Vector3(15, 0, -edge + 6);
            if (site.Number % 3 != 1) Prop(_plan.crane, group, port, 28, 90);
            else
            {
                Prop(_plan.container, group, port, 7, 90);
                Prop(_plan.container, group, port + Vector3.forward * 8, 7, 90);
            }

            var sign = new GameObject("Berth ID").AddComponent<TextMesh>();
            site.Sign = sign;
            sign.transform.SetParent(group, false);
            sign.transform.position = site.Market.transform.position + Vector3.up * 3.5f;
            sign.text = site.Label;
            sign.fontSize = 64;
            sign.characterSize = .115f;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.fontStyle = FontStyle.Bold;
            sign.color = new Color(1f,.87f,.45f);
        }

        private static void Prop(GameObject prefab, Transform parent, Vector3 position, float size, float yaw)
        {
            if (prefab == null) return;
            var prop = Instantiate(prefab, parent).transform;
            prop.localPosition = position;
            prop.localRotation = Quaternion.Euler(0,yaw,0);
            var renderers = prop.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = size / Mathf.Max(.01f, bounds.size.x, bounds.size.y, bounds.size.z);
            prop.localScale *= scale;
            prop.position += Vector3.up * ((parent.position.y - bounds.min.y) * scale);
        }

        private void Load(Site site)
        {
            if (site.Vessel == null) BuildSite(site);
            site.Vessel.SetActive(true);
            var zone = _bays[site.Zone];
            var job = _plan.districts[site.Zone];
            int id = _field.RegisterMeshHost(site.Zone, site.Hull, job.Patches, 1, zone.GoldPerBarnacle,
                WorkshopCatalog.Current.shellHealth, zone.ScaleMin, zone.ScaleMax,
                4214 + site.Zone * 1000 + site.Number, crustLayers: job.Layers);
            if (id <= 0) return;
            site.Host = id;
            _field.Reserve(site.Zone, -job.PerBerth);
        }

        public int Update(Vector3 player, int unlocked, int fallback, HarborEconomyManager economy)
        {
            if (Time.time < _nextCheck) return _near?.Zone ?? fallback;
            _nextCheck = Time.time + .18f;
            _near = null;
            float nearest = float.PositiveInfinity;
            Site next = null;
            Site unattended = null;
            float loadDistance = 135 * 135;
            foreach (var site in _sites)
            {
                float sq = (player - site.Center).sqrMagnitude;
                if (sq < 230 * 230 && site.Vessel == null) BuildSite(site);
                if (site.Vessel != null && site.Vessel.activeSelf != (sq < 240 * 240))
                    site.Vessel.SetActive(sq < 240 * 240);
                if (site.Sign != null)
                {
                    Vector3 away = site.Sign.transform.position - player;
                    away.y = 0;
                    bool show = away.sqrMagnitude > .1f && away.sqrMagnitude < 45 * 45;
                    if (site.Sign.gameObject.activeSelf != show) site.Sign.gameObject.SetActive(show);
                    if (show) site.Sign.transform.rotation = Quaternion.LookRotation(away);
                }
                if (site.Zone > unlocked) continue;
                // Prefer the district whose apron the player is actually standing on.
                float dz = Mathf.Abs(player.z - site.Center.z);
                float extent = site.Zone == 5 ? 63 : site.Zone == 2 ? 28 : 35;
                if (player.x > 58 && dz <= extent && sq < nearest)
                {
                    _near = site;
                    nearest = sq;
                }
                if (unattended == null && site.Host == 0 && _field.NeedsBotSite(site.Zone) &&
                    economy != null && economy.GetCleanerBots(site.Zone) > 0) unattended = site;
                if (site.Host == 0 && sq < loadDistance && _field.HasPending(site.Zone))
                {
                    next = site;
                    loadDistance = sq;
                }
            }
            if (next != null) Load(next);
            else if (unattended != null) Load(unattended);
            return _near?.Zone ?? fallback;
        }

        public bool MoveToWork(int zone, HarborPlayerController player)
        {
            foreach (var site in _sites)
            {
                if (site.Zone != zone || (site.Host == 0 ? !_field.HasPending(zone) : _field.RemainingOnHost(site.Host) == 0)) continue;
                if (site.Host == 0) Load(site);
                else site.Vessel.SetActive(true);
                player.TeleportTo(site.Market.transform.position + new Vector3(2, 1.1f, 0), 30);
                _nextCheck = 0;
                return true;
            }
            return false;
        }
    }
}
