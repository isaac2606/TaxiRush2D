using System;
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

        public float CurrentHealth { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;

        public event Action<float> OnHealthChanged;
        public event Action OnCarDestroyed;

        private void Awake()
        {
            CurrentHealth = maxHealth;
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
    }
}
