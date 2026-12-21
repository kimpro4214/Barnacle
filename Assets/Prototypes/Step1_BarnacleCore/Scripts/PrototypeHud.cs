using UnityEngine;

namespace Barnacle.Prototypes.Step1
{
    /// <summary>
    /// Minimal low-overhead prototype HUD for Step 1 feel testing.
    /// Displays Zone 1 barnacle counter, progress bar, gold, combo, FPS, crosshair, and tool tiers.
    /// </summary>
    public class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private BarnacleField barnacleField;
        [SerializeField] private ScraperToolController scraperTool;
        [SerializeField] private BarnaclePopFeedback popFeedback;

        private GUIStyle _headerStyle;
        private GUIStyle _subStyle;
        private GUIStyle _leftStyle;
        private GUIStyle _hintStyle;
        private Texture2D _whiteTex;
        private float _smoothedFps = 60f;

        public void WireReferences(BarnacleField field, ScraperToolController tool, BarnaclePopFeedback feedback)
        {
            barnacleField = field;
            scraperTool = tool;
            popFeedback = feedback;
        }

        private void Awake()
        {
            _whiteTex = new Texture2D(1, 1);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }

        private void Update()
        {
            float instantFps = Time.unscaledDeltaTime > 0.0001f ? 1f / Time.unscaledDeltaTime : 60f;
            _smoothedFps = Mathf.Lerp(_smoothedFps, instantFps, 0.08f);
        }

        private void EnsureStyles()
        {
            if (_headerStyle != null) return;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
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
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _leftStyle.normal.textColor = Color.white;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleRight
            };
            _hintStyle.normal.textColor = new Color(0.88f, 0.95f, 0.98f, 0.92f);
        }

        private void OnGUI()
        {
            EnsureStyles();

            float w = Screen.width;
            float h = Screen.height;

            // --- TOP CENTER: Zone 1 Barnacle Counter & Progress Bar ---
            if (barnacleField != null)
            {
                float panelW = 420f;
                float panelX = (w - panelW) * 0.5f;
                DrawBox(new Rect(panelX, 16f, panelW, 74f), new Color(0.03f, 0.11f, 0.16f, 0.72f));

                GUI.Label(new Rect(panelX, 20f, panelW, 28f),
                    $"ZONE 1: OLD WOODEN PIER  ({barnacleField.ClearedPercent:F1}%)", _headerStyle);

                GUI.Label(new Rect(panelX, 46f, panelW, 20f),
                    $"Barnacles Left: {barnacleField.RemainingCount:N0} / {barnacleField.TotalCount:N0}", _subStyle);

                Rect barBg = new Rect(panelX + 20f, 70f, panelW - 40f, 10f);
                DrawBox(barBg, new Color(1f, 1f, 1f, 0.18f));
                float fill = Mathf.Clamp01(barnacleField.ClearedPercent / 100f);
                DrawBox(new Rect(barBg.x, barBg.y, barBg.width * fill, barBg.height), new Color(0.24f, 0.90f, 0.78f, 0.95f));
            }

            // --- TOP LEFT: Gold, Combo & FPS ---
            DrawBox(new Rect(18f, 16f, 225f, 92f), new Color(0.03f, 0.11f, 0.16f, 0.72f));
            double gold = scraperTool != null ? scraperTool.TotalGold : 0;
            int combo = popFeedback != null ? popFeedback.ComboCount : 0;

            GUI.color = new Color(1f, 0.88f, 0.34f);
            GUI.Label(new Rect(30f, 22f, 200f, 26f), $"GOLD: {gold:N0} G", _leftStyle);
            GUI.color = combo > 0 ? new Color(0.42f, 1f, 0.82f) : new Color(0.75f, 0.85f, 0.9f);
            GUI.Label(new Rect(30f, 50f, 200f, 24f), combo > 0 ? $"COMBO: x{combo}" : "COMBO: -", _leftStyle);
            GUI.color = new Color(0.78f, 0.90f, 0.95f);
            GUI.Label(new Rect(30f, 76f, 200f, 22f), $"FPS: {Mathf.RoundToInt(_smoothedFps)}", _leftStyle);
            GUI.color = Color.white;

            // --- CENTER: Minimal Crosshair + Hit Ring ---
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

            // --- BOTTOM RIGHT: Active Tool & Controls ---
            if (scraperTool != null)
            {
                float boxW = 430f;
                float boxX = w - boxW - 18f;
                float boxY = h - 78f;
                DrawBox(new Rect(boxX, boxY, boxW, 62f), new Color(0.03f, 0.11f, 0.16f, 0.72f));

                GUI.color = new Color(0.45f, 0.95f, 1f);
                GUI.Label(new Rect(boxX, boxY + 6f, boxW - 14f, 24f),
                    $"[1/2/3] {scraperTool.CurrentToolName}", _hintStyle);
                GUI.color = Color.white;
                GUI.Label(new Rect(boxX, boxY + 32f, boxW - 14f, 24f),
                    "WASD/Space/Ctrl: Swim  |  LMB Hold: Scrape  |  Shift: Boost  |  R: Reset  |  ESC: Cursor", _hintStyle);
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                float promptW = 300f;
                DrawBox(new Rect((w - promptW) * 0.5f, h * 0.62f, promptW, 38f), new Color(0f, 0f, 0f, 0.75f));
                GUI.Label(new Rect((w - promptW) * 0.5f, h * 0.62f, promptW, 38f),
                    "Click Game View to Resume Swimming", _subStyle);
            }
        }

        private void DrawBox(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private void OnDestroy()
        {
            if (_whiteTex != null) Destroy(_whiteTex);
        }
    }
}
