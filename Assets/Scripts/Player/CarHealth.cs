using System;
using System.Collections;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Yasmine Ben Daoud
    /// Tracks taxi durability/HP, applies crash damage, handles repair pickups, and triggers Game Over at 0 HP.
    /// </summary>
    public class CarHealth : MonoBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("Crash Settings")]
        [SerializeField] private float minCrashSpeed = 3.2f;
        [SerializeField] private float damagePerSpeedUnit = 2.2f;
        [SerializeField] private float crashCooldownSeconds = 0.45f;

        private float lastCrashTime = -10f;
        private SpriteRenderer[] cachedRenderers;
        private Color[] originalColors;
        private Coroutine flashRoutine;
        private Texture2D sharedSparkTexture;
        private Sprite sharedSparkSprite;
        [SerializeField] private ParticleSystem lowHealthSmoke;

        public float CurrentHealth { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;

        public event Action<float> OnHealthChanged;
        public event Action OnCarDestroyed;

        private void UpdateLowHealthSmoke()
        {
            if (lowHealthSmoke == null) return;

            if (HealthNormalized <= 0.30f)
            {
                if (!lowHealthSmoke.isPlaying)
                    lowHealthSmoke.Play();
            }
            else
            {
                if (lowHealthSmoke.isPlaying)
                    lowHealthSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void Awake()
        {
            CurrentHealth = maxHealth;
            cachedRenderers = GetComponentsInChildren<SpriteRenderer>();
            originalColors = new Color[cachedRenderers.Length];
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                originalColors[i] = cachedRenderers[i].color;
            }
            EnsureSharedSparkSprite();
        }

        private void EnsureSharedSparkSprite()
        {
            if (sharedSparkSprite != null) return;
            sharedSparkTexture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color[] c = new Color[16];
            for (int k = 0; k < 16; k++) c[k] = Color.white;
            sharedSparkTexture.SetPixels(c);
            sharedSparkTexture.Apply();
            sharedSparkSprite = Sprite.Create(sharedSparkTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
        }

        private void OnDestroy()
        {
            if (sharedSparkSprite != null) Destroy(sharedSparkSprite);
            if (sharedSparkTexture != null) Destroy(sharedSparkTexture);
        }

        private void Start()
        {
            UpdateLowHealthSmoke();
            OnHealthChanged?.Invoke(HealthNormalized);
        }

        public void TakeDamage(float amount)
        {
            if (CurrentHealth <= 0f || amount <= 0f) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            GameManager.Instance?.RecordDamage(amount);
            UpdateLowHealthSmoke();
            OnHealthChanged?.Invoke(HealthNormalized);
            CameraFollow.Instance?.TriggerShake(0.20f, Mathf.Clamp(amount * 0.015f, 0.14f, 0.42f));
            TriggerDamageFlash();

            if (CurrentHealth <= 0f)
            {
                OnCarDestroyed?.Invoke();
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TriggerLose("Your taxi broke down!");
                }
            }
        }

        public void Heal(float amount)
        {
            if (CurrentHealth <= 0f || amount <= 0f)
            {
                return;
            }

            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            UpdateLowHealthSmoke();
            OnHealthChanged?.Invoke(HealthNormalized);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (CurrentHealth <= 0f || Time.time - lastCrashTime < crashCooldownSeconds)
            {
                return;
            }

            // TestingTable T08: PatrolCarAI applies its own controlled contactDamage with cooldown.
            if (collision.collider != null && collision.collider.GetComponentInParent<PatrolCarAI>() != null)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;

            if (impactSpeed < minCrashSpeed)
            {
                return;
            }

            lastCrashTime = Time.time;
            float damage = Mathf.Min(25f, impactSpeed * damagePerSpeedUnit);

            TakeDamage(damage);
            GameManager.Instance?.DeductFare(10);
            UnityCompat.FindFirst<PassengerManager>()?.NotifyCrash();
            Vector3 hitPos = collision.contactCount > 0 ? (Vector3)collision.GetContact(0).point : transform.position;
            SpawnCrashSparks(hitPos);
            SpawnCrashPenaltyPopup(hitPos, 10);

            AudioManager.Instance?.PlayCrash();
        }

        private void SpawnCrashPenaltyPopup(Vector3 hitPos, int penalty)
        {
            GameObject popup = new GameObject("CrashPenaltyPopup");
            popup.transform.position = new Vector3(hitPos.x, hitPos.y + 0.9f, 0f);

            TextMesh textMesh = popup.AddComponent<TextMesh>();
            textMesh.text = $"-${penalty} CRASH";
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.fontSize = 44;
            textMesh.characterSize = 0.08f;
            textMesh.color = new Color(1f, 0.25f, 0.22f, 1f);

            MeshRenderer mr = popup.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 26;

            StartCoroutine(AnimateCrashPopup(popup, textMesh, textMesh.color));
        }

        private static IEnumerator AnimateCrashPopup(GameObject popup, TextMesh textMesh, Color initialColor)
        {
            const float duration = 0.78f;
            float elapsed = 0f;
            while (elapsed < duration && popup != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / duration);
                popup.transform.position += Vector3.up * (dt * 1.1f);
                if (textMesh != null)
                {
                    textMesh.color = new Color(initialColor.r, initialColor.g, initialColor.b, 1f - t);
                }
                yield return null;
            }
            if (popup != null) Destroy(popup);
        }

        private void SpawnCrashSparks(Vector3 hitPos)
        {
            EnsureSharedSparkSprite();
            for (int i = 0; i < 8; i++)
            {
                GameObject spark = new GameObject("CrashSpark");
                spark.transform.position = hitPos;
                SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 14;
                sr.sprite = sharedSparkSprite;
                sr.color = (i % 2 == 0) ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(1f, 0.45f, 0.12f, 1f);
                spark.transform.localScale = Vector3.one * 0.65f;
                StartCoroutine(AnimateSpark(spark, sr));
            }
        }

        private IEnumerator AnimateSpark(GameObject spark, SpriteRenderer sr)
        {
            Vector3 vel = (Vector3)(UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3.5f, 7.5f));
            float elapsed = 0f;
            const float life = 0.28f;
            while (elapsed < life && spark != null)
            {
                elapsed += Time.deltaTime;
                spark.transform.position += vel * Time.deltaTime;
                vel *= 0.90f;
                Color col = sr.color;
                col.a = 1f - (elapsed / life);
                sr.color = col;
                yield return null;
            }
            if (spark != null) Destroy(spark);
        }

        private void TriggerDamageFlash()
        {
            if (!gameObject.activeInHierarchy || cachedRenderers == null || cachedRenderers.Length == 0) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(DamageFlashCoroutine());
        }

        private IEnumerator DamageFlashCoroutine()
        {
            Color hitColor = new Color(1f, 0.35f, 0.35f, 1f);
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].color = hitColor;
            }

            yield return new WaitForSeconds(0.14f);

            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].color = originalColors[i];
            }
            flashRoutine = null;
        }
    }
}
