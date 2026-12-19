using System;
using System.Collections;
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
        [SerializeField] private float acceleration = 25f;
        [SerializeField] private float reverseAcceleration = 16f;
        [SerializeField] private float maxSpeed = 10.5f;
        [SerializeField] private float maxReverseSpeed = 4.5f;
        [SerializeField] private float turnSpeed = 195f;
        [SerializeField] private float highSpeedTurnFactor = 0.72f;
        [SerializeField] private float driftFactor = 0.88f;
        [SerializeField] private float coastDrag = 4.5f;

        [Header("Nitro Boost")]
        [SerializeField] private float nitroMultiplier = 1.55f;
        [SerializeField] private float maxNitro = 100f;
        [SerializeField] private float nitroDrainRate = 28f;
        [SerializeField] private float nitroRechargeRate = 14f;

        private Rigidbody2D rb;
        private float currentNitro;
        private TrailRenderer leftSkid;
        private TrailRenderer rightSkid;
        private TrailRenderer nitroTrail;
        private AudioSource engineSource;
        private AudioSource screechSource;
        private float lastHornTime = -5f;
        private Texture2D hornRingTex;
        private Sprite hornRingSprite;

        // Cached stunt tracking (zero per-frame FindObjectsOfType)
        private PassengerManager cachedPassengerManager;
        private TrafficCarAI[] cachedTraffic = System.Array.Empty<TrafficCarAI>();
        private PatrolCarAI[] cachedPatrols = System.Array.Empty<PatrolCarAI>();
        private float nextVehicleCacheTime;
        private float nextNearMissTime;
        private int lastNearMissCarId = -1;
        private float cleanDriftTimer;
        private float nextDriftRewardTime;

        // Cached player input
        private float moveInput;
        private float steerInput;
        private bool nitroInput;
        private bool handbrakeInput;

        public static event Action<Vector3> OnHornHonked;
        public float MaxSpeed => maxSpeed;
        public float CurrentSpeed => rb != null ? UnityCompat.GetVelocity(rb).magnitude : 0f;
        public bool IsUsingNitro => nitroInput && currentNitro > 0.1f && Mathf.Abs(moveInput) > 0.05f;
        public bool IsHandbraking => handbrakeInput;
        public float NitroNormalized => maxNitro > 0f ? currentNitro / maxNitro : 0f;
        public event Action<float> OnNitroChanged;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            UnityCompat.SetAngularDrag(rb, 6f);
            currentNitro = maxNitro;
            SetupSkidMarks();
            SetupProceduralVehicleAudio();
        }

        private void SetupSkidMarks()
        {
            leftSkid = CreateSkidTrail("RearLeftSkid", new Vector3(-0.32f, -0.52f, 0f));
            rightSkid = CreateSkidTrail("RearRightSkid", new Vector3(0.32f, -0.52f, 0f));

            GameObject nitroObj = new GameObject("NitroExhaustTrail");
            nitroObj.transform.SetParent(transform, false);
            nitroObj.transform.localPosition = new Vector3(0f, -0.68f, 0f);
            nitroTrail = nitroObj.AddComponent<TrailRenderer>();
            nitroTrail.time = 0.28f;
            nitroTrail.startWidth = 0.34f;
            nitroTrail.endWidth = 0.04f;
            nitroTrail.emitting = false;
            nitroTrail.sortingOrder = -1;
            nitroTrail.material = new Material(Shader.Find("Sprites/Default"));
            Gradient ng = new Gradient();
            ng.SetKeys(
                new[] { new GradientColorKey(new Color(0.22f, 0.92f, 1f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            nitroTrail.colorGradient = ng;
        }

        private TrailRenderer CreateSkidTrail(string trailName, Vector3 localPos)
        {
            GameObject go = new GameObject(trailName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            TrailRenderer tr = go.AddComponent<TrailRenderer>();
            tr.time = 1.6f;
            tr.startWidth = 0.14f;
            tr.endWidth = 0.10f;
            tr.emitting = false;
            tr.sortingOrder = -2;
            Material mat = new Material(Shader.Find("Sprites/Default"));
            tr.material = mat;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.08f, 0.08f, 0.10f), 0f), new GradientColorKey(new Color(0.08f, 0.08f, 0.10f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = g;
            return tr;
        }

        private void SetupProceduralVehicleAudio()
        {
            engineSource = gameObject.AddComponent<AudioSource>();
            engineSource.loop = true;
            engineSource.playOnAwake = false;
            engineSource.volume = 0.14f;
            engineSource.clip = CreateToneLoopClip(82f, 164f, 0.45f, 0.35f);
            engineSource.Play();

            screechSource = gameObject.AddComponent<AudioSource>();
            screechSource.loop = true;
            screechSource.playOnAwake = false;
            screechSource.volume = 0f;
            screechSource.clip = CreateNoiseScreechClip(0.35f);
            screechSource.Play();
        }

        private static AudioClip CreateToneLoopClip(float f1, float f2, float duration, float amp)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                data[i] = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.35f) * amp;
            }
            AudioClip clip = AudioClip.Create("EngineHum", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseScreechClip(float duration)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float tone = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1890f * t) * 0.3f;
                float noise = (UnityEngine.Random.value * 2f - 1f) * 0.25f;
                data[i] = (tone + noise) * 0.22f;
            }
            AudioClip clip = AudioClip.Create("TireScreech", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Start()
        {
            cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
            RefreshStuntVehicleCaches();
            OnNitroChanged?.Invoke(NitroNormalized);
        }

        private void OnDestroy()
        {
            if (hornRingSprite != null) Destroy(hornRingSprite);
            if (hornRingTex != null) Destroy(hornRingTex);
        }

        private void RefreshStuntVehicleCaches()
        {
            cachedTraffic = UnityCompat.FindAll<TrafficCarAI>();
            cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            nextVehicleCacheTime = Time.time + 2.5f;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            cleanDriftTimer = 0f;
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
                        || Input.GetKey(KeyCode.RightShift);
            handbrakeInput = Input.GetKey(KeyCode.Space);

            // Responsive Horn Scare on H key (moved to Update so presses are never missed)
            if (Input.GetKeyDown(KeyCode.H) && Time.time - lastHornTime > 0.5f && Time.timeScale > 0f)
            {
                lastHornTime = Time.time;
                AudioManager.Instance?.PlayHorn();
                SpawnHornWaveRing();
                OnHornHonked?.Invoke(transform.position);
            }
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
                    accel *= 2.8f;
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

            // Tight arcade lateral grip (looser when holding Spacebar handbrake for drifting)
            Vector2 right = transform.right;
            float activeDrift = handbrakeInput ? 0.95f : driftFactor;
            float lateralSpeed = Vector2.Dot(UnityCompat.GetVelocity(rb), right) * activeDrift;
            if (handbrakeInput) clampedForward = Mathf.MoveTowards(clampedForward, 0f, Time.fixedDeltaTime * 5.5f);
            UnityCompat.SetVelocity(rb, forward * clampedForward + right * lateralSpeed);

            if (nitroTrail != null) nitroTrail.emitting = isNitroActive;

            // Crisp speed-sensitive arcade steering (less twitchy at high speed)
            float speed = UnityCompat.GetVelocity(rb).magnitude;
            UpdateStuntDetectors(speed);
            if (speed > 0.15f && Mathf.Abs(steerInput) > 0.05f)
            {
                float lowSpeedRamp = Mathf.Clamp(speed / 3f, 0.45f, 1f);
                float highSpeedDamp = Mathf.Lerp(1f, highSpeedTurnFactor, Mathf.Clamp01(speed / maxSpeed));
                float directionFactor = forwardSpeed < -0.1f ? -1f : 1f;
                float rotationAmount = -steerInput * turnSpeed * lowSpeedRamp * highSpeedDamp * directionFactor * Time.fixedDeltaTime;
                rb.MoveRotation(rb.rotation + rotationAmount);
            }

            // Skid marks + engine pitch + tire screech audio
            bool isBrakingHard = (moveInput < -0.1f && forwardSpeed > 3.5f) || (moveInput > 0.1f && forwardSpeed < -2f) || (handbrakeInput && speed > 2.5f);
            bool isSkidding = (speed > 4.2f && Mathf.Abs(steerInput) > 0.55f) || isBrakingHard;
            if (leftSkid != null) leftSkid.emitting = isSkidding;
            if (rightSkid != null) rightSkid.emitting = isSkidding;

            if (engineSource != null)
            {
                engineSource.pitch = Mathf.Lerp(0.75f, 1.65f, Mathf.Clamp01(speed / (maxSpeed * 1.3f)));
                engineSource.volume = Time.timeScale > 0f ? Mathf.Lerp(0.08f, 0.18f, Mathf.Clamp01(speed / maxSpeed)) : 0f;
            }
            if (screechSource != null)
            {
                float targetScreech = (isSkidding && Time.timeScale > 0f) ? 0.16f : 0f;
                screechSource.volume = Mathf.MoveTowards(screechSource.volume, targetScreech, Time.fixedDeltaTime * 1.4f);
            }
        }

        public void AddNitro(float amount)
        {
            currentNitro = Mathf.Clamp(currentNitro + amount, 0f, maxNitro);
            OnNitroChanged?.Invoke(NitroNormalized);
        }

        private void UpdateStuntDetectors(float speed)
        {
            if (cachedPassengerManager == null) cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
            if (cachedPassengerManager == null || !cachedPassengerManager.HasPassenger)
            {
                cleanDriftTimer = 0f;
                return;
            }
            if (cachedPassengerManager.CurrentTrait == PassengerTrait.NervousGrandma)
            {
                cleanDriftTimer = 0f;
                return;
            }

            if (Time.time >= nextVehicleCacheTime) RefreshStuntVehicleCaches();

            // Clean Drift stunt: hold Space handbrake drift >= 0.6s at speed without crashing
            if (handbrakeInput && speed > 3.5f && Mathf.Abs(steerInput) > 0.25f)
            {
                cleanDriftTimer += Time.fixedDeltaTime;
                if (cleanDriftTimer >= 0.6f && Time.time >= nextDriftRewardTime)
                {
                    cleanDriftTimer = 0f;
                    nextDriftRewardTime = Time.time + 2.0f;
                    cachedPassengerManager.TryAwardStuntBonus(10, 5f, "CLEAN DRIFT!", transform.position, isNearMiss: false);
                }
            }
            else
            {
                cleanDriftTimer = 0f;
            }

            // Near-Miss stunt: passing a DIFFERENT moving vehicle at >50% top speed within 2.1 units
            if (speed >= maxSpeed * 0.50f && Time.time >= nextNearMissTime)
            {
                Vector2 myPos = rb.position;
                Vector2 myVel = UnityCompat.GetVelocity(rb);
                const float nearSqr = 2.1f * 2.1f;

                if (CheckVehicleListForNearMiss(cachedTraffic, myPos, myVel, nearSqr)) return;
                CheckVehicleListForNearMiss(cachedPatrols, myPos, myVel, nearSqr);
            }
        }

        private bool CheckVehicleListForNearMiss<T>(T[] vehicles, Vector2 myPos, Vector2 myVel, float nearSqr) where T : Component
        {
            if (vehicles == null) return false;
            for (int i = 0; i < vehicles.Length; i++)
            {
                T v = vehicles[i];
                if (v == null) continue;
                int id = v.GetInstanceID();
                if (id == lastNearMissCarId) continue;

                Vector2 delta = (Vector2)v.transform.position - myPos;
                if (delta.sqrMagnitude > nearSqr || delta.sqrMagnitude < 0.35f) continue;

                Rigidbody2D vRb = v.GetComponent<Rigidbody2D>();
                if (vRb == null) continue;
                Vector2 vVel = UnityCompat.GetVelocity(vRb);
                // Must be a moving vehicle AND a real passing event (not pacing alongside at same velocity)
                if (vVel.sqrMagnitude < 0.64f) continue;
                if ((myVel - vVel).sqrMagnitude < 6.25f) continue;

                lastNearMissCarId = id;
                nextNearMissTime = Time.time + 1.5f;
                cachedPassengerManager.TryAwardStuntBonus(15, 5f, "NEAR MISS!", transform.position, isNearMiss: true);
                return true;
            }
            return false;
        }

        private void EnsureHornRingSprite()
        {
            if (hornRingSprite != null) return;
            const int size = 64;
            hornRingTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    hornRingTex.SetPixel(x, y, (r >= 0.80f && r <= 0.98f) ? Color.white : Color.clear);
                }
            }
            hornRingTex.Apply();
            hornRingSprite = Sprite.Create(hornRingTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void SpawnHornWaveRing()
        {
            EnsureHornRingSprite();
            GameObject ring = new GameObject("HornWaveRing");
            ring.transform.position = transform.position;
            SpriteRenderer sr = ring.AddComponent<SpriteRenderer>();
            sr.sprite = hornRingSprite;
            sr.sortingOrder = 14;
            sr.color = new Color(1f, 0.90f, 0.28f, 0.85f);
            StartCoroutine(AnimateHornRing(ring, sr));
        }

        private static IEnumerator AnimateHornRing(GameObject ring, SpriteRenderer sr)
        {
            const float duration = 0.38f;
            float elapsed = 0f;
            while (elapsed < duration && ring != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = Mathf.Lerp(1.2f, 13.0f, t);
                ring.transform.localScale = new Vector3(scale, scale, 1f);
                if (sr != null)
                {
                    sr.color = new Color(1f, 0.90f, 0.28f, (1f - t) * 0.85f);
                }
                yield return null;
            }
            if (ring != null) Destroy(ring);
        }
    }
}
