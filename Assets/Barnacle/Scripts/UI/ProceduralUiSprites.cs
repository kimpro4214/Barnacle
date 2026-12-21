using System.Collections.Generic;
using UnityEngine;

namespace Barnacle.UI
{
    /// <summary>
    /// Generates crisp, anti-aliased SDF procedural Sprites (9-sliced rounded cards, borders, pills,
    /// circles, radial progress rings, and soft drop shadows) for the Quadrillion Carrots-style UGUI.
    /// Owned per-instance and cleanly disposed in OnDestroy for zero memory leaks across Play Mode reloads.
    /// </summary>
    public sealed class ProceduralUiSpriteSet
    {
        public Sprite RoundedCard { get; }
        public Sprite RoundedBorder { get; }
        public Sprite Pill { get; }
        public Sprite Circle { get; }
        public Sprite ProgressRing { get; }
        public Sprite SoftShadow { get; }

        private readonly List<Object> _ownedAssets = new(16);

        public ProceduralUiSpriteSet()
        {
            RoundedCard = CreateRoundedRectSprite(64, 18f, 0f, false, "UI_RoundedCard");
            RoundedBorder = CreateRoundedRectSprite(64, 18f, 3.2f, true, "UI_RoundedBorder");
            Pill = CreateRoundedRectSprite(64, 30f, 0f, false, "UI_Pill");
            Circle = CreateCircleSprite(96, "UI_Circle");
            ProgressRing = CreateRingSprite(128, 0.37f, 0.485f, "UI_ProgressRing");
            SoftShadow = CreateShadowSprite(64, 18f, "UI_SoftShadow");
        }

        public void Dispose()
        {
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null) Object.Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }

        private Sprite CreateRoundedRectSprite(int size, float radius, float borderThickness, bool outlineOnly, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float innerHalf = half - radius - 1f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float dx = Mathf.Max(Mathf.Abs(px) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(py) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha;
                    if (!outlineOnly)
                    {
                        alpha = Mathf.Clamp01(0.5f - dist);
                    }
                    else
                    {
                        float outerA = Mathf.Clamp01(0.5f - dist);
                        float innerA = Mathf.Clamp01(0.5f - (dist + borderThickness));
                        alpha = Mathf.Clamp01(outerA - innerA);
                    }

                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            int b = Mathf.Clamp(Mathf.CeilToInt(radius + 2f), 4, size / 2 - 2);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sp.name = name;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateShadowSprite(int size, float radius, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float innerHalf = half - radius - 8f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float dx = Mathf.Max(Mathf.Abs(px) - innerHalf, 0f);
                    float dy = Mathf.Max(Mathf.Abs(py) - innerHalf, 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;

                    float alpha = Mathf.Clamp01(1f - Mathf.Max(0f, dist) / 7.5f);
                    alpha = alpha * alpha;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            int b = Mathf.Clamp(Mathf.CeilToInt(radius + 9f), 8, size / 2 - 2);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sp.name = name;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateCircleSprite(int size, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float r = half - 1.5f;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float dist = Mathf.Sqrt(px * px + py * py) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }

        private Sprite CreateRingSprite(int size, float innerRadiusNorm, float outerRadiusNorm, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = size * 0.5f;
            float rIn = innerRadiusNorm * size;
            float rOut = outerRadiusNorm * size;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float d = Mathf.Sqrt(px * px + py * py);
                    float aOut = Mathf.Clamp01(0.5f - (d - rOut));
                    float aIn = Mathf.Clamp01(0.5f - (rIn - d));
                    float alpha = Mathf.Min(aOut, aIn);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            _ownedAssets.Add(tex);
            _ownedAssets.Add(sp);
            return sp;
        }
    }
}
