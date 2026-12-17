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

        public float CurrentHealth { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;

        public event Action<float> OnHealthChanged;
        public event Action OnCarDestroyed;

        private void Awake()
        {
            CurrentHealth = maxHealth;
            cachedRenderers = GetComponentsInChildren<SpriteRenderer>();
            originalColors = new Color[cachedRenderers.Length];
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                originalColors[i] = cachedRenderers[i].color;
            }
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(HealthNormalized);
        }

        public void TakeDamage(float amount)
        {
            if (CurrentHealth <= 0f || amount <= 0f) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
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
            float damage = Mathf.Min(28f, impactSpeed * damagePerSpeedUnit);

            TakeDamage(damage);

            AudioManager.Instance?.PlayCrash();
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
