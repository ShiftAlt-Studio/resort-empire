using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class WaveCompletePanel : MonoBehaviour
    {
        [SerializeField] private WaveRewardService rewardService;
        [SerializeField] private BottleneckDetector bottleneckDetector;
        [SerializeField] private BuildingRegistry buildingRegistry;
        [SerializeField] private WaveSatisfaction waveSatisfaction;

        [Header("Optional UI references (created automatically if empty)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text ratingText;
        [SerializeField] private TMP_Text guestsServedValueText;
        [SerializeField] private TMP_Text satisfactionValueText;
        [SerializeField] private TMP_Text goodNeedsText;
        [SerializeField] private TMP_Text bottleneckHintText;
        [SerializeField] private TMP_Text coinsRewardText;
        [SerializeField] private TMP_Text energyRewardText;
        [SerializeField] private TMP_Text resortValueRewardText;
        [SerializeField] private TMP_Text materialsRewardText;
        [SerializeField] private Button claimRewardsButton;

        [Header("Fonts (separate for headers and card text)")]
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset bodyFontAsset;

        [Header("Project assets (Figma / Sprites)")]
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private bool tintButtonWithOrange = true;
        [SerializeField] private Sprite checkSprite;
        [SerializeField] private Sprite alertSprite;
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Sprite energySprite;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private Sprite filledStarSprite;
        [SerializeField] private Sprite materialsSprite;

        [Header("Icon colors")]
        [SerializeField] private Color filledStarColor = new Color(0.98f, 0.78f, 0.10f, 1f);
        [SerializeField] private Color checkIconColor = new Color(0.10f, 0.68f, 0.36f, 1f);
        [SerializeField] private Color alertIconColor = new Color(0.96f, 0.65f, 0.08f, 1f);
        [SerializeField] private Color coinIconColor = new Color(0.10f, 0.68f, 0.36f, 1f);
        [SerializeField] private Color energyIconColor = new Color(0.08f, 0.56f, 0.92f, 1f);
        [SerializeField] private Color resortValueIconColor = new Color(0.96f, 0.72f, 0.10f, 1f);

        [Header("Reward flight animation")]
        [SerializeField] private RewardFlyAnimation rewardFlyAnimation;
        private bool claiming;

        [SerializeField] private RewardedVideoService rewardedVideoService;
        private Button doubleTipsButton;
        private TMP_Text doubleTipsButtonText;
        private WaveRewardSummary activeSummary;
        private GameObject leftSatObj;

        private readonly List<Image> starCenterFills = new List<Image>(5);
        private readonly List<Image> starRingImages = new List<Image>(5);
        private Image goodIconImg;
        private Image alertIconImg;
        private Image coinIconImg;
        private Image energyIconImg;
        private Image resortValueIconImg;
        private Image materialsIconImg;

        private static readonly GuestNeedType[] AllNeeds =
            (GuestNeedType[])System.Enum.GetValues(typeof(GuestNeedType));

        private void Awake()
        {
            EnsureUI();

            if (claimRewardsButton != null)
                claimRewardsButton.onClick.AddListener(OnClaimClicked);

            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void Start()
        {
            if (rewardService == null)
                rewardService = FindAnyObjectByType<WaveRewardService>();
            if (bottleneckDetector == null)
                bottleneckDetector = FindAnyObjectByType<BottleneckDetector>();
            if (buildingRegistry == null)
                buildingRegistry = FindAnyObjectByType<BuildingRegistry>();
            if (waveSatisfaction == null)
                waveSatisfaction = FindAnyObjectByType<WaveSatisfaction>();
            if (rewardedVideoService == null)
                rewardedVideoService = FindAnyObjectByType<RewardedVideoService>();

            if (rewardService != null)
                rewardService.RewardsGranted += ShowWaveResults;

            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged += HandleStateChanged;

            PrewarmText();
        }
        
        private void PrewarmText()
        {
            const string chars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 +-x%/&!.,:()★";

            if (titleFontAsset != null)
                titleFontAsset.TryAddCharacters(chars, out _);
            if (bodyFontAsset != null && bodyFontAsset != titleFontAsset)
                bodyFontAsset.TryAddCharacters(chars, out _);

            if (panelRoot == null) return;
            foreach (var t in panelRoot.GetComponentsInChildren<TMP_Text>(true))
                t.ForceMeshUpdate(true, true);
        }

        private void OnDestroy()
        {
            if (claimRewardsButton != null)
                claimRewardsButton.onClick.RemoveListener(OnClaimClicked);

            if (rewardService != null)
                rewardService.RewardsGranted -= ShowWaveResults;

            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged -= HandleStateChanged;

            if (doubleTipsButton != null)
                doubleTipsButton.onClick.RemoveListener(OnDoubleTipsClicked);   
        }

        public void ShowWaveResults(WaveRewardSummary summary)
        {
            EnsureUI();
            claiming = false;
            if (claimRewardsButton != null) claimRewardsButton.interactable = true;

            if (waveSatisfaction != null)
            {
                var tmp = waveSatisfaction.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null && tmp.gameObject.name.Contains("WaveSatisfaction"))
                    tmp.gameObject.SetActive(false);
            }
            // SS-198: GameObject.Find scans the whole scene; look it up only while we have no live reference.
            if (leftSatObj == null)
                leftSatObj = GameObject.Find("WaveSatisfactionText");
            if (leftSatObj != null) leftSatObj.SetActive(false);

            if (titleText != null)
                titleText.text = "WAVE COMPLETE!";

            UpdateRatingStars(summary.Rating);

            if (guestsServedValueText != null)
                guestsServedValueText.text = $"{summary.GuestsServed}/{summary.TotalWaveUnits}";

            if (satisfactionValueText != null)
                satisfactionValueText.text = $"{summary.SatisfactionPercent:F0}%";

            BuildPerformanceNotes(out string okSummary, out string issueSummary);

            if (goodNeedsText != null)
                goodNeedsText.text = okSummary;

            if (bottleneckHintText != null)
                bottleneckHintText.text = issueSummary;

            if (coinsRewardText != null)
                coinsRewardText.text = $"+{summary.CoinsGranted:N0} Coins";

            if (energyRewardText != null)
                energyRewardText.text = $"+{summary.EnergyGranted} Energy";

            if (resortValueRewardText != null)
                resortValueRewardText.text = $"+{summary.ResortValueGranted} Resort Value";

            activeSummary = summary;
            bool canDouble = rewardedVideoService != null &&
                             summary.CoinsGranted > 0 &&
                             rewardedVideoService.CanOffer(RewardedAdPlacement.DoubleTips, out _);

            if (doubleTipsButton != null)
            {
                doubleTipsButton.gameObject.SetActive(canDouble);
                doubleTipsButton.interactable = canDouble;
                if (doubleTipsButtonText != null)
                    doubleTipsButtonText.text = $"2x TIPS (+{summary.CoinsGranted:N0}) - AD";
            }

            UpdateBottomButtonsLayout(canDouble);

            bool hasMaterials = summary.MaterialsGranted > 0;
            if (materialsRewardText != null)
            {
                materialsRewardText.text = $"+{summary.MaterialsGranted} Materials";
                materialsRewardText.gameObject.SetActive(hasMaterials);
            }
            if (materialsIconImg != null)
                materialsIconImg.gameObject.SetActive(hasMaterials && materialsIconImg.sprite != null);

            if (panelRoot != null)
                panelRoot.SetActive(true);
        }

        private void UpdateRatingStars(WaveRating rating)
        {
            int litCount = WaveRatingCalculator.ToStarCount(rating);

            for (int i = 0; i < 5; i++)
            {
                bool earned = i < litCount;

                if (i < starCenterFills.Count && starCenterFills[i] != null)
                {
                    Image centerFill = starCenterFills[i];
                    centerFill.sprite = filledStarSprite != null ? filledStarSprite : ResortEmpire.Fx.FxKit.Star;
                    centerFill.gameObject.SetActive(earned);
                    centerFill.color = filledStarColor;
                }

                if (i < starRingImages.Count && starRingImages[i] != null)
                {
                    Image ringImg = starRingImages[i];
                    if (starSprite != null) ringImg.sprite = starSprite;
                    ringImg.color = earned ? filledStarColor : Color.white;
                }
            }

            if (ratingText != null)
                ratingText.text = $"{litCount}/5 ★";
        }

        private void BuildPerformanceNotes(out string okLine, out string bottleneckLine)
        {
            var goodNeeds = new List<string>();
            var issueNeeds = new List<string>();

            foreach (GuestNeedType need in AllNeeds)
            {
                if (GameState.Instance != null && !GameState.Instance.IsNeedUnlocked(need))
                    continue;

                bool isBottleneck = bottleneckDetector != null &&
                                    bottleneckDetector.HadBottleneckThisWave(need);

                if (isBottleneck)
                {
                    Building b = buildingRegistry != null ? buildingRegistry.GetBuildingForNeed(need) : null;
                    string label = b != null ? b.Type.ToString() : need.ToString();
                    issueNeeds.Add(label);
                }
                else if (bottleneckDetector != null)
                {
                    goodNeeds.Add(need.ToString());
                }
            }

            okLine = bottleneckDetector == null
                ? "Performance data unavailable"
                : goodNeeds.Count > 0
                ? $"{string.Join(" & ", goodNeeds)} went great!"
                : "All service lines processed";

            bottleneckLine = bottleneckDetector == null
                ? "Bottleneck data unavailable"
                : issueNeeds.Count > 0
                ? $"{string.Join(", ", issueNeeds)} capacity needs improvement"
                : "No major bottlenecks detected";
        }

        private void OnDoubleTipsClicked()
        {
            if (claiming || rewardedVideoService == null) return;
            if (doubleTipsButton != null) doubleTipsButton.interactable = false;
            if (claimRewardsButton != null) claimRewardsButton.interactable = false;

            rewardedVideoService.RequestWatchAd(RewardedAdPlacement.DoubleTips, outcome =>
            {
                if (claimRewardsButton != null && !claiming)
                    claimRewardsButton.interactable = true;

                if (outcome.Outcome == RewardedAdOutcome.Completed)
                {
                    int doubledTotal = activeSummary.CoinsGranted + outcome.CoinsGranted;
                    if (coinsRewardText != null)
                        coinsRewardText.text = $"+{doubledTotal:N0} Coins (2x!)";
                    if (doubleTipsButton != null)
                        doubleTipsButton.gameObject.SetActive(false);

                    UpdateBottomButtonsLayout(false);
                }
                else
                {
                    if (doubleTipsButton != null && !claiming)
                        doubleTipsButton.interactable = true;
                }
            });
        }

        private void OnClaimClicked()
        {
            if (claiming) return;
            if (rewardService != null && !rewardService.HasUnclaimedRewards) return;

            claiming = true;
            if (claimRewardsButton != null) claimRewardsButton.interactable = false;
            if (doubleTipsButton != null) doubleTipsButton.interactable = false;

            if (rewardFlyAnimation == null)
                rewardFlyAnimation = GetComponent<RewardFlyAnimation>();

            if (rewardFlyAnimation == null)
            {
                FinishClaim();
                return;
            }

            rewardFlyAnimation.Play(
                coinsRewardText != null ? coinsRewardText.rectTransform : null,
                energyRewardText != null ? energyRewardText.rectTransform : null,
                resortValueRewardText != null ? resortValueRewardText.rectTransform : null,
                FinishClaim);
        }

        private void UpdateBottomButtonsLayout(bool showDoubleTips)
        {
            if (claimRewardsButton == null) return;
            RectTransform claimRt = claimRewardsButton.GetComponent<RectTransform>();
            if (claimRt != null)
                claimRt.anchoredPosition = new Vector2(showDoubleTips ? -235f : 0f, -330f);
        }

        private void FinishClaim()
        {
            if (panelRoot != null) panelRoot.SetActive(false);

            if (rewardService != null)
                rewardService.ClaimRewards();
            else if (GameState.Instance != null)
                GameState.Instance.CompleteClaimAndAdvanceWave();
        }

        private void HandleStateChanged(ResortState state)
        {
            if (state != ResortState.WAVE_COMPLETE && panelRoot != null && panelRoot.activeSelf)
                panelRoot.SetActive(false);
        }

        private void ResolveFonts(Canvas canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont)
        {
            headerFont = titleFontAsset;
            bodyFont = bodyFontAsset;

            if (headerFont == null && canvas != null)
            {
                TMP_Text existingText = canvas.GetComponentInChildren<TMP_Text>(true);
                if (existingText != null && existingText.font != null)
                    headerFont = existingText.font;
            }

            if (bodyFont == null)
                bodyFont = headerFont;

            if (headerFont == null)
                headerFont = bodyFont;
        }

        private void EnsureUI()
        {
            if (panelRoot != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            ResolveFonts(canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

            Color brownOutline = new Color(0.24f, 0.12f, 0.05f, 1f);
            Color cardBg = new Color(0.99f, 0.99f, 0.98f, 1f);
            Color greenText = new Color(0.08f, 0.65f, 0.34f, 1f);
            Color blueText = new Color(0.08f, 0.52f, 0.88f, 1f);
            Color goldText = new Color(0.92f, 0.65f, 0.08f, 1f);
            Color materialsText = new Color(0.71f, 0.33f, 0.04f, 1f);
            Color orangeCta = new Color(0.98f, 0.45f, 0.22f, 1f);

            panelRoot = new GameObject("WaveCompleteOverlay", typeof(RectTransform), typeof(Image));
            panelRoot.transform.SetParent(canvas.transform, false);
            RectTransform rootRt = panelRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            panelRoot.GetComponent<Image>().color = new Color(0.04f, 0.14f, 0.20f, 0.48f);

            titleText = CreateLabel(panelRoot.transform, "Title", "WAVE COMPLETE!", 52, new Vector2(0f, 365f), new Vector2(800f, 68f), Color.white, headerFont, FontStyles.Bold);
            CreateStarsRow(panelRoot.transform, new Vector2(0f, 300f));

            GameObject perfCard = CreateCard(panelRoot.transform, "PerformanceCard", new Vector2(-340f, 20f), new Vector2(560f, 410f), cardBg, brownOutline, cardSprite, true);

            CreateLabel(perfCard.transform, "PerfHeader", "PERFORMANCE", 32, new Vector2(0f, 145f), new Vector2(480f, 46f), brownOutline, headerFont, FontStyles.Bold, TextAlignmentOptions.Left);

            CreateLabel(perfCard.transform, "ServedLabel", "Guests Served", 27, new Vector2(-70f, 70f), new Vector2(340f, 42f), new Color(0.32f, 0.35f, 0.38f), bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);
            guestsServedValueText = CreateLabel(perfCard.transform, "ServedValue", "12/12", 29, new Vector2(170f, 70f), new Vector2(140f, 42f), greenText, headerFont, FontStyles.Bold, TextAlignmentOptions.Right);

            CreateLabel(perfCard.transform, "SatLabel", "Avg. Satisfaction", 27, new Vector2(-70f, 5f), new Vector2(340f, 42f), new Color(0.32f, 0.35f, 0.38f), bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);
            satisfactionValueText = CreateLabel(perfCard.transform, "SatValue", "88%", 29, new Vector2(170f, 5f), new Vector2(140f, 42f), greenText, headerFont, FontStyles.Bold, TextAlignmentOptions.Right);

            goodIconImg = CreateRowIcon(perfCard.transform, "GoodIcon", checkSprite, new Vector2(-221f, -65f), new Vector2(38f, 38f), checkIconColor);
            goodNeedsText = CreateLabel(perfCard.transform, "GoodNeeds", "Rooms & drinks went great!", 24, new Vector2(25f, -65f), new Vector2(430f, 54f), new Color(0.22f, 0.25f, 0.28f), bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);

            alertIconImg = CreateRowIcon(perfCard.transform, "AlertIcon", alertSprite, new Vector2(-221f, -135f), new Vector2(38f, 38f), alertIconColor);
            bottleneckHintText = CreateLabel(perfCard.transform, "BottleneckHint", "Food capacity needs improvement", 24, new Vector2(25f, -135f), new Vector2(430f, 60f), new Color(0.82f, 0.45f, 0.08f), bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);

            GameObject rewardsCard = CreateCard(panelRoot.transform, "RewardsCard", new Vector2(340f, 20f), new Vector2(540f, 410f), cardBg, brownOutline, cardSprite, true);

            CreateLabel(rewardsCard.transform, "RewardsHeader", "REWARDS EARNED", 32, new Vector2(0f, 145f), new Vector2(450f, 46f), brownOutline, headerFont, FontStyles.Bold, TextAlignmentOptions.Left);

            coinIconImg = CreateRowIcon(rewardsCard.transform, "CoinIcon", coinSprite, new Vector2(-203f, 67f), new Vector2(44f, 44f), coinIconColor);
            coinsRewardText = CreateLabel(rewardsCard.transform, "CoinsReward", "+120 Coins", 31, new Vector2(30f, 67f), new Vector2(395f, 48f), greenText, bodyFont, FontStyles.Bold, TextAlignmentOptions.Left);

            energyIconImg = CreateRowIcon(rewardsCard.transform, "EnergyIcon", energySprite, new Vector2(-203f, -3f), new Vector2(44f, 44f), energyIconColor);
            energyRewardText = CreateLabel(rewardsCard.transform, "EnergyReward", "+5 Energy", 31, new Vector2(30f, -3f), new Vector2(395f, 48f), blueText, bodyFont, FontStyles.Bold, TextAlignmentOptions.Left);

            resortValueIconImg = CreateRowIcon(rewardsCard.transform, "ResortValueIcon", starSprite, new Vector2(-203f, -73f), new Vector2(44f, 44f), resortValueIconColor);
            resortValueRewardText = CreateLabel(rewardsCard.transform, "ResortValueReward", "+15 Resort Value", 31, new Vector2(30f, -73f), new Vector2(395f, 48f), goldText, bodyFont, FontStyles.Bold, TextAlignmentOptions.Left);

             materialsIconImg = CreateRowIcon(rewardsCard.transform, "MaterialsIcon", materialsSprite, new Vector2(-203f, -143f), new Vector2(44f, 44f), materialsText);
            materialsRewardText = CreateLabel(rewardsCard.transform, "MaterialsReward", "+1 Materials", 31, new Vector2(30f, -143f), new Vector2(395f, 48f), materialsText, bodyFont, FontStyles.Bold, TextAlignmentOptions.Left);

            GameObject btnObj = new GameObject("ClaimRewardsButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnObj.transform.SetParent(panelRoot.transform, false);
            RectTransform btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.sizeDelta = new Vector2(430f, 94f);
            btnRt.anchoredPosition = new Vector2(0f, -330f);

            Image btnImg = btnObj.GetComponent<Image>();
            ApplySpriteCleanly(btnImg, buttonSprite, orangeCta, tintButtonWithOrange);

            Outline btnOutline = btnObj.GetComponent<Outline>();
            btnOutline.effectColor = brownOutline;
            btnOutline.effectDistance = new Vector2(4f, -4f);

            claimRewardsButton = btnObj.GetComponent<Button>();
            CreateLabel(btnObj.transform, "ButtonText", "CLAIM REWARDS", 32, Vector2.zero, new Vector2(390f, 64f), Color.white, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);

            GameObject adBtnObj = new GameObject("DoubleTipsAdButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            adBtnObj.transform.SetParent(panelRoot.transform, false);
            RectTransform adBtnRt = adBtnObj.GetComponent<RectTransform>();
            adBtnRt.anchorMin = new Vector2(0.5f, 0.5f);
            adBtnRt.anchorMax = new Vector2(0.5f, 0.5f);
            adBtnRt.sizeDelta = new Vector2(430f, 94f);
            adBtnRt.anchoredPosition = new Vector2(235f, -330f);

            Color purpleAd = new Color(0.49f, 0.23f, 0.93f, 1f);
            ApplySpriteCleanly(adBtnObj.GetComponent<Image>(), buttonSprite, purpleAd, true);

            Outline adOutline = adBtnObj.GetComponent<Outline>();
            adOutline.effectColor = brownOutline;
            adOutline.effectDistance = new Vector2(4f, -4f);

            doubleTipsButton = adBtnObj.GetComponent<Button>();
            doubleTipsButton.onClick.AddListener(OnDoubleTipsClicked);
            doubleTipsButtonText = CreateLabel(adBtnObj.transform, "AdButtonText", "2x TIPS (AD)", 24, Vector2.zero, new Vector2(390f, 64f), Color.white, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            doubleTipsButtonText.textWrappingMode = TextWrappingModes.NoWrap;
            doubleTipsButtonText.enableAutoSizing = true;
            doubleTipsButtonText.fontSizeMin = 18f;
            doubleTipsButtonText.fontSizeMax = 24f;
        }

        private void CreateStarsRow(Transform parent, Vector2 anchoredPos)
        {
            starCenterFills.Clear();
            starRingImages.Clear();

            GameObject row = new GameObject("StarsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(360f, 58f);
            rt.anchoredPosition = anchoredPos;

            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            bool customFilled = filledStarSprite != null;

            for (int i = 0; i < 5; i++)
            {
                bool earnedDefault = i < 4;

                GameObject starSlot = new GameObject($"Star_{i + 1}", typeof(RectTransform));
                starSlot.transform.SetParent(row.transform, false);
                starSlot.GetComponent<RectTransform>().sizeDelta = new Vector2(52f, 52f);

                GameObject centerGo = new GameObject("CenterFill", typeof(RectTransform), typeof(Image));
                centerGo.transform.SetParent(starSlot.transform, false);
                RectTransform centerRt = centerGo.GetComponent<RectTransform>();
                centerRt.anchorMin = customFilled ? Vector2.zero : new Vector2(0.5f, 0.5f);
                centerRt.anchorMax = customFilled ? Vector2.one : new Vector2(0.5f, 0.5f);
                if (customFilled)
                {
                    centerRt.offsetMin = Vector2.zero;
                    centerRt.offsetMax = Vector2.zero;
                }
                else
                {
                    centerRt.sizeDelta = new Vector2(32f, 32f);
                    centerRt.anchoredPosition = Vector2.zero;
                }

                Image centerImg = centerGo.GetComponent<Image>();
                centerImg.sprite = customFilled ? filledStarSprite : ResortEmpire.Fx.FxKit.Star;
                centerImg.preserveAspect = true;
                centerImg.raycastTarget = false;
                centerImg.color = filledStarColor;
                centerImg.gameObject.SetActive(earnedDefault);
                starCenterFills.Add(centerImg);

                GameObject ringGo = new GameObject("StarOutline", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(starSlot.transform, false);
                RectTransform ringRt = ringGo.GetComponent<RectTransform>();
                ringRt.anchorMin = Vector2.zero;
                ringRt.anchorMax = Vector2.one;
                ringRt.offsetMin = Vector2.zero;
                ringRt.offsetMax = Vector2.zero;

                Image ringImg = ringGo.GetComponent<Image>();
                if (starSprite != null) ringImg.sprite = starSprite;
                ringImg.preserveAspect = true;
                ringImg.raycastTarget = false;
                ringImg.color = earnedDefault ? filledStarColor : Color.white;
                starRingImages.Add(ringImg);
            }

            if (ratingText != null)
                ratingText.text = "4/5 ★";
        }

        private static Image CreateRowIcon(Transform parent, string name, Sprite sprite, Vector2 anchoredPos, Vector2 size, Color tintColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;

            if (sprite != null)
            {
                img.sprite = sprite;
                img.color = tintColor;
                go.SetActive(true);
            }
            else
            {
                img.color = tintColor;
                go.SetActive(false);
            }
            return img;
        }

        private static void ApplySpriteCleanly(Image img, Sprite sprite, Color fallbackOrTintColor, bool applyTintToSprite)
        {
            if (sprite == null)
            {
                img.sprite = null;
                img.color = fallbackOrTintColor;
                return;
            }

            img.sprite = sprite;
            img.color = applyTintToSprite ? fallbackOrTintColor : Color.white;

            bool hasBorder = sprite.border.sqrMagnitude > 0.001f;
            img.type = hasBorder ? Image.Type.Sliced : Image.Type.Simple;
        }

        private static GameObject CreateCard(Transform parent, string name, Vector2 pos, Vector2 size, Color bgColor, Color outlineColor, Sprite bgSprite, bool tintBgSprite)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(parent, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = card.GetComponent<Image>();
            ApplySpriteCleanly(img, bgSprite, bgColor, tintBgSprite);

            Outline outline = card.GetComponent<Outline>();
            outline.effectColor = outlineColor;
            outline.effectDistance = new Vector2(4f, -4f);
            return card;
        }

        private static TMP_Text CreateLabel(
            Transform parent,
            string name,
            string text,
            int fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            Color color,
            TMP_FontAsset font,
            FontStyles style,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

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