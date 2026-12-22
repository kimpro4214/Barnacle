using UnityEngine;
using UnityEngine.InputSystem;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Player;

namespace Barnacle.Harbor
{
    /// <summary>
    /// Escaping Golden Hermit Crab (our nautical equivalent of Quadrillion Carrots's Mandrakes!).
    /// Scuttles playfully around its dry-dock zone, flees when the player approaches, and awards
    /// a HUGE Gold Jackpot when chased down and caught with [E]!
    /// </summary>
    public class GoldenHermitCrab : MonoBehaviour
    {
        [SerializeField] private int requiredZoneIndex = 0;
        [SerializeField] private double rewardGold = 250;
        [SerializeField] private float patrolRadius = 11f;
        [SerializeField] private float fleeTriggerDist = 7.5f;
        [SerializeField] private float catchRadius = 3.0f;
        [SerializeField] private float fleeSpeed = 7.2f;
        [SerializeField] private float respawnDelay = 45f;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private GameObject visualRoot;

        private GameObject _model;
        private Vector3 _homePos;
        private Vector3 _wanderDir;
        private float _wanderTimer;
        private float _respawnTimer;
        private bool _isAlive = true;

        public bool IsPlayerInCatchRange { get; private set; }
        public double RewardGold => rewardGold;

        public void WireReferences(
            int zoneIdx, double reward,
            Transform player, HarborEconomyManager econ, HarborVitalsAndBag vitals, BarnaclePickupSystem pickup, GameObject visual)
        {
            requiredZoneIndex = zoneIdx;
            rewardGold = reward;
            playerTransform = player;
            economy = econ;
            vitalsAndBag = vitals;
            pickupSystem = pickup;
            visualRoot = visual;
        }

        private void Start()
        {
            if (visualRoot != null) _model = HarborPropModel.Replace(visualRoot.transform, HarborPropModel.Kind.Crab);
            _homePos = transform.position;
            _wanderDir = Vector3.forward;
        }

        private void OnDestroy() => HarborPropModel.Release(_model);

        private void Update()
        {
            if (economy != null && requiredZoneIndex > economy.MaxUnlockedBayIndex)
            {
                IsPlayerInCatchRange = false;
                return;
            }

            if (!_isAlive)
            {
                IsPlayerInCatchRange = false;
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f)
                {
                    _isAlive = true;
                    transform.position = _homePos;
                    if (visualRoot != null) visualRoot.SetActive(true);
                }
                return;
            }

            if (playerTransform == null || (economy != null && (economy.IsShopOpen || economy.IsCutscenePlaying)))
            {
                IsPlayerInCatchRange = false;
                return;
            }

            float dt = Time.deltaTime;
            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            Vector3 moveDir = Vector3.zero;
            float moveSpeed = 0f;

            if (dist < fleeTriggerDist && dist > 0.05f)
            {
                // Playful zigzag scuttle away from player while staying inside home patrol ring!
                Vector3 away = -toPlayer / dist;
                Vector3 side = new Vector3(-away.z, 0f, away.x) * Mathf.Sin(Time.time * 7f) * 0.55f;
                Vector3 toHome = _homePos - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude > patrolRadius) away = (away + toHome.normalized * 1.4f).normalized;
                moveDir = (away + side).normalized;
                moveSpeed = fleeSpeed;
            }
            else
            {
                _wanderTimer -= dt;
                if (_wanderTimer <= 0f)
                {
                    _wanderTimer = Random.Range(1.5f, 3.2f);
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    _wanderDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                }
                moveDir = _wanderDir;
                moveSpeed = 1.6f;
            }

            Vector3 next = transform.position + moveDir * (moveSpeed * dt);
            Vector3 offset = next - _homePos;
            offset.y = 0f;
            if (offset.magnitude > patrolRadius)
            {
                next = _homePos + offset.normalized * patrolRadius;
            }
            next.y = _homePos.y;
            transform.position = next;

            if (moveDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
            }
            if (visualRoot != null)
            {
                // Funny wiggling scuttle bob!
                visualRoot.transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.14f, 0f);
                visualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 18f) * 12f);
            }

            IsPlayerInCatchRange = dist <= catchRadius && Mathf.Abs(playerTransform.position.y - transform.position.y) < 2.5f;
            if (!IsPlayerInCatchRange) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                CatchCrab();
            }
        }

        private void CatchCrab()
        {
            _isAlive = false;
            _respawnTimer = respawnDelay;
            IsPlayerInCatchRange = false;
            if (visualRoot != null) visualRoot.SetActive(false);

            economy?.RegisterGoldenCrabCaught(rewardGold);
            pickupSystem?.EmitSellStream(transform.position, playerTransform.position + Vector3.up * 1.4f, 12, playCoinSfx: true);
            vitalsAndBag?.ShowBanner($"Caught Golden Hermit Crab!  +{BigNumberFormatter.Format(rewardGold)} G Jackpot!", 3.5f);
        }
    }
}
