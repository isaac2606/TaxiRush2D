using System.Collections;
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
        [SerializeField] private float arcadeBaseOrthoSize = 10.5f;

        private Camera cachedCamera;
        private float baseOrthoSize = 10.5f;
        private Rigidbody2D targetRb;
        private TaxiController targetTaxi;
        private float shakeDuration = 0.22f;
        private float shakeRemaining;
        private float shakeMagnitude;
        private Vector3 currentLookAhead;
        private Coroutine hitstopRoutine;

        private void Awake()
        {
            Instance = this;
            cachedCamera = GetComponent<Camera>();
            if (cachedCamera != null && cachedCamera.orthographic)
            {
                baseOrthoSize = arcadeBaseOrthoSize;
                cachedCamera.orthographicSize = baseOrthoSize;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void TriggerShake(float duration = 0.22f, float magnitude = 0.30f)
        {
            if (duration > shakeRemaining)
            {
                shakeDuration = Mathf.Max(0.01f, duration);
                shakeRemaining = duration;
            }
            shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        }

        /// <summary>
        /// Brief arcade impact freeze-frame, guarded so it never unpauses a paused or ended game.
        /// </summary>
        public void TriggerHitstop(float duration = 0.045f)
        {
            if (Time.timeScale <= 0f || duration <= 0f) return;
            if (SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsPaused) return;
            if (hitstopRoutine != null) StopCoroutine(hitstopRoutine);
            hitstopRoutine = StartCoroutine(HitstopCoroutine(duration));
        }

        private IEnumerator HitstopCoroutine(float duration)
        {
            float prevScale = Time.timeScale;
            if (prevScale <= 0f)
            {
                hitstopRoutine = null;
                yield break;
            }

            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(duration);

            bool isPaused = SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsPaused;
            bool gameInactive = GameManager.Instance != null && !GameManager.Instance.IsGameActive;
            if (!isPaused && !gameInactive)
            {
                Time.timeScale = 1f;
            }
            hitstopRoutine = null;
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) target = player.transform;
                else return;
            }

            if (targetRb == null) targetRb = target.GetComponent<Rigidbody2D>();
            if (targetTaxi == null) targetTaxi = target.GetComponent<TaxiController>();

            Vector3 desiredLookAhead = Vector3.zero;
            float speedRatio = 0f;
            bool isNitro = false;
            if (targetRb != null)
            {
                Vector2 vel = UnityCompat.GetVelocity(targetRb);
                float speed = vel.magnitude;
                if (vel.sqrMagnitude > 0.25f)
                {
                    Vector2 lead = Vector2.ClampMagnitude(vel * lookAheadFactor, maxLookAheadDistance);
                    desiredLookAhead = new Vector3(lead.x, lead.y, 0f);
                }
                if (targetTaxi != null)
                {
                    speedRatio = Mathf.Clamp01(speed / Mathf.Max(1f, targetTaxi.MaxSpeed));
                    isNitro = targetTaxi.IsUsingNitro;
                }
            }

            // Dynamic speed + Nitro zoom (capped tighter so taxi stays chunky & readable)
            if (cachedCamera != null && cachedCamera.orthographic)
            {
                float targetOrtho = baseOrthoSize + (speedRatio * 0.80f) + (isNitro ? 0.60f : 0f);
                cachedCamera.orthographicSize = Mathf.Lerp(cachedCamera.orthographicSize, targetOrtho, Time.deltaTime * 3.5f);
            }

            currentLookAhead = Vector3.Lerp(currentLookAhead, desiredLookAhead, 4f * Time.deltaTime);
            Vector3 desiredPosition = target.position + offset + currentLookAhead;
            Vector3 smoothed = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);

            if (shakeRemaining > 0f)
            {
                shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.deltaTime);
                float decay = shakeDuration > 0f ? (shakeRemaining / shakeDuration) : 0f;
                float amp = shakeMagnitude * decay * decay;
                Vector2 jitter = Random.insideUnitCircle * amp;
                smoothed.x += jitter.x;
                smoothed.y += jitter.y;
                if (shakeRemaining <= 0f) shakeMagnitude = 0f;
            }

            transform.position = smoothed;
        }
    }
}
