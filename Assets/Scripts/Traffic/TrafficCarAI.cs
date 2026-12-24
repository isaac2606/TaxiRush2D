using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Ahmed Romdhane
    /// Waypoint-following AI for civilian cars and trucks across Levels 1-3.
    /// Features front + whisker obstacle detection, nose-to-nose deadlock recovery,
    /// varied vehicle cruise speeds, and subtle rear brake-light glow when slowing down.
    /// </summary>
    public class TrafficCarAI : MonoBehaviour
    {
        [Header("Route & Speed")]
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float moveSpeed = 4.6f;
        [SerializeField, Range(0f, 0.35f)] private float speedVariance = 0.12f;
        [SerializeField] private float turnSpeed = 6f;
        [SerializeField] private float waypointReachDistance = 0.45f;

        [Header("Obstacle Detection & Deadlock Recovery")]
        [SerializeField] private float raycastDistance = 2.4f;
        [SerializeField] private float stopDistance = 0.85f;
        [SerializeField] private float raycastOriginOffset = 0.9f;
        [SerializeField] private float whiskerAngle = 28f;
        [SerializeField] private float yieldBeforeRecoverTime = 0.35f;
        [SerializeField] private float recoveryDuration = 0.80f;
        [SerializeField] private LayerMask obstacleLayers = ~0;

        [Header("Brake Lights")]
        [SerializeField] private bool enableBrakeLights = true;
        [SerializeField] private Color brakeLightColor = new Color(1f, 0.12f, 0.08f, 1f);

        private int currentIndex;
        private Rigidbody2D rb;
        private Collider2D ownCollider;
        private float effectiveMoveSpeed;
        private float currentSpeed;
        private bool isBraking;

        // Deadlock / stuck recovery state
        private float blockedTimer;
        private float recoveryTimer;
        private float reverseTimer;
        private float avoidSteerBias;
        private int recoverySide = 1;
        private Vector2 lastProgressPos;
        private float progressCheckTimer;
        private float collisionCooldown;

        // Brake-light visuals
        private SpriteRenderer leftBrakeLight;
        private SpriteRenderer rightBrakeLight;
        private Texture2D brakeLightTex;
        private Sprite brakeLightSprite;
        private float brakeLightAlpha;
        private float idleTailLightAlpha;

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
                lastProgressPos = wp.position;
            }
        }

        private static readonly Color[] UrbanSedanPalette =
        {
            Color.white,
            new Color(0.84f, 0.88f, 0.94f, 1f), // Silver-blue
            new Color(0.92f, 0.42f, 0.36f, 1f), // Crimson
            new Color(0.45f, 0.72f, 0.92f, 1f), // Sky blue
            new Color(0.76f, 0.72f, 0.64f, 1f), // Champagne
            new Color(0.66f, 0.68f, 0.74f, 1f)  // Slate gray
        };

        private void Awake()
        {
            // Safeguard: strip any accidental 3D X/Y rotation so 2D sprites never render squished
            transform.rotation = Quaternion.Euler(0f, 0f, transform.eulerAngles.z);
            rb = GetComponent<Rigidbody2D>();
            ownCollider = GetComponent<Collider2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
            }
        }

        private void Start()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool isNight = sceneName.Contains("Level3") || sceneName.Contains("Night");
            bool isDowntown = sceneName.Contains("Level2") || sceneName.Contains("Downtown");
            float levelSpeedMult = isNight ? 1.28f : (isDowntown ? 1.08f : 0.84f);

            // Give each vehicle a natural cruise speed variation scaled by level difficulty
            float factor = 1f + Random.Range(-speedVariance, speedVariance);
            effectiveMoveSpeed = Mathf.Max(2.0f, moveSpeed * factor * levelSpeedMult);
            lastProgressPos = rb != null ? rb.position : (Vector2)transform.position;

            idleTailLightAlpha = isNight ? 0.28f : 0.05f;

            // Phase 2.4: Apply curated urban palette tint to civilian sedans (leave trucks untinted)
            if (!gameObject.name.ToLowerInvariant().Contains("truck"))
            {
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    int colorIdx = Mathf.Abs(gameObject.GetInstanceID()) % UrbanSedanPalette.Length;
                    sr.color = UrbanSedanPalette[colorIdx];
                }
            }

            if (enableBrakeLights)
            {
                CreateBrakeLightOverlays();
            }

            TaxiController.OnHornHonked += HandleHornHonked;
        }

        private void OnDestroy()
        {
            TaxiController.OnHornHonked -= HandleHornHonked;
            if (brakeLightSprite != null) Destroy(brakeLightSprite);
            if (brakeLightTex != null) Destroy(brakeLightTex);
        }

        private void HandleHornHonked(Vector3 hornPos)
        {
            Vector2 delta = (Vector2)transform.position - (Vector2)hornPos;
            if (delta.sqrMagnitude > 5.5f * 5.5f || delta.sqrMagnitude < 0.2f) return;
            if (currentSpeed > effectiveMoveSpeed * 0.45f) return;

            // Gently nudge stopped/slow civilian car outward and react audibly/visually
            avoidSteerBias = ((transform.root.GetInstanceID() & 1) == 0 ? 1f : -1f) * 26f;
            recoveryTimer = Mathf.Max(recoveryTimer, 0.45f);
            WorldPopup.Show(transform.position + Vector3.up * 0.8f, "HEY!", new Color(1f, 0.86f, 0.32f, 1f), 0.85f);
            AudioManager.Instance?.PlayScare();
        }

        private void Update()
        {
            if (collisionCooldown > 0f) collisionCooldown -= Time.deltaTime;
            UpdateBrakeLights(Time.deltaTime);
            if (rb == null)
            {
                StepMovement(Time.deltaTime);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleVehicleOrObstacleCollision(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleVehicleOrObstacleCollision(collision);
        }

        private void HandleVehicleOrObstacleCollision(Collision2D collision)
        {
            if (collision == null) return;
            Collider2D other = collision.collider;
            if (other == null) return;
            if (other.CompareTag("Player") || other.GetComponentInParent<TaxiController>() != null) return;

            TrafficCarAI otherTraffic = other.GetComponentInParent<TrafficCarAI>();
            PatrolCarAI otherPatrol = other.GetComponentInParent<PatrolCarAI>();
            bool isOtherCar = otherTraffic != null || otherPatrol != null;

            // Break head-on or persistent AI-vs-AI locks cleanly without swerving into buildings
            if (isOtherCar && ownCollider != null && !Physics2D.GetIgnoreCollision(ownCollider, other))
            {
                Transform otherRoot = otherTraffic != null ? otherTraffic.transform : otherPatrol.transform;
                bool isHeadOn = Vector2.Dot(transform.up, otherRoot.up) < -0.20f;
                if (isHeadOn || collisionCooldown > 0f || recoveryTimer > 0.15f)
                {
                    StartCoroutine(TemporarilyIgnoreVehicleCollision(other, 1.4f));
                    blockedTimer = 0f;
                    return;
                }
            }

            if (collisionCooldown > 0f || recoveryTimer > 0.15f) return;

            Vector2 toOther = (Vector2)other.bounds.center - (Vector2)transform.position;
            float sideDot = Vector2.Dot(toOther, transform.right);
            int awaySide = sideDot >= 0f ? -1 : 1; // negative recoverySide steers left, positive steers right

            recoverySide = awaySide;
            recoveryTimer = recoveryDuration;

            if (isOtherCar)
            {
                int otherId = other.transform.root.GetInstanceID();
                bool thisYields = transform.root.GetInstanceID() < otherId;
                reverseTimer = thisYields ? 0.42f : 0f;
                // Do not skip the current waypoint on car-to-car bumps; skipping corner waypoints causes cars to cut into buildings.
            }
            else
            {
                reverseTimer = 0.38f;
            }

            blockedTimer = 0f;
            collisionCooldown = 0.55f;
        }

        private IEnumerator TemporarilyIgnoreVehicleCollision(Collider2D otherCol, float duration)
        {
            if (ownCollider == null || otherCol == null) yield break;
            Physics2D.IgnoreCollision(ownCollider, otherCol, true);
            yield return new WaitForSeconds(duration);
            if (ownCollider != null && otherCol != null)
            {
                Physics2D.IgnoreCollision(ownCollider, otherCol, false);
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

            if (effectiveMoveSpeed <= 0.01f)
            {
                effectiveMoveSpeed = moveSpeed;
            }

            Transform target = waypoints[currentIndex];
            if (target == null)
            {
                AdvanceWaypoint();
                return;
            }

            Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
            Vector2 toTarget = (Vector2)target.position - currentPos;

            float reachDist = Mathf.Max(waypointReachDistance, recoveryTimer > 0f ? 1.25f : waypointReachDistance);
            if (toTarget.sqrMagnitude <= reachDist * reachDist)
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

            Vector2 forward = transform.up;
            float centerHitDist;
            Collider2D centerHitCol;
            SenseFrontObstacle(forward, out centerHitDist, out centerHitCol);

            float leftClear = SenseWhiskerClearance(RotateVector(forward, whiskerAngle));
            float rightClear = SenseWhiskerClearance(RotateVector(forward, -whiskerAngle));

            // Base target speed from center obstacle sensor — stop cleanly if bumper-to-bumper until recovery triggers
            float targetSpeed = ComputeSpeedFromDistance(centerHitDist);
            if (centerHitDist > stopDistance * 0.65f && targetSpeed < effectiveMoveSpeed * 0.30f && recoveryTimer <= 0f)
            {
                targetSpeed = effectiveMoveSpeed * 0.30f;
            }

            // Detect real-world stall (e.g. wedged on corner/cone/nose-to-nose)
            progressCheckTimer += dt;
            bool physicallyStalled = false;
            if (progressCheckTimer >= 0.30f)
            {
                float moved = Vector2.Distance(currentPos, lastProgressPos);
                physicallyStalled = moved < 0.16f;
                lastProgressPos = currentPos;
                progressCheckTimer = 0f;
            }

            bool isBlocked = physicallyStalled || centerHitDist <= stopDistance * 1.1f;

            if (recoveryTimer > 0f)
            {
                recoveryTimer -= dt;
                if (reverseTimer > 0f)
                {
                    reverseTimer -= dt;
                }
            }
            else if (isBlocked)
            {
                blockedTimer += dt;

                // Deterministic tie-breaker when two AI cars meet nose-to-nose:
                // lower InstanceID yields slightly longer so they do not mirror each other.
                float yieldDelay = yieldBeforeRecoverTime;
                if (centerHitCol != null &&
                    (centerHitCol.GetComponentInParent<TrafficCarAI>() != null ||
                     centerHitCol.GetComponentInParent<PatrolCarAI>() != null))
                {
                    int otherId = centerHitCol.transform.root.GetInstanceID();
                    if (transform.root.GetInstanceID() < otherId)
                    {
                        yieldDelay += 0.45f;
                    }
                }

                if (blockedTimer >= yieldDelay)
                {
                    StartRecovery(leftClear, rightClear, centerHitCol, centerHitDist, toTarget.magnitude);
                }
            }
            else
            {
                blockedTimer = Mathf.Max(0f, blockedTimer - dt * 2f);
            }

            // Compute steering direction
            Vector2 desiredDir = toTarget.normalized;
            float steerOffsetDeg = 0f;

            float chosenSideClear = recoverySide > 0 ? rightClear : leftClear;
            if (recoveryTimer > 0f)
            {
                // Only swerve outward if that side actually has room; otherwise stay in-lane to avoid hitting buildings
                float safeSwerve = chosenSideClear > stopDistance * 1.15f ? 26f : 8f;
                steerOffsetDeg = -recoverySide * safeSwerve; // negative Z rotates right (clockwise)
                if (reverseTimer > 0f)
                {
                    targetSpeed = -effectiveMoveSpeed * 0.42f;
                    steerOffsetDeg = recoverySide * 22f;
                }
                else
                {
                    // Gentle creep around obstacle while steering clear
                    float creepFactor = centerHitDist <= stopDistance * 0.45f ? 0.35f : 0.65f;
                    targetSpeed = Mathf.Max(targetSpeed, effectiveMoveSpeed * creepFactor);
                }
            }
            else if (centerHitDist < raycastDistance)
            {
                // Proactive gentle swerve only when the chosen side has clearance (prevents veering into roadside buildings)
                float bestClear = Mathf.Max(rightClear, leftClear);
                float sideBias = (rightClear >= leftClear) ? -1f : 1f;
                float urgency = 1f - Mathf.InverseLerp(stopDistance, raycastDistance, centerHitDist);
                float maxSwerve = bestClear > stopDistance * 1.2f ? 16f : 0f;
                avoidSteerBias = Mathf.Lerp(avoidSteerBias, sideBias * urgency * maxSwerve, dt * 6f);
                steerOffsetDeg = avoidSteerBias;
            }
            else
            {
                avoidSteerBias = Mathf.Lerp(avoidSteerBias, 0f, dt * 5f);
            }

            float baseAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg - 90f;
            float targetAngle = baseAngle + steerOffsetDeg;
            float currentAngle = rb != null ? rb.rotation : transform.eulerAngles.z;
            float angleDelta = Mathf.Abs(Mathf.DeltaAngle(currentAngle, targetAngle));

            // Slow slightly into sharp corners so cars stay in narrow lanes cleanly
            if (targetSpeed > 0f && angleDelta > 32f)
            {
                float cornerScale = Mathf.Lerp(1f, 0.58f, Mathf.InverseLerp(32f, 95f, angleDelta));
                targetSpeed *= cornerScale;
            }

            float nextAngle = Mathf.LerpAngle(currentAngle, targetAngle, turnSpeed * dt);
            float accelRate = targetSpeed < currentSpeed ? effectiveMoveSpeed * 5.5f : effectiveMoveSpeed * 3.2f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accelRate * dt);

            isBraking = targetSpeed < currentSpeed - 0.15f
                        || targetSpeed < effectiveMoveSpeed * 0.55f
                        || reverseTimer > 0f;

            if (rb != null)
            {
                rb.MoveRotation(nextAngle);
                Vector2 moveForward = new Vector2(-Mathf.Sin(nextAngle * Mathf.Deg2Rad), Mathf.Cos(nextAngle * Mathf.Deg2Rad));
                UnityCompat.SetVelocity(rb, moveForward * currentSpeed);
            }
            else
            {
                transform.rotation = Quaternion.Euler(0f, 0f, nextAngle);
                transform.position += transform.up * (currentSpeed * dt);
            }
        }

        private void StartRecovery(float leftClear, float rightClear, Collider2D blocker, float centerHitDist, float distToWaypoint)
        {
            // Prefer steering toward the more open side; break ties toward right-hand lane
            if (Mathf.Abs(rightClear - leftClear) > 0.2f)
            {
                recoverySide = rightClear > leftClear ? 1 : -1;
            }
            else
            {
                recoverySide = (transform.root.GetInstanceID() & 1) == 0 ? 1 : -1;
            }

            recoveryTimer = recoveryDuration;

            // Back up briefly when wedged against an obstacle or when this car yields in a nose-to-nose lock
            bool isCarBlocker = blocker != null &&
                                (blocker.GetComponentInParent<TrafficCarAI>() != null ||
                                 blocker.GetComponentInParent<PatrolCarAI>() != null);
            if (isCarBlocker)
            {
                bool thisYields = transform.root.GetInstanceID() < blocker.transform.root.GetInstanceID();
                reverseTimer = thisYields ? 0.40f : 0f;
            }
            else
            {
                reverseTimer = (centerHitDist <= stopDistance * 0.85f || blockedTimer > yieldBeforeRecoverTime + 0.25f) ? 0.35f : 0f;
            }

            // Only advance waypoint if already right next to it; skipping earlier cuts diagonally across corner buildings
            if (distToWaypoint < 1.8f)
            {
                AdvanceWaypoint();
            }

            blockedTimer = 0f;
        }

        private void SenseFrontObstacle(Vector2 forward, out float closestDist, out Collider2D closestCol)
        {
            closestDist = float.MaxValue;
            closestCol = null;
            if (raycastDistance <= 0f) return;

            Vector2 origin = (Vector2)transform.position + forward * raycastOriginOffset;
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, forward, raycastDistance, obstacleLayers);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hitCol = hits[i].collider;
                if (IsIgnoredCollider(hitCol)) continue;

                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    closestCol = hitCol;
                }
            }
        }

        private float SenseWhiskerClearance(Vector2 dir)
        {
            float dist = raycastDistance * 0.9f;
            if (dist <= 0f) return 1f;

            Vector2 origin = (Vector2)transform.position + dir * (raycastOriginOffset * 0.8f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, dir, dist, obstacleLayers);
            float closest = dist;

            for (int i = 0; i < hits.Length; i++)
            {
                if (IsIgnoredCollider(hits[i].collider)) continue;
                if (hits[i].distance < closest)
                {
                    closest = hits[i].distance;
                }
            }

            return closest;
        }

        private bool IsIgnoredCollider(Collider2D col)
        {
            if (col == null || col == ownCollider || col.isTrigger) return true;
            if (col.transform.IsChildOf(transform)) return true;
            if (ownCollider != null && Physics2D.GetIgnoreCollision(ownCollider, col)) return true;
            // Ignore opposite-lane traffic & patrol cars so vehicles don't freeze nose-to-nose across the center line
            TrafficCarAI otherCar = col.GetComponentInParent<TrafficCarAI>();
            if (otherCar != null && Vector2.Dot(transform.up, otherCar.transform.up) < -0.25f) return true;
            PatrolCarAI otherPatrol = col.GetComponentInParent<PatrolCarAI>();
            if (otherPatrol != null && Vector2.Dot(transform.up, otherPatrol.transform.up) < -0.25f) return true;
            return false;
        }

        private float ComputeSpeedFromDistance(float closestDist)
        {
            if (closestDist <= stopDistance)
            {
                return 0f;
            }

            if (closestDist < raycastDistance)
            {
                float t = Mathf.InverseLerp(stopDistance, raycastDistance, closestDist);
                return effectiveMoveSpeed * t;
            }

            return effectiveMoveSpeed;
        }

        private static Vector2 RotateVector(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private void AdvanceWaypoint()
        {
            currentIndex = (currentIndex + 1) % waypoints.Length;
        }

        private void StopVehicle()
        {
            currentSpeed = 0f;
            isBraking = true;
            if (rb != null)
            {
                UnityCompat.SetVelocity(rb, Vector2.zero);
            }
        }

        private void CreateBrakeLightOverlays()
        {
            // Destroy inherited clone brake lights so cloned traffic never has stale/duplicate overlays
            Transform oldL = transform.Find("BrakeLight_L");
            if (oldL != null) Destroy(oldL.gameObject);
            Transform oldR = transform.Find("BrakeLight_R");
            if (oldR != null) Destroy(oldR.gameObject);

            const int size = 24;
            brakeLightTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - (size - 1) * 0.5f) / (size * 0.5f);
                    float dy = (y - (size - 1) * 0.5f) / (size * 0.5f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            brakeLightTex.SetPixels(px);
            brakeLightTex.Apply();
            brakeLightSprite = Sprite.Create(brakeLightTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 24f);

            // Position brake lights cleanly at rear corners for both sedans and trucks
            float halfWidth = 0.30f;
            float rearY = -0.82f;
            BoxCollider2D box = ownCollider as BoxCollider2D;
            if (box != null)
            {
                halfWidth = Mathf.Clamp(box.size.x * 0.34f, 0.24f, 0.45f);
                rearY = -(box.size.y * 0.48f);
            }

            leftBrakeLight = CreateSingleBrakeLight("BrakeLight_L", new Vector3(-halfWidth, rearY, 0f));
            rightBrakeLight = CreateSingleBrakeLight("BrakeLight_R", new Vector3(halfWidth, rearY, 0f));
        }

        private SpriteRenderer CreateSingleBrakeLight(string objName, Vector3 localPos)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = brakeLightSprite;
            sr.sortingOrder = 8;
            sr.color = new Color(brakeLightColor.r, brakeLightColor.g, brakeLightColor.b, idleTailLightAlpha);
            return sr;
        }

        private void UpdateBrakeLights(float dt)
        {
            if (leftBrakeLight == null || rightBrakeLight == null) return;

            float targetAlpha = isBraking ? 0.85f : idleTailLightAlpha;
            float targetScale = isBraking ? 0.72f : 0.45f;
            brakeLightAlpha = Mathf.MoveTowards(brakeLightAlpha, targetAlpha, dt * 5f);

            Color c = new Color(brakeLightColor.r, brakeLightColor.g, brakeLightColor.b, brakeLightAlpha);
            leftBrakeLight.color = c;
            rightBrakeLight.color = c;

            Vector3 s = Vector3.Lerp(leftBrakeLight.transform.localScale, new Vector3(targetScale, targetScale, 1f), dt * 8f);
            leftBrakeLight.transform.localScale = s;
            rightBrakeLight.transform.localScale = s;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 origin = transform.position + transform.up * raycastOriginOffset;
            Gizmos.DrawLine(origin, origin + transform.up * raycastDistance);

            Gizmos.color = new Color(1f, 0.6f, 0f, 0.7f);
            Vector2 leftDir = RotateVector(transform.up, whiskerAngle);
            Vector2 rightDir = RotateVector(transform.up, -whiskerAngle);
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)(leftDir * raycastDistance * 0.9f));
            Gizmos.DrawLine(transform.position, transform.position + (Vector3)(rightDir * raycastDistance * 0.9f));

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
