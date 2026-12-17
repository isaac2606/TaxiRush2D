using UnityEngine;

namespace TaxiRush2D
{
    public class CameraFollow : MonoBehaviour
    {
        public static CameraFollow Instance { get; private set; }

        [Header("Camera Settings")]
        [SerializeField] private Transform target;
        [SerializeField] private float smoothSpeed = 6f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -10f);
        [SerializeField] private float lookAheadFactor = 0.28f;
        [SerializeField] private float maxLookAheadDistance = 2.8f;

        private Rigidbody2D targetRb;
        private float shakeRemaining;
        private float shakeMagnitude;
        private Vector3 currentLookAhead;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void TriggerShake(float duration = 0.22f, float magnitude = 0.30f)
        {
            shakeRemaining = Mathf.Max(shakeRemaining, duration);
            shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
                else return;
            }

            if (targetRb == null)
            {
                targetRb = target.GetComponent<Rigidbody2D>();
            }

            Vector3 desiredLookAhead = Vector3.zero;
            if (targetRb != null)
            {
                Vector2 vel = UnityCompat.GetVelocity(targetRb);
                if (vel.sqrMagnitude > 0.25f)
                {
                    Vector2 lead = Vector2.ClampMagnitude(vel * lookAheadFactor, maxLookAheadDistance);
                    desiredLookAhead = new Vector3(lead.x, lead.y, 0f);
                }
            }

            currentLookAhead = Vector3.Lerp(currentLookAhead, desiredLookAhead, 4f * Time.deltaTime);
            Vector3 desiredPosition = target.position + offset + currentLookAhead;
            Vector3 smoothed = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);

            if (shakeRemaining > 0f)
            {
                shakeRemaining -= Time.deltaTime;
                Vector2 jitter = Random.insideUnitCircle * shakeMagnitude;
                smoothed.x += jitter.x;
                smoothed.y += jitter.y;
                if (shakeRemaining <= 0f) shakeMagnitude = 0f;
            }

            transform.position = smoothed;
        }
    }
}
