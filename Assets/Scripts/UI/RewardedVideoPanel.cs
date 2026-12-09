using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class RewardedVideoPanel : MonoBehaviour
    {
        [SerializeField] private RewardedVideoService rewardedVideoService;

        [Header("Fonts")]
        [SerializeField] private TMP_FontAsset titleFontAsset;
        [SerializeField] private TMP_FontAsset bodyFontAsset;

        [Header("Optional Sprites")]
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite pillSprite;

        [Header("HUD Launcher")]
        [SerializeField] private bool createHudButton = true;
        [SerializeField] private Vector2 hudButtonAnchoredPosition = new Vector2(-115f, 54f);

        private GameObject modalRoot;
        private GameObject confirmRoot;
        private GameObject adPlaybackRoot;

        private TMP_Text statusBannerText;
        private TMP_Text confirmTitleText;
        private TMP_Text confirmBodyText;
        private TMP_Text adPlaybackText;

        private readonly TMP_Text[] rowSubtitles = new TMP_Text[4];
        private readonly Button[] rowWatchButtons = new Button[4];
        private readonly TMP_Text[] rowWatchLabels = new TMP_Text[4];

        private RewardedAdPlacement pendingPlacement;
        private RewardedAdPlacement playingPlacement;

        private void Awake()
        {
            EnsureUI();
            if (modalRoot != null) modalRoot.SetActive(false);
            if (confirmRoot != null) confirmRoot.SetActive(false);
            if (adPlaybackRoot != null) adPlaybackRoot.SetActive(false);
        }

        private void Start()
        {
            if (rewardedVideoService == null)
                rewardedVideoService = FindAnyObjectByType<RewardedVideoService>();

            if (rewardedVideoService != null)
            {
                rewardedVideoService.StateChanged += RefreshRows;
                rewardedVideoService.PlacementResolved += HandlePlacementResolved;

                if (rewardedVideoService.StubProvider != null)
                {
                    rewardedVideoService.StubProvider.StubAdStarted += HandleStubAdStarted;
                    rewardedVideoService.StubProvider.StubAdFinished += HandleStubAdFinished;
                }
            }
        }

        private void OnDestroy()
        {
            if (rewardedVideoService != null)
            {
                rewardedVideoService.StateChanged -= RefreshRows;
                rewardedVideoService.PlacementResolved -= HandlePlacementResolved;

                if (rewardedVideoService.StubProvider != null)
                {
                    rewardedVideoService.StubProvider.StubAdStarted -= HandleStubAdStarted;
                    rewardedVideoService.StubProvider.StubAdFinished -= HandleStubAdFinished;
                }
            }
        }

        public void Open()
        {
            EnsureUI();
            RefreshRows();
            if (statusBannerText != null)
                statusBannerText.text = "All video rewards are 100% optional. Declining has zero penalty.";

            if (modalRoot != null)
            {
                modalRoot.transform.SetAsLastSibling();
                modalRoot.SetActive(true);
            }
        }

        public void Close()
        {
            if (confirmRoot != null) confirmRoot.SetActive(false);
            if (modalRoot != null) modalRoot.SetActive(false);
        }

        private void OpenConfirmDialog(RewardedAdPlacement placement)
        {
            if (rewardedVideoService == null) return;

            pendingPlacement = placement;
            rewardedVideoService.CanOffer(placement, out string rewardPreview);

            if (confirmTitleText != null)
                confirmTitleText.text = $"Watch Rewarded Video?\n({GetDisplayTitle(placement)})";
            if (confirmBodyText != null)
                confirmBodyText.text = $"Reward: {rewardPreview}\n\nWatching is voluntary. Choose 'No Thanks' to continue with zero penalty.";

            if (confirmRoot != null)
            {
                confirmRoot.transform.SetAsLastSibling();
                confirmRoot.SetActive(true);
            }
        }

        private void OnConfirmWatchClicked()
        {
            if (confirmRoot != null) confirmRoot.SetActive(false);
            rewardedVideoService?.RequestWatchAd(pendingPlacement);
        }

        private void OnConfirmDeclineClicked()
        {
            if (confirmRoot != null) confirmRoot.SetActive(false);
            rewardedVideoService?.DeclineOffer(pendingPlacement);
        }

        private void OnCancelRunningAdClicked()
        {
            rewardedVideoService?.StubProvider?.CancelActiveAd(playingPlacement);
        }

        private void HandleStubAdStarted(RewardedAdPlacement placement, float duration)
        {
            playingPlacement = placement;
            if (adPlaybackText != null)
                adPlaybackText.text = $"PLAYING STUB AD ({duration:0.0}s)...\nReward: {GetDisplayTitle(placement)}";

            if (adPlaybackRoot != null)
            {
                adPlaybackRoot.transform.SetAsLastSibling();
                adPlaybackRoot.SetActive(true);
            }
        }

        private void HandleStubAdFinished(RewardedAdPlacement placement, RewardedAdOutcome outcome)
        {
            if (adPlaybackRoot != null)
                adPlaybackRoot.SetActive(false);
        }

        private void HandlePlacementResolved(RewardedPlacementOutcome outcome)
        {
            if (statusBannerText != null)
                statusBannerText.text = outcome.Message;

            RefreshRows();
        }

        private void RefreshRows()
        {
            if (rewardedVideoService == null) return;

            RewardedAdPlacement[] placements =
            {
                RewardedAdPlacement.DoubleTips,
                RewardedAdPlacement.EnergyRefill,
                RewardedAdPlacement.ExtraDailyChest,
                RewardedAdPlacement.RefreshGuests
            };

            for (int i = 0; i < placements.Length; i++)
            {
                bool available = rewardedVideoService.CanOffer(placements[i], out string detail);
                if (rowSubtitles[i] != null)
                    rowSubtitles[i].text = detail;
                if (rowWatchButtons[i] != null)
                    rowWatchButtons[i].interactable = available;
                if (rowWatchLabels[i] != null)
                    rowWatchLabels[i].text = available ? "WATCH AD" : "UNAVAILABLE";
            }
        }

        private static string GetDisplayTitle(RewardedAdPlacement placement)
        {
            switch (placement)
            {
                case RewardedAdPlacement.DoubleTips: return "Double Tips (2x)";
                case RewardedAdPlacement.EnergyRefill: return "Energy Refill";
                case RewardedAdPlacement.ExtraDailyChest: return "Extra Daily Chest";
                case RewardedAdPlacement.RefreshGuests: return "Refresh Guests";
                default: return placement.ToString();
            }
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
            if (modalRoot != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            ResolveFonts(canvas, out TMP_FontAsset headerFont, out TMP_FontAsset bodyFont);

            Color purple = new Color(0.49f, 0.23f, 0.93f, 1f);
            Color darkText = new Color(0.15f, 0.17f, 0.20f, 1f);
            Color mutedText = new Color(0.40f, 0.43f, 0.48f, 1f);
            Color green = new Color(0.08f, 0.65f, 0.34f, 1f);
            Color grayBtn = new Color(0.45f, 0.48f, 0.53f, 1f);

            // Optional HUD launcher button in bottom-right corner
            if (createHudButton)
            {
                GameObject hudBtn = CreateButton(
                    canvas.transform,
                    "RewardedAdsHudButton",
                    "FREE BONUSES",
                    new Vector2(180f, 54f),
                    purple,
                    Color.white,
                    18,
                    headerFont,
                    Open);
                RectTransform hudRt = hudBtn.GetComponent<RectTransform>();
                hudRt.anchorMin = new Vector2(1f, 0f);
                hudRt.anchorMax = new Vector2(1f, 0f);
                hudRt.anchoredPosition = hudButtonAnchoredPosition;
            }

            // Main modal overlay
            modalRoot = CreateOverlay(canvas.transform, "RewardedVideoOverlay", new Color(0.04f, 0.14f, 0.20f, 0.72f));

            GameObject card = CreateBox(modalRoot.transform, "RewardedVideoCard", Vector2.zero, new Vector2(860f, 640f), Color.white, cardSprite);
            CreateLabel(card.transform, "Title", "OPTIONAL VIDEO REWARDS", 34, new Vector2(0f, 268f), new Vector2(760f, 50f), purple, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);

            statusBannerText = CreateLabel(card.transform, "StatusBanner", "All video rewards are 100% optional.", 19, new Vector2(0f, 222f), new Vector2(780f, 34f), mutedText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Center);

            RewardedAdPlacement[] placements =
            {
                RewardedAdPlacement.DoubleTips,
                RewardedAdPlacement.EnergyRefill,
                RewardedAdPlacement.ExtraDailyChest,
                RewardedAdPlacement.RefreshGuests
            };

            float startY = 135f;
            float stepY = 104f;
            for (int i = 0; i < placements.Length; i++)
            {
                RewardedAdPlacement p = placements[i];
                GameObject row = CreateBox(card.transform, $"Row_{p}", new Vector2(0f, startY - i * stepY), new Vector2(780f, 88f), new Color(0.95f, 0.96f, 0.98f, 1f), cardSprite);

                CreateLabel(row.transform, "Name", GetDisplayTitle(p), 23, new Vector2(-150f, 16f), new Vector2(440f, 32f), darkText, headerFont, FontStyles.Bold, TextAlignmentOptions.Left);
                rowSubtitles[i] = CreateLabel(row.transform, "Detail", string.Empty, 18, new Vector2(-150f, -16f), new Vector2(440f, 28f), mutedText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Left);

                GameObject watchBtnObj = CreateButton(row.transform, "WatchBtn", "WATCH AD", new Vector2(185f, 54f), green, Color.white, 19, headerFont, () => OpenConfirmDialog(p));
                watchBtnObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(270f, 0f);
                rowWatchButtons[i] = watchBtnObj.GetComponent<Button>();
                rowWatchLabels[i] = watchBtnObj.GetComponentInChildren<TMP_Text>();
            }

            GameObject closeBtn = CreateButton(card.transform, "CloseButton", "CLOSE (NO THANKS)", new Vector2(280f, 58f), grayBtn, Color.white, 21, headerFont, Close);
            closeBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -264f);

            // Voluntary confirmation dialog (Watch vs No Thanks)
            confirmRoot = CreateOverlay(canvas.transform, "RewardedConfirmOverlay", new Color(0f, 0f, 0f, 0.65f));
            GameObject confirmCard = CreateBox(confirmRoot.transform, "ConfirmCard", Vector2.zero, new Vector2(620f, 320f), Color.white, cardSprite);

            confirmTitleText = CreateLabel(confirmCard.transform, "ConfirmTitle", "Watch Rewarded Video?", 26, new Vector2(0f, 95f), new Vector2(560f, 70f), purple, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);
            confirmBodyText = CreateLabel(confirmCard.transform, "ConfirmBody", string.Empty, 20, new Vector2(0f, 4f), new Vector2(550f, 95f), darkText, bodyFont, FontStyles.Normal, TextAlignmentOptions.Center);

            GameObject yesBtn = CreateButton(confirmCard.transform, "WatchNowBtn", "WATCH AD", new Vector2(220f, 58f), green, Color.white, 21, headerFont, OnConfirmWatchClicked);
            yesBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-130f, -102f);

            GameObject noBtn = CreateButton(confirmCard.transform, "NoThanksBtn", "NO THANKS", new Vector2(220f, 58f), grayBtn, Color.white, 21, headerFont, OnConfirmDeclineClicked);
            noBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(130f, -102f);

            // Stub playback overlay
            adPlaybackRoot = CreateOverlay(canvas.transform, "StubAdPlaybackOverlay", new Color(0.05f, 0.05f, 0.08f, 0.90f));
            GameObject playbackBox = CreateBox(adPlaybackRoot.transform, "PlaybackBox", Vector2.zero, new Vector2(580f, 260f), new Color(0.14f, 0.16f, 0.22f, 1f), cardSprite);
            adPlaybackText = CreateLabel(playbackBox.transform, "PlaybackText", "PLAYING STUB AD...", 24, new Vector2(0f, 36f), new Vector2(520f, 100f), Color.white, headerFont, FontStyles.Bold, TextAlignmentOptions.Center);

            GameObject skipBtn = CreateButton(playbackBox.transform, "SkipAdBtn", "CANCEL AD (NO PENALTY)", new Vector2(320f, 54f), grayBtn, Color.white, 19, headerFont, OnCancelRunningAdClicked);
            skipBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -72f);
        }

        private static GameObject CreateOverlay(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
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

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 size, Color bgColor, Color textColor, int fontSize, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateBox(parent, name, Vector2.zero, size, bgColor, pillSprite != null ? pillSprite : cardSprite);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(onClick);
            CreateLabel(go.transform, "Text", label, fontSize, Vector2.zero, size - new Vector2(16f, 8f), textColor, font, FontStyles.Bold, TextAlignmentOptions.Center);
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