using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Ahmed Romdhane
    /// Waypoint-following AI for civilian cars and trucks across Levels 1-3.
    /// Includes front obstacle detection so traffic slows and stops cleanly.
    /// </summary>
    public class TrafficCarAI : MonoBehaviour
    {
        [Header("Route")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float turnSpeed = 5f;
        [SerializeField] private float waypointReachDistance = 0.35f;

        [Header("Obstacle Detection")]
        [SerializeField] private float raycastDistance = 2.5f;
        [SerializeField] private float stopDistance = 1.1f;
        [SerializeField] private float raycastOriginOffset = 0.6f;
        [SerializeField] private LayerMask obstacleLayers = ~0;

        private int currentIndex;
        private Rigidbody2D rb;
        private Collider2D ownCollider;
        private float currentSpeed;

        public int WaypointCount => waypoints != null ? waypoints.Length : 0;

        public void SetStartingWaypointIndex(int index)
        {
            if (waypoints == null || waypoints.Length == 0) return;
            currentIndex = ((index % waypoints.Length) + waypoints.Length) % waypoints.Length;
            Transform wp = waypoints[currentIndex];
            if (wp != null)
            {
                transform.position = wp.position;
                if (rb != null) rb.position = wp.position;
            }
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            ownCollider = GetComponent<Collider2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
            }
        }

        private void Update()
        {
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

        private void StepMovement(float dt)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                StopVehicle();
                return;
            }

            Transform target = waypoints[currentIndex];
            if (target == null)
            {
                AdvanceWaypoint();
                return;
            }

            Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
            Vector2 toTarget = (Vector2)target.position - currentPos;

            if (toTarget.sqrMagnitude <= waypointReachDistance * waypointReachDistance)
            {
                AdvanceWaypoint();
                target = waypoints[currentIndex];
                if (target == null)
                {
                    StopVehicle();
                    return;
                }
                toTarget = (Vector2)target.position - currentPos;
            }

            Vector2 desiredDir = toTarget.normalized;
            float targetAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg - 90f;
            float currentAngle = rb != null ? rb.rotation : transform.eulerAngles.z;
            float nextAngle = Mathf.LerpAngle(currentAngle, targetAngle, turnSpeed * dt);

            float targetSpeed = CalculateTargetSpeed();
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, moveSpeed * 4f * dt);

            if (rb != null)
            {
                rb.MoveRotation(nextAngle);
                Vector2 forward = new Vector2(-Mathf.Sin(nextAngle * Mathf.Deg2Rad), Mathf.Cos(nextAngle * Mathf.Deg2Rad));
                UnityCompat.SetVelocity(rb, forward * currentSpeed);
            }
            else
            {
                transform.rotation = Quaternion.Euler(0f, 0f, nextAngle);
                transform.position += transform.up * (currentSpeed * dt);
            }
        }

        private float CalculateTargetSpeed()
        {
            if (raycastDistance <= 0f) return moveSpeed;

            Vector2 forward = transform.up;
            Vector2 origin = (Vector2)transform.position + forward * raycastOriginOffset;

            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, forward, raycastDistance, obstacleLayers);
            float closestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hitCol = hits[i].collider;
                if (hitCol == null || hitCol == ownCollider || hitCol.isTrigger)
                {
                    continue;
                }

                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                }
            }

            if (closestDist <= stopDistance)
            {
                return 0f;
            }

            if (closestDist < raycastDistance)
            {
                float t = Mathf.InverseLerp(stopDistance, raycastDistance, closestDist);
                return moveSpeed * t;
            }

            return moveSpeed;
        }

        private void AdvanceWaypoint()
        {
            currentIndex = (currentIndex + 1) % waypoints.Length;
        }

        private void StopVehicle()
        {
            currentSpeed = 0f;
            if (rb != null)
            {
                UnityCompat.SetVelocity(rb, Vector2.zero);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 origin = transform.position + transform.up * raycastOriginOffset;
            Gizmos.DrawLine(origin, origin + transform.up * raycastDistance);

            if (waypoints == null || waypoints.Length == 0) return;

            Gizmos.color = Color.cyan;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                Gizmos.DrawSphere(waypoints[i].position, 0.2f);
                Transform next = waypoints[(i + 1) % waypoints.Length];
                if (next != null)
                {
                    Gizmos.DrawLine(waypoints[i].position, next.position);
                }
            }
        }
    }
}
