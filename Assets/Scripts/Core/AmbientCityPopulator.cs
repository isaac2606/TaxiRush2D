using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Populates active level scenes with extra looped traffic cars, walking sidewalk NPCs,
    /// a visible waving passenger + floating "TAXI!" badge at the pickup zone, and vehicle headlights.
    /// </summary>
    public class AmbientCityPopulator : MonoBehaviour
    {
        private PassengerManager passengerManager;
        private GameObject waitingPassengerVisual;
        private TextMeshPro waitingCalloutText;
        private GameObject targetBayVisual;
        private SpriteRenderer targetBayRenderer;
        private Transform cachedPlayerTransform;
        private CarHealth cachedPlayerHealth;
        private Rigidbody2D cachedPlayerRb;
        private PatrolCarAI[] cachedPatrols = System.Array.Empty<PatrolCarAI>();
        private Texture2D personTexture;
        private Sprite personSprite;
        private Texture2D headlightTexture;
        private Sprite headlightSprite;
        private Texture2D bayTexture;
        private Sprite baySprite;
        private Texture2D warnRingTex;
        private Sprite warnRingSprite;

        private readonly List<PedestrianAgent> pedestrians = new List<PedestrianAgent>();

        private struct PedestrianAgent
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public SpriteRenderer WarnRing;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Speed;
            public float Phase;
            public bool IsCrossing;
            public float RespawnAt;
            public float ScaredUntil;
            public Vector3 ScareTarget;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            if (UnityCompat.FindFirst<GameManager>() == null) return;
            if (UnityCompat.FindFirst<AmbientCityPopulator>() != null) return;

            GameObject go = new GameObject("AmbientCityPopulator");
            go.AddComponent<AmbientCityPopulator>();
        }

        private void Start()
        {
            passengerManager = UnityCompat.FindFirst<PassengerManager>();
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                cachedPlayerTransform = playerObj.transform;
                cachedPlayerHealth = playerObj.GetComponent<CarHealth>();
                cachedPlayerRb = playerObj.GetComponent<Rigidbody2D>();
            }
            cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            personSprite = BuildTopDownPersonSprite();
            headlightSprite = BuildHeadlightSprite();
            baySprite = BuildTargetBaySprite();
            warnRingSprite = BuildWarningRingSprite();

            PopulateExtraTraffic();
            SpawnSidewalkPedestrians();
            CreateWaitingPassengerVisual();
            CreateTargetBayVisual();
            AttachVehicleHeadlights();
            TaxiController.OnHornHonked += HandleHornHonked;
        }

        private void HandleHornHonked(Vector3 hornPos)
        {
            const float scareSqrDist = 6.5f * 6.5f;
            int scaredCount = 0;

            for (int i = 0; i < pedestrians.Count; i++)
            {
                PedestrianAgent ped = pedestrians[i];
                if (ped.Transform == null || !ped.IsCrossing || ped.RespawnAt > 0f) continue;

                Vector3 pedPos = ped.Transform.position;
                if (((Vector2)pedPos - (Vector2)hornPos).sqrMagnitude > scareSqrDist) continue;

                float dStart = (ped.StartPos - pedPos).sqrMagnitude;
                float dEnd = (ped.EndPos - pedPos).sqrMagnitude;
                ped.ScareTarget = dStart <= dEnd ? ped.StartPos : ped.EndPos;
                ped.ScaredUntil = Time.time + 2.2f;
                pedestrians[i] = ped;
                scaredCount++;

                SpawnQuickPopup(pedPos + Vector3.up * 0.7f, "WHOA!", new Color(1f, 0.92f, 0.25f, 1f));
            }

            if (scaredCount > 0)
            {
                GameManager.Instance?.RecordHornScare();
                UIManager.Instance?.ShowTransientHint($"HORN SCARE! {scaredCount} pedestrian(s) cleared the crosswalk!", 2.4f);
            }
        }

        private void SpawnQuickPopup(Vector3 pos, string label, Color color)
        {
            GameObject popup = new GameObject("PedestrianScarePopup");
            popup.transform.position = pos;
            TextMesh tm = popup.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 42;
            tm.characterSize = 0.075f;
            tm.color = color;
            MeshRenderer mr = popup.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 25;
            StartCoroutine(AnimatePenaltyPopup(popup, tm, color));
        }

        private void Update()
        {
            UpdatePedestrians();
            UpdateWaitingPassenger();
            UpdateTargetBayVisual();
        }

        private void PopulateExtraTraffic()
        {
            TrafficCarAI[] existingCars = UnityCompat.FindAll<TrafficCarAI>();
            if (existingCars == null || existingCars.Length == 0) return;

            string sceneName = SceneManager.GetActiveScene().name;
            int targetTotalCars = sceneName.Contains("Level3") ? 10 : (sceneName.Contains("Level2") ? 7 : 4);
            int spawned = 0;
            int pass = 1;

            while (existingCars.Length + spawned < targetTotalCars && pass <= 4)
            {
                for (int i = 0; i < existingCars.Length && existingCars.Length + spawned < targetTotalCars; i++)
                {
                    TrafficCarAI src = existingCars[i];
                    if (src == null || src.WaypointCount < 2) continue;

                    GameObject clone = Instantiate(src.gameObject, src.transform.parent);
                    clone.name = $"{src.gameObject.name}_Extra_{pass}_{i}";
                    TrafficCarAI ai = clone.GetComponent<TrafficCarAI>();
                    if (ai != null)
                    {
                        int offset = Mathf.Max(1, (src.WaypointCount * pass) / 3);
                        ai.SetStartingWaypointIndex(offset);
                    }
                    spawned++;
                }
                pass++;
            }
        }

        private void AttachVehicleHeadlights()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool isNight = sceneName.Contains("Level3") || sceneName.Contains("Night");
            bool isDowntown = sceneName.Contains("Level2");
            if (!isNight && !isDowntown) return;

            float alpha = isNight ? 0.55f : 0.22f;
            float beamScale = isNight ? 2.4f : 1.7f;

            TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
            if (taxi != null)
            {
                AddHeadlightChild(taxi.transform, new Color(1f, 0.96f, 0.72f, alpha * 1.25f), beamScale * 1.15f);
            }

            TrafficCarAI[] traffic = UnityCompat.FindAll<TrafficCarAI>();
            for (int i = 0; i < traffic.Length; i++)
            {
                AddHeadlightChild(traffic[i].transform, new Color(1f, 0.95f, 0.78f, alpha), beamScale);
            }

            PatrolCarAI[] patrols = UnityCompat.FindAll<PatrolCarAI>();
            for (int i = 0; i < patrols.Length; i++)
            {
                AddHeadlightChild(patrols[i].transform, new Color(0.86f, 0.94f, 1f, alpha * 1.2f), beamScale * 1.1f);
            }
        }

        private void AddHeadlightChild(Transform parent, Color tint, float scale)
        {
            if (parent == null || parent.Find("HeadlightBeam") != null) return;

            GameObject beam = new GameObject("HeadlightBeam");
            beam.transform.SetParent(parent, false);
            beam.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            beam.transform.localRotation = Quaternion.identity;
            beam.transform.localScale = new Vector3(scale, scale * 1.25f, 1f);

            SpriteRenderer sr = beam.AddComponent<SpriteRenderer>();
            sr.sprite = headlightSprite;
            sr.color = tint;
            sr.sortingOrder = 2;
        }

        private void SpawnSidewalkPedestrians()
        {
            GameObject container = new GameObject("SidewalkPedestrians");
            List<Vector3> anchors = new List<Vector3>();

            GameObject[] allObjects = UnityCompat.FindAll<GameObject>();
            for (int i = 0; i < allObjects.Length; i++)
            {
                string n = allObjects[i].name;
                if (n.Contains("Pickup") || n.Contains("DropOff"))
                {
                    if (allObjects[i].transform.childCount == 0)
                    {
                        anchors.Add(allObjects[i].transform.position);
                    }
                }
            }

            if (anchors.Count == 0)
            {
                anchors.Add(new Vector3(-12f, 6f, 0f));
                anchors.Add(new Vector3(14f, -8f, 0f));
                anchors.Add(new Vector3(-18f, -12f, 0f));
                anchors.Add(new Vector3(18f, 10f, 0f));
            }

            Color[] jacketColors =
            {
                new Color(0.92f, 0.32f, 0.30f, 1f),
                new Color(0.24f, 0.64f, 0.96f, 1f),
                new Color(0.96f, 0.72f, 0.22f, 1f),
                new Color(0.32f, 0.84f, 0.50f, 1f),
                new Color(0.80f, 0.42f, 0.92f, 1f),
                new Color(0.95f, 0.52f, 0.24f, 1f)
            };

            string sceneName = SceneManager.GetActiveScene().name;
            bool isLevel3 = sceneName.Contains("Level3") || sceneName.Contains("Night");
            bool isLevel2 = sceneName.Contains("Level2") || sceneName.Contains("Downtown");
            int count = isLevel3 ? 22 : (isLevel2 ? 16 : 12);
            for (int i = 0; i < count; i++)
            {
                Vector3 basePos = anchors[i % anchors.Count];
                // L1: gentle intro with 2 crossing pedestrians. L2: busy. L3: crowded night crosswalks.
                bool isCrossing = isLevel3 ? (i % 2 == 0) : (isLevel2 ? (i % 3 == 0) : (i == 0 || i == 6));
                Vector3 sideOffset = isCrossing
                    ? Vector3.zero
                    : ((i % 2 == 0) ? new Vector3(1.9f, 1.6f, 0f) : new Vector3(-1.9f, -1.6f, 0f));
                Vector3 walkAxis = isCrossing
                    ? ((i % 2 == 0) ? new Vector3(6.6f, 0f, 0f) : new Vector3(0f, 6.6f, 0f))
                    : ((i % 3 == 0) ? new Vector3(4.8f, 0f, 0f) : new Vector3(0f, 4.8f, 0f));

                GameObject pedObj = new GameObject(isCrossing ? $"CrossingPedestrian_{i + 1}" : $"Pedestrian_{i + 1}");
                pedObj.transform.SetParent(container.transform);
                SpriteRenderer sr = pedObj.AddComponent<SpriteRenderer>();
                sr.sprite = personSprite;
                sr.color = isCrossing
                    ? (isLevel3 ? new Color(1f, 0.90f, 0.25f, 1f) : new Color(1f, 0.72f, 0.20f, 1f))
                    : jacketColors[i % jacketColors.Length];
                sr.sortingOrder = isCrossing ? 7 : 6;

                Vector3 startPos = basePos + sideOffset - walkAxis * 0.5f;
                Vector3 endPos = basePos + sideOffset + walkAxis * 0.5f;
                pedObj.transform.position = startPos;
                pedObj.transform.localScale = isCrossing ? new Vector3(1.05f, 1.05f, 1f) : new Vector3(0.95f, 0.95f, 1f);

                SpriteRenderer warnSr = null;
                if (isCrossing && warnRingSprite != null)
                {
                    GameObject ringObj = new GameObject("CrosswalkWarningRing");
                    ringObj.transform.SetParent(pedObj.transform, false);
                    ringObj.transform.localPosition = Vector3.zero;
                    ringObj.transform.localScale = new Vector3(1.8f, 1.8f, 1f);
                    warnSr = ringObj.AddComponent<SpriteRenderer>();
                    warnSr.sprite = warnRingSprite;
                    warnSr.color = new Color(1f, 0.35f, 0.16f, 0.72f);
                    warnSr.sortingOrder = 5;
                }

                pedestrians.Add(new PedestrianAgent
                {
                    Transform = pedObj.transform,
                    Renderer = sr,
                    WarnRing = warnSr,
                    StartPos = startPos,
                    EndPos = endPos,
                    Speed = isCrossing
                        ? (isLevel3 ? 0.42f : 0.34f) + (i % 3) * 0.05f
                        : 0.26f + (i % 4) * 0.06f,
                    Phase = i * 0.7f,
                    IsCrossing = isCrossing,
                    RespawnAt = 0f
                });
            }
        }

        private void UpdatePedestrians()
        {
            bool checkPlayer = cachedPlayerTransform != null && (GameManager.Instance == null || GameManager.Instance.IsGameActive);
            Vector2 playerPos = checkPlayer ? (Vector2)cachedPlayerTransform.position : Vector2.zero;
            const float hitSqrDist = 1.15f * 1.15f;

            for (int i = 0; i < pedestrians.Count; i++)
            {
                PedestrianAgent ped = pedestrians[i];
                if (ped.Transform == null) continue;

                if (ped.RespawnAt > 0f)
                {
                    if (Time.time >= ped.RespawnAt)
                    {
                        ped.RespawnAt = 0f;
                        if (ped.Renderer != null) ped.Renderer.enabled = true;
                        if (ped.WarnRing != null) ped.WarnRing.enabled = true;
                        pedestrians[i] = ped;
                    }
                    else
                    {
                        continue;
                    }
                }

                if (ped.WarnRing != null)
                {
                    bool scared = Time.time < ped.ScaredUntil;
                    float pulse = 1.65f + 0.25f * Mathf.Sin(Time.time * (scared ? 16f : 6f));
                    ped.WarnRing.transform.localScale = new Vector3(pulse, pulse, 1f);
                    ped.WarnRing.color = scared
                        ? new Color(1f, 0.94f, 0.22f, 0.92f)
                        : new Color(1f, 0.35f, 0.16f, 0.68f);
                }

                Vector3 pos;
                Vector3 dir;
                if (Time.time < ped.ScaredUntil)
                {
                    pos = Vector3.MoveTowards(ped.Transform.position, ped.ScareTarget, Time.deltaTime * 5.8f);
                    ped.Transform.position = pos;
                    dir = ped.ScareTarget - pos;
                }
                else
                {
                    float t = Mathf.PingPong(Time.time * ped.Speed + ped.Phase, 1f);
                    pos = Vector3.Lerp(ped.StartPos, ped.EndPos, t);
                    ped.Transform.position = pos;
                    bool forward = Mathf.FloorToInt(Time.time * ped.Speed + ped.Phase) % 2 == 0;
                    dir = forward ? (ped.EndPos - ped.StartPos) : (ped.StartPos - ped.EndPos);
                }

                if (dir.sqrMagnitude > 0.001f)
                {
                    float strideWobble = Mathf.Sin(Time.time * (Time.time < ped.ScaredUntil ? 18f : 10f) + ped.Phase) * 9f;
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f + strideWobble;
                    ped.Transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }

                if (checkPlayer && ((Vector2)pos - playerPos).sqrMagnitude <= hitSqrDist)
                {
                    ped.RespawnAt = Time.time + 3.5f;
                    if (ped.Renderer != null) ped.Renderer.enabled = false;
                    if (ped.WarnRing != null) ped.WarnRing.enabled = false;
                    pedestrians[i] = ped;
                    HandlePedestrianHit(pos);
                }
            }
        }

        private void HandlePedestrianHit(Vector3 pos)
        {
            const int penalty = 35;
            const float hpDamage = 12f;

            GameManager.Instance?.DeductFare(penalty);
            GameManager.Instance?.ResetCombo();
            GameManager.Instance?.AddWantedLevel(1);
            GameManager.Instance?.RecordPedestrianHit();
            passengerManager?.NotifyCrash();
            passengerManager?.ReducePatience(5f);

            if (cachedPlayerHealth == null && cachedPlayerTransform != null)
            {
                cachedPlayerHealth = cachedPlayerTransform.GetComponent<CarHealth>();
            }
            cachedPlayerHealth?.TakeDamage(hpDamage);

            // Physical impact bump slows the taxi
            if (cachedPlayerRb != null)
            {
                UnityCompat.SetVelocity(cachedPlayerRb, UnityCompat.GetVelocity(cachedPlayerRb) * 0.45f);
            }

            CameraFollow.Instance?.TriggerShake(0.32f, 0.42f);
            AudioManager.Instance?.PlayCrash();

            // Alert police! In Level 3 (or Wanted >= 2), nearby and distant patrols hunt you down.
            int wanted = GameManager.Instance != null ? GameManager.Instance.WantedLevel : 1;
            float alertSqrDist = wanted >= 2 ? 99999f : (24f * 24f);
            for (int i = 0; i < cachedPatrols.Length; i++)
            {
                if (cachedPatrols[i] != null &&
                    ((Vector2)cachedPatrols[i].transform.position - (Vector2)pos).sqrMagnitude <= alertSqrDist)
                {
                    cachedPatrols[i].TriggerWantedChase(14f);
                }
            }

            GameObject popup = new GameObject("PedestrianHitPopup");
            popup.transform.position = pos + Vector3.up * 0.95f;
            TextMesh tm = popup.AddComponent<TextMesh>();
            tm.text = $"-${penalty}  -{Mathf.RoundToInt(hpDamage)}HP  PEDESTRIAN!";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 46;
            tm.characterSize = 0.08f;
            tm.color = new Color(1f, 0.18f, 0.18f, 1f);
            MeshRenderer mr = popup.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 26;
            StartCoroutine(AnimatePenaltyPopup(popup, tm, tm.color));
            UIManager.Instance?.ShowTransientHint($"PEDESTRIAN HIT! -${penalty}  -{Mathf.RoundToInt(hpDamage)}HP  (Press [H] to clear crosswalks!)", 3.2f);
        }

        private static System.Collections.IEnumerator AnimatePenaltyPopup(GameObject popup, TextMesh tm, Color initialColor)
        {
            const float life = 0.9f;
            float elapsed = 0f;
            while (elapsed < life && popup != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                popup.transform.position += Vector3.up * (dt * 1.15f);
                if (tm != null)
                {
                    tm.color = new Color(initialColor.r, initialColor.g, initialColor.b, 1f - Mathf.Clamp01(elapsed / life));
                }
                yield return null;
            }
            if (popup != null) Destroy(popup);
        }

        private void CreateWaitingPassengerVisual()
        {
            waitingPassengerVisual = new GameObject("WaitingPassengerVisual");
            SpriteRenderer sr = waitingPassengerVisual.AddComponent<SpriteRenderer>();
            sr.sprite = personSprite;
            sr.color = new Color(1f, 0.88f, 0.16f, 1f);
            sr.sortingOrder = 7;
            waitingPassengerVisual.transform.localScale = new Vector3(1.25f, 1.25f, 1f);

            GameObject labelObj = new GameObject("TaxiCallout");
            labelObj.transform.SetParent(waitingPassengerVisual.transform, false);
            labelObj.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            tmp.text = "TAXI!";
            tmp.fontSize = 4.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.94f, 0.25f, 1f);
            tmp.sortingOrder = 12;
            waitingCalloutText = tmp;

            waitingPassengerVisual.SetActive(false);
        }

        private void UpdateWaitingPassenger()
        {
            if (waitingPassengerVisual == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();

            if (passengerManager == null || passengerManager.ActiveTarget == null || passengerManager.HasPassenger)
            {
                if (waitingPassengerVisual.activeSelf) waitingPassengerVisual.SetActive(false);
                return;
            }

            if (!waitingPassengerVisual.activeSelf) waitingPassengerVisual.SetActive(true);
            if (waitingPassengerVisual.activeSelf)
            {
                PassengerTrait trait = passengerManager.CurrentTrait;
                if (waitingCalloutText != null)
                {
                    switch (trait)
                    {
                        case PassengerTrait.NervousGrandma:
                            waitingCalloutText.text = "[SAFE] SLOW!";
                            waitingCalloutText.color = new Color(0.84f, 0.68f, 1f, 1f);
                            break;
                        case PassengerTrait.ThrillVip:
                            waitingCalloutText.text = "[VIP] RUSH!";
                            waitingCalloutText.color = new Color(1f, 0.86f, 0.18f, 1f);
                            break;
                        case PassengerTrait.GetawaySuspect:
                            waitingCalloutText.text = "[HOT] GETAWAY!";
                            waitingCalloutText.color = new Color(1f, 0.30f, 0.34f, 1f);
                            break;
                        default:
                            waitingCalloutText.text = "[REG] TAXI!";
                            waitingCalloutText.color = new Color(0.35f, 1f, 0.58f, 1f);
                            break;
                    }
                }
                float bob = Mathf.Sin(Time.time * 6f) * 0.14f;
                waitingPassengerVisual.transform.position = passengerManager.ActiveTarget.position + new Vector3(0.55f, 0.55f + bob, 0f);
                waitingPassengerVisual.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 5f) * 10f);
            }
        }

        private void CreateTargetBayVisual()
        {
            targetBayVisual = new GameObject("GlowingTargetBay");
            targetBayRenderer = targetBayVisual.AddComponent<SpriteRenderer>();
            targetBayRenderer.sprite = baySprite;
            targetBayRenderer.sortingOrder = 1;
            targetBayVisual.transform.localScale = new Vector3(3.4f, 3.4f, 1f);
            targetBayVisual.SetActive(false);
        }

        private void UpdateTargetBayVisual()
        {
            if (targetBayVisual == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();

            if (passengerManager == null || passengerManager.ActiveTarget == null)
            {
                if (targetBayVisual.activeSelf) targetBayVisual.SetActive(false);
                return;
            }

            if (!targetBayVisual.activeSelf) targetBayVisual.SetActive(true);
            targetBayVisual.transform.position = passengerManager.ActiveTarget.position;
            float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 5.5f);
            targetBayVisual.transform.localScale = new Vector3(3.5f * pulse, 3.5f * pulse, 1f);

            if (targetBayRenderer != null)
            {
                Color c = passengerManager.GetActiveZoneColor();
                targetBayRenderer.color = new Color(c.r, c.g, c.b, 0.82f);
            }
        }

        private Sprite BuildWarningRingSprite()
        {
            const int size = 32;
            warnRingTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    warnRingTex.SetPixel(x, y, (r >= 0.72f && r <= 0.96f) ? Color.white : Color.clear);
                }
            }
            warnRingTex.Apply();
            return Sprite.Create(warnRingTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private Sprite BuildTargetBaySprite()
        {
            const int size = 64;
            bayTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            bayTexture.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = x < 5 || x >= size - 5 || y < 5 || y >= size - 5;
                    bool innerBorder = (x >= 8 && x < 10) || (x >= size - 10 && x < size - 8) || (y >= 8 && y < 10) || (y >= size - 10 && y < size - 8);
                    float dx = (x - 31.5f) / 32f;
                    float dy = (y - 31.5f) / 32f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (border)
                        px[y * size + x] = new Color(1f, 1f, 1f, 0.95f);
                    else if (innerBorder)
                        px[y * size + x] = new Color(1f, 1f, 1f, 0.55f);
                    else
                        px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.08f, Mathf.Clamp01(r)));
                }
            }
            bayTexture.SetPixels(px);
            bayTexture.Apply();
            return Sprite.Create(bayTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        private Sprite BuildTopDownPersonSprite()
        {
            const int size = 32;
            personTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            personTexture.filterMode = FilterMode.Point;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - 15.5f) / 14f;
                    float dy = (y - 15.5f) / 14f;
                    // Hard drop shadow offset to lower-right
                    float sdx = (x - 18.0f) / 14f;
                    float sdy = (y - 13.0f) / 14f;
                    bool inShadow = (sdx * sdx) / 0.50f + (sdy * sdy) / 0.28f <= 1f;

                    float bodyEq = (dx * dx) / 0.48f + (dy * dy) / 0.22f;
                    float headEq = dx * dx + (dy - 0.04f) * (dy - 0.04f);
                    bool inBodyOutline = bodyEq <= 1.22f;
                    bool inBody = bodyEq <= 1.0f;
                    bool inHeadOutline = headEq <= 0.16f;
                    bool inHead = headEq <= 0.115f;
                    bool inHair = inHead && dy < -0.02f;

                    if (inHair)
                    {
                        pixels[y * size + x] = new Color(0.18f, 0.13f, 0.09f, 1f);
                    }
                    else if (inHead)
                    {
                        pixels[y * size + x] = new Color(0.96f, 0.80f, 0.64f, 1f);
                    }
                    else if (inHeadOutline)
                    {
                        pixels[y * size + x] = new Color(0.12f, 0.12f, 0.14f, 1f);
                    }
                    else if (inBody)
                    {
                        pixels[y * size + x] = Color.white;
                    }
                    else if (inBodyOutline)
                    {
                        pixels[y * size + x] = new Color(0.10f, 0.10f, 0.12f, 1f);
                    }
                    else if (inShadow)
                    {
                        pixels[y * size + x] = new Color(0f, 0f, 0f, 0.36f);
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            personTexture.SetPixels(pixels);
            personTexture.Apply();
            return Sprite.Create(personTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 28f);
        }

        private Sprite BuildHeadlightSprite()
        {
            const int size = 64;
            headlightTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            headlightTexture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1); // 0 at bottom (car nose), 1 at top (far beam)
                float halfWidth = Mathf.Lerp(0.14f, 0.48f, ny);
                float fadeY = (1f - ny) * (1f - ny);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f);
                    if (nx <= halfWidth)
                    {
                        float edgeSoft = Mathf.Clamp01(1f - (nx / halfWidth));
                        float alpha = fadeY * Mathf.Sqrt(edgeSoft) * 0.9f;
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                    else
                    {
                        pixels[y * size + x] = Color.clear;
                    }
                }
            }

            headlightTexture.SetPixels(pixels);
            headlightTexture.Apply();
            return Sprite.Create(headlightTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), 32f);
        }

        private void OnDestroy()
        {
            TaxiController.OnHornHonked -= HandleHornHonked;
            if (personSprite != null) Destroy(personSprite);
            if (personTexture != null) Destroy(personTexture);
            if (headlightSprite != null) Destroy(headlightSprite);
            if (headlightTexture != null) Destroy(headlightTexture);
            if (baySprite != null) Destroy(baySprite);
            if (bayTexture != null) Destroy(bayTexture);
            if (warnRingSprite != null) Destroy(warnRingSprite);
            if (warnRingTex != null) Destroy(warnRingTex);
        }
    }
}
