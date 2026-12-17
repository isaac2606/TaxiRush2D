using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Handles scene transitions (Main Menu, Levels 1-3, Restart, Quit) and Pause state.
    /// </summary>
    public class SceneFlowManager : MonoBehaviour
    {
        public static SceneFlowManager Instance { get; private set; }

        [Header("Scene Names (Must Match Build Settings)")]
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string[] levelScenes =
        {
            "Level1_Suburbs",
            "Level2_Downtown",
            "Level3_Night"
        };

        public bool IsPaused { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Destroy ONLY this duplicate component, never the GameObject (which may be HUDCanvas).
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            string activeScene = SceneManager.GetActiveScene().name;
            PlaySceneBGM(activeScene);
            UpdateCursorState(activeScene == mainMenuScene || IsPaused);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlaySceneBGM(scene.name);
            UpdateCursorState(scene.name == mainMenuScene || IsPaused);
        }

        public static void UpdateCursorState(bool showCursor)
        {
            Cursor.visible = showCursor;
            Cursor.lockState = CursorLockMode.None;
        }

        private void PlaySceneBGM(string sceneName)
        {
            if (AudioManager.Instance == null) return;

            if (sceneName == mainMenuScene)
            {
                AudioManager.Instance.PlayMenuBGM();
            }
            else if (sceneName.Contains("Level3"))
            {
                AudioManager.Instance.PlayNightRushBGM();
            }
            else
            {
                AudioManager.Instance.PlayDaytimeBGM();
            }
        }

        private void Update()
        {
            if (SceneManager.GetActiveScene().name == mainMenuScene)
                return;

            if (WasPausePressed())
            {
                TogglePause();
            }
        }

        private bool WasPausePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
                return true;
#endif
            return false;
        }

        public void LoadMainMenu()
        {
            AudioManager.Instance?.PlayButtonClick();
            SetPaused(false);
            SceneManager.LoadScene(mainMenuScene);
        }

        /// <summary>Loads level by 1-based index (1 = Suburbs, 2 = Downtown, 3 = Night).</summary>
        public void LoadLevel(int levelNumber)
        {
            int index = levelNumber - 1;
            if (index < 0 || index >= levelScenes.Length)
            {
                Debug.LogWarning($"[SceneFlowManager] Invalid level number: {levelNumber}");
                return;
            }

            AudioManager.Instance?.PlayButtonClick();
            SetPaused(false);
            SceneManager.LoadScene(levelScenes[index]);
        }

        public void RestartCurrentLevel()
        {
            AudioManager.Instance?.PlayButtonClick();
            SetPaused(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void LoadNextLevel()
        {
            AudioManager.Instance?.PlayButtonClick();
            string current = SceneManager.GetActiveScene().name;
            for (int i = 0; i < levelScenes.Length; i++)
            {
                if (levelScenes[i] == current && i + 1 < levelScenes.Length)
                {
                    SetPaused(false);
                    SceneManager.LoadScene(levelScenes[i + 1]);
                    return;
                }
            }

            LoadMainMenu();
        }

        public void TogglePause()
        {
            AudioManager.Instance?.PlayButtonClick();
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            UpdateCursorState(SceneManager.GetActiveScene().name == mainMenuScene || paused);

            if (UIManager.Instance != null)
            {
                UIManager.Instance.SetPausePanelVisible(paused);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
                Instance = null;
            }
        }

        public void QuitGame()
        {
            Time.timeScale = 1f;
            Application.Quit();
        }
    }
}
