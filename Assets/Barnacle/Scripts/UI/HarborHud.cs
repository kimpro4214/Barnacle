using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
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
        private Text _shopGoldText, _shopFooterText;

        private struct UpgradeRow
        {
            public RectTransform Root;
            public Text Icon, Title, Values, Cost, ActionText;
            public Button Action;
        }
        private readonly UpgradeRow[] _overviewRows = new UpgradeRow[HarborEconomyManager.MaxZones];
        private GameObject _overviewPanel, _equipmentPanel;
        private RawImage _equipmentPreview;
        private Text _equipmentName, _equipmentStatus, _equipLabel;
        private Button _equipButton;
        private readonly RawImage[] _gearThumbnails = new RawImage[8];
        private readonly Image[] _gearCards = new Image[8];
        private readonly Text[] _gearLabels = new Text[8];
        private readonly RenderTexture[] _gearImages = new RenderTexture[8];
        private readonly Text[] _gearStatLabels = new Text[WorkshopCatalog.StatCount];
        private readonly Text[] _gearStatValues = new Text[WorkshopCatalog.StatCount];
        private readonly Text[] _gearStatCosts = new Text[WorkshopCatalog.StatCount];
        private readonly Button[] _gearStatButtons = new Button[WorkshopCatalog.StatCount];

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
            foreach (var image in _gearImages) if (image != null) { image.Release(); Destroy(image); }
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
            if (_gameplayHudRoot != null) _gameplayHudRoot.SetActive(!cutscene && !shopOpen);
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
                if (_shopTab == 1) EventSystem.current?.SetSelectedGameObject(_gearCards[_selectedNode].gameObject);
                else FocusOverview();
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
                if(bayDirector!=null) prompt=bayDirector.SecretPrompt;
                if (prompt==null && bayDirector != null && bayDirector.CanSellEast) prompt = "Sell entire bag at this pier";
                if (prompt==null && sellHoppers != null && vitalsAndBag != null)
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
                if (prompt == null && bayDirector != null) prompt=bayDirector.SecretPrompt;
                if (prompt == null) prompt = DockLadderTrigger.CurrentPrompt;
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

            int zone = _shopTab == 3 && bayDirector != null ? bayDirector.FocusedBayIndex : economy.MaxUnlockedBayIndex;
            double progress = 0;
            if (_shopTab == 2 && barnacleField != null)
                for (int i = 0; i < HarborEconomyManager.MaxZones; i++) progress += barnacleField.GetBayStats(i).WeightedRemaining;
            else if (_shopTab == 3) progress = economy.GetZoneCrateItems(zone);
            var state = (_shopTab, _selectedNode, toolController != null ? toolController.CurrentTierIndex : -1,
                economy.CollectorIndex, zone, economy.Gold, progress);
            if (_shopState == state) return;
            bool tabChanged = _shopState.tab != _shopTab;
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
            _shopFooterText.text = _shopTab == 1 ? "[Q / E] Switch Tab   ·   Select equipment and stat   ·   [Tab / Esc] Back" :
                "[Q / E] Switch Tab   ·   Choose a row action   ·   [Tab / Esc] Back";

            for (int t = 0; t < 4; t++)
            {
                bool active = t == _shopTab;
                _tabBgs[t].color = active ? ColCream : ColTabInactive;
                _tabTexts[t].color = active ? ColTextDark : ColTextMuted;
                _tabRedDots[t].SetActive(tabDots[t]);
            }

            bool equipment = _shopTab == 1;
            _overviewPanel.SetActive(!equipment);
            _equipmentPanel.SetActive(equipment);
            if (equipment)
            {
                RefreshEquipmentPanel();
                if (tabChanged) EventSystem.current?.SetSelectedGameObject(_gearCards[_selectedNode].gameObject);
                return;
            }

            RefreshOverviewPanel();
            if (tabChanged) FocusOverview();
        }

        private void FocusOverview()
        {
            foreach (var row in _overviewRows)
                if (row.Root.gameObject.activeInHierarchy && row.Action.interactable)
                {
                    EventSystem.current?.SetSelectedGameObject(row.Action.gameObject);
                    return;
                }
            EventSystem.current?.SetSelectedGameObject(_tabBgs[_shopTab].gameObject);
        }

        private void RefreshOverviewPanel()
        {
            int count = GetActiveTabNodeCount();
            bool zones = _shopTab == 2;
            for (int i = 0; i < _overviewRows.Length; i++)
            {
                var row = _overviewRows[i];
                row.Root.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var height = zones ? 74f : 149f;
                row.Root.sizeDelta = new Vector2(964, height);
                row.Root.anchoredPosition = new Vector2(0, -i*(height+9));
                var iconRect = (RectTransform)row.Icon.transform.parent;
                iconRect.anchoredPosition = new Vector2(12, zones ? -9 : -39);
                iconRect.sizeDelta = new Vector2(64, zones ? 56 : 64);
                row.Title.fontSize = zones ? 19 : 24;
                row.Title.rectTransform.anchoredPosition = new Vector2(94, zones ? -5 : -23);
                row.Title.rectTransform.sizeDelta = new Vector2(590,34);
                row.Values.fontSize = zones ? 16 : 20;
                row.Values.rectTransform.anchoredPosition = new Vector2(94, zones ? -36 : -62);
                row.Cost.fontSize = zones ? 14 : 20;
                row.Cost.rectTransform.anchoredPosition = new Vector2(675, zones ? -3 : -22);
                ((RectTransform)row.Action.transform).anchoredPosition = new Vector2(730,zones ? -31 : -58);
                ((RectTransform)row.Action.transform).sizeDelta = new Vector2(210,zones ? 36 : 46);
                row.ActionText.fontSize = zones ? 17 : 20;
                if (_shopTab == 0)
                {
                    var cfg = economy.StatConfigs[i];
                    int level = economy.GetStatLevel(cfg.Type);
                    bool maxed = economy.IsStatMaxed(i);
                    double cost = economy.GetStatCost(i);
                    row.Icon.text = StatShortTags[i % StatShortTags.Length];
                    row.Title.text = $"{cfg.Name}  ·  Lv {level}/{cfg.MaxLevel}";
                    row.Values.text = GetStatDeltaSummary(cfg.Type, level, maxed);
                    SetRowAction(row, maxed ? "MAX LEVEL" : BigNumberFormatter.Format(cost) + " G" + (economy.Gold < cost ? " · Need gold" : ""),
                        maxed ? "MAX" : "Upgrade", !maxed && economy.Gold >= cost);
                }
                else if (zones)
                {
                    var st = barnacleField != null ? barnacleField.GetBayStats(i) : default;
                    bool unlocked = i <= economy.MaxUnlockedBayIndex;
                    bool cleared = st.IsCleared;
                    row.Icon.text = "Z" + (i+1);
                    row.Title.text = $"Zone {i+1}  ·  " + (bayDirector != null ? bayDirector.GetBayVesselName(i) : "Dry dock");
                    row.Values.text = unlocked ? $"{st.ClearedPercent:F1}% clean  ·  {BigNumberFormatter.Format(st.VisualRemaining)} remaining" :
                        $"Unlock by cleaning Zone {i} to 100%";
                    SetRowAction(row, unlocked ? economy.GetZoneMasteryReward(i) : "Locked",
                        cleared ? "Respawn" : unlocked ? "In progress" : "Locked", unlocked && cleared);
                }
                else
                {
                    int zone = bayDirector != null ? bayDirector.FocusedBayIndex : 0;
                    var role = (AutomationBotRole)i;
                    int owned = economy.GetBotCount(zone, role);
                    double cost = economy.GetBotCost(zone, role);
                    row.Icon.text = i == 0 ? "SCR" : i == 1 ? "COL" : "SEL";
                    row.Title.text = (i == 0 ? "Scraper Saw-Bot" : i == 1 ? "Collector Drone" : "Seller Hauler Truck") + $"  ·  {owned} deployed";
                    string purpose = i == 0 ? "Detaches shells from the hull" : i == 1 ? "Collects shells into the zone crate" : "Delivers the crate to market";
                    row.Values.text = $"{purpose}\nDeployed   {owned} → {owned+1}";
                    SetRowAction(row, BigNumberFormatter.Format(cost) + " G" + (economy.Gold < cost ? " · Need gold" : ""), "Deploy", zone <= economy.MaxUnlockedBayIndex && economy.Gold >= cost);
                }
            }
        }

        private void SetRowAction(UpgradeRow row, string cost, string action, bool enabled)
        {
            row.Cost.text = cost;
            row.Cost.color = enabled ? ColTextDark : ColTextMuted;
            row.ActionText.text = action;
            row.Action.interactable = enabled;
        }

        private string GetStatDeltaSummary(DiverStatType type, int level, bool maxed)
        {
            int nextLevel = maxed ? level : level+1;
            switch (type)
            {
                case DiverStatType.BagCapacity:
                    double nextBag = Math.Round(45.0*Math.Pow(1.48,nextLevel)*economy.ZoneBagBonus);
                    return $"Bag capacity   {BigNumberFormatter.Format(economy.MaxBagCapacity)} → {BigNumberFormatter.Format(nextBag)} shells";
                case DiverStatType.WorkBoots:
                    float nextSpeed = (1f+nextLevel*.09f)*economy.ZoneSpeedBonus*economy.DrinkPermanentSpeedBonus;
                    float nextJump = 1f+nextLevel*.05f;
                    return $"Walk speed   {economy.MoveSpeedMultiplier:F2}× → {nextSpeed:F2}×\nJump   {economy.JumpMultiplier:F2}× → {nextJump:F2}×";
                default:
                    float nextGold = (1f+nextLevel*.22f)*economy.ZoneGoldBonus*economy.FigurineGoldBonus;
                    return $"Sell value   {economy.GoldValueMultiplier:F2}× → {nextGold:F2}×";
            }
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
                else if (IsEquipped(_selectedNode)) return;
                else if (_selectedNode >= economy.ToolCount) economy.EquipCollector(_selectedNode);
                else toolController?.TryEquipTier(_selectedNode);
            }
            else if (_shopTab == 2)
            {
                if (_selectedNode <= economy.MaxUnlockedBayIndex && barnacleField != null && barnacleField.GetBayStats(_selectedNode).IsCleared)
                {
                    economy.SetShopOpen(false);
                    bayDirector?.TryRespawnClearedBay(_selectedNode);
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

            BuildOverviewPanel(mainCard);
            BuildEquipmentPanel(mainCard);

            // Bottom subtle hotkey hint footer
            var footer = _shopFooterText = CreateText("ShopFooter", mainCard, "[Q / E] Switch Tab   ·   [Click] Select   ·   [Space] Purchase   ·   [Tab / Esc] Back",
                13, FontStyle.Bold, ColTextMuted, TextAnchor.MiddleCenter);
            SetRect(footer.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(0, 26));

            _shopRoot.SetActive(false);
        }

        private void BuildEquipmentPanel(Transform parent)
        {
            Vector2 top = new(0, 1);
            var panel = CreateRect("Equipment", parent, Vector2.zero, Vector2.one, new Vector2(28, 54), new Vector2(-28, -76));
            panel.offsetMax = new Vector2(-28, -76);
            _equipmentPanel = panel.gameObject;
            var portrait = CreateImage("Portrait", panel, _sprites.RoundedCard, ColParchment, top, top, Vector2.zero, new Vector2(300, 365));
            portrait.type = Image.Type.Sliced;
            _equipmentPreview = CreateRect("Model", portrait.transform, top, top, new Vector2(12, -8), new Vector2(276, 236)).gameObject.AddComponent<RawImage>();
            _equipmentPreview.raycastTarget = false;
            _equipmentName = EquipmentText("Name", portrait.transform, 22, new Vector2(12, -245), new Vector2(276, 32));
            _equipmentStatus = EquipmentText("Status", portrait.transform, 15, new Vector2(12, -280), new Vector2(276, 28));
            _equipButton = EquipmentButton(portrait.transform, new Vector2(16, -315), new Vector2(268, 38), ExecuteSelectedAction, out _equipLabel);
            string[] icons = { "◆", "◉", "»", "↔" };
            for (int i = 0; i < WorkshopCatalog.StatCount; i++)
            {
                var stat = (WorkshopCatalog.GearStat)i;
                var row = CreateImage("Stat_" + stat, panel, _sprites.RoundedCard, ColParchment, top, top,
                    new Vector2(316, -i * 91), new Vector2(648, 82));
                row.type = Image.Type.Sliced;
                var icon = EquipmentText("Icon", row.transform, 26, new Vector2(8, -12), new Vector2(44, 56));
                icon.text = icons[i];
                icon.color = ColTeal;
                _gearStatLabels[i] = EquipmentText("Stat", row.transform, 18, new Vector2(62, -6), new Vector2(218, 34), TextAnchor.MiddleLeft);
                _gearStatValues[i] = EquipmentText("Comparison", row.transform, 17, new Vector2(62, -42), new Vector2(335, 32), TextAnchor.MiddleLeft);
                _gearStatCosts[i] = EquipmentText("Cost", row.transform, 16, new Vector2(400, -4), new Vector2(232, 28));
                _gearStatButtons[i] = EquipmentButton(row.transform, new Vector2(400, -35), new Vector2(232, 38),
                    () => economy.TryUpgradeGear(_selectedNode, stat), out _);
            }
            for (int i = 0; i < _gearCards.Length; i++)
            {
                int index = i;
                var card = CreateImage("Gear_" + i, panel, _sprites.RoundedCard, ColParchment, top, top,
                    new Vector2(i * 121, -380), new Vector2(115, 118));
                card.type = Image.Type.Sliced;
                var button = card.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => _selectedNode = index);
                _gearCards[i] = card;
                _gearThumbnails[i] = CreateRect("Model", card.transform, top, top, new Vector2(4, -4), new Vector2(107, 76)).gameObject.AddComponent<RawImage>();
                _gearThumbnails[i].raycastTarget = false;
                _gearLabels[i] = EquipmentText("Name", card.transform, 14, new Vector2(3, -81), new Vector2(109, 34));
            }
            _equipmentPanel.SetActive(false);
        }

        private Text EquipmentText(string name, Transform parent, int size, Vector2 pos, Vector2 dimensions,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var text = CreateText(name, parent, "", size, FontStyle.Bold, ColTextDark, alignment);
            SetRect(text.rectTransform, new Vector2(0, 1), new Vector2(0, 1), pos, dimensions);
            return text;
        }

        private Button EquipmentButton(Transform parent, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction click, out Text label)
        {
            var image = CreateImage("Action", parent, _sprites.RoundedCard, ColTeal, new Vector2(0, 1), new Vector2(0, 1), pos, size);
            image.type = Image.Type.Sliced;
            var button = image.gameObject.AddComponent<Button>();
            button.onClick.AddListener(click);
            label = CreateText("Label", image.transform, "Upgrade", 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            return button;
        }

        private void RefreshEquipmentPanel()
        {
            int idx = Mathf.Clamp(_selectedNode, 0, economy.GearCount - 1);
            _selectedNode = idx;
            var catalog = WorkshopCatalog.Current;
            var current = economy.Gear(idx);
            bool unlocked = economy.IsToolUnlocked(idx);
            bool equipped = IsEquipped(idx);
            for (int i = 0; i < _gearCards.Length; i++)
            {
                if (_gearImages[i] == null && toolController != null)
                    _gearImages[i] = CaptureEquipment(toolController.EquipmentModel(i));
                _gearThumbnails[i].texture = _gearImages[i];
                _gearLabels[i].text = catalog.gear[i].Tag + "\n" + (IsEquipped(i) ? "EQUIPPED" :
                    economy.IsToolUnlocked(i) ? "OWNED" : BigNumberFormatter.Format(economy.GetToolCost(i)) + " G");
                _gearCards[i].color = i == idx ? ColGold : ColParchment;
            }
            _equipmentPreview.texture = _gearImages[idx];
            _equipmentName.text = current.Name;
            _equipmentStatus.text = equipped ? "EQUIPPED" : unlocked ? "OWNED" : "LOCKED";
            if(idx>=economy.ToolCount && economy.RecoveredModules>0) _equipmentStatus.text += $" · +{economy.RecoveredModules*8}% cache reach";
            _equipLabel.text = equipped ? "Equipped" : unlocked ? "Equip" : "Buy  " + BigNumberFormatter.Format(current.Price) + " G";
            _equipButton.interactable = !equipped && (unlocked || economy.Gold >= current.Price);
            for (int j = 0; j < WorkshopCatalog.StatCount; j++)
            {
                var stat = (WorkshopCatalog.GearStat)j;
                var config = catalog.UpgradeFor(idx, stat);
                int level = economy.Rank(idx, stat);
                bool maxed = economy.IsGearStatMaxed(idx, stat);
                double cost = economy.WorkshopCost(idx, stat);
                string unit = catalog.StatUnit(idx, stat);
                string format = unit == "shells" ? "0" : "0.00";
                float value = current.Value(stat);
                float next = economy.Gear(idx, stat).Value(stat);
                _gearStatLabels[j].text = catalog.upgrades[idx].Name(stat) + (config.MaxLevel == 0 ? "  ·  One hit" : $"  {level}/{config.MaxLevel}");
                _gearStatValues[j].text = maxed || !unlocked ? $"{value.ToString(format)} {unit}" :
                    $"{value.ToString(format)}  →  {next.ToString(format)} {unit}";
                _gearStatCosts[j].text = !unlocked ? "Buy equipment first" : maxed ? "MAX LEVEL" :
                    $"{BigNumberFormatter.Format(cost)} G" + (economy.Gold < cost ? "  ·  Need gold" : "");
                _gearStatCosts[j].color = unlocked && !maxed && economy.Gold < cost ? ColRedDot : ColTextDark;
                _gearStatButtons[j].interactable = economy.CanUpgradeGear(idx, stat);
                _gearStatButtons[j].GetComponentInChildren<Text>().text = config.MaxLevel == 0 ? "FULL POWER" : maxed ? "MAX" : "Upgrade";
            }
        }

        private RenderTexture CaptureEquipment(Transform model)
        {
            if (model == null) return null;
            var stage = new GameObject("Equipment preview stage");
            stage.transform.position = new Vector3(0, -10000, 0);
            var camera = new GameObject("Equipment preview camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ColParchment;
            camera.orthographic = true;
            camera.cullingMask = 1 << 31;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 100;
            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var source = filter.GetComponent<MeshRenderer>();
                if (source == null || filter.sharedMesh == null) continue;
                var copy = new GameObject(filter.name) { layer = 31 };
                copy.transform.SetParent(stage.transform, false);
                var matrix = model.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                copy.transform.localPosition = matrix.GetColumn(3);
                copy.transform.localRotation = matrix.rotation;
                copy.transform.localScale = matrix.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            var texture = new RenderTexture(384, 320, 24) { name = "Workshop portrait" };
            float extent = Mathf.Max(.05f, bounds.extents.magnitude);
            Vector3 direction = new(1f, .8f, .65f);
            camera.transform.position = bounds.center + direction.normalized * (extent * 3 + 1);
            camera.transform.LookAt(bounds.center);
            camera.aspect = texture.width / (float)texture.height;
            Vector3 right = camera.transform.right, up = camera.transform.up;
            Vector3 half = bounds.extents;
            float horizontal = Mathf.Abs(right.x)*half.x + Mathf.Abs(right.y)*half.y + Mathf.Abs(right.z)*half.z;
            float vertical = Mathf.Abs(up.x)*half.x + Mathf.Abs(up.y)*half.y + Mathf.Abs(up.z)*half.z;
            camera.orthographicSize = Mathf.Max(vertical, horizontal / camera.aspect, .05f) * 1.12f;
            camera.farClipPlane = extent * 8 + 5;
            camera.targetTexture = texture;
            camera.Render();
            camera.targetTexture = null;
            stage.SetActive(false);
            Destroy(stage);
            Destroy(camera.gameObject);
            return texture;
        }

        private void BuildOverviewPanel(Transform parent)
        {
            Vector2 top = new(0,1);
            var panel = CreateRect("UpgradeRows", parent, Vector2.zero, Vector2.one, new Vector2(28,54), Vector2.zero);
            panel.offsetMax = new Vector2(-28,-76);
            _overviewPanel = panel.gameObject;
            for (int i = 0; i < _overviewRows.Length; i++)
            {
                int index = i;
                var card = CreateImage("UpgradeRow_"+i, panel, _sprites.RoundedCard, ColParchment,
                    top, top, new Vector2(0,-i*83), new Vector2(964,74));
                card.type = Image.Type.Sliced;
                var iconBg = CreateImage("Icon", card.transform, _sprites.RoundedCard, ColTeal,
                    top, top, new Vector2(12,-9), new Vector2(64,56));
                iconBg.type = Image.Type.Sliced;
                var icon = CreateText("Tag", iconBg.transform, "", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                Stretch(icon.rectTransform);
                var title = EquipmentText("Title", card.transform, 19, new Vector2(94,-5), new Vector2(590,28), TextAnchor.MiddleLeft);
                var values = EquipmentText("Values", card.transform, 16, new Vector2(94,-35), new Vector2(560,58), TextAnchor.UpperLeft);
                var cost = EquipmentText("Cost", card.transform, 15, new Vector2(675,-3), new Vector2(275,25));
                var action = EquipmentButton(card.transform, new Vector2(730,-31), new Vector2(210,36), () =>
                {
                    _selectedNode = index;
                    ExecuteSelectedAction();
                }, out var actionText);
                _overviewRows[i] = new UpgradeRow { Root = card.rectTransform, Icon = icon, Title = title,
                    Values = values, Cost = cost, Action = action, ActionText = actionText };
            }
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
