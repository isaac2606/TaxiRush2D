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
            // TODO (Yasmine Ben Daoud): Apply acceleration, reverse,
            // steering, drift damping, and Nitro using the cached input values.
        }

        public void AddNitro(float amount)
        {
            currentNitro = Mathf.Clamp(currentNitro + amount, 0f, maxNitro);
            OnNitroChanged?.Invoke(NitroNormalized);
        }
    }
}
