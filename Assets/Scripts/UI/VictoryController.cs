using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TaxiRush2D
{
    /// <summary>
    /// Owner: Fares Sellami
    /// Displays the Congratulations / All-Districts-Complete celebration screen (VictoryCongrats.unity).
    /// </summary>
    public class VictoryController : MonoBehaviour
    {
        private void Start()
        {
            Time.timeScale = 1f;
            SaveManager.EnsureInstance();
            SceneFlowManager.UpdateCursorState(true);
            AudioManager.Instance?.PlayMenuBGM();
            AudioManager.Instance?.PlayCash(3);

            EnsureEventSystem();
            BuildVictoryUI();
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }
        }

        private void BuildVictoryUI()
        {
            GameObject canvasObj = new GameObject("VictoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Dark city-night backdrop
            GameObject bgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(canvasObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgObj.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 1f);

            // Gold-bordered celebration card
            GameObject cardObj = new GameObject("CongratsCard", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(canvasObj.transform, false);
            RectTransform cRt = cardObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = new Vector2(0f, 20f);
            cRt.sizeDelta = new Vector2(820f, 560f);

            Image cardImg = cardObj.GetComponent<Image>();
            cardImg.sprite = ProceduralUiSprites.GetRoundedCardSprite(
                new Color(0.98f, 0.80f, 0.18f, 1f),
                new Color(0.10f, 0.14f, 0.22f, 0.98f));
            cardImg.type = Image.Type.Sliced;
            cardImg.color = Color.white;

            // Header banner
            CreateText(cardObj.transform, "Title", "CONGRATULATIONS!", 54, FontStyles.Bold,
                new Color(1f, 0.86f, 0.24f, 1f), new Vector2(0f, 210f), new Vector2(760f, 70f));

            CreateText(cardObj.transform, "Subtitle", "ALL 3 CITY DISTRICTS CONQUERED — CITY LEGEND!", 22, FontStyles.Bold,
                new Color(0.32f, 0.90f, 0.98f, 1f), new Vector2(0f, 154f), new Vector2(760f, 36f));

            // 3 large gold stars
            for (int i = 0; i < 3; i++)
            {
                GameObject sObj = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Image));
                sObj.transform.SetParent(cardObj.transform, false);
                RectTransform sRt = sObj.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0.5f, 0.5f);
                sRt.anchorMax = new Vector2(0.5f, 0.5f);
                sRt.anchoredPosition = new Vector2((i - 1) * 86f, 88f);
                sRt.sizeDelta = new Vector2(64f, 64f);
                Image sImg = sObj.GetComponent<Image>();
                sImg.sprite = ProceduralUiSprites.GetStarSprite(true);
                sImg.raycastTarget = false;
            }

            // Career summary from SaveManager
            SaveManager sm = SaveManager.Instance;
            int totalStars = sm != null ? sm.GetTotalStars() : 0;
            int maxStars = sm != null ? sm.GetMaxPossibleStars() : 9;
            int l1Fare = sm != null ? sm.GetBestFare(1) : 0;
            int l2Fare = sm != null ? sm.GetBestFare(2) : 0;
            int l3Fare = sm != null ? sm.GetBestFare(3) : 0;
            int l1Stars = sm != null ? sm.GetBestStars(1) : 0;
            int l2Stars = sm != null ? sm.GetBestStars(2) : 0;
            int l3Stars = sm != null ? sm.GetBestStars(3) : 0;

            string summary =
                $"<b>Career Stars: {totalStars} / {maxStars}</b>\n\n" +
                $"Level 1 (Morning Suburbs):  Best ${l1Fare}   •   {l1Stars}/3 Stars\n" +
                $"Level 2 (Downtown Rush):     Best ${l2Fare}   •   {l2Stars}/3 Stars\n" +
                $"Level 3 (Night District):        Best ${l3Fare}   •   {l3Stars}/3 Stars";

            TMP_Text sumTxt = CreateText(cardObj.transform, "Summary", summary, 22, FontStyles.Normal,
                new Color(0.93f, 0.96f, 1f, 1f), new Vector2(0f, -48f), new Vector2(720f, 160f));
            sumTxt.lineSpacing = 8f;

            // Buttons
            CreateButton(cardObj.transform, "MainMenuBtn", "Back to Main Menu", new Vector2(-150f, -196f), new Vector2(260f, 54f),
                new Color(0.18f, 0.58f, 0.30f, 1f), () =>
                {
                    AudioManager.Instance?.PlayButtonClick();
                    SceneManager.LoadScene("MainMenu");
                });

            CreateButton(cardObj.transform, "ReplayL3Btn", "Replay Night District", new Vector2(150f, -196f), new Vector2(260f, 54f),
                new Color(0.22f, 0.32f, 0.48f, 1f), () =>
                {
                    AudioManager.Instance?.PlayButtonClick();
                    SceneManager.LoadScene("Level3_Night");
                });
        }

        private TMP_Text CreateText(Transform parent, string name, string text, float size, FontStyles style, Color color, Vector2 pos, Vector2 boxSize)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = boxSize;

            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.sprite = ProceduralUiSprites.GetRoundedCardSprite(new Color(1f, 1f, 1f, 0.25f), bgColor);
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(onClick);

            CreateText(btnObj.transform, "Label", label, 20, FontStyles.Bold, Color.white, Vector2.zero, size);
        }
    }
}
