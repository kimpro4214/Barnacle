using System.Collections.Generic;
using UnityEngine;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Harbor
{
    /// <summary>
    /// 3-Role Autonomous Robot Pipeline using REAL MODELED 3D PREFABS (Zero Primitive Cubes!):
    /// 1. Scraper Bot (Drone_Saw_Full): Flies to alive barnacles in its Zone and saws them loose onto the floor.
    /// 2. Collector Bot (Beacon_Drone): Scoops fallen floor barnacles and deposits them into the Zone Collection Crate!
    /// 3. Seller Bot (Drone_truck): Physically drives from the Zone Collection Crate to the Main Shipyard Market
    ///    and sells stored crate hauls for Gold!
    /// </summary>
    public class AutomationBotManager : MonoBehaviour
    {
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborBayDirector bayDirector;
        [SerializeField] private Transform mainMarketSellPoint;

        [Header("Real Modeled 3D Robot Prefabs (Low Poly Sci-Fi RTS Pack)")]
        [SerializeField] private GameObject scraperBotPrefab;
        [SerializeField] private GameObject collectorBotPrefab;
        [SerializeField] private GameObject sellerTruckPrefab;

        private class BotAgent
        {
            public Transform Transform;
            public int ZoneIndex;
            public AutomationBotRole Role;
            public Vector3 TargetPos;
            public bool HasTarget;
            public bool CarryingCargo;
            public double CargoItems;
            public double CargoRawGold;
            public float ActionCooldown;
            public Vector3 Depot;
            public LineRenderer WorkBeam;
        }

        private readonly List<BotAgent> _bots = new(96);
        private readonly List<ScrapedBarnacleDrop> _botDropBuffer = new(32);
        private Barnacle.Player.HarborToolController _toolController;

        public void WireReferences(
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            HarborBayDirector director,
            Transform marketPoint,
            GameObject scraperPrefab,
            GameObject collectorPrefab,
            GameObject sellerPrefab)
        {
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            bayDirector = director;
            mainMarketSellPoint = marketPoint;
            scraperBotPrefab = scraperPrefab;
            collectorBotPrefab = collectorPrefab;
            sellerTruckPrefab = sellerPrefab;
        }

        private void Start()
        {
            _toolController = FindAnyObjectByType<Barnacle.Player.HarborToolController>();
            if (economy != null) economy.OnBotPurchased += HandleBotPurchased;
        }

        private void OnDestroy()
        {
            if (economy != null) economy.OnBotPurchased -= HandleBotPurchased;
            if (_beamMaterial != null) Destroy(_beamMaterial);
        }

        private void HandleBotPurchased(int zoneIndex, AutomationBotRole role)
        {
            Vector3 spawnPos = bayDirector != null
                ? bayDirector.GetBaySellReceiver(zoneIndex) + new Vector3(Random.Range(-3f, 3f), role == AutomationBotRole.Seller ? 0.05f : 2.2f, Random.Range(-3f, 3f))
                : new Vector3(0f, 1.5f, 0f);

            GameObject go = SpawnModeledBotVisual(role, zoneIndex);
            go.transform.SetParent(transform, false);
            go.transform.position = spawnPos;

            var beam = role == AutomationBotRole.Seller ? null : CreateWorkBeam(go.transform,role);
            _bots.Add(new BotAgent
            {
                Transform = go.transform,
                ZoneIndex = zoneIndex,
                Role = role,
                TargetPos = spawnPos,
                HasTarget = false,
                ActionCooldown = Random.Range(0.1f, 0.4f),
                Depot = spawnPos,
                WorkBeam = beam
            });
        }

        private GameObject SpawnModeledBotVisual(AutomationBotRole role, int zoneIndex)
        {
            GameObject prefab = role switch
            {
                AutomationBotRole.Scraper => scraperBotPrefab,
                AutomationBotRole.Collector => collectorBotPrefab,
                _ => sellerTruckPrefab
            };
            float scale = role switch
            {
                AutomationBotRole.Scraper => 0.16f,
                AutomationBotRole.Collector => 0.18f,
                _ => 0.24f
            };

            GameObject root = new GameObject($"{role}Bot_Zone{zoneIndex + 1}");
            if (prefab != null)
            {
                GameObject vis = Instantiate(prefab, root.transform);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                vis.transform.localScale = Vector3.one * scale;
                foreach (var c in vis.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            return root;
        }

        private Material _beamMaterial;

        private LineRenderer CreateWorkBeam(Transform parent, AutomationBotRole role)
        {
            if (_beamMaterial == null)
            {
                var beamShader = Resources.Load<Shader>("MaritimeParticleAlpha") ??
                                 Shader.Find("Barnacle/MaritimeParticleAlpha") ??
                                 Resources.Load<Shader>("MaritimeVertexLit") ??
                                 Shader.Find("Universal Render Pipeline/Lit");
                _beamMaterial = new Material(beamShader);
            }
            var beam=new GameObject("Robot working stream").AddComponent<LineRenderer>();
            beam.transform.SetParent(parent,false);
            beam.sharedMaterial=_beamMaterial;
            beam.positionCount=2;
            beam.startWidth=.025f; beam.endWidth=.07f;
            beam.startColor=role==AutomationBotRole.Scraper?new Color(1f,.60f,.17f):new Color(.20f,.82f,1f);
            beam.endColor=beam.startColor;
            beam.enabled=false;
            return beam;
        }

        private void Update()
        {
            if (_bots.Count == 0 || barnacleField == null || pickupSystem == null || economy == null) return;
            float dt = Time.deltaTime;
            float speedBonus = economy.ZoneRobotSpeedBonus;

            for (int i = 0; i < _bots.Count; i++)
            {
                BotAgent bot = _bots[i];
                if (bot.Transform == null) continue;
                bot.ActionCooldown -= dt;
                if (bot.WorkBeam!=null && bot.ActionCooldown<=0) bot.WorkBeam.enabled=false;

                if (bot.Role == AutomationBotRole.Scraper) UpdateScraperBot(bot, dt, speedBonus);
                else if (bot.Role == AutomationBotRole.Collector) UpdateCollectorBot(bot, dt, speedBonus);
                else UpdateSellerTruckBot(bot, dt, speedBonus);
            }
        }

        // 1. SCRAPER BOT (Drone_Saw_Full): saws barnacles off the hull onto the dry-dock floor!
        private void UpdateScraperBot(BotAgent bot, float dt, float speedBonus)
        {
            if (!bot.HasTarget)
            {
                if (bot.ActionCooldown>0) return;
                if (barnacleField.TryGetRandomAliveInBay(bot.ZoneIndex, out Vector3 targetPos, out Vector3 normal))
                {
                    bot.TargetPos = targetPos + normal * 0.24f;
                    bot.HasTarget = true;
                }
                else
                {
                    Vector3 center = bayDirector != null ? bayDirector.GetBayCenter(bot.ZoneIndex) : Vector3.zero;
                    float ang = Time.time * 0.8f + bot.ZoneIndex * 2f;
                    bot.TargetPos = center + new Vector3(Mathf.Cos(ang) * 7f, 3.5f, Mathf.Sin(ang) * 7f);
                    bot.ActionCooldown=.35f;
                }
            }

            Vector3 to = bot.TargetPos - bot.Transform.position;
            float dist = to.magnitude;
            if (dist > 0.65f)
            {
                Vector3 dir = to / dist;
                bot.Transform.position += dir * Mathf.Min(dist, Mathf.Max(6.2f, dist * .4f) * speedBonus * dt);
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-7f * dt));
            }
            else if (bot.ActionCooldown <= 0f)
            {
                bot.ActionCooldown = 0.55f / speedBonus;
                // High-volume crisp layer popping: Scraper bots 1-hit pop layers in their assigned zone!
                float botDamage = WorkshopCatalog.Current.shellHealth;
                float botRadius = .42f + bot.ZoneIndex * .14f;
                int scraped = barnacleField.Scrape(bot.TargetPos, botRadius, botDamage, economy.MaxUnlockedBayIndex, _botDropBuffer, out bool pearl, playerWork:false);
                if (scraped > 0)
                {
                    pickupSystem.SpawnScrapedDrops(_botDropBuffer, pearl, playAudio: false);
                    ShowBeam(bot,bot.TargetPos);
                    var cam = Camera.main;
                    if (_toolController != null && cam != null && (bot.TargetPos - cam.transform.position).sqrMagnitude < 42f * 42f)
                        _toolController.EmitBotScrapeBurst(_botDropBuffer, pearl);
                }
                else
                {
                    bot.HasTarget = false;
                }
            }
        }

        // 2. COLLECTOR BOT (Beacon_Drone): scoops fallen barnacles off floor & deposits into Zone Crate!
        private void UpdateCollectorBot(BotAgent bot, float dt, float speedBonus)
        {
            Vector3 cratePos = bot.CarryingCargo ? bot.Depot : bayDirector != null ? bayDirector.GetLocalSellReceiver(bot.ZoneIndex,bot.Transform.position) : Vector3.zero;

            if (bot.CarryingCargo)
            {
                Vector3 target = cratePos + Vector3.up * 1.4f;
                Vector3 to = target - bot.Transform.position;
                float d = to.magnitude;
                if (d > 1.2f)
                {
                    Vector3 dir = to / d;
                    bot.Transform.position += dir * (Mathf.Min(d, Mathf.Max(9.5f, d * .4f) * speedBonus * dt));
                    bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * dt));
                }
                else
                {
                    // Deposit into Zone Collection Crate (waiting for Seller Truck Bot or Player!)
                    economy.DepositIntoZoneCrate(bot.ZoneIndex,bot.CargoItems,bot.CargoRawGold,cratePos);
                    pickupSystem.EmitSellStream(bot.Transform.position, cratePos, 2, playCoinSfx: false);
                    bot.CarryingCargo = false;
                    bot.CargoItems = 0;
                    bot.CargoRawGold = 0;
                    bot.HasTarget = false;
                }
                return;
            }

            if (!bot.HasTarget)
            {
                if (pickupSystem.TryFindNearestFloatingPickup(bot.Transform.position, 12000f, out Vector3 dropPos, bot.ZoneIndex))
                {
                    bot.TargetPos = dropPos + Vector3.up * 0.65f;
                    bot.HasTarget = true;
                }
                else
                {
                    float ang = -Time.time * 1.0f + bot.ZoneIndex;
                    bot.TargetPos = cratePos + new Vector3(Mathf.Cos(ang) * 4f, 2.0f, Mathf.Sin(ang) * 4f);
                }
            }

            Vector3 toDrop = bot.TargetPos - bot.Transform.position;
            float dist = toDrop.magnitude;
            if (dist > 1.0f)
            {
                Vector3 dir = toDrop / dist;
                bot.Transform.position += dir * Mathf.Min(dist, Mathf.Max(9.5f, dist * .4f) * speedBonus * dt);
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));
            }
            else if (bot.ActionCooldown <= 0f)
            {
                bot.ActionCooldown = 0.35f / speedBonus;
                double capacity=40*Mathf.Pow(2.2f,bot.ZoneIndex);
                int scooped=pickupSystem.CollectPickupsNearPoint(bot.Transform.position,4.2f,12,out double rawGold,out double items,out Vector3 last,bot.ZoneIndex,capacity);
                if (scooped > 0)
                {
                    bot.CarryingCargo = true;
                    bot.CargoItems = items;
                    bot.CargoRawGold = rawGold;
                    bot.Depot=bayDirector!=null?bayDirector.GetLocalSellReceiver(bot.ZoneIndex,last):cratePos;
                    ShowBeam(bot,last);
                }
                bot.HasTarget = false;
            }
        }

        private static void ShowBeam(BotAgent bot,Vector3 target)
        {
            if (bot.WorkBeam==null) return;
            bot.WorkBeam.SetPosition(0,bot.Transform.position);
            bot.WorkBeam.SetPosition(1,target);
            bot.WorkBeam.enabled=true;
        }

        // 3. SELLER TRUCK BOT (Drone_truck): drives from Zone Crate -> Main Shipyard Market & sells for Gold!
        private void UpdateSellerTruckBot(BotAgent bot, float dt, float speedBonus)
        {
            Vector3 cratePos=bot.CarryingCargo ? bot.Depot : economy.TryGetCrateDepot(bot.ZoneIndex,out var depot) ? depot :
                bayDirector!=null ? bayDirector.GetLocalSellReceiver(bot.ZoneIndex,bot.Transform.position) : Vector3.zero;
            Vector3 marketPos=cratePos+new Vector3(6,0,-3f);
            float groundY = 1.08f;

            Vector3 target = bot.CarryingCargo
                ? new Vector3(marketPos.x, groundY, marketPos.z)
                : new Vector3(cratePos.x, groundY, cratePos.z);

            Vector3 to = target - bot.Transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist > 2.2f)
            {
                Vector3 dir = to / dist;
                Vector3 next = bot.Transform.position + dir*Mathf.Min(dist,Mathf.Max(11f,dist*.4f)*speedBonus*dt);
                next.y = groundY;
                bot.Transform.position = next;
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * dt));
            }
            else if (bot.ActionCooldown <= 0f)
            {
                bot.ActionCooldown = 0.55f / speedBonus;
                if (bot.CarryingCargo)
                {
                    economy.AddGold(bot.CargoRawGold, bot.CargoItems);
                    pickupSystem.EmitSellStream(bot.Transform.position + Vector3.up, marketPos + Vector3.up, 4, playCoinSfx: false);
                    bot.CarryingCargo = false;
                    bot.CargoItems = 0;
                    bot.CargoRawGold = 0;
                }
                else
                {
                    double capacity = 60.0 * Mathf.Pow(2.8f, bot.ZoneIndex);
                    if (economy.WithdrawFromZoneCrate(bot.ZoneIndex, capacity, out double items, out double rawGold))
                    {
                        bot.CarryingCargo = true;
                        bot.CargoItems = items;
                        bot.CargoRawGold = rawGold;
                        bot.Depot=cratePos;
                    }
                }
            }
        }
    }
}
