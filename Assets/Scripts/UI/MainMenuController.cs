using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Controls the Main Menu and Level Select screen, reading SaveManager
    /// to show unlocked levels, Best Fare, and 1-3 Star ratings.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Level Select Buttons (Levels 1, 2, 3)")]
        [SerializeField] private Button[] levelButtons;
        [SerializeField] private TMP_Text[] levelStatusTexts;

        [Header("Optional Panels & Feedback")]
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private TMP_Text resetFeedbackText;
        [SerializeField] private TMP_Text totalStarsText;

        private bool _confirmingReset;
        private float _resetConfirmExpiry;

        private static readonly string[] LevelNames =
        {
            "Level 1: Morning Suburbs",
            "Level 2: Downtown Rush",
            "Level 3: Night District"
        };

        private void Start()
        {
            Time.timeScale = 1f;
            SaveManager.EnsureInstance();
            SceneFlowManager.UpdateCursorState(true);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (resetFeedbackText != null) resetFeedbackText.gameObject.SetActive(false);
            AudioManager.Instance?.PlayMenuBGM();
            EnsureUnlockAllButton();
            RefreshLevelSelectUI();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9))
            {
                OnUnlockAllClicked();
            }
        }

        public void OnUnlockAllClicked()
        {
            AudioManager.Instance?.PlayButtonClick();
            SaveManager.EnsureInstance().UnlockAllLevels();
            RefreshLevelSelectUI();

            if (resetFeedbackText != null)
            {
                resetFeedbackText.text = "All 3 levels unlocked for demo/grading!";
                resetFeedbackText.gameObject.SetActive(true);
            }
        }

        private void EnsureUnlockAllButton()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = UnityCompat.FindFirst<Canvas>();
            if (canvas == null || canvas.transform.Find("UnlockAllDemoButton") != null) return;

            GameObject btnObj = new GameObject("UnlockAllDemoButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(canvas.transform, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 20f);
            rt.sizeDelta = new Vector2(210f, 40f);

            Image img = btnObj.GetComponent<Image>();
            img.color = new Color(0.16f, 0.24f, 0.36f, 0.90f);

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(OnUnlockAllClicked);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = lblObj.GetComponent<TextMeshProUGUI>();
            if (levelStatusTexts != null && levelStatusTexts.Length > 0 && levelStatusTexts[0] != null)
            {
                tmp.font = levelStatusTexts[0].font;
            }
            tmp.text = "Unlock All (F9)";
            tmp.fontSize = 18;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.85f, 0.35f, 1f);
        }

        public void RefreshLevelSelectUI()
        {
            if (totalStarsText == null)
            {
                GameObject subObj = GameObject.Find("Subtitle");
                if (subObj != null) totalStarsText = subObj.GetComponent<TMP_Text>();
            }

            if (totalStarsText != null && SaveManager.Instance != null)
            {
                int total = SaveManager.Instance.GetTotalStars();
                int maxStars = SaveManager.Instance.GetMaxPossibleStars();
                totalStarsText.text = $"Select a City District  |  Total Stars: {total} / {maxStars}";
            }

            for (int i = 0; i < levelButtons.Length; i++)
            {
                int levelNum = i + 1;
                bool unlocked = SaveManager.Instance == null
                    ? levelNum == 1
                    : SaveManager.Instance.IsLevelUnlocked(levelNum);

                int bestFare = SaveManager.Instance != null ? SaveManager.Instance.GetBestFare(levelNum) : 0;
                int bestStars = SaveManager.Instance != null ? SaveManager.Instance.GetBestStars(levelNum) : 0;

                if (levelButtons[i] != null)
                {
                    levelButtons[i].interactable = unlocked;
                }

                if (i < levelStatusTexts.Length && levelStatusTexts[i] != null)
                {
                    string title = i < LevelNames.Length ? LevelNames[i] : $"Level {levelNum}";
                    if (!unlocked)
                    {
                        levelStatusTexts[i].text = $"{title}\n[LOCKED]";
                    }
                    else
                    {
                        string stars = new string('*', bestStars) + new string('-', Mathf.Max(0, 3 - bestStars));
                        levelStatusTexts[i].text = $"{title}\nBest: ${bestFare}  |  Stars: {stars}";
                    }
                }
            }
        }

        public void OnPlayLevelClicked(int levelNumber)
        {
            AudioManager.Instance?.PlayButtonClick();
            SceneFlowManager.Instance?.LoadLevel(levelNumber);
        }

        public void OnResetProgressClicked()
        {
            AudioManager.Instance?.PlayButtonClick();

            if (!_confirmingReset || Time.unscaledTime > _resetConfirmExpiry)
            {
                _confirmingReset = true;
                _resetConfirmExpiry = Time.unscaledTime + 4f;
                if (resetFeedbackText != null)
                {
                    resetFeedbackText.text = "Click Reset Save again within 4s to confirm!";
                    resetFeedbackText.gameObject.SetActive(true);
                }
                return;
            }

            _confirmingReset = false;
            SaveManager.Instance?.ResetAllProgress();
            RefreshLevelSelectUI();

            if (resetFeedbackText != null)
            {
                resetFeedbackText.text = "Saved progress reset!";
                resetFeedbackText.gameObject.SetActive(true);
            }
        }

        public void ToggleControlsPanel()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(!controlsPanel.activeSelf);
            }
        }

        public void CloseControlsPanel()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(false);
            }
        }

        public void OnQuitClicked()
        {
            AudioManager.Instance?.PlayButtonClick();
            SceneFlowManager.Instance?.QuitGame();
        }
    }
}
