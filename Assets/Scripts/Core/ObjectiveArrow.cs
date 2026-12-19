using TMPro;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Maalej
    /// Smoothly positions and rotates a 2D directional arrow around the player taxi
    /// toward PassengerManager.ActiveTarget, switching color and sprite between
    /// Pickup (green) and Drop-Off (cyan).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class ObjectiveArrow : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PassengerManager passengerManager;
        [SerializeField] private Transform playerTransform;

        [Header("Motion & Placement")]
        [SerializeField] private float rotationSpeed = 540f;
        [SerializeField] private float heightAbovePlayer = 1.55f;
        [SerializeField] private float baseScale = 0.92f;

        [Header("Visual Style")]
        [SerializeField] private Color pickupColor = new Color(0.18f, 0.95f, 0.45f, 1f);
        [SerializeField] private Color dropOffColor = new Color(0.18f, 0.85f, 1f, 1f);

        private SpriteRenderer arrowRenderer;
        private Texture2D pickupTexture;
        private Texture2D dropOffTexture;
        private Sprite pickupArrowSprite;
        private Sprite dropOffArrowSprite;
        private TextMeshPro countdownLabel;
        private int lastShownSecond = -1;

        private void Awake()
        {
            arrowRenderer = GetComponent<SpriteRenderer>();
            pickupArrowSprite = CreateArrowSprite(isDropOffStyle: false, out pickupTexture);
            dropOffArrowSprite = CreateArrowSprite(isDropOffStyle: true, out dropOffTexture);

            arrowRenderer.sprite = pickupArrowSprite;
            arrowRenderer.sortingOrder = 10;
            transform.localScale = Vector3.one * baseScale;
            EnsureCountdownLabel();
        }

        private void EnsureCountdownLabel()
        {
            if (countdownLabel != null) return;
            GameObject lblObj = new GameObject("ArrowCountdownLabel");
            lblObj.transform.SetParent(transform, false);
            lblObj.transform.localPosition = new Vector3(0f, -0.58f, 0f);
            lblObj.transform.rotation = Quaternion.identity;

            countdownLabel = lblObj.AddComponent<TextMeshPro>();
            countdownLabel.alignment = TextAlignmentOptions.Center;
            countdownLabel.fontSize = 4.6f;
            countdownLabel.fontStyle = FontStyles.Bold;
            countdownLabel.color = Color.white;
            countdownLabel.outlineWidth = 0.28f;
            countdownLabel.outlineColor = new Color32(10, 14, 22, 240);
            countdownLabel.enableWordWrapping = false;
            countdownLabel.sortingOrder = 30;
            countdownLabel.text = "";
            lblObj.SetActive(false);
        }

        private void Start()
        {
            ResolveReferencesIfNeeded();
        }

        private void OnDestroy()
        {
            if (pickupArrowSprite != null) Destroy(pickupArrowSprite);
            if (dropOffArrowSprite != null) Destroy(dropOffArrowSprite);
            if (pickupTexture != null) Destroy(pickupTexture);
            if (dropOffTexture != null) Destroy(dropOffTexture);
        }

        private void LateUpdate()
        {
            if (passengerManager == null || playerTransform == null)
            {
                ResolveReferencesIfNeeded();
            }

            bool shouldDisplay = passengerManager != null &&
                                 playerTransform != null &&
                                 passengerManager.ActiveTarget != null &&
                                 (GameManager.Instance == null || GameManager.Instance.IsGameActive);

            if (arrowRenderer != null)
            {
                arrowRenderer.enabled = shouldDisplay;
            }

            if (!shouldDisplay)
            {
                if (countdownLabel != null && countdownLabel.gameObject.activeSelf)
                    countdownLabel.gameObject.SetActive(false);
                return;
            }

            Vector2 playerPos = playerTransform.position;
            Vector2 targetPos = passengerManager.ActiveTarget.position;
            Vector2 toTarget = targetPos - playerPos;

            Vector2 offsetDir = toTarget.sqrMagnitude > 0.001f
                ? toTarget.normalized
                : Vector2.up;

            // Orbit cleanly around the taxi in the target's direction at z = 0 so it never clips behind the camera.
            Vector2 orbitOffset = offsetDir * heightAbovePlayer;
            transform.position = new Vector3(playerPos.x + orbitOffset.x, playerPos.y + orbitOffset.y, 0f);

            float angle = Mathf.Atan2(offsetDir.y, offsetDir.x) * Mathf.Rad2Deg - 90f;
            Quaternion targetRotation = Quaternion.Euler(0f, 0f, angle);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );

            bool hasPassenger = passengerManager.HasPassenger;
            arrowRenderer.sprite = hasPassenger ? dropOffArrowSprite : pickupArrowSprite;
            arrowRenderer.color = passengerManager.CurrentTrait == PassengerTrait.Regular
                ? (hasPassenger ? dropOffColor : pickupColor)
                : passengerManager.GetActiveZoneColor();

            float pulse = 1f + 0.07f * Mathf.Sin(Time.time * 6f);
            transform.localScale = Vector3.one * (baseScale * pulse);

            if (countdownLabel != null)
            {
                if (hasPassenger)
                {
                    if (!countdownLabel.gameObject.activeSelf) countdownLabel.gameObject.SetActive(true);
                    int sec = Mathf.Max(0, Mathf.CeilToInt(passengerManager.DeliveryTimeRemaining));
                    if (sec != lastShownSecond)
                    {
                        lastShownSecond = sec;
                        countdownLabel.text = $"{sec}";
                    }
                    // Keep upright world-space position tucked just below the orbiting arrow
                    countdownLabel.transform.position = transform.position + new Vector3(0f, -0.58f, 0f);
                    countdownLabel.transform.rotation = Quaternion.identity;
                    if (sec <= 6)
                    {
                        float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                        countdownLabel.color = Color.Lerp(new Color(1f, 0.20f, 0.20f, 1f), new Color(1f, 0.92f, 0.25f, 1f), flash);
                    }
                    else
                    {
                        countdownLabel.color = passengerManager.GetActiveZoneColor();
                    }
                }
                else
                {
                    lastShownSecond = -1;
                    if (countdownLabel.gameObject.activeSelf) countdownLabel.gameObject.SetActive(false);
                }
            }
        }

        private void ResolveReferencesIfNeeded()
        {
            if (passengerManager == null)
            {
                passengerManager = UnityCompat.FindFirst<PassengerManager>();
            }

            if (playerTransform == null)
            {
                TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
                if (taxi != null)
                {
                    playerTransform = taxi.transform;
                }
                else
                {
                    GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                    if (playerObj != null)
                    {
                        playerTransform = playerObj.transform;
                    }
                }
            }
        }

        private static Sprite CreateArrowSprite(bool isDropOffStyle, out Texture2D texture)
        {
            const int size = 64;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };

            Color[] pixels = new Color[size * size];
            bool[] shape = new bool[size * size];

            for (int y = 6; y < 60; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Abs(x - 32);
                    bool head = y >= 32 && dx <= (59 - y);
                    bool stem = y >= 10 && y < 35 && dx <= 6;

                    if (isDropOffStyle)
                    {
                        // Double-chevron / flag tail for Drop-Off visual distinction
                        bool tailChevron = y >= 8 && y <= 18 && dx <= 11 && dx >= Mathf.Max(0, 14 - y);
                        shape[y * size + x] = head || stem || tailChevron;
                    }
                    else
                    {
                        // Classic solid pickup pointer arrow
                        shape[y * size + x] = head || stem;
                    }
                }
            }

            Color outlineColor = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int idx = y * size + x;
                    if (shape[idx])
                    {
                        bool accentStripe = isDropOffStyle && y >= 22 && y <= 26 && Mathf.Abs(x - 32) <= 5;
                        pixels[idx] = accentStripe ? new Color(1f, 1f, 1f, 0.65f) : Color.white;
                        continue;
                    }

                    bool hasNeighbor = false;
                    for (int oy = -2; oy <= 2 && !hasNeighbor; oy++)
                    {
                        for (int ox = -2; ox <= 2 && !hasNeighbor; ox++)
                        {
                            int nx = x + ox;
                            int ny = y + oy;
                            if (nx >= 0 && nx < size && ny >= 0 && ny < size && shape[ny * size + nx])
                            {
                                hasNeighbor = true;
                            }
                        }
                    }

                    pixels[idx] = hasNeighbor ? outlineColor : Color.clear;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            return Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                size
            );
        }
    }
}
