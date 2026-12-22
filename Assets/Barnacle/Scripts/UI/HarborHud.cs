using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Barnacle.Barnacles;
using Barnacle.Core;
using Barnacle.Harbor;
using Barnacle.Player;

namespace Barnacle.UI
{
    /// <summary>
    /// Commercial Steam-grade Unity UGUI HUD & Upgrade Modal modeled directly after Quadrillion Carrots:
    /// - Warm cream/parchment rounded cards (#F7F1E3), tan borders, espresso typography, sea-teal progress bars,
    ///   warm coral-orange active highlights (#F28024), honey-gold coin badges, and red affordability dots!
    /// - Zero OnGUI! Pure Canvas + CanvasScaler (1920x1080) + EventSystem (InputSystemUIInputModule).
    /// - Folder-tabbed Upgrade Modal ([Q]/[E]) with Circular Radial-Ring Upgrade Nodes & Right Details Inspector.
    /// </summary>
    public class HarborHud : MonoBehaviour
    {
        // --- Quadrillion Carrots Warm Maritime Palette ---
        private static readonly Color ColCream = new(.98f, .988f, .974f, .99f);
        private static readonly Color ColParchment = new(.835f, .908f, .917f, 1f);
        private static readonly Color ColTabInactive = new(0.847f, 0.792f, 0.690f, 0.96f);
        private static readonly Color ColBorder = new(0.796f, 0.725f, 0.596f, 1f);
        private static readonly Color ColTextDark = new(.045f, .13f, .18f, 1f);
        private static readonly Color ColTextMuted = new(.17f, .26f, .30f, 1f);
        private static readonly Color ColTeal = new(.01f, .43f, .4f, 1f);
        private static readonly Color ColTrack = new(.78f, .855f, .86f, 1f);
        private static readonly Color ColOrange = new(.83f, .31f, .06f, 1f);
        private static readonly Color ColGold = new(0.949f, 0.714f, 0.161f, 1f);
        private static readonly Color ColCyan = new(0.220f, 0.745f, 0.855f, 1f);
        private static readonly Color ColRedDot = new(0.910f, 0.278f, 0.231f, 1f);
        private static readonly Color ColDarkPill = new(.035f, .12f, .18f, .97f);
        private static readonly Color ColShadow = new(0.08f, 0.06f, 0.04f, 0.22f);

        private static readonly string[] StatShortTags = { "BAG", "SPD", "VAL" };
        private static readonly string[] ToolShortTags = { "Knife", "Blade", "Brush", "Jet", "Wash" };

        [SerializeField] private BarnacleClusterField barnacleField;
        [SerializeField] private BarnaclePickupSystem pickupSystem;
        [SerializeField] private HarborEconomyManager economy;
        [SerializeField] private HarborVitalsAndBag vitalsAndBag;
        [SerializeField] private HarborToolController toolController;
        [SerializeField] private HarborPlayerController playerController;
        [SerializeField] private HarborBayDirector bayDirector;
        [SerializeField] private DockMerchantNpc merchantNpc;
        [SerializeField] private DepartureBellInteractable departureBell;
        [SerializeField] private DockLadderTrigger[] dockLadders;
        [SerializeField] private DockSellHopper[] sellHoppers;
        [SerializeField] private ShipyardDrinkStation[] drinkStations;
        [SerializeField] private GoldenHermitCrab[] goldenCrabs;
        [SerializeField] private CollectibleFigurine[] figurines;

        private ProceduralUiSpriteSet _sprites;
        private Font _font;
        private Canvas _canvas;

        // HUD Groups
        private GameObject _gameplayHudRoot;
        private GameObject _cutsceneRoot;
        private GameObject _shopRoot;

        // Top-Left Zone Card
        private Text _zoneBadgeNumText;
        private Text _zoneTitleText;
        private Image _zoneTagBg;
        private Text _zoneTagText;
        private Image _zoneBarFill;
        private Text _zoneCountText;
        private Text _zonePctText;
        private Text _zoneFooterText;
        private Text _hqMiniText;

        // Top-Right Gold & Upgrade Pill
        private Text _goldValueText;
        private GameObject _gpsRowObj;
        private Text _gpsValueText;
        private GameObject _upgradeRedDot;

        // Bottom-Left Bag, O2 & Tool Hotbar
        private Image _bagFill;
        private Text _bagValueText;
        private GameObject _o2CardObj;
        private Image _o2Fill;
        private Text _o2ValueText;
        private Image[] _toolSlotBgs;
        private Image[] _toolSlotBorders;
        private Text[] _toolSlotKeyTexts;
        private Text[] _toolSlotNameTexts;
        private RectTransform[] _toolSlotRects;

        // Center Crosshair, Hit-Marker X, Prompt, Banner, Hold-R, Resume
        private Image _crosshairDot;
        private Text _hitMarkerText;
        private GameObject _aimHpObj;
        private Image _aimHpFill;
        private GameObject _contextPromptObj;
        private Text _contextKeyText;
        private Text _contextLabelText;
        private GameObject _bannerObj;
        private Text _bannerText;
        private GameObject _holdReturnObj;
        private Image _holdReturnFill;
        private GameObject _resumePillObj;
        private GameObject _crouchPillObj;

        // Floating Gold Popups
        private struct FloatingPopupSlot
        {
            public RectTransform Rect;
            public Text Label;
            public float Age;
            public float Duration;
            public bool Active;
        }
        private readonly List<FloatingPopupSlot> _popupPool = new(8);

        // Cutscene Letterbox
        private Text _cutsceneHeadlineText;
        private Text _cutsceneSubText;

        // Upgrade Modal (Quadrillion Carrots Style!)
        private int _shopTab;      // 0: Player, 1: Tools, 2: Dock HQ, 3: Robots
        private int _selectedNode; // Selected circular node index inside active tab
        private bool _wasShopOpen;

        private Image[] _tabBgs;
        private Text[] _tabTexts;
        private GameObject[] _tabRedDots;
        private Text _shopHeaderTitle;
        private Text _shopGoldText;

        private struct NodeWidget
        {
            public GameObject Root;
            public Button Button;
            public Image SelectionRing;
            public Image ProgressRing;
            public Image InnerCircle;
            public Text CenterTag;
            public Text BottomPillText;
            public Text LabelText;
            public GameObject RedDot;
        }
        private NodeWidget[] _nodeWidgets;

        // Right Details Inspector
        private Text _detailBadgeText;
        private Image _detailBadgeCircle;
        private Text _detailTitleText;
        private Text _detailSubText;
        private Text _detailDescText;
        private Text _detailStatBoxText;
        private GameObject _detailCostRow;
        private Text _detailCostText;
        private Button _detailActionBtn;
        private Image _detailActionBtnBg;
        private Text _detailActionBtnText;

        public void WireReferences(
            BarnacleClusterField field,
            BarnaclePickupSystem pickup,
            HarborEconomyManager econ,
            HarborVitalsAndBag vitals,
            HarborToolController tool,
            HarborPlayerController player,
            HarborBayDirector director,
            DockMerchantNpc merchant,
            DepartureBellInteractable bell,
            DockLadderTrigger[] ladders,
            DockSellHopper[] hoppers = null,
            ShipyardDrinkStation[] drinks = null,
            GoldenHermitCrab[] crabs = null,
            CollectibleFigurine[] figs = null)
        {
            barnacleField = field;
            pickupSystem = pickup;
            economy = econ;
            vitalsAndBag = vitals;
            toolController = tool;
            playerController = player;
            bayDirector = director;
            merchantNpc = merchant;
            departureBell = bell;
            dockLadders = ladders;
            sellHoppers = hoppers;
            drinkStations = drinks;
            goldenCrabs = crabs;
            figurines = figs;
        }

        private void Awake()
        {
            _sprites = new ProceduralUiSpriteSet();
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Malgun Gothic", "Arial" }, 28);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvasHierarchy();
        }

        private void OnEnable() => DockSellHopper.OnAnyGoldDelivered += HandleGoldBurst;
        private void OnDisable() => DockSellHopper.OnAnyGoldDelivered -= HandleGoldBurst;

        private void OnDestroy()
        {
            _sprites?.Dispose();
            if (_font != null && _font.name != "LegacyRuntime") Destroy(_font);
        }

        private void HandleGoldBurst(double amount)
        {
            for (int i = 0; i < _popupPool.Count; i++)
            {
                if (_popupPool[i].Active) continue;
                var slot = _popupPool[i];
                slot.Active = true;
                slot.Age = 0f;
                slot.Duration = 1.45f;
                slot.Label.text = $"+{BigNumberFormatter.Format(amount)} G";
                slot.Label.gameObject.SetActive(true);
                _popupPool[i] = slot;
                return;
            }
        }

        private void Update()
        {
            bool cutscene = bayDirector != null && bayDirector.IsCutsceneActive;
            bool shopOpen = economy != null && economy.IsShopOpen;

            if (_cutsceneRoot != null) _cutsceneRoot.SetActive(cutscene);
            if (_gameplayHudRoot != null) _gameplayHudRoot.SetActive(!cutscene);
            if (_shopRoot != null) _shopRoot.SetActive(!cutscene && shopOpen);

            if (cutscene)
            {
                _cutsceneHeadlineText.text = bayDirector.CutsceneHeadline ?? "";
                _cutsceneSubText.text = bayDirector.CutsceneSubtitle ?? "";
                return;
            }

            if (shopOpen && !_wasShopOpen)
            {
                _selectedNode = 0;
                _shopState = (-1, 0, 0, 0, 0, 0, 0);
                RefreshShopModal();
            }
            _wasShopOpen = shopOpen;

            UpdateTopLeftZoneCard();
            UpdateTopRightGoldAndUpgrade();
            UpdateBottomLeftVitalsAndTools();
            UpdateCenterHud(shopOpen);
            UpdateFloatingPopups();

            if (shopOpen)
            {
                HandleShopHotkeys();
                RefreshShopModal();
            }
        }

        // =========================================================================
        // 1. LIVE HUD UPDATES
        // =========================================================================
        private (int, int, int, string, int, int, int, int, double) _zoneState;
        private void UpdateTopLeftZoneCard()
        {
            if (barnacleField == null || bayDirector == null) return;
            int bay = bayDirector.FocusedBayIndex;
            var st = barnacleField.GetBayStats(bay);
            var state = (bay, st.VisualTotal, st.VisualRemaining, bayDirector.WorkSite, bayDirector.WorkSiteRemaining,
                economy != null ? economy.DockHqLevel : 1, economy != null ? economy.TotalBotsDeployed() : 0,
                economy != null ? economy.FigurinesFound : 0, pickupSystem != null ? pickupSystem.LooseCount : 0);
            if (_zoneState == state) return;
            _zoneState = state;

            _zoneBadgeNumText.text = (bay + 1).ToString();
            _zoneTitleText.text = bayDirector.WorkSite ?? bayDirector.GetBayVesselName(bay);

            float pct01 = Mathf.Clamp01(st.ClearedPercent / 100f);
            _zoneBarFill.fillAmount = pct01;
            _zoneBarFill.color = st.IsCleared ? ColGold : ColTeal;

            int cleaned = st.VisualTotal - st.VisualRemaining;
            _zoneCountText.text = $"{BigNumberFormatter.Format(cleaned)} / {BigNumberFormatter.Format(st.VisualTotal)}";
            _zonePctText.text = st.IsCleared ? "100%" : $"{Math.Min(99.99, st.ClearedPercent):F2}%";

            if (st.IsCleared)
            {
                _zoneTagBg.color = ColGold;
                _zoneTagText.text = "CLEAN!";
                _zoneFooterText.text = "Sell haul & ring [E] Harbor Bell";
                _zoneFooterText.color = ColOrange;
            }
            else
            {
                _zoneTagBg.color = bay == 0 ? ColOrange : ColTeal;
                _zoneTagText.text = bay == 0 ? "DRY-DOCK" : $"ZONE {bay + 1}";
                int local = bayDirector.WorkSiteRemaining;
                _zoneFooterText.text = local >= 0
                    ? $"Here  {BigNumberFormatter.Format(local)}    [V] Find   [F] Work site"
                    : bay >= 2 ? "[V] Find   [F] Eastern piers   [R] Return" : "LMB  Scrape    RMB  Gather    [V] Find";
                _zoneFooterText.color = ColTextMuted;
            }

            int hqLv = economy != null ? economy.DockHqLevel : 1;
            int bots = economy != null ? economy.TotalBotsDeployed() : 0;
            int figs = economy != null ? economy.FigurinesFound : 0;
            double loose = pickupSystem != null ? pickupSystem.LooseCount : 0;
            string extra = figs > 0 ? $"  ·  Figs {figs}/{HarborEconomyManager.TotalFigurines}" : (bots > 0 ? $"  ·  Bots {bots}" : (loose > 0 ? $"  ·  Floor {BigNumberFormatter.Format(loose)}" : ""));
            _hqMiniText.text = $"Zones {hqLv}/{HarborEconomyManager.MaxZones}{extra}";
        }

        private (double, double) _goldState = (-1, -1);
        private void UpdateTopRightGoldAndUpgrade()
        {
            double gold = economy != null ? economy.Gold : 0;
            double gps = economy != null ? economy.CurrentGps : 0;
            if (_goldState != (gold, gps))
            {
                _goldState = (gold, gps);
                _goldValueText.text = BigNumberFormatter.Format(gold);
                if (gps >= .5) _gpsValueText.text = $"+{BigNumberFormatter.Format(gps)} /s";
            }

            bool showGps = gps >= 0.5;
            if (_gpsRowObj.activeSelf != showGps) _gpsRowObj.SetActive(showGps);

            bool anyAffordable = economy != null && economy.HasAnyAffordableUpgrade();
            if (_upgradeRedDot.activeSelf != anyAffordable) _upgradeRedDot.SetActive(anyAffordable);
            if (anyAffordable)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.14f;
                _upgradeRedDot.transform.localScale = Vector3.one * pulse;
            }
        }

        private (double, double, double, float) _bagState = (-1, -1, -1, -1);
        private Text _workReadout;
        private int _lastVersion = -1, _lastCollector = -1;
        private void UpdateBottomLeftVitalsAndTools()
        {
            if (vitalsAndBag != null)
            {
                _bagFill.fillAmount = vitalsAndBag.BagRatio;
                _bagFill.color = vitalsAndBag.IsBagFull ? ColRedDot : ColOrange;
                var values = (vitalsAndBag.BagCount, vitalsAndBag.MaxBagCapacity, vitalsAndBag.PendingGold,
                    economy != null ? economy.GoldValueMultiplier : 1f);
                if (values != _bagState)
                {
                    _bagState = values;
                    string pend = values.PendingGold > 0 ? $" (+{BigNumberFormatter.Format(Math.Round(values.PendingGold * values.Item4))}G)" : "";
                    _bagValueText.text = $"{BigNumberFormatter.Format(values.BagCount)} / {BigNumberFormatter.Format(values.MaxBagCapacity)}{pend}";
                }

                bool showDrink = vitalsAndBag.DrinkBuffRemaining > 0.05f;
                if (_o2CardObj.activeSelf != showDrink) _o2CardObj.SetActive(showDrink);
                if (showDrink)
                {
                    _o2Fill.fillAmount = Mathf.Clamp01(vitalsAndBag.DrinkBuffRemaining / vitalsAndBag.DrinkBuffDuration);
                    _o2Fill.color = ColTeal;
                    _o2ValueText.text = $"{vitalsAndBag.ActiveDrinkBuffName}  {vitalsAndBag.DrinkBuffRemaining:F0}s";
                }
            }

            if (toolController != null && economy != null &&
                (_lastVersion != toolController.StrokeVersion || _lastCollector != economy.CollectorIndex))
            {
                _lastVersion = toolController.StrokeVersion;
                _lastCollector = economy.CollectorIndex;
                _workReadout.text = $"LMB   Removed  {BigNumberFormatter.Format(toolController.LastRemoved)}     /     RMB   {economy.Gear(_lastCollector).Tag}  +{BigNumberFormatter.Format(toolController.LastGathered)}";
            }
            if (toolController != null && _toolSlotBgs != null)
            {
                for (int i = 0; i < _toolSlotBgs.Length; i++)
                {
                    bool unlocked = economy == null || economy.IsToolUnlocked(i);
                    bool active = toolController.CurrentTierIndex == i;

                    _toolSlotBgs[i].color = active ? ColOrange : (unlocked ? ColCream : new Color(0.82f, 0.78f, 0.70f, 0.58f));
                    _toolSlotBorders[i].color = active ? Color.white : (unlocked ? ColBorder : new Color(0.65f, 0.60f, 0.52f, 0.45f));
                    _toolSlotNameTexts[i].color = active ? Color.white : (unlocked ? ColTextDark : ColTextMuted);
                    _toolSlotKeyTexts[i].color = active ? new Color(1f, 0.95f, 0.85f) : ColTextMuted;
                    _toolSlotNameTexts[i].text = unlocked ? toolController.GetShortLabel(i) : "Locked";

                    float targetScale = active ? 1.07f : 1.0f;
                    _toolSlotRects[i].localScale = Vector3.Lerp(_toolSlotRects[i].localScale, Vector3.one * targetScale, Time.unscaledDeltaTime * 14f);
                }
            }
        }

        private Image _locator;
        private float _nextScan;
        private bool _tracked;
        private Vector3 _targetPoint;

        private void UpdateLocator(bool enabled)
        {
            bool held = enabled && Keyboard.current?.vKey.isPressed == true;
            if (!held)
            {
                _locator.gameObject.SetActive(false);
                _nextScan = 0;
                return;
            }

            var camera = Camera.main;
            if (camera == null || bayDirector == null || barnacleField == null) return;
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + .25f;
                _tracked = barnacleField.NearestShell(bayDirector.FocusedBayIndex, camera.transform.position, out _targetPoint);
            }
            _locator.gameObject.SetActive(_tracked);
            if (!_tracked) return;
            Vector3 screen = camera.WorldToViewportPoint(_targetPoint);
            if (screen.z <= 0) screen = new Vector3(screen.x > .5f ? 0 : 1, .5f, 0);
            _locator.rectTransform.anchorMin = _locator.rectTransform.anchorMax =
                new Vector2(Mathf.Clamp(screen.x, .04f, .96f), Mathf.Clamp(screen.y, .08f, .92f));
        }

        private void UpdateCenterHud(bool shopOpen)
        {
            bool showAim = !shopOpen && Cursor.lockState == CursorLockMode.Locked;
            UpdateLocator(showAim);
            _crosshairDot.gameObject.SetActive(showAim);

            bool aiming = showAim && toolController != null && toolController.AimingAtBarnacle;
            _crosshairDot.color = aiming ? ColOrange : new Color(1f, 1f, 1f, 0.85f);
            _crosshairDot.rectTransform.sizeDelta = aiming ? new Vector2(10f, 10f) : new Vector2(6f, 6f);
            _aimHpObj.SetActive(aiming);
            if (aiming) _aimHpFill.fillAmount = toolController.AimedBarnacleHp01;

            // Crisp Crosshair Hit-Marker X flash for tactile scraping juice!
            if (_hitMarkerText != null && toolController != null)
            {
                float a = showAim ? toolController.HitMarkerAlpha : 0f;
                _hitMarkerText.gameObject.SetActive(a > 0.02f);
                if (a > 0.02f)
                {
                    Color hc = toolController.LastHitWasBreak ? ColGold : Color.white;
                    _hitMarkerText.color = new Color(hc.r, hc.g, hc.b, a);
                    _hitMarkerText.rectTransform.localScale = Vector3.one * (1f + a * 0.35f);
                }
            }

            // Context Prompt Pill ([E] Sell All / Merchant / Bell / Ladder)
            string prompt = null;
            if (!shopOpen)
            {
                if (bayDirector != null && bayDirector.CanSellEast) prompt = "Sell entire bag at this pier";
                if (sellHoppers != null && vitalsAndBag != null)
                {
                    for (int i = 0; i < sellHoppers.Length; i++)
                    {
                        if (sellHoppers[i] != null && sellHoppers[i].CanSellNow)
                        {
                            double estGold = Math.Round(vitalsAndBag.PendingGold * (economy != null ? economy.GoldValueMultiplier : 1f));
                            prompt = $"Sell All {BigNumberFormatter.Format(vitalsAndBag.BagCount)} Barnacles  (+{BigNumberFormatter.Format(estGold)} G)";
                            break;
                        }
                    }
                }
                if (prompt == null && dockLadders != null)
                {
                    for (int i = 0; i < dockLadders.Length; i++)
                    {
                        if (dockLadders[i] != null && dockLadders[i].IsPlayerInRange)
                        {
                            prompt = "Climb Ladder";
                            break;
                        }
                    }
                }
                if (prompt == null && figurines != null)
                {
                    for (int i = 0; i < figurines.Length; i++)
                    {
                        if (figurines[i] != null && figurines[i].IsPlayerInRange)
                        {
                            prompt = $"Collect Secret Figurine: {figurines[i].FigurineTitle} (+10% Gold!)";
                            break;
                        }
                    }
                }
                if (prompt == null && goldenCrabs != null)
                {
                    for (int i = 0; i < goldenCrabs.Length; i++)
                    {
                        if (goldenCrabs[i] != null && goldenCrabs[i].IsPlayerInCatchRange)
                        {
                            prompt = $"Catch Golden Hermit Crab! (+{BigNumberFormatter.Format(goldenCrabs[i].RewardGold)} G)";
                            break;
                        }
                    }
                }
                if (prompt == null && drinkStations != null)
                {
                    for (int i = 0; i < drinkStations.Length; i++)
                    {
                        if (drinkStations[i] != null && drinkStations[i].IsPlayerInRange)
                        {
                            prompt = $"Drink {drinkStations[i].DrinkName} (Speed & Scrape Boost!)";
                            break;
                        }
                    }
                }
                if (prompt == null && departureBell != null && departureBell.IsPlayerInRange)
                    prompt = "Ring Harbor Bell — Respawn Richer Barnacle Tier";
                else if (prompt == null && merchantNpc != null && merchantNpc.IsPlayerInRange)
                    prompt = "Shipyard Mechanic — Upgrades, Tools & Robots";
            }

            bool hasPrompt = !string.IsNullOrEmpty(prompt);
            if (_contextPromptObj.activeSelf != hasPrompt) _contextPromptObj.SetActive(hasPrompt);
            if (hasPrompt)
            {
                _contextKeyText.text = "E";
                _contextLabelText.text = prompt;
            }

            // Active Banner
            bool hasBanner = !shopOpen && vitalsAndBag != null && !string.IsNullOrEmpty(vitalsAndBag.ActiveBanner);
            if (_bannerObj.activeSelf != hasBanner) _bannerObj.SetActive(hasBanner);
            if (hasBanner) _bannerText.text = vitalsAndBag.ActiveBanner;

            // Hold-R Dock Return Progress
            bool holdingR = !shopOpen && vitalsAndBag != null && vitalsAndBag.ReturnHoldProgress > 0.01f;
            if (_holdReturnObj.activeSelf != holdingR) _holdReturnObj.SetActive(holdingR);
            if (holdingR) _holdReturnFill.fillAmount = vitalsAndBag.ReturnHoldProgress;

            // Click-to-Resume indicator when cursor unlocked outside shop
            bool showResume = !shopOpen && Cursor.lockState != CursorLockMode.Locked;
            if (_resumePillObj.activeSelf != showResume) _resumePillObj.SetActive(showResume);

            // Crouch indicator badge when ducked under the boat keel
            bool crouched = !shopOpen && playerController != null && playerController.IsCrouching;
            if (_crouchPillObj != null && _crouchPillObj.activeSelf != crouched) _crouchPillObj.SetActive(crouched);
        }

        private void UpdateFloatingPopups()
        {
            for (int i = 0; i < _popupPool.Count; i++)
            {
                if (!_popupPool[i].Active) continue;
                var slot = _popupPool[i];
                slot.Age += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(slot.Age / slot.Duration);
                slot.Rect.anchoredPosition = new Vector2(0f, 80f + t * 95f);
                slot.Label.color = new Color(ColGold.r, ColGold.g, ColGold.b, 1f - t * t);
                if (slot.Age >= slot.Duration)
                {
                    slot.Active = false;
                    slot.Label.gameObject.SetActive(false);
                }
                _popupPool[i] = slot;
            }
        }

        // =========================================================================
        // 2. UPGRADE MODAL LOGIC (QUADRILLION CARROTS FOLDER TABS + CIRCULAR NODES)
        // =========================================================================
        private void HandleShopHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.qKey.wasPressedThisFrame)
            {
                _shopTab = (_shopTab + 3) % 4;
                _selectedNode = 0;
            }
            else if (kb.eKey.wasPressedThisFrame)
            {
                _shopTab = (_shopTab + 1) % 4;
                _selectedNode = 0;
            }
            else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
            {
                ExecuteSelectedAction();
            }
        }

        private int GetActiveTabNodeCount()
        {
            if (economy == null) return 0;
            return _shopTab switch
            {
                0 => economy.StatConfigs.Length,         // 5 Worker Stats
                1 => economy.GearCount,
                2 => HarborEconomyManager.MaxZones,      // 5 Dry-Dock Zones & Mastery Rewards
                3 => 3,
                _ => 0
            };
        }

        private (int tab, int selected, int scraper, int collector, int zone, double gold, double left) _shopState;

        private void RefreshShopModal()
        {
            if (economy == null) return;

            var state = (_shopTab, _selectedNode, toolController != null ? toolController.CurrentTierIndex : -1,
                economy.CollectorIndex, _shopTab == 3 && bayDirector != null ? bayDirector.FocusedBayIndex : economy.MaxUnlockedBayIndex, economy.Gold,
                _shopTab == 2 && barnacleField != null ? barnacleField.GetBayStats(_selectedNode).WeightedRemaining : 0d);
            if (_shopState == state) return;
            _shopState = state;
            string[] tabTitles = { "Worker Upgrades", "Shipyard Tools", "Dry-Dock Zones", "Automation Robots" };
            bool[] tabDots =
            {
                economy.HasAffordableStat(),
                economy.HasAffordableTool(),
                false,
                economy.HasAffordableBot()
            };

            _shopHeaderTitle.text = _shopTab == 3 ? $"Robots  /  Zone {state.Item5 + 1}" : tabTitles[_shopTab];
            _shopGoldText.text = BigNumberFormatter.Format(economy.Gold);

            for (int t = 0; t < 4; t++)
            {
                bool active = t == _shopTab;
                _tabBgs[t].color = active ? ColCream : ColTabInactive;
                _tabTexts[t].color = active ? ColTextDark : ColTextMuted;
                _tabRedDots[t].SetActive(tabDots[t]);
            }

            int count = GetActiveTabNodeCount();
            if (_selectedNode >= count) _selectedNode = Mathf.Max(0, count - 1);

            int cols = count > 6 ? 4 : 3;
            float colStep = cols == 4 ? 140f : 182f;
            float startX = cols == 4 ? 14f : 40f;

            for (int i = 0; i < _nodeWidgets.Length; i++)
            {
                bool show = i < count;
                _nodeWidgets[i].Root.SetActive(show);
                if (!show) continue;

                int c = i % cols;
                int r = i / cols;
                var rt = _nodeWidgets[i].Root.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(startX + c * colStep, -24f - r * 156f);

                ConfigureNodeWidget(i, _nodeWidgets[i]);
            }

            UpdateDetailsInspector(_selectedNode);
        }

        private void ConfigureNodeWidget(int idx, NodeWidget w)
        {
            bool selected = idx == _selectedNode;
            w.SelectionRing.gameObject.SetActive(selected);

            if (_shopTab == 0)
            {
                // Player Stat Upgrades
                var cfg = economy.StatConfigs[idx];
                int lv = economy.GetStatLevel(cfg.Type);
                bool maxed = economy.IsStatMaxed(idx);
                double cost = economy.GetStatCost(idx);
                bool canBuy = !maxed && economy.Gold >= cost;

                w.ProgressRing.fillAmount = cfg.MaxLevel > 0 ? lv / (float)cfg.MaxLevel : 1f;
                w.ProgressRing.color = maxed ? ColGold : ColTeal;
                w.InnerCircle.color = maxed ? new Color(0.99f, 0.94f, 0.78f) : ColCream;
                w.CenterTag.text = StatShortTags[idx % StatShortTags.Length];
                w.CenterTag.color = ColTextDark;
                w.BottomPillText.text = maxed ? "MAX" : $"{lv}/{cfg.MaxLevel}";
                w.LabelText.text = cfg.Name;
                w.RedDot.SetActive(canBuy);
            }
            else if (_shopTab == 1)
            {
                // Tools
                bool unlocked = economy.IsToolUnlocked(idx);
                bool equipped = IsEquipped(idx);
                double cost = economy.WorkshopCost(idx);
                int rank = economy.Rank(idx);
                w.ProgressRing.fillAmount = unlocked ? (rank + 1f) / (WorkshopCatalog.MaxRank + 1) : 0;
                w.ProgressRing.color = idx < economy.ToolCount ? ColOrange : ColTeal;
                w.InnerCircle.color = equipped ? ColGold : ColCream;
                w.CenterTag.text = idx < economy.ToolCount ? "LMB" : "RMB";
                w.CenterTag.color = ColTextDark;
                w.BottomPillText.text = unlocked ? $"{(equipped ? "ON  " : "")}Lv {rank}" : $"{BigNumberFormatter.Format(cost)}G";
                w.LabelText.text = economy.GetToolName(idx);
                w.RedDot.SetActive(rank < WorkshopCatalog.MaxRank && economy.Gold >= cost);
            }
            else if (_shopTab == 2)
            {
                // 5 Dry-Dock Zones (Unlocked ONLY by 100%-clearing previous zone!)
                bool unlocked = idx <= economy.MaxUnlockedBayIndex;
                bool cleared = economy.IsZoneCleared(idx);
                var st = barnacleField != null ? barnacleField.GetBayStats(idx) : default;

                w.ProgressRing.fillAmount = unlocked ? Mathf.Clamp01(st.ClearedPercent / 100f) : 0f;
                w.ProgressRing.color = cleared ? ColGold : ColTeal;
                w.InnerCircle.color = unlocked ? ColCream : ColParchment;
                w.CenterTag.text = $"Z{idx + 1}";
                w.CenterTag.color = unlocked ? ColTextDark : ColTextMuted;
                w.BottomPillText.text = cleared ? "100%" : (unlocked ? $"{st.ClearedPercent:F0}%" : "GATE");
                w.LabelText.text = bayDirector != null ? bayDirector.GetBayVesselName(idx) : $"Zone {idx + 1}";
                w.RedDot.SetActive(false);
            }
            else
            {
                // 3-Role Automation Bots per unlocked Zone: 0=Scraper (Saw), 1=Collector (Drone), 2=Seller (Truck)
                int zone = bayDirector != null ? bayDirector.FocusedBayIndex : 0;
                AutomationBotRole role = (AutomationBotRole)(idx % 3);
                int owned = economy.GetBotCount(zone, role);
                double cost = economy.GetBotCost(zone, role);
                bool canBuy = economy.Gold >= cost;

                w.ProgressRing.fillAmount = Mathf.Clamp01(owned / 6f);
                w.ProgressRing.color = role == AutomationBotRole.Scraper ? ColOrange : (role == AutomationBotRole.Collector ? ColCyan : ColGold);
                w.InnerCircle.color = ColCream;
                w.CenterTag.text = role == AutomationBotRole.Scraper ? $"SCR{zone + 1}" : (role == AutomationBotRole.Collector ? $"COL{zone + 1}" : $"SEL{zone + 1}");
                w.CenterTag.color = ColTextDark;
                w.BottomPillText.text = $"x{owned}";
                w.LabelText.text = role == AutomationBotRole.Scraper ? $"Z{zone + 1} Scraper" : (role == AutomationBotRole.Collector ? $"Z{zone + 1} Collector" : $"Z{zone + 1} Seller");
                w.RedDot.SetActive(canBuy);
            }
        }

        private void UpdateDetailsInspector(int idx)
        {
            if (_shopTab == 0)
            {
                var cfg = economy.StatConfigs[idx];
                int lv = economy.GetStatLevel(cfg.Type);
                bool maxed = economy.IsStatMaxed(idx);
                double cost = economy.GetStatCost(idx);
                bool canAfford = !maxed && economy.Gold >= cost;

                _detailBadgeCircle.color = ColTeal;
                _detailBadgeText.text = StatShortTags[idx % StatShortTags.Length];
                _detailTitleText.text = cfg.Name;
                _detailSubText.text = $"Level {lv} / {cfg.MaxLevel}";
                _detailDescText.text = cfg.Effect;
                _detailStatBoxText.text = GetStatDeltaSummary(cfg.Type, lv, maxed);

                _detailCostRow.SetActive(!maxed);
                _detailCostText.text = $"{BigNumberFormatter.Format(cost)} G";
                _detailCostText.color = canAfford ? ColTextDark : ColRedDot;

                _detailActionBtn.interactable = canAfford;
                _detailActionBtnBg.color = maxed ? ColBorder : (canAfford ? ColOrange : ColTabInactive);
                _detailActionBtnText.text = maxed ? "MAX LEVEL" : "Purchase";
            }
            else if (_shopTab == 1)
            {
                bool unlocked = economy.IsToolUnlocked(idx);
                bool equipped = IsEquipped(idx);
                bool collector = idx >= economy.ToolCount;
                int rank = economy.Rank(idx);
                bool maxed = rank >= WorkshopCatalog.MaxRank;
                double cost = economy.WorkshopCost(idx);
                var current = economy.Gear(idx);
                var next = economy.Gear(idx, 1);
                _detailBadgeCircle.color = collector ? ColTeal : ColOrange;
                _detailBadgeText.text = collector ? "RMB" : "LMB";
                _detailTitleText.text = current.Name;
                _detailSubText.text = unlocked ? $"Level {rank} / {WorkshopCatalog.MaxRank}" : "New equipment";
                _detailDescText.text = current.Description;
                string effect = collector ? $"Gather  {current.Capacity} → {next.Capacity}" : $"Power  {current.Power:F1} → {next.Power:F1}";
                _detailStatBoxText.text = !unlocked || maxed
                    ? $"Reach  {current.Range:F1} m   /   Radius  {current.Radius:F2} m\n{(collector ? $"Gather  {current.Capacity}" : $"Power  {current.Power:F1}")}"
                    : $"{effect}\nRadius  {current.Radius:F2} → {next.Radius:F2} m";
                _detailCostRow.SetActive(!maxed && (!unlocked || equipped));
                _detailCostText.text = $"{BigNumberFormatter.Format(cost)} G";
                _detailCostText.color = economy.Gold >= cost ? ColTextDark : ColRedDot;
                _detailActionBtn.interactable = unlocked && !equipped || (!maxed && economy.Gold >= cost);
                _detailActionBtnBg.color = _detailActionBtn.interactable ? ColOrange : ColTabInactive;
                _detailActionBtnText.text = !unlocked ? "Buy & equip" : !equipped ? "Equip" : maxed ? "MAX LEVEL" : "Upgrade";
            }
            else if (_shopTab == 2)
            {
                bool unlocked = idx <= economy.MaxUnlockedBayIndex;
                bool cleared = economy.IsZoneCleared(idx);
                var st = barnacleField != null ? barnacleField.GetBayStats(idx) : default;

                _detailBadgeCircle.color = cleared ? ColGold : (unlocked ? ColTeal : ColTabInactive);
                _detailBadgeText.text = $"Z{idx + 1}";
                _detailTitleText.text = bayDirector != null ? bayDirector.GetBayVesselName(idx) : $"Zone {idx + 1}";
                _detailSubText.text = cleared ? "100% MASTERED!" : (unlocked ? "Gate Open — Active Zone" : $"Locked — Clear Zone {idx} 100% First!");
                _detailDescText.text = $"100% Clear Mastery Bonus:\n{economy.GetZoneMasteryReward(idx)}";
                _detailStatBoxText.text = $"Barnacles Left: {BigNumberFormatter.Format(st.VisualRemaining)} / {BigNumberFormatter.Format(st.VisualTotal)}\nProgress: {st.ClearedPercent:F1}%";

                _detailCostRow.SetActive(false);

                if (unlocked && st.IsCleared)
                {
                    _detailActionBtn.interactable = true;
                    _detailActionBtnBg.color = ColGold;
                    _detailActionBtnText.text = "Respawn Richer Tier";
                }
                else
                {
                    _detailActionBtn.interactable = false;
                    _detailActionBtnBg.color = ColTabInactive;
                    _detailActionBtnText.text = unlocked ? "Clean 100% to Open Next Gate" : $"Clear Zone {idx} 100%";
                }
            }
            else
            {
                int zone = bayDirector != null ? bayDirector.FocusedBayIndex : 0;
                AutomationBotRole role = (AutomationBotRole)(idx % 3);
                int owned = economy.GetBotCount(zone, role);
                double cost = economy.GetBotCost(zone, role);
                bool canAfford = economy.Gold >= cost;
                string vessel = bayDirector != null ? bayDirector.GetBayVesselName(zone) : $"Zone {zone + 1}";
                double crateStored = economy.GetZoneCrateItems(zone);

                _detailBadgeCircle.color = role == AutomationBotRole.Scraper ? ColOrange : (role == AutomationBotRole.Collector ? ColCyan : ColGold);
                _detailBadgeText.text = role == AutomationBotRole.Scraper ? "SCR" : (role == AutomationBotRole.Collector ? "COL" : "SEL");
                _detailTitleText.text = role == AutomationBotRole.Scraper
                    ? $"Scraper Saw-Bot (Z{zone + 1})"
                    : (role == AutomationBotRole.Collector ? $"Collector Drone (Z{zone + 1})" : $"Seller Hauler Truck (Z{zone + 1})");
                _detailSubText.text = $"{vessel} · Owned: {owned} · Crate: {BigNumberFormatter.Format(crateStored)}";
                _detailDescText.text = role == AutomationBotRole.Scraper
                    ? "Step 1: Flies to hull barnacles and saws them loose onto the dry-dock floor."
                    : (role == AutomationBotRole.Collector
                        ? "Step 2: Scoops fallen floor piles and stores them inside the Zone Collection Crate."
                        : "Step 3: Drives from the Zone Crate to the Main Market and sells stored hauls for Gold!");
                _detailStatBoxText.text = $"Deployed: {owned}  →  {owned + 1}\n3-Step Pipeline: Scraper → Collector → Seller";

                _detailCostRow.SetActive(true);
                _detailCostText.text = $"{BigNumberFormatter.Format(cost)} G";
                _detailCostText.color = canAfford ? ColTextDark : ColRedDot;

                _detailActionBtn.interactable = canAfford;
                _detailActionBtnBg.color = canAfford ? ColOrange : ColTabInactive;
                _detailActionBtnText.text = role == AutomationBotRole.Scraper ? "Deploy Scraper Bot" : (role == AutomationBotRole.Collector ? "Deploy Collector Bot" : "Deploy Seller Truck");
            }
        }

        private string GetStatDeltaSummary(DiverStatType type, int lv, bool maxed)
        {
            if (maxed) return "Maximum upgrade level reached!";
            return type switch
            {
                DiverStatType.BagCapacity => $"Bag Capacity:  {BigNumberFormatter.Format(Math.Round(45.0 * Math.Pow(1.48, lv)))}  →  {BigNumberFormatter.Format(Math.Round(45.0 * Math.Pow(1.48, lv + 1)))}",
                DiverStatType.WorkBoots => $"Walk Speed:  {1f + lv * 0.09f:F2}x  →  {1f + (lv + 1) * 0.09f:F2}x",
                _ => $"Sell Value:  {1f + lv * 0.22f:F2}x  →  {1f + (lv + 1) * 0.22f:F2}x"
            };
        }

        private bool IsEquipped(int index) => index < economy.ToolCount
            ? toolController != null && toolController.CurrentTierIndex == index
            : economy.CollectorIndex == index;

        private void ExecuteSelectedAction()
        {
            if (economy == null) return;
            if (_shopTab == 0) economy.TryBuyStat(_selectedNode);
            else if (_shopTab == 1)
            {
                if (!economy.IsToolUnlocked(_selectedNode)) economy.TryUnlockTool(_selectedNode);
                else if (IsEquipped(_selectedNode)) economy.TryUpgradeGear(_selectedNode);
                else if (_selectedNode >= economy.ToolCount) economy.EquipCollector(_selectedNode);
                else toolController?.TryEquipTier(_selectedNode);
            }
            else if (_shopTab == 2)
            {
                if (_selectedNode <= economy.MaxUnlockedBayIndex && barnacleField != null && barnacleField.GetBayStats(_selectedNode).IsCleared)
                {
                    economy.SetShopOpen(false);
                    bayDirector?.TriggerManualDepartureOfClearedBay();
                }
            }
            else
            {
                int zone = bayDirector != null ? bayDirector.FocusedBayIndex : 0;
                AutomationBotRole role = (AutomationBotRole)(_selectedNode % 3);
                economy.TryBuyBot(zone, role);
            }
        }

        // =========================================================================
        // 3. BUILD UGUI CANVAS HIERARCHY
        // =========================================================================
        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("HarborUGUI_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _canvas.pixelPerfect = true;
            scaler.referenceResolution = new Vector2(1584f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _gameplayHudRoot = CreateRect("GameplayHUD", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            BuildTopLeftZoneCard(_gameplayHudRoot.transform);
            BuildTopRightGoldAndUpgrade(_gameplayHudRoot.transform);
            BuildBottomLeftVitalsAndHotbar(_gameplayHudRoot.transform);
            BuildCenterElements(_gameplayHudRoot.transform);
            BuildFloatingPopupPool(_gameplayHudRoot.transform);

            BuildCutsceneOverlay(canvasGo.transform);
            BuildShopModal(canvasGo.transform);
        }

        private void BuildTopLeftZoneCard(Transform parent)
        {
            var card = CreateCard("ZoneObjectiveCard", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -24), new Vector2(400, 126), ColCream, true);

            // Circular Bay # badge
            var badge = CreateImage("BayBadge", card, _sprites.Circle, ColOrange, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -16), new Vector2(44, 44));
            _zoneBadgeNumText = CreateText("Num", badge.transform, "1", 22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_zoneBadgeNumText.rectTransform);

            // Vessel Title
            _zoneTitleText = CreateText("VesselTitle", card, "Coastal Yacht", 20, FontStyle.Bold, ColTextDark, TextAnchor.MiddleLeft);
            SetRect(_zoneTitleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -14), new Vector2(232, 28));

            // Small status tag pill (DRY-DOCK / BAY 2 / CLEAN!)
            _zoneTagBg = CreateImage("ZoneTag", card, _sprites.Pill, ColOrange, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -17), new Vector2(84, 22));
            _zoneTagBg.type = Image.Type.Sliced;
            _zoneTagText = CreateText("TagTxt", _zoneTagBg.transform, "DRY-DOCK", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_zoneTagText.rectTransform);

            // Rounded progress bar
            var barTrack = CreateImage("ProgressTrack", card, _sprites.Pill, ColTrack, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -48), new Vector2(314, 14));
            barTrack.type = Image.Type.Sliced;

            _zoneBarFill = CreateImage("ProgressFill", barTrack.transform, _sprites.Pill, ColTeal, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _zoneBarFill.type = Image.Type.Filled;
            _zoneBarFill.fillMethod = Image.FillMethod.Horizontal;
            _zoneBarFill.fillAmount = 0f;

            // Count + Percentage row
            _zoneCountText = CreateText("CountTxt", card, "0 / 640", 17, FontStyle.Bold, ColTextDark, TextAnchor.MiddleLeft);
            SetRect(_zoneCountText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -66), new Vector2(227, 22));

            _zonePctText = CreateText("PctTxt", card, "0%", 17, FontStyle.Bold, ColTeal, TextAnchor.MiddleRight);
            SetRect(_zonePctText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -66), new Vector2(70, 20));

            _zoneFooterText = CreateText("FooterTxt", card, "Scrape hull & dock pilings", 16, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleLeft);
            SetRect(_zoneFooterText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 9), new Vector2(-32, 22));

            // Compact HQ status pill underneath
            var hqPill = CreateImage("HqMiniPill", parent, _sprites.Pill, new Color(ColCream.r, ColCream.g, ColCream.b, 0.90f),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -159), new Vector2(300, 30));
            hqPill.type = Image.Type.Sliced;
            _hqMiniText = CreateText("HqTxt", hqPill.transform, "Harbor HQ Lv.1", 13, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleLeft);
            SetRect(_hqMiniText.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-24, 0));
        }

        private void BuildTopRightGoldAndUpgrade(Transform parent)
        {
            // Gold Pill
            var goldCard = CreateCard("GoldPill", parent, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -24), new Vector2(218, 52), ColCream, true);
            var coin = CreateImage("CoinIcon", goldCard, _sprites.Circle, ColGold, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(32, 32));
            var coinG = CreateText("G", coin.transform, "G", 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(coinG.rectTransform);

            _goldValueText = CreateText("GoldAmt", goldCard, "0", 24, FontStyle.Bold, ColTextDark, TextAnchor.MiddleRight);
            SetRect(_goldValueText.rectTransform, Vector2.zero, Vector2.one, new Vector2(52, 0), new Vector2(-68, 0));

            // Passive GPS small pill (shown to the left of Gold Pill when > 0)
            var gpsPill = CreateImage("GpsPill", parent, _sprites.Pill, ColTeal, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-254, -36), new Vector2(120, 28));
            gpsPill.type = Image.Type.Sliced;
            _gpsRowObj = gpsPill.gameObject;
            _gpsValueText = CreateText("GpsTxt", gpsPill.transform, "+0 /s", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_gpsValueText.rectTransform);
            _gpsRowObj.SetActive(false);

            // [Tab] Upgrade dark pill button with pulsing Red Notification Dot (signature Quadrillion Carrots!)
            var upgPill = CreateImage("UpgradeShortcutPill", parent, _sprites.Pill, ColDarkPill,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -86), new Vector2(178, 40));
            upgPill.type = Image.Type.Sliced;
            var upgBtn = upgPill.gameObject.AddComponent<Button>();
            upgBtn.onClick.AddListener(() => { if (economy != null) economy.SetShopOpen(true); });

            var tabBadge = CreateImage("TabKey", upgPill.transform, _sprites.RoundedCard, ColCream,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(46, 24));
            tabBadge.type = Image.Type.Sliced;
            var tabKeyTxt = CreateText("TabTxt", tabBadge.transform, "Tab", 13, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            Stretch(tabKeyTxt.rectTransform);

            var upgLabel = CreateText("UpgradeLbl", upgPill.transform, "Upgrade", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            SetRect(upgLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(66, 0), new Vector2(-78, 0));

            var dot = CreateImage("RedDot", upgPill.transform, _sprites.Circle, ColRedDot,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(4, 4), new Vector2(18, 18));
            _upgradeRedDot = dot.gameObject;
            _upgradeRedDot.SetActive(false);


        }

        private void BuildBottomLeftVitalsAndHotbar(Transform parent)
        {
            // Oxygen Pill (stacked above Bag pill, visible when underwater / <100%)
            var o2Card = CreateCard("OxygenPill", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 202), new Vector2(276, 38), ColCream, true);
            _o2CardObj = o2Card.gameObject;
            var o2Track = CreateImage("O2Track", o2Card, _sprites.Pill, ColTrack, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(12, -10), new Vector2(-24, 20));
            o2Track.type = Image.Type.Sliced;
            _o2Fill = CreateImage("O2Fill", o2Track.transform, _sprites.Pill, ColCyan, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _o2Fill.type = Image.Type.Filled;
            _o2Fill.fillMethod = Image.FillMethod.Horizontal;
            _o2ValueText = CreateText("O2Txt", o2Card, "O2  50 / 50s", 13, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            Stretch(_o2ValueText.rectTransform);
            _o2CardObj.SetActive(false);

            // Net Bag Pill (stacked neatly above tool hotbar)
            var bagCard = CreateCard("BagPill", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 156), new Vector2(276, 40), ColCream, true);
            var bagLabel = CreateText("BagLbl", bagCard, "BAG", 12, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleLeft);
            SetRect(bagLabel.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(44, 24));
            var bagTrack = CreateImage("BagTrack", bagCard, _sprites.Pill, ColTrack, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(56, -10), new Vector2(-68, 20));
            bagTrack.type = Image.Type.Sliced;
            _bagFill = CreateImage("BagFill", bagTrack.transform, _sprites.Pill, ColOrange, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _bagFill.type = Image.Type.Filled;
            _bagFill.fillMethod = Image.FillMethod.Horizontal;
            _bagValueText = CreateText("BagVal", bagTrack.transform, "0 / 45", 13, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            Stretch(_bagValueText.rectTransform);

            var readout = CreateCard("Work", parent, Vector2.zero, Vector2.zero, new Vector2(24, 112), new Vector2(438, 36), ColDarkPill, false);
            _workReadout = CreateText("Stroke", readout, "", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_workReadout.rectTransform);

            // 5 Square Rounded Tool Hotbar Cards (Warm Orange when active — pure Quadrillion Carrots!)
            int count = toolController != null ? toolController.TierCount : 5;
            _toolSlotBgs = new Image[count];
            _toolSlotBorders = new Image[count];
            _toolSlotKeyTexts = new Text[count];
            _toolSlotNameTexts = new Text[count];
            _toolSlotRects = new RectTransform[count];

            for (int i = 0; i < count; i++)
            {
                float x = 28f + i * 88f;
                var slot = CreateCard($"ToolSlot_{i + 1}", parent, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x, 26), new Vector2(78, 78), ColCream, true);
                _toolSlotRects[i] = slot;
                _toolSlotBgs[i] = slot.GetComponent<Image>();

                var border = CreateImage("Border", slot, _sprites.RoundedBorder, ColBorder, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                border.type = Image.Type.Sliced;
                _toolSlotBorders[i] = border;

                _toolSlotKeyTexts[i] = CreateText("Key", slot, (i + 1).ToString(), 13, FontStyle.Bold, ColTextMuted, TextAnchor.UpperLeft);
                SetRect(_toolSlotKeyTexts[i].rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 6), new Vector2(-16, -12));

                _toolSlotNameTexts[i] = CreateText("Name", slot, ToolShortTags[i % ToolShortTags.Length], 15, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
                SetRect(_toolSlotNameTexts[i].rectTransform, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-8, -16));
            }
        }

        private void BuildCenterElements(Transform parent)
        {
            // Minimal crisp crosshair dot + X Hit-Marker Flash
            _locator = CreateImage("Nearest shell", parent, _sprites.Circle, ColGold,
                Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(22,22));
            _locator.raycastTarget = false;
            _locator.gameObject.SetActive(false);
            _crosshairDot = CreateImage("CrosshairDot", parent, _sprites.Circle, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));
            _crosshairDot.raycastTarget = false;

            _hitMarkerText = CreateText("CrosshairHitX", parent, "×", 30, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
            SetRect(_hitMarkerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36, 36));
            _hitMarkerText.gameObject.SetActive(false);

            // Target barnacle mini HP bar
            var hpTrack = CreateImage("AimHpTrack", parent, _sprites.Pill, ColDarkPill,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(56, 8));
            hpTrack.type = Image.Type.Sliced;
            _aimHpObj = hpTrack.gameObject;
            _aimHpFill = CreateImage("AimHpFill", hpTrack.transform, _sprites.Pill, ColGold, Vector2.zero, Vector2.one, new Vector2(1, 1), new Vector2(-2, -2));
            _aimHpFill.type = Image.Type.Filled;
            _aimHpFill.fillMethod = Image.FillMethod.Horizontal;
            _aimHpObj.SetActive(false);

            // Context Prompt Pill ([E] keycap + clean label)
            var promptPill = CreateImage("ContextPromptPill", parent, _sprites.Pill, ColDarkPill,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(440, 46));
            promptPill.type = Image.Type.Sliced;
            _contextPromptObj = promptPill.gameObject;
            var keyCap = CreateImage("KeyCap", promptPill.transform, _sprites.Circle, ColOrange,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(30, 30));
            _contextKeyText = CreateText("KeyTxt", keyCap.transform, "E", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_contextKeyText.rectTransform);
            _contextLabelText = CreateText("PromptLbl", promptPill.transform, "", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            SetRect(_contextLabelText.rectTransform, Vector2.zero, Vector2.one, new Vector2(50, 0), new Vector2(-64, 0));
            _contextPromptObj.SetActive(false);

            // Top-Center Notification Banner
            var banner = CreateCard("BannerCard", parent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(600, 46), ColCream, true);
            _bannerObj = banner.gameObject;
            _bannerText = CreateText("BannerTxt", banner, "", 16, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            SetRect(_bannerText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-36, 0));
            _bannerObj.SetActive(false);

            // Hold-R Dock Return Bar
            var holdCard = CreateCard("HoldReturnCard", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -168), new Vector2(280, 52), ColCream, true);
            _holdReturnObj = holdCard.gameObject;
            var holdLbl = CreateText("HoldLbl", holdCard, "Returning to Dock...", 14, FontStyle.Bold, ColTextDark, TextAnchor.UpperCenter);
            SetRect(holdLbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, -6), new Vector2(0, -12));
            var holdTrack = CreateImage("HoldTrack", holdCard, _sprites.Pill, ColTrack, new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 10), new Vector2(-32, 10));
            holdTrack.type = Image.Type.Sliced;
            _holdReturnFill = CreateImage("HoldFill", holdTrack.transform, _sprites.Pill, ColTeal, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _holdReturnFill.type = Image.Type.Filled;
            _holdReturnFill.fillMethod = Image.FillMethod.Horizontal;
            _holdReturnObj.SetActive(false);

            // Click-to-Resume Pill
            var resume = CreateImage("ResumePill", parent, _sprites.Pill, ColDarkPill,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -190), new Vector2(280, 40));
            resume.type = Image.Type.Sliced;
            _resumePillObj = resume.gameObject;
            var resTxt = CreateText("ResTxt", resume.transform, "Click Game View to Resume", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(resTxt.rectTransform);
            _resumePillObj.SetActive(false);

            // Crouch Pill (bottom-center subtle badge when ducking underneath the dry-docked keel!)
            var crouch = CreateImage("CrouchPill", parent, _sprites.Pill, ColDarkPill,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(180, 34));
            crouch.type = Image.Type.Sliced;
            _crouchPillObj = crouch.gameObject;
            var crouchTxt = CreateText("CrouchTxt", crouch.transform, "CROUCHING  [C]", 13, FontStyle.Bold, ColOrange, TextAnchor.MiddleCenter);
            Stretch(crouchTxt.rectTransform);
            _crouchPillObj.SetActive(false);
        }

        private void BuildFloatingPopupPool(Transform parent)
        {
            for (int i = 0; i < 6; i++)
            {
                var txt = CreateText($"GoldPopup_{i}", parent, "", 28, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
                SetRect(txt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(300, 42));
                var shadow = txt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.15f, 0.10f, 0.02f, 0.75f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
                txt.raycastTarget = false;
                txt.gameObject.SetActive(false);
                _popupPool.Add(new FloatingPopupSlot { Rect = txt.rectTransform, Label = txt, Active = false });
            }
        }

        private void BuildCutsceneOverlay(Transform parent)
        {
            var root = CreateRect("CutsceneOverlay", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _cutsceneRoot = root.gameObject;

            var topBar = CreateImage("TopLetterbox", root, null, new Color(0.06f, 0.08f, 0.10f, 0.92f),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 108));
            topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            _cutsceneHeadlineText = CreateText("Headline", topBar.transform, "", 28, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
            Stretch(_cutsceneHeadlineText.rectTransform);

            var botBar = CreateImage("BotLetterbox", root, null, new Color(0.06f, 0.08f, 0.10f, 0.92f),
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 108));
            botBar.rectTransform.pivot = new Vector2(0.5f, 0f);
            _cutsceneSubText = CreateText("Sub", botBar.transform, "", 18, FontStyle.Bold, ColCream, TextAnchor.MiddleCenter);
            SetRect(_cutsceneSubText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 26), new Vector2(0, -34));

            var skipTxt = CreateText("Skip", botBar.transform, "[Space] Skip Cutscene", 13, FontStyle.Normal, new Color(0.75f, 0.80f, 0.84f), TextAnchor.LowerCenter);
            SetRect(skipTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 10), new Vector2(0, -10));

            _cutsceneRoot.SetActive(false);
        }

        private void BuildShopModal(Transform parent)
        {
            // Fullscreen soft dim backdrop
            var backdrop = CreateImage("ShopBackdrop", parent, null, new Color(0.08f, 0.10f, 0.12f, 0.56f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _shopRoot = backdrop.gameObject;

            // Centered Modal Container (1020 x 680)
            var container = CreateRect("ShopContainer", backdrop.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1020, 680));

            // Overlapping Folder Tabs Row at top (Quadrillion Carrots style!)
            string[] tabLabels = { "Worker", "Tools", "Zones", "Robots" };
            _tabBgs = new Image[4];
            _tabTexts = new Text[4];
            _tabRedDots = new GameObject[4];

            var qCap = CreateImage("QKeyCap", container, _sprites.RoundedCard, ColDarkPill, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -10), new Vector2(38, 34));
            qCap.type = Image.Type.Sliced;
            var qTxt = CreateText("Q", qCap.transform, "Q", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(qTxt.rectTransform);

            for (int t = 0; t < 4; t++)
            {
                int tabIndex = t;
                var tabImg = CreateImage($"FolderTab_{t}", container, _sprites.RoundedCard, t == 0 ? ColCream : ColTabInactive,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(78 + t * 158, 0), new Vector2(148, 56));
                tabImg.type = Image.Type.Sliced;
                var tabBtn = tabImg.gameObject.AddComponent<Button>();
                tabBtn.onClick.AddListener(() => { _shopTab = tabIndex; _selectedNode = 0; });

                var txt = CreateText("TabLbl", tabImg.transform, tabLabels[t], 17, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
                SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 6), new Vector2(0, -8));

                var dot = CreateImage("Dot", tabImg.transform, _sprites.Circle, ColRedDot, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -8), new Vector2(14, 14));
                dot.gameObject.SetActive(false);

                _tabBgs[t] = tabImg;
                _tabTexts[t] = txt;
                _tabRedDots[t] = dot.gameObject;
            }

            var eCap = CreateImage("EKeyCap", container, _sprites.RoundedCard, ColDarkPill, new Vector2(0, 1), new Vector2(0, 1), new Vector2(78 + 4 * 158 + 4, -10), new Vector2(38, 34));
            eCap.type = Image.Type.Sliced;
            var eTxt = CreateText("E", eCap.transform, "E", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(eTxt.rectTransform);

            // Main Parchment Panel Body (below tabs)
            var mainCard = CreateCard("ShopMainCard", container, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, -48), ColCream, true);
            mainCard.anchorMin = Vector2.zero;
            mainCard.anchorMax = Vector2.one;
            mainCard.offsetMin = new Vector2(0, 0);
            mainCard.offsetMax = new Vector2(0, -44);

            // Header strip inside main card
            _shopHeaderTitle = CreateText("ShopTitle", mainCard, "Player Upgrades", 26, FontStyle.Bold, ColTextDark, TextAnchor.MiddleLeft);
            SetRect(_shopHeaderTitle.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -20), new Vector2(400, 38));

            // Header Gold Pill
            var hGold = CreateImage("HeaderGold", mainCard, _sprites.Pill, ColParchment, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-94, -22), new Vector2(190, 40));
            hGold.type = Image.Type.Sliced;
            var hCoin = CreateImage("Coin", hGold.transform, _sprites.Circle, ColGold, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(26, 26));
            var hCoinG = CreateText("G", hCoin.transform, "G", 14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(hCoinG.rectTransform);
            _shopGoldText = CreateText("Gold", hGold.transform, "0", 20, FontStyle.Bold, ColTextDark, TextAnchor.MiddleRight);
            SetRect(_shopGoldText.rectTransform, Vector2.zero, Vector2.one, new Vector2(44, 0), new Vector2(-58, 0));

            // Circular Close X button
            var closeImg = CreateImage("CloseBtn", mainCard, _sprites.Circle, ColParchment, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -22), new Vector2(40, 40));
            var closeBtn = closeImg.gameObject.AddComponent<Button>();
            closeBtn.onClick.AddListener(() => economy?.SetShopOpen(false));
            var closeTxt = CreateText("X", closeImg.transform, "X", 18, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            Stretch(closeTxt.rectTransform);

            // Left Circular Node Grid Area (up to 8 circular upgrade nodes)
            var gridBg = CreateImage("NodeGridInset", mainCard, _sprites.RoundedCard, ColParchment,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(28, 52), new Vector2(582, -130));
            gridBg.type = Image.Type.Sliced;
            gridBg.rectTransform.offsetMin = new Vector2(28, 54);
            gridBg.rectTransform.offsetMax = new Vector2(610, -76);

            _nodeWidgets = new NodeWidget[12];
            for (int i = 0; i < 12; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float x = 14f + col * 140f;
                float y = -24f - row * 156f;
                _nodeWidgets[i] = BuildCircularNodeWidget(gridBg.transform, i, new Vector2(x, y));
            }

            // Right Details Inspector Card (Quadrillion Carrots signature inspector!)
            var inspector = CreateImage("DetailsInspector", mainCard, _sprites.RoundedCard, ColParchment,
                new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            inspector.type = Image.Type.Sliced;
            inspector.rectTransform.offsetMin = new Vector2(-390, 54);
            inspector.rectTransform.offsetMax = new Vector2(-28, -76);

            _detailBadgeCircle = CreateImage("DetailBadge", inspector.transform, _sprites.Circle, ColTeal,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(80, 80));
            _detailBadgeText = CreateText("BadgeTxt", _detailBadgeCircle.transform, "PWR", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_detailBadgeText.rectTransform);

            _detailTitleText = CreateText("DetailTitle", inspector.transform, "Grip & Power", 23, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            _detailTitleText.rectTransform.anchorMin = new Vector2(0, 1);
            _detailTitleText.rectTransform.anchorMax = new Vector2(1, 1);
            _detailTitleText.rectTransform.offsetMin = new Vector2(16, -142);
            _detailTitleText.rectTransform.offsetMax = new Vector2(-16, -110);

            _detailSubText = CreateText("DetailSub", inspector.transform, "Level 0 / 20", 14, FontStyle.Bold, ColOrange, TextAnchor.MiddleCenter);
            _detailSubText.rectTransform.anchorMin = new Vector2(0, 1);
            _detailSubText.rectTransform.anchorMax = new Vector2(1, 1);
            _detailSubText.rectTransform.offsetMin = new Vector2(16, -166);
            _detailSubText.rectTransform.offsetMax = new Vector2(-16, -144);

            _detailDescText = CreateText("DetailBody", inspector.transform, "", 15, FontStyle.Normal, ColTextMuted, TextAnchor.UpperCenter);
            _detailDescText.rectTransform.anchorMin = new Vector2(0, 1);
            _detailDescText.rectTransform.anchorMax = new Vector2(1, 1);
            _detailDescText.rectTransform.offsetMin = new Vector2(22, -238);
            _detailDescText.rectTransform.offsetMax = new Vector2(-22, -172);

            // Stat comparison box
            var statBox = CreateImage("StatBox", inspector.transform, _sprites.RoundedCard, ColCream,
                new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            statBox.type = Image.Type.Sliced;
            statBox.rectTransform.offsetMin = new Vector2(20, -326);
            statBox.rectTransform.offsetMax = new Vector2(-20, -248);
            _detailStatBoxText = CreateText("StatTxt", statBox.transform, "", 15, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            SetRect(_detailStatBoxText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 6), new Vector2(-24, -12));

            // Cost Pill Row
            var costRow = CreateImage("CostRow", inspector.transform, _sprites.Pill, ColCream,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 92), new Vector2(210, 40));
            costRow.type = Image.Type.Sliced;
            _detailCostRow = costRow.gameObject;
            var cCoin = CreateImage("CostCoin", costRow.transform, _sprites.Circle, ColGold,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(24, 24));
            var cCoinG = CreateText("G", cCoin.transform, "G", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(cCoinG.rectTransform);
            _detailCostText = CreateText("CostVal", costRow.transform, "35 G", 19, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            SetRect(_detailCostText.rectTransform, Vector2.zero, Vector2.one, new Vector2(36, 0), new Vector2(-44, 0));

            // Big Purchase / Equip Action Button
            _detailActionBtnBg = CreateImage("ActionBtn", inspector.transform, _sprites.Pill, ColOrange,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(280, 54));
            _detailActionBtnBg.type = Image.Type.Sliced;
            _detailActionBtn = _detailActionBtnBg.gameObject.AddComponent<Button>();
            _detailActionBtn.onClick.AddListener(ExecuteSelectedAction);
            _detailActionBtnText = CreateText("BtnTxt", _detailActionBtnBg.transform, "Purchase", 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(_detailActionBtnText.rectTransform);

            // Bottom subtle hotkey hint footer
            var footer = CreateText("ShopFooter", mainCard, "[Q / E] Switch Tab   ·   [Click] Select   ·   [Space] Purchase   ·   [Tab / Esc] Back",
                13, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter);
            SetRect(footer.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(0, 26));

            _shopRoot.SetActive(false);
        }

        private NodeWidget BuildCircularNodeWidget(Transform parent, int idx, Vector2 pos)
        {
            var root = CreateRect($"UpgradeNode_{idx}", parent, new Vector2(0, 1), new Vector2(0, 1), pos, new Vector2(138, 142));

            // Selection Orange Halo Ring
            var selRing = CreateImage("SelectionHalo", root, _sprites.Circle, ColOrange, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(104, 104));

            // Track ring behind radial fill
            CreateImage("TrackRing", root, _sprites.ProgressRing, ColTrack, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(96, 96));

            // Radial 360 Progress Ring (signature Quadrillion Carrots circular level indicator!)
            var progRing = CreateImage("ProgressRing", root, _sprites.ProgressRing, ColTeal, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(96, 96));
            progRing.type = Image.Type.Filled;
            progRing.fillMethod = Image.FillMethod.Radial360;
            progRing.fillOrigin = (int)Image.Origin360.Top;
            progRing.fillClockwise = true;
            progRing.fillAmount = 0f;

            // Inner cream circle button
            var inner = CreateImage("InnerCircle", root, _sprites.Circle, ColCream, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -17), new Vector2(74, 74));
            var btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = inner;
            btn.onClick.AddListener(() =>
            {
                if (_selectedNode == idx) ExecuteSelectedAction();
                else _selectedNode = idx;
            });

            var centerTag = CreateText("Tag", inner.transform, "PWR", 20, FontStyle.Bold, ColTextDark, TextAnchor.MiddleCenter);
            Stretch(centerTag.rectTransform);

            // Bottom fraction pill (e.g., "2/12" or "MAX")
            var pill = CreateImage("CountPill", root, _sprites.Pill, ColDarkPill, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -86), new Vector2(68, 22));
            pill.type = Image.Type.Sliced;
            var pillTxt = CreateText("PillTxt", pill.transform, "0/12", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(pillTxt.rectTransform);

            // Label underneath
            var lbl = CreateText("Label", root, "Upgrade", 13, FontStyle.Bold, ColTextDark, TextAnchor.UpperCenter);
            SetRect(lbl.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 30));

            // Red affordable notification dot on top-right
            var dot = CreateImage("RedDot", root, _sprites.Circle, ColRedDot, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-18, -8), new Vector2(16, 16));
            dot.gameObject.SetActive(false);

            return new NodeWidget
            {
                Root = root.gameObject,
                Button = btn,
                SelectionRing = selRing,
                ProgressRing = progRing,
                InnerCircle = inner,
                CenterTag = centerTag,
                BottomPillText = pillTxt,
                LabelText = lbl,
                RedDot = dot.gameObject
            };
        }

        // =========================================================================
        // 4. UGUI FACTORY HELPERS
        // =========================================================================
        private RectTransform CreateCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color fill, bool withShadow)
        {
            var rt = CreateRect(name, parent, anchorMin, anchorMax, pos, size);
            if (withShadow)
            {
                var sh = CreateImage("Shadow", rt, _sprites.SoftShadow, ColShadow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                sh.rectTransform.offsetMin = new Vector2(-7f, -11f);
                sh.rectTransform.offsetMax = new Vector2(7f, 3f);
                sh.type = Image.Type.Sliced;
                sh.raycastTarget = false;
            }
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = _sprites.RoundedCard;
            img.type = Image.Type.Sliced;
            img.color = fill;

            var border = CreateImage("CardBorder", rt, _sprites.RoundedBorder, ColBorder, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            border.type = Image.Type.Sliced;
            border.raycastTarget = false;
            return rt;
        }

        private RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetRect(rt, anchorMin, anchorMax, pos, size);
            return rt;
        }

        private Image CreateImage(string name, Transform parent, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var rt = CreateRect(name, parent, anchorMin, anchorMax, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            return img;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = Mathf.Max(14, fontSize);
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (anchorMin == anchorMax)
            {
                rt.pivot = anchorMin;
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            else
            {
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = pos;
                rt.offsetMax = pos + size;
            }
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
