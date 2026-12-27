using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Mohamed Ishak Sakkej (SWE2409143)
    /// Controls the In-Game HUD (Timer, Fare/Quota Progress, Arcade Comms Passenger Card,
    /// Car HP, Nitro, Speedometer, Pursuit Badge/Edge Flash, 2s Level Title Card),
    /// Pause Utility Modals, and City Gazette Win / Game Over screens with animated Stars.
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
        private Rigidbody2D boundTaxiRb;
        private PassengerManager passengerManager;
        private Camera mainCam;

        private TMP_Text speedText;
        private Image quotaBarFill;
        private TMP_Text rideMeterText;
        private Image taxiMeterFrame;
        private GameObject hintBannerRoot;
        private TMP_Text hintBannerText;
        private float hintHideAtTime;
        private bool shownGrandmaHint;
        private bool shownGetawayHint;

        // Controls auto-fade strip
        private CanvasGroup controlsStripGroup;
        private float controlsStripElapsed;

        // Arcade Comms Passenger Card (top-left below 96px TopHUDBar)
        private GameObject passengerCardRoot;
        private RectTransform passengerCardRect;
        private Vector2 passengerCardBasePos = new Vector2(24f, -108f);
        private Image passengerCardBg;
        private Image passengerCardAccent;
        private Image passengerCardPortrait;
        private TMP_Text passengerCardTitle;
        private TMP_Text passengerCardSub;
        private Image cardProgressFill;
        private PassengerTrait lastPortraitTrait = (PassengerTrait)(-1);

        // Pursuit Badge (hidden when CLEAR) & edge flash
        private GameObject pursuitBadgeRoot;
        private Image pursuitBadgeBg;
        private TMP_Text pursuitBadgeText;
        private Image pursuitEdgeFlash;
        private PatrolCarAI[] cachedPatrols;
        private float nextPatrolRefreshTime;

        // Off-screen target arrow & vignette
        private RectTransform offscreenIndicatorRect;
        private Image offscreenIndicatorImage;
        private Texture2D edgeArrowTexture;
        private Sprite edgeArrowSprite;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;

        // Pause utility modals
        private GameObject pauseAudioModal;
        private GameObject pauseControlsModal;
        private Slider pauseMasterSlider;
        private Slider pauseMusicSlider;
        private Slider pauseSfxSlider;
        private TMP_Text pauseMasterVal;
        private TMP_Text pauseMusicVal;
        private TMP_Text pauseSfxVal;

        // City Gazette star icons on WinPanel
        private Image[] winStarImages;

        // Quota Reached pop-up window
        private GameObject quotaPopupRoot;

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
            EnsureResponsiveCanvasScaler();
        }

        private void EnsureResponsiveCanvasScaler()
        {
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        private void Start()
        {
            SetPausePanelVisible(false);
            if (winPanel != null) winPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);

            EnsureOptionalHudElements();
            EnsurePauseUtilityButtons();
            WireOverlayButtons();
            BindEvents();

            passengerManager = UnityCompat.FindFirst<PassengerManager>();
            if (passengerManager != null)
            {
                passengerManager.OnTraitHintTriggered += HandleTraitHint;
            }
            cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
            nextPatrolRefreshTime = Time.unscaledTime + 2f;
            mainCam = Camera.main;
            if (boundTaxi != null) boundTaxiRb = boundTaxi.GetComponent<Rigidbody2D>();

            StartCoroutine(ShowLevelTitleCardRoutine());
        }

        private void Update()
        {
            // Push-your-luck Cash Out on Enter once QuotaReached is true
            bool paused = SceneFlowManager.Instance != null && SceneFlowManager.Instance.IsPaused;
            if (!paused && GameManager.Instance != null && GameManager.Instance.IsGameActive && GameManager.Instance.QuotaReached)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    GameManager.Instance.CashOut();
                }
            }

            // Keep Nitro & HP bars synced continuously so HUD never drifts from player state
            if (boundTaxi == null) boundTaxi = UnityCompat.FindFirst<TaxiController>();
            if (nitroBar == null)
            {
                Transform ns = transform.Find("StatusBarsPanel/NitroSlider");
                if (ns != null) nitroBar = ns.GetComponent<Slider>();
            }
            if (boundTaxi != null && nitroBar != null)
            {
                nitroBar.value = boundTaxi.NitroNormalized;
            }

            // Auto-fade bottom controls legend strip after 12s of active play
            if (controlsStripGroup != null && controlsStripGroup.gameObject.activeSelf && Time.timeScale > 0f)
            {
                controlsStripElapsed += Time.deltaTime;
                if (controlsStripElapsed >= 12f)
                {
                    controlsStripGroup.alpha = Mathf.MoveTowards(controlsStripGroup.alpha, 0f, Time.deltaTime * 1.2f);
                    if (controlsStripGroup.alpha <= 0.01f)
                    {
                        controlsStripGroup.gameObject.SetActive(false);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            UpdatePassengerCard();
            UpdateSpeedometer();
            UpdateOffscreenIndicator();
            UpdatePursuitBadge();
            UpdateHintBanner();
        }

        private void WireOverlayButtons()
        {
            if (EventSystem.current == null)
            {
                GameObject esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(esObj);
            }

            WirePanelButtons(pausePanel);
            WirePanelButtons(winPanel);
            WirePanelButtons(gameOverPanel);
        }

        private void WirePanelButtons(GameObject panel)
        {
            if (panel == null) return;
            Button[] buttons = panel.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                string n = btn.gameObject.name.ToLowerInvariant();
                if (n.Contains("pauseaudio") || n.Contains("pausecontrols") || n.Contains("closemodal")) continue;

                TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
                string txt = label != null ? label.text.ToLowerInvariant() : "";

                btn.onClick = new Button.ButtonClickedEvent();

                if (n.Contains("next") || txt.Contains("next"))
                {
                    btn.onClick.AddListener(() =>
                    {
                        Time.timeScale = 1f;
                        if (SceneFlowManager.Instance != null) SceneFlowManager.Instance.LoadNextLevel();
                        else SceneManager.LoadScene("MainMenu");
                    });
                }
                else if (n.Contains("restart") || n.Contains("replay") || n.Contains("retry") || txt.Contains("replay") || txt.Contains("retry"))
                {
                    btn.onClick.AddListener(() =>
                    {
                        Time.timeScale = 1f;
                        if (SceneFlowManager.Instance != null) SceneFlowManager.Instance.RestartCurrentLevel();
                        else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    });
                }
                else if (n.Contains("menu") || txt.Contains("menu"))
                {
                    btn.onClick.AddListener(() =>
                    {
                        Time.timeScale = 1f;
                        if (SceneFlowManager.Instance != null) SceneFlowManager.Instance.LoadMainMenu();
                        else SceneManager.LoadScene("MainMenu");
                    });
                }
                else if (n.Contains("resume") || txt.Contains("resume"))
                {
                    btn.onClick.AddListener(() =>
                    {
                        if (SceneFlowManager.Instance != null) SceneFlowManager.Instance.SetPaused(false);
                        else
                        {
                            Time.timeScale = 1f;
                            SetPausePanelVisible(false);
                        }
                    });
                }
            }
        }

        private void EnsureOptionalHudElements()
        {
            EnsureSubtleVignetteAndPursuitFlash();
            EnsureQuotaProgressBar();
            EnsureArcadeCommsPassengerCard();
            EnsureSpeedometer();
            EnsureOffscreenArrow();
            EnsurePursuitBadge();
            EnsureHintBanner();
            EnsureControlsLegendStrip();
        }

        private void EnsureSubtleVignetteAndPursuitFlash()
        {
            if (vignetteSprite == null)
            {
                const int size = 64;
                vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    float dy = (y / (float)(size - 1)) * 2f - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x / (float)(size - 1)) * 2f - 1f;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01((dist - 0.68f) / 0.72f);
                        px[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                vignetteTexture.SetPixels(px);
                vignetteTexture.Apply();
                vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            }

            if (transform.Find("SubtleHudVignette") == null)
            {
                GameObject vObj = new GameObject("SubtleHudVignette", typeof(RectTransform), typeof(Image));
                vObj.transform.SetParent(transform, false);
                vObj.transform.SetAsFirstSibling();
                RectTransform rt = vObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                Image img = vObj.GetComponent<Image>();
                img.sprite = vignetteSprite;
                img.color = new Color(0.03f, 0.05f, 0.10f, 0.24f);
                img.raycastTarget = false;
            }

            if (pursuitEdgeFlash == null)
            {
                GameObject pObj = new GameObject("PursuitEdgeFlash", typeof(RectTransform), typeof(Image));
                pObj.transform.SetParent(transform, false);
                pObj.transform.SetSiblingIndex(1);
                RectTransform rt = pObj.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                pursuitEdgeFlash = pObj.GetComponent<Image>();
                pursuitEdgeFlash.sprite = vignetteSprite;
                pursuitEdgeFlash.color = Color.clear;
                pursuitEdgeFlash.raycastTarget = false;
            }
        }

        private void EnsureQuotaProgressBar()
        {
            if (quotaBarFill != null || fareText == null) return;
            Transform parent = fareText.transform.parent != null ? fareText.transform.parent : transform;

            // 2-Row Arcade Taxi Meter frame tucked cleanly inside TopHUDBar (left of PauseButton)
            GameObject frameObj = new GameObject("TaxiMeterFrame", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(parent, false);
            RectTransform frameRt = frameObj.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(1f, 1f);
            frameRt.anchorMax = new Vector2(1f, 1f);
            frameRt.pivot = new Vector2(1f, 1f);
            frameRt.anchoredPosition = new Vector2(-98f, -8f);
            frameRt.sizeDelta = new Vector2(276f, 80f);
            taxiMeterFrame = frameObj.GetComponent<Image>();
            taxiMeterFrame.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(1f, 0.84f, 0.16f, 1f), new Color(0.06f, 0.08f, 0.13f, 0.94f), yellowTopAccent: true);
            taxiMeterFrame.type = Image.Type.Sliced;
            taxiMeterFrame.color = Color.white;
            taxiMeterFrame.raycastTarget = false;

            // Crisp yellow top accent bar
            GameObject topAccent = new GameObject("YellowAccent", typeof(RectTransform), typeof(Image));
            topAccent.transform.SetParent(frameObj.transform, false);
            RectTransform yaRt = topAccent.GetComponent<RectTransform>();
            yaRt.anchorMin = new Vector2(0f, 1f);
            yaRt.anchorMax = new Vector2(1f, 1f);
            yaRt.pivot = new Vector2(0.5f, 1f);
            yaRt.anchoredPosition = Vector2.zero;
            yaRt.sizeDelta = new Vector2(0f, 3f);
            Image yaImg = topAccent.GetComponent<Image>();
            yaImg.color = new Color(1f, 0.84f, 0.16f, 0.95f);
            yaImg.raycastTarget = false;

            // Re-seat Row 1 fareText cleanly inside the meter frame
            RectTransform fTextRt = fareText.rectTransform;
            fTextRt.SetParent(frameObj.transform, false);
            fTextRt.anchorMin = new Vector2(0f, 0.50f);
            fTextRt.anchorMax = new Vector2(1f, 0.96f);
            fTextRt.pivot = new Vector2(0.5f, 0.5f);
            fTextRt.offsetMin = new Vector2(10f, 0f);
            fTextRt.offsetMax = new Vector2(-10f, -2f);
            fareText.alignment = TextAlignmentOptions.Right;
            fareText.fontSize = Mathf.Min(fareText.fontSize, 26f);

            // Slim quota progress bar directly beneath Row 1
            GameObject bgObj = new GameObject("QuotaProgressBar", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(frameObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.36f);
            bgRt.anchorMax = new Vector2(1f, 0.48f);
            bgRt.offsetMin = new Vector2(10f, 0f);
            bgRt.offsetMax = new Vector2(-10f, 0f);
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color(0.14f, 0.18f, 0.28f, 0.95f);
            bgImg.raycastTarget = false;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(bgObj.transform, false);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(0f, 1f);
            fRt.offsetMin = new Vector2(1f, 1f);
            fRt.offsetMax = new Vector2(-1f, -1f);
            quotaBarFill = fillObj.GetComponent<Image>();
            quotaBarFill.color = new Color(0.24f, 0.88f, 0.52f, 1f);
            quotaBarFill.raycastTarget = false;

            // Row 2: Live Ride Meter ("VACANT" / "FARE $X + STUNTS $Y" / "QUOTA MET — [ENTER] CASH OUT")
            rideMeterText = CreateHudText(frameObj.transform, "RideMeterText", "VACANT", 13, FontStyles.Bold,
                new Color(0.28f, 0.96f, 0.52f, 1f), TextAlignmentOptions.Right,
                new Vector2(0f, 0.04f), new Vector2(1f, 0.36f), new Vector2(10f, 0f), new Vector2(-10f, 0f));

            // Keep comboText from overlapping the 2-row meter
            if (comboText != null)
            {
                RectTransform cRt = comboText.rectTransform;
                cRt.anchorMin = new Vector2(1f, 1f);
                cRt.anchorMax = new Vector2(1f, 1f);
                cRt.pivot = new Vector2(1f, 1f);
                cRt.anchoredPosition = new Vector2(-384f, -18f);
                cRt.sizeDelta = new Vector2(200f, 28f);
                comboText.alignment = TextAlignmentOptions.Right;
                comboText.fontSize = 16;
            }
        }

        private void EnsureArcadeCommsPassengerCard()
        {
            if (passengerCardRoot != null) return;

            passengerCardRoot = new GameObject("LivePassengerCard", typeof(RectTransform), typeof(Image));
            passengerCardRoot.transform.SetParent(transform, false);
            passengerCardRect = passengerCardRoot.GetComponent<RectTransform>();
            passengerCardRect.anchorMin = new Vector2(0f, 1f);
            passengerCardRect.anchorMax = new Vector2(0f, 1f);
            passengerCardRect.pivot = new Vector2(0f, 1f);
            passengerCardRect.anchoredPosition = passengerCardBasePos;
            passengerCardRect.sizeDelta = new Vector2(390f, 86f);
            passengerCardBg = passengerCardRoot.GetComponent<Image>();
            passengerCardBg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(0.24f, 0.30f, 0.42f, 0.96f), new Color(0.06f, 0.08f, 0.13f, 0.92f));
            passengerCardBg.type = Image.Type.Sliced;
            passengerCardBg.color = Color.white;
            passengerCardBg.raycastTarget = false;

            // Left accent stripe
            GameObject accObj = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            accObj.transform.SetParent(passengerCardRoot.transform, false);
            RectTransform aRt = accObj.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0f, 0f);
            aRt.anchorMax = new Vector2(0f, 1f);
            aRt.pivot = new Vector2(0f, 0.5f);
            aRt.sizeDelta = new Vector2(7f, 0f);
            passengerCardAccent = accObj.GetComponent<Image>();
            passengerCardAccent.raycastTarget = false;

            // 56x56 Portrait Image
            GameObject portObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            portObj.transform.SetParent(passengerCardRoot.transform, false);
            RectTransform pRt = portObj.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0.5f);
            pRt.anchorMax = new Vector2(0f, 0.5f);
            pRt.pivot = new Vector2(0f, 0.5f);
            pRt.anchoredPosition = new Vector2(16f, 3f);
            pRt.sizeDelta = new Vector2(56f, 56f);
            passengerCardPortrait = portObj.GetComponent<Image>();
            passengerCardPortrait.preserveAspect = true;
            passengerCardPortrait.raycastTarget = false;

            // Title & live timer line
            passengerCardTitle = CreateHudText(passengerCardRoot.transform, "CardTitle", "", 18, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Left, new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(82f, 0f), new Vector2(-10f, -6f));

            // Reactive 1-line dialogue / rule
            passengerCardSub = CreateHudText(passengerCardRoot.transform, "CardSub", "", 14, FontStyles.Normal, new Color(0.86f, 0.92f, 0.98f, 1f),
                TextAlignmentOptions.Left, new Vector2(0f, 0.14f), new Vector2(1f, 0.56f), new Vector2(82f, 2f), new Vector2(-10f, 0f));

            // Docked Patience / Boarding fill bar along bottom of card
            GameObject barBg = new GameObject("CardProgressBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(passengerCardRoot.transform, false);
            RectTransform bRt = barBg.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 8f);
            Image bImg = barBg.GetComponent<Image>();
            bImg.color = new Color(0.12f, 0.16f, 0.24f, 0.95f);
            bImg.raycastTarget = false;

            GameObject barFill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform bfRt = barFill.GetComponent<RectTransform>();
            bfRt.anchorMin = Vector2.zero;
            bfRt.anchorMax = new Vector2(0f, 1f);
            bfRt.offsetMin = Vector2.zero;
            bfRt.offsetMax = Vector2.zero;
            cardProgressFill = barFill.GetComponent<Image>();
            cardProgressFill.color = new Color(0.24f, 0.92f, 1f, 1f);
            cardProgressFill.raycastTarget = false;

            passengerCardRoot.SetActive(false);
        }

        private void EnsureSpeedometer()
        {
            if (speedText != null) return;
            GameObject obj = new GameObject("SpeedometerText", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(transform, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(28f, 144f);
            rect.sizeDelta = new Vector2(280f, 34f);
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (tmp.font == null && timerText != null) tmp.font = timerText.font;
            tmp.fontSize = 22;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.color = new Color(0.95f, 0.95f, 0.98f, 1f);
            tmp.text = "0 KM/H";
            tmp.raycastTarget = false;
            speedText = tmp;
        }

        private void EnsureOffscreenArrow()
        {
            if (offscreenIndicatorRect != null) return;
            GameObject obj = new GameObject("OffscreenObjectiveArrow", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(transform, false);
            offscreenIndicatorRect = obj.GetComponent<RectTransform>();
            offscreenIndicatorRect.anchorMin = new Vector2(0.5f, 0.5f);
            offscreenIndicatorRect.anchorMax = new Vector2(0.5f, 0.5f);
            offscreenIndicatorRect.pivot = new Vector2(0.5f, 0.5f);
            offscreenIndicatorRect.sizeDelta = new Vector2(42f, 42f);

            edgeArrowSprite = BuildEdgeArrowSprite();
            offscreenIndicatorImage = obj.GetComponent<Image>();
            offscreenIndicatorImage.sprite = edgeArrowSprite;
            offscreenIndicatorImage.raycastTarget = false;
            obj.SetActive(false);
        }

        private void EnsurePursuitBadge()
        {
            if (pursuitBadgeRoot != null) return;
            pursuitBadgeRoot = new GameObject("PursuitBadge", typeof(RectTransform), typeof(Image));
            pursuitBadgeRoot.transform.SetParent(transform, false);
            RectTransform badgeRect = pursuitBadgeRoot.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(1f, 1f);
            badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(1f, 1f);
            badgeRect.anchoredPosition = new Vector2(-24f, -118f);
            badgeRect.sizeDelta = new Vector2(180f, 38f);
            pursuitBadgeBg = pursuitBadgeRoot.GetComponent<Image>();
            pursuitBadgeBg.sprite = ProceduralUiSprites.GetPillSprite();
            pursuitBadgeBg.type = Image.Type.Sliced;
            pursuitBadgeBg.color = new Color(0.82f, 0.16f, 0.18f, 0.96f);
            pursuitBadgeBg.raycastTarget = false;

            pursuitBadgeText = CreateHudText(pursuitBadgeRoot.transform, "Label", "", 18, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            pursuitBadgeRoot.SetActive(false);
        }

        private void EnsureHintBanner()
        {
            if (hintBannerRoot != null) return;
            hintBannerRoot = new GameObject("TraitHintBanner", typeof(RectTransform), typeof(Image));
            hintBannerRoot.transform.SetParent(transform, false);
            RectTransform hRt = hintBannerRoot.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0f);
            hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 52f);
            hRt.sizeDelta = new Vector2(840f, 46f);
            Image hBg = hintBannerRoot.GetComponent<Image>();
            hBg.sprite = ProceduralUiSprites.GetPillSprite();
            hBg.type = Image.Type.Sliced;
            hBg.color = Color.white;
            hBg.raycastTarget = false;

            hintBannerText = CreateHudText(hintBannerRoot.transform, "HintText", "", 19, FontStyles.Bold, new Color(1f, 0.90f, 0.30f, 1f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            hintBannerRoot.SetActive(false);
        }

        private void EnsureControlsLegendStrip()
        {
            if (transform.Find("ControlsLegendStrip") != null) return;
            GameObject stripObj = new GameObject("ControlsLegendStrip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            stripObj.transform.SetParent(transform, false);
            RectTransform sRt = stripObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0f);
            sRt.anchorMax = new Vector2(0.5f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0f, 10f);
            sRt.sizeDelta = new Vector2(820f, 30f);
            Image sBg = stripObj.GetComponent<Image>();
            sBg.sprite = ProceduralUiSprites.GetPillSprite();
            sBg.type = Image.Type.Sliced;
            sBg.color = new Color(1f, 1f, 1f, 0.90f);
            sBg.raycastTarget = false;

            controlsStripGroup = stripObj.GetComponent<CanvasGroup>();
            controlsStripGroup.alpha = 1f;
            controlsStripGroup.blocksRaycasts = false;

            CreateHudText(stripObj.transform, "LegendText",
                "[WASD] Drive  |  [SHIFT] Nitro  |  [SPACE] Drift +$10  |  [H] Horn Scare  |  [ESC] Pause",
                15, FontStyles.Bold, new Color(0.86f, 0.92f, 0.98f, 0.95f),
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
        }

        private IEnumerator ShowLevelTitleCardRoutine()
        {
            int lvl = GetCurrentLevelNumber();
            int quota = GameManager.Instance != null ? GameManager.Instance.TargetFareQuota : (lvl == 3 ? 1000 : (lvl == 2 ? 700 : 450));
            string subtitle = lvl == 1 ? "MORNING SUBURBS" : (lvl == 2 ? "DOWNTOWN RUSH" : "NIGHT DISTRICT");

            GameObject card = new GameObject("LevelTitleCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            card.transform.SetParent(transform, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(580f, 128f);
            rt.anchoredPosition = new Vector2(0f, 180f);

            Image bg = card.GetComponent<Image>();
            bg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(1f, 0.84f, 0.16f, 1f), new Color(0.06f, 0.08f, 0.13f, 0.94f), yellowTopAccent: true);
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            bg.raycastTarget = false;
            CanvasGroup cg = card.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;

            CreateHudText(card.transform, "Title", $"LEVEL {lvl} — {subtitle}", 32, FontStyles.Bold, new Color(1f, 0.86f, 0.22f, 1f),
                TextAlignmentOptions.Center, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -10f));
            CreateHudText(card.transform, "Quota", $"QUOTA: ${quota}   |   PUSH FOR 2-STAR / 3-STAR", 20, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(12f, 10f), new Vector2(-12f, 0f));

            // Slide in (0.3s), hold (1.4s), fade out (0.35s) = ~2.05s crisp title card
            float t = 0f;
            while (t < 0.30f && card != null)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.30f);
                cg.alpha = p;
                rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(175f, 130f, p));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.40f);
            t = 0f;
            while (t < 0.35f && card != null)
            {
                t += Time.unscaledDeltaTime;
                cg.alpha = 1f - Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            if (card != null) Destroy(card);
        }

        private void EnsurePauseUtilityButtons()
        {
            if (pausePanel == null) return;
            if (pausePanel.transform.Find("PauseControlsBtn") == null)
            {
                CreateSimpleButton(pausePanel.transform, "PauseControlsBtn", "Controls", new Vector2(-72f, -184f), new Vector2(128f, 44f),
                    new Color(0.18f, 0.28f, 0.42f, 1f), TogglePauseControlsModal);
            }
            if (pausePanel.transform.Find("PauseAudioBtn") == null)
            {
                CreateSimpleButton(pausePanel.transform, "PauseAudioBtn", "Audio", new Vector2(72f, -184f), new Vector2(128f, 44f),
                    new Color(0.18f, 0.28f, 0.42f, 1f), TogglePauseAudioModal);
            }
        }

        private void TogglePauseControlsModal()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (pauseAudioModal != null) pauseAudioModal.SetActive(false);
            if (pauseControlsModal == null)
            {
                pauseControlsModal = CreatePauseModalBase("PauseControlsModal", "CONTROLS", new Vector2(560f, 430f));
                Transform panel = pauseControlsModal.transform.Find("Panel");
                Image panelImg = panel.GetComponent<Image>();
                if (panelImg != null)
                {
                    panelImg.sprite = ProceduralUiSprites.GetRoundedCardSprite(
                        new Color(0.98f, 0.80f, 0.18f, 1f),
                        new Color(0.08f, 0.12f, 0.20f, 0.98f));
                    panelImg.type = Image.Type.Sliced;
                    panelImg.color = Color.white;
                }

                (string key, string action)[] rows =
                {
                    ("W / S  or  Arrows", "Drive & Reverse"),
                    ("A / D  or  Arrows", "Steer"),
                    ("SHIFT", "Nitro Boost"),
                    ("SPACE", "Drift  (+$10 Bonus)"),
                    ("H", "Horn Scare  (Clear Crosswalks)"),
                    ("ENTER", "Cash Out  (Once Quota Met)")
                };

                float startY = 112f;
                float stepY = 38f;
                for (int i = 0; i < rows.Length; i++)
                {
                    float y = startY - i * stepY;
                    GameObject badge = new GameObject($"KeyBadge_{i}", typeof(RectTransform), typeof(Image));
                    badge.transform.SetParent(panel, false);
                    RectTransform bRt = badge.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.anchoredPosition = new Vector2(-128f, y);
                    bRt.sizeDelta = new Vector2(180f, 28f);
                    Image bImg = badge.GetComponent<Image>();
                    bImg.sprite = ProceduralUiSprites.GetRoundedCardSprite(
                        new Color(0.32f, 0.44f, 0.62f, 1f),
                        new Color(0.14f, 0.20f, 0.30f, 1f));
                    bImg.type = Image.Type.Sliced;
                    bImg.color = Color.white;

                    CreateHudText(badge.transform, "Key", rows[i].key, 15, FontStyles.Bold,
                        new Color(1f, 0.88f, 0.32f, 1f), TextAlignmentOptions.Center,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    TMP_Text act = CreateHudText(panel, $"Action_{i}", rows[i].action, 17, FontStyles.Normal,
                        new Color(0.94f, 0.96f, 1f, 1f), TextAlignmentOptions.Left,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    act.rectTransform.anchoredPosition = new Vector2(100f, y);
                    act.rectTransform.sizeDelta = new Vector2(250f, 28f);
                }

                TMP_Text tip = CreateHudText(panel, "Tips",
                    "<b>Grandma:</b> Stay under safe speed (+$45)   •   <b>Getaway:</b> Evade police ($180)",
                    14, FontStyles.Normal, new Color(0.76f, 0.84f, 0.96f, 1f), TextAlignmentOptions.Center,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                tip.rectTransform.anchoredPosition = new Vector2(0f, -122f);
                tip.rectTransform.sizeDelta = new Vector2(510f, 34f);

                CreateSimpleButton(panel, "CloseModalControls", "Close", new Vector2(0f, -172f), new Vector2(160f, 42f),
                    new Color(0.24f, 0.34f, 0.48f, 1f), () => { AudioManager.Instance?.PlayButtonClick(); pauseControlsModal.SetActive(false); });
            }
            pauseControlsModal.SetActive(!pauseControlsModal.activeSelf);
        }

        private void TogglePauseAudioModal()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (pauseControlsModal != null) pauseControlsModal.SetActive(false);
            if (pauseAudioModal == null)
            {
                pauseAudioModal = CreatePauseModalBase("PauseAudioModal", "AUDIO SETTINGS", new Vector2(500f, 320f));
                Transform panel = pauseAudioModal.transform.Find("Panel");
                AudioManager am = AudioManager.Instance;
                pauseMasterSlider = CreatePauseVolumeRow(panel, "Master", 50f, am != null ? am.MasterVolume : 1f, out pauseMasterVal,
                    v => { AudioManager.Instance?.SetMasterVolume(v); RefreshPauseAudioLabels(); });
                pauseMusicSlider = CreatePauseVolumeRow(panel, "Music", -5f, am != null ? am.MusicVolume : 1f, out pauseMusicVal,
                    v => { AudioManager.Instance?.SetMusicVolume(v); RefreshPauseAudioLabels(); });
                pauseSfxSlider = CreatePauseVolumeRow(panel, "SFX", -60f, am != null ? am.SfxVolume : 1f, out pauseSfxVal,
                    v => { AudioManager.Instance?.SetSfxVolume(v); RefreshPauseAudioLabels(); });
                CreateSimpleButton(panel, "CloseModalAudio", "Close", new Vector2(0f, -120f), new Vector2(160f, 42f),
                    new Color(0.24f, 0.34f, 0.48f, 1f), () => { AudioManager.Instance?.PlayButtonClick(); pauseAudioModal.SetActive(false); });
            }
            bool show = !pauseAudioModal.activeSelf;
            pauseAudioModal.SetActive(show);
            if (show && AudioManager.Instance != null)
            {
                pauseMasterSlider.SetValueWithoutNotify(AudioManager.Instance.MasterVolume);
                pauseMusicSlider.SetValueWithoutNotify(AudioManager.Instance.MusicVolume);
                pauseSfxSlider.SetValueWithoutNotify(AudioManager.Instance.SfxVolume);
                RefreshPauseAudioLabels();
            }
        }

        private void RefreshPauseAudioLabels()
        {
            if (pauseMasterVal != null && pauseMasterSlider != null) pauseMasterVal.text = $"{Mathf.RoundToInt(pauseMasterSlider.value * 100f)}%";
            if (pauseMusicVal != null && pauseMusicSlider != null) pauseMusicVal.text = $"{Mathf.RoundToInt(pauseMusicSlider.value * 100f)}%";
            if (pauseSfxVal != null && pauseSfxSlider != null) pauseSfxVal.text = $"{Mathf.RoundToInt(pauseSfxSlider.value * 100f)}%";
        }

        private GameObject CreatePauseModalBase(string modalName, string title, Vector2 size)
        {
            GameObject backdrop = new GameObject(modalName, typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(pausePanel.transform, false);
            RectTransform bRt = backdrop.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.80f);

            GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(backdrop.transform, false);
            RectTransform pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = size;
            panel.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.19f, 0.98f);

            TMP_Text header = CreateHudText(panel.transform, "Title", title, 26, FontStyles.Bold, new Color(1f, 0.86f, 0.22f, 1f),
                TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -54f), new Vector2(-16f, -14f));
            header.raycastTarget = false;
            backdrop.SetActive(false);
            return backdrop;
        }

        private Slider CreatePauseVolumeRow(Transform panel, string label, float yOffset, float initial, out TMP_Text valText,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            TMP_Text lbl = CreateHudText(panel, $"{label}Lbl", label, 19, FontStyles.Bold, Color.white, TextAlignmentOptions.Left,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            lbl.rectTransform.anchoredPosition = new Vector2(-170f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(100f, 30f);

            GameObject sObj = new GameObject($"{label}Slider", typeof(RectTransform), typeof(Slider));
            sObj.transform.SetParent(panel, false);
            RectTransform sRt = sObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0.5f);
            sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(12f, yOffset);
            sRt.sizeDelta = new Vector2(220f, 22f);

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(sObj.transform, false);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.18f, 0.24f, 0.34f, 1f);

            GameObject fa = new GameObject("Fill Area", typeof(RectTransform));
            fa.transform.SetParent(sObj.transform, false);
            RectTransform faRt = fa.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fa.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = new Color(0.24f, 0.80f, 0.96f, 1f);

            GameObject ha = new GameObject("Handle Slide Area", typeof(RectTransform));
            ha.transform.SetParent(sObj.transform, false);
            RectTransform haRt = ha.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = Vector2.zero;
            haRt.offsetMax = Vector2.zero;

            GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(ha.transform, false);
            RectTransform hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 24f);
            Image hImg = handle.GetComponent<Image>();
            hImg.color = new Color(1f, 0.88f, 0.25f, 1f);

            Slider slider = sObj.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(onChanged);

            valText = CreateHudText(panel, $"{label}Val", $"{Mathf.RoundToInt(initial * 100f)}%", 18, FontStyles.Bold,
                new Color(0.85f, 0.92f, 1f, 1f), TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            valText.rectTransform.anchoredPosition = new Vector2(170f, yOffset);
            valText.rectTransform.sizeDelta = new Vector2(68f, 28f);
            return slider;
        }

        private Button CreateSimpleButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            btnObj.GetComponent<Image>().color = bgColor;
            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateHudText(btnObj.transform, "Label", label, 18, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return btn;
        }

        private TMP_Text CreateHudText(Transform parent, string objName, string text, float size, FontStyles style, Color color,
            TextAlignmentOptions align, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            GameObject obj = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (tmp.font == null && timerText != null) tmp.font = timerText.font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.outlineWidth = 0.16f;
            tmp.outlineColor = new Color32(10, 14, 22, 210);
            tmp.raycastTarget = false;
            return tmp;
        }

        private void HandleQuotaReached()
        {
            if (fareText != null) fareText.color = new Color(1f, 0.86f, 0.22f, 1f);
            if (quotaBarFill != null) quotaBarFill.color = new Color(1f, 0.86f, 0.22f, 1f);
            AudioManager.Instance?.PlayStunt(1.25f);
            ShowQuotaReachedPopup();
        }

        private void ShowQuotaReachedPopup()
        {
            if (quotaPopupRoot == null)
            {
                quotaPopupRoot = new GameObject("QuotaReachedPopup", typeof(RectTransform), typeof(Image));
                quotaPopupRoot.transform.SetParent(transform, false);
                RectTransform rt = quotaPopupRoot.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -128f);
                rt.sizeDelta = new Vector2(560f, 168f);

                Image bg = quotaPopupRoot.GetComponent<Image>();
                bg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(0.98f, 0.80f, 0.18f, 1f), new Color(0.07f, 0.10f, 0.16f, 0.96f));
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;

                CreateHudText(quotaPopupRoot.transform, "Title", "TARGET QUOTA REACHED!", 24, FontStyles.Bold,
                    new Color(1f, 0.86f, 0.22f, 1f), TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(20f, -48f), new Vector2(-20f, -14f));

                CreateHudText(quotaPopupRoot.transform, "Body",
                    "Press <b>[ENTER]</b> to finish the game & Cash Out — or keep driving for 2-STAR / 3-STAR!",
                    16, FontStyles.Normal, new Color(0.92f, 0.95f, 1f, 1f), TextAlignmentOptions.Center,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -104f), new Vector2(-24f, -50f));

                Button finishBtn = CreateSimpleButton(quotaPopupRoot.transform, "CashOutNowButton", "FINISH [ENTER]",
                    new Vector2(-118f, 34f), new Vector2(214f, 40f), new Color(0.16f, 0.62f, 0.30f, 1f), () =>
                    {
                        AudioManager.Instance?.PlayButtonClick();
                        quotaPopupRoot.SetActive(false);
                        GameManager.Instance?.CashOut();
                    });
                RectTransform fRt = finishBtn.GetComponent<RectTransform>();
                fRt.anchorMin = new Vector2(0.5f, 0f);
                fRt.anchorMax = new Vector2(0.5f, 0f);
                fRt.anchoredPosition = new Vector2(-118f, 34f);

                Button keepBtn = CreateSimpleButton(quotaPopupRoot.transform, "KeepDrivingButton", "KEEP DRIVING",
                    new Vector2(118f, 34f), new Vector2(204f, 40f), new Color(0.22f, 0.28f, 0.38f, 1f), () =>
                    {
                        AudioManager.Instance?.PlayButtonClick();
                        quotaPopupRoot.SetActive(false);
                    });
                RectTransform kRt = keepBtn.GetComponent<RectTransform>();
                kRt.anchorMin = new Vector2(0.5f, 0f);
                kRt.anchorMax = new Vector2(0.5f, 0f);
                kRt.anchoredPosition = new Vector2(118f, 34f);
            }

            quotaPopupRoot.SetActive(true);
            quotaPopupRoot.transform.SetAsLastSibling();
        }

        private void HandleRushEventStarted(string title, float duration)
        {
            ShowTransientHint($"{title}! All fares & stunts are DOUBLED for {Mathf.RoundToInt(duration)}s!", 5.0f);
        }

        private void HandleTraitHint(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (message.Contains("NERVOUS GRANDMA"))
            {
                if (shownGrandmaHint) return;
                shownGrandmaHint = true;
            }
            else if (message.Contains("GETAWAY SUSPECT"))
            {
                if (shownGetawayHint) return;
                shownGetawayHint = true;
            }
            ShowTransientHint(message, 4.5f);
        }

        public void ShowTransientHint(string message, float duration = 4.5f)
        {
            if (hintBannerRoot == null || hintBannerText == null) return;
            hintBannerText.text = message;
            hintBannerRoot.SetActive(true);
            hintHideAtTime = Time.unscaledTime + duration;
        }

        private void UpdateHintBanner()
        {
            if (hintBannerRoot != null && hintBannerRoot.activeSelf && Time.unscaledTime >= hintHideAtTime)
            {
                hintBannerRoot.SetActive(false);
            }
        }

        private void UpdatePassengerCard()
        {
            if (passengerCardRoot == null || passengerCardTitle == null || passengerCardSub == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();
            if (passengerManager == null || passengerManager.ActiveTarget == null)
            {
                if (passengerCardRoot.activeSelf) passengerCardRoot.SetActive(false);
                return;
            }

            if (!passengerCardRoot.activeSelf) passengerCardRoot.SetActive(true);
            PassengerTrait trait = passengerManager.CurrentTrait;
            if (trait != lastPortraitTrait && passengerCardPortrait != null)
            {
                lastPortraitTrait = trait;
                passengerCardPortrait.sprite = ProceduralUiSprites.GetPortraitSprite(trait);
            }

            Color accent = passengerManager.GetActiveZoneColor();
            bool panicking = passengerManager.IsGrandmaPanicking;
            if (panicking)
            {
                accent = new Color(1f, 0.45f, 0.16f, 1f);
                if (passengerCardRect != null)
                {
                    float shakeX = Mathf.Sin(Time.unscaledTime * 52f) * 4.5f;
                    passengerCardRect.anchoredPosition = passengerCardBasePos + new Vector2(shakeX, 0f);
                }
            }
            else if (passengerCardRect != null)
            {
                passengerCardRect.anchoredPosition = passengerCardBasePos;
            }

            if (passengerCardAccent != null) passengerCardAccent.color = accent;
            if (passengerCardBg != null)
            {
                passengerCardBg.color = panicking
                    ? new Color(1f, 0.56f, 0.42f, 0.98f)
                    : Color.white;
            }
            passengerCardTitle.color = accent;

            bool onboard = passengerManager.HasPassenger;
            int sec = Mathf.CeilToInt(passengerManager.DeliveryTimeRemaining);
            float bp = passengerManager.BoardingProgress;
            string destName = !string.IsNullOrEmpty(passengerManager.ActiveDestinationName)
                ? passengerManager.ActiveDestinationName.ToUpperInvariant()
                : "DROP BAY";

            switch (trait)
            {
                case PassengerTrait.NervousGrandma:
                    passengerCardTitle.text = onboard ? $"GRANDMA  •  {sec}s" : "WAITING: GRANDMA";
                    int safeKmh = Mathf.RoundToInt(passengerManager.GrandmaSafeSpeedLimit * 12f);
                    if (panicking) passengerCardSub.text = "TOO FAST! MY HEART!";
                    else if (onboard) passengerCardSub.text = passengerManager.IsGrandmaSmoothIntact ? $"TO {destName}  •  <{safeKmh} KM/H (+$45)" : $"TO {destName}  •  Drop off safely";
                    else passengerCardSub.text = bp > 0.01f ? $"Boarding... {Mathf.RoundToInt(bp * 100f)}%" : $"Gentle ride (<{safeKmh} KM/H) -> +$45";
                    break;
                case PassengerTrait.ThrillVip:
                    passengerCardTitle.text = onboard ? $"RUSH VIP  •  {sec}s" : "WAITING: RUSH VIP";
                    passengerCardSub.text = onboard
                        ? $"TO {destName}  •  2x Stunts (${passengerManager.FareStuntCashEarned}/${passengerManager.MaxStuntCashPerFare})"
                        : (bp > 0.01f ? $"Boarding... {Mathf.RoundToInt(bp * 100f)}%" : "$120 base + 2x stunt tips (short timer)");
                    break;
                case PassengerTrait.GetawaySuspect:
                    passengerCardTitle.text = onboard ? $"GETAWAY  •  {sec}s" : "WAITING: GETAWAY";
                    passengerCardSub.text = onboard
                        ? (passengerManager.IsGetawayProtected ? $"TO {destName}  •  HEAD START!" : $"TO {destName}  •  Evade police!")
                        : (bp > 0.01f ? $"Boarding... {Mathf.RoundToInt(bp * 100f)}%" : "$180 payout — triggers police chase!");
                    break;
                default:
                    passengerCardTitle.text = onboard ? $"COMMUTER  •  {sec}s" : "WAITING: COMMUTER";
                    passengerCardSub.text = onboard
                        ? $"TO {destName}  •  Stunts ${passengerManager.FareStuntCashEarned}/${passengerManager.MaxStuntCashPerFare}"
                        : (bp > 0.01f ? $"Boarding... {Mathf.RoundToInt(bp * 100f)}%" : "Stop in green zone to board ($75)");
                    break;
            }

            UpdateRideMeterRow(onboard);

            if (cardProgressFill != null)
            {
                if (onboard)
                {
                    float norm = passengerManager.DeliveryPatienceNormalized;
                    cardProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
                    cardProgressFill.color = norm <= 0.25f
                        ? new Color(0.96f, 0.24f, 0.24f, 1f)
                        : (norm <= 0.55f ? new Color(0.98f, 0.78f, 0.18f, 1f) : accent);
                }
                else
                {
                    cardProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(bp), 1f);
                    cardProgressFill.color = new Color(0.28f, 0.98f, 0.48f, 1f);
                }
            }
        }

        private void UpdateRideMeterRow(bool onboard)
        {
            if (rideMeterText == null) return;
            GameManager gm = GameManager.Instance;
            bool rushActive = gm != null && gm.IsRushEventActive;
            bool quotaMet = gm != null && gm.QuotaReached;
            if (rushActive)
            {
                int sec = Mathf.CeilToInt(gm.RushEventRemaining);
                rideMeterText.text = $"* 2x RUSH ({sec}s) *";
                rideMeterText.color = new Color(1f, 0.88f, 0.18f, 1f);
            }
            else if (quotaMet)
            {
                rideMeterText.text = "QUOTA MET — [ENTER] CASH OUT";
                rideMeterText.color = new Color(1f, 0.86f, 0.22f, 1f);
            }
            else if (onboard && passengerManager != null)
            {
                int baseAmt = passengerManager.ActiveBaseFare;
                int stuntAmt = passengerManager.FareStuntCashEarned;
                rideMeterText.text = stuntAmt > 0 ? $"FARE ${baseAmt} + STUNTS ${stuntAmt}" : $"FARE ${baseAmt}";
                rideMeterText.color = new Color(0.32f, 0.92f, 1f, 1f);
            }
            else
            {
                rideMeterText.text = "VACANT";
                rideMeterText.color = new Color(0.28f, 0.96f, 0.52f, 1f);
            }
        }

        private void UpdateSpeedometer()
        {
            if (speedText == null || boundTaxiRb == null) return;
            int kmh = Mathf.RoundToInt(UnityCompat.GetVelocity(boundTaxiRb).magnitude * 12f);

            if (passengerManager != null && passengerManager.HasPassenger &&
                passengerManager.CurrentTrait == PassengerTrait.NervousGrandma &&
                passengerManager.IsGrandmaSmoothIntact)
            {
                int safeLimitKmh = Mathf.RoundToInt(passengerManager.GrandmaSafeSpeedLimit * 12f);
                speedText.text = $"{kmh} / {safeLimitKmh} KM/H SAFE";
                speedText.color = kmh > safeLimitKmh
                    ? new Color(1f, 0.40f, 0.22f, 1f)
                    : new Color(0.84f, 0.68f, 1f, 1f);
            }
            else
            {
                speedText.text = $"{kmh} KM/H";
                speedText.color = new Color(0.95f, 0.95f, 0.98f, 1f);
            }
        }

        private void UpdateOffscreenIndicator()
        {
            if (offscreenIndicatorRect == null) return;
            if (mainCam == null) mainCam = Camera.main;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();

            if (mainCam == null || passengerManager == null || passengerManager.ActiveTarget == null)
            {
                offscreenIndicatorRect.gameObject.SetActive(false);
                return;
            }

            Vector3 vp = mainCam.WorldToViewportPoint(passengerManager.ActiveTarget.position);
            bool onScreen = vp.z > 0f && vp.x >= 0.05f && vp.x <= 0.95f && vp.y >= 0.05f && vp.y <= 0.95f;
            if (onScreen)
            {
                offscreenIndicatorRect.gameObject.SetActive(false);
                return;
            }

            if (vp.z < 0f) vp *= -1f;
            Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f).normalized;
            RectTransform canvasRect = transform as RectTransform;
            float halfW = (canvasRect != null ? canvasRect.rect.width : 1920f) * 0.5f - 54f;
            float halfH = (canvasRect != null ? canvasRect.rect.height : 1080f) * 0.5f - 54f;

            float scaleX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float scale = Mathf.Min(scaleX, scaleY);

            offscreenIndicatorRect.gameObject.SetActive(true);
            offscreenIndicatorRect.anchoredPosition = dir * scale;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            offscreenIndicatorRect.localRotation = Quaternion.Euler(0f, 0f, angle);

            if (offscreenIndicatorImage != null)
            {
                Color c = passengerManager.GetActiveZoneColor();
                offscreenIndicatorImage.color = new Color(c.r, c.g, c.b, 0.96f);
            }
        }

        private void UpdatePursuitBadge()
        {
            if (pursuitBadgeRoot == null || pursuitBadgeText == null || pursuitBadgeBg == null) return;

            if (Time.unscaledTime >= nextPatrolRefreshTime)
            {
                cachedPatrols = UnityCompat.FindAll<PatrolCarAI>();
                nextPatrolRefreshTime = Time.unscaledTime + 2f;
            }

            int wanted = GameManager.Instance != null ? GameManager.Instance.WantedLevel : 0;
            bool anyChasing = false;
            bool anySpotted = false;
            Vector2 playerPos = boundTaxi != null ? (Vector2)boundTaxi.transform.position : Vector2.zero;
            bool hasPlayer = boundTaxi != null;
            const float spottedSqrDist = 14f * 14f;

            if (cachedPatrols != null)
            {
                for (int i = 0; i < cachedPatrols.Length; i++)
                {
                    PatrolCarAI p = cachedPatrols[i];
                    if (p == null) continue;
                    if (p.IsChasing)
                    {
                        anyChasing = true;
                        break;
                    }
                    if (hasPlayer && ((Vector2)p.transform.position - playerPos).sqrMagnitude <= spottedSqrDist)
                    {
                        anySpotted = true;
                    }
                }
            }

            // Phase 3.2: Pulsing red/blue screen-edge flash while actively pursued
            if (pursuitEdgeFlash != null)
            {
                if (anyChasing && Time.timeScale > 0f)
                {
                    bool redPhase = Mathf.Sin(Time.unscaledTime * 11f) >= 0f;
                    float a = 0.24f + 0.14f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f));
                    pursuitEdgeFlash.color = redPhase
                        ? new Color(1f, 0.10f, 0.14f, a)
                        : new Color(0.14f, 0.45f, 1f, a);
                }
                else
                {
                    pursuitEdgeFlash.color = Color.clear;
                }
            }

            // Phase 3.1: Hide PursuitBadge completely when CLEAR
            if (!anyChasing && !anySpotted && wanted <= 0)
            {
                if (pursuitBadgeRoot.activeSelf) pursuitBadgeRoot.SetActive(false);
                return;
            }

            pursuitBadgeRoot.SetActive(true);
            if (anyChasing || wanted > 0)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 14f);
                pursuitBadgeBg.color = new Color(0.75f * pulse, 0.12f, 0.14f, 0.92f);
                pursuitBadgeText.color = Color.white;
                string stars = wanted > 0 ? " " + new string('*', wanted) : "";
                pursuitBadgeText.text = (anyChasing ? "PURSUIT!" : "WANTED") + stars;
            }
            else
            {
                pursuitBadgeBg.color = new Color(0.68f, 0.45f, 0.08f, 0.88f);
                pursuitBadgeText.color = new Color(1f, 0.92f, 0.45f, 1f);
                pursuitBadgeText.text = "SPOTTED";
            }
        }

        private Sprite BuildEdgeArrowSprite()
        {
            const int size = 32;
            edgeArrowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                float halfWidth = (1f - ny) * 0.44f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f);
                    pixels[y * size + x] = nx <= halfWidth && ny >= 0.08f ? Color.white : Color.clear;
                }
            }
            edgeArrowTexture.SetPixels(pixels);
            edgeArrowTexture.Apply();
            return Sprite.Create(edgeArrowTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        private void OnDestroy()
        {
            UnbindEvents();
            if (edgeArrowSprite != null) Destroy(edgeArrowSprite);
            if (edgeArrowTexture != null) Destroy(edgeArrowTexture);
            if (vignetteSprite != null) Destroy(vignetteSprite);
            if (vignetteTexture != null) Destroy(vignetteTexture);
            if (Instance == this) Instance = null;
        }

        private void BindEvents()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnTimerUpdated += UpdateTimer;
                GameManager.Instance.OnFareUpdated += UpdateFare;
                GameManager.Instance.OnComboUpdated += UpdateCombo;
                GameManager.Instance.OnQuotaReached += HandleQuotaReached;
                GameManager.Instance.OnRushEventStarted += HandleRushEventStarted;
                GameManager.Instance.OnLevelWon += ShowWinScreen;
                GameManager.Instance.OnLevelLost += ShowGameOverScreen;

                UpdateTimer(GameManager.Instance.TimeRemaining);
                UpdateFare(GameManager.Instance.CurrentFare, GameManager.Instance.TargetFareQuota);
                UpdateCombo(GameManager.Instance.ComboMultiplier);
            }

            boundCarHealth = UnityCompat.FindFirst<CarHealth>();
            if (boundCarHealth != null)
            {
                boundCarHealth.OnHealthChanged += UpdateHealth;
                UpdateHealth(boundCarHealth.HealthNormalized);
            }

            boundTaxi = UnityCompat.FindFirst<TaxiController>();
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
                GameManager.Instance.OnQuotaReached -= HandleQuotaReached;
                GameManager.Instance.OnRushEventStarted -= HandleRushEventStarted;
                GameManager.Instance.OnLevelWon -= ShowWinScreen;
                GameManager.Instance.OnLevelLost -= ShowGameOverScreen;
            }

            if (boundCarHealth != null) boundCarHealth.OnHealthChanged -= UpdateHealth;
            if (boundTaxi != null) boundTaxi.OnNitroChanged -= UpdateNitro;
            if (passengerManager != null) passengerManager.OnTraitHintTriggered -= HandleTraitHint;
        }

        public void SetLevelTitle(string title)
        {
            if (levelTitleText != null) levelTitleText.text = title;
        }

        public void UpdateTimer(float secondsRemaining)
        {
            if (timerText == null) return;
            int clamped = Mathf.Max(0, Mathf.CeilToInt(secondsRemaining));
            timerText.text = $"{clamped / 60:00}:{clamped % 60:00}";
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
            if (quotaBarFill != null && targetQuota > 0)
            {
                float ratio = Mathf.Clamp01(currentFare / (float)targetQuota);
                quotaBarFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                if (currentFare >= targetQuota)
                {
                    quotaBarFill.color = new Color(1f, 0.86f, 0.22f, 1f);
                }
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

        private void HideGameplayOverlaysForEndScreen()
        {
            if (quotaPopupRoot != null) quotaPopupRoot.SetActive(false);
            if (passengerCardRoot != null) passengerCardRoot.SetActive(false);
            if (hintBannerRoot != null) hintBannerRoot.SetActive(false);
            if (pursuitBadgeRoot != null) pursuitBadgeRoot.SetActive(false);
            if (offscreenIndicatorRect != null) offscreenIndicatorRect.gameObject.SetActive(false);
            if (controlsStripGroup != null) controlsStripGroup.gameObject.SetActive(false);
            if (pursuitEdgeFlash != null) pursuitEdgeFlash.color = Color.clear;
        }

        public void SetPausePanelVisible(bool visible)
        {
            if (!visible)
            {
                if (pauseAudioModal != null) pauseAudioModal.SetActive(false);
                if (pauseControlsModal != null) pauseControlsModal.SetActive(false);
            }
            if (pausePanel != null) pausePanel.SetActive(visible);
        }

        public void ShowWinScreen()
        {
            HideGameplayOverlaysForEndScreen();
            Time.timeScale = 0f;
            SceneFlowManager.UpdateCursorState(true);

            int levelNum = GetCurrentLevelNumber();
            SaveManager saveMgr = SaveManager.EnsureInstance();
            int stars = saveMgr != null
                ? saveMgr.RecordLevelWin(levelNum, lastFare, lastQuota)
                : 1;

            BuildOrUpdateCityGazetteWinCard(levelNum, stars);
            AudioManager.Instance?.PlayCash(3);
            if (winPanel != null) winPanel.SetActive(true);
            StartCoroutine(AnimateWinStarsRoutine(stars));
        }

        private void BuildOrUpdateCityGazetteWinCard(int levelNum, int stars)
        {
            if (winPanel == null) return;

            // Hide legacy HeaderText & shift buttons down cleanly below Gazette card at 720p & 1080p
            Transform oldHeader = winPanel.transform.Find("HeaderText");
            if (oldHeader != null) oldHeader.gameObject.SetActive(false);
            ShiftButtonY(winPanel.transform, "NextLevelButton", -132f);
            ShiftButtonY(winPanel.transform, "ReplayButton", -196f);
            ShiftButtonY(winPanel.transform, "MainMenuButton", -260f);

            Transform existing = winPanel.transform.Find("CityGazetteCard");
            GameObject cardObj;
            if (existing != null)
            {
                cardObj = existing.gameObject;
            }
            else
            {
                cardObj = new GameObject("CityGazetteCard", typeof(RectTransform), typeof(Image));
                cardObj.transform.SetParent(winPanel.transform, false);
                RectTransform cRt = cardObj.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(0f, 96f);
                cRt.sizeDelta = new Vector2(700f, 350f);
                Image cardImg = cardObj.GetComponent<Image>();
                cardImg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(0.16f, 0.14f, 0.12f, 1f), new Color(0.95f, 0.92f, 0.84f, 1f));
                cardImg.type = Image.Type.Sliced;
                cardImg.color = Color.white;

                // Cream/Gold Masthead Strip
                GameObject mast = new GameObject("Masthead", typeof(RectTransform), typeof(Image));
                mast.transform.SetParent(cardObj.transform, false);
                RectTransform mRt = mast.GetComponent<RectTransform>();
                mRt.anchorMin = new Vector2(0f, 1f);
                mRt.anchorMax = new Vector2(1f, 1f);
                mRt.pivot = new Vector2(0.5f, 1f);
                mRt.offsetMin = new Vector2(8f, -52f);
                mRt.offsetMax = new Vector2(-8f, -8f);
                mast.GetComponent<Image>().color = new Color(0.14f, 0.12f, 0.10f, 1f);
                CreateHudText(mast.transform, "MastText", "THE DAILY CABBY  —  SHIFT EDITION", 20, FontStyles.Bold,
                    new Color(1f, 0.88f, 0.36f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                // Dedicated Headline text above stars
                TMP_Text headlineTxt = CreateHudText(cardObj.transform, "GazetteHeadline", "", 22, FontStyles.Bold,
                    new Color(0.48f, 0.31f, 0f, 1f), TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(20f, -108f), new Vector2(-20f, -56f));
                headlineTxt.outlineWidth = 0f;

                // 3 Visual Star Icons row cleanly below headline
                winStarImages = new Image[3];
                for (int i = 0; i < 3; i++)
                {
                    GameObject sObj = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Image));
                    sObj.transform.SetParent(cardObj.transform, false);
                    RectTransform sRt = sObj.GetComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(0.5f, 1f);
                    sRt.anchorMax = new Vector2(0.5f, 1f);
                    sRt.anchoredPosition = new Vector2((i - 1) * 68f, -142f);
                    sRt.sizeDelta = new Vector2(52f, 52f);
                    winStarImages[i] = sObj.GetComponent<Image>();
                    winStarImages[i].sprite = ProceduralUiSprites.GetStarSprite(false);
                }

                // Reuse or create winSummaryText inside the card
                if (winSummaryText != null)
                {
                    winSummaryText.transform.SetParent(cardObj.transform, false);
                }
                else
                {
                    winSummaryText = CreateHudText(cardObj.transform, "WinSummaryText", "", 19, FontStyles.Normal, Color.white,
                        TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                }
            }

            if (winSummaryText != null)
            {
                RectTransform sRt = winSummaryText.rectTransform;
                sRt.anchorMin = new Vector2(0f, 0f);
                sRt.anchorMax = new Vector2(1f, 1f);
                sRt.offsetMin = new Vector2(24f, 16f);
                sRt.offsetMax = new Vector2(-24f, -178f);
                winSummaryText.fontSize = 18;
                winSummaryText.alignment = TextAlignmentOptions.Top;
                winSummaryText.color = new Color(0.11f, 0.10f, 0.08f, 1f);
                winSummaryText.outlineWidth = 0f;
                winSummaryText.lineSpacing = 6f;

                int bestFare = SaveManager.Instance != null ? SaveManager.Instance.GetBestFare(levelNum) : lastFare;
                GameManager gm = GameManager.Instance;
                int rem = gm != null ? Mathf.Max(0, Mathf.CeilToInt(gm.TimeRemaining)) : 0;
                int baseFares = gm != null ? gm.BaseFares : lastFare;
                int tips = gm != null ? gm.TotalTips : 0;
                int stunts = gm != null ? gm.StuntEarnings : 0;
                int penalties = gm != null ? gm.TotalPenalties : 0;
                int dmg = gm != null ? Mathf.RoundToInt(gm.DamageTaken) : 0;
                string starHint = stars >= 3
                    ? "MAX 3 STARS!"
                    : (stars == 2 ? $"3-STAR at ${Mathf.CeilToInt(lastQuota * 1.5f)}" : $"2-STAR at ${Mathf.CeilToInt(lastQuota * 1.25f)}");

                bool allComplete = levelNum >= 3;
                Transform mastTf = cardObj.transform.Find("Masthead/MastText");
                TMP_Text mastTmp = mastTf != null ? mastTf.GetComponent<TMP_Text>() : null;
                if (mastTmp != null)
                {
                    mastTmp.text = allComplete
                        ? "CONGRATULATIONS!  ALL 3 DISTRICTS COMPLETE!"
                        : "THE DAILY CABBY  —  SHIFT EDITION";
                }

                string headline = allComplete
                    ? "CONGRATULATIONS, CITY LEGEND! ALL LEVELS CLEARED!"
                    : BuildShiftWinHeadline(gm, stars);
                Transform hlTf = cardObj.transform.Find("GazetteHeadline");
                TMP_Text hlTmp = hlTf != null ? hlTf.GetComponent<TMP_Text>() : null;
                if (hlTmp != null) hlTmp.text = $"\"{headline}\"";

                string careerLine = "";
                if (allComplete && SaveManager.Instance != null)
                {
                    careerLine = $"\n<b>Career Stars Earned: {SaveManager.Instance.GetTotalStars()} / {SaveManager.Instance.GetMaxPossibleStars()}</b>";
                }

                Transform nextBtn = winPanel.transform.Find("NextLevelButton");
                if (nextBtn != null)
                {
                    TMP_Text nextLbl = nextBtn.GetComponentInChildren<TMP_Text>(true);
                    if (nextLbl != null)
                    {
                        nextLbl.text = allComplete ? "Finish & Celebrate" : "Next Level";
                    }
                }

                winSummaryText.text =
                    $"<b>Total Fare: ${lastFare} / ${lastQuota}</b>   (Best: ${bestFare}  •  {starHint})\n" +
                    $"Base Fares: ${baseFares}   |   Combo Tips: +${tips}   |   Stunts: +${stunts}\n" +
                    $"Penalties: -${penalties}   |   Damage: {dmg} HP   |   Time Left: {rem / 60:00}:{rem % 60:00}{careerLine}";
            }
        }

        private IEnumerator AnimateWinStarsRoutine(int earnedStars)
        {
            if (winStarImages == null) yield break;
            for (int i = 0; i < winStarImages.Length; i++)
            {
                if (winStarImages[i] == null) continue;
                winStarImages[i].sprite = ProceduralUiSprites.GetStarSprite(false);
                winStarImages[i].transform.localScale = Vector3.one * 0.85f;
            }

            for (int i = 0; i < Mathf.Min(earnedStars, winStarImages.Length); i++)
            {
                yield return new WaitForSecondsRealtime(0.18f);
                if (winStarImages[i] == null) continue;
                winStarImages[i].sprite = ProceduralUiSprites.GetStarSprite(true);
                AudioManager.Instance?.PlayStunt(1.0f + i * 0.14f);

                float t = 0f;
                while (t < 0.16f && winStarImages[i] != null)
                {
                    t += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(t / 0.16f);
                    float s = p < 0.5f ? Mathf.Lerp(0.6f, 1.3f, p * 2f) : Mathf.Lerp(1.3f, 1.0f, (p - 0.5f) * 2f);
                    winStarImages[i].transform.localScale = Vector3.one * s;
                    yield return null;
                }
            }
        }

        private static void ShiftButtonY(Transform parent, string childName, float newY)
        {
            Transform child = parent.Find(childName);
            if (child == null) return;
            RectTransform rt = child.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, newY);
        }

        private static string BuildShiftWinHeadline(GameManager gm, int stars)
        {
            if (gm == null) return "SHIFT COMPLETE: THE CITY KEEPS MOVING";
            if (gm.PedestriansHit >= 2) return "CROSSWALK CHAOS: TOO MANY CLOSE CALLS WITH PEDESTRIANS!";
            if (gm.GetawaysCompleted >= 1 && gm.BustedCount == 0) return "NIGHT ESCAPE: GETAWAY DELIVERED UNDER HEAVY PURSUIT!";
            if (gm.SmoothRidesCompleted >= 1 && gm.DamageTaken <= 5f) return "GRANDMA'S FAVORITE CABBY — SMOOTHEST RIDE IN TOWN!";
            if (gm.NearMissCount + gm.DriftCount >= 4) return "STUNT DRIVER OF THE WEEK — STYLISH SHIFT!";
            if (stars >= 3 && gm.DamageTaken <= 10f) return "CITY HERO: 3-STAR SHIFT WITHOUT A SCRATCH!";
            return "SHIFT COMPLETE: THE CITY KEEPS MOVING";
        }

        private static string BuildGameOverHeadline(GameManager gm, string reason)
        {
            if (gm != null)
            {
                if (gm.BustedCount > 0) return "BUSTED ON SHIFT: POLICE SHUT DOWN THE GETAWAY!";
                if (gm.PedestriansHit >= 2) return "LICENSE SUSPENDED: WATCH THOSE CROSSWALKS!";
            }
            if (!string.IsNullOrEmpty(reason) && reason.ToLowerInvariant().Contains("broke down"))
            {
                return "TOW TRUCK CALLED: TAXI OUT OF COMMISSION!";
            }
            return "SHIFT ENDED: TRY ANOTHER ROUTE TOMORROW";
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
            HideGameplayOverlaysForEndScreen();
            Time.timeScale = 0f;
            SceneFlowManager.UpdateCursorState(true);

            if (gameOverPanel != null)
            {
                Transform oldHeader = gameOverPanel.transform.Find("HeaderText");
                if (oldHeader != null) oldHeader.gameObject.SetActive(false);
                ShiftButtonY(gameOverPanel.transform, "RetryButton", -125f);
                ShiftButtonY(gameOverPanel.transform, "MainMenuButton", -192f);

                Transform existingCard = gameOverPanel.transform.Find("GameOverGazetteCard");
                GameObject cardObj;
                if (existingCard != null)
                {
                    cardObj = existingCard.gameObject;
                }
                else
                {
                    cardObj = new GameObject("GameOverGazetteCard", typeof(RectTransform), typeof(Image));
                    cardObj.transform.SetParent(gameOverPanel.transform, false);
                    RectTransform cRt = cardObj.GetComponent<RectTransform>();
                    cRt.anchorMin = new Vector2(0.5f, 0.5f);
                    cRt.anchorMax = new Vector2(0.5f, 0.5f);
                    cRt.anchoredPosition = new Vector2(0f, 88f);
                    cRt.sizeDelta = new Vector2(660f, 270f);
                    Image goCardImg = cardObj.GetComponent<Image>();
                    goCardImg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(0.16f, 0.14f, 0.12f, 1f), new Color(0.95f, 0.92f, 0.84f, 1f));
                    goCardImg.type = Image.Type.Sliced;
                    goCardImg.color = Color.white;

                    GameObject mast = new GameObject("Masthead", typeof(RectTransform), typeof(Image));
                    mast.transform.SetParent(cardObj.transform, false);
                    RectTransform mRt = mast.GetComponent<RectTransform>();
                    mRt.anchorMin = new Vector2(0f, 1f);
                    mRt.anchorMax = new Vector2(1f, 1f);
                    mRt.pivot = new Vector2(0.5f, 1f);
                    mRt.offsetMin = new Vector2(8f, -50f);
                    mRt.offsetMax = new Vector2(-8f, -8f);
                    mast.GetComponent<Image>().color = new Color(0.76f, 0.16f, 0.16f, 1f);
                    CreateHudText(mast.transform, "MastText", "THE DAILY CABBY  —  SHIFT TERMINATED", 20, FontStyles.Bold,
                        Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                    if (gameOverReasonText != null)
                    {
                        gameOverReasonText.transform.SetParent(cardObj.transform, false);
                    }
                }
            }

            if (gameOverReasonText != null)
            {
                RectTransform rRt = gameOverReasonText.rectTransform;
                rRt.anchorMin = Vector2.zero;
                rRt.anchorMax = Vector2.one;
                rRt.offsetMin = new Vector2(20f, 16f);
                rRt.offsetMax = new Vector2(-20f, -54f);
                gameOverReasonText.fontSize = 18;
                gameOverReasonText.alignment = TextAlignmentOptions.Center;
                gameOverReasonText.color = new Color(0.11f, 0.10f, 0.08f, 1f);
                gameOverReasonText.outlineWidth = 0f;

                GameManager gm = GameManager.Instance;
                int baseFares = gm != null ? gm.BaseFares : lastFare;
                int tips = gm != null ? gm.TotalTips : 0;
                int stunts = gm != null ? gm.StuntEarnings : 0;
                int penalties = gm != null ? gm.TotalPenalties : 0;
                int dmg = gm != null ? Mathf.RoundToInt(gm.DamageTaken) : 0;
                string headline = BuildGameOverHeadline(gm, reason);

                gameOverReasonText.text =
                    $"<size=22><color=#9B1C1C><b>\"{headline}\"</b></color></size>\n\n" +
                    $"<b>{reason}</b>\n" +
                    $"Fare: ${lastFare} / ${lastQuota}  (Base: ${baseFares} | Tips: +${tips} | Stunts: +${stunts})\n" +
                    $"Penalties: -${penalties}  |  Damage: {dmg} HP";
            }

            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }
    }
}
