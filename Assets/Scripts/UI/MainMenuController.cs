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

        private static readonly string[] LevelNames =
        {
            "Level 1: Morning Suburbs",
            "Level 2: Downtown Rush",
            "Level 3: Night District"
        };

        private void Start()
        {
            Time.timeScale = 1f;
            AudioManager.Instance?.PlayMenuBGM();
            RefreshLevelSelectUI();
        }

        public void RefreshLevelSelectUI()
        {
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
            SaveManager.Instance?.ResetAllProgress();
            RefreshLevelSelectUI();
        }

        public void OnQuitClicked()
        {
            AudioManager.Instance?.PlayButtonClick();
            SceneFlowManager.Instance?.QuitGame();
        }
    }
}
