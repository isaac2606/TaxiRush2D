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
        private float lastNitroSfxTime = -5f;
        private bool wasNitroActive;
        private bool isCurrentlySkidding;
        private bool isCurrentlyBraking;
        private Texture2D hornRingTex;
        private Sprite hornRingSprite;
        private Texture2D glowDotTex;
        private Sprite glowDotSprite;
        private SpriteRenderer leftBrakeLight;
        private SpriteRenderer rightBrakeLight;
        private SpriteRenderer taxiSignGlow;
        private float brakeLightAlpha;
        private ParticleSystem driftSmokeParticles;
        private ParticleSystem nitroBurstParticles;
        private Material sharedParticleMat;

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

            // Phase 0 alignment: normalize PlayerTaxi sortingOrder to >= 6 across all 3 levels
            SpriteRenderer taxiSr = GetComponent<SpriteRenderer>();
            if (taxiSr != null && taxiSr.sortingOrder < 6)
            {
                taxiSr.sortingOrder = 6;
            }

            SetupSkidMarks();
            SetupVehicleLightsAndParticles();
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
            nitroTrail.sortingOrder = 5;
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
            tr.time = 2.0f;
            tr.startWidth = 0.18f;
            tr.endWidth = 0.12f;
            tr.emitting = false;
            // Phase 0 verified: above Road_Markings (-4) & Road_Tilemap (-8), below Buildings (0) & Vehicles (6)
            tr.sortingOrder = -2;
            Material mat = new Material(Shader.Find("Sprites/Default"));
            tr.material = mat;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.06f, 0.06f, 0.08f), 0f), new GradientColorKey(new Color(0.08f, 0.08f, 0.10f), 1f) },
                new[] { new GradientAlphaKey(0.68f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = g;
            return tr;
        }

        private void SetupVehicleLightsAndParticles()
        {
            const int size = 24;
            glowDotTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color[] px = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            glowDotTex.SetPixels(px);
            glowDotTex.Apply();
            glowDotSprite = Sprite.Create(glowDotTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);

            leftBrakeLight = CreateGlowChild("PlayerBrake_L", new Vector3(-0.30f, -0.78f, 0f), new Vector3(0.52f, 0.52f, 1f), 8, new Color(1f, 0.12f, 0.08f, 0.08f));
            rightBrakeLight = CreateGlowChild("PlayerBrake_R", new Vector3(0.30f, -0.78f, 0f), new Vector3(0.52f, 0.52f, 1f), 8, new Color(1f, 0.12f, 0.08f, 0.08f));
            taxiSignGlow = CreateGlowChild("TaxiSignGlow", new Vector3(0f, 0.04f, 0f), new Vector3(0.68f, 0.42f, 1f), 8, new Color(0.22f, 1f, 0.48f, 0.85f));

            sharedParticleMat = new Material(Shader.Find("Sprites/Default"));
            driftSmokeParticles = CreateCarParticleSystem("DriftSmokeEmitter", new Vector3(0f, -0.58f, 0f), 5, 0.35f, 0.26f, 24);
            nitroBurstParticles = CreateCarParticleSystem("NitroBurstEmitter", new Vector3(0f, -0.76f, 0f), 5, 0.25f, 0.22f, 28);
        }

        private SpriteRenderer CreateGlowChild(string objName, Vector3 localPos, Vector3 scale, int sortOrder, Color col)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = glowDotSprite;
            sr.sortingOrder = sortOrder;
            sr.color = col;
            return sr;
        }

        private ParticleSystem CreateCarParticleSystem(string objName, Vector3 localPos, int sortOrder, float lifetime, float startSize, int maxParticles)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.7f, startSize * 1.25f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.24f;
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = sharedParticleMat;
                psr.sortingOrder = sortOrder;
            }
            ps.Play();
            return ps;
        }

        private void SetupProceduralVehicleAudio()
        {
            engineSource = gameObject.AddComponent<AudioSource>();
            engineSource.loop = true;
            engineSource.playOnAwake = false;
            engineSource.volume = 0.08f;
            engineSource.clip = CreateToneLoopClip(55f, 110f, 0.5f, 0.28f);
            engineSource.Play();

            screechSource = gameObject.AddComponent<AudioSource>();
            screechSource.loop = true;
            screechSource.playOnAwake = false;
            screechSource.volume = 0f;
            screechSource.clip = CreateNoiseScreechClip(0.4f);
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
                data[i] = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.68f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.32f) * amp;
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
            float lp = 0f;
            float hp = 0f;
            System.Random rng = new System.Random(42);
            for (int i = 0; i < samples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Band-pass filtered tire friction noise (warm, never a piercing sine whistle)
                lp += (white - lp) * 0.24f;
                hp += (lp - hp) * 0.05f;
                data[i] = (lp - hp) * 0.26f;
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
            if (glowDotSprite != null) Destroy(glowDotSprite);
            if (glowDotTex != null) Destroy(glowDotTex);
            if (sharedParticleMat != null) Destroy(sharedParticleMat);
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

            UpdateVehicleAudioAndVisuals();
        }

        private void UpdateVehicleAudioAndVisuals()
        {
            float sfxScale = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;
            bool activePlay = Time.timeScale > 0f && (GameManager.Instance == null || GameManager.Instance.IsGameActive);
            float speed = rb != null ? UnityCompat.GetVelocity(rb).magnitude : 0f;

            // Update engine & screech loops in Update() so pausing / ending immediately silences them
            if (engineSource != null)
            {
                engineSource.pitch = Mathf.Lerp(0.75f, 1.55f, Mathf.Clamp01(speed / (maxSpeed * 1.3f)));
                engineSource.volume = activePlay
                    ? Mathf.Lerp(0.055f, 0.12f, Mathf.Clamp01(speed / maxSpeed)) * sfxScale
                    : 0f;
            }
            if (screechSource != null)
            {
                float targetScreech = (isCurrentlySkidding && activePlay) ? (0.14f * sfxScale) : 0f;
                screechSource.volume = activePlay
                    ? Mathf.MoveTowards(screechSource.volume, targetScreech, Time.unscaledDeltaTime * 2.2f)
                    : 0f;
            }

            // Player brake lights
            if (leftBrakeLight != null && rightBrakeLight != null)
            {
                float targetAlpha = isCurrentlyBraking ? 0.90f : 0.12f;
                brakeLightAlpha = Mathf.MoveTowards(brakeLightAlpha, targetAlpha, Time.unscaledDeltaTime * 6f);
                Color bc = new Color(1f, 0.12f, 0.08f, brakeLightAlpha);
                leftBrakeLight.color = bc;
                rightBrakeLight.color = bc;
            }

            // Rooftop Taxi Sign glow color reflects current passenger state
            if (taxiSignGlow != null)
            {
                if (cachedPassengerManager == null) cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
                Color signCol = new Color(0.22f, 1f, 0.48f, 0.85f); // Vacant green
                if (cachedPassengerManager != null && cachedPassengerManager.HasPassenger)
                {
                    switch (cachedPassengerManager.CurrentTrait)
                    {
                        case PassengerTrait.NervousGrandma:
                            signCol = new Color(0.78f, 0.56f, 1f, 0.92f);
                            break;
                        case PassengerTrait.ThrillVip:
                            signCol = new Color(1f, 0.85f, 0.18f, 0.95f);
                            break;
                        case PassengerTrait.GetawaySuspect:
                            float flash = Mathf.Sin(Time.unscaledTime * 16f) >= 0f ? 0.98f : 0.35f;
                            signCol = new Color(1f, 0.18f, 0.22f, flash);
                            break;
                        default:
                            signCol = new Color(0.20f, 0.92f, 1f, 0.90f);
                            break;
                    }
                }
                taxiSignGlow.color = signCol;
            }
        }

        private void FixedUpdate()
        {
            float previousNitro = currentNitro;

            bool isNitroActive = nitroInput
                                && currentNitro > 0f
                                && moveInput > 0f;

            if (isNitroActive && !wasNitroActive && Time.time - lastNitroSfxTime > 0.65f)
            {
                lastNitroSfxTime = Time.time;
                AudioManager.Instance?.PlayNitro();
            }
            wasNitroActive = isNitroActive;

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
                if (isNitroActive && !wasNitroActive && Time.time - lastNitroSfxTime > 0.65f)
            {
                lastNitroSfxTime = Time.time;
                AudioManager.Instance?.PlayNitro();
            }
            wasNitroActive = isNitroActive;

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

            // Skid marks + drift smoke/sparks + Nitro exhaust particles
            bool isBrakingHard = (moveInput < -0.1f && forwardSpeed > 3.5f) || (moveInput > 0.1f && forwardSpeed < -2f) || (handbrakeInput && speed > 2.5f);
            bool isSkidding = (speed > 4.2f && Mathf.Abs(steerInput) > 0.55f) || isBrakingHard;
            isCurrentlySkidding = isSkidding;
            isCurrentlyBraking = isBrakingHard || moveInput < -0.1f;

            if (leftSkid != null) leftSkid.emitting = isSkidding;
            if (rightSkid != null) rightSkid.emitting = isSkidding;

            if (driftSmokeParticles != null)
            {
                var em = driftSmokeParticles.emission;
                var main = driftSmokeParticles.main;
                if (isSkidding)
                {
                    bool rewardSoon = cleanDriftTimer >= 0.4f;
                    em.rateOverTime = rewardSoon ? 38f : 28f;
                    main.startSize = rewardSoon ? 0.30f : 0.38f;
                    main.startColor = rewardSoon
                        ? new Color(1f, 0.88f, 0.24f, 0.96f) // Telegraph imminent 0.6s clean drift reward!
                        : new Color(0.96f, 0.97f, 1f, 0.84f); // Crisp white cartoon drift dust puff
                }
                else
                {
                    em.rateOverTime = 0f;
                }
            }

            if (nitroBurstParticles != null)
            {
                var em = nitroBurstParticles.emission;
                var main = nitroBurstParticles.main;
                em.rateOverTime = isNitroActive ? 38f : 0f;
                main.startColor = new Color(0.24f, 0.92f, 1f, 0.90f);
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
