using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Maalej
    /// Manages level countdown timer, fare/score, Speed Combo Tips, and Win/Lose conditions.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Level Rules")]
        [SerializeField] private int levelNumber = 2;
        [SerializeField] private float levelDurationSeconds = 90f;
        [SerializeField] private int targetFareQuota = 300;

        [Header("Speed Combo Tips")]
        [SerializeField] private int maxComboMultiplier = 5;
        [SerializeField] private float fastDeliveryTimeBonus = 4f;

        public int LevelNumber => levelNumber;
        public int TargetFareQuota => targetFareQuota;

        public float TimeRemaining { get; private set; }
        public int CurrentFare { get; private set; }
        public int BaseFares { get; private set; }
        public int TotalTips { get; private set; }
        public int TotalPenalties { get; private set; }
        public float DamageTaken { get; private set; }
        public int ComboMultiplier { get; private set; } = 1;
        public int WantedLevel { get; private set; }
        public int SmoothRidesCompleted { get; private set; }
        public int GetawaysCompleted { get; private set; }
        public int BustedCount { get; private set; }
        public int PedestriansHit { get; private set; }
        public int NearMissCount { get; private set; }
        public int DriftCount { get; private set; }
        public int HornScaresCount { get; private set; }
        public int StuntEarnings { get; private set; }
        public bool IsGameActive { get; private set; } = true;
        public bool QuotaReached { get; private set; }
        public bool IsRushEventActive => rushEventTimer > 0f;
        public float RushEventRemaining => Mathf.Max(0f, rushEventTimer);
        public string RushEventTitle => IsRushEventActive ? rushEventTitle : "";

        private float wantedCooldownTimer;
        private float rushEventTimer;
        private bool rushEventTriggered;
        private string rushEventTitle = "";
        private PassengerManager cachedPassengerManager;

        public event Action<float> OnTimerUpdated;
        public event Action<int, int> OnFareUpdated;
        public event Action<int> OnComboUpdated;
        public event Action<string, float> OnRushEventStarted;
        public event Action OnQuotaReached;
        public event Action OnLevelWon;
        public event Action<string> OnLevelLost;

        private bool hasBroadcastInitialState;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Time.timeScale = 1f;
            SyncLevelNumberFromScene();
            ApplyLevelBalance();

            TimeRemaining = levelDurationSeconds;
            CurrentFare = 0;
            BaseFares = 0;
            TotalTips = 0;
            TotalPenalties = 0;
            DamageTaken = 0f;
            ComboMultiplier = 1;
            WantedLevel = 0;
            SmoothRidesCompleted = 0;
            GetawaysCompleted = 0;
            BustedCount = 0;
            PedestriansHit = 0;
            NearMissCount = 0;
            DriftCount = 0;
            HornScaresCount = 0;
            StuntEarnings = 0;
            wantedCooldownTimer = 0f;
            rushEventTimer = 0f;
            rushEventTriggered = false;
            rushEventTitle = "";
            QuotaReached = false;
            IsGameActive = true;
        }

        private void Start()
        {
            cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
            BroadcastFullState();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsGameActive) return;

            if (!hasBroadcastInitialState)
            {
                hasBroadcastInitialState = true;
                BroadcastFullState();
            }

            if (cachedPassengerManager == null) cachedPassengerManager = UnityCompat.FindFirst<PassengerManager>();
            bool carryingGetaway = cachedPassengerManager != null &&
                                   cachedPassengerManager.HasPassenger &&
                                   cachedPassengerManager.CurrentTrait == PassengerTrait.GetawaySuspect;

            if (carryingGetaway)
            {
                if (WantedLevel < 2) WantedLevel = 2;
                wantedCooldownTimer = 14f;
            }
            else if (WantedLevel > 0)
            {
                wantedCooldownTimer -= Time.deltaTime;
                if (wantedCooldownTimer <= 0f)
                {
                    WantedLevel = Mathf.Max(0, WantedLevel - 1);
                    wantedCooldownTimer = WantedLevel > 0 ? 12f : 0f;
                }
            }

            // Interactive Rush Event: trigger a 15s Double Fare Frenzy once per shift (~32% in)
            if (rushEventTimer > 0f)
            {
                rushEventTimer = Mathf.Max(0f, rushEventTimer - Time.deltaTime);
            }
            else if (!rushEventTriggered && levelDurationSeconds >= 45f && TimeRemaining <= levelDurationSeconds * 0.68f)
            {
                rushEventTriggered = true;
                rushEventTimer = 15f;
                rushEventTitle = levelNumber >= 2 ? "RUSH HOUR! 2x CASH" : "DOUBLE FARE FRENZY!";
                OnRushEventStarted?.Invoke(rushEventTitle, rushEventTimer);
                AudioManager.Instance?.PlayStunt(1.32f);
                TaxiController taxi = UnityCompat.FindFirst<TaxiController>();
                Vector3 popPos = taxi != null ? taxi.transform.position + Vector3.up * 1.8f : Vector3.up * 2f;
                WorldPopup.Show(popPos, $"{rushEventTitle} (15s)", new Color(1f, 0.88f, 0.18f, 1f), 1.25f);
            }

            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                OnTimerUpdated?.Invoke(TimeRemaining);

                if (CurrentFare >= targetFareQuota)
                {
                    TriggerWin();
                }
                else
                {
                    TriggerLose("Time's up! You didn't reach the fare quota.");
                }
                return;
            }

            OnTimerUpdated?.Invoke(TimeRemaining);
        }

        /// <summary>
        /// Awards passenger delivery fare (with Speed Combo Tip multiplier & time bonus when fastDeliveryBonus is true)
        /// or flat bonus fare (e.g., FareBonus coins calling AddFare(award, false)) without resetting active combo (T07 fix).
        /// </summary>
        public void AddFare(int baseAmount, bool fastDeliveryBonus = false)
        {
            if (!IsGameActive || baseAmount <= 0) return;

            int rushMult = IsRushEventActive ? 2 : 1;
            int scaledBase = baseAmount * rushMult;

            if (fastDeliveryBonus)
            {
                int clampedMaxCombo = Mathf.Max(1, maxComboMultiplier);
                ComboMultiplier = Mathf.Min(ComboMultiplier + 1, clampedMaxCombo);
                // Smooth additive tip scaling so levels remain engaging instead of ending in 2 deliveries
                int tipBonus = (ComboMultiplier - 1) * 25 * rushMult;
                int totalAward = scaledBase + tipBonus;
                BaseFares += scaledBase;
                TotalTips += tipBonus;
                CurrentFare += totalAward;

                if (fastDeliveryTimeBonus > 0f)
                {
                    TimeRemaining += fastDeliveryTimeBonus;
                    OnTimerUpdated?.Invoke(TimeRemaining);
                }

                OnComboUpdated?.Invoke(ComboMultiplier);
            }
            else
            {
                // Preserve ComboMultiplier when collecting FareBonus pickups (TestingTable T07).
                // Slow passenger deliveries explicitly call ResetCombo() when the delivery timer expires.
                BaseFares += scaledBase;
                CurrentFare += scaledBase;
            }

            OnFareUpdated?.Invoke(CurrentFare, targetFareQuota);
            CheckQuotaReached();
        }

        /// <summary>
        /// Adds stunt earnings cleanly without double-counting into BaseFares.
        /// </summary>
        public void AddStuntFare(int amount)
        {
            if (!IsGameActive || amount <= 0) return;
            int award = IsRushEventActive ? amount * 2 : amount;
            CurrentFare += award;
            StuntEarnings += award;
            OnFareUpdated?.Invoke(CurrentFare, targetFareQuota);
            CheckQuotaReached();
        }

        private void CheckQuotaReached()
        {
            if (!QuotaReached && targetFareQuota > 0 && CurrentFare >= targetFareQuota)
            {
                QuotaReached = true;
                OnQuotaReached?.Invoke();
            }
        }

        /// <summary>
        /// Push-your-luck Cash Out: lets the player finish early once QuotaReached is true,
        /// or keep driving to chase 2-star / 3-star ratings.
        /// </summary>
        public void CashOut()
        {
            if (IsGameActive && QuotaReached)
            {
                TriggerWin();
            }
        }

        /// <summary>
        /// Adds a flat bonus fare (such as collectible fare tokens) while preserving the current Speed Combo multiplier.
        /// </summary>
        public void AddBonusFare(int amount)
        {
            AddFare(amount, false);
        }

        /// <summary>
        /// Deducts a fare penalty (e.g. crash or pedestrian hit), clamping at $0.
        /// </summary>
        public void DeductFare(int penalty)
        {
            if (!IsGameActive || penalty <= 0) return;
            TotalPenalties += penalty;
            CurrentFare = Mathf.Max(0, CurrentFare - penalty);
            OnFareUpdated?.Invoke(CurrentFare, targetFareQuota);
        }

        /// <summary>
        /// Records cumulative hull damage taken during the shift for the results breakdown.
        /// </summary>
        public void RecordDamage(float amount)
        {
            if (amount <= 0f) return;
            DamageTaken += amount;
        }

        /// <summary>
        /// Raises the player's Wanted Level (0-3) after hitting pedestrians or causing trouble.
        /// Decays automatically after staying clean for ~12-16 seconds.
        /// </summary>
        public void AddWantedLevel(int delta = 1)
        {
            if (!IsGameActive || delta <= 0) return;
            WantedLevel = Mathf.Clamp(WantedLevel + delta, 0, 3);
            wantedCooldownTimer = 14f;
        }

        public void ClearWantedLevel()
        {
            WantedLevel = 0;
            wantedCooldownTimer = 0f;
        }

        public void RecordSmoothRide() => SmoothRidesCompleted++;
        public void RecordGetawayCompleted() => GetawaysCompleted++;
        public void RecordBusted() => BustedCount++;
        public void RecordPedestrianHit() => PedestriansHit++;
        public void RecordNearMiss() => NearMissCount++;
        public void RecordDrift() => DriftCount++;
        public void RecordHornScare() => HornScaresCount++;

        /// <summary>
        /// Resets the Speed Combo multiplier back to x1 when a passenger delivery timer expires.
        /// </summary>
        public void ResetCombo()
        {
            if (!IsGameActive || ComboMultiplier == 1) return;

            ComboMultiplier = 1;
            OnComboUpdated?.Invoke(ComboMultiplier);
        }

        public void TriggerWin()
        {
            if (!IsGameActive) return;

            IsGameActive = false;
            OnLevelWon?.Invoke();
        }

        public void TriggerLose(string reason)
        {
            if (!IsGameActive) return;

            IsGameActive = false;
            OnLevelLost?.Invoke(reason);
        }

        private void BroadcastFullState()
        {
            OnTimerUpdated?.Invoke(TimeRemaining);
            OnFareUpdated?.Invoke(CurrentFare, targetFareQuota);
            OnComboUpdated?.Invoke(ComboMultiplier);
        }

        private void SyncLevelNumberFromScene()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.Contains("Level1"))
            {
                levelNumber = 1;
            }
            else if (sceneName.Contains("Level2"))
            {
                levelNumber = 2;
            }
            else if (sceneName.Contains("Level3"))
            {
                levelNumber = 3;
            }
        }

        private void ApplyLevelBalance()
        {
            if (levelNumber == 1)
            {
                levelDurationSeconds = 150f;
                targetFareQuota = 450;
            }
            else if (levelNumber == 2)
            {
                levelDurationSeconds = 165f;
                targetFareQuota = 700;
            }
            else if (levelNumber == 3)
            {
                levelDurationSeconds = 180f;
                targetFareQuota = 1000;
            }
        }
    }
}
