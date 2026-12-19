using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Clean GTA-style 2D radar minimap showing the player taxi, active pickup/drop-off target,
    /// nearby civilian traffic blips, and police patrol car blips.
    /// </summary>
    public class MinimapController : MonoBehaviour
    {
        [Header("Radar Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private float radarRange = 28f;

        private Camera minimapCamera;
        private PassengerManager passengerManager;
        private RectTransform minimapDisplayRect;
        private RawImage minimapRawImage;
        private RectTransform playerDotRect;
        private RectTransform targetDotRect;
        private Image targetDotImage;

        private readonly List<RectTransform> trafficBlips = new List<RectTransform>();
        private readonly List<RectTransform> patrolBlips = new List<RectTransform>();
        private readonly List<Image> patrolBlipImages = new List<Image>();
        private TrafficCarAI[] cachedTraffic = System.Array.Empty<TrafficCarAI>();
        private PatrolCarAI[] cachedPatrols = System.Array.Empty<PatrolCarAI>();
        private float nextCacheRefreshTime;
        private Texture2D radarBgTex;
        private Texture2D roadMapTex;
        private Rect worldMapBounds;
        private bool hasBakedRoadMap;
        private Texture2D radarOverlayTex;
        private Sprite radarOverlaySprite;
        private Texture2D arrowTex;
        private Sprite arrowSprite;

        private void Awake()
        {
            minimapCamera = GetComponent<Camera>();
            if (minimapCamera != null)
            {
                // Disable noisy live camera render in favor of crisp GTA-style radar overlay.
                minimapCamera.enabled = false;
            }
        }

        private void Start()
        {
            ResolvePlayer();
            passengerManager = UnityCompat.FindFirst<PassengerManager>();
            SetupGtaRadar();
        }

        private void ResolvePlayer()
        {
            if (playerTransform != null) return;

            TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
            if (taxi != null)
            {
                playerTransform = taxi.transform;
                return;
            }

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void SetupGtaRadar()
        {
            if (minimapDisplayRect != null) return;

            GameObject displayObj = GameObject.Find("MinimapDisplay");
            if (displayObj == null) return;

            minimapDisplayRect = displayObj.GetComponent<RectTransform>();
            if (minimapDisplayRect == null) return;

            // Replace RawImage texture with baked road silhouette (or fallback radar grid)
            minimapRawImage = displayObj.GetComponent<RawImage>();
            hasBakedRoadMap = TryBakeRoadMapTexture(out roadMapTex, out worldMapBounds);
            if (minimapRawImage != null)
            {
                if (hasBakedRoadMap && roadMapTex != null)
                {
                    minimapRawImage.texture = roadMapTex;
                }
                else
                {
                    radarBgTex = BuildRadarBackgroundTexture();
                    minimapRawImage.texture = radarBgTex;
                }
                minimapRawImage.color = Color.white;
            }

            // Static subtle radar ring overlay on top of scrolling road map
            if (hasBakedRoadMap && minimapDisplayRect.Find("RadarRingOverlay") == null)
            {
                GameObject ovObj = new GameObject("RadarRingOverlay", typeof(RectTransform), typeof(Image));
                ovObj.transform.SetParent(minimapDisplayRect, false);
                RectTransform ovRt = ovObj.GetComponent<RectTransform>();
                ovRt.anchorMin = Vector2.zero;
                ovRt.anchorMax = Vector2.one;
                ovRt.offsetMin = Vector2.zero;
                ovRt.offsetMax = Vector2.zero;
                radarOverlaySprite = BuildRadarRingOverlaySprite();
                Image ovImg = ovObj.GetComponent<Image>();
                ovImg.sprite = radarOverlaySprite;
                ovImg.raycastTarget = false;
            }

            arrowSprite = BuildPlayerArrowSprite();
            playerDotRect = CreateBlip("PlayerRadarArrow", new Color(1f, 0.88f, 0.14f, 1f), new Vector2(18f, 18f), arrowSprite);
            targetDotRect = CreateBlip("TargetRadarDot", new Color(0.18f, 0.98f, 0.45f, 1f), new Vector2(16f, 16f), null);
            targetDotImage = targetDotRect.GetComponent<Image>();
            targetDotRect.gameObject.SetActive(false);

            for (int i = 0; i < 10; i++)
            {
                RectTransform tBlip = CreateBlip($"TrafficBlip_{i}", new Color(0.88f, 0.92f, 0.98f, 0.85f), new Vector2(8f, 8f), null);
                tBlip.gameObject.SetActive(false);
                trafficBlips.Add(tBlip);
            }

            for (int i = 0; i < 4; i++)
            {
                RectTransform pBlip = CreateBlip($"PatrolBlip_{i}", new Color(1f, 0.22f, 0.25f, 0.95f), new Vector2(11f, 11f), null);
                pBlip.gameObject.SetActive(false);
                patrolBlips.Add(pBlip);
                patrolBlipImages.Add(pBlip.GetComponent<Image>());
            }
            RefreshVehicleCaches();
        }

        private RectTransform CreateBlip(string blipName, Color color, Vector2 size, Sprite sprite)
        {
            Transform existing = minimapDisplayRect.Find(blipName);
            GameObject obj = existing != null
                ? existing.gameObject
                : new GameObject(blipName, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(minimapDisplayRect, false);

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            Image img = obj.GetComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            return rt;
        }

        private void RefreshVehicleCaches()
        {
            cachedTraffic = UnityCompat.FindAll<TrafficCarAI>();
            cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            nextCacheRefreshTime = Time.time + 2f;
        }

        private void LateUpdate()
        {
            if (playerTransform == null) ResolvePlayer();
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();
            if (minimapDisplayRect == null) SetupGtaRadar();
            if (playerTransform == null || minimapDisplayRect == null) return;

            if (Time.time >= nextCacheRefreshTime) RefreshVehicleCaches();

            float halfW = minimapDisplayRect.rect.width * 0.5f - 10f;
            float halfH = minimapDisplayRect.rect.height * 0.5f - 10f;
            Vector2 playerPos = playerTransform.position;

            if (hasBakedRoadMap && minimapRawImage != null && worldMapBounds.width > 1f && worldMapBounds.height > 1f)
            {
                float span = radarRange * 2f;
                float uSize = span / worldMapBounds.width;
                float vSize = span / worldMapBounds.height;
                float uCenter = (playerPos.x - worldMapBounds.xMin) / worldMapBounds.width;
                float vCenter = (playerPos.y - worldMapBounds.yMin) / worldMapBounds.height;
                minimapRawImage.uvRect = new Rect(uCenter - uSize * 0.5f, vCenter - vSize * 0.5f, uSize, vSize);
            }

            if (playerDotRect != null)
            {
                playerDotRect.anchoredPosition = Vector2.zero;
                playerDotRect.localRotation = Quaternion.Euler(0f, 0f, playerTransform.eulerAngles.z);
            }

            // Active Pickup / Drop-Off Beacon
            if (targetDotRect != null)
            {
                if (passengerManager != null && passengerManager.ActiveTarget != null)
                {
                    targetDotRect.gameObject.SetActive(true);
                    Vector2 delta = (Vector2)passengerManager.ActiveTarget.position - playerPos;
                    Vector2 norm = new Vector2(delta.x / radarRange, delta.y / radarRange);
                    norm = Vector2.ClampMagnitude(norm, 1f);
                    targetDotRect.anchoredPosition = new Vector2(norm.x * halfW, norm.y * halfH);

                    float pulse = 1f + 0.22f * Mathf.Sin(Time.time * 7f);
                    targetDotRect.localScale = Vector3.one * pulse;
                    if (targetDotImage != null)
                    {
                        targetDotImage.color = passengerManager.HasPassenger
                            ? new Color(0.18f, 0.90f, 1f, 1f)
                            : new Color(0.22f, 0.98f, 0.45f, 1f);
                    }
                }
                else
                {
                    targetDotRect.gameObject.SetActive(false);
                }
            }

            // Traffic blips (cached to avoid per-frame FindObjectsOfType)
            for (int i = 0; i < trafficBlips.Count; i++)
            {
                if (i < cachedTraffic.Length && cachedTraffic[i] != null)
                {
                    Vector2 delta = (Vector2)cachedTraffic[i].transform.position - playerPos;
                    if (delta.sqrMagnitude <= radarRange * radarRange)
                    {
                        trafficBlips[i].gameObject.SetActive(true);
                        Vector2 norm = new Vector2(delta.x / radarRange, delta.y / radarRange);
                        trafficBlips[i].anchoredPosition = new Vector2(norm.x * halfW, norm.y * halfH);
                        continue;
                    }
                }
                trafficBlips[i].gameObject.SetActive(false);
            }

            // Patrol blips (flashing red/blue, cached)
            float patrolMaxSqr = (radarRange * 1.2f) * (radarRange * 1.2f);
            bool redPhase = Mathf.Sin(Time.time * 10f) >= 0f;
            for (int i = 0; i < patrolBlips.Count; i++)
            {
                if (i < cachedPatrols.Length && cachedPatrols[i] != null)
                {
                    Vector2 delta = (Vector2)cachedPatrols[i].transform.position - playerPos;
                    if (delta.sqrMagnitude <= patrolMaxSqr)
                    {
                        patrolBlips[i].gameObject.SetActive(true);
                        Vector2 norm = Vector2.ClampMagnitude(new Vector2(delta.x / radarRange, delta.y / radarRange), 1f);
                        patrolBlips[i].anchoredPosition = new Vector2(norm.x * halfW, norm.y * halfH);
                        if (i < patrolBlipImages.Count && patrolBlipImages[i] != null)
                        {
                            patrolBlipImages[i].color = redPhase
                                ? new Color(1f, 0.2f, 0.2f, 1f)
                                : new Color(0.2f, 0.55f, 1f, 1f);
                        }
                        continue;
                    }
                }
                patrolBlips[i].gameObject.SetActive(false);
            }
        }

        private bool TryBakeRoadMapTexture(out Texture2D tex, out Rect bounds)
        {
            tex = null;
            bounds = default;

            Tilemap[] tilemaps = UnityCompat.FindAll<Tilemap>();
            if (tilemaps == null || tilemaps.Length == 0) return false;

            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            bool foundAny = false;

            for (int i = 0; i < tilemaps.Length; i++)
            {
                Tilemap tm = tilemaps[i];
                if (tm == null) continue;
                BoundsInt cb = tm.cellBounds;
                if (cb.size.x <= 0 || cb.size.y <= 0) continue;

                Vector3 wMin = tm.CellToWorld(cb.min);
                Vector3 wMax = tm.CellToWorld(cb.max);
                minX = Mathf.Min(minX, wMin.x, wMax.x);
                minY = Mathf.Min(minY, wMin.y, wMax.y);
                maxX = Mathf.Max(maxX, wMin.x, wMax.x);
                maxY = Mathf.Max(maxY, wMin.y, wMax.y);
                foundAny = true;
            }

            if (!foundAny || (maxX - minX) < 4f || (maxY - minY) < 4f) return false;

            const int size = 128;
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color bgCol = new Color(0.07f, 0.10f, 0.15f, 0.96f);
            Color roadCol = new Color(0.28f, 0.42f, 0.56f, 0.96f);
            Color laneCol = new Color(0.42f, 0.56f, 0.70f, 0.96f);
            Color buildingCol = new Color(0.13f, 0.17f, 0.24f, 0.96f);
            Color waterCol = new Color(0.12f, 0.30f, 0.48f, 0.96f);
            Color[] pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bgCol;

            bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);

            // Classify tilemaps by name for clean radar contrast
            for (int i = 0; i < tilemaps.Length; i++)
            {
                Tilemap tm = tilemaps[i];
                if (tm == null) continue;
                string lowerName = tm.gameObject.name.ToLowerInvariant();
                bool isBuildingLayer = lowerName.Contains("building") || lowerName.Contains("wall");

                BoundsInt cb = tm.cellBounds;
                foreach (Vector3Int cell in cb.allPositionsWithin)
                {
                    TileBase tile = tm.GetTile(cell);
                    if (tile == null) continue;

                    string tName = tile.name.ToLowerInvariant();
                    Color drawCol = bgCol;
                    bool shouldDraw = false;

                    if (isBuildingLayer || tName.Contains("roof") || tName.Contains("house") || tName.Contains("building") || tName.Contains("brick") || tName.Contains("mall") || tName.Contains("park_lot") || tName.Contains("warehouse") || tName.Contains("helipad"))
                    {
                        drawCol = buildingCol;
                        shouldDraw = true;
                    }
                    else if (tName.Contains("canal") || tName.Contains("water") || tName.Contains("pond"))
                    {
                        drawCol = waterCol;
                        shouldDraw = true;
                    }
                    else if (tName.Contains("crosswalk") || tName.Contains("lane") || tName.Contains("line") || tName.Contains("bridge"))
                    {
                        drawCol = laneCol;
                        shouldDraw = true;
                    }
                    else if (tName.Contains("road") || tName.Contains("asphalt") || tName.Contains("street") || tName.Contains("avenue") || tName.Contains("roundabout"))
                    {
                        drawCol = roadCol;
                        shouldDraw = true;
                    }

                    if (!shouldDraw) continue;

                    Vector3 cMin = tm.CellToWorld(cell);
                    Vector3 cMax = tm.CellToWorld(cell + new Vector3Int(1, 1, 0));
                    int px0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(cMin.x, cMax.x) - minX) / (maxX - minX)) * size), 0, size - 1);
                    int px1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(cMin.x, cMax.x) - minX) / (maxX - minX)) * size), 0, size - 1);
                    int py0 = Mathf.Clamp(Mathf.FloorToInt(((Mathf.Min(cMin.y, cMax.y) - minY) / (maxY - minY)) * size), 0, size - 1);
                    int py1 = Mathf.Clamp(Mathf.CeilToInt(((Mathf.Max(cMin.y, cMax.y) - minY) / (maxY - minY)) * size), 0, size - 1);

                    for (int y = py0; y <= py1; y++)
                    {
                        int row = y * size;
                        for (int x = px0; x <= px1; x++)
                        {
                            pixels[row + x] = drawCol;
                        }
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return true;
        }

        private Sprite BuildRadarRingOverlaySprite()
        {
            const int size = 128;
            radarOverlayTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            Color ringCol = new Color(0.45f, 0.72f, 0.92f, 0.40f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - 63.5f) / 64f;
                    float dy = (y - 63.5f) / 64f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = (Mathf.Abs(r - 0.45f) < 0.016f || Mathf.Abs(r - 0.88f) < 0.018f)
                        ? ringCol
                        : Color.clear;
                }
            }
            radarOverlayTex.SetPixels(px);
            radarOverlayTex.Apply();
            return Sprite.Create(radarOverlayTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private Texture2D BuildRadarBackgroundTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color bg = new Color(0.08f, 0.12f, 0.18f, 0.96f);
            Color gridCol = new Color(0.18f, 0.28f, 0.40f, 0.75f);
            Color ringCol = new Color(0.28f, 0.46f, 0.64f, 0.65f);

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = bg;
                    if (x % 32 == 0 || y % 32 == 0) c = gridCol;
                    float dx = (x - 63.5f) / 64f;
                    float dy = (y - 63.5f) / 64f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(r - 0.45f) < 0.02f || Mathf.Abs(r - 0.88f) < 0.02f) c = ringCol;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private Sprite BuildPlayerArrowSprite()
        {
            const int size = 32;
            arrowTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                float halfW = (1f - ny) * 0.42f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f);
                    px[y * size + x] = nx <= halfW && ny >= 0.1f ? Color.white : Color.clear;
                }
            }
            arrowTex.SetPixels(px);
            arrowTex.Apply();
            return Sprite.Create(arrowTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        private void OnDestroy()
        {
            if (radarBgTex != null) Destroy(radarBgTex);
            if (roadMapTex != null) Destroy(roadMapTex);
            if (radarOverlaySprite != null) Destroy(radarOverlaySprite);
            if (radarOverlayTex != null) Destroy(radarOverlayTex);
            if (arrowSprite != null) Destroy(arrowSprite);
            if (arrowTex != null) Destroy(arrowTex);
        }
    }
}
