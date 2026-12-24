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

        private static bool sceneHookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (sceneHookRegistered) return;
            sceneHookRegistered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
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
            SpawnDestructibleSidewalkProps();
        }

        private void SpawnDestructibleSidewalkProps()
        {
            Sprite crateSprite = BuildCratePropSprite();
            GameObject container = new GameObject("DestructibleProps");
            List<Vector3> placed = new List<Vector3>();
            const float minDistSqr = 8.5f * 8.5f;
            const int maxProps = 18;

            Tilemap[] tilemaps = UnityCompat.FindAll<Tilemap>();
            for (int t = 0; t < tilemaps.Length && placed.Count < maxProps; t++)
            {
                Tilemap tm = tilemaps[t];
                if (tm == null || !tm.gameObject.name.ToLowerInvariant().Contains("sidewalk")) continue;

                BoundsInt cb = tm.cellBounds;
                int step = 0;
                foreach (Vector3Int cell in cb.allPositionsWithin)
                {
                    if (placed.Count >= maxProps) break;
                    if (tm.GetTile(cell) == null) continue;
                    step++;
                    if (step % 11 != 0) continue;

                    Vector3 worldPos = tm.GetCellCenterWorld(cell);
                    bool tooClose = false;
                    for (int k = 0; k < placed.Count; k++)
                    {
                        if (((Vector2)placed[k] - (Vector2)worldPos).sqrMagnitude < minDistSqr)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose) continue;

                    placed.Add(worldPos);
                    GameObject prop = new GameObject($"SidewalkProp_{placed.Count}");
                    prop.transform.SetParent(container.transform, false);
                    prop.transform.position = worldPos;
                    prop.transform.rotation = Quaternion.Euler(0f, 0f, (placed.Count * 37f) % 360f);

                    SpriteRenderer sr = prop.AddComponent<SpriteRenderer>();
                    sr.sprite = crateSprite;
                    sr.color = (placed.Count % 2 == 0)
                        ? new Color(0.84f, 0.68f, 0.44f, 1f) // Cardboard crate
                        : new Color(0.58f, 0.66f, 0.72f, 1f); // Metal recycling bin
                    sr.sortingOrder = 5;

                    CircleCollider2D trig = prop.AddComponent<CircleCollider2D>();
                    trig.isTrigger = true;
                    trig.radius = 0.42f;
                    prop.AddComponent<DestructibleProp>();
                }
            }
        }

        private Sprite BuildCratePropSprite()
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool outer = x < 3 || x >= size - 3 || y < 3 || y >= size - 3;
                    bool cross = Mathf.Abs(x - y) < 2 || Mathf.Abs((size - 1 - x) - y) < 2;
                    Color c = outer
                        ? new Color(0.18f, 0.16f, 0.14f, 1f)
                        : (cross ? new Color(0.75f, 0.75f, 0.75f, 1f) : Color.white);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 42f);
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
            trig.size = new Vector2(5.2f, 3.4f);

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

            // Remove orange construction detour block sitting inside Level 2 road
            GameObject detourBlock = GameObject.Find("StreetConstructionDetour");
            if (detourBlock != null)
            {
                detourBlock.SetActive(false);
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
                // Crisp high-contrast midnight-blue wash so streetlights/headlights/bays punch through
                tintQuadRenderer.color = new Color(0.03f, 0.06f, 0.18f, 0.44f);
            }
            else if (isSunset)
            {
                // Very subtle warm sunset kiss — keeps dark charcoal asphalt clean (no orange cellophane mud)
                tintQuadRenderer.color = new Color(1f, 0.62f, 0.30f, 0.06f);
            }
            else
            {
                // Morning Suburbs: crisp near-transparent warmth so new sage grass & dark asphalt shine naturally
                tintQuadRenderer.color = new Color(1f, 0.92f, 0.72f, 0.035f);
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
            Sprite loaded = Resources.Load<Sprite>("VFX/StreetLampGlow");
            if (loaded != null) return loaded;

            const int size = 128;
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

    public class DestructibleProp : MonoBehaviour
    {
        private bool smashed;
        private Vector3 homePos;
        private Quaternion homeRot;
        private Vector3 homeScale;
        private SpriteRenderer sr;
        private Collider2D col;

        private void Awake()
        {
            homePos = transform.position;
            homeRot = transform.rotation;
            homeScale = transform.localScale;
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (smashed) return;
            Transform p = other.transform;
            while (p != null && !p.CompareTag("Player")) p = p.parent;
            if (p == null) return;

            smashed = true;
            if (col != null) col.enabled = false;
            Vector2 dir = ((Vector2)transform.position - (Vector2)p.position).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.up;
            AudioManager.Instance?.PlayScare();
            CameraFollow.Instance?.TriggerShake(0.06f, 0.08f);
            StartCoroutine(SmashRoutine(dir));
        }

        private System.Collections.IEnumerator SmashRoutine(Vector2 dir)
        {
            float elapsed = 0f;
            const float dur = 0.42f;
            float spin = (Random.value > 0.5f ? 1f : -1f) * Random.Range(420f, 700f);
            while (elapsed < dur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / dur);
                transform.position = homePos + (Vector3)(dir * (2.2f * (1f - (1f - t) * (1f - t))));
                transform.Rotate(0f, 0f, spin * dt);
                transform.localScale = homeScale * Mathf.Lerp(1f, 0.2f, t);
                yield return null;
            }
            if (sr != null) sr.enabled = false;
            yield return new WaitForSeconds(18f);
            transform.position = homePos;
            transform.rotation = homeRot;
            transform.localScale = homeScale;
            if (sr != null) sr.enabled = true;
            if (col != null) col.enabled = true;
            smashed = false;
        }
    }
}
