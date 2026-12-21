using UnityEngine;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Handles persistent level unlocks, best fare records, and 1-3 Star ratings using PlayerPrefs.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        public static SaveManager EnsureInstance()
        {
            if (Instance == null)
            {
                Instance = UnityCompat.FindFirst<SaveManager>();
                if (Instance == null)
                {
                    GameObject go = new GameObject("SaveManager");
                    Instance = go.AddComponent<SaveManager>();
                }
            }
            return Instance;
        }

        private const string UnlockedLevelKey = "TaxiRush2D_UnlockedLevel";
        private const string BestFarePrefix = "TaxiRush2D_BestFare_L";
        private const string BestStarsPrefix = "TaxiRush2D_BestStars_L";

        private void Awake()
        {
            // If attached to a shared scene object (e.g. MenuManagers), never DontDestroyOnLoad or Destroy(gameObject) it,
            // otherwise MainMenuController & SceneFlowManager get leaked/destroyed on returning to MainMenu.
            bool isSharedMenuObject = GetComponent<MainMenuController>() != null || GetComponent<SceneFlowManager>() != null;
            if (isSharedMenuObject)
            {
                if (Instance == null)
                {
                    GameObject standalone = new GameObject("SaveManager");
                    Instance = standalone.AddComponent<SaveManager>();
                }
                Destroy(this);
                return;
            }

            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>Returns the highest unlocked 1-based level (1 by default).</summary>
        public int GetHighestUnlockedLevel()
        {
            return Mathf.Max(1, PlayerPrefs.GetInt(UnlockedLevelKey, 1));
        }

        public bool IsLevelUnlocked(int levelNumber)
        {
            return levelNumber <= GetHighestUnlockedLevel();
        }

        public int GetBestFare(int levelNumber)
        {
            return PlayerPrefs.GetInt(BestFarePrefix + levelNumber, 0);
        }

        public int GetBestStars(int levelNumber)
        {
            return PlayerPrefs.GetInt(BestStarsPrefix + levelNumber, 0);
        }

        public int GetTotalStars()
        {
            int total = 0;
            for (int i = 1; i <= 3; i++)
            {
                total += GetBestStars(i);
            }
            return total;
        }

        public int GetMaxPossibleStars() => 9;

        public bool HasAnyProgress()
        {
            return GetHighestUnlockedLevel() > 1 || GetTotalStars() > 0 || GetBestFare(1) > 0;
        }

        /// <summary>
        /// Calculates 1-3 stars from fare vs quota, saves best score/stars, and unlocks the next level.
        /// 1 Star = reached quota, 2 Stars = >= 125% quota, 3 Stars = >= 150% quota.
        /// </summary>
        public int RecordLevelWin(int levelNumber, int fareEarned, int targetQuota)
        {
            int stars = CalculateStars(fareEarned, targetQuota);

            if (fareEarned > GetBestFare(levelNumber))
            {
                PlayerPrefs.SetInt(BestFarePrefix + levelNumber, fareEarned);
            }

            if (stars > GetBestStars(levelNumber))
            {
                PlayerPrefs.SetInt(BestStarsPrefix + levelNumber, stars);
            }

            int nextLevel = Mathf.Min(3, levelNumber + 1);
            if (nextLevel > GetHighestUnlockedLevel())
            {
                PlayerPrefs.SetInt(UnlockedLevelKey, nextLevel);
            }

            PlayerPrefs.Save();
            return stars;
        }

        public int CalculateStars(int fareEarned, int targetQuota)
        {
            if (targetQuota <= 0 || fareEarned < targetQuota) return 0;
            if (fareEarned >= Mathf.CeilToInt(targetQuota * 1.5f)) return 3;
            if (fareEarned >= Mathf.CeilToInt(targetQuota * 1.25f)) return 2;
            return 1;
        }

        public void UnlockAllLevels()
        {
            PlayerPrefs.SetInt(UnlockedLevelKey, 3);
            PlayerPrefs.Save();
        }

        public void ResetAllProgress()
        {
            PlayerPrefs.DeleteKey(UnlockedLevelKey);
            for (int i = 1; i <= 3; i++)
            {
                PlayerPrefs.DeleteKey(BestFarePrefix + i);
                PlayerPrefs.DeleteKey(BestStarsPrefix + i);
            }
            PlayerPrefs.Save();
        }
    }
}
