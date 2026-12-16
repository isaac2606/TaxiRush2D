using UnityEngine;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Smoothly follows the player taxi with a top-down orthographic minimap camera
    /// that outputs to a RenderTexture displayed on the HUD RawImage, and renders
    /// crisp UI radar dots inside the minimap frame (never overlapping the main camera).
    /// </summary>
    public class MinimapController : MonoBehaviour
    {
        [Header("Target & Camera Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private float cameraZOffset = -20f;
        [SerializeField] private float orthographicSize = 24f;
        [SerializeField] private bool followSmoothly = true;
        [SerializeField] private float followSpeed = 12f;
        [SerializeField] private bool lockNorthUp = true;
        [SerializeField] private Color minimapBackground = new Color(0.14f, 0.17f, 0.22f, 1f);

        private Camera minimapCamera;
        private PassengerManager passengerManager;
        private RectTransform minimapDisplayRect;
        private RectTransform playerDotRect;
        private RectTransform targetDotRect;
        private Image targetDotImage;

        private void Awake()
        {
            minimapCamera = GetComponent<Camera>();
            if (minimapCamera != null)
            {
                minimapCamera.orthographic = true;
                minimapCamera.orthographicSize = Mathf.Max(8f, orthographicSize);
                minimapCamera.clearFlags = CameraClearFlags.SolidColor;
                minimapCamera.backgroundColor = minimapBackground;
            }
        }

        private void Start()
        {
            ResolvePlayer();
            passengerManager = FindFirstObjectByType<PassengerManager>();
            SetupHudRadarDots();
        }

        private void ResolvePlayer()
        {
            if (playerTransform != null) return;

            TaxiController taxi = FindFirstObjectByType<TaxiController>();
            if (taxi != null)
            {
                playerTransform = taxi.transform;
                return;
            }

            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void SetupHudRadarDots()
        {
            if (UIManager.Instance == null) return;

            Transform displayTf = UIManager.Instance.transform.Find("MinimapFrame/MinimapDisplay");
            if (displayTf == null) return;

            minimapDisplayRect = displayTf.GetComponent<RectTransform>();
            if (minimapDisplayRect == null) return;

            Sprite dotSprite = CreateCircleSprite(32);

            playerDotRect = CreateHudDot("PlayerRadarDot", minimapDisplayRect, dotSprite, new Color(1f, 0.86f, 0.12f, 1f), 14f);
            targetDotRect = CreateHudDot("TargetRadarDot", minimapDisplayRect, dotSprite, new Color(0.18f, 0.95f, 0.45f, 1f), 16f);
            targetDotImage = targetDotRect.GetComponent<Image>();
            targetDotRect.gameObject.SetActive(false);
        }

        private static RectTransform CreateHudDot(string dotName, Transform parent, Sprite sprite, Color color, float sizePx)
        {
            GameObject obj = new GameObject(dotName, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(sizePx, sizePx);
            Image img = obj.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        private static Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            float radiusSq = center * center;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float distSq = dx * dx + dy * dy;
                    if (distSq <= radiusSq)
                    {
                        bool isBorder = distSq >= radiusSq * 0.68f;
                        tex.SetPixel(x, y, isBorder ? new Color(0.06f, 0.08f, 0.12f, 1f) : Color.white);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void LateUpdate()
        {
            if (lockNorthUp)
            {
                transform.rotation = Quaternion.identity;
            }

            if (playerTransform == null) ResolvePlayer();
            if (passengerManager == null) passengerManager = FindFirstObjectByType<PassengerManager>();
            if (minimapDisplayRect == null) SetupHudRadarDots();

            if (playerTransform != null)
            {
                Vector3 targetPosition = new Vector3(
                    playerTransform.position.x,
                    playerTransform.position.y,
                    cameraZOffset
                );

                transform.position = followSmoothly
                    ? Vector3.Lerp(transform.position, targetPosition, followSpeed * Time.deltaTime)
                    : targetPosition;
            }

            UpdateHudRadarDots();
        }

        private void UpdateHudRadarDots()
        {
            if (minimapCamera == null || minimapDisplayRect == null) return;

            Vector2 mapSize = minimapDisplayRect.rect.size;
            float halfW = mapSize.x * 0.44f;
            float halfH = mapSize.y * 0.44f;

            if (playerDotRect != null && playerTransform != null)
            {
                Vector3 vp = minimapCamera.WorldToViewportPoint(playerTransform.position);
                float px = Mathf.Clamp((vp.x - 0.5f) * mapSize.x, -halfW, halfW);
                float py = Mathf.Clamp((vp.y - 0.5f) * mapSize.y, -halfH, halfH);
                playerDotRect.anchoredPosition = new Vector2(px, py);
            }

            if (targetDotRect != null && passengerManager != null && passengerManager.ActiveTarget != null)
            {
                targetDotRect.gameObject.SetActive(true);
                Vector3 vp = minimapCamera.WorldToViewportPoint(passengerManager.ActiveTarget.position);
                float tx = Mathf.Clamp((vp.x - 0.5f) * mapSize.x, -halfW, halfW);
                float ty = Mathf.Clamp((vp.y - 0.5f) * mapSize.y, -halfH, halfH);
                targetDotRect.anchoredPosition = new Vector2(tx, ty);

                if (targetDotImage != null)
                {
                    targetDotImage.color = passengerManager.HasPassenger
                        ? new Color(0.18f, 0.85f, 1f, 1f)  // Cyan = Drop-off
                        : new Color(0.18f, 0.95f, 0.45f, 1f); // Green = Pickup
                }
            }
            else if (targetDotRect != null)
            {
                targetDotRect.gameObject.SetActive(false);
            }
        }

        public void SetTarget(Transform target)
        {
            playerTransform = target;
        }

        public void SetZoom(float size)
        {
            orthographicSize = Mathf.Max(8f, size);
            if (minimapCamera != null)
            {
                minimapCamera.orthographicSize = orthographicSize;
            }
        }
    }
}
