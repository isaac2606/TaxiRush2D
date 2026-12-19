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
        public bool IsGameActive { get; private set; } = true;

        public event Action<float> OnTimerUpdated;
        public event Action<int, int> OnFareUpdated;
        public event Action<int> OnComboUpdated;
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

            TimeRemaining = levelDurationSeconds;
            CurrentFare = 0;
            BaseFares = 0;
            TotalTips = 0;
            TotalPenalties = 0;
            DamageTaken = 0f;
            ComboMultiplier = 1;
            IsGameActive = true;
        }

        private void Start()
        {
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

            if (fastDeliveryBonus)
            {
                int clampedMaxCombo = Mathf.Max(1, maxComboMultiplier);
                ComboMultiplier = Mathf.Min(ComboMultiplier + 1, clampedMaxCombo);
                int totalAward = baseAmount * ComboMultiplier;
                BaseFares += baseAmount;
                TotalTips += Mathf.Max(0, totalAward - baseAmount);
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
                BaseFares += baseAmount;
                CurrentFare += baseAmount;
            }

            OnFareUpdated?.Invoke(CurrentFare, targetFareQuota);

            if (CurrentFare >= targetFareQuota)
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
    }
}
