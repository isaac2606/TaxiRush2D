using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private Rigidbody2D boundTaxiRb;
        private PassengerManager passengerManager;
        private Camera mainCam;
        private TMP_Text objectiveStatusText;
        private TMP_Text speedText;
        private GameObject hintBannerRoot;
        private TMP_Text hintBannerText;
        private float hintHideAtTime;
        private bool shownGrandmaHint;
        private bool shownGetawayHint;
        private GameObject passengerCardRoot;
        private Image passengerCardAccent;
        private TMP_Text passengerCardTitle;
        private TMP_Text passengerCardSub;
        private GameObject pursuitBadgeRoot;
        private Image pursuitBadgeBg;
        private TMP_Text pursuitBadgeText;
        private PatrolCarAI[] cachedPatrols;
        private float nextPatrolRefreshTime;
        private GameObject patienceBarRoot;
        private Image patienceBarFill;
        private RectTransform offscreenIndicatorRect;
        private Image offscreenIndicatorImage;
        private Texture2D edgeArrowTexture;
        private Sprite edgeArrowSprite;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;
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

            EnsureOptionalHudLabels();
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
            ShowLevelBriefingHint();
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

        private void LateUpdate()
        {
            UpdateObjectiveStatus();
            UpdatePassengerCard();
            UpdateSpeedometer();
            UpdateOffscreenIndicator();
            UpdatePursuitBadge();
            UpdateHintBanner();
        }

        private void EnsureOptionalHudLabels()
        {
            EnsureSubtleVignette();

            if (winSummaryText == null && winPanel != null)
            {
                GameObject summaryObj = new GameObject("WinSummaryText", typeof(RectTransform), typeof(TextMeshProUGUI));
                summaryObj.transform.SetParent(winPanel.transform, false);
                RectTransform rect = summaryObj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, 118f);
                rect.sizeDelta = new Vector2(680f, 156f);
                TextMeshProUGUI tmp = summaryObj.GetComponent<TextMeshProUGUI>();
                if (tmp.font == null && timerText != null) tmp.font = timerText.font;
                tmp.fontSize = 20;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                winSummaryText = tmp;
            }
            else if (winSummaryText != null)
            {
                RectTransform rect = winSummaryText.rectTransform;
                rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 680f), Mathf.Max(rect.sizeDelta.y, 156f));
                winSummaryText.fontSize = Mathf.Min(winSummaryText.fontSize, 20);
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

            if (objectiveStatusText == null)
            {
                GameObject obj = new GameObject("ObjectiveStatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(transform, false);
                RectTransform rect = obj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -86f);
                rect.sizeDelta = new Vector2(460f, 34f);
                TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
                if (tmp.font == null && timerText != null) tmp.font = timerText.font;
                tmp.fontSize = 22;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.text = "";
                objectiveStatusText = tmp;
            }

            if (patienceBarRoot == null)
            {
                patienceBarRoot = new GameObject("PatienceBarBg", typeof(RectTransform), typeof(Image));
                patienceBarRoot.transform.SetParent(transform, false);
                RectTransform bgRect = patienceBarRoot.GetComponent<RectTransform>();
                bgRect.anchorMin = new Vector2(0.5f, 1f);
                bgRect.anchorMax = new Vector2(0.5f, 1f);
                bgRect.pivot = new Vector2(0.5f, 1f);
                bgRect.anchoredPosition = new Vector2(0f, -124f);
                bgRect.sizeDelta = new Vector2(320f, 14f);
                Image bgImg = patienceBarRoot.GetComponent<Image>();
                bgImg.color = new Color(0.08f, 0.10f, 0.14f, 0.85f);

                GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillObj.transform.SetParent(patienceBarRoot.transform, false);
                RectTransform fillRect = fillObj.GetComponent<RectTransform>();
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = new Vector2(2f, 2f);
                fillRect.offsetMax = new Vector2(-2f, -2f);
                patienceBarFill = fillObj.GetComponent<Image>();
                patienceBarFill.color = new Color(0.22f, 0.90f, 1f, 1f);
                patienceBarRoot.SetActive(false);
            }

            if (speedText == null)
            {
                GameObject obj = new GameObject("SpeedometerText", typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(transform, false);
                RectTransform rect = obj.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0f);
                rect.anchoredPosition = new Vector2(28f, 142f);
                rect.sizeDelta = new Vector2(220f, 32f);
                TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
                if (tmp.font == null && timerText != null) tmp.font = timerText.font;
                tmp.fontSize = 22;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Left;
                tmp.color = new Color(0.95f, 0.95f, 0.98f, 1f);
                tmp.text = "0 KM/H";
                speedText = tmp;
            }

            if (offscreenIndicatorRect == null)
            {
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

            if (pursuitBadgeRoot == null)
            {
                pursuitBadgeRoot = new GameObject("PursuitBadge", typeof(RectTransform), typeof(Image));
                pursuitBadgeRoot.transform.SetParent(transform, false);
                RectTransform badgeRect = pursuitBadgeRoot.GetComponent<RectTransform>();
                badgeRect.anchorMin = new Vector2(1f, 1f);
                badgeRect.anchorMax = new Vector2(1f, 1f);
                badgeRect.pivot = new Vector2(1f, 1f);
                badgeRect.anchoredPosition = new Vector2(-28f, -118f);
                badgeRect.sizeDelta = new Vector2(168f, 36f);
                pursuitBadgeBg = pursuitBadgeRoot.GetComponent<Image>();
                pursuitBadgeBg.color = new Color(0.12f, 0.18f, 0.24f, 0.86f);
                pursuitBadgeBg.raycastTarget = false;

                GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(pursuitBadgeRoot.transform, false);
                RectTransform txtRect = txtObj.GetComponent<RectTransform>();
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.offsetMin = Vector2.zero;
                txtRect.offsetMax = Vector2.zero;
                pursuitBadgeText = txtObj.GetComponent<TextMeshProUGUI>();
                if (pursuitBadgeText.font == null && timerText != null) pursuitBadgeText.font = timerText.font;
                pursuitBadgeText.fontSize = 18;
                pursuitBadgeText.fontStyle = FontStyles.Bold;
                pursuitBadgeText.alignment = TextAlignmentOptions.Center;
                pursuitBadgeText.color = new Color(0.55f, 0.92f, 0.65f, 1f);
                pursuitBadgeText.text = "CLEAR";
                pursuitBadgeText.raycastTarget = false;
                pursuitBadgeRoot.SetActive(false);
            }

            if (hintBannerRoot == null)
            {
                hintBannerRoot = new GameObject("TraitHintBanner", typeof(RectTransform), typeof(Image));
                hintBannerRoot.transform.SetParent(transform, false);
                RectTransform hRt = hintBannerRoot.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0.5f, 0f);
                hRt.anchorMax = new Vector2(0.5f, 0f);
                hRt.pivot = new Vector2(0.5f, 0f);
                hRt.anchoredPosition = new Vector2(0f, 52f);
                hRt.sizeDelta = new Vector2(820f, 46f);
                Image hBg = hintBannerRoot.GetComponent<Image>();
                hBg.color = new Color(0.06f, 0.09f, 0.16f, 0.94f);
                hBg.raycastTarget = false;

                GameObject htObj = new GameObject("HintText", typeof(RectTransform), typeof(TextMeshProUGUI));
                htObj.transform.SetParent(hintBannerRoot.transform, false);
                RectTransform htRt = htObj.GetComponent<RectTransform>();
                htRt.anchorMin = Vector2.zero;
                htRt.anchorMax = Vector2.one;
                htRt.offsetMin = new Vector2(14f, 4f);
                htRt.offsetMax = new Vector2(-14f, -4f);
                hintBannerText = htObj.GetComponent<TextMeshProUGUI>();
                if (hintBannerText.font == null && timerText != null) hintBannerText.font = timerText.font;
                hintBannerText.fontSize = 19;
                hintBannerText.fontStyle = FontStyles.Bold;
                hintBannerText.alignment = TextAlignmentOptions.Center;
                hintBannerText.color = new Color(1f, 0.90f, 0.30f, 1f);
                hintBannerText.raycastTarget = false;
                hintBannerRoot.SetActive(false);
            }

            if (transform.Find("ControlsLegendStrip") == null)
            {
                GameObject stripObj = new GameObject("ControlsLegendStrip", typeof(RectTransform), typeof(Image));
                stripObj.transform.SetParent(transform, false);
                RectTransform sRt = stripObj.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0.5f, 0f);
                sRt.anchorMax = new Vector2(0.5f, 0f);
                sRt.pivot = new Vector2(0.5f, 0f);
                sRt.anchoredPosition = new Vector2(0f, 10f);
                sRt.sizeDelta = new Vector2(820f, 30f);
                Image sBg = stripObj.GetComponent<Image>();
                sBg.color = new Color(0.05f, 0.08f, 0.14f, 0.80f);
                sBg.raycastTarget = false;

                GameObject stObj = new GameObject("LegendText", typeof(RectTransform), typeof(TextMeshProUGUI));
                stObj.transform.SetParent(stripObj.transform, false);
                RectTransform stRt = stObj.GetComponent<RectTransform>();
                stRt.anchorMin = Vector2.zero;
                stRt.anchorMax = Vector2.one;
                stRt.offsetMin = new Vector2(10f, 2f);
                stRt.offsetMax = new Vector2(-10f, -2f);
                TextMeshProUGUI sTmp = stObj.GetComponent<TextMeshProUGUI>();
                if (sTmp.font == null && timerText != null) sTmp.font = timerText.font;
                sTmp.text = "[WASD] Drive  |  [SHIFT] Nitro  |  [SPACE] Drift +$10  |  [H] Horn Scare  |  [ESC] Pause";
                sTmp.fontSize = 15;
                sTmp.fontStyle = FontStyles.Bold;
                sTmp.alignment = TextAlignmentOptions.Center;
                sTmp.color = new Color(0.86f, 0.92f, 0.98f, 0.95f);
                sTmp.raycastTarget = false;
            }

            if (passengerCardRoot == null)
            {
                passengerCardRoot = new GameObject("LivePassengerCard", typeof(RectTransform), typeof(Image));
                passengerCardRoot.transform.SetParent(transform, false);
                RectTransform pcRt = passengerCardRoot.GetComponent<RectTransform>();
                pcRt.anchorMin = new Vector2(0f, 1f);
                pcRt.anchorMax = new Vector2(0f, 1f);
                pcRt.pivot = new Vector2(0f, 1f);
                pcRt.anchoredPosition = new Vector2(24f, -86f);
                pcRt.sizeDelta = new Vector2(330f, 70f);
                Image pcBg = passengerCardRoot.GetComponent<Image>();
                pcBg.color = new Color(0.06f, 0.09f, 0.16f, 0.88f);
                pcBg.raycastTarget = false;

                GameObject accObj = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
                accObj.transform.SetParent(passengerCardRoot.transform, false);
                RectTransform aRt = accObj.GetComponent<RectTransform>();
                aRt.anchorMin = new Vector2(0f, 0f);
                aRt.anchorMax = new Vector2(0f, 1f);
                aRt.pivot = new Vector2(0f, 0.5f);
                aRt.anchoredPosition = Vector2.zero;
                aRt.sizeDelta = new Vector2(8f, 0f);
                passengerCardAccent = accObj.GetComponent<Image>();
                passengerCardAccent.color = new Color(0.28f, 0.98f, 0.48f, 1f);
                passengerCardAccent.raycastTarget = false;

                GameObject tObj = new GameObject("CardTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                tObj.transform.SetParent(passengerCardRoot.transform, false);
                RectTransform tRt = tObj.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.5f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = new Vector2(18f, 0f);
                tRt.offsetMax = new Vector2(-10f, -6f);
                passengerCardTitle = tObj.GetComponent<TextMeshProUGUI>();
                if (passengerCardTitle.font == null && timerText != null) passengerCardTitle.font = timerText.font;
                passengerCardTitle.fontSize = 17;
                passengerCardTitle.fontStyle = FontStyles.Bold;
                passengerCardTitle.alignment = TextAlignmentOptions.Left;
                passengerCardTitle.color = Color.white;
                passengerCardTitle.raycastTarget = false;

                GameObject subObj = new GameObject("CardSub", typeof(RectTransform), typeof(TextMeshProUGUI));
                subObj.transform.SetParent(passengerCardRoot.transform, false);
                RectTransform subRt = subObj.GetComponent<RectTransform>();
                subRt.anchorMin = new Vector2(0f, 0f);
                subRt.anchorMax = new Vector2(1f, 0.52f);
                subRt.offsetMin = new Vector2(18f, 6f);
                subRt.offsetMax = new Vector2(-10f, 0f);
                passengerCardSub = subObj.GetComponent<TextMeshProUGUI>();
                if (passengerCardSub.font == null && timerText != null) passengerCardSub.font = timerText.font;
                passengerCardSub.fontSize = 14;
                passengerCardSub.alignment = TextAlignmentOptions.Left;
                passengerCardSub.color = new Color(0.84f, 0.90f, 0.98f, 1f);
                passengerCardSub.raycastTarget = false;
                passengerCardRoot.SetActive(false);
            }
        }

        private void ShowLevelBriefingHint()
        {
            int lvl = GetCurrentLevelNumber();
            if (lvl == 1)
            {
                ShowTransientHint("LEVEL 1: MORNING SUBURBS — Watch for [SAFE] Grandma (+$45 smooth bonus) & [H] Horn Scare!", 5.2f);
            }
            else if (lvl == 2)
            {
                ShowTransientHint("LEVEL 2: DOWNTOWN RUSH — [VIP] Rush & [HOT] Getaway fares! Honk [H] to clear crosswalks.", 5.2f);
            }
            else
            {
                ShowTransientHint("LEVEL 3: NIGHT DISTRICT — Smart police, heavy traffic & high-stakes [HOT] Getaway chases!", 5.2f);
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
            string badge = PassengerManager.GetTraitBadge(trait);
            Color accent = passengerManager.GetActiveZoneColor();
            if (passengerCardAccent != null) passengerCardAccent.color = accent;
            passengerCardTitle.color = accent;

            string stateLabel = passengerManager.HasPassenger ? "ONBOARD" : "WAITING";
            switch (trait)
            {
                case PassengerTrait.NervousGrandma:
                    passengerCardTitle.text = $"{stateLabel}: {badge} GRANDMA";
                    int safeKmh = Mathf.RoundToInt(passengerManager.GrandmaSafeSpeedLimit * 12f);
                    passengerCardSub.text = passengerManager.HasPassenger
                        ? (passengerManager.IsGrandmaSmoothIntact ? $"Under {safeKmh} KM/H -> +$45 Bonus ON" : "Smooth bonus lost — finish drop-off")
                        : $"Gentle ride (<{safeKmh} KM/H) -> +$45!";
                    break;
                case PassengerTrait.ThrillVip:
                    passengerCardTitle.text = $"{stateLabel}: {badge} RUSH VIP";
                    passengerCardSub.text = passengerManager.HasPassenger
                        ? $"$120 base  |  Stunts: ${passengerManager.FareStuntCashEarned}/${passengerManager.MaxStuntCashPerFare}"
                        : "Short timer, $120 base + stunt tips!";
                    break;
                case PassengerTrait.GetawaySuspect:
                    passengerCardTitle.text = $"{stateLabel}: {badge} GETAWAY";
                    passengerCardSub.text = passengerManager.HasPassenger
                        ? "Evade police! 1s catch = -$60 BUSTED"
                        : "$180 payout — triggers police chase!";
                    break;
                default:
                    passengerCardTitle.text = $"{stateLabel}: {badge} COMMUTER";
                    passengerCardSub.text = passengerManager.HasPassenger
                        ? $"$75 base  |  Stunts: ${passengerManager.FareStuntCashEarned}/${passengerManager.MaxStuntCashPerFare}"
                        : "Stop in green zone to board ($75)";
                    break;
            }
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
            ShowTransientHint(message, message.Contains("STUNT") || message.Contains("NEAR") || message.Contains("DRIFT") ? 2.4f : 4.5f);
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

        private void EnsureSubtleVignette()
        {
            if (transform.Find("SubtleHudVignette") != null) return;
            const int size = 64;
            vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Projector-safe subtle edge darkening only (0 in center, max 0.24 at far corners)
                    float alpha = Mathf.Clamp01((dist - 0.72f) / 0.70f) * 0.24f;
                    px[y * size + x] = new Color(0.03f, 0.05f, 0.10f, alpha);
                }
            }
            vignetteTexture.SetPixels(px);
            vignetteTexture.Apply();
            vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);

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
            img.raycastTarget = false;
        }

        private Sprite BuildEdgeArrowSprite()
        {
            const int size = 32;
            edgeArrowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            edgeArrowTexture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                float halfWidth = (1f - ny) * 0.44f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f);
                    pixels[y * size + x] = nx <= halfWidth && ny >= 0.08f
                        ? Color.white
                        : Color.clear;
                }
            }
            edgeArrowTexture.SetPixels(pixels);
            edgeArrowTexture.Apply();
            return Sprite.Create(edgeArrowTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        private void UpdateObjectiveStatus()
        {
            if (objectiveStatusText == null) return;
            if (passengerManager == null) passengerManager = UnityCompat.FindFirst<PassengerManager>();
            if (passengerManager == null || passengerManager.ActiveTarget == null)
            {
                objectiveStatusText.text = "";
                if (patienceBarRoot != null) patienceBarRoot.SetActive(false);
                return;
            }

            if (passengerManager.HasPassenger)
            {
                int sec = Mathf.CeilToInt(passengerManager.DeliveryTimeRemaining);
                PassengerTrait trait = passengerManager.CurrentTrait;
                string badge = PassengerManager.GetTraitBadge(trait);
                switch (trait)
                {
                    case PassengerTrait.NervousGrandma:
                        string bonusTag = passengerManager.IsGrandmaSmoothIntact ? "SMOOTH BONUS ON" : "DRIVE CAREFULLY";
                        objectiveStatusText.text = $"{badge} GRANDMA DROP-OFF ({sec}s) — {bonusTag}";
                        objectiveStatusText.color = new Color(0.84f, 0.68f, 1f, 1f);
                        break;
                    case PassengerTrait.ThrillVip:
                        objectiveStatusText.text = $"{badge} VIP DROP-OFF AT GOLD BAY ({sec}s)";
                        objectiveStatusText.color = new Color(1f, 0.86f, 0.20f, 1f);
                        break;
                    case PassengerTrait.GetawaySuspect:
                        objectiveStatusText.text = $"{badge} EVADE POLICE TO RED BAY ({sec}s)";
                        objectiveStatusText.color = new Color(1f, 0.34f, 0.38f, 1f);
                        break;
                    default:
                        objectiveStatusText.text = $"{badge} DROP OFF AT CYAN BAY ({sec}s)";
                        objectiveStatusText.color = new Color(0.22f, 0.92f, 1f, 1f);
                        break;
                }

                if (patienceBarRoot != null && patienceBarFill != null)
                {
                    patienceBarRoot.SetActive(true);
                    float norm = passengerManager.DeliveryPatienceNormalized;
                    patienceBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
                    patienceBarFill.color = norm <= 0.25f
                        ? new Color(0.96f, 0.24f, 0.24f, 1f)
                        : (norm <= 0.55f ? new Color(0.98f, 0.78f, 0.18f, 1f) : new Color(0.22f, 0.92f, 0.45f, 1f));
                }
            }
            else
            {
                float bp = passengerManager.BoardingProgress;
                if (bp > 0.01f)
                {
                    objectiveStatusText.text = $"BOARDING PASSENGER... {Mathf.RoundToInt(bp * 100f)}%";
                    objectiveStatusText.color = new Color(1f, 0.92f, 0.22f, 1f);
                    if (patienceBarRoot != null && patienceBarFill != null)
                    {
                        patienceBarRoot.SetActive(true);
                        patienceBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(bp), 1f);
                        patienceBarFill.color = new Color(0.28f, 0.98f, 0.48f, 1f);
                    }
                }
                else
                {
                    PassengerTrait trait = passengerManager.CurrentTrait;
                    string badge = PassengerManager.GetTraitBadge(trait);
                    switch (trait)
                    {
                        case PassengerTrait.NervousGrandma:
                            objectiveStatusText.text = $"{badge} GRANDMA WAITING (STOP IN LAVENDER ZONE)";
                            objectiveStatusText.color = new Color(0.84f, 0.68f, 1f, 1f);
                            break;
                        case PassengerTrait.ThrillVip:
                            objectiveStatusText.text = $"{badge} VIP PASSENGER! (STOP IN GOLD ZONE)";
                            objectiveStatusText.color = new Color(1f, 0.86f, 0.20f, 1f);
                            break;
                        case PassengerTrait.GetawaySuspect:
                            objectiveStatusText.text = $"{badge} GETAWAY SUSPECT! (STOP IN RED ZONE)";
                            objectiveStatusText.color = new Color(1f, 0.34f, 0.38f, 1f);
                            break;
                        default:
                            objectiveStatusText.text = $"{badge} PICK UP PASSENGER (STOP IN GREEN ZONE)";
                            objectiveStatusText.color = new Color(0.28f, 0.98f, 0.48f, 1f);
                            break;
                    }
                    if (patienceBarRoot != null) patienceBarRoot.SetActive(false);
                }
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
            if (cachedPatrols == null || cachedPatrols.Length == 0)
            {
                if (wanted <= 0)
                {
                    if (pursuitBadgeRoot.activeSelf) pursuitBadgeRoot.SetActive(false);
                    return;
                }
            }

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

            pursuitBadgeRoot.SetActive(true);
            if (anyChasing || wanted > 0)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 14f);
                pursuitBadgeBg.color = new Color(0.75f * pulse, 0.12f, 0.14f, 0.92f);
                pursuitBadgeText.color = Color.white;
                string stars = wanted > 0 ? " " + new string('*', wanted) : "";
                pursuitBadgeText.text = (anyChasing ? "PURSUIT!" : "WANTED") + stars;
            }
            else if (anySpotted)
            {
                pursuitBadgeBg.color = new Color(0.68f, 0.45f, 0.08f, 0.88f);
                pursuitBadgeText.color = new Color(1f, 0.92f, 0.45f, 1f);
                pursuitBadgeText.text = "SPOTTED";
            }
            else
            {
                pursuitBadgeBg.color = new Color(0.10f, 0.22f, 0.16f, 0.80f);
                pursuitBadgeText.color = new Color(0.45f, 0.95f, 0.62f, 1f);
                pursuitBadgeText.text = "CLEAR";
            }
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
                GameManager.Instance.OnLevelWon += ShowWinScreen;
                GameManager.Instance.OnLevelLost += ShowGameOverScreen;

                UpdateTimer(GameManager.Instance.TimeRemaining);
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

            if (passengerManager != null)
            {
                passengerManager.OnTraitHintTriggered -= HandleTraitHint;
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
            SaveManager saveMgr = SaveManager.EnsureInstance();
            int stars = saveMgr != null
                ? saveMgr.RecordLevelWin(levelNum, lastFare, lastQuota)
                : 1;

            if (winSummaryText != null)
            {
                string starDisplay = new string('*', stars) + new string('-', Mathf.Max(0, 3 - stars));
                int bestFare = SaveManager.Instance != null ? SaveManager.Instance.GetBestFare(levelNum) : lastFare;
                GameManager gm = GameManager.Instance;
                int rem = gm != null ? Mathf.Max(0, Mathf.CeilToInt(gm.TimeRemaining)) : 0;
                int baseFares = gm != null ? gm.BaseFares : lastFare;
                int tips = gm != null ? gm.TotalTips : 0;
                int stunts = gm != null ? gm.StuntEarnings : 0;
                int penalties = gm != null ? gm.TotalPenalties : 0;
                int dmg = gm != null ? Mathf.RoundToInt(gm.DamageTaken) : 0;
                string starHint = stars >= 3
                    ? "MAX STARS!"
                    : (stars == 2 ? $"3* at ${Mathf.CeilToInt(lastQuota * 1.5f)}" : $"2* at ${Mathf.CeilToInt(lastQuota * 1.25f)}");

                string headline = BuildShiftWinHeadline(gm, stars);
                string stuntPart = stunts > 0 ? $"  |  Stunts: +${stunts}" : "";

                winSummaryText.text =
                    $"<color=#FFDB38><b>\"{headline}\"</b></color>\n" +
                    $"Fare: ${lastFare} / ${lastQuota}  (Best: ${bestFare})\n" +
                    $"Base: ${baseFares}  |  Tips: +${tips}{stuntPart}  |  Penalties: -${penalties}\n" +
                    $"Damage: {dmg} HP  |  Time Left: {rem / 60:00}:{rem % 60:00}  |  Stars: {starDisplay} ({starHint})";
            }

            AudioManager.Instance?.PlayCash();
            if (winPanel != null) winPanel.SetActive(true);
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
            Time.timeScale = 0f;
            SceneFlowManager.UpdateCursorState(true);
            if (gameOverReasonText != null)
            {
                GameManager gm = GameManager.Instance;
                int baseFares = gm != null ? gm.BaseFares : lastFare;
                int tips = gm != null ? gm.TotalTips : 0;
                int penalties = gm != null ? gm.TotalPenalties : 0;
                int dmg = gm != null ? Mathf.RoundToInt(gm.DamageTaken) : 0;
                string headline = BuildGameOverHeadline(gm, reason);
                gameOverReasonText.text =
                    $"<color=#FFDB38><b>\"{headline}\"</b></color>\n" +
                    $"{reason}\n" +
                    $"Fare: ${lastFare} / ${lastQuota}  (Base: ${baseFares} | Tips: +${tips})\n" +
                    $"Penalties: -${penalties}  |  Damage: {dmg} HP";
            }
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }
    }
}
