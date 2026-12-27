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

        private GameObject audioSettingsModal;
        private GameObject resetConfirmModal;
        private GameObject generatedControlsModal;
        private Slider masterVolSlider;
        private Slider musicVolSlider;
        private Slider sfxVolSlider;
        private TMP_Text masterVolValue;
        private TMP_Text musicVolValue;
        private TMP_Text sfxVolValue;
        private TMP_FontAsset cachedFont;

        private static readonly string[] LevelNames =
        {
            "MORNING SUBURBS",
            "DOWNTOWN RUSH",
            "NIGHT DISTRICT"
        };

        private static readonly string[] LevelSpecialties =
        {
            "Wide Suburbs | Smooth Rides",
            "Tight Blocks | Crosswalks & VIPs",
            "Night Streets | Police & Getaways"
        };

        private Image[][] levelStarIcons;

        private void Start()
        {
            Time.timeScale = 1f;
            SaveManager.EnsureInstance();
            SceneFlowManager.UpdateCursorState(true);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (resetFeedbackText != null) resetFeedbackText.gameObject.SetActive(false);
            AudioManager.Instance?.PlayMenuBGM();
            if (levelStatusTexts != null && levelStatusTexts.Length > 0 && levelStatusTexts[0] != null)
            {
                cachedFont = levelStatusTexts[0].font;
            }
            EnsureResponsiveMenuScaler();
            ApplyPixelOptionBMenuLayout();
            EnsureUnlockAllButton();
            EnsureUtilityButtons();
            RefreshLevelSelectUI();
        }

        /// <summary>
        /// Arranges the existing MainMenu buttons into the 3-card Pixel Option B layout
        /// inside the bolted steel frame on MainMenuBackground.jpg without breaking scene wiring.
        /// </summary>
        private void ApplyPixelOptionBMenuLayout()
        {
            Canvas canvas = FindMenuCanvas();
            if (canvas == null) return;

            // Hide legacy opaque CenterCardBackdrop & duplicate GameTitle (now crisp checkered banner on background art)
            Transform bgTr = canvas.transform.Find("Background");
            if (bgTr != null)
            {
                RectTransform bgRt = bgTr.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.anchorMin = Vector2.zero;
                    bgRt.anchorMax = Vector2.one;
                    bgRt.offsetMin = Vector2.zero;
                    bgRt.offsetMax = Vector2.zero;
                    bgRt.localScale = Vector3.one;
                }
                Image bgImg = bgTr.GetComponent<Image>();
                if (bgImg != null)
                {
                    bgImg.preserveAspect = false;
                    bgImg.color = Color.white;
                }
            }

            foreach (string hideName in new[] { "CenterCardBackdrop", "CenterCard", "GameTitle", "Title" })
            {
                Transform t = canvas.transform.Find(hideName);
                if (t != null) t.gameObject.SetActive(false);
            }

            Transform sub = canvas.transform.Find("Subtitle");
            if (sub == null)
            {
                GameObject subObj = GameObject.Find("Subtitle");
                if (subObj != null) sub = subObj.transform;
            }
            if (sub != null)
            {
                RectTransform srt = sub.GetComponent<RectTransform>();
                srt.SetParent(canvas.transform, false);
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = new Vector2(0f, 188f);
                srt.sizeDelta = new Vector2(820f, 34f);
                TMP_Text stmp = sub.GetComponent<TMP_Text>();
                if (stmp != null)
                {
                    stmp.fontSize = 20;
                    stmp.fontStyle = FontStyles.Bold;
                    stmp.color = new Color(0.95f, 0.90f, 0.65f, 1f);
                    stmp.alignment = TextAlignmentOptions.Center;
                }
            }

            // Re-seat the 3 level buttons as side-by-side illustrated pixel district cards
            float[] cardXs = { -380f, 0f, 380f };
            for (int i = 0; i < levelButtons.Length && i < 3; i++)
            {
                Button btn = levelButtons[i];
                if (btn == null) continue;

                RectTransform rt = btn.GetComponent<RectTransform>();
                rt.SetParent(canvas.transform, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(cardXs[i], -14f);
                rt.sizeDelta = new Vector2(348f, 368f);

                Image bg = btn.GetComponent<Image>();
                if (bg != null)
                {
                    bg.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(0.42f, 0.48f, 0.56f, 1f), new Color(0.14f, 0.17f, 0.22f, 0.98f));
                    bg.type = Image.Type.Sliced;
                    bg.color = Color.white;
                }

                // Add district map preview thumbnail inside top of card
                if (btn.transform.Find("DistrictPreview") == null)
                {
                    Sprite preview = Resources.Load<Sprite>($"UI/Card_L{i + 1}");
                    if (preview != null)
                    {
                        GameObject prevObj = new GameObject("DistrictPreview", typeof(RectTransform), typeof(Image));
                        prevObj.transform.SetParent(btn.transform, false);
                        prevObj.transform.SetAsFirstSibling();
                        RectTransform prt = prevObj.GetComponent<RectTransform>();
                        prt.anchorMin = new Vector2(0f, 0.34f);
                        prt.anchorMax = new Vector2(1f, 1f);
                        prt.offsetMin = new Vector2(12f, 4f);
                        prt.offsetMax = new Vector2(-12f, -12f);
                        Image pImg = prevObj.GetComponent<Image>();
                        pImg.sprite = preview;
                        pImg.preserveAspect = false;
                        pImg.raycastTarget = false;
                    }
                }

                if (i < levelStatusTexts.Length && levelStatusTexts[i] != null)
                {
                    RectTransform trt = levelStatusTexts[i].rectTransform;
                    trt.SetParent(btn.transform, false);
                    trt.anchorMin = new Vector2(0f, 0.14f);
                    trt.anchorMax = new Vector2(1f, 0.35f);
                    trt.offsetMin = new Vector2(10f, 0f);
                    trt.offsetMax = new Vector2(-10f, 0f);
                    levelStatusTexts[i].alignment = TextAlignmentOptions.Center;
                    levelStatusTexts[i].fontSize = 21;
                    levelStatusTexts[i].fontStyle = FontStyles.Bold;
                    levelStatusTexts[i].color = Color.white;
                }
            }

            // Reposition Reset & Quit buttons cleanly into the 4-button bottom bar inside the bolted frame
            PositionBottomBarButton(canvas.transform, "ResetProgressButton", 135f);
            PositionBottomBarButton(canvas.transform, "QuitButton", 405f);
        }

        private void PositionBottomBarButton(Transform canvasTransform, string buttonName, float xPos)
        {
            Button[] allButtons = canvasTransform.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < allButtons.Length; i++)
            {
                if (allButtons[i] != null && allButtons[i].gameObject.name == buttonName)
                {
                    RectTransform rt = allButtons[i].GetComponent<RectTransform>();
                    rt.SetParent(canvasTransform, false);
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(xPos, -290f);
                    rt.sizeDelta = new Vector2(240f, 58f);
                    Image img = allButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.sprite = ProceduralUiSprites.GetPillSprite();
                        img.type = Image.Type.Sliced;
                        img.color = buttonName == "QuitButton"
                            ? new Color(0.86f, 0.36f, 0.36f, 1f)
                            : new Color(0.56f, 0.62f, 0.72f, 1f);
                    }
                    break;
                }
            }
        }

        private void EnsureResponsiveMenuScaler()
        {
            Canvas canvas = FindMenuCanvas();
            if (canvas == null) return;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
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
                    string specialty = i < LevelSpecialties.Length ? LevelSpecialties[i] : "";
                    if (!unlocked)
                    {
                        levelStatusTexts[i].text = $"{title}\n<size=68%><color=#9AA8BC>[LOCKED]</color></size>";
                    }
                    else
                    {
                        levelStatusTexts[i].text = $"{title}\n<size=68%><color=#FDE047>BEST: ${bestFare}</color></size>";
                    }
                }

                if (i < levelButtons.Length && levelButtons[i] != null)
                {
                    EnsureAndUpdateLevelStarIcons(i, levelButtons[i].transform, unlocked ? bestStars : 0, unlocked);
                }
            }
        }

        private void EnsureAndUpdateLevelStarIcons(int index, Transform buttonTransform, int earnedStars, bool unlocked)
        {
            if (levelStarIcons == null || levelStarIcons.Length != levelButtons.Length)
            {
                levelStarIcons = new Image[levelButtons.Length][];
            }

            if (levelStarIcons[index] == null)
            {
                levelStarIcons[index] = new Image[3];
                Transform row = buttonTransform.Find("StarIconsRow");
                GameObject rowObj;
                if (row != null)
                {
                    rowObj = row.gameObject;
                }
                else
                {
                    rowObj = new GameObject("StarIconsRow", typeof(RectTransform));
                    rowObj.transform.SetParent(buttonTransform, false);
                    RectTransform rRt = rowObj.GetComponent<RectTransform>();
                    rRt.anchorMin = new Vector2(0.5f, 0f);
                    rRt.anchorMax = new Vector2(0.5f, 0f);
                    rRt.pivot = new Vector2(0.5f, 0f);
                    rRt.anchoredPosition = new Vector2(0f, 12f);
                    rRt.sizeDelta = new Vector2(114f, 34f);
                }

                for (int s = 0; s < 3; s++)
                {
                    Transform existing = rowObj.transform.Find($"Star_{s}");
                    GameObject sObj = existing != null
                        ? existing.gameObject
                        : new GameObject($"Star_{s}", typeof(RectTransform), typeof(Image));
                    sObj.transform.SetParent(rowObj.transform, false);
                    RectTransform sRt = sObj.GetComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(0f, 0.5f);
                    sRt.anchorMax = new Vector2(0f, 0.5f);
                    sRt.pivot = new Vector2(0.5f, 0.5f);
                    sRt.anchoredPosition = new Vector2(19f + s * 38f, 0f);
                    sRt.sizeDelta = new Vector2(32f, 32f);
                    Image img = sObj.GetComponent<Image>();
                    img.raycastTarget = false;
                    levelStarIcons[index][s] = img;
                }
            }

            for (int s = 0; s < 3; s++)
            {
                if (levelStarIcons[index][s] == null) continue;
                levelStarIcons[index][s].gameObject.SetActive(unlocked);
                levelStarIcons[index][s].sprite = ProceduralUiSprites.GetStarSprite(s < earnedStars);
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
            EnsureResetConfirmModal();
            if (resetConfirmModal != null)
            {
                resetConfirmModal.SetActive(true);
            }
        }

        private void ConfirmResetProgress()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (resetConfirmModal != null) resetConfirmModal.SetActive(false);

            SaveManager.Instance?.ResetAllProgress();
            RefreshLevelSelectUI();

            if (resetFeedbackText != null)
            {
                resetFeedbackText.text = "Saved progress reset!";
                resetFeedbackText.gameObject.SetActive(true);
            }
        }

        private void CancelResetProgress()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (resetConfirmModal != null) resetConfirmModal.SetActive(false);
        }

        public void ToggleControlsPanel()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (controlsPanel != null)
            {
                controlsPanel.SetActive(!controlsPanel.activeSelf);
                return;
            }
            EnsureControlsModal();
            if (generatedControlsModal != null)
            {
                generatedControlsModal.SetActive(!generatedControlsModal.activeSelf);
            }
        }

        public void CloseControlsPanel()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (generatedControlsModal != null) generatedControlsModal.SetActive(false);
        }

        public void ToggleAudioSettings()
        {
            AudioManager.Instance?.PlayButtonClick();
            EnsureAudioSettingsModal();
            if (audioSettingsModal == null) return;

            bool show = !audioSettingsModal.activeSelf;
            audioSettingsModal.SetActive(show);
            if (show && AudioManager.Instance != null)
            {
                if (masterVolSlider != null) masterVolSlider.SetValueWithoutNotify(AudioManager.Instance.MasterVolume);
                if (musicVolSlider != null) musicVolSlider.SetValueWithoutNotify(AudioManager.Instance.MusicVolume);
                if (sfxVolSlider != null) sfxVolSlider.SetValueWithoutNotify(AudioManager.Instance.SfxVolume);
                RefreshAudioValueLabels();
            }
        }

        private Canvas FindMenuCanvas()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = UnityCompat.FindFirst<Canvas>();
            return canvas;
        }

        private void EnsureUtilityButtons()
        {
            Canvas canvas = FindMenuCanvas();
            if (canvas == null) return;

            if (canvas.transform.Find("ControlsMenuButton") == null)
            {
                CreateCenteredBarButton(canvas.transform, "ControlsMenuButton", "CONTROLS", -405f, -290f,
                    new Color(0.56f, 0.62f, 0.72f, 1f), Color.white, ToggleControlsPanel);
            }
            if (canvas.transform.Find("AudioSettingsButton") == null)
            {
                CreateCenteredBarButton(canvas.transform, "AudioSettingsButton", "AUDIO", -135f, -290f,
                    new Color(0.56f, 0.62f, 0.72f, 1f), Color.white, ToggleAudioSettings);
            }
        }

        private Button CreateCenteredBarButton(Transform parent, string name, string label, float xPos, float yPos,
            Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(xPos, yPos);
            rt.sizeDelta = new Vector2(240f, 58f);
            Image img = btnObj.GetComponent<Image>();
            img.sprite = ProceduralUiSprites.GetPillSprite();
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateLabel(btnObj.transform, label, 20, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            return btn;
        }

        private Button CreateCornerButton(Transform parent, string name, string label, Vector2 bottomLeftOffset, Vector2 size,
            Color bgColor, Color textColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = bottomLeftOffset;
            rt.sizeDelta = size;
            btnObj.GetComponent<Image>().color = bgColor;

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateLabel(btnObj.transform, label, 18, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            return btn;
        }

        private GameObject CreateModalBase(string name, string title, Vector2 size)
        {
            Canvas canvas = FindMenuCanvas();
            if (canvas == null) return null;

            GameObject backdrop = new GameObject(name, typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(canvas.transform, false);
            RectTransform bRt = backdrop.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.08f, 0.78f);

            GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(backdrop.transform, false);
            RectTransform pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = size;
            panel.GetComponent<Image>().color = new Color(0.09f, 0.13f, 0.20f, 0.97f);

            TMP_Text header = CreateLabel(panel.transform, title, 28, FontStyles.Bold, new Color(1f, 0.86f, 0.22f, 1f),
                TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f));
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            header.rectTransform.sizeDelta = new Vector2(-32f, 44f);

            backdrop.SetActive(false);
            return backdrop;
        }

        private void EnsureAudioSettingsModal()
        {
            if (audioSettingsModal != null) return;
            audioSettingsModal = CreateModalBase("AudioSettingsModal", "AUDIO SETTINGS", new Vector2(520f, 340f));
            if (audioSettingsModal == null) return;
            Transform panel = audioSettingsModal.transform.Find("Panel");

            AudioManager am = AudioManager.Instance;
            float mVal = am != null ? am.MasterVolume : 1f;
            float bgmVal = am != null ? am.MusicVolume : 1f;
            float sfxVal = am != null ? am.SfxVolume : 1f;

            masterVolSlider = CreateVolumeRow(panel, "Master", 55f, mVal, out masterVolValue, v =>
            {
                AudioManager.Instance?.SetMasterVolume(v);
                RefreshAudioValueLabels();
            });
            musicVolSlider = CreateVolumeRow(panel, "Music", -5f, bgmVal, out musicVolValue, v =>
            {
                AudioManager.Instance?.SetMusicVolume(v);
                RefreshAudioValueLabels();
            });
            sfxVolSlider = CreateVolumeRow(panel, "SFX", -65f, sfxVal, out sfxVolValue, v =>
            {
                AudioManager.Instance?.SetSfxVolume(v);
                RefreshAudioValueLabels();
            });

            CreateModalButton(panel, "CloseAudioBtn", "Close", new Vector2(0f, -126f), new Vector2(170f, 44f),
                new Color(0.24f, 0.34f, 0.48f, 1f), () =>
                {
                    AudioManager.Instance?.PlayButtonClick();
                    audioSettingsModal.SetActive(false);
                });
            RefreshAudioValueLabels();
        }

        private Slider CreateVolumeRow(Transform panel, string label, float yOffset, float initialValue, out TMP_Text valueText,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            TMP_Text lbl = CreateLabel(panel, label, 20, FontStyles.Bold, Color.white, TextAlignmentOptions.Left,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            lbl.rectTransform.anchoredPosition = new Vector2(-180f, yOffset);
            lbl.rectTransform.sizeDelta = new Vector2(110f, 32f);

            GameObject sliderObj = new GameObject($"{label}Slider", typeof(RectTransform), typeof(Slider));
            sliderObj.transform.SetParent(panel, false);
            RectTransform sRt = sliderObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0.5f);
            sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(15f, yOffset);
            sRt.sizeDelta = new Vector2(230f, 22f);

            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.25f);
            bgRt.anchorMax = new Vector2(1f, 0.75f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgObj.GetComponent<Image>().color = new Color(0.18f, 0.24f, 0.34f, 1f);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.25f);
            faRt.anchorMax = new Vector2(1f, 0.75f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fillObj.GetComponent<Image>().color = new Color(0.24f, 0.80f, 0.96f, 1f);

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = Vector2.zero;
            haRt.offsetMax = Vector2.zero;

            GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObj.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleObj.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(20f, 26f);
            Image handleImg = handleObj.GetComponent<Image>();
            handleImg.color = new Color(1f, 0.88f, 0.25f, 1f);

            Slider slider = sliderObj.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.SetValueWithoutNotify(initialValue);
            slider.onValueChanged.AddListener(onChanged);

            valueText = CreateLabel(panel, $"{Mathf.RoundToInt(initialValue * 100f)}%", 18, FontStyles.Bold,
                new Color(0.85f, 0.92f, 1f, 1f), TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            valueText.rectTransform.anchoredPosition = new Vector2(180f, yOffset);
            valueText.rectTransform.sizeDelta = new Vector2(72f, 30f);

            return slider;
        }

        private void RefreshAudioValueLabels()
        {
            if (masterVolValue != null && masterVolSlider != null)
                masterVolValue.text = $"{Mathf.RoundToInt(masterVolSlider.value * 100f)}%";
            if (musicVolValue != null && musicVolSlider != null)
                musicVolValue.text = $"{Mathf.RoundToInt(musicVolSlider.value * 100f)}%";
            if (sfxVolValue != null && sfxVolSlider != null)
                sfxVolValue.text = $"{Mathf.RoundToInt(sfxVolSlider.value * 100f)}%";
        }

        private void EnsureControlsModal()
        {
            if (generatedControlsModal != null) return;
            generatedControlsModal = CreateModalBase("ControlsModal", "CONTROLS", new Vector2(560f, 470f));
            if (generatedControlsModal == null) return;
            Transform panel = generatedControlsModal.transform.Find("Panel");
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
                ("ENTER", "Cash Out  (Once Quota Met)"),
                ("ESC  /  F9", "Pause  /  Unlock All")
            };

            float startY = 128f;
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

                TMP_Text kLbl = CreateLabel(badge.transform, rows[i].key, 15, FontStyles.Bold,
                    new Color(1f, 0.88f, 0.32f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
                kLbl.raycastTarget = false;

                TMP_Text act = CreateLabel(panel, rows[i].action, 17, FontStyles.Normal,
                    new Color(0.94f, 0.96f, 1f, 1f), TextAlignmentOptions.Left,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                act.rectTransform.anchoredPosition = new Vector2(100f, y);
                act.rectTransform.sizeDelta = new Vector2(250f, 28f);
            }

            TMP_Text tip = CreateLabel(panel,
                "<b>Grandma:</b> Stay under safe speed (+$45)   •   <b>Getaway:</b> Evade police ($180)",
                14, FontStyles.Normal, new Color(0.76f, 0.84f, 0.96f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            tip.rectTransform.anchoredPosition = new Vector2(0f, -142f);
            tip.rectTransform.sizeDelta = new Vector2(510f, 34f);

            CreateModalButton(panel, "CloseControlsBtn", "Close", new Vector2(0f, -192f), new Vector2(170f, 42f),
                new Color(0.24f, 0.34f, 0.48f, 1f), CloseControlsPanel);
        }

        private void EnsureResetConfirmModal()
        {
            if (resetConfirmModal != null) return;
            resetConfirmModal = CreateModalBase("ResetConfirmModal", "RESET PROGRESS?", new Vector2(500f, 240f));
            if (resetConfirmModal == null) return;
            Transform panel = resetConfirmModal.transform.Find("Panel");

            TMP_Text body = CreateLabel(panel, "Clear all saved fares, stars, and unlocked districts?\nThis cannot be undone.", 19,
                FontStyles.Normal, new Color(0.92f, 0.94f, 0.98f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            body.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            body.rectTransform.sizeDelta = new Vector2(440f, 80f);

            CreateModalButton(panel, "ConfirmResetBtn", "Confirm Reset", new Vector2(-105f, -76f), new Vector2(180f, 44f),
                new Color(0.80f, 0.18f, 0.20f, 1f), ConfirmResetProgress);
            CreateModalButton(panel, "CancelResetBtn", "Cancel", new Vector2(105f, -76f), new Vector2(180f, 44f),
                new Color(0.26f, 0.34f, 0.46f, 1f), CancelResetProgress);
        }

        private Button CreateModalButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size,
            Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            btnObj.GetComponent<Image>().color = bgColor;

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateLabel(btnObj.transform, label, 18, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            return btn;
        }

        private TMP_Text CreateLabel(Transform parent, string text, float fontSize, FontStyles style, Color color,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (cachedFont != null) tmp.font = cachedFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        public void OnQuitClicked()
        {
            AudioManager.Instance?.PlayButtonClick();
            SceneFlowManager.Instance?.QuitGame();
        }
    }
}
