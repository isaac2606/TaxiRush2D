using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Smoothly follows the player taxi with a top-down orthographic minimap camera
    /// that outputs to a RenderTexture displayed on the HUD RawImage.
    /// </summary>
    public class MinimapController : MonoBehaviour
    {
        [Header("Target & Camera Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private float cameraZOffset = -20f;
        [SerializeField] private float orthographicSize = 26f;
        [SerializeField] private bool followSmoothly = true;
        [SerializeField] private float followSpeed = 12f;
        [SerializeField] private bool lockNorthUp = true;
        [SerializeField] private Color minimapBackground = new Color(0.22f, 0.27f, 0.34f, 1f);

        [Header("Radar Markers")]
        [SerializeField] private bool showRadarMarkers = true;
        [SerializeField] private float playerMarkerScale = 2.6f;
        [SerializeField] private float targetMarkerScale = 3.0f;

        private Camera minimapCamera;
        private PassengerManager passengerManager;
        private Transform playerMarker;
        private Transform targetMarker;
        private SpriteRenderer targetMarkerRenderer;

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
            if (playerTransform == null)
            {
                TaxiController taxi = FindFirstObjectByType<TaxiController>();
                if (taxi != null)
                {
                    playerTransform = taxi.transform;
                }
                else
                {
                    GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                    if (playerObj != null) playerTransform = playerObj.transform;
                }
            }

            passengerManager = FindFirstObjectByType<PassengerManager>();

            if (showRadarMarkers)
            {
                CreateRadarMarkers();
            }
        }

        private void CreateRadarMarkers()
        {
            int minimapLayer = LayerMask.NameToLayer("MinimapOnly");
            Sprite dotSprite = CreateCircleSprite(32);

            if (playerTransform != null)
            {
                GameObject pObj = new GameObject("MinimapPlayerMarker");
                if (minimapLayer != -1)
                {
                    pObj.layer = minimapLayer;
                }
                SpriteRenderer sr = pObj.AddComponent<SpriteRenderer>();
                sr.sprite = dotSprite;
                sr.color = new Color(1f, 0.86f, 0.12f, 1f); // Bright taxi yellow
                sr.sortingOrder = 50;
                pObj.transform.localScale = Vector3.one * playerMarkerScale;
                playerMarker = pObj.transform;
            }

            GameObject tObj = new GameObject("MinimapTargetMarker");
            if (minimapLayer != -1)
            {
                tObj.layer = minimapLayer;
            }
            targetMarkerRenderer = tObj.AddComponent<SpriteRenderer>();
            targetMarkerRenderer.sprite = dotSprite;
            targetMarkerRenderer.color = new Color(0.18f, 0.95f, 0.45f, 1f); // Bright green pickup
            targetMarkerRenderer.sortingOrder = 51;
            tObj.transform.localScale = Vector3.one * targetMarkerScale;
            tObj.SetActive(false);
            targetMarker = tObj.transform;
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
                        bool isBorder = distSq >= radiusSq * 0.72f;
                        tex.SetPixel(x, y, isBorder ? new Color(0.08f, 0.10f, 0.14f, 1f) : Color.white);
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

                if (playerMarker != null)
                {
                    playerMarker.position = new Vector3(playerTransform.position.x, playerTransform.position.y, -1f);
                }
            }

            if (targetMarker != null && passengerManager != null)
            {
                if (passengerManager.ActiveTarget != null)
                {
                    targetMarker.gameObject.SetActive(true);
                    targetMarker.position = new Vector3(
                        passengerManager.ActiveTarget.position.x,
                        passengerManager.ActiveTarget.position.y,
                        -1f
                    );
                    if (targetMarkerRenderer != null)
                    {
                        targetMarkerRenderer.color = passengerManager.HasPassenger
                            ? new Color(0.18f, 0.85f, 1f, 1f)  // Cyan for Drop-Off
                            : new Color(0.18f, 0.95f, 0.45f, 1f); // Green for Pickup
                    }
                }
                else
                {
                    targetMarker.gameObject.SetActive(false);
                }
            }
        }

        public void SetTarget(Transform target)
        {
            playerTransform = target;
        }

        public void SetZoom(float size)
        {
            orthographicSize = Mathf.Max(4f, size);
            if (minimapCamera != null)
            {
                minimapCamera.orthographicSize = orthographicSize;
            }
        }
    }
}
