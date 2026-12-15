using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortEmpire.Core;

namespace ResortEmpire.UI
{
    public class ComebackRewardPanel : MonoBehaviour
    {
        [Header("Services")]
        [SerializeField] private ComebackRewardService comebackService;
        [SerializeField] private RewardFlyAnimation rewardFlyAnimation;

        [Header("Modal UI")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text awayDurationText;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text energyText;
        [SerializeField] private TMP_Text materialsText;
        [SerializeField] private Button claimButton;

        private bool claiming;

        private void Awake()
        {
            if (claimButton != null)
                claimButton.onClick.AddListener(OnClaimClicked);

            if (panelRoot != null)
                panelRoot.SetActive(false);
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
            claiming = false;
            if (claimButton != null) claimButton.interactable = true;

            string awayLabel = offer.AwayHours >= 48.0
                ? $"{Mathf.FloorToInt((float)(offer.AwayHours / 24.0))} days"
                : $"{Mathf.FloorToInt((float)offer.AwayHours)} hours";

            if (awayDurationText != null)
                awayDurationText.text = $"You were away for {awayLabel}.\nYour resort stayed completely safe - zero progress lost!";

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
    }
}