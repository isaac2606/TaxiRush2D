using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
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
        private static bool isTransitioning;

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
            UpdateCursorState(scene.name == mainMenuScene || IsPaused);
        }

        public static void UpdateCursorState(bool showCursor)
        {
            Cursor.visible = showCursor;
            Cursor.lockState = CursorLockMode.None;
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
            LoadSceneWithLoadingScreen(levelScenes[index]);
        }

        public void RestartCurrentLevel()
        {
            AudioManager.Instance?.PlayButtonClick();
            SetPaused(false);
            LoadSceneWithLoadingScreen(SceneManager.GetActiveScene().name);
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
                    LoadSceneWithLoadingScreen(levelScenes[i + 1]);
                    return;
                }
            }

            if (levelScenes.Length > 0 && current == levelScenes[levelScenes.Length - 1])
            {
                SetPaused(false);
                SceneManager.LoadScene("VictoryCongrats");
                return;
            }

            LoadMainMenu();
        }

        private void LoadSceneWithLoadingScreen(string targetScene)
        {
            if (isTransitioning) return;
            GameObject host = new GameObject("PixelLoadingScreenOverlay");
            DontDestroyOnLoad(host);
            host.AddComponent<PixelLoadingScreenRunner>().Begin(targetScene);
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

        internal static void SetTransitioning(bool active) => isTransitioning = active;
    }

    /// <summary>
    /// Persistent pixel-art loading screen displaying Resources/UI/LoadingScreenBg with a live
    /// animated golden segmented progress bar while async-loading the next level.
    /// </summary>
    public class PixelLoadingScreenRunner : MonoBehaviour
    {
        public void Begin(string targetScene)
        {
            SceneFlowManager.SetTransitioning(true);
            StartCoroutine(RunRoutine(targetScene));
        }

        private IEnumerator RunRoutine(string targetScene)
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            CanvasGroup cg = gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.blocksRaycasts = true;

            GameObject bgObj = new GameObject("LoadingBg", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            Sprite bgSprite = Resources.Load<Sprite>("UI/LoadingScreenBg");
            if (bgSprite != null)
            {
                bgImg.sprite = bgSprite;
                bgImg.color = Color.white;
            }
            else
            {
                bgImg.color = new Color(0.08f, 0.11f, 0.16f, 1f);
            }

            // Live golden segmented progress bar aligned cleanly inside the LoadingScreenBg track
            GameObject trackObj = new GameObject("LiveProgressTrack", typeof(RectTransform));
            trackObj.transform.SetParent(transform, false);
            RectTransform trt = trackObj.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.298f, 0.132f);
            trt.anchorMax = new Vector2(0.702f, 0.160f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(trackObj.transform, false);
            RectTransform frt = fillObj.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0f, 1f);
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillObj.GetComponent<Image>();
            fillImg.sprite = BuildSegmentedBarSprite();
            fillImg.type = Image.Type.Tiled;
            fillImg.color = Color.white;

            AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
            if (op != null)
            {
                op.allowSceneActivation = false;
                float elapsed = 0f;
                const float minDisplayTime = 0.85f;
                while (elapsed < minDisplayTime || op.progress < 0.9f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float visualProgress = Mathf.Clamp01(Mathf.Min(elapsed / minDisplayTime, op.progress / 0.9f));
                    frt.anchorMax = new Vector2(visualProgress, 1f);
                    yield return null;
                }
                frt.anchorMax = Vector2.one;
                op.allowSceneActivation = true;
                while (!op.isDone) yield return null;
            }
            else
            {
                SceneManager.LoadScene(targetScene);
            }

            // Brief smooth fade-out into gameplay
            float fade = 0f;
            while (fade < 0.22f)
            {
                fade += Time.unscaledDeltaTime;
                cg.alpha = 1f - Mathf.Clamp01(fade / 0.22f);
                yield return null;
            }

            SceneFlowManager.SetTransitioning(false);
            Destroy(gameObject);
        }

        private static Sprite BuildSegmentedBarSprite()
        {
            const int w = 24;
            const int h = 24;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (x >= w - 3)
                    {
                        tex.SetPixel(x, y, new Color(0.16f, 0.14f, 0.10f, 0.9f));
                    }
                    else if (y > h - 6)
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.95f, 0.55f, 1f));
                    }
                    else if (y < 4)
                    {
                        tex.SetPixel(x, y, new Color(0.86f, 0.54f, 0.08f, 1f));
                    }
                    else
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.80f, 0.16f, 1f));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 24f);
        }
    }
}
