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
        [SerializeField] private float acceleration = 22f;
        [SerializeField] private float reverseAcceleration = 14f;
        [SerializeField] private float maxSpeed = 10f;
        [SerializeField] private float maxReverseSpeed = 4.5f;
        [SerializeField] private float turnSpeed = 220f;
        [SerializeField] private float driftFactor = 0.72f;
        [SerializeField] private float coastDrag = 4.5f;

        [Header("Nitro Boost")]
        [SerializeField] private float nitroMultiplier = 1.55f;
        [SerializeField] private float maxNitro = 100f;
        [SerializeField] private float nitroDrainRate = 28f;
        [SerializeField] private float nitroRechargeRate = 14f;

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
            UnityCompat.SetAngularDrag(rb, 6f);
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

            bool isNitroActive = nitroInput
                                && currentNitro > 0f
                                && moveInput > 0f;

            if (isNitroActive)
            {
                currentNitro = Mathf.Max(0f, currentNitro - nitroDrainRate * Time.fixedDeltaTime);
            }
            else
            {
                currentNitro = Mathf.Min(maxNitro, currentNitro + nitroRechargeRate * Time.fixedDeltaTime);
            }

            NotifyNitroChanged(previousNitro);

            Vector2 forward = transform.up;
            float forwardSpeed = Vector2.Dot(UnityCompat.GetVelocity(rb), forward);

            // Responsive arcade acceleration, braking, and coasting stop
            if (Mathf.Abs(moveInput) > 0.05f)
            {
                UnityCompat.SetLinearDrag(rb, 0.8f);
                float accel = moveInput > 0f ? acceleration : reverseAcceleration;
                if (isNitroActive) accel *= nitroMultiplier;

                // Extra braking power when pressing opposite direction
                if ((moveInput > 0f && forwardSpeed < -0.2f) || (moveInput < 0f && forwardSpeed > 0.2f))
                {
                    accel *= 2.2f;
                }

                rb.AddForce(forward * (moveInput * accel), ForceMode2D.Force);
            }
            else
            {
                UnityCompat.SetLinearDrag(rb, coastDrag);
                if (UnityCompat.GetVelocity(rb).sqrMagnitude < 0.04f)
                {
                    UnityCompat.SetVelocity(rb, Vector2.zero);
                }
            }

            // Clamp forward & reverse speed cleanly
            float activeMaxFwd = isNitroActive ? maxSpeed * nitroMultiplier : maxSpeed;
            forwardSpeed = Vector2.Dot(UnityCompat.GetVelocity(rb), forward);
            float clampedForward = Mathf.Clamp(forwardSpeed, -maxReverseSpeed, activeMaxFwd);

            // Tight arcade lateral grip (reduces ice-skating drift)
            Vector2 right = transform.right;
            float lateralSpeed = Vector2.Dot(UnityCompat.GetVelocity(rb), right) * driftFactor;
            UnityCompat.SetVelocity(rb, forward * clampedForward + right * lateralSpeed);

            // Crisp arcade steering (works smoothly even at low speeds)
            float speed = UnityCompat.GetVelocity(rb).magnitude;
            if (speed > 0.15f && Mathf.Abs(steerInput) > 0.05f)
            {
                float steerFactor = Mathf.Clamp(speed / 3f, 0.45f, 1f);
                float directionFactor = forwardSpeed < -0.1f ? -1f : 1f;
                float rotationAmount = -steerInput * turnSpeed * steerFactor * directionFactor * Time.fixedDeltaTime;
                rb.MoveRotation(rb.rotation + rotationAmount);
            }
        }

        public void AddNitro(float amount)
        {
            currentNitro = Mathf.Clamp(currentNitro + amount, 0f, maxNitro);
            OnNitroChanged?.Invoke(NitroNormalized);
        }
    }
}
