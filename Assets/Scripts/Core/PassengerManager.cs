using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    public enum PassengerTrait
    {
        Regular,
        NervousGrandma,
        ThrillVip,
        GetawaySuspect
    }

    /// <summary>
    /// Owner: Fares Maalej
    /// Spawns passengers at pickup points, manages active pickup/drop-off trigger zones,
    /// passenger personalities (Regular, Nervous Grandma, Thrill VIP, Getaway Suspect),
    /// awards fares + Speed Combo Tips via GameManager, and exposes ActiveTarget & HasPassenger
    /// for ObjectiveArrow and MinimapController.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class PassengerManager : MonoBehaviour
    {
        [Header("Spawn & Drop-Off Points")]
        [SerializeField] private Transform[] pickupPoints;
        [SerializeField] private Transform[] dropOffPoints;
        [SerializeField] private int baseFareReward = 75;
        [SerializeField] private int grandmaBaseFare = 85;
        [SerializeField] private int grandmaSmoothBonus = 45;
        [SerializeField] private int vipFareReward = 120;
        [SerializeField] private int getawayFareReward = 180;
        [SerializeField] private int bustedFineAmount = 60;

        [Header("Delivery Settings")]
        [SerializeField] private float deliveryTimeLimit = 28f;
        [SerializeField] private float vipTimeMultiplier = 0.78f;
        [SerializeField] private float grandmaSafeSpeedRatio = 0.62f;
        [SerializeField] private float grandmaGraceSeconds = 1.8f;
        [SerializeField] private float getawayBoardProtectionSeconds = 3.0f;
        [SerializeField] private float zoneRadius = 2.2f;
        [SerializeField] private float requiredStopTime = 0.75f;
        [SerializeField] private float maxBoardingSpeed = 3.5f;

        [Header("Zone Visual Feedback")]
        [SerializeField] private bool showZoneIndicator = true;
        [SerializeField] private Color pickupZoneColor = new Color(0.18f, 0.95f, 0.45f, 0.92f);
        [SerializeField] private Color dropOffZoneColor = new Color(0.18f, 0.88f, 1f, 0.95f);
        [SerializeField] private Color grandmaZoneColor = new Color(0.76f, 0.56f, 1f, 0.96f);
        [SerializeField] private Color vipZoneColor = new Color(1f, 0.84f, 0.16f, 0.96f);
        [SerializeField] private Color getawayZoneColor = new Color(1f, 0.24f, 0.28f, 0.96f);

        public Transform ActiveTarget { get; private set; }
        public string ActiveDestinationName { get; private set; } = "";
        public int ActiveBaseFare => CurrentTrait switch
        {
            PassengerTrait.NervousGrandma => grandmaBaseFare,
            PassengerTrait.ThrillVip => vipFareReward,
            PassengerTrait.GetawaySuspect => getawayFareReward,
            _ => baseFareReward
        };
        public bool HasPassenger { get; private set; }
        public PassengerTrait CurrentTrait { get; private set; } = PassengerTrait.Regular;
        public bool IsVipPassenger => CurrentTrait == PassengerTrait.ThrillVip;
        public bool IsGrandmaSmoothIntact { get; private set; }
        public bool IsGrandmaPanicking => HasPassenger && CurrentTrait == PassengerTrait.NervousGrandma && IsGrandmaSmoothIntact && grandmaOverSpeedTimer > 0.25f;
        public int FareStuntCashEarned => fareStuntCashEarned;
        public int MaxStuntCashPerFare => CurrentTrait == PassengerTrait.ThrillVip ? maxStuntCashPerFare * 2 : maxStuntCashPerFare;
        public float GrandmaSafeSpeedLimit => cachedTaxi != null ? cachedTaxi.MaxSpeed * grandmaSafeSpeedRatio : 6.5f;
        public bool IsGetawayProtected => HasPassenger && CurrentTrait == PassengerTrait.GetawaySuspect && (Time.time - deliveryStartTime) < getawayBoardProtectionSeconds;
        public bool CanBeBustedNow => HasPassenger && CurrentTrait == PassengerTrait.GetawaySuspect && !IsGetawayProtected;

        public event System.Action<PassengerTrait> OnPassengerBoarded;
        public event System.Action<string> OnTraitHintTriggered;

        public float ActiveDeliveryTimeLimit => CurrentTrait == PassengerTrait.ThrillVip
            ? deliveryTimeLimit * vipTimeMultiplier
            : deliveryTimeLimit;
        public float DeliveryTimeRemaining => HasPassenger
            ? Mathf.Max(0f, ActiveDeliveryTimeLimit - (Time.time - deliveryStartTime))
            : 0f;
        public float DeliveryPatienceNormalized => HasPassenger && ActiveDeliveryTimeLimit > 0f
            ? Mathf.Clamp01(DeliveryTimeRemaining / ActiveDeliveryTimeLimit)
            : 0f;
        public float BoardingProgress
        {
            get
            {
                if (HasPassenger || requiredStopTime <= 0f) return 0f;
                float progress = Mathf.Clamp01(boardingTimer / requiredStopTime);
                for (int i = 0; i < extraOffers.Count; i++)
                {
                    ChoicePickupBay bay = extraOffers[i];
                    if (bay != null && bay.BoardingProgress > progress)
                    {
                        progress = bay.BoardingProgress;
                    }
                }
                return progress;
            }
        }

        private float PrimaryBoardingProgress => !HasPassenger && requiredStopTime > 0f
            ? Mathf.Clamp01(boardingTimer / requiredStopTime)
            : 0f;

        private float boardingTimer;
        private bool hadCrashDuringRide;

        [Header("Stunt Economy Caps (Per Fare)")]
        [SerializeField] private int maxStuntCashPerFare = 45;
        [SerializeField] private float maxStuntNitroPerFare = 15f;

        private int fareStuntCashEarned;
        private float fareStuntNitroEarned;
        private bool shownStuntCapPopup;
        private bool shownGrandmaPreWarning;
        private float nextGrandmaBeepTime;
        private float vipSlowDriveTimer;
        private int nearMissStreak;
        private float nearMissStreakExpireTime;
        private readonly List<ChoicePickupBay> extraOffers = new List<ChoicePickupBay>();

        private CircleCollider2D triggerZone;
        private SpriteRenderer zoneRenderer;
        private SpriteRenderer rippleRingA;
        private SpriteRenderer rippleRingB;
        private SpriteRenderer primaryWaitingPassenger;
        private TextMeshPro zoneGroundLabel;
        private LineRenderer boardingRingRenderer;
        private LineRenderer bustRingRenderer;
        private Material boardingRingMaterial;
        private Material bustRingMaterial;
        private Texture2D generatedZoneTexture;
        private Sprite generatedZoneSprite;
        private Texture2D generatedRippleTexture;
        private Sprite generatedRippleSprite;
        private string[] dropOffDestinationNames;
        private Texture2D sharedWalkerTexture;
        private Sprite sharedWalkerSprite;
        private Texture2D sharedCoinTexture;
        private Sprite sharedCoinSprite;
        private Transform cachedPlayerTransform;
        private TaxiController cachedTaxi;
        private PatrolCarAI[] cachedPatrols = System.Array.Empty<PatrolCarAI>();
        private float grandmaOverSpeedTimer;

        private const int BoardingRingSegments = 36;
        private int deliveriesSpawned;
        private float deliveryStartTime;
        private bool deliveryTimerExpired;
        private int lastPickupIndex = -1;
        private int lastDropOffIndex = -1;

        private void Awake()
        {
            triggerZone = GetComponent<CircleCollider2D>();
            triggerZone.isTrigger = true;
            triggerZone.radius = Mathf.Max(0.5f, zoneRadius);

            if (showZoneIndicator)
            {
                EnsureZoneIndicator();
            }
        }

        private void Start()
        {
            AutoDiscoverPointsIfNeeded();
            BuildDropOffDestinationNames();
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                cachedPlayerTransform = playerObj.transform;
                cachedTaxi = playerObj.GetComponent<TaxiController>();
            }
            cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            TaxiController.OnHornHonked += HandleHornHonked;
            SpawnNextPassenger();
        }

        private void HandleHornHonked(Vector3 hornPos)
        {
            if (HasPassenger || (GameManager.Instance != null && !GameManager.Instance.IsGameActive)) return;
            const float hearSqr = 8.0f * 8.0f;

            if (ActiveTarget != null && ((Vector2)ActiveTarget.position - (Vector2)hornPos).sqrMagnitude <= hearSqr)
            {
                WorldPopup.Show(ActiveTarget.position + Vector3.up * 1.4f, "OVER HERE!", GetActiveZoneColor(), 0.95f);
                AudioManager.Instance?.PlayScare();
            }

            for (int i = 0; i < extraOffers.Count; i++)
            {
                ChoicePickupBay bay = extraOffers[i];
                if (bay != null && ((Vector2)bay.transform.position - (Vector2)hornPos).sqrMagnitude <= hearSqr)
                {
                    WorldPopup.Show(bay.transform.position + Vector3.up * 1.4f, "PICK ME UP!", bay.ZoneColor, 0.95f);
                    AudioManager.Instance?.PlayScare();
                }
            }
        }

        private void OnDestroy()
        {
            TaxiController.OnHornHonked -= HandleHornHonked;
            ClearExtraOffers();
            if (generatedZoneSprite != null)
            {
                Destroy(generatedZoneSprite);
            }
            if (generatedZoneTexture != null)
            {
                Destroy(generatedZoneTexture);
            }
            if (generatedRippleSprite != null)
            {
                Destroy(generatedRippleSprite);
            }
            if (generatedRippleTexture != null)
            {
                Destroy(generatedRippleTexture);
            }
            if (sharedWalkerSprite != null)
            {
                Destroy(sharedWalkerSprite);
            }
            if (sharedWalkerTexture != null)
            {
                Destroy(sharedWalkerTexture);
            }
            if (sharedCoinSprite != null)
            {
                Destroy(sharedCoinSprite);
            }
            if (sharedCoinTexture != null)
            {
                Destroy(sharedCoinTexture);
            }
            if (boardingRingMaterial != null)
            {
                Destroy(boardingRingMaterial);
            }
            if (bustRingMaterial != null)
            {
                Destroy(bustRingMaterial);
            }
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive)
            {
                if (zoneRenderer != null) zoneRenderer.enabled = false;
                if (primaryWaitingPassenger != null) primaryWaitingPassenger.enabled = false;
                if (boardingRingRenderer != null) boardingRingRenderer.enabled = false;
                if (bustRingRenderer != null) bustRingRenderer.enabled = false;
                return;
            }

            if (ActiveTarget != null)
            {
                SyncZonePosition();
                AnimateZoneIndicator();
                UpdateBoardingRing();
            }
            else if (boardingRingRenderer != null)
            {
                boardingRingRenderer.enabled = false;
            }

            if (HasPassenger && !deliveryTimerExpired && (Time.time - deliveryStartTime > ActiveDeliveryTimeLimit))
            {
                deliveryTimerExpired = true;
                GameManager.Instance?.ResetCombo();
            }

            UpdateGrandmaSmoothCheck();
            UpdateVipSlowCheck();
            UpdateBustRing();
        }

        private void UpdateGrandmaSmoothCheck()
        {
            if (!HasPassenger || CurrentTrait != PassengerTrait.NervousGrandma || !IsGrandmaSmoothIntact) return;
            if (cachedTaxi == null) return;

            bool recklessAction = cachedTaxi.IsUsingNitro || cachedTaxi.IsHandbraking;
            bool overSpeed = cachedTaxi.CurrentSpeed > GrandmaSafeSpeedLimit;

            if (recklessAction || overSpeed)
            {
                grandmaOverSpeedTimer += Time.deltaTime;
                if (grandmaOverSpeedTimer >= 0.35f)
                {
                    if (!shownGrandmaPreWarning)
                    {
                        shownGrandmaPreWarning = true;
                        Vector3 pos = cachedPlayerTransform != null ? cachedPlayerTransform.position : transform.position;
                        WorldPopup.Show(pos + Vector3.up * 1.1f, "! SLOW DOWN !", new Color(1f, 0.78f, 0.20f, 1f), 1.05f);
                    }
                    if (Time.time >= nextGrandmaBeepTime)
                    {
                        nextGrandmaBeepTime = Time.time + 0.50f;
                        AudioManager.Instance?.PlayBonusLost(0.55f);
                    }
                }
                if (grandmaOverSpeedTimer >= grandmaGraceSeconds)
                {
                    FailGrandmaSmoothBonus("SLOW DOWN! BONUS LOST");
                }
            }
            else
            {
                grandmaOverSpeedTimer = Mathf.Max(0f, grandmaOverSpeedTimer - Time.deltaTime * 1.5f);
                if (grandmaOverSpeedTimer <= 0.05f) shownGrandmaPreWarning = false;
            }
        }

        private void UpdateVipSlowCheck()
        {
            if (!HasPassenger || CurrentTrait != PassengerTrait.ThrillVip || cachedTaxi == null)
            {
                vipSlowDriveTimer = 0f;
                return;
            }

            if (cachedTaxi.CurrentSpeed < cachedTaxi.MaxSpeed * 0.40f)
            {
                vipSlowDriveTimer += Time.deltaTime;
                if (vipSlowDriveTimer >= 3.0f)
                {
                    vipSlowDriveTimer = 0f;
                    ReducePatience(2.5f);
                    Vector3 pos = cachedPlayerTransform != null ? cachedPlayerTransform.position : transform.position;
                    WorldPopup.Show(pos + Vector3.up * 1.1f, "VIP IS BORED!", new Color(1f, 0.84f, 0.16f, 1f), 1.0f);
                    AudioManager.Instance?.PlayBonusLost(0.6f);
                }
            }
            else
            {
                vipSlowDriveTimer = Mathf.Max(0f, vipSlowDriveTimer - Time.deltaTime * 2f);
            }
        }

        private void FailGrandmaSmoothBonus(string message)
        {
            if (!IsGrandmaSmoothIntact) return;
            IsGrandmaSmoothIntact = false;
            Vector3 pos = cachedPlayerTransform != null ? cachedPlayerTransform.position : transform.position;
            WorldPopup.Show(pos + Vector3.up * 1.1f, message, new Color(1f, 0.52f, 0.20f, 1f), 1.05f);
            AudioManager.Instance?.PlayBonusLost(1f);
        }

        private PassengerTrait SelectNextTrait(int spawnNumber)
        {
            int level = GameManager.Instance != null ? GameManager.Instance.LevelNumber : 1;

            // Scripted introductions so markers & demo recordings always see new traits early
            if (level == 1)
            {
                if (spawnNumber == 1) return PassengerTrait.Regular;
                if (spawnNumber == 2) return PassengerTrait.NervousGrandma;
                return Random.value < 0.40f ? PassengerTrait.NervousGrandma : PassengerTrait.Regular;
            }

            if (level == 2)
            {
                if (spawnNumber == 1) return PassengerTrait.ThrillVip;
                if (spawnNumber == 2) return PassengerTrait.Regular;
                if (spawnNumber == 3) return PassengerTrait.GetawaySuspect;
                float r2 = Random.value;
                if (r2 < 0.25f) return PassengerTrait.GetawaySuspect;
                if (r2 < 0.50f) return PassengerTrait.ThrillVip;
                if (r2 < 0.72f) return PassengerTrait.NervousGrandma;
                return PassengerTrait.Regular;
            }

            // Level 3: Night District — high stakes mix with VIP & Getaway emphasis
            if (spawnNumber == 1) return PassengerTrait.ThrillVip;
            if (spawnNumber == 2) return PassengerTrait.GetawaySuspect;
            float r3 = Random.value;
            if (r3 < 0.34f) return PassengerTrait.GetawaySuspect;
            if (r3 < 0.64f) return PassengerTrait.ThrillVip;
            if (r3 < 0.80f) return PassengerTrait.NervousGrandma;
            return PassengerTrait.Regular;
        }

        public static string GetTraitBadge(PassengerTrait trait)
        {
            switch (trait)
            {
                case PassengerTrait.NervousGrandma: return "[SAFE]";
                case PassengerTrait.ThrillVip: return "[VIP]";
                case PassengerTrait.GetawaySuspect: return "[HOT]";
                default: return "[REG]";
            }
        }

        public Color GetActiveZoneColor()
        {
            switch (CurrentTrait)
            {
                case PassengerTrait.NervousGrandma: return grandmaZoneColor;
                case PassengerTrait.ThrillVip: return vipZoneColor;
                case PassengerTrait.GetawaySuspect: return getawayZoneColor;
                default: return HasPassenger ? dropOffZoneColor : pickupZoneColor;
            }
        }

        public void SpawnNextPassenger()
        {
            HasPassenger = false;
            deliveryTimerExpired = false;

            if (pickupPoints == null || pickupPoints.Length == 0)
            {
                ActiveTarget = null;
                UpdateZoneIndicatorVisual();
                Debug.LogWarning("[PassengerManager] No pickup points assigned!");
                return;
            }

            deliveriesSpawned++;
            CurrentTrait = SelectNextTrait(deliveriesSpawned);
            IsGrandmaSmoothIntact = CurrentTrait == PassengerTrait.NervousGrandma;
            grandmaOverSpeedTimer = 0f;
            int index = PickNextIndex(pickupPoints, lastPickupIndex, ActiveTarget != null ? ActiveTarget.position : (Vector3?)null);
            lastPickupIndex = index;
            ActiveTarget = pickupPoints[index];

            SyncZonePosition();
            UpdateZoneIndicatorVisual();
            SpawnExtraOffers(index);
        }

        private void ClearExtraOffers()
        {
            for (int i = 0; i < extraOffers.Count; i++)
            {
                if (extraOffers[i] != null) Destroy(extraOffers[i].gameObject);
            }
            extraOffers.Clear();
        }

        private void SpawnExtraOffers(int primaryIndex)
        {
            ClearExtraOffers();
            if (pickupPoints == null || pickupPoints.Length < 2) return;

            int desiredExtras = Mathf.Min(2, pickupPoints.Length - 1);
            List<int> used = new List<int> { primaryIndex };

            for (int e = 0; e < desiredExtras; e++)
            {
                int chosen = -1;
                float bestMinDistSqr = -1f;
                for (int i = 0; i < pickupPoints.Length; i++)
                {
                    if (used.Contains(i) || pickupPoints[i] == null) continue;
                    float minSqr = float.MaxValue;
                    for (int u = 0; u < used.Count; u++)
                    {
                        Transform ut = pickupPoints[used[u]];
                        if (ut == null) continue;
                        float d = ((Vector2)pickupPoints[i].position - (Vector2)ut.position).sqrMagnitude;
                        if (d < minSqr) minSqr = d;
                    }
                    if (minSqr > bestMinDistSqr)
                    {
                        bestMinDistSqr = minSqr;
                        chosen = i;
                    }
                }
                if (chosen < 0) break;
                used.Add(chosen);

                PassengerTrait trait = SelectChoiceOfferTrait(e);
                Color col = GetColorForTrait(trait, false);
                string tag = GetOfferTag(trait);

                EnsureSharedWalkerSprite();
                GameObject bayObj = new GameObject($"ChoicePickupBay_{e}");
                bayObj.transform.position = pickupPoints[chosen].position;
                ChoicePickupBay bay = bayObj.AddComponent<ChoicePickupBay>();
                bay.Init(this, pickupPoints[chosen], trait, col, tag, generatedZoneSprite, generatedRippleSprite, sharedWalkerSprite, cachedPlayerTransform, zoneRadius, requiredStopTime, maxBoardingSpeed);
                extraOffers.Add(bay);
            }
        }

        private PassengerTrait SelectChoiceOfferTrait(int slot)
        {
            int level = GameManager.Instance != null ? GameManager.Instance.LevelNumber : 1;
            if (level == 1)
            {
                return slot == 0 ? PassengerTrait.NervousGrandma : PassengerTrait.Regular;
            }
            if (level == 2)
            {
                return slot == 0 ? PassengerTrait.ThrillVip : (Random.value < 0.55f ? PassengerTrait.GetawaySuspect : PassengerTrait.NervousGrandma);
            }
            return slot == 0 ? PassengerTrait.GetawaySuspect : PassengerTrait.ThrillVip;
        }

        private static string GetOfferTag(PassengerTrait trait)
        {
            switch (trait)
            {
                case PassengerTrait.NervousGrandma: return "$$ SLOW!";
                case PassengerTrait.ThrillVip: return "$$$ VIP!";
                case PassengerTrait.GetawaySuspect: return "$$$ HOT!";
                default: return "$ TAXI!";
            }
        }

        public Color GetColorForTrait(PassengerTrait trait, bool hasPassenger)
        {
            switch (trait)
            {
                case PassengerTrait.NervousGrandma: return grandmaZoneColor;
                case PassengerTrait.ThrillVip: return vipZoneColor;
                case PassengerTrait.GetawaySuspect: return getawayZoneColor;
                default: return hasPassenger ? dropOffZoneColor : pickupZoneColor;
            }
        }

        public void PickUpChoiceOffer(Transform targetPoint, PassengerTrait chosenTrait)
        {
            if (HasPassenger) return;
            CurrentTrait = chosenTrait;
            ActiveTarget = targetPoint;
            ClearExtraOffers();
            OnPassengerPickedUp();
        }

        public void OnPassengerPickedUp()
        {
            if (HasPassenger) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            if (dropOffPoints == null || dropOffPoints.Length == 0)
            {
                Debug.LogWarning("[PassengerManager] No drop-off points assigned!");
                return;
            }

            Vector3 pickupPosition = ActiveTarget != null ? ActiveTarget.position : transform.position;
            ClearExtraOffers();
            HasPassenger = true;
            boardingTimer = 0f;
            hadCrashDuringRide = false;
            fareStuntCashEarned = 0;
            fareStuntNitroEarned = 0f;
            shownStuntCapPopup = false;
            shownGrandmaPreWarning = false;
            vipSlowDriveTimer = 0f;
            grandmaOverSpeedTimer = 0f;
            IsGrandmaSmoothIntact = CurrentTrait == PassengerTrait.NervousGrandma;
            deliveryStartTime = Time.time;
            deliveryTimerExpired = false;

            int index = PickNextIndex(dropOffPoints, lastDropOffIndex, pickupPosition);
            lastDropOffIndex = index;
            ActiveTarget = dropOffPoints[index];
            ActiveDestinationName = (dropOffDestinationNames != null && index >= 0 && index < dropOffDestinationNames.Length)
                ? dropOffDestinationNames[index]
                : "City Bay";

            SyncZonePosition();
            UpdateZoneIndicatorVisual();
            SpawnBoardingWalker(pickupPosition, GetActiveZoneColor());
            WorldPopup.Show(pickupPosition + Vector3.up * 1.65f, $"TO {ActiveDestinationName.ToUpperInvariant()}", GetActiveZoneColor(), 0.92f);

            if (CurrentTrait == PassengerTrait.GetawaySuspect)
            {
                GameManager.Instance?.AddWantedLevel(2);
                AlertAllPatrolsForGetaway(22f);
                Vector3 pPos = cachedPlayerTransform != null ? cachedPlayerTransform.position : pickupPosition;
                WorldPopup.Show(pPos + Vector3.up * 1.2f, "HEAD START!", new Color(0.24f, 0.94f, 1f, 1f), 1.15f);
                OnTraitHintTriggered?.Invoke("GETAWAY SUSPECT! Evade police to drop-off for $180 — don't get cornered for 1.5s!");
            }
            else if (CurrentTrait == PassengerTrait.NervousGrandma)
            {
                int safeKmh = Mathf.RoundToInt(GrandmaSafeSpeedLimit * 12f);
                OnTraitHintTriggered?.Invoke($"NERVOUS GRANDMA! Stay under {safeKmh} KM/H with no drifts/Nitro for +${grandmaSmoothBonus} Smooth Bonus!");
            }

            OnPassengerBoarded?.Invoke(CurrentTrait);
            AudioManager.Instance?.PlayPickup();
        }

        private void AlertAllPatrolsForGetaway(float duration)
        {
            if (cachedPatrols == null || cachedPatrols.Length == 0)
            {
                cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            }
            for (int i = 0; i < cachedPatrols.Length; i++)
            {
                if (cachedPatrols[i] != null)
                {
                    cachedPatrols[i].TriggerWantedChase(duration);
                }
            }
        }

        private void BreakOffAllPatrolChases()
        {
            if (cachedPatrols == null || cachedPatrols.Length == 0)
            {
                cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            }
            for (int i = 0; i < cachedPatrols.Length; i++)
            {
                if (cachedPatrols[i] != null)
                {
                    cachedPatrols[i].ForceBreakOffChase();
                }
            }
        }

        /// <summary>
        /// Called by PatrolCarAI when police maintain contact >= 1.0s during a Getaway ride (past 3s protection).
        /// Loses the Getaway fare, applies -$60 fine (clamped at $0), clears Wanted & chases, and resets to next passenger.
        /// </summary>
        public void TriggerBusted()
        {
            if (!CanBeBustedNow) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            Vector3 bustPos = cachedPlayerTransform != null ? cachedPlayerTransform.position : transform.position;
            HasPassenger = false;
            boardingTimer = 0f;
            fareStuntCashEarned = 0;
            fareStuntNitroEarned = 0f;
            deliveryTimerExpired = false;
            hadCrashDuringRide = false;
            IsGrandmaSmoothIntact = false;

            GameManager.Instance?.DeductFare(bustedFineAmount);
            GameManager.Instance?.ResetCombo();
            GameManager.Instance?.ClearWantedLevel();
            GameManager.Instance?.RecordBusted();
            BreakOffAllPatrolChases();

            CameraFollow.Instance?.TriggerShake(0.38f, 0.45f);
            CameraFollow.Instance?.TriggerHitstop(0.05f);
            StartCoroutine(BustedSlowMotionPunch());
            AudioManager.Instance?.PlayBusted();
            WorldPopup.Show(bustPos + Vector3.up * 1.15f, $"BUSTED! -${bustedFineAmount} FINE", new Color(1f, 0.16f, 0.22f, 1f), 1.25f);
            OnTraitHintTriggered?.Invoke($"BUSTED BY POLICE! Lost Getaway fare & fined -${bustedFineAmount}!");

            if (GameManager.Instance == null || GameManager.Instance.IsGameActive)
            {
                SpawnNextPassenger();
            }
            else
            {
                ActiveTarget = null;
                UpdateZoneIndicatorVisual();
            }
        }

        private static IEnumerator BustedSlowMotionPunch()
        {
            if (Time.timeScale <= 0f) yield break;
            if (SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsPaused) yield break;

            Time.timeScale = 0.25f;
            yield return new WaitForSecondsRealtime(0.35f);

            bool isPaused = SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsPaused;
            bool gameInactive = GameManager.Instance != null && !GameManager.Instance.IsGameActive;
            if (!isPaused && !gameInactive)
            {
                Time.timeScale = 1f;
            }
        }

        public void OnPassengerDroppedOff(bool fastDelivery)
        {
            if (!HasPassenger) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            Vector3 dropOffPosition = ActiveTarget != null ? ActiveTarget.position : transform.position;
            HasPassenger = false;
            ActiveDestinationName = "";
            deliveryTimerExpired = false;

            int fareBefore = GameManager.Instance != null ? GameManager.Instance.CurrentFare : 0;
            int appliedCombo = 1;

            PassengerTrait completedTrait = CurrentTrait;
            int currentBaseFare = baseFareReward;
            int smoothBonusAward = 0;

            switch (completedTrait)
            {
                case PassengerTrait.NervousGrandma:
                    currentBaseFare = grandmaBaseFare;
                    if (IsGrandmaSmoothIntact && !hadCrashDuringRide)
                    {
                        smoothBonusAward = grandmaSmoothBonus;
                        GameManager.Instance?.RecordSmoothRide();
                    }
                    break;
                case PassengerTrait.ThrillVip:
                    currentBaseFare = vipFareReward;
                    break;
                case PassengerTrait.GetawaySuspect:
                    currentBaseFare = getawayFareReward;
                    GameManager.Instance?.RecordGetawayCompleted();
                    GameManager.Instance?.ClearWantedLevel();
                    BreakOffAllPatrolChases();
                    break;
            }

            if (GameManager.Instance != null)
            {
                if (!fastDelivery)
                {
                    GameManager.Instance.ResetCombo();
                }

                GameManager.Instance.AddFare(currentBaseFare + smoothBonusAward, fastDelivery);
                appliedCombo = GameManager.Instance.ComboMultiplier;
            }

            int earnedAmount = GameManager.Instance != null
                ? Mathf.Max(currentBaseFare + smoothBonusAward, GameManager.Instance.CurrentFare - fareBefore)
                : currentBaseFare + smoothBonusAward;

            AudioManager.Instance?.PlayCash(fastDelivery ? appliedCombo : 1);
            int tipAmount = Mathf.Max(0, earnedAmount - currentBaseFare - smoothBonusAward);
            Color traitColor = GetActiveZoneColor();
            SpawnDeliveryPopup(dropOffPosition, currentBaseFare, tipAmount, smoothBonusAward, fastDelivery ? appliedCombo : 1, completedTrait);
            SpawnDropOffWalker(dropOffPosition, traitColor);
            SpawnCoinBurst(dropOffPosition);

            if (GameManager.Instance == null || GameManager.Instance.IsGameActive)
            {
                SpawnNextPassenger();
            }
            else
            {
                ActiveTarget = null;
                UpdateZoneIndicatorVisual();
            }
        }

        /// <summary>
        /// Central anti-farm stunt reward gate: only active while carrying a non-Grandma passenger,
        /// capped at $45 cash and +15% Nitro per fare (shared with VIP excitement tips).
        /// </summary>
        public bool TryAwardStuntBonus(int requestedCash, float requestedNitro, string label, Vector3 worldPos, bool isNearMiss)
        {
            if (!HasPassenger) return false;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return false;
            if (CurrentTrait == PassengerTrait.NervousGrandma) return false;

            bool isVip = CurrentTrait == PassengerTrait.ThrillVip;
            int scaledCash = isVip ? requestedCash * 2 : requestedCash;
            int capCash = MaxStuntCashPerFare;

            int remainingCash = Mathf.Max(0, capCash - fareStuntCashEarned);
            float remainingNitro = Mathf.Max(0f, maxStuntNitroPerFare - fareStuntNitroEarned);
            if (remainingCash <= 0 && remainingNitro <= 0.1f)
            {
                if (!shownStuntCapPopup)
                {
                    shownStuntCapPopup = true;
                    WorldPopup.Show(worldPos + Vector3.up * 1.0f, "MAX STUNT TIPS!", new Color(0.95f, 0.86f, 0.45f, 1f), 0.9f);
                }
                return false;
            }

            int cashToAward = Mathf.Min(scaledCash, remainingCash);
            float nitroToAward = Mathf.Min(requestedNitro, remainingNitro);

            fareStuntCashEarned += cashToAward;
            fareStuntNitroEarned += nitroToAward;

            if (cashToAward > 0)
            {
                GameManager.Instance?.AddStuntFare(cashToAward);
            }
            if (nitroToAward > 0.1f && cachedTaxi != null)
            {
                cachedTaxi.AddNitro(nitroToAward);
            }

            if (isNearMiss)
            {
                if (Time.time <= nearMissStreakExpireTime) nearMissStreak++;
                else nearMissStreak = 1;
                nearMissStreakExpireTime = Time.time + 4.5f;

                GameManager.Instance?.RecordNearMiss();
                AudioManager.Instance?.PlayWhoosh();
                if (cachedTaxi != null && nearMissStreak >= 2)
                {
                    cachedTaxi.AddNitro(4f);
                }
                CameraFollow.Instance?.TriggerShake(0.08f, Mathf.Min(0.22f, 0.10f + nearMissStreak * 0.025f));
                label = nearMissStreak >= 2 ? $"NEAR MISS x{nearMissStreak}!" : label;
            }
            else
            {
                GameManager.Instance?.RecordDrift();
            }
            float streakPitch = isNearMiss ? 1.0f + Mathf.Min(nearMissStreak - 1, 5) * 0.08f : 1.0f;
            AudioManager.Instance?.PlayStunt(isVip ? 1.15f * streakPitch : streakPitch);

            string vipTag = isVip ? "VIP 2x " : "";
            string cashText = cashToAward > 0 ? $" +${cashToAward}" : " +NITRO";
            Color popCol = isVip ? new Color(1f, 0.86f, 0.20f, 1f) : new Color(0.28f, 0.96f, 1f, 1f);
            WorldPopup.Show(worldPos + Vector3.up * 1.05f, $"{vipTag}{label}{cashText}", popCol, 1.0f);
            return true;
        }

        public void NotifyCrash()
        {
            if (!HasPassenger) return;
            hadCrashDuringRide = true;
            if (CurrentTrait == PassengerTrait.NervousGrandma && IsGrandmaSmoothIntact)
            {
                FailGrandmaSmoothBonus("OUCH! SMOOTH BONUS LOST");
            }
        }

        /// <summary>
        /// Reduces remaining passenger patience (e.g., after hitting a pedestrian).
        /// </summary>
        public void ReducePatience(float seconds)
        {
            if (!HasPassenger || seconds <= 0f) return;
            deliveryStartTime -= seconds;
            if (!deliveryTimerExpired && (Time.time - deliveryStartTime > ActiveDeliveryTimeLimit))
            {
                deliveryTimerExpired = true;
                GameManager.Instance?.ResetCombo();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            if (ActiveTarget == null || !IsPlayerCollider(other)) return;

            float maxAllowedDist = (triggerZone != null ? triggerZone.radius : zoneRadius) + 2.5f;
            if (Vector2.Distance(other.transform.position, ActiveTarget.position) > maxAllowedDist)
            {
                return;
            }

            if (HasPassenger)
            {
                bool fastAndClean = (Time.time - deliveryStartTime) <= ActiveDeliveryTimeLimit && !hadCrashDuringRide;
                OnPassengerDroppedOff(fastAndClean);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            if (ActiveTarget == null || HasPassenger || !IsPlayerCollider(other)) return;

            Rigidbody2D rb = other.attachedRigidbody != null ? other.attachedRigidbody : other.GetComponentInParent<Rigidbody2D>();
            float speed = rb != null ? UnityCompat.GetVelocity(rb).magnitude : 0f;

            if (speed <= maxBoardingSpeed)
            {
                boardingTimer += Time.deltaTime;
                if (boardingTimer >= requiredStopTime)
                {
                    OnPassengerPickedUp();
                }
            }
            else
            {
                boardingTimer = Mathf.Max(0f, boardingTimer - Time.deltaTime * 0.5f);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (IsPlayerCollider(other))
            {
                boardingTimer = 0f;
            }
        }

        private static bool IsPlayerCollider(Collider2D other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player")) return true;
            if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player")) return true;

            Transform current = other.transform;
            while (current != null)
            {
                if (current.CompareTag("Player")) return true;
                current = current.parent;
            }
            return false;
        }

        private static int PickNextIndex(Transform[] points, int previousIndex, Vector3? avoidPosition)
        {
            if (points.Length <= 1) return 0;

            List<int> candidates = new List<int>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] == null || i == previousIndex) continue;
                if (avoidPosition.HasValue && Vector2.Distance(points[i].position, avoidPosition.Value) < 2.5f)
                {
                    continue;
                }
                candidates.Add(i);
            }

            if (candidates.Count > 0)
            {
                return candidates[Random.Range(0, candidates.Count)];
            }

            int fallback = Random.Range(0, points.Length);
            int guard = 0;
            while ((fallback == previousIndex || points[fallback] == null) && guard < 12)
            {
                fallback = Random.Range(0, points.Length);
                guard++;
            }
            return fallback;
        }

        private void SyncZonePosition()
        {
            if (ActiveTarget == null) return;
            transform.position = new Vector3(ActiveTarget.position.x, ActiveTarget.position.y, 0f);
        }

        private void EnsureZoneIndicator()
        {
            Transform existing = transform.Find("ZoneIndicator");
            GameObject indicatorObj;
            if (existing != null)
            {
                indicatorObj = existing.gameObject;
            }
            else
            {
                indicatorObj = new GameObject("ZoneIndicator");
                indicatorObj.transform.SetParent(transform, false);
                indicatorObj.transform.localPosition = Vector3.zero;
            }

            zoneRenderer = indicatorObj.GetComponent<SpriteRenderer>();
            if (zoneRenderer == null)
            {
                zoneRenderer = indicatorObj.AddComponent<SpriteRenderer>();
            }

            generatedZoneSprite = CreateZoneBracketSprite(96);
            zoneRenderer.sprite = generatedZoneSprite;
            // Phase 0 verified: above LevelAtmosphere tint (3), below Vehicles (6/7)
            zoneRenderer.sortingOrder = 5;

            if (generatedRippleSprite == null)
            {
                generatedRippleSprite = CreateRippleRingSprite(64);
            }
            rippleRingA = EnsureZoneChildRing(indicatorObj.transform, "ZoneRipple_A", generatedRippleSprite, 5);
            rippleRingB = EnsureZoneChildRing(indicatorObj.transform, "ZoneRipple_B", generatedRippleSprite, 5);

            Transform existingLbl = indicatorObj.transform.Find("ZoneGroundLabel");
            GameObject lblObj = existingLbl != null ? existingLbl.gameObject : new GameObject("ZoneGroundLabel");
            if (existingLbl == null) lblObj.transform.SetParent(indicatorObj.transform, false);
            lblObj.transform.localPosition = new Vector3(0f, -0.34f, 0f);
            lblObj.transform.localScale = Vector3.one * 0.25f;
            zoneGroundLabel = lblObj.GetComponent<TextMeshPro>();
            if (zoneGroundLabel == null) zoneGroundLabel = lblObj.AddComponent<TextMeshPro>();
            zoneGroundLabel.alignment = TextAlignmentOptions.Center;
            zoneGroundLabel.fontSize = 6.2f;
            zoneGroundLabel.fontStyle = FontStyles.Bold;
            zoneGroundLabel.enableWordWrapping = false;
            zoneGroundLabel.outlineWidth = 0.22f;
            zoneGroundLabel.outlineColor = new Color32(10, 14, 22, 220);
            zoneGroundLabel.sortingOrder = 5;

            EnsureSharedWalkerSprite();
            Transform existingWalker = transform.Find("WaitingPassenger");
            GameObject walkerObj = existingWalker != null ? existingWalker.gameObject : new GameObject("WaitingPassenger");
            if (existingWalker == null) walkerObj.transform.SetParent(transform, false);
            walkerObj.transform.localPosition = new Vector3(0.95f, 0.85f, 0f);
            primaryWaitingPassenger = walkerObj.GetComponent<SpriteRenderer>();
            if (primaryWaitingPassenger == null) primaryWaitingPassenger = walkerObj.AddComponent<SpriteRenderer>();
            primaryWaitingPassenger.sprite = sharedWalkerSprite;
            primaryWaitingPassenger.sortingOrder = 15;

            EnsureBoardingRing();
            EnsureBustRing();
            UpdateZoneIndicatorVisual();
        }

        private static SpriteRenderer EnsureZoneChildRing(Transform parent, string name, Sprite sprite, int sortingOrder)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null) go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void EnsureBustRing()
        {
            if (bustRingRenderer != null) return;
            GameObject ringObj = new GameObject("BustProgressRing");
            ringObj.transform.SetParent(transform, false);
            bustRingRenderer = ringObj.AddComponent<LineRenderer>();
            bustRingRenderer.useWorldSpace = true;
            bustRingRenderer.loop = false;
            bustRingRenderer.startWidth = 0.28f;
            bustRingRenderer.endWidth = 0.28f;
            bustRingRenderer.positionCount = 0;
            bustRingRenderer.sortingOrder = 14;
            bustRingMaterial = new Material(Shader.Find("Sprites/Default"));
            bustRingRenderer.material = bustRingMaterial;
            bustRingRenderer.startColor = new Color(1f, 0.14f, 0.18f, 0.96f);
            bustRingRenderer.endColor = new Color(1f, 0.45f, 0.12f, 0.96f);
            bustRingRenderer.enabled = false;
        }

        private void UpdateBustRing()
        {
            if (bustRingRenderer == null) return;
            if (!CanBeBustedNow || cachedPlayerTransform == null)
            {
                if (bustRingRenderer.enabled) bustRingRenderer.enabled = false;
                return;
            }

            float maxBust = 0f;
            if (cachedPatrols != null)
            {
                for (int i = 0; i < cachedPatrols.Length; i++)
                {
                    if (cachedPatrols[i] != null && cachedPatrols[i].BustProgressNormalized > maxBust)
                    {
                        maxBust = cachedPatrols[i].BustProgressNormalized;
                    }
                }
            }

            if (maxBust <= 0.05f)
            {
                if (bustRingRenderer.enabled) bustRingRenderer.enabled = false;
                return;
            }

            bustRingRenderer.enabled = true;
            Vector3 center = cachedPlayerTransform.position;
            const float radius = 1.65f;
            int activeCount = Mathf.Clamp(Mathf.CeilToInt(maxBust * BoardingRingSegments) + 1, 2, BoardingRingSegments + 1);
            bustRingRenderer.positionCount = activeCount;
            float totalAngle = maxBust * Mathf.PI * 2f;

            for (int i = 0; i < activeCount; i++)
            {
                float t = (float)i / (activeCount - 1);
                float angle = (Mathf.PI * 0.5f) - (t * totalAngle);
                bustRingRenderer.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * radius, center.y + Mathf.Sin(angle) * radius, 0f));
            }
        }

        private void EnsureBoardingRing()
        {
            Transform existing = transform.Find("BoardingProgressRing");
            GameObject ringObj;
            if (existing != null)
            {
                ringObj = existing.gameObject;
            }
            else
            {
                ringObj = new GameObject("BoardingProgressRing");
                ringObj.transform.SetParent(transform, false);
                ringObj.transform.localPosition = Vector3.zero;
            }

            boardingRingRenderer = ringObj.GetComponent<LineRenderer>();
            if (boardingRingRenderer == null)
            {
                boardingRingRenderer = ringObj.AddComponent<LineRenderer>();
            }

            boardingRingRenderer.useWorldSpace = true;
            boardingRingRenderer.loop = false;
            boardingRingRenderer.startWidth = 0.24f;
            boardingRingRenderer.endWidth = 0.24f;
            boardingRingRenderer.positionCount = 0;
            boardingRingRenderer.sortingOrder = 12;
            boardingRingMaterial = new Material(Shader.Find("Sprites/Default"));
            boardingRingRenderer.material = boardingRingMaterial;
            boardingRingRenderer.startColor = new Color(1f, 0.92f, 0.22f, 1f);
            boardingRingRenderer.endColor = new Color(0.28f, 1f, 0.48f, 1f);
            boardingRingRenderer.enabled = false;
        }

        private void UpdateBoardingRing()
        {
            if (boardingRingRenderer == null) return;
            if (HasPassenger)
            {
                if (boardingRingRenderer.enabled) boardingRingRenderer.enabled = false;
                return;
            }

            float activeProgress = PrimaryBoardingProgress;
            Color activeColor = GetActiveZoneColor();
            for (int i = 0; i < extraOffers.Count; i++)
            {
                ChoicePickupBay bay = extraOffers[i];
                if (bay != null && bay.BoardingProgress > activeProgress)
                {
                    activeProgress = bay.BoardingProgress;
                    activeColor = bay.ZoneColor;
                }
            }

            if (activeProgress <= 0.01f)
            {
                if (boardingRingRenderer.enabled) boardingRingRenderer.enabled = false;
                return;
            }

            if (cachedPlayerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) cachedPlayerTransform = playerObj.transform;
            }

            boardingRingRenderer.enabled = true;
            boardingRingRenderer.startColor = Color.Lerp(Color.white, activeColor, 0.45f);
            boardingRingRenderer.endColor = activeColor;

            Vector3 center = cachedPlayerTransform != null ? cachedPlayerTransform.position : transform.position;
            const float radius = 1.50f;
            int activeCount = Mathf.Clamp(Mathf.CeilToInt(activeProgress * BoardingRingSegments) + 1, 2, BoardingRingSegments + 1);
            boardingRingRenderer.positionCount = activeCount;
            float totalAngle = activeProgress * Mathf.PI * 2f;

            for (int i = 0; i < activeCount; i++)
            {
                float t = (float)i / (activeCount - 1);
                float angle = (Mathf.PI * 0.5f) - (t * totalAngle);
                boardingRingRenderer.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * radius, center.y + Mathf.Sin(angle) * radius, 0f));
            }
        }

        private void EnsureSharedWalkerSprite()
        {
            if (sharedWalkerSprite != null) return;
            const int size = 32;
            sharedWalkerTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float c = (size - 1) * 0.5f;
            Color outline = new Color(0.08f, 0.10f, 0.14f, 0.95f);
            Color headTone = new Color(0.98f, 0.90f, 0.78f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - c) / c;
                    float ny = (y - c) / c;
                    // Top-down rounded shoulders + crisp head center
                    float bodyDist = Mathf.Sqrt((nx * nx) / (0.82f * 0.82f) + (ny * ny) / (0.58f * 0.58f));
                    float headDist = Mathf.Sqrt(nx * nx + ny * ny) / 0.42f;
                    Color px = Color.clear;
                    if (headDist <= 0.85f)
                    {
                        px = headTone;
                    }
                    else if (headDist <= 1.05f)
                    {
                        px = outline;
                    }
                    else if (bodyDist <= 0.88f)
                    {
                        px = Color.white;
                    }
                    else if (bodyDist <= 1.04f)
                    {
                        px = outline;
                    }
                    sharedWalkerTexture.SetPixel(x, y, px);
                }
            }
            sharedWalkerTexture.Apply();
            sharedWalkerSprite = Sprite.Create(sharedWalkerTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 28f);
        }

        internal static void AnimateWaitingPassenger(SpriteRenderer sr, Vector3 bayCenter, Vector3 curbOffset, Transform playerTransform, Color traitColor, float boardingProgress, float timeOffset)
        {
            if (sr == null) return;

            Vector3 curbWorld = new Vector3(bayCenter.x + curbOffset.x, bayCenter.y + curbOffset.y, 0f);
            float clamped = Mathf.Clamp01(boardingProgress);

            if (clamped > 0.01f && playerTransform != null)
            {
                Vector3 taxiPos = new Vector3(playerTransform.position.x, playerTransform.position.y, 0f);
                float moveT = Mathf.SmoothStep(0f, 1f, clamped);
                Vector3 dir = taxiPos - curbWorld;
                Vector3 perp = dir.sqrMagnitude > 0.0001f
                    ? new Vector3(-dir.y, dir.x, 0f).normalized
                    : Vector3.right;
                float stepWobble = Mathf.Sin(clamped * Mathf.PI * 5f) * 0.07f * (1f - moveT * 0.6f);

                sr.transform.position = Vector3.Lerp(curbWorld, taxiPos, moveT) + perp * stepWobble;
                float scale = Mathf.Lerp(0.86f, 0.42f, moveT);
                sr.transform.localScale = Vector3.one * scale;
                float alpha = clamped <= 0.55f ? 1f : Mathf.Lerp(1f, 0.15f, (clamped - 0.55f) / 0.45f);
                sr.color = new Color(traitColor.r, traitColor.g, traitColor.b, alpha);
            }
            else
            {
                float bob = 0.05f * Mathf.Sin(Time.time * 5.8f + timeOffset);
                sr.transform.position = curbWorld + new Vector3(0f, bob, 0f);
                sr.transform.localScale = Vector3.one * (0.86f + 0.04f * Mathf.Sin(Time.time * 4.5f + timeOffset));
                sr.color = new Color(traitColor.r, traitColor.g, traitColor.b, 1f);
            }
        }

        private void SpawnBoardingWalker(Vector3 startPos, Color traitColor)
        {
            if (cachedPlayerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) cachedPlayerTransform = playerObj.transform;
            }
            if (cachedPlayerTransform == null) return;

            EnsureSharedWalkerSprite();
            GameObject walker = new GameObject("BoardingPassenger");
            walker.transform.position = startPos;
            walker.transform.localScale = Vector3.one * 0.72f;
            SpriteRenderer sr = walker.AddComponent<SpriteRenderer>();
            sr.sprite = sharedWalkerSprite;
            sr.color = new Color(traitColor.r, traitColor.g, traitColor.b, 1f);
            sr.sortingOrder = 15;
            StartCoroutine(AnimateBoardingWalker(walker, sr, startPos, cachedPlayerTransform));
        }

        private void SpawnDropOffWalker(Vector3 bayPos, Color traitColor)
        {
            if (cachedPlayerTransform == null) return;
            EnsureSharedWalkerSprite();
            Vector3 startPos = cachedPlayerTransform.position;
            Vector3 exitTarget = bayPos + new Vector3(0.95f, 0.75f, 0f);
            GameObject walker = new GameObject("ExitingPassenger");
            walker.transform.position = startPos;
            walker.transform.localScale = Vector3.one * 0.35f;
            SpriteRenderer sr = walker.AddComponent<SpriteRenderer>();
            sr.sprite = sharedWalkerSprite;
            sr.color = new Color(traitColor.r, traitColor.g, traitColor.b, 1f);
            sr.sortingOrder = 15;
            StartCoroutine(AnimateDropOffWalker(walker, sr, startPos, exitTarget));
        }

        private static IEnumerator AnimateDropOffWalker(GameObject walker, SpriteRenderer sr, Vector3 fromPos, Vector3 toPos)
        {
            const float duration = 0.45f;
            float elapsed = 0f;
            Color baseCol = sr.color;
            while (elapsed < duration && walker != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                walker.transform.position = Vector3.Lerp(fromPos, toPos, t);
                walker.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.78f, Mathf.Min(1f, t * 2f));
                if (sr != null) sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - t);
                yield return null;
            }
            if (walker != null) Destroy(walker);
        }

        private void EnsureSharedCoinSprite()
        {
            if (sharedCoinSprite != null) return;
            const int size = 16;
            sharedCoinTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    if (r <= 0.72f) sharedCoinTexture.SetPixel(x, y, new Color(1f, 0.88f, 0.22f, 1f));
                    else if (r <= 0.92f) sharedCoinTexture.SetPixel(x, y, new Color(0.85f, 0.58f, 0.08f, 1f));
                    else sharedCoinTexture.SetPixel(x, y, Color.clear);
                }
            }
            sharedCoinTexture.Apply();
            sharedCoinSprite = Sprite.Create(sharedCoinTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 24f);
        }

        private void SpawnCoinBurst(Vector3 centerPos)
        {
            EnsureSharedCoinSprite();
            for (int i = 0; i < 8; i++)
            {
                GameObject coin = new GameObject("CoinArc");
                coin.transform.position = centerPos;
                coin.transform.localScale = Vector3.one * 0.75f;
                SpriteRenderer sr = coin.AddComponent<SpriteRenderer>();
                sr.sprite = sharedCoinSprite;
                sr.sortingOrder = 16;
                float angle = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                Vector3 vel = new Vector3(Mathf.Cos(angle) * Random.Range(2.2f, 4.0f), Mathf.Sin(angle) * Random.Range(2.0f, 3.8f) + 1.5f, 0f);
                StartCoroutine(AnimateCoin(coin, sr, vel));
            }
        }

        private static IEnumerator AnimateCoin(GameObject coin, SpriteRenderer sr, Vector3 vel)
        {
            const float life = 0.55f;
            float elapsed = 0f;
            while (elapsed < life && coin != null)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / life);
                coin.transform.position += vel * dt;
                vel.y -= 7.5f * dt;
                if (sr != null) sr.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }
            if (coin != null) Destroy(coin);
        }

        private static IEnumerator AnimateBoardingWalker(GameObject walker, SpriteRenderer sr, Vector3 fromPos, Transform targetCar)
        {
            const float duration = 0.35f;
            float elapsed = 0f;
            Color baseCol = sr.color;

            while (elapsed < duration && walker != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 toPos = targetCar != null ? targetCar.position : fromPos;
                walker.transform.position = Vector3.Lerp(fromPos, toPos, t);
                walker.transform.localScale = Vector3.one * Mathf.Lerp(0.72f, 0.28f, t);
                if (sr != null)
                {
                    sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - t);
                }
                yield return null;
            }

            if (walker != null) Destroy(walker);
        }

        private void UpdateZoneIndicatorVisual()
        {
            if (zoneRenderer == null) return;

            bool visible = showZoneIndicator && ActiveTarget != null &&
                           (GameManager.Instance == null || GameManager.Instance.IsGameActive);
            zoneRenderer.enabled = visible;
            if (rippleRingA != null) rippleRingA.enabled = visible;
            if (rippleRingB != null) rippleRingB.enabled = visible;
            if (primaryWaitingPassenger != null) primaryWaitingPassenger.enabled = visible && !HasPassenger;
            if (zoneGroundLabel != null) zoneGroundLabel.gameObject.SetActive(visible);
            if (!visible) return;

            Color c = GetActiveZoneColor();
            zoneRenderer.color = c;
            if (primaryWaitingPassenger != null && !HasPassenger)
            {
                AnimateWaitingPassenger(primaryWaitingPassenger, transform.position, new Vector3(0.95f, 0.85f, 0f), cachedPlayerTransform, c, PrimaryBoardingProgress, 0f);
            }
            if (zoneGroundLabel != null)
            {
                zoneGroundLabel.text = HasPassenger ? "DROP OFF" : "PICKUP";
                zoneGroundLabel.color = new Color(c.r, c.g, c.b, 0.94f);
            }
        }

        private void AnimateZoneIndicator()
        {
            if (zoneRenderer == null || !zoneRenderer.enabled) return;

            float primaryProgress = PrimaryBoardingProgress;
            float baseDiameter = (triggerZone != null ? triggerZone.radius : zoneRadius) * 1.72f;
            // Tighten brackets slightly as PrimaryBoardingProgress fills for tactile parking feedback
            float tighten = HasPassenger ? 1f : Mathf.Lerp(1f, 0.80f, primaryProgress);
            float pulse = 1f + 0.045f * Mathf.Sin(Time.time * 5.5f);
            zoneRenderer.transform.localScale = Vector3.one * (baseDiameter * tighten * pulse);

            Color c = GetActiveZoneColor();
            AnimateRipple(rippleRingA, c, Mathf.Repeat(Time.time * 0.72f, 1f));
            AnimateRipple(rippleRingB, c, Mathf.Repeat(Time.time * 0.72f + 0.5f, 1f));

            if (primaryWaitingPassenger != null)
            {
                primaryWaitingPassenger.enabled = !HasPassenger;
                if (!HasPassenger)
                {
                    AnimateWaitingPassenger(primaryWaitingPassenger, transform.position, new Vector3(0.95f, 0.85f, 0f), cachedPlayerTransform, c, primaryProgress, 0f);
                }
            }
        }

        private static void AnimateRipple(SpriteRenderer sr, Color baseCol, float phase)
        {
            if (sr == null) return;
            sr.transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.32f, phase);
            sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, (1f - phase) * 0.52f);
        }

        private Sprite CreateZoneBracketSprite(int size)
        {
            generatedZoneTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            int pad = 5;
            int thick = 6;
            int arm = 24;
            int dashGap = 10;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inOuter = x >= pad && x < size - pad && y >= pad && y < size - pad;
                    Color pixel = Color.clear;

                    if (inOuter)
                    {
                        bool onLeft = x < pad + thick;
                        bool onRight = x >= size - pad - thick;
                        bool onBottom = y < pad + thick;
                        bool onTop = y >= size - pad - thick;

                        bool inCornerX = x < pad + arm || x >= size - pad - arm;
                        bool inCornerY = y < pad + arm || y >= size - pad - arm;

                        bool cornerBracket = ((onLeft || onRight) && inCornerY) || ((onBottom || onTop) && inCornerX);
                        bool dashedEdge = ((onBottom || onTop) && ((x / dashGap) % 2 == 0)) ||
                                          ((onLeft || onRight) && ((y / dashGap) % 2 == 0));

                        if (cornerBracket)
                        {
                            pixel = Color.white;
                        }
                        else if (dashedEdge)
                        {
                            pixel = new Color(1f, 1f, 1f, 0.58f);
                        }
                        else if (x >= pad + thick + 3 && x < size - pad - thick - 3 && y >= pad + thick + 3 && y < size - pad - thick - 3)
                        {
                            // Subtle painted parking bay wash
                            pixel = new Color(1f, 1f, 1f, 0.12f);
                        }
                    }

                    generatedZoneTexture.SetPixel(x, y, pixel);
                }
            }

            generatedZoneTexture.Apply();
            return Sprite.Create(generatedZoneTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private Sprite CreateRippleRingSprite(int size)
        {
            generatedRippleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                    Color px = (r >= 0.80f && r <= 0.96f) ? Color.white : Color.clear;
                    generatedRippleTexture.SetPixel(x, y, px);
                }
            }
            generatedRippleTexture.Apply();
            return Sprite.Create(generatedRippleTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private void BuildDropOffDestinationNames()
        {
            if (dropOffPoints == null || dropOffPoints.Length == 0)
            {
                dropOffDestinationNames = System.Array.Empty<string>();
                return;
            }

            string[] knownLandmarks =
            {
                "CentralFountainPlaza", "SW_ParkPond", "SE_SchoolTrack", "NE_StripMall", "NE_GasStation",
                "CentralSunsetPlaza", "MultiStoreyCarPark", "Night_HelipadHQ", "Night_ContainerYard"
            };
            string[] cleanLandmarkNames =
            {
                "Fountain Plaza", "Park Pond", "School Track", "Strip Mall", "Gas Station",
                "Sunset Plaza", "Car Park", "Helipad HQ", "Container Yard"
            };

            List<KeyValuePair<Vector2, string>> landmarks = new List<KeyValuePair<Vector2, string>>();
            for (int i = 0; i < knownLandmarks.Length; i++)
            {
                GameObject lm = GameObject.Find(knownLandmarks[i]);
                if (lm != null)
                {
                    landmarks.Add(new KeyValuePair<Vector2, string>(lm.transform.position, cleanLandmarkNames[i]));
                }
            }

            string sceneName = SceneManager.GetActiveScene().name;
            string[] fallbacks;
            if (sceneName.Contains("Level3") || sceneName.Contains("Night"))
            {
                fallbacks = new[] { "Neon Arcade", "Metro Tower", "Harbor Pier", "East Foundry", "Dockside Club", "North Overpass", "West Depot", "Starlight Alley" };
            }
            else if (sceneName.Contains("Level2") || sceneName.Contains("Downtown"))
            {
                fallbacks = new[] { "Civic Plaza", "Sunset Diner", "Grand Hotel", "Market Row", "Clock Tower", "Canal Bridge", "Midtown Bank", "West Gallery" };
            }
            else
            {
                fallbacks = new[] { "Oakview Ave", "Maple Court", "Sunny Bakery", "Willow Lane", "Corner Cafe", "Cedar Park", "Pine Ridge", "Elm Street" };
            }

            dropOffDestinationNames = new string[dropOffPoints.Length];
            const float maxMatchDistSqr = 14f * 14f;
            int fallbackCursor = 0;

            for (int i = 0; i < dropOffPoints.Length; i++)
            {
                Transform pt = dropOffPoints[i];
                if (pt == null)
                {
                    dropOffDestinationNames[i] = "City Bay";
                    continue;
                }

                Vector2 pos = pt.position;
                float bestSqr = maxMatchDistSqr;
                string bestName = null;
                for (int k = 0; k < landmarks.Count; k++)
                {
                    float sqr = (pos - landmarks[k].Key).sqrMagnitude;
                    if (sqr <= bestSqr)
                    {
                        bestSqr = sqr;
                        bestName = landmarks[k].Value;
                    }
                }

                if (bestName != null)
                {
                    dropOffDestinationNames[i] = bestName;
                }
                else
                {
                    dropOffDestinationNames[i] = fallbacks[fallbackCursor % fallbacks.Length];
                    fallbackCursor++;
                }
            }
        }

        private void AutoDiscoverPointsIfNeeded()
        {
            bool needPickups = pickupPoints == null || pickupPoints.Length == 0;
            bool needDropOffs = dropOffPoints == null || dropOffPoints.Length == 0;
            if (!needPickups && !needDropOffs) return;

            Transform[] allTransforms = UnityCompat.FindAll<Transform>();
            List<Transform> foundPickups = new List<Transform>();
            List<Transform> foundDropOffs = new List<Transform>();

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null || t == transform) continue;
                string objName = t.name;

                if (needPickups && objName.Contains("Pickup") && !objName.Equals("PickupPoints"))
                {
                    if (t.GetComponent<PickupHazard>() == null)
                    {
                        foundPickups.Add(t);
                    }
                }
                else if (needDropOffs && objName.Contains("DropOff") && !objName.Equals("DropOffPoints"))
                {
                    foundDropOffs.Add(t);
                }
            }

            if (needPickups && foundPickups.Count > 0) pickupPoints = foundPickups.ToArray();
            if (needDropOffs && foundDropOffs.Count > 0) dropOffPoints = foundDropOffs.ToArray();
        }

        private void SpawnDeliveryPopup(Vector3 position, int baseAmount, int tipAmount, int smoothBonus, int comboMultiplier, PassengerTrait trait)
        {
            string prefix = trait == PassengerTrait.ThrillVip ? "VIP "
                : (trait == PassengerTrait.GetawaySuspect ? "GETAWAY! "
                : (smoothBonus > 0 ? "SMOOTH! " : ""));

            string text;
            if (smoothBonus > 0)
                text = $"{prefix}+${baseAmount} +${smoothBonus} CALM";
            else if (tipAmount > 0 && comboMultiplier > 1)
                text = $"{prefix}+${baseAmount} +${tipAmount} TIP! x{comboMultiplier}";
            else if (tipAmount > 0)
                text = $"{prefix}+${baseAmount} +${tipAmount} TIP!";
            else
                text = $"{prefix}+${baseAmount}";

            Color col = (tipAmount > 0 || comboMultiplier > 1 || smoothBonus > 0)
                ? new Color(1f, 0.88f, 0.22f, 1f)
                : new Color(0.30f, 1f, 0.50f, 1f);

            WorldPopup.Show(new Vector3(position.x, position.y + 0.9f, 0f), text, col, 1.15f);
        }
    }

    /// <summary>
    /// Additional simultaneous waiting passenger bay so the player chooses between 3 live fares on the map.
    /// </summary>
    public class ChoicePickupBay : MonoBehaviour
    {
        public Color ZoneColor { get; private set; }
        public float BoardingProgress => requiredStopTime > 0f ? Mathf.Clamp01(boardingTimer / requiredStopTime) : 0f;

        private PassengerManager owner;
        private Transform targetPoint;
        private Transform playerTransform;
        private PassengerTrait trait;
        private SpriteRenderer bracketRenderer;
        private SpriteRenderer rippleRenderer;
        private SpriteRenderer waitingPassengerRenderer;
        private float requiredStopTime;
        private float maxBoardingSpeed;
        private float baseDiameter;
        private float boardingTimer;
        private float animTimeOffset;

        public void Init(PassengerManager pm, Transform point, PassengerTrait t, Color color, string label,
            Sprite bracketSprite, Sprite rippleSprite, Sprite walkerSprite, Transform player, float radius, float stopTime, float maxSpeed)
        {
            owner = pm;
            targetPoint = point;
            playerTransform = player;
            trait = t;
            ZoneColor = color;
            requiredStopTime = stopTime;
            maxBoardingSpeed = maxSpeed;
            baseDiameter = Mathf.Max(0.5f, radius) * 1.65f;
            animTimeOffset = Random.Range(0f, 6.28f);

            CircleCollider2D col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = Mathf.Max(0.5f, radius);

            GameObject vis = new GameObject("Bracket");
            vis.transform.SetParent(transform, false);
            bracketRenderer = vis.AddComponent<SpriteRenderer>();
            bracketRenderer.sprite = bracketSprite;
            bracketRenderer.color = color;
            bracketRenderer.sortingOrder = 5;

            GameObject rip = new GameObject("Ripple");
            rip.transform.SetParent(transform, false);
            rippleRenderer = rip.AddComponent<SpriteRenderer>();
            rippleRenderer.sprite = rippleSprite;
            rippleRenderer.color = new Color(color.r, color.g, color.b, 0.45f);
            rippleRenderer.sortingOrder = 5;

            if (walkerSprite != null)
            {
                GameObject walkerObj = new GameObject("WaitingPassenger");
                walkerObj.transform.SetParent(transform, false);
                walkerObj.transform.localPosition = new Vector3(0.95f, 0.85f, 0f);
                waitingPassengerRenderer = walkerObj.AddComponent<SpriteRenderer>();
                waitingPassengerRenderer.sprite = walkerSprite;
                waitingPassengerRenderer.color = color;
                waitingPassengerRenderer.sortingOrder = 15;
            }

            GameObject lblObj = new GameObject("OfferTag");
            lblObj.transform.SetParent(transform, false);
            lblObj.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            TMPro.TextMeshPro tmp = lblObj.AddComponent<TMPro.TextMeshPro>();
            tmp.text = label;
            tmp.fontSize = 3.8f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(10, 14, 22, 235);
            tmp.enableWordWrapping = false;
            tmp.sortingOrder = 14;
        }

        private void Update()
        {
            float progress = BoardingProgress;
            if (bracketRenderer != null)
            {
                float tighten = Mathf.Lerp(1f, 0.78f, progress);
                float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 5.2f);
                bracketRenderer.transform.localScale = Vector3.one * (baseDiameter * tighten * pulse);
            }
            if (rippleRenderer != null)
            {
                float phase = Mathf.Repeat(Time.time * 0.65f + 0.3f, 1f);
                rippleRenderer.transform.localScale = Vector3.one * (baseDiameter * Mathf.Lerp(0.55f, 1.25f, phase));
                rippleRenderer.color = new Color(ZoneColor.r, ZoneColor.g, ZoneColor.b, (1f - phase) * 0.48f);
            }
            if (waitingPassengerRenderer != null)
            {
                if (playerTransform == null)
                {
                    GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                    if (playerObj != null) playerTransform = playerObj.transform;
                }
                PassengerManager.AnimateWaitingPassenger(waitingPassengerRenderer, transform.position, new Vector3(0.95f, 0.85f, 0f), playerTransform, ZoneColor, progress, animTimeOffset);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (owner == null || owner.HasPassenger) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;

            Transform p = ResolvePlayerTransform(other);
            if (p == null) return;
            if (playerTransform == null) playerTransform = p;

            Rigidbody2D rb = p.GetComponentInParent<Rigidbody2D>();
            float speed = rb != null ? UnityCompat.GetVelocity(rb).magnitude : 0f;
            if (speed <= maxBoardingSpeed)
            {
                boardingTimer += Time.deltaTime;
                if (boardingTimer >= requiredStopTime)
                {
                    owner.PickUpChoiceOffer(targetPoint, trait);
                }
            }
            else
            {
                boardingTimer = Mathf.Max(0f, boardingTimer - Time.deltaTime * 0.5f);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (ResolvePlayerTransform(other) != null)
            {
                boardingTimer = 0f;
            }
        }

        private static Transform ResolvePlayerTransform(Collider2D other)
        {
            if (other == null) return null;
            Transform p = other.transform;
            while (p != null && !p.CompareTag("Player")) p = p.parent;
            return p;
        }
    }
}
