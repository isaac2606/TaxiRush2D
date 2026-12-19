using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace TaxiRush2D
{
    /// <summary>
    /// Adds per-level time-of-day color wash (Morning / Sunset / Night), streetlamp glow pools,
    /// unified building & vehicle drop shadows, and cleans up legacy high-order night overlays.
    /// </summary>
    public class LevelAtmosphere : MonoBehaviour
    {
        private Camera mainCam;
        private Transform tintQuadTransform;
        private SpriteRenderer tintQuadRenderer;
        private Texture2D whiteTex;
        private Sprite whiteSprite;
        private Texture2D lampGlowTex;
        private Sprite lampGlowSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            if (UnityCompat.FindFirst<GameManager>() == null) return;
            if (UnityCompat.FindFirst<LevelAtmosphere>() != null) return;

            GameObject go = new GameObject("LevelAtmosphere");
            go.AddComponent<LevelAtmosphere>();
        }

        private void Start()
        {
            mainCam = Camera.main;
            string sceneName = SceneManager.GetActiveScene().name;
            bool isNight = sceneName.Contains("Level3") || sceneName.Contains("Night");
            bool isSunset = sceneName.Contains("Level2") || sceneName.Contains("Downtown");

            CleanupLegacyNightOverlayAndSceneLamps(isNight || isSunset);
            CreateAtmosphereTintQuad(isNight, isSunset);
            if (isNight || isSunset)
            {
                SpawnRoadStreetlampPools(isNight);
            }
            AttachDropShadows();
            SetupGasStationPitStop();
        }

        private void SetupGasStationPitStop()
        {
            GameObject gas = GameObject.Find("NE_GasStation");
            if (gas == null) return;

            // Place the drive-through pit stop pad south of NE_GasStation on the accessible road edge,
            // outside the building's solid collider bounds.
            Vector3 padPos = gas.transform.position + new Vector3(0f, -3.6f, 0f);
            Collider2D gasCol = gas.GetComponent<Collider2D>();
            if (gasCol != null)
            {
                padPos = new Vector3(gasCol.bounds.center.x, gasCol.bounds.min.y - 1.8f, 0f);
            }

            GameObject padObj = new GameObject("GasStationPitStop");
            padObj.transform.position = padPos;

            BoxCollider2D trig = padObj.AddComponent<BoxCollider2D>();
            trig.isTrigger = true;
            trig.size = new Vector2(4.2f, 2.6f);

            SpriteRenderer sr = padObj.AddComponent<SpriteRenderer>();
            sr.sprite = BuildPitStopPadSprite();
            sr.color = new Color(0.18f, 0.96f, 0.48f, 0.88f);
            sr.sortingOrder = 5;

            GameObject lblObj = new GameObject("PitStopLabel");
            lblObj.transform.SetParent(padObj.transform, false);
            lblObj.transform.localPosition = Vector3.zero;
            TMPro.TextMeshPro tmp = lblObj.AddComponent<TMPro.TextMeshPro>();
            tmp.text = "PIT STOP\n-$25";
            tmp.fontSize = 3.2f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.90f, 1f, 0.94f, 0.95f);
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(10, 14, 22, 230);
            tmp.enableWordWrapping = false;
            tmp.sortingOrder = 5;

            padObj.AddComponent<GasStationPitStopTrigger>().Init(sr, tmp);
        }

        private Sprite BuildPitStopPadSprite()
        {
            const int w = 96;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 4 || x >= w - 4 || y < 4 || y >= h - 4;
                    bool corner = ((x < 16 || x >= w - 16) && (y < 6 || y >= h - 6)) ||
                                  ((y < 16 || y >= h - 16) && (x < 6 || x >= w - 6));
                    Color c = border || corner
                        ? Color.white
                        : new Color(1f, 1f, 1f, 0.18f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 24f);
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam != null && tintQuadTransform != null)
            {
                float h = mainCam.orthographicSize * 2.4f;
                float w = h * Mathf.Max(1.2f, mainCam.aspect) * 1.15f;
                tintQuadTransform.localScale = new Vector3(w, h, 1f);
            }
        }

        private void CleanupLegacyNightOverlayAndSceneLamps(bool elevateLamps)
        {
            // Disable Level3_Night's legacy NightOverlay (Order=50) so headlights, sirens & WorldPopups shine above the night wash
            GameObject legacyOverlay = GameObject.Find("NightOverlay");
            if (legacyOverlay != null)
            {
                legacyOverlay.SetActive(false);
            }

            if (!elevateLamps) return;

            // Bump existing scene StreetLamp glow SpriteRenderers (Order=3) above the atmosphere tint (Order=3)
            SpriteRenderer[] allRenderers = UnityCompat.FindAll<SpriteRenderer>();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                SpriteRenderer sr = allRenderers[i];
                if (sr == null) continue;
                if (sr.gameObject.name.Contains("StreetLamp"))
                {
                    sr.sortingOrder = 8;
                }
            }
        }

        private void CreateAtmosphereTintQuad(bool isNight, bool isSunset)
        {
            if (mainCam == null) return;

            whiteTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            whiteTex.SetPixels(px);
            whiteTex.Apply();
            whiteSprite = Sprite.Create(whiteTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

            GameObject quad = new GameObject("AtmosphereTintQuad");
            quad.transform.SetParent(mainCam.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 5f);
            tintQuadTransform = quad.transform;

            tintQuadRenderer = quad.AddComponent<SpriteRenderer>();
            tintQuadRenderer.sprite = whiteSprite;
            // Phase 0 verified: above Buildings(0) & Trees(2), below Vehicle Shadows(4), Pickups(5), Vehicles(6/7), Lamps/Headlights(8), Popups(30)
            tintQuadRenderer.sortingOrder = 3;

            if (isNight)
            {
                tintQuadRenderer.color = new Color(0.04f, 0.07f, 0.20f, 0.48f);
            }
            else if (isSunset)
            {
                tintQuadRenderer.color = new Color(1f, 0.56f, 0.26f, 0.15f);
            }
            else
            {
                tintQuadRenderer.color = new Color(1f, 0.88f, 0.58f, 0.12f);
            }
        }

        private void SpawnRoadStreetlampPools(bool isNight)
        {
            lampGlowSprite = BuildRadialGlowSprite();
            GameObject container = new GameObject("RuntimeStreetlampGlows");

            List<Vector3> placed = new List<Vector3>();
            float minSpacing = isNight ? 7.5f : 11.0f;
            float minSpacingSqr = minSpacing * minSpacing;
            int maxLamps = isNight ? 36 : 16;

            Color glowColor = isNight
                ? new Color(1f, 0.86f, 0.48f, 0.46f)
                : new Color(1f, 0.78f, 0.42f, 0.24f);
            float lampScale = isNight ? 5.2f : 4.0f;

            Tilemap[] tilemaps = UnityCompat.FindAll<Tilemap>();
            for (int t = 0; t < tilemaps.Length && placed.Count < maxLamps; t++)
            {
                Tilemap tm = tilemaps[t];
                if (tm == null) continue;
                string lower = tm.gameObject.name.ToLowerInvariant();
                if (!lower.Contains("marking") && !lower.Contains("road")) continue;

                BoundsInt cb = tm.cellBounds;
                foreach (Vector3Int cell in cb.allPositionsWithin)
                {
                    if (placed.Count >= maxLamps) break;
                    TileBase tile = tm.GetTile(cell);
                    if (tile == null) continue;

                    string tn = tile.name.ToLowerInvariant();
                    if (!tn.Contains("line") && !tn.Contains("crosswalk") && !tn.Contains("road")) continue;

                    Vector3 worldPos = tm.GetCellCenterWorld(cell);
                    bool tooClose = false;
                    for (int k = 0; k < placed.Count; k++)
                    {
                        if (((Vector2)placed[k] - (Vector2)worldPos).sqrMagnitude < minSpacingSqr)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    placed.Add(worldPos);
                    GameObject lamp = new GameObject($"StreetlampPool_{placed.Count}");
                    lamp.transform.SetParent(container.transform, false);
                    lamp.transform.position = worldPos;
                    lamp.transform.localScale = new Vector3(lampScale, lampScale, 1f);
                    SpriteRenderer sr = lamp.AddComponent<SpriteRenderer>();
                    sr.sprite = lampGlowSprite;
                    sr.color = glowColor;
                    sr.sortingOrder = 8;
                }
            }
        }

        private void AttachDropShadows()
        {
            // Dynamic shadows for player taxi, civilian traffic, and police patrols (Order=4, below Vehicles 6/7, above tint 3)
            TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
            if (taxi != null)
            {
                DropShadow.Attach(taxi.gameObject, dynamic: true, sortingOrder: 4);
            }

            TrafficCarAI[] traffic = UnityCompat.FindAll<TrafficCarAI>();
            for (int i = 0; i < traffic.Length; i++)
            {
                if (traffic[i] != null) DropShadow.Attach(traffic[i].gameObject, dynamic: true, sortingOrder: 4);
            }

            PatrolCarAI[] patrols = UnityCompat.FindAll<PatrolCarAI>();
            for (int i = 0; i < patrols.Length; i++)
            {
                if (patrols[i] != null) DropShadow.Attach(patrols[i].gameObject, dynamic: true, sortingOrder: 4);
            }

            // Static shadows for buildings/landmarks at Order=0 (shadow placed at Order=-1, above road markings -4)
            SpriteRenderer[] allRenderers = UnityCompat.FindAll<SpriteRenderer>();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                SpriteRenderer sr = allRenderers[i];
                if (sr == null || sr.sortingOrder != 0 || sr.sprite == null) continue;
                GameObject go = sr.gameObject;
                if (go.GetComponent<DropShadow>() != null) continue;
                if (go.GetComponent<TaxiController>() != null || go.GetComponent<TrafficCarAI>() != null || go.GetComponent<PatrolCarAI>() != null) continue;
                string n = go.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("plaza") || n.Contains("pond") || n.Contains("track") || n.Contains("lamp") || n.Contains("overlay")) continue;

                DropShadow.Attach(go, dynamic: false, sortingOrder: -1);
            }
        }

        private Sprite BuildRadialGlowSprite()
        {
            const int size = 64;
            lampGlowTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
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
                    float a = Mathf.Clamp01(1f - r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a * 0.85f);
                }
            }
            lampGlowTex.SetPixels(px);
            lampGlowTex.Apply();
            return Sprite.Create(lampGlowTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void OnDestroy()
        {
            if (whiteSprite != null) Destroy(whiteSprite);
            if (whiteTex != null) Destroy(whiteTex);
            if (lampGlowSprite != null) Destroy(lampGlowSprite);
            if (lampGlowTex != null) Destroy(lampGlowTex);
        }
    }

    public class GasStationPitStopTrigger : MonoBehaviour
    {
        private const float CooldownSeconds = 25f;
        private const float HealAmount = 40f;
        private const int Cost = 25;

        private SpriteRenderer padRenderer;
        private TMPro.TextMeshPro labelText;
        private float readyAtTime;

        public void Init(SpriteRenderer sr, TMPro.TextMeshPro tmp)
        {
            padRenderer = sr;
            labelText = tmp;
        }

        private void Update()
        {
            if (padRenderer == null) return;
            bool ready = Time.time >= readyAtTime;
            padRenderer.color = ready
                ? new Color(0.18f, 0.96f, 0.48f, 0.72f + 0.18f * Mathf.Sin(Time.time * 4f))
                : new Color(0.45f, 0.52f, 0.56f, 0.36f);
            if (labelText != null)
            {
                if (ready)
                {
                    labelText.text = "PIT STOP\n-$25";
                    labelText.color = new Color(0.90f, 1f, 0.94f, 0.95f);
                }
                else
                {
                    int remain = Mathf.CeilToInt(readyAtTime - Time.time);
                    labelText.text = $"RECHARGING\n{remain}s";
                    labelText.color = new Color(0.80f, 0.84f, 0.88f, 0.65f);
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (Time.time < readyAtTime) return;
            Transform player = other.transform;
            while (player != null && !player.CompareTag("Player")) player = player.parent;
            if (player == null) return;

            CarHealth health = player.GetComponentInParent<CarHealth>();
            TaxiController taxi = player.GetComponentInParent<TaxiController>();
            if (health != null) health.Heal(HealAmount);
            if (taxi != null) taxi.AddNitro(100f);

            if (GameManager.Instance != null && GameManager.Instance.CurrentFare >= Cost)
            {
                GameManager.Instance.DeductFare(Cost);
            }

            AudioManager.Instance?.PlayPickup();
            WorldPopup.Show(transform.position + Vector3.up * 1.4f, "PIT STOP! +40 HP & NITRO", new Color(0.24f, 1f, 0.54f, 1f), 1.05f);
            readyAtTime = Time.time + CooldownSeconds;
        }
    }
}
