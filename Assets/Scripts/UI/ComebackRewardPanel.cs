using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class ComebackRewardPanel : MonoBehaviour
    {
        [SerializeField] private ComebackRewardService comebackService;
        [SerializeField] private RewardFlyAnimation rewardFlyAnimation;

        [Header("Fonts")]
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset bodyFontAsset;

        [Header("Optional Sprites")]
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite pillSprite;

        private GameObject panelRoot;
        private TMP_Text awayDurationText;
        private TMP_Text coinsText;
        private TMP_Text energyText;
        private TMP_Text materialsText;
        private Button claimButton;

        private bool claiming;

        private void Awake()
        {
            EnsureUI();
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void Start()
        {
            if (comebackService == null)
                comebackService = FindAnyObjectByType<ComebackRewardService>();
            if (rewardFlyAnimation == null)
                rewardFlyAnimation = GetComponent<RewardFlyAnimation>() ?? FindAnyObjectByType<RewardFlyAnimation>();

            if (comebackService != null)
            {
                comebackService.ComebackRewardAvailable += ShowOffer;
                if (comebackService.HasPendingReward)
                    ShowOffer(comebackService.PendingOffer);
            }
        }

        private void OnDestroy()
        {
            if (comebackService != null)
                comebackService.ComebackRewardAvailable -= ShowOffer;
        }

        public void ShowOffer(ComebackRewardOffer offer)
        {
            EnsureUI();
            claiming = false;
            if (claimButton != null) claimButton.interactable = true;

            string awayLabel = offer.AwayHours >= 48.0
                ? $"{Mathf.FloorToInt((float)(offer.AwayHours / 24.0))} days"
                : $"{Mathf.FloorToInt((float)offer.AwayHours)} hours";

            if (awayDurationText != null)
                awayDurationText.text = $"You were away for {awayLabel}.\nYour resort stayed completely safe — zero progress lost!";

            if (coinsText != null)
                coinsText.text = $"+{offer.Coins:N0} Coins";
            if (energyText != null)
                energyText.text = $"+{offer.Energy} Energy";
            if (materialsText != null)
                materialsText.text = $"+{offer.Materials} Materials";

            if (panelRoot != null)
            {
                panelRoot.transform.SetAsLastSibling();
                panelRoot.SetActive(true);
            }
        }

        private void OnClaimClicked()
        {
            if (claiming) return;
            claiming = true;
            if (claimButton != null) claimButton.interactable = false;

            if (comebackService != null)
                comebackService.ClaimReward();

            if (rewardFlyAnimation == null)
            {
                if (panelRoot != null) panelRoot.SetActive(false);
                return;
            }

            rewardFlyAnimation.Play(
                coinsText != null ? coinsText.rectTransform : null,
                energyText != null ? energyText.rectTransform : null,
                null,
                () =>
                {
                    if (panelRoot != null) panelRoot.SetActive(false);
                });
        }

        private void ResolveFonts(Canvas canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont)
        {
            headerFont = titleFontAsset;
            bodyFont = bodyFontAsset;
            if (headerFont == null && canvas != null)
            {
                TMP_Text existing = canvas.GetComponentInChildren<TMP_Text>(true);
                if (existing != null && existing.font != null)
                    headerFont = existing.font;
            }
            if (bodyFont == null) bodyFont = headerFont;
            if (headerFont == null) headerFont = bodyFont;
        }

        private void EnsureUI()
        {
            if (panelRoot != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            ResolveFonts(canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

            Color teal = new Color(0.06f, 0.30f, 0.36f, 1f);
            Color orange = new Color(0.98f, 0.45f, 0.22f, 1f);
            Color green = new Color(0.08f, 0.65f, 0.34f, 1f);
            Color blue = new Color(0.02f, 0.56f, 0.85f, 1f);
            Color brown = new Color(0.71f, 0.33f, 0.04f, 1f);
            Color mutedText = new Color(0.35f, 0.38f, 0.42f, 1f);

            panelRoot = new GameObject("ComebackRewardOverlay", typeof(RectTransform), typeof(Image));
            panelRoot.transform.SetParent(canvas.transform, false);
            RectTransform rootRt = panelRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            panelRoot.GetComponent<Image>().color = new Color(0.04f, 0.14f, 0.20f, 0.74f);

            GameObject card = CreateBox(panelRoot.transform, "ComebackCard", Vector2.zero, new Vector2(640f, 470f), Color.white, cardSprite);

            CreateLabel(card.transform, "Title", "WELCOME BACK!", 38, new Vector2(0f, 178f), new Vector2(580f, 54f), teal, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            awayDurationText = CreateLabel(card.transform, "AwayText", "Welcome back to your resort!", 21, new Vector2(0f, 108f), new Vector2(560f, 68f), mutedText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Center);

            GameObject rewardsBox = CreateBox(card.transform, "RewardsBox", new Vector2(0f, -18f), new Vector2(520f, 156f), new Color(0.95f, 0.96f, 0.98f, 1f), cardSprite);
            coinsText = CreateLabel(rewardsBox.transform, "Coins", "+250 Coins", 27, new Vector2(0f, 44f), new Vector2(460f, 38f), green, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            energyText = CreateLabel(rewardsBox.transform, "Energy", "+20 Energy", 27, new Vector2(0f, 0f), new Vector2(460f, 38f), blue, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            materialsText = CreateLabel(rewardsBox.transform, "Materials", "+2 Materials", 27, new Vector2(0f, -44f), new Vector2(460f, 38f), brown, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);

            GameObject btnObj = CreateBox(card.transform, "ClaimOneTapButton", new Vector2(0f, -162f), new Vector2(360f, 74f), orange, pillSprite != null ? pillSprite : cardSprite);
            claimButton = btnObj.AddComponent<Button>();
            claimButton.targetGraphic = btnObj.GetComponent<Image>();
            claimButton.onClick.AddListener(OnClaimClicked);
            CreateLabel(btnObj.transform, "BtnText", "CLAIM REWARD", 26, Vector2.zero, new Vector2(330f, 56f), Color.white, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0.001f ? Image.Type.Sliced : Image.Type.Simple;
            return go;
        }

        private static TMP_Text CreateLabel(Transform parent, string name, string text, int fontSize, Vector2 pos, Vector2 size, Color color, TMP_FontAsset font, FontStyles style, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}