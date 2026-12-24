using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Ahmed Romdhane
    /// Patrol/Police car AI:
    /// - In Level 2 (allowChase = false): cruises patrol waypoints smoothly with traffic avoidance.
    /// - In Level 3 (allowChase = true): patrols until player enters detectionRadius or AlertPatrol(),
    ///   then chases with siren glow/SFX, obstacle steering, and fair line-of-sight / Nitro escape logic.
    /// </summary>
    public class PatrolCarAI : MonoBehaviour
    {
        [Header("Target & Patrol Route")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private float waypointReachDistance = 0.5f;

        [Header("Movement")]
        [SerializeField] private float patrolSpeed = 4.8f;
        [SerializeField] private float chaseSpeed = 8.2f;
        [SerializeField] private float turnSpeed = 6.5f;

        [Header("Detection & Chase")]
        [SerializeField] private bool allowChase = true;
        [SerializeField] private float detectionRadius = 11f;
        [SerializeField] private float loseTargetRadius = 20f;
        [SerializeField] private float outOfSightLoseTime = 4.2f;
        [SerializeField] private float reEngageCooldown = 1.8f;
        [SerializeField] private float contactDamage = 18f;
        [SerializeField] private float damageCooldown = 1.15f;

        [Header("Obstacle Avoidance")]
        [SerializeField] private float raycastDistance = 3.8f;
        [SerializeField] private float stopDistance = 1.1f;
        [SerializeField] private float raycastOriginOffset = 0.95f;
        [SerializeField] private float whiskerAngle = 34f;
        [SerializeField] private LayerMask obstacleLayers = ~0;

        [Header("Audio")]
        [SerializeField] private AudioClip sirenClip;
        [SerializeField] private float sirenInterval = 3f;

        public bool IsChasing { get; private set; }
        public bool CanChase => allowChase;
        public float BustProgressNormalized => Mathf.Clamp01(bustContactTimer / 1.5f);

        private int currentWaypointIndex;
        private Rigidbody2D rb;
        private Collider2D ownCollider;
        private Rigidbody2D playerRb;
        private float currentSpeed;
        private float lastDamageTime = -999f;
        private float lastSirenTime = -999f;
        private float chaseCooldownUntil = -999f;
        private float forcedWantedUntil = -999f;
        private float ramBackoffTimer;
        private Vector2 ramBackoffDir;
        private float outOfSightTimer;
        private float bustContactTimer;
        private float lastPlayerContactTime = -999f;
        private PassengerManager cachedPassengerManager;
        private Vector2 lastKnownPlayerPos;

        // Obstacle recovery state
        private float blockedTimer;
        private float recoveryTimer;
        private float reverseTimer;
        private int recoverySide = 1;
        private Vector2 lastProgressPos;
        private float progressCheckTimer;
        private bool isPhysicallyStalled;
        private bool isBraking;

        // Visual overlays
        private SpriteRenderer sirenLightRenderer;
        private Texture2D sirenLightTex;
        private Sprite sirenLightSprite;
        private SpriteRenderer leftBrakeLight;
        private SpriteRenderer rightBrakeLight;
        private float brakeLightAlpha;
        private float idleTailLightAlpha;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            ownCollider = GetComponent<Collider2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
                // Keep patrol mass lighter than the taxi so police can never pin the player helplessly into a wall
                rb.mass = Mathf.Min(rb.mass, 0.65f);
            }
        }

        private void Start()
        {
            TryResolvePlayerTarget();
            lastProgressPos = rb != null ? rb.position : (Vector2)transform.position;

            string sceneName = SceneManager.GetActiveScene().name;
            bool isNight = sceneName.Contains("Level3") || sceneName.Contains("Night");
            idleTailLightAlpha = isNight ? 0.22f : 0.05f;

            // Level 3 night police are brisk and alert, yet always outdrivable with sharp turns or Nitro
            if (isNight)
            {
                patrolSpeed = Mathf.Clamp(patrolSpeed, 4.8f, 5.4f);
                chaseSpeed = Mathf.Clamp(chaseSpeed, 7.8f, 8.4f);
                detectionRadius = Mathf.Clamp(detectionRadius, 10f, 11.5f);
                loseTargetRadius = Mathf.Clamp(loseTargetRadius, 18f, 20f);
                outOfSightLoseTime = Mathf.Clamp(outOfSightLoseTime, 3.0f, 3.6f);
                raycastDistance = Mathf.Max(raycastDistance, 4.2f);
                turnSpeed = Mathf.Max(turnSpeed, 7.2f);
            }
            else
            {
                // Level 2 cruiser: thrilling pressure during Getaway, never unbeatable
                chaseSpeed = Mathf.Min(chaseSpeed, 7.6f);
            }

            CreateLightOverlays();
        }

        private void OnDestroy()
        {
            if (sirenLightSprite != null) Destroy(sirenLightSprite);
            if (sirenLightTex != null) Destroy(sirenLightTex);
        }

        private void CreateLightOverlays()
        {
            const int size = 32;
            sirenLightTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - 15.5f) / 16f;
                    float dy = (y - 15.5f) / 16f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a * 0.78f);
                }
            }
            sirenLightTex.SetPixels(px);
            sirenLightTex.Apply();
            sirenLightSprite = Sprite.Create(sirenLightTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);

            GameObject lightObj = new GameObject("PatrolSirenGlow");
            lightObj.transform.SetParent(transform, false);
            lightObj.transform.localPosition = Vector3.zero;
            lightObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            sirenLightRenderer = lightObj.AddComponent<SpriteRenderer>();
            sirenLightRenderer.sprite = sirenLightSprite;
            sirenLightRenderer.sortingOrder = 9;

            // Rear brake lights
            leftBrakeLight = CreateBrakeLight("PatrolBrake_L", new Vector3(-0.30f, -0.84f, 0f));
            rightBrakeLight = CreateBrakeLight("PatrolBrake_R", new Vector3(0.30f, -0.84f, 0f));
        }

        private SpriteRenderer CreateBrakeLight(string objName, Vector3 localPos)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sirenLightSprite;
            sr.sortingOrder = 8;
            sr.color = new Color(1f, 0.12f, 0.08f, idleTailLightAlpha);
            return sr;
        }

        private void Update()
        {
            if (playerTarget == null)
            {
                TryResolvePlayerTarget();
            }
            if (cachedPassengerManager == null)
            {
                cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
            }

            bool bustTickedThisFrame = false;
            if (IsChasing && cachedPassengerManager != null && cachedPassengerManager.CanBeBustedNow && playerTarget != null)
            {
                Vector2 myPos = rb != null ? rb.position : (Vector2)transform.position;
                float distToPlayer = Vector2.Distance(myPos, playerTarget.position);
                float playerSpeed = playerRb != null ? UnityCompat.GetVelocity(playerRb).magnitude : 0f;
                if (distToPlayer <= 2.45f && playerSpeed < 2.8f)
                {
                    lastPlayerContactTime = Time.time;
                    bustContactTimer += Time.deltaTime;
                    bustTickedThisFrame = true;
                    if (bustContactTimer >= 1.5f)
                    {
                        bustContactTimer = 0f;
                        cachedPassengerManager.TriggerBusted();
                    }
                }
            }

            if (!bustTickedThisFrame && Time.time - lastPlayerContactTime > 0.35f)
            {
                bustContactTimer = Mathf.Max(0f, bustContactTimer - Time.deltaTime * 1.5f);
            }

            UpdateChaseState(Time.deltaTime);
            UpdateSirenLight();
            UpdateBrakeLights(Time.deltaTime);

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

        public void SetAllowChase(bool canChase)
        {
            allowChase = canChase;
            if (!allowChase) IsChasing = false;
        }

        public void AlertPatrol()
        {
            bool forcedActive = Time.time < forcedWantedUntil;
            if (!allowChase && !forcedActive) return;
            if (Time.time < chaseCooldownUntil && !forcedActive) return;

            if (!IsChasing)
            {
                IsChasing = true;
                outOfSightTimer = 0f;
                if (playerTarget != null)
                {
                    lastKnownPlayerPos = playerTarget.position;
                }
                PlaySirenIfReady(force: true);
            }
        }

        /// <summary>
        /// Forces police pursuit after a serious offense (e.g., Getaway Suspect or pedestrian hit),
        /// even for Level 2 patrol cruisers that are normally non-aggressive.
        /// </summary>
        public void TriggerWantedChase(float duration = 12f)
        {
            forcedWantedUntil = Mathf.Max(forcedWantedUntil, Time.time + duration);
            chaseCooldownUntil = -999f;
            outOfSightTimer = 0f;
            if (playerTarget != null) lastKnownPlayerPos = playerTarget.position;
            AlertPatrol();
        }

        /// <summary>
        /// Immediately cancels any active or forced pursuit (e.g., after Busted or clean Getaway drop-off).
        /// </summary>
        public void ForceBreakOffChase()
        {
            forcedWantedUntil = -999f;
            bustContactTimer = 0f;
            Vector2 pos = rb != null ? rb.position : (Vector2)transform.position;
            BreakOffChase(pos);
        }

        private void TryResolvePlayerTarget()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTarget = playerObj.transform;
                playerRb = playerObj.GetComponent<Rigidbody2D>();
            }
        }

        private void UpdateSirenLight()
        {
            if (sirenLightRenderer == null) return;
            float speed = IsChasing ? 14f : (allowChase ? 4f : 2.5f);
            bool redPhase = Mathf.Sin(Time.time * speed) >= 0f;
            float alpha = IsChasing ? 0.9f : (allowChase ? 0.38f : 0.22f);
            sirenLightRenderer.color = redPhase
                ? new Color(1f, 0.15f, 0.15f, alpha)
                : new Color(0.15f, 0.45f, 1f, alpha);
        }

        private void UpdateBrakeLights(float dt)
        {
            if (leftBrakeLight == null || rightBrakeLight == null) return;
            float targetAlpha = isBraking ? 0.85f : idleTailLightAlpha;
            brakeLightAlpha = Mathf.MoveTowards(brakeLightAlpha, targetAlpha, dt * 5f);
            Color c = new Color(1f, 0.12f, 0.08f, brakeLightAlpha);
            leftBrakeLight.color = c;
            rightBrakeLight.color = c;
        }

        private void UpdateChaseState(float dt)
        {
            bool forcedActive = Time.time < forcedWantedUntil;
            if ((!allowChase && !forcedActive && !IsChasing) || playerTarget == null) return;

            Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
            Vector2 playerPos = playerTarget.position;
            float sqrDist = (playerPos - currentPos).sqrMagnitude;
            bool hasLos = HasLineOfSightToPlayer(currentPos, playerPos);

            if (!IsChasing)
            {
                if ((allowChase || forcedActive) &&
                    Time.time >= chaseCooldownUntil &&
                    sqrDist <= detectionRadius * detectionRadius &&
                    hasLos)
                {
                    AlertPatrol();
                }
            }
            else
            {
                if (hasLos)
                {
                    lastKnownPlayerPos = playerPos;
                    outOfSightTimer = 0f;
                }
                else
                {
                    outOfSightTimer += dt;
                }

                bool escapedDistance = !forcedActive && (!allowChase || (loseTargetRadius > detectionRadius && sqrDist > loseTargetRadius * loseTargetRadius));
                bool escapedSight = !forcedActive && outOfSightTimer >= outOfSightLoseTime;

                if (escapedDistance || escapedSight)
                {
                    BreakOffChase(currentPos);
                }
                else
                {
                    PlaySirenIfReady(force: false);
                }
            }
        }

        private void BreakOffChase(Vector2 currentPos)
        {
            IsChasing = false;
            outOfSightTimer = 0f;
            chaseCooldownUntil = Time.time + reEngageCooldown;
            SelectNearestPatrolWaypoint(currentPos);
        }

        private void SelectNearestPatrolWaypoint(Vector2 pos)
        {
            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;

            int bestIdx = currentWaypointIndex;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                if (patrolWaypoints[i] == null) continue;
                float sqr = ((Vector2)patrolWaypoints[i].position - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestIdx = i;
                }
            }
            currentWaypointIndex = bestIdx;
        }

        private void SelectBestRoadWaypointToward(Vector2 currentPos, Vector2 targetPos)
        {
            if (patrolWaypoints == null || patrolWaypoints.Length == 0) return;

            int bestClearIdx = -1;
            float bestClearScore = float.MaxValue;
            int bestFallbackIdx = (currentWaypointIndex + 1) % patrolWaypoints.Length;
            float bestFallbackScore = float.MaxValue;

            for (int i = 0; i < patrolWaypoints.Length; i++)
            {
                if (patrolWaypoints[i] == null) continue;
                Vector2 wpPos = patrolWaypoints[i].position;
                float distToMe = Vector2.Distance(currentPos, wpPos);
                if (distToMe < 1.8f) continue;

                float distToPlayer = Vector2.Distance(wpPos, targetPos);
                float score = distToPlayer + distToMe * 0.45f;

                if (HasClearPathToPoint(currentPos, wpPos))
                {
                    if (score < bestClearScore)
                    {
                        bestClearScore = score;
                        bestClearIdx = i;
                    }
                }
                else if (score < bestFallbackScore)
                {
                    bestFallbackScore = score;
                    bestFallbackIdx = i;
                }
            }
            currentWaypointIndex = bestClearIdx >= 0 ? bestClearIdx : bestFallbackIdx;
        }

        private bool HasClearPathToPoint(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            RaycastHit2D[] hits = Physics2D.RaycastAll(from, delta / dist, dist, obstacleLayers);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (col == null || col == ownCollider || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.CompareTag("Player")) continue;
                if (col.GetComponentInParent<TrafficCarAI>() != null ||
                    col.GetComponentInParent<PatrolCarAI>() != null)
                {
                    continue;
                }
                return false;
            }
            return true;
        }

        private bool HasLineOfSightToPlayer(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;

            RaycastHit2D[] hits = Physics2D.RaycastAll(from, delta / dist, dist, obstacleLayers);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (col == null || col == ownCollider || col.isTrigger) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.CompareTag("Player")) return true;

                // Moving vehicles don't permanently block sightline; buildings/walls do
                if (col.GetComponentInParent<TrafficCarAI>() != null ||
                    col.GetComponentInParent<PatrolCarAI>() != null)
                {
                    continue;
                }

                return false;
            }
            return true;
        }

        private void StepMovement(float dt)
        {
            Vector2 currentPos = rb != null ? rb.position : (Vector2)transform.position;
            Vector2 destination;
            float baseSpeed;

            if (ramBackoffTimer > 0f)
            {
                ramBackoffTimer -= dt;
                // Back off cleanly away from the player after contact so police never pin the taxi into a wall
                Vector2 pushVel = ramBackoffDir * (ramBackoffTimer > 0.45f ? 4.2f : 1.8f);
                if (rb != null)
                {
                    UnityCompat.SetVelocity(rb, pushVel);
                }
                else
                {
                    transform.position += (Vector3)(pushVel * dt);
                }
                return;
            }

            if (IsChasing && playerTarget != null)
            {
                Vector2 playerPosNow = playerTarget.position;
                bool hasDirectLos = HasLineOfSightToPlayer(currentPos, playerPosNow);
                Vector2 targetPos = playerPosNow;
                if (hasDirectLos && playerRb != null)
                {
                    Vector2 pVel = UnityCompat.GetVelocity(playerRb);
                    float dist = Vector2.Distance(currentPos, playerPosNow);
                    float leadTime = Mathf.Clamp(dist / Mathf.Max(chaseSpeed, 1f) * 0.38f, 0f, 0.55f);
                    Vector2 predicted = playerPosNow + pVel * leadTime;
                    // Only lead the target if the lead point itself isn't behind a building corner
                    targetPos = HasClearPathToPoint(currentPos, predicted) ? predicted : playerPosNow;
                }

                if (hasDirectLos)
                {
                    destination = targetPos;
                }
                else if (HasClearPathToPoint(currentPos, lastKnownPlayerPos) &&
                         ((lastKnownPlayerPos - currentPos).sqrMagnitude > 1.8f * 1.8f))
                {
                    // Drive to the corner where the player was last seen
                    destination = lastKnownPlayerPos;
                }
                else if (patrolWaypoints != null && patrolWaypoints.Length > 0)
                {
                    // Player is behind a building — route along unobstructed road waypoints instead of hitting the wall
                    Transform bestWp = patrolWaypoints[currentWaypointIndex];
                    bool needNewWp = bestWp == null
                        || ((Vector2)bestWp.position - currentPos).sqrMagnitude <= 1.8f * 1.8f
                        || !HasClearPathToPoint(currentPos, bestWp.position)
                        || isPhysicallyStalled;
                    if (needNewWp)
                    {
                        SelectBestRoadWaypointToward(currentPos, playerPosNow);
                        bestWp = patrolWaypoints[currentWaypointIndex];
                    }
                    destination = bestWp != null ? (Vector2)bestWp.position : lastKnownPlayerPos;
                }
                else
                {
                    destination = lastKnownPlayerPos;
                }

                bool isNightScene = SceneManager.GetActiveScene().name.Contains("Level3") || SceneManager.GetActiveScene().name.Contains("Night");
                float forcedCapSpeed = isNightScene ? 8.6f : 7.8f;
                baseSpeed = Time.time < forcedWantedUntil ? forcedCapSpeed : chaseSpeed;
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

                float reachDist = recoveryTimer > 0f ? 1.25f : waypointReachDistance;
                if (((Vector2)wp.position - currentPos).sqrMagnitude <= reachDist * reachDist)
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
                baseSpeed = patrolSpeed;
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

            Vector2 forward = transform.up;
            float centerHitDist;
            Collider2D centerHitCol;
            SenseFrontObstacle(forward, out centerHitDist, out centerHitCol);

            float leftClear = SenseWhiskerClearance(RotateVector(forward, whiskerAngle));
            float rightClear = SenseWhiskerClearance(RotateVector(forward, -whiskerAngle));

            // Patrol mode yields cleanly to traffic/cones; Chase mode stays aggressive around cars
            // and only brakes/recovers for solid walls or close non-player obstacles.
            bool hitIsPlayer = centerHitCol != null && centerHitCol.CompareTag("Player");
            float targetSpeed = baseSpeed;
            if (!hitIsPlayer && centerHitDist < raycastDistance)
            {
                if (!IsChasing)
                {
                    targetSpeed = centerHitDist <= stopDistance
                        ? 0f
                        : baseSpeed * Mathf.InverseLerp(stopDistance, raycastDistance, centerHitDist);
                }
                else
                {
                    // During chase, slow slightly if a wall/cone is directly ahead so steering clears it
                    float minChaseFactor = centerHitDist <= stopDistance * 0.7f ? 0.35f : 0.7f;
                    targetSpeed = baseSpeed * Mathf.Lerp(minChaseFactor, 1f, Mathf.InverseLerp(stopDistance, raycastDistance, centerHitDist));
                }
            }

            // Physical stall detection (latched across FixedUpdate ticks so blockedTimer accumulates reliably)
            progressCheckTimer += dt;
            if (progressCheckTimer >= 0.30f)
            {
                isPhysicallyStalled = Vector2.Distance(currentPos, lastProgressPos) < 0.18f;
                lastProgressPos = currentPos;
                progressCheckTimer = 0f;
            }

            bool hitIsStaticWall = !hitIsPlayer && centerHitCol != null
                && centerHitCol.GetComponentInParent<TrafficCarAI>() == null
                && centerHitCol.GetComponentInParent<PatrolCarAI>() == null;
            bool isBlocked = (!hitIsPlayer && targetSpeed < baseSpeed * 0.25f)
                || (hitIsStaticWall && centerHitDist <= stopDistance * 1.15f)
                || isPhysicallyStalled;

            if (recoveryTimer > 0f)
            {
                recoveryTimer -= dt;
                if (reverseTimer > 0f) reverseTimer -= dt;
            }
            else if (isBlocked)
            {
                blockedTimer += dt;
                float threshold = IsChasing ? 0.38f : 0.75f;
                if (blockedTimer >= threshold)
                {
                    float leftWide = SenseWhiskerClearance(RotateVector(forward, 75f));
                    float rightWide = SenseWhiskerClearance(RotateVector(forward, -75f));
                    recoverySide = (rightClear + rightWide) >= (leftClear + leftWide) ? 1 : -1;
                    recoveryTimer = IsChasing ? 1.15f : 0.85f;
                    reverseTimer = (isPhysicallyStalled || (hitIsStaticWall && centerHitDist <= stopDistance))
                        ? (IsChasing ? 0.55f : 0.38f)
                        : 0f;
                    blockedTimer = 0f;
                    isPhysicallyStalled = false;
                    if (IsChasing && playerTarget != null)
                    {
                        SelectBestRoadWaypointToward(currentPos, playerTarget.position);
                    }
                }
            }
            else
            {
                blockedTimer = Mathf.Max(0f, blockedTimer - dt * 2f);
            }

            Vector2 desiredDir = toDest.normalized;
            float steerOffsetDeg = 0f;

            if (recoveryTimer > 0f)
            {
                steerOffsetDeg = -recoverySide * (IsChasing ? 84f : 56f);
                if (reverseTimer > 0f)
                {
                    targetSpeed = -baseSpeed * 0.50f;
                    steerOffsetDeg = recoverySide * (IsChasing ? 58f : 40f);
                }
                else
                {
                    targetSpeed = Mathf.Max(targetSpeed, baseSpeed * 0.65f);
                }
            }
            else if (!hitIsPlayer && centerHitDist < raycastDistance)
            {
                float leftWide = SenseWhiskerClearance(RotateVector(forward, 75f));
                float rightWide = SenseWhiskerClearance(RotateVector(forward, -75f));
                float sideBias = (rightClear + rightWide) >= (leftClear + leftWide) ? -1f : 1f;
                float urgency = 1f - Mathf.InverseLerp(stopDistance, raycastDistance, centerHitDist);
                float maxAvoidAngle = hitIsStaticWall ? 88f : (IsChasing ? 44f : 32f);
                steerOffsetDeg = sideBias * urgency * maxAvoidAngle;
            }

            float baseAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg - 90f;
            float targetAngle = baseAngle + steerOffsetDeg;
            float currentAngle = rb != null ? rb.rotation : transform.eulerAngles.z;
            float angleDelta = Mathf.Abs(Mathf.DeltaAngle(currentAngle, targetAngle));

            if (targetSpeed > 0f && angleDelta > 35f)
            {
                float cornerScale = Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(35f, 100f, angleDelta));
                targetSpeed *= cornerScale;
            }

            float effectiveTurn = IsChasing ? turnSpeed * 1.15f : turnSpeed;
            float nextAngle = Mathf.LerpAngle(currentAngle, targetAngle, effectiveTurn * dt);
            float accelRate = targetSpeed < currentSpeed ? baseSpeed * 5.5f : baseSpeed * 4f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accelRate * dt);
            isBraking = !IsChasing && (targetSpeed < currentSpeed - 0.15f || targetSpeed < baseSpeed * 0.55f);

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

        private void SenseFrontObstacle(Vector2 forward, out float closestDist, out Collider2D closestCol)
        {
            closestDist = float.MaxValue;
            closestCol = null;
            if (raycastDistance <= 0f) return;

            Vector2 origin = (Vector2)transform.position + forward * raycastOriginOffset;
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, forward, raycastDistance, obstacleLayers);

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (IsIgnoredCollider(col)) continue;

                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    closestCol = col;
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
                Collider2D col = hits[i].collider;
                if (IsIgnoredCollider(col) || col.CompareTag("Player")) continue;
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
            // Ignore oncoming AI cars so patrol cruisers don't deadlock nose-to-nose on 2-lane roads
            TrafficCarAI otherTraffic = col.GetComponentInParent<TrafficCarAI>();
            if (otherTraffic != null && Vector2.Dot(transform.up, otherTraffic.transform.up) < -0.25f) return true;
            PatrolCarAI otherPatrol = col.GetComponentInParent<PatrolCarAI>();
            if (otherPatrol != null && Vector2.Dot(transform.up, otherPatrol.transform.up) < -0.25f) return true;
            return false;
        }

        private static Vector2 RotateVector(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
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
            TrySeparateFromAiVehicle(collision.collider, isStay: false);
            TryDamagePlayer(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TrySeparateFromAiVehicle(collision.collider, isStay: true);
            TryDamagePlayer(collision.collider);
        }

        private void TrySeparateFromAiVehicle(Collider2D other, bool isStay)
        {
            if (other == null || ownCollider == null || other.CompareTag("Player")) return;
            if (Physics2D.GetIgnoreCollision(ownCollider, other)) return;

            TrafficCarAI otherTraffic = other.GetComponentInParent<TrafficCarAI>();
            PatrolCarAI otherPatrol = other.GetComponentInParent<PatrolCarAI>();
            if (otherTraffic == null && otherPatrol == null) return;

            Transform otherRoot = otherTraffic != null ? otherTraffic.transform : otherPatrol.transform;
            bool isHeadOn = Vector2.Dot(transform.up, otherRoot.up) < -0.20f;
            if (isHeadOn || isStay)
            {
                StartCoroutine(TemporarilyIgnoreVehicleCollision(other, 1.4f));
                blockedTimer = 0f;
            }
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

        private void TryDamagePlayer(Collider2D other)
        {
            if (other == null || !other.CompareTag("Player")) return;

            if (allowChase)
            {
                chaseCooldownUntil = -999f;
                AlertPatrol();
            }

            // Fair BUSTED check: handled continuously in Update() while within arrest range,
            // and also ticked here on direct contact so slow/cornered Getaway rides trigger BUSTED! reliably.
            bool bustableSlowPlayer = IsChasing && cachedPassengerManager != null && cachedPassengerManager.CanBeBustedNow
                && (playerRb != null ? UnityCompat.GetVelocity(playerRb).magnitude : 0f) < 2.8f;
            if (bustableSlowPlayer)
            {
                lastPlayerContactTime = Time.time;
            }

            if (Time.time - lastDamageTime < damageCooldown) return;

            CarHealth carHealth = other.GetComponent<CarHealth>();
            if (carHealth == null)
            {
                carHealth = other.GetComponentInParent<CarHealth>();
            }

            if (carHealth != null)
            {
                carHealth.TakeDamage(Mathf.Min(contactDamage, 14f));
                lastDamageTime = Time.time;

                // Anti-pinning bounce: full 0.85s backoff in normal chase; brief 0.22s tap when arresting a stopped Getaway suspect
                // so the cruiser doesn't bounce out of arrest range and reset BUSTED!.
                Vector2 awayFromPlayer = ((Vector2)transform.position - (Vector2)other.transform.position);
                ramBackoffDir = awayFromPlayer.sqrMagnitude > 0.01f ? awayFromPlayer.normalized : -(Vector2)transform.up;
                ramBackoffTimer = bustableSlowPlayer ? 0.22f : 0.85f;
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
