using System.Collections.Generic;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Shared UI sprite loader supporting optional Resources sprites (AI portraits & star icons)
    /// with crisp procedural fallbacks so zero ASCII stars or blank squares ever appear.
    /// </summary>
    public static class ProceduralUiSprites
    {
        private static Sprite filledStar;
        private static Sprite emptyStar;
        private static readonly Dictionary<PassengerTrait, Sprite> portraitCache = new Dictionary<PassengerTrait, Sprite>();

        public static Sprite GetStarSprite(bool filled)
        {
            if (filled)
            {
                if (filledStar == null)
                {
                    filledStar = Resources.Load<Sprite>("UI/Star_Filled");
                    if (filledStar == null)
                    {
                        filledStar = BuildStarSprite(new Color(1f, 0.86f, 0.18f, 1f), new Color(0.75f, 0.50f, 0.06f, 1f));
                    }
                }
                return filledStar;
            }
            else
            {
                if (emptyStar == null)
                {
                    emptyStar = Resources.Load<Sprite>("UI/Star_Empty");
                    if (emptyStar == null)
                    {
                        emptyStar = BuildStarSprite(new Color(0.24f, 0.28f, 0.36f, 0.90f), new Color(0.14f, 0.17f, 0.22f, 0.95f));
                    }
                }
                return emptyStar;
            }
        }

        public static Sprite GetPortraitSprite(PassengerTrait trait)
        {
            if (portraitCache.TryGetValue(trait, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>($"UI/Portraits/Portrait_{trait}");
            if (loaded == null)
            {
                loaded = BuildPortraitBadgeSprite(trait);
            }
            portraitCache[trait] = loaded;
            return loaded;
        }

        private static Sprite BuildStarSprite(Color fill, Color border)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];
            float c = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    // 5-point star polar radius
                    float sector = Mathf.Repeat(ang, Mathf.PI * 2f / 5f) / (Mathf.PI * 2f / 5f);
                    float tri = Mathf.Abs(sector * 2f - 1f);
                    float starR = Mathf.Lerp(0.42f, 0.92f, tri);

                    if (r <= starR - 0.08f)
                        px[y * size + x] = fill;
                    else if (r <= starR)
                        px[y * size + x] = border;
                    else
                        px[y * size + x] = Color.clear;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite BuildPortraitBadgeSprite(PassengerTrait trait)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            Color bg;
            Color accent;
            Color hair;
            switch (trait)
            {
                case PassengerTrait.NervousGrandma:
                    bg = new Color(0.28f, 0.18f, 0.42f, 1f);
                    accent = new Color(0.84f, 0.66f, 1f, 1f);
                    hair = new Color(0.90f, 0.90f, 0.94f, 1f); // Silver bun
                    break;
                case PassengerTrait.ThrillVip:
                    bg = new Color(0.36f, 0.26f, 0.06f, 1f);
                    accent = new Color(1f, 0.86f, 0.20f, 1f);
                    hair = new Color(0.14f, 0.12f, 0.10f, 1f); // Slick dark hair + sunglasses
                    break;
                case PassengerTrait.GetawaySuspect:
                    bg = new Color(0.38f, 0.08f, 0.12f, 1f);
                    accent = new Color(1f, 0.26f, 0.30f, 1f);
                    hair = new Color(0.10f, 0.10f, 0.12f, 1f); // Ski mask / beanie
                    break;
                default:
                    bg = new Color(0.10f, 0.28f, 0.22f, 1f);
                    accent = new Color(0.28f, 0.96f, 0.52f, 1f);
                    hair = new Color(0.24f, 0.16f, 0.10f, 1f);
                    break;
            }

            Color skin = new Color(0.96f, 0.80f, 0.66f, 1f);
            Color[] px = new Color[size * size];
            float c = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.96f)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }
                    if (r > 0.86f)
                    {
                        px[y * size + x] = accent;
                        continue;
                    }

                    // Shoulders
                    bool shoulders = (dx * dx) / 0.42f + ((dy + 0.65f) * (dy + 0.65f)) / 0.32f <= 1f;
                    // Head
                    bool head = dx * dx + (dy - 0.12f) * (dy - 0.12f) <= 0.15f;
                    bool topHair = dx * dx + (dy - 0.28f) * (dy - 0.28f) <= 0.15f && dy > 0.14f;
                    bool shades = trait == PassengerTrait.ThrillVip && Mathf.Abs(dy - 0.14f) < 0.06f && Mathf.Abs(dx) < 0.26f;
                    bool mask = trait == PassengerTrait.GetawaySuspect && head && dy > -0.02f && Mathf.Abs(dy - 0.13f) > 0.055f;

                    if (shades) px[y * size + x] = new Color(0.08f, 0.08f, 0.12f, 1f);
                    else if (mask) px[y * size + x] = hair;
                    else if (topHair) px[y * size + x] = hair;
                    else if (head) px[y * size + x] = skin;
                    else if (shoulders) px[y * size + x] = accent * 0.85f;
                    else px[y * size + x] = bg;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
