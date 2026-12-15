using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class RewardedVideoPanel : MonoBehaviour
    {
        [Serializable]
        public struct RewardRowUI
        {
            public TMP_Text titleText;
            public TMP_Text subtitleText;
            public Button watchButton;
            public TMP_Text watchButtonLabel;
        }

        [Header("Services")]
        [SerializeField] private RewardedVideoService rewardedVideoService;

        [Header("HUD Launcher")]
        [SerializeField] private Button hudOpenButton;

        [Header("Main Modal")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private TMP_Text statusBannerText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button bottomCloseButton;
        [SerializeField] private RewardRowUI[] rows = new RewardRowUI[4];

        [Header("Confirm Dialog")]
        [SerializeField] private GameObject confirmRoot;
        [SerializeField] private TMP_Text confirmTitleText;
        [SerializeField] private TMP_Text confirmBodyText;
        [SerializeField] private Button confirmWatchButton;
        [SerializeField] private Button confirmDeclineButton;

        [Header("Stub Ad Playback")]
        [SerializeField] private GameObject adPlaybackRoot;
        [SerializeField] private TMP_Text adPlaybackText;
        [SerializeField] private Button cancelAdButton;

        private RewardedAdPlacement pendingPlacement;
        private RewardedAdPlacement playingPlacement;

        private static readonly RewardedAdPlacement[] Placements =
        {
            RewardedAdPlacement.DoubleTips,
            RewardedAdPlacement.EnergyRefill,
            RewardedAdPlacement.ExtraDailyChest,
            RewardedAdPlacement.RefreshGuests
        };

        private void Awake()
        {
            if (hudOpenButton != null)
                hudOpenButton.onClick.AddListener(Open);
            if (closeButton != null)
                closeButton.onClick.AddListener(Close);
            if (bottomCloseButton != null)
                bottomCloseButton.onClick.AddListener(Close);
            if (confirmWatchButton != null)
                confirmWatchButton.onClick.AddListener(OnConfirmWatchClicked);
            if (confirmDeclineButton != null)
                confirmDeclineButton.onClick.AddListener(OnConfirmDeclineClicked);
            if (cancelAdButton != null)
                cancelAdButton.onClick.AddListener(OnCancelRunningAdClicked);

            int count = Mathf.Min(rows.Length, Placements.Length);
            for (int i = 0; i < count; i++)
            {
                RewardedAdPlacement placement = Placements[i];
                if (rows[i].titleText != null)
                    rows[i].titleText.text = GetDisplayTitle(placement);
                if (rows[i].watchButton != null)
                    rows[i].watchButton.onClick.AddListener(() => OpenConfirmDialog(placement));
            }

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

            int count = Mathf.Min(rows.Length, Placements.Length);
            for (int i = 0; i < count; i++)
            {
                bool available = rewardedVideoService.CanOffer(Placements[i], out string detail);
                if (rows[i].subtitleText != null)
                    rows[i].subtitleText.text = detail;
                if (rows[i].watchButton != null)
                    rows[i].watchButton.interactable = available;
                if (rows[i].watchButtonLabel != null)
                    rows[i].watchButtonLabel.text = available ? "WATCH AD" : "UNAVAILABLE";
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
    }
}