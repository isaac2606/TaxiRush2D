using System;
using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Yasmine Ben Daoud
    /// Top-down 2D taxi driving controller: acceleration, steering/drift feel, and Nitro Boost.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TaxiController : MonoBehaviour
    {
        [Header("Driving Settings")]
        [SerializeField] private float acceleration = 10f;
        [SerializeField] private float maxSpeed = 8f;
        [SerializeField] private float turnSpeed = 200f;
        [SerializeField] private float driftFactor = 0.92f;

        [Header("Nitro Boost")]
        [SerializeField] private float nitroMultiplier = 1.6f;
        [SerializeField] private float maxNitro = 100f;
        [SerializeField] private float nitroDrainRate = 25f;
        [SerializeField] private float nitroRechargeRate = 12f;

        private Rigidbody2D rb;
        private float currentNitro;

        // Cached player input
        private float moveInput;
        private float steerInput;
        private bool nitroInput;

        public float NitroNormalized => maxNitro > 0f ? currentNitro / maxNitro : 0f;
        public event Action<float> OnNitroChanged;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            currentNitro = maxNitro;
        }

        private void Start()
        {
            OnNitroChanged?.Invoke(NitroNormalized);
        }

        private void NotifyNitroChanged(float previousNitro)
        {
            if (!Mathf.Approximately(previousNitro, currentNitro))
            {
                OnNitroChanged?.Invoke(NitroNormalized);
            }
        }

        private void Update()
        {
            moveInput = Input.GetAxisRaw("Vertical");
            steerInput = Input.GetAxisRaw("Horizontal");

            nitroInput = Input.GetKey(KeyCode.LeftShift)
                        || Input.GetKey(KeyCode.RightShift)
                        || Input.GetKey(KeyCode.Space);
        }

        private void FixedUpdate()
        {
            float previousNitro = currentNitro;

            // Determine whether Nitro is actively boosting.
            bool isNitroActive = nitroInput
                                && currentNitro > 0f
                                && moveInput > 0f;

            // Apply acceleration and Nitro multiplier.
            float currentAcceleration = acceleration;

            if (isNitroActive)
            {
                currentAcceleration *= nitroMultiplier;
                currentNitro = Mathf.Max(
                    0f,
                    currentNitro - nitroDrainRate * Time.fixedDeltaTime
                );
            }
            else
            {
                currentNitro = Mathf.Min(
                    maxNitro,
                    currentNitro + nitroRechargeRate * Time.fixedDeltaTime
                );
            }

            // Notify listeners about Nitro changes.
            NotifyNitroChanged(previousNitro);

            // Accelerate forward or reverse.
            Vector2 forwardDirection = transform.up;

            if (moveInput != 0f)
            {
                rb.AddForce(
                    forwardDirection * moveInput * currentAcceleration,
                    ForceMode2D.Force
                );
            }

            // Limit the taxi's maximum speed.
            float currentMaxSpeed = isNitroActive
                ? maxSpeed * nitroMultiplier
                : maxSpeed;

            if (rb.linearVelocity.magnitude > currentMaxSpeed)
            {
                rb.linearVelocity =
                    rb.linearVelocity.normalized * currentMaxSpeed;
            }

            // Apply steering based on current speed.
            float speedFactor = Mathf.Clamp01(
                rb.linearVelocity.magnitude / maxSpeed
            );

            float directionFactor = moveInput < 0f ? -1f : 1f;

            float rotationAmount = -steerInput
                                * turnSpeed
                                * speedFactor
                                * directionFactor
                                * Time.fixedDeltaTime;

            rb.MoveRotation(rb.rotation + rotationAmount);

            // Reduce sideways sliding while preserving forward movement.
            Vector2 forwardVelocity = transform.up
                * Vector2.Dot(rb.linearVelocity, transform.up);

            Vector2 lateralVelocity = transform.right
                * Vector2.Dot(rb.linearVelocity, transform.right);

            rb.linearVelocity = forwardVelocity
                                + lateralVelocity * driftFactor;
        }

        public void AddNitro(float amount)
        {
            currentNitro = Mathf.Clamp(currentNitro + amount, 0f, maxNitro);
            OnNitroChanged?.Invoke(NitroNormalized);
        }
    }
}
