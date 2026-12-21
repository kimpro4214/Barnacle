using System.Collections.Generic;
using UnityEngine;
using Barnacle.Barnacles;
using Barnacle.Core;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Spawns and drives autonomous low-poly robots per unlocked Harbor Bay:
    /// - Cleaner Bots: EBS-inspired industrial orange-and-black magnetic tracked hull-cleaning robots
    ///   with dual treads, spinning front brush drum, and yellow suction hose mast!
    /// - Collector Drones: sleek twin-rotor underwater collection pods with cyan intake rings.
    /// </summary>
    public class AutomationBotManager : MonoBehaviour
    {
        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborBayDirector bayDirector;
        [SerializeField] private Material cleanerBotMat;
        [SerializeField] private Material collectorDroneMat;

        private class BotAgent
        {
            public Transform Transform;
            public Transform Spinner;
            public int BayIndex;
            public bool IsCleaner;
            public Vector3 TargetPos;
            public Vector3 TargetNormal;
            public bool HasTarget;
            public float ActionCooldown;
        }

        private readonly List<BotAgent> _bots = new(64);
        private readonly List<ScrapedBarnacleDrop> _botDropBuffer = new(32);
        private Material _treadDarkMat;
        private Material _hoseYellowMat;
        private Material _steelBrushMat;

        public void WireReferences(
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            HarborBayDirector director,
            Material cleanerMat,
            Material droneMat)
        {
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            bayDirector = director;
            cleanerBotMat = cleanerMat;
            collectorDroneMat = droneMat;
        }

        private void Awake()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                _treadDarkMat = new Material(urpLit);
                _treadDarkMat.SetColor("_BaseColor", new Color(0.14f, 0.15f, 0.17f));
                _treadDarkMat.SetFloat("_Smoothness", 0.25f);

                _hoseYellowMat = new Material(urpLit);
                _hoseYellowMat.SetColor("_BaseColor", new Color(0.98f, 0.80f, 0.16f));
                _hoseYellowMat.SetFloat("_Smoothness", 0.45f);

                _steelBrushMat = new Material(urpLit);
                _steelBrushMat.SetColor("_BaseColor", new Color(0.72f, 0.76f, 0.80f));
                _steelBrushMat.SetFloat("_Metallic", 0.65f);
                _steelBrushMat.SetFloat("_Smoothness", 0.60f);
            }
        }

        private void Start()
        {
            if (economy != null)
            {
                economy.OnBotPurchased += HandleBotPurchased;
            }
        }

        private void OnDestroy()
        {
            if (economy != null) economy.OnBotPurchased -= HandleBotPurchased;
            if (_treadDarkMat != null) Destroy(_treadDarkMat);
            if (_hoseYellowMat != null) Destroy(_hoseYellowMat);
            if (_steelBrushMat != null) Destroy(_steelBrushMat);
        }

        private void HandleBotPurchased(int bayIndex, bool isCleaner)
        {
            Vector3 spawnPos = bayDirector != null
                ? bayDirector.GetBayCenter(bayIndex) + new Vector3(Random.Range(-4f, 4f), -1.8f, Random.Range(-4f, 4f))
                : new Vector3(10f, -2.5f, 0f);

            GameObject go = BuildLowPolyBotVisual(isCleaner, bayIndex, out Transform spinner);
            go.transform.SetParent(transform, false);
            go.transform.position = spawnPos;

            _bots.Add(new BotAgent
            {
                Transform = go.transform,
                Spinner = spinner,
                BayIndex = bayIndex,
                IsCleaner = isCleaner,
                TargetPos = spawnPos,
                TargetNormal = Vector3.up,
                HasTarget = false,
                ActionCooldown = Random.Range(0.1f, 0.5f)
            });
        }

        private GameObject BuildLowPolyBotVisual(bool isCleaner, int bayIndex, out Transform spinner)
        {
            spinner = null;
            var root = new GameObject(isCleaner ? $"TrackedHullBot_Bay{bayIndex + 1}" : $"CollectorDrone_Bay{bayIndex + 1}");

            if (isCleaner)
            {
                // EBS-Inspired Industrial Orange-and-Black Tracked Magnetic Hull-Cleaning Robot!
                // 1. Main armored orange chassis
                var chassis = CreatePart(PrimitiveType.Cube, "Chassis", root.transform,
                    new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(0.68f, 0.24f, 0.88f), cleanerBotMat);

                // 2. Dual dark rubber magnetic caterpillar treads (Left & Right)
                CreatePart(PrimitiveType.Cube, "LeftTread", root.transform,
                    new Vector3(-0.38f, 0.08f, 0f), Quaternion.identity, new Vector3(0.18f, 0.20f, 0.96f), _treadDarkMat ?? cleanerBotMat);
                CreatePart(PrimitiveType.Cube, "RightTread", root.transform,
                    new Vector3(0.38f, 0.08f, 0f), Quaternion.identity, new Vector3(0.18f, 0.20f, 0.96f), _treadDarkMat ?? cleanerBotMat);

                // 3. Front rotating hull-scrubber drum roller
                var drum = CreatePart(PrimitiveType.Cylinder, "ScrubberDrum", root.transform,
                    new Vector3(0f, 0.08f, 0.52f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.22f, 0.34f, 0.22f), _steelBrushMat ?? collectorDroneMat);
                spinner = drum.transform;

                // 4. Yellow suction hose mast & sensor beacon on top (signature EBS detail!)
                CreatePart(PrimitiveType.Cylinder, "SuctionMast", root.transform,
                    new Vector3(0f, 0.44f, -0.18f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(0.14f, 0.24f, 0.14f), _hoseYellowMat ?? cleanerBotMat);
                CreatePart(PrimitiveType.Cube, "WorkLight", root.transform,
                    new Vector3(0f, 0.33f, 0.34f), Quaternion.identity, new Vector3(0.28f, 0.09f, 0.12f), collectorDroneMat);
                _ = chassis;
            }
            else
            {
                // Sleek Twin-Rotor Underwater Collector Drone
                CreatePart(PrimitiveType.Sphere, "DronePod", root.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(0.58f, 0.38f, 0.64f), collectorDroneMat);
                CreatePart(PrimitiveType.Cylinder, "IntakeRing", root.transform,
                    new Vector3(0f, -0.20f, 0f), Quaternion.identity, new Vector3(0.46f, 0.06f, 0.46f), _hoseYellowMat ?? cleanerBotMat);

                var rotorHub = new GameObject("RotorHub");
                rotorHub.transform.SetParent(root.transform, false);
                rotorHub.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                CreatePart(PrimitiveType.Cube, "BladeA", rotorHub.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(0.86f, 0.04f, 0.10f), _treadDarkMat ?? cleanerBotMat);
                CreatePart(PrimitiveType.Cube, "BladeB", rotorHub.transform,
                    Vector3.zero, Quaternion.Euler(0f, 90f, 0f), new Vector3(0.86f, 0.04f, 0.10f), _treadDarkMat ?? cleanerBotMat);
                spinner = rotorHub.transform;
            }

            return root;
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private void Update()
        {
            if (_bots.Count == 0 || barnacleField == null || pickupSystem == null || economy == null) return;
            float dt = Time.deltaTime;

            for (int i = 0; i < _bots.Count; i++)
            {
                BotAgent bot = _bots[i];
                if (bot.Transform == null) continue;

                bot.ActionCooldown -= dt;
                if (bot.Spinner != null)
                {
                    bot.Spinner.Rotate(bot.IsCleaner ? Vector3.right : Vector3.up, 520f * dt, Space.Self);
                }

                if (bot.IsCleaner) UpdateCleanerBot(bot, dt);
                else UpdateCollectorDrone(bot, dt);
            }
        }

        private void UpdateCleanerBot(BotAgent bot, float dt)
        {
            if (!bot.HasTarget)
            {
                if (barnacleField.TryGetRandomAliveInBay(bot.BayIndex, out Vector3 targetPos, out Vector3 normal))
                {
                    bot.TargetPos = targetPos + normal * 0.34f;
                    bot.TargetNormal = normal.sqrMagnitude > 0.01f ? normal : Vector3.up;
                    bot.HasTarget = true;
                }
                else
                {
                    Vector3 center = bayDirector != null ? bayDirector.GetBayCenter(bot.BayIndex) : Vector3.zero;
                    float ang = Time.time * 0.9f + bot.BayIndex * 2f;
                    bot.TargetPos = center + new Vector3(Mathf.Cos(ang) * 5f, -2.5f, Mathf.Sin(ang) * 5f);
                    bot.TargetNormal = Vector3.up;
                }
            }

            Vector3 to = bot.TargetPos - bot.Transform.position;
            float dist = to.magnitude;
            if (dist > 0.45f)
            {
                Vector3 dir = to / dist;
                bot.Transform.position += dir * (6.8f * dt);
                Quaternion desired = Quaternion.LookRotation(dir, Vector3.up);
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, desired, 1f - Mathf.Exp(-7f * dt));
            }
            else
            {
                // Magnetic tread orientation: hug the hull surface normal!
                Vector3 fwd = Vector3.ProjectOnPlane(bot.Transform.forward, bot.TargetNormal);
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.Cross(bot.TargetNormal, Vector3.right);
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                Quaternion hugRot = Quaternion.LookRotation(fwd.normalized, bot.TargetNormal);
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, hugRot, 1f - Mathf.Exp(-10f * dt));

                if (bot.ActionCooldown <= 0f)
                {
                    bot.ActionCooldown = 0.42f;
                    float botDamage = 1.65f * (1f + bot.BayIndex * 0.8f) * (economy != null ? economy.DamageMultiplier * 0.6f : 1f);
                    int scraped = barnacleField.Scrape(bot.TargetPos, 1.45f, botDamage, economy.MaxUnlockedBayIndex, _botDropBuffer, out bool pearl);
                    if (scraped > 0)
                    {
                        pickupSystem.SpawnScrapedDrops(_botDropBuffer, pearl, playAudio: false);
                    }
                    else
                    {
                        bot.HasTarget = false;
                    }
                }
            }
        }

        private void UpdateCollectorDrone(BotAgent bot, float dt)
        {
            Vector3 bayCenter = bayDirector != null ? bayDirector.GetBayCenter(bot.BayIndex) : Vector3.zero;
            Vector3 sellReceiver = bayDirector != null ? bayDirector.GetBaySellReceiver(bot.BayIndex) : Vector3.zero;

            if (!bot.HasTarget)
            {
                if (pickupSystem.TryFindNearestFloatingPickup(bayCenter, 28f, out Vector3 dropPos))
                {
                    bot.TargetPos = dropPos;
                    bot.HasTarget = true;
                }
                else
                {
                    float ang = -Time.time * 1.1f + bot.BayIndex;
                    bot.TargetPos = bayCenter + new Vector3(Mathf.Cos(ang) * 4f, -1.6f, Mathf.Sin(ang) * 4f);
                }
            }

            Vector3 to = bot.TargetPos - bot.Transform.position;
            float dist = to.magnitude;
            if (dist > 0.8f)
            {
                Vector3 dir = to / dist;
                bot.Transform.position += dir * (10.5f * dt);
                bot.Transform.rotation = Quaternion.Slerp(bot.Transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));
            }
            else if (bot.ActionCooldown <= 0f)
            {
                bot.ActionCooldown = 0.28f;
                int scooped = pickupSystem.CollectPickupsNearPoint(bot.Transform.position, 5.2f, 12, out double gold, out double items, out Vector3 lastPos);
                if (scooped > 0)
                {
                    economy.AddGold(gold, items);
                    pickupSystem.EmitSellStream(lastPos, sellReceiver, Mathf.Min(scooped, 4), playCoinSfx: false);
                }
                bot.HasTarget = false;
            }
        }
    }
}
