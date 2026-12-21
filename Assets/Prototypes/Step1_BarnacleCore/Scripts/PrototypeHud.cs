using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Harbor Cleaning Bay HUD, Cinemachine Cutscene Letterbox Overlay,
    /// Merchant NPC [E] Prompt, and Interactive Upgrade Shop Overlay.
    /// </summary>
    public class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private ScraperToolController scraperTool;
        [SerializeField] private BarnaclePopFeedback popFeedback;
        [SerializeField] private DiverVitalsAndBag vitalsAndBag;
        [SerializeField] private UpgradeShopManager shopManager;
        [SerializeField] private BargeSellZone dockSellZone;
        [SerializeField] private HarborShipDirector shipDirector;
        [SerializeField] private MerchantNpcInteractable merchantNpc;

        private struct FloatingGoldPopup
        {
            public string Text;
            public float Age;
            public float Duration;
        }

        private readonly List<FloatingGoldPopup> _goldPopups = new(8);

        private GUIStyle _headerStyle;
        private GUIStyle _subStyle;
        private GUIStyle _leftStyle;
        private GUIStyle _smallLeftStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _popupStyle;
        private GUIStyle _shopTitleStyle;
        private GUIStyle _cutsceneTitleStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _whiteTex;
        private float _smoothedFps = 60f;

        public void WireReferences(
            BarnacleField field,
            ScraperToolController tool,
            BarnaclePopFeedback feedback,
            DiverVitalsAndBag vitals = null,
            UpgradeShopManager shop = null,
            BargeSellZone sellZone = null,
            HarborShipDirector director = null,
            MerchantNpcInteractable merchant = null)
        {
            barnacleField = field;
            scraperTool = tool;
            popFeedback = feedback;
            vitalsAndBag = vitals;
            shopManager = shop;
            dockSellZone = sellZone;
            shipDirector = director;
            merchantNpc = merchant;
        }

        private void Awake()
        {
            _whiteTex = new Texture2D(1, 1);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }

        private void Start()
        {
            if (dockSellZone != null)
            {
                dockSellZone.OnGoldDeliveredBurst += HandleGoldDelivered;
            }
        }

        private void OnDestroy()
        {
            if (dockSellZone != null)
            {
                dockSellZone.OnGoldDeliveredBurst -= HandleGoldDelivered;
            }
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleGoldDelivered(double amount)
        {
            _goldPopups.Add(new FloatingGoldPopup
            {
                Text = $"+{UpgradeShopManager.FormatNumber(amount)} G",
                Age = 0f,
                Duration = 1.6f
            });
        }

        private void Update()
        {
            float instantFps = Time.unscaledDeltaTime > 0.0001f ? 1f / Time.unscaledDeltaTime : 60f;
            _smoothedFps = Mathf.Lerp(_smoothedFps, instantFps, 0.08f);

            for (int i = _goldPopups.Count - 1; i >= 0; i--)
            {
                FloatingGoldPopup p = _goldPopups[i];
                p.Age += Time.unscaledDeltaTime;
                if (p.Age >= p.Duration) _goldPopups.RemoveAt(i);
                else _goldPopups[i] = p;
            }
        }

        private void EnsureStyles()
        {
            if (_headerStyle != null) return;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _headerStyle.normal.textColor = Color.white;

            _subStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subStyle.normal.textColor = new Color(0.84f, 0.96f, 1f);

            _leftStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _leftStyle.normal.textColor = Color.white;

            _smallLeftStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _smallLeftStyle.normal.textColor = new Color(0.86f, 0.94f, 0.98f);

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleRight
            };
            _hintStyle.normal.textColor = new Color(0.88f, 0.95f, 0.98f, 0.94f);

            _popupStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _popupStyle.normal.textColor = new Color(1f, 0.90f, 0.30f);

            _shopTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _shopTitleStyle.normal.textColor = new Color(0.36f, 0.96f, 0.88f);

            _cutsceneTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _cutsceneTitleStyle.normal.textColor = new Color(1f, 0.92f, 0.42f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            float w = Screen.width;
            float h = Screen.height;

            if (shipDirector != null && shipDirector.IsCutsceneActive)
            {
                DrawCutsceneOverlay(w, h);
                return;
            }

            bool shopOpen = shopManager != null && shopManager.IsShopOpen;

            DrawTopCenter(w);
            DrawTopLeft();
#if UNITY_EDITOR || DEBUG
            DrawDevBadge(w);
#endif
            DrawBottomLeft(h);
            DrawBottomRight(w, h);
            DrawFloatingPopups(w, h);
            DrawBannersAndReturnBar(w, h);

            if (shopOpen)
            {
                DrawDockShopOverlay(w, h);
            }
            else
            {
                DrawCrosshair(w, h);
                DrawMerchantPrompt(w, h);

                if (Cursor.lockState != CursorLockMode.Locked)
                {
                    float promptW = 320f;
                    DrawBox(new Rect((w - promptW) * 0.5f, h * 0.66f, promptW, 38f), new Color(0f, 0f, 0f, 0.78f));
                    GUI.Label(new Rect((w - promptW) * 0.5f, h * 0.66f, promptW, 38f),
                        "Click Game View to Resume", _subStyle);
                }
            }
        }

        private void DrawCutsceneOverlay(float w, float h)
        {
            float barH = Mathf.Max(68f, h * 0.11f);
            DrawBox(new Rect(0f, 0f, w, barH), new Color(0.01f, 0.03f, 0.05f, 0.92f));
            DrawBox(new Rect(0f, h - barH, w, barH), new Color(0.01f, 0.03f, 0.05f, 0.92f));

            GUI.Label(new Rect(20f, 12f, w - 40f, barH - 24f), shipDirector.CutsceneHeadline ?? "", _cutsceneTitleStyle);
            GUI.Label(new Rect(20f, h - barH + 8f, w - 40f, 28f), shipDirector.CutsceneSubtitle ?? "", _subStyle);

            GUI.color = new Color(0.70f, 0.80f, 0.85f, 0.85f);
            GUI.Label(new Rect(20f, h - 30f, w - 40f, 22f), "[Space] Skip Cutscene", _subStyle);
            GUI.color = Color.white;
        }

        private void DrawTopCenter(float w)
        {
            if (barnacleField == null) return;

            float panelW = 470f;
            float panelX = (w - panelW) * 0.5f;
            DrawBox(new Rect(panelX, 14f, panelW, 92f), new Color(0.03f, 0.11f, 0.16f, 0.76f));

            string shipTitle = shipDirector != null
                ? $"CONTRACT #{shipDirector.CurrentContractNumber}: {shipDirector.CurrentShipName.ToUpper()}  ({barnacleField.ClearedPercent:F1}%)"
                : $"ZONE 1: OLD WOODEN PIER  ({barnacleField.ClearedPercent:F1}%)";

            GUI.Label(new Rect(panelX, 18f, panelW, 26f), shipTitle, _headerStyle);

            GUI.Label(new Rect(panelX, 44f, panelW, 20f),
                $"Hull Barnacles Left: {barnacleField.RemainingCount:N0} / {barnacleField.TotalCount:N0}", _subStyle);

            Rect barBg = new Rect(panelX + 20f, 68f, panelW - 40f, 10f);
            DrawBox(barBg, new Color(1f, 1f, 1f, 0.18f));
            float fill = Mathf.Clamp01(barnacleField.ClearedPercent / 100f);
            DrawBox(new Rect(barBg.x, barBg.y, barBg.width * fill, barBg.height), new Color(0.24f, 0.90f, 0.78f, 0.95f));

            if (dockSellZone != null)
            {
                string dockLine = dockSellZone.IsPlayerInZone
                    ? "AT DOCK SELL HOPPER  —  Auto-Selling & Refilling O2!"
                    : $"Harbor Dock Ramp & Sell Hopper: {dockSellZone.DistanceToPlayer:F0}m";
                GUI.color = dockSellZone.IsPlayerInZone ? new Color(0.45f, 1f, 0.72f) : new Color(0.75f, 0.92f, 1f);
                GUI.Label(new Rect(panelX, 82f, panelW, 20f), dockLine, _subStyle);
                GUI.color = Color.white;
            }
        }

        private void DrawTopLeft()
        {
            DrawBox(new Rect(18f, 14f, 235f, 92f), new Color(0.03f, 0.11f, 0.16f, 0.76f));
            double gold = shopManager != null ? shopManager.Gold : 0;
            int combo = popFeedback != null ? popFeedback.ComboCount : 0;

            GUI.color = new Color(1f, 0.88f, 0.34f);
            GUI.Label(new Rect(30f, 20f, 210f, 26f), $"GOLD: {UpgradeShopManager.FormatNumber(gold)} G", _leftStyle);
            GUI.color = combo > 0 ? new Color(0.42f, 1f, 0.82f) : new Color(0.75f, 0.85f, 0.9f);
            GUI.Label(new Rect(30f, 48f, 210f, 24f), combo > 0 ? $"COMBO: x{combo}" : "COMBO: -", _leftStyle);
            GUI.color = new Color(0.78f, 0.90f, 0.95f);
            GUI.Label(new Rect(30f, 74f, 210f, 22f), $"FPS: {Mathf.RoundToInt(_smoothedFps)}", _leftStyle);
            GUI.color = Color.white;
        }

#if UNITY_EDITOR || DEBUG
        private void DrawDevBadge(float w)
        {
            float bw = 270f;
            DrawBox(new Rect(w - bw - 18f, 14f, bw, 32f), new Color(0.16f, 0.08f, 0.22f, 0.78f));
            GUI.color = new Color(0.95f, 0.78f, 1f);
            GUI.Label(new Rect(w - bw - 18f, 14f, bw, 32f), "[DEV] F9: Clear Ship  |  F10: +1K G", _subStyle);
            GUI.color = Color.white;
        }
#endif

        private void DrawBottomLeft(float h)
        {
            if (vitalsAndBag == null) return;

            float panelW = 290f;
            float panelH = 104f;
            float x = 18f;
            float y = h - panelH - 18f;

            DrawBox(new Rect(x, y, panelW, panelH), new Color(0.03f, 0.11f, 0.16f, 0.78f));

            float o2 = vitalsAndBag.OxygenRatio;
            bool lowO2 = vitalsAndBag.IsLowOxygen;
            float o2Pulse = lowO2 ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8f))) : 1f;
            Color o2Color = lowO2
                ? new Color(1f, 0.28f, 0.25f, o2Pulse)
                : new Color(0.20f, 0.88f, 0.94f, 0.95f);

            GUI.color = lowO2 ? new Color(1f, 0.45f, 0.40f) : Color.white;
            GUI.Label(new Rect(x + 14f, y + 8f, panelW - 28f, 20f),
                $"OXYGEN   {vitalsAndBag.CurrentOxygen:F0} / {vitalsAndBag.MaxOxygen:F0}s", _smallLeftStyle);
            GUI.color = Color.white;

            DrawBox(new Rect(x + 14f, y + 30f, panelW - 28f, 14f), new Color(1f, 1f, 1f, 0.15f));
            DrawBox(new Rect(x + 14f, y + 30f, (panelW - 28f) * o2, 14f), o2Color);

            float bag = vitalsAndBag.BagRatio;
            bool nearFull = vitalsAndBag.IsBagNearFull;
            float bagPulse = nearFull ? (0.60f + 0.40f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f))) : 1f;
            Color bagColor = vitalsAndBag.IsBagFull
                ? new Color(1f, 0.38f, 0.15f, bagPulse)
                : new Color(1f, 0.64f, 0.18f, bagPulse);

            string pendingStr = vitalsAndBag.PendingGold > 0
                ? $"  (+{UpgradeShopManager.FormatNumber(vitalsAndBag.PendingGold)}G)"
                : "";
            GUI.color = vitalsAndBag.IsBagFull ? new Color(1f, 0.70f, 0.30f) : Color.white;
            GUI.Label(new Rect(x + 14f, y + 54f, panelW - 28f, 20f),
                $"BAG   {vitalsAndBag.BagCount} / {vitalsAndBag.MaxBagCapacity}{pendingStr}", _smallLeftStyle);
            GUI.color = Color.white;

            DrawBox(new Rect(x + 14f, y + 76f, panelW - 28f, 14f), new Color(1f, 1f, 1f, 0.15f));
            DrawBox(new Rect(x + 14f, y + 76f, (panelW - 28f) * bag, 14f), bagColor);
        }

        private void DrawBottomRight(float w, float h)
        {
            if (scraperTool == null) return;

            int count = Mathf.Clamp(scraperTool.TierCount, 1, 4);
            float slotW = 112f;
            float boxW = count * (slotW + 8f) + 16f;
            float boxH = 82f;
            float boxX = w - boxW - 18f;
            float boxY = h - boxH - 18f;
            DrawBox(new Rect(boxX, boxY, boxW, boxH), new Color(0.03f, 0.11f, 0.16f, 0.78f));

            for (int i = 0; i < count; i++)
            {
                bool unlocked = shopManager == null || shopManager.IsToolUnlocked(i);
                bool active = scraperTool.CurrentTierIndex == i;
                Rect r = new Rect(boxX + 12f + i * (slotW + 8f), boxY + 10f, slotW, 34f);

                Color bg = active
                    ? new Color(0.18f, 0.74f, 0.70f, 0.92f)
                    : (unlocked ? new Color(0.10f, 0.24f, 0.30f, 0.85f) : new Color(0.08f, 0.08f, 0.10f, 0.75f));
                DrawBox(r, bg);

                string label = scraperTool.GetShortSlotLabel(i);
                GUI.color = unlocked ? Color.white : new Color(0.55f, 0.58f, 0.62f);
                GUI.Label(r, unlocked ? label : $"{label} [Lock]", _subStyle);
                GUI.color = Color.white;
            }

            GUI.Label(new Rect(boxX, boxY + 50f, boxW - 12f, 24f),
                "Climb Dock Ramp to Refill O2 & Sell  |  [E] Merchant  |  LMB Hold: Scrape", _hintStyle);
        }

        private void DrawMerchantPrompt(float w, float h)
        {
            if (merchantNpc == null || !merchantNpc.IsPlayerInRange) return;

            float pw = 360f;
            float py = h * 0.58f;
            DrawBox(new Rect((w - pw) * 0.5f, py, pw, 42f), new Color(0.05f, 0.20f, 0.24f, 0.92f));
            GUI.color = new Color(1f, 0.92f, 0.42f);
            GUI.Label(new Rect((w - pw) * 0.5f, py, pw, 42f),
                $"[E] Talk to {merchantNpc.MerchantName} (Shop)", _subStyle);
            GUI.color = Color.white;
        }

        private void DrawCrosshair(float w, float h)
        {
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            bool aiming = scraperTool != null && scraperTool.AimingAtBarnacle;
            Color crossColor = aiming ? new Color(0.32f, 1f, 0.78f, 0.95f) : new Color(1f, 1f, 1f, 0.75f);
            float dotSize = aiming ? 8f : 5f;
            DrawBox(new Rect(cx - dotSize * 0.5f, cy - dotSize * 0.5f, dotSize, dotSize), crossColor);

            if (aiming && scraperTool != null)
            {
                float hpBarW = 46f;
                DrawBox(new Rect(cx - hpBarW * 0.5f, cy + 16f, hpBarW, 5f), new Color(0f, 0f, 0f, 0.55f));
                DrawBox(new Rect(cx - hpBarW * 0.5f, cy + 16f, hpBarW * scraperTool.AimedBarnacleHp01, 5f), new Color(1f, 0.82f, 0.25f, 0.95f));
            }
        }

        private void DrawFloatingPopups(float w, float h)
        {
            for (int i = 0; i < _goldPopups.Count; i++)
            {
                FloatingGoldPopup p = _goldPopups[i];
                float t = Mathf.Clamp01(p.Age / p.Duration);
                float yOffset = t * 65f;
                float alpha = 1f - t * t;

                GUI.color = new Color(1f, 0.92f, 0.30f, alpha);
                GUI.Label(new Rect(w * 0.5f - 140f, h * 0.42f - yOffset, 280f, 36f), p.Text, _popupStyle);
            }
            GUI.color = Color.white;
        }

        private void DrawBannersAndReturnBar(float w, float h)
        {
            if (vitalsAndBag == null) return;

            if (!string.IsNullOrEmpty(vitalsAndBag.ActiveBanner))
            {
                float bw = 520f;
                DrawBox(new Rect((w - bw) * 0.5f, 118f, bw, 34f), new Color(0.18f, 0.08f, 0.04f, 0.86f));
                GUI.color = new Color(1f, 0.88f, 0.42f);
                GUI.Label(new Rect((w - bw) * 0.5f, 118f, bw, 34f), vitalsAndBag.ActiveBanner, _subStyle);
                GUI.color = Color.white;
            }

            if (vitalsAndBag.ReturnHoldProgress > 0.01f)
            {
                float rw = 260f;
                float rx = (w - rw) * 0.5f;
                float ry = h * 0.58f;
                DrawBox(new Rect(rx, ry, rw, 44f), new Color(0.03f, 0.11f, 0.16f, 0.86f));
                GUI.Label(new Rect(rx, ry + 4f, rw, 20f), "Returning to Harbor Dock...", _subStyle);
                DrawBox(new Rect(rx + 14f, ry + 28f, rw - 28f, 8f), new Color(1f, 1f, 1f, 0.18f));
                DrawBox(new Rect(rx + 14f, ry + 28f, (rw - 28f) * vitalsAndBag.ReturnHoldProgress, 8f), new Color(0.32f, 0.96f, 0.82f));
            }
        }

        private void DrawDockShopOverlay(float w, float h)
        {
            if (shopManager == null) return;

            DrawBox(new Rect(0, 0, w, h), new Color(0.01f, 0.05f, 0.08f, 0.65f));

            float panelW = Mathf.Min(800f, w - 50f);
            float panelH = Mathf.Min(560f, h - 50f);
            float px = (w - panelW) * 0.5f;
            float py = (h - panelH) * 0.5f;

            DrawBox(new Rect(px, py, panelW, panelH), new Color(0.04f, 0.13f, 0.18f, 0.96f));
            DrawBox(new Rect(px, py, panelW, 56f), new Color(0.06f, 0.20f, 0.27f, 0.98f));

            GUI.Label(new Rect(px + 20f, py + 12f, 400f, 32f), "HARBOR DOCK SHACK — MERCHANT SHOP", _shopTitleStyle);

            GUI.color = new Color(1f, 0.88f, 0.34f);
            GUI.Label(new Rect(px + panelW - 290f, py + 14f, 180f, 28f),
                $"GOLD: {UpgradeShopManager.FormatNumber(shopManager.Gold)} G", _leftStyle);
            GUI.color = Color.white;

            if (GUI.Button(new Rect(px + panelW - 96f, py + 12f, 78f, 32f), "Close", _buttonStyle))
            {
                shopManager.SetShopOpen(false);
            }

            float colGap = 18f;
            float leftW = panelW * 0.55f;
            float rightW = panelW - leftW - colGap * 3f;
            float leftX = px + colGap;
            float rightX = leftX + leftW + colGap;
            float startY = py + 70f;

            GUI.color = new Color(0.75f, 0.95f, 1f);
            GUI.Label(new Rect(leftX, startY, leftW, 24f), "DIVER & GEAR UPGRADES", _leftStyle);
            GUI.color = Color.white;

            var configs = shopManager.StatConfigs;
            for (int i = 0; i < configs.Length; i++)
            {
                var cfg = configs[i];
                float rowY = startY + 32f + i * 76f;
                DrawBox(new Rect(leftX, rowY, leftW, 66f), new Color(0.07f, 0.18f, 0.24f, 0.92f));

                int lv = shopManager.GetStatLevel(cfg.Type);
                bool maxed = shopManager.IsStatMaxed(i);
                double cost = shopManager.GetStatCost(i);
                bool canAfford = !maxed && shopManager.Gold >= cost;

                GUI.Label(new Rect(leftX + 12f, rowY + 8f, leftW - 140f, 24f),
                    $"{cfg.DisplayName}  [Lv.{lv}/{cfg.MaxLevel}]", _leftStyle);
                GUI.color = new Color(0.68f, 0.92f, 0.86f);
                GUI.Label(new Rect(leftX + 12f, rowY + 35f, leftW - 140f, 20f), cfg.EffectSummary, _smallLeftStyle);
                GUI.color = Color.white;

                GUI.enabled = canAfford;
                string btnLabel = maxed ? "MAX" : $"{UpgradeShopManager.FormatNumber(cost)} G";
                if (GUI.Button(new Rect(leftX + leftW - 118f, rowY + 15f, 106f, 36f), btnLabel, _buttonStyle))
                {
                    shopManager.TryBuyStat(i);
                }
                GUI.enabled = true;
            }

            GUI.color = new Color(0.75f, 0.95f, 1f);
            GUI.Label(new Rect(rightX, startY, rightW, 24f), "CLEANING TOOLS", _leftStyle);
            GUI.color = Color.white;

            for (int t = 0; t < shopManager.ToolCount; t++)
            {
                float cardY = startY + 32f + t * 98f;
                bool unlocked = shopManager.IsToolUnlocked(t);
                bool equipped = scraperTool != null && scraperTool.CurrentTierIndex == t;
                double cost = shopManager.GetToolCost(t);

                DrawBox(new Rect(rightX, cardY, rightW, 90f),
                    equipped ? new Color(0.10f, 0.34f, 0.36f, 0.96f) : new Color(0.07f, 0.18f, 0.24f, 0.92f));

                string title = scraperTool != null ? scraperTool.GetTierName(t) : $"Tier {t}";
                GUI.Label(new Rect(rightX + 12f, cardY + 6f, rightW - 24f, 22f), title, _leftStyle);

                GUI.color = new Color(0.80f, 0.90f, 0.94f);
                GUI.Label(new Rect(rightX + 12f, cardY + 29f, rightW - 24f, 20f),
                    shopManager.GetToolDescription(t), _smallLeftStyle);
                GUI.color = Color.white;

                Rect btnRect = new Rect(rightX + 12f, cardY + 53f, rightW - 24f, 28f);
                if (unlocked)
                {
                    GUI.enabled = !equipped;
                    if (GUI.Button(btnRect, equipped ? "EQUIPPED" : "EQUIP", _buttonStyle))
                    {
                        if (scraperTool != null) scraperTool.TryEquipTier(t);
                    }
                    GUI.enabled = true;
                }
                else
                {
                    GUI.enabled = shopManager.Gold >= cost;
                    if (GUI.Button(btnRect, $"BUY  ({UpgradeShopManager.FormatNumber(cost)} G)", _buttonStyle))
                    {
                        shopManager.TryUnlockTool(t);
                    }
                    GUI.enabled = true;
                }
            }
        }

        private void DrawBox(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }
    }
}
