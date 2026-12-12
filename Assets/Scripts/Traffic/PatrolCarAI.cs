using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Ahmed Romdhane
    /// Level 3 Patrol/Police car AI: patrols waypoints until alerted, then chases the player taxi.
    /// </summary>
    public class PatrolCarAI : MonoBehaviour
    {
        [Header("Target & Patrol Route")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private float waypointReachDistance = 0.4f;

        [Header("Movement")]
        [SerializeField] private float patrolSpeed = 4.5f;
        [SerializeField] private float chaseSpeed = 6.5f;
        [SerializeField] private float turnSpeed = 6f;

        [Header("Detection & Combat")]
        [SerializeField] private float detectionRadius = 7f;
        [SerializeField] private float loseTargetRadius = 14f;
        [SerializeField] private float contactDamage = 20f;
        [SerializeField] private float damageCooldown = 1.25f;

        [Header("Audio")]
        [SerializeField] private AudioClip sirenClip;
        [SerializeField] private float sirenInterval = 3f;

        public bool IsChasing { get; private set; }

        private int currentWaypointIndex;
        private Rigidbody2D rb;
        private float lastDamageTime = -999f;
        private float lastSirenTime = -999f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
            }
        }

        private void Start()
        {
            TryResolvePlayerTarget();
        }

        private void Update()
        {
            if (playerTarget == null)
            {
                TryResolvePlayerTarget();
            }

            UpdateChaseState();

            if (rb == null)
            {
                StepMovement(Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            if (rb != null)
            {
                StepMovement(Time.fixedDeltaTime);
            }
        }

        public void AlertPatrol()
        {
            if (!IsChasing)
            {
                IsChasing = true;
                PlaySirenIfReady(force: true);
            }
        }

        private void TryResolvePlayerTarget()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTarget = playerObj.transform;
            }
        }

        private void UpdateChaseState()
        {
            if (playerTarget == null) return;

            float sqrDist = ((Vector2)playerTarget.position - (Vector2)transform.position).sqrMagnitude;

            if (!IsChasing && sqrDist <= detectionRadius * detectionRadius)
            {
                AlertPatrol();
            }
            else if (IsChasing)
            {
                if (loseTargetRadius > detectionRadius && sqrDist > loseTargetRadius * loseTargetRadius)
                {
                    IsChasing = false;
                }
                else
                {
                    PlaySirenIfReady(force: false);
                }
            }
        }

        private void StepMovement(float dt)
        {
            Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
            Vector2 destination;
            float speed;

            if (IsChasing && playerTarget != null)
            {
                destination = playerTarget.position;
                speed = chaseSpeed;
            }
            else if (patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
                Transform wp = patrolWaypoints[currentWaypointIndex];
                if (wp == null)
                {
                    currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
                    StopVehicle();
                    return;
                }

                if (((Vector2)wp.position - currentPos).sqrMagnitude <= waypointReachDistance * waypointReachDistance)
                {
                    currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
                    wp = patrolWaypoints[currentWaypointIndex];
                    if (wp == null)
                    {
                        StopVehicle();
                        return;
                    }
                }

                destination = wp.position;
                speed = patrolSpeed;
            }
            else
            {
                StopVehicle();
                return;
            }

            Vector2 toDest = destination - currentPos;
            if (toDest.sqrMagnitude < 0.0001f)
            {
                StopVehicle();
                return;
            }

            Vector2 desiredDir = toDest.normalized;
            float targetAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg - 90f;
            float currentAngle = rb != null ? rb.rotation : transform.eulerAngles.z;
            float nextAngle = Mathf.LerpAngle(currentAngle, targetAngle, turnSpeed * dt);

            if (rb != null)
            {
                rb.MoveRotation(nextAngle);
                Vector2 forward = new Vector2(-Mathf.Sin(nextAngle * Mathf.Deg2Rad), Mathf.Cos(nextAngle * Mathf.Deg2Rad));
                rb.linearVelocity = forward * speed;
            }
            else
            {
                transform.rotation = Quaternion.Euler(0f, 0f, nextAngle);
                transform.position += transform.up * (speed * dt);
            }
        }

        private void StopVehicle()
        {
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        private void PlaySirenIfReady(bool force)
        {
            if (AudioManager.Instance == null) return;
            if (!force && Time.time - lastSirenTime < sirenInterval) return;

            if (sirenClip != null)
            {
                AudioManager.Instance.PlaySFX(sirenClip, 0.75f);
            }
            else
            {
                AudioManager.Instance.PlaySiren();
            }

            lastSirenTime = Time.time;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryDamagePlayer(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamagePlayer(collision.collider);
        }

        private void TryDamagePlayer(Collider2D other)
        {
            if (other == null || !other.CompareTag("Player")) return;

            AlertPatrol();

            if (Time.time - lastDamageTime < damageCooldown) return;

            CarHealth carHealth = other.GetComponent<CarHealth>();
            if (carHealth == null)
            {
                carHealth = other.GetComponentInParent<CarHealth>();
            }

            if (carHealth != null)
            {
                carHealth.TakeDamage(contactDamage);
                lastDamageTime = Time.time;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            if (loseTargetRadius > detectionRadius)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
                Gizmos.DrawWireSphere(transform.position, loseTargetRadius);
            }

            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;

            Gizmos.color = Color.blue;
            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                if (patrolWaypoints[i] == null) continue;
                Gizmos.DrawSphere(patrolWaypoints[i].position, 0.2f);
                Transform next = patrolWaypoints[(i + 1) % patrolWaypoints.Length];
                if (next != null)
                {
                    Gizmos.DrawLine(patrolWaypoints[i].position, next.position);
                }
            }
        }
    }
}
