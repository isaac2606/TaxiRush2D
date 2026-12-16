using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Controls the In-Game HUD (Timer, Fare/Quota, Car HP, Nitro, Combo)
    /// and Pause / Win / Game Over panels.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD Elements")]
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text fareText;
        [SerializeField] private TMP_Text comboText;
        [SerializeField] private TMP_Text levelTitleText;
        [SerializeField] private Slider healthBar;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Slider nitroBar;
        [SerializeField] private int lowTimeWarningSeconds = 15;

        [Header("Overlay Panels")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private TMP_Text winSummaryText;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text gameOverReasonText;

        [Header("Level Save Override (0 = Auto-Detect From Scene Name)")]
        [SerializeField] private int levelNumberOverride = 0;

        private CarHealth boundCarHealth;
        private TaxiController boundTaxi;
        private int lastFare;
        private int lastQuota;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.enabled = true;
        }

        private void Start()
        {
            SetPausePanelVisible(false);
            if (winPanel != null) winPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);

            EnsureOptionalHudLabels();
            BindEvents();
        }

        private void EnsureOptionalHudLabels()
        {
            if (winSummaryText == null && winPanel != null)
            {
                GameObject summaryObj = new GameObject("WinSummaryText", typeof(RectTransform), typeof(TextMeshProUGUI));
                summaryObj.transform.SetParent(winPanel.transform, false);
                RectTransform rect = summaryObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, 92f);
                rect.sizeDelta = new Vector2(540f, 64f);
                TextMeshProUGUI tmp = summaryObj.GetComponent<TextMeshProUGUI>();
                if (tmp.font == null && timerText != null) tmp.font = timerText.font;
                tmp.fontSize = 26;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                winSummaryText = tmp;
            }

            Transform mmFrame = transform.Find("MinimapFrame");
            if (mmFrame != null && mmFrame.Find("RadarLabel") == null)
            {
                GameObject lblObj = new GameObject("RadarLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblObj.transform.SetParent(mmFrame, false);
                RectTransform rect = lblObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 4f);
                rect.sizeDelta = new Vector2(0f, 24f);
                TextMeshProUGUI tmp = lblObj.GetComponent<TextMeshProUGUI>();
                if (tmp.font == null && timerText != null) tmp.font = timerText.font;
                tmp.text = "CITY RADAR";
                tmp.fontSize = 16;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.86f, 0.22f, 1f);
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();
            if (Instance == this) Instance = null;
        }

        private void BindEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnTimerUpdated += UpdateTimer;
                GameManager.Instance.OnFareUpdated += UpdateFare;
                GameManager.Instance.OnComboUpdated += UpdateCombo;
                GameManager.Instance.OnLevelWon += ShowWinScreen;
                GameManager.Instance.OnLevelLost += ShowGameOverScreen;

                UpdateTimer(GameManager.Instance.TimeRemaining);
                UpdateCombo(GameManager.Instance.ComboMultiplier);
            }

            boundCarHealth = FindFirstObjectByType<CarHealth>();
            if (boundCarHealth != null)
            {
                boundCarHealth.OnHealthChanged += UpdateHealth;
                UpdateHealth(boundCarHealth.HealthNormalized);
            }

            boundTaxi = FindFirstObjectByType<TaxiController>();
            if (boundTaxi != null)
            {
                boundTaxi.OnNitroChanged += UpdateNitro;
                UpdateNitro(boundTaxi.NitroNormalized);
            }
        }

        private void UnbindEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnTimerUpdated -= UpdateTimer;
                GameManager.Instance.OnFareUpdated -= UpdateFare;
                GameManager.Instance.OnComboUpdated -= UpdateCombo;
                GameManager.Instance.OnLevelWon -= ShowWinScreen;
                GameManager.Instance.OnLevelLost -= ShowGameOverScreen;
            }

            if (boundCarHealth != null)
            {
                boundCarHealth.OnHealthChanged -= UpdateHealth;
            }

            if (boundTaxi != null)
            {
                boundTaxi.OnNitroChanged -= UpdateNitro;
            }
        }

        public void SetLevelTitle(string title)
        {
            if (levelTitleText != null) levelTitleText.text = title;
        }

        public void UpdateTimer(float secondsRemaining)
        {
            if (timerText == null) return;
            int clamped = Mathf.Max(0, Mathf.CeilToInt(secondsRemaining));
            int mins = clamped / 60;
            int secs = clamped % 60;
            timerText.text = $"{mins:00}:{secs:00}";
            timerText.color = clamped > 0 && clamped <= lowTimeWarningSeconds
                ? new Color(1f, 0.28f, 0.28f, 1f)
                : Color.white;
        }

        public void UpdateFare(int currentFare, int targetQuota)
        {
            lastFare = currentFare;
            lastQuota = targetQuota;
            if (fareText != null)
            {
                fareText.text = $"${currentFare} / ${targetQuota}";
            }
        }

        public void UpdateCombo(int comboMultiplier)
        {
            if (comboText == null) return;
            comboText.gameObject.SetActive(comboMultiplier > 1);
            comboText.text = $"x{comboMultiplier} TIP COMBO!";
        }

        public void UpdateHealth(float normalizedHealth)
        {
            float clamped = Mathf.Clamp01(normalizedHealth);
            if (healthBar != null)
            {
                healthBar.value = clamped;
                if (healthFillImage == null && healthBar.fillRect != null)
                {
                    healthFillImage = healthBar.fillRect.GetComponent<Image>();
                }
            }

            if (healthFillImage != null)
            {
                if (clamped <= 0.25f)
                    healthFillImage.color = new Color(0.92f, 0.22f, 0.22f, 1f);
                else if (clamped <= 0.50f)
                    healthFillImage.color = new Color(0.96f, 0.72f, 0.18f, 1f);
                else
                    healthFillImage.color = new Color(0.20f, 0.80f, 0.35f, 1f);
            }
        }

        public void UpdateNitro(float normalizedNitro)
        {
            if (nitroBar != null) nitroBar.value = Mathf.Clamp01(normalizedNitro);
        }

        public void SetPausePanelVisible(bool visible)
        {
            if (pausePanel != null) pausePanel.SetActive(visible);
        }

        public void ShowWinScreen()
        {
            Time.timeScale = 0f;
            SceneFlowManager.UpdateCursorState(true);

            int levelNum = GetCurrentLevelNumber();
            int stars = SaveManager.Instance != null
                ? SaveManager.Instance.RecordLevelWin(levelNum, lastFare, lastQuota)
                : 1;

            if (winSummaryText != null)
            {
                string starDisplay = new string('*', stars) + new string('-', Mathf.Max(0, 3 - stars));
                winSummaryText.text = $"Fare: ${lastFare} / ${lastQuota}\nStars Earned: {starDisplay}";
            }

            AudioManager.Instance?.PlayCash();
            if (winPanel != null) winPanel.SetActive(true);
        }

        private int GetCurrentLevelNumber()
        {
            if (levelNumberOverride > 0) return levelNumberOverride;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.Contains("Level3")) return 3;
            if (sceneName.Contains("Level2")) return 2;
            return 1;
        }

        public void ShowGameOverScreen(string reason)
        {
            Time.timeScale = 0f;
            SceneFlowManager.UpdateCursorState(true);
            if (gameOverReasonText != null) gameOverReasonText.text = reason;
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }
    }
}
