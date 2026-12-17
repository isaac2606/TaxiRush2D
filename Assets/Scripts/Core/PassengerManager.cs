using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Maalej
    /// Spawns passengers at pickup points, manages active pickup/drop-off trigger zones,
    /// awards fares + Speed Combo Tips via GameManager, and exposes ActiveTarget & HasPassenger
    /// for ObjectiveArrow and MinimapController.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class PassengerManager : MonoBehaviour
    {
        [Header("Spawn & Drop-Off Points")]
        [SerializeField] private Transform[] pickupPoints;
        [SerializeField] private Transform[] dropOffPoints;
        [SerializeField] private int baseFareReward = 75;

        [Header("Delivery Settings")]
        [SerializeField] private float deliveryTimeLimit = 28f;
        [SerializeField] private float zoneRadius = 2.2f;
        [SerializeField] private float requiredStopTime = 0.75f;
        [SerializeField] private float maxBoardingSpeed = 3.5f;

        [Header("Zone Visual Feedback")]
        [SerializeField] private bool showZoneIndicator = true;
        [SerializeField] private Color pickupZoneColor = new Color(0.18f, 0.95f, 0.45f, 0.92f);
        [SerializeField] private Color dropOffZoneColor = new Color(0.18f, 0.88f, 1f, 0.95f);

        public Transform ActiveTarget { get; private set; }
        public bool HasPassenger { get; private set; }
        public float DeliveryTimeRemaining => HasPassenger
            ? Mathf.Max(0f, deliveryTimeLimit - (Time.time - deliveryStartTime))
            : 0f;
        public float DeliveryPatienceNormalized => HasPassenger && deliveryTimeLimit > 0f
            ? Mathf.Clamp01(DeliveryTimeRemaining / deliveryTimeLimit)
            : 0f;
        public float BoardingProgress => !HasPassenger && requiredStopTime > 0f
            ? Mathf.Clamp01(boardingTimer / requiredStopTime)
            : 0f;

        private float boardingTimer;
        private bool hadCrashDuringRide;

        private CircleCollider2D triggerZone;
        private SpriteRenderer zoneRenderer;
        private Texture2D generatedZoneTexture;
        private Sprite generatedZoneSprite;

        private float deliveryStartTime;
        private bool deliveryTimerExpired;
        private int lastPickupIndex = -1;
        private int lastDropOffIndex = -1;

        private void Awake()
        {
            triggerZone = GetComponent<CircleCollider2D>();
            triggerZone.isTrigger = true;
            triggerZone.radius = Mathf.Max(0.5f, zoneRadius);

            if (showZoneIndicator)
            {
                EnsureZoneIndicator();
            }
        }

        private void Start()
        {
            AutoDiscoverPointsIfNeeded();
            SpawnNextPassenger();
        }

        private void OnDestroy()
        {
            if (generatedZoneSprite != null)
            {
                Destroy(generatedZoneSprite);
            }
            if (generatedZoneTexture != null)
            {
                Destroy(generatedZoneTexture);
            }
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
            {
                if (zoneRenderer != null) zoneRenderer.enabled = false;
                return;
            }

            if (ActiveTarget != null)
            {
                SyncZonePosition();
                AnimateZoneIndicator();
            }

            if (HasPassenger && !deliveryTimerExpired && (Time.time - deliveryStartTime > deliveryTimeLimit))
            {
                deliveryTimerExpired = true;
                GameManager.Instance?.ResetCombo();
            }
        }

        public void SpawnNextPassenger()
        {
            HasPassenger = false;
            deliveryTimerExpired = false;

            if (pickupPoints == null || pickupPoints.Length == 0)
            {
                ActiveTarget = null;
                UpdateZoneIndicatorVisual();
                Debug.LogWarning("[PassengerManager] No pickup points assigned!");
                return;
            }

            int index = PickNextIndex(pickupPoints, lastPickupIndex, ActiveTarget != null ? ActiveTarget.position : (Vector3?)null);
            lastPickupIndex = index;
            ActiveTarget = pickupPoints[index];

            SyncZonePosition();
            UpdateZoneIndicatorVisual();
        }

        public void OnPassengerPickedUp()
        {
            if (HasPassenger) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            if (dropOffPoints == null || dropOffPoints.Length == 0)
            {
                Debug.LogWarning("[PassengerManager] No drop-off points assigned!");
                return;
            }

            Vector3 pickupPosition = ActiveTarget != null ? ActiveTarget.position : transform.position;
            HasPassenger = true;
            boardingTimer = 0f;
            hadCrashDuringRide = false;
            deliveryStartTime = Time.time;
            deliveryTimerExpired = false;

            int index = PickNextIndex(dropOffPoints, lastDropOffIndex, pickupPosition);
            lastDropOffIndex = index;
            ActiveTarget = dropOffPoints[index];

            SyncZonePosition();
            UpdateZoneIndicatorVisual();

            AudioManager.Instance?.PlayPickup();
        }

        public void OnPassengerDroppedOff(bool fastDelivery)
        {
            if (!HasPassenger) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            Vector3 dropOffPosition = ActiveTarget != null ? ActiveTarget.position : transform.position;
            HasPassenger = false;
            deliveryTimerExpired = false;

            int fareBefore = GameManager.Instance != null ? GameManager.Instance.CurrentFare : 0;
            int appliedCombo = 1;

            if (GameManager.Instance != null)
            {
                if (!fastDelivery)
                {
                    GameManager.Instance.ResetCombo();
                }

                GameManager.Instance.AddFare(baseFareReward, fastDelivery);
                appliedCombo = GameManager.Instance.ComboMultiplier;
            }

            int earnedAmount = GameManager.Instance != null
                ? Mathf.Max(baseFareReward, GameManager.Instance.CurrentFare - fareBefore)
                : baseFareReward;

            AudioManager.Instance?.PlayCash();
            SpawnDeliveryPopup(dropOffPosition, earnedAmount, fastDelivery ? appliedCombo : 1);

            if (GameManager.Instance == null || GameManager.Instance.IsGameActive)
            {
                SpawnNextPassenger();
            }
            else
            {
                ActiveTarget = null;
                UpdateZoneIndicatorVisual();
            }
        }

        public void NotifyCrash()
        {
            if (HasPassenger) hadCrashDuringRide = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            if (ActiveTarget == null || !IsPlayerCollider(other)) return;

            float maxAllowedDist = (triggerZone != null ? triggerZone.radius : zoneRadius) + 2.5f;
            if (Vector2.Distance(other.transform.position, ActiveTarget.position) > maxAllowedDist)
            {
                return;
            }

            if (HasPassenger)
            {
                bool fastAndClean = (Time.time - deliveryStartTime) <= deliveryTimeLimit && !hadCrashDuringRide;
                OnPassengerDroppedOff(fastAndClean);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            if (ActiveTarget == null || HasPassenger || !IsPlayerCollider(other)) return;

            Rigidbody2D rb = other.attachedRigidbody != null ? other.attachedRigidbody : other.GetComponentInParent<Rigidbody2D>();
            float speed = rb != null ? UnityCompat.GetVelocity(rb).magnitude : 0f;

            if (speed <= maxBoardingSpeed)
            {
                boardingTimer += Time.deltaTime;
                if (boardingTimer >= requiredStopTime)
                {
                    OnPassengerPickedUp();
                }
            }
            else
            {
                boardingTimer = Mathf.Max(0f, boardingTimer - Time.deltaTime * 0.5f);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsPlayerCollider(other))
            {
                boardingTimer = 0f;
            }
        }

        private static bool IsPlayerCollider(Collider2D other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player")) return true;
            if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player")) return true;

            Transform current = other.transform;
            while (current != null)
            {
                if (current.CompareTag("Player")) return true;
                current = current.parent;
            }
            return false;
        }

        private static int PickNextIndex(Transform[] points, int previousIndex, Vector3? avoidPosition)
        {
            if (points.Length <= 1) return 0;

            List<int> candidates = new List<int>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] == null || i == previousIndex) continue;
                if (avoidPosition.HasValue && Vector2.Distance(points[i].position, avoidPosition.Value) < 2.5f)
                {
                    continue;
                }
                candidates.Add(i);
            }

            if (candidates.Count > 0)
            {
                return candidates[Random.Range(0, candidates.Count)];
            }

            int fallback = Random.Range(0, points.Length);
            int guard = 0;
            while ((fallback == previousIndex || points[fallback] == null) && guard < 12)
            {
                fallback = Random.Range(0, points.Length);
                guard++;
            }
            return fallback;
        }

        private void SyncZonePosition()
        {
            if (ActiveTarget == null) return;
            transform.position = new Vector3(ActiveTarget.position.x, ActiveTarget.position.y, 0f);
        }

        private void EnsureZoneIndicator()
        {
            Transform existing = transform.Find("ZoneIndicator");
            GameObject indicatorObj;
            if (existing != null)
            {
                indicatorObj = existing.gameObject;
            }
            else
            {
                indicatorObj = new GameObject("ZoneIndicator");
                indicatorObj.transform.SetParent(transform, false);
                indicatorObj.transform.localPosition = Vector3.zero;
            }

            zoneRenderer = indicatorObj.GetComponent<SpriteRenderer>();
            if (zoneRenderer == null)
            {
                zoneRenderer = indicatorObj.AddComponent<SpriteRenderer>();
            }

            generatedZoneSprite = CreateZoneRingSprite(64);
            zoneRenderer.sprite = generatedZoneSprite;
            zoneRenderer.sortingOrder = 2;
            UpdateZoneIndicatorVisual();
        }

        private void UpdateZoneIndicatorVisual()
        {
            if (zoneRenderer == null) return;

            bool visible = showZoneIndicator && ActiveTarget != null &&
                           (GameManager.Instance == null || GameManager.Instance.IsGameActive);
            zoneRenderer.enabled = visible;
            if (!visible) return;

            zoneRenderer.color = HasPassenger ? dropOffZoneColor : pickupZoneColor;
        }

        private void AnimateZoneIndicator()
        {
            if (zoneRenderer == null || !zoneRenderer.enabled) return;

            float baseDiameter = (triggerZone != null ? triggerZone.radius : zoneRadius) * 1.65f;
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 5.5f);
            zoneRenderer.transform.localScale = Vector3.one * (baseDiameter * pulse);
        }

        private Sprite CreateZoneRingSprite(int size)
        {
            generatedZoneTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            float center = (size - 1) * 0.5f;
            float maxR = center;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / maxR;

                    Color pixel = Color.clear;
                    if (r >= 0.76f && r <= 0.96f)
                    {
                        pixel = Color.white;
                    }
                    else if (r < 0.76f)
                    {
                        pixel = new Color(1f, 1f, 1f, r <= 0.22f ? 0.85f : 0.18f);
                    }

                    generatedZoneTexture.SetPixel(x, y, pixel);
                }
            }

            generatedZoneTexture.Apply();
            return Sprite.Create(generatedZoneTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void AutoDiscoverPointsIfNeeded()
        {
            bool needPickups = pickupPoints == null || pickupPoints.Length == 0;
            bool needDropOffs = dropOffPoints == null || dropOffPoints.Length == 0;
            if (!needPickups && !needDropOffs) return;

            Transform[] allTransforms = UnityCompat.FindAll<Transform>();
            List<Transform> foundPickups = new List<Transform>();
            List<Transform> foundDropOffs = new List<Transform>();

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null || t == transform) continue;
                string objName = t.name;

                if (needPickups && objName.Contains("Pickup") && !objName.Equals("PickupPoints"))
                {
                    if (t.GetComponent<PickupHazard>() == null)
                    {
                        foundPickups.Add(t);
                    }
                }
                else if (needDropOffs && objName.Contains("DropOff") && !objName.Equals("DropOffPoints"))
                {
                    foundDropOffs.Add(t);
                }
            }

            if (needPickups && foundPickups.Count > 0) pickupPoints = foundPickups.ToArray();
            if (needDropOffs && foundDropOffs.Count > 0) dropOffPoints = foundDropOffs.ToArray();
        }

        private void SpawnDeliveryPopup(Vector3 position, int earnedAmount, int comboMultiplier)
        {
            GameObject popup = new GameObject("DeliveryFarePopup");
            popup.transform.position = new Vector3(position.x, position.y + 0.8f, 0f);

            TextMesh textMesh = popup.AddComponent<TextMesh>();
            textMesh.text = comboMultiplier > 1
                ? $"+${earnedAmount} (x{comboMultiplier} TIP!)"
                : $"+${earnedAmount}";
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.fontSize = 48;
            textMesh.characterSize = 0.08f;
            textMesh.color = comboMultiplier > 1
                ? new Color(1f, 0.88f, 0.22f, 1f)
                : new Color(0.30f, 1f, 0.50f, 1f);

            MeshRenderer meshRenderer = popup.GetComponent<MeshRenderer>();
            if (meshRenderer != null)
            {
                meshRenderer.sortingOrder = 25;
            }

            StartCoroutine(AnimatePopup(popup, textMesh, textMesh.color));
        }

        private static IEnumerator AnimatePopup(GameObject popup, TextMesh textMesh, Color initialColor)
        {
            const float duration = 0.95f;
            float elapsed = 0f;

            while (elapsed < duration && popup != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / duration);
                popup.transform.position += Vector3.up * (dt * 0.85f);
                if (textMesh != null)
                {
                    textMesh.color = new Color(initialColor.r, initialColor.g, initialColor.b, 1f - t);
                }
                yield return null;
            }

            if (popup != null)
            {
                Destroy(popup);
            }
        }
    }
}
