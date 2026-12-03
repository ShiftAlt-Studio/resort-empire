using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    public struct RewardedPlacementOutcome
    {
        public RewardedAdPlacement Placement;
        public RewardedAdOutcome Outcome;
        public string Message;
        public int CoinsGranted;
        public int EnergyGranted;
        public int MaterialsGranted;
    }

    public class RewardedVideoService : MonoBehaviour
    {
        private const string DailyChestDateKey = "ResortEmpire.RewardedVideo.DailyChestUtcDate.v1";

        [Header("Dependencies")]
        [SerializeField] private StubRewardedAdProvider stubProvider;
        [SerializeField] private WaveRewardService waveRewardService;
        [SerializeField] private VipOfferService vipOfferService;

        [Header("Placement Rewards (SS-170)")]
        [SerializeField] private int fallbackDoubleTipsCoins = 60;
        [SerializeField] private int energyRefillAmount = 20;
        [SerializeField] private int dailyChestCoins = 150;
        [SerializeField] private int dailyChestMaterials = 2;
        [SerializeField] private int dailyChestEnergy = 10;

        private IRewardedAdProvider adProvider;
        private int lastDoubledWaveNumber = -1;

        public IRewardedAdProvider Provider => adProvider;
        public StubRewardedAdProvider StubProvider => stubProvider;
        public int EnergyRefillAmount => energyRefillAmount;
        public int DailyChestCoins => dailyChestCoins;
        public int DailyChestMaterials => dailyChestMaterials;
        public int DailyChestEnergy => dailyChestEnergy;

        public event Action<RewardedPlacementOutcome> PlacementResolved;
        public event Action StateChanged;

        private void Awake()
        {
            if (stubProvider == null)
                stubProvider = GetComponent<StubRewardedAdProvider>() ?? gameObject.AddComponent<StubRewardedAdProvider>();

            adProvider = stubProvider;
        }

        private void Start()
        {
            if (waveRewardService == null)
                waveRewardService = FindAnyObjectByType<WaveRewardService>();
            if (vipOfferService == null)
                vipOfferService = FindAnyObjectByType<VipOfferService>();

            if (waveRewardService != null)
                waveRewardService.RewardsGranted += HandleWaveRewardsGranted;
        }

        private void OnDestroy()
        {
            if (waveRewardService != null)
                waveRewardService.RewardsGranted -= HandleWaveRewardsGranted;
        }

        public void SetAdProvider(IRewardedAdProvider customProvider)
        {
            if (customProvider != null)
                adProvider = customProvider;
        }

        private void HandleWaveRewardsGranted(WaveRewardSummary summary)
        {
            StateChanged?.Invoke();
        }

        public int GetDoubleTipsBonusPreview()
        {
            if (waveRewardService != null && waveRewardService.LastSummary.CoinsGranted > 0)
                return waveRewardService.LastSummary.CoinsGranted;

            return fallbackDoubleTipsCoins;
        }

        public bool IsDailyChestClaimedToday()
        {
            string savedDate = PlayerPrefs.GetString(DailyChestDateKey, string.Empty);
            return savedDate == DateTime.UtcNow.ToString("yyyy-MM-dd");
        }

        public bool IsDoubleTipsAlreadyClaimedForCurrentWave()
        {
            if (waveRewardService == null || waveRewardService.LastSummary.WaveNumber <= 0)
                return false;

            return lastDoubledWaveNumber == waveRewardService.LastSummary.WaveNumber;
        }

        public bool CanOffer(RewardedAdPlacement placement, out string reason)
        {
            if (adProvider == null || !adProvider.IsAdReady(placement))
            {
                reason = "Ad currently unavailable";
                return false;
            }

            switch (placement)
            {
                case RewardedAdPlacement.DoubleTips:
                    if (IsDoubleTipsAlreadyClaimedForCurrentWave())
                    {
                        reason = "Already doubled for this wave";
                        return false;
                    }
                    reason = $"+{GetDoubleTipsBonusPreview():N0} bonus Coins (2x)";
                    return true;

                case RewardedAdPlacement.EnergyRefill:
                    reason = $"+{energyRefillAmount} Energy";
                    return true;

                case RewardedAdPlacement.ExtraDailyChest:
                    if (IsDailyChestClaimedToday())
                    {
                        reason = "Claimed today (resets tomorrow)";
                        return false;
                    }
                    reason = $"+{dailyChestCoins} Coins, +{dailyChestMaterials} Materials, +{dailyChestEnergy} Energy";
                    return true;

                case RewardedAdPlacement.RefreshGuests:
                    if (vipOfferService != null && vipOfferService.Current != null &&
                        vipOfferService.Current.Status == VipOfferStatus.Accepted)
                    {
                        reason = "Finish active VIP visit first";
                        return false;
                    }
                    reason = "Refresh available VIP guest offer";
                    return true;

                default:
                    reason = string.Empty;
                    return false;
            }
        }

        /// <summary>
        /// Explicitly declines a voluntary rewarded video placement.
        /// Never penalizes currencies, progress, cooldowns, or core gameplay (SS-171).
        /// </summary>
        public void DeclineOffer(RewardedAdPlacement placement)
        {
            var outcome = new RewardedPlacementOutcome
            {
                Placement = placement,
                Outcome = RewardedAdOutcome.Declined,
                Message = "Ad declined. Continuing without any penalty."
            };

            Debug.Log($"[RewardedVideoService] Player declined {placement}. Zero penalty applied.");
            PlacementResolved?.Invoke(outcome);
            StateChanged?.Invoke();
        }

        public void RequestWatchAd(RewardedAdPlacement placement, Action<RewardedPlacementOutcome> onCompleted = null)
        {
            if (!CanOffer(placement, out string reason))
            {
                var unavailable = new RewardedPlacementOutcome
                {
                    Placement = placement,
                    Outcome = RewardedAdOutcome.Unavailable,
                    Message = reason
                };
                PlacementResolved?.Invoke(unavailable);
                onCompleted?.Invoke(unavailable);
                return;
            }

            adProvider.ShowRewardedAd(placement, adOutcome =>
            {
                RewardedPlacementOutcome result = adOutcome == RewardedAdOutcome.Completed
                    ? GrantPlacementReward(placement)
                    : new RewardedPlacementOutcome
                    {
                        Placement = placement,
                        Outcome = adOutcome,
                        Message = adOutcome == RewardedAdOutcome.Declined
                            ? "Ad skipped. Continuing without any penalty."
                            : "Ad unavailable. Continuing without any penalty."
                    };

                PlacementResolved?.Invoke(result);
                StateChanged?.Invoke();
                onCompleted?.Invoke(result);
            });
        }

        private RewardedPlacementOutcome GrantPlacementReward(RewardedAdPlacement placement)
        {
            var result = new RewardedPlacementOutcome
            {
                Placement = placement,
                Outcome = RewardedAdOutcome.Completed
            };

            switch (placement)
            {
                case RewardedAdPlacement.DoubleTips:
                    int bonusCoins = GetDoubleTipsBonusPreview();
                    if (GameState.Instance != null)
                        GameState.Instance.AddCoins(bonusCoins);
                    if (waveRewardService != null && waveRewardService.LastSummary.WaveNumber > 0)
                        lastDoubledWaveNumber = waveRewardService.LastSummary.WaveNumber;

                    result.CoinsGranted = bonusCoins;
                    result.Message = $"Tips doubled! +{bonusCoins:N0} Coins granted.";
                    break;

                case RewardedAdPlacement.EnergyRefill:
                    if (GameState.Instance != null)
                        GameState.Instance.AddEnergy(energyRefillAmount);

                    result.EnergyGranted = energyRefillAmount;
                    result.Message = $"Energy refilled! +{energyRefillAmount} Energy granted.";
                    break;

                case RewardedAdPlacement.ExtraDailyChest:
                    if (GameState.Instance != null)
                    {
                        GameState.Instance.AddCoins(dailyChestCoins);
                        GameState.Instance.AddMaterials(dailyChestMaterials);
                        GameState.Instance.AddEnergy(dailyChestEnergy);
                    }
                    PlayerPrefs.SetString(DailyChestDateKey, DateTime.UtcNow.ToString("yyyy-MM-dd"));
                    PlayerPrefs.Save();

                    result.CoinsGranted = dailyChestCoins;
                    result.MaterialsGranted = dailyChestMaterials;
                    result.EnergyGranted = dailyChestEnergy;
                    result.Message = $"Daily Chest opened! +{dailyChestCoins} Coins, +{dailyChestMaterials} Materials, +{dailyChestEnergy} Energy.";
                    break;

                case RewardedAdPlacement.RefreshGuests:
                    string refreshedName = "next guest wave";
                    if (vipOfferService != null && vipOfferService.TryRefreshGuestOffer(out VipOffer refreshedOffer))
                        refreshedName = refreshedOffer.Guest.GuestName;

                    result.Message = $"Guests refreshed! New VIP offer available: {refreshedName}.";
                    break;
            }

            Debug.Log($"[RewardedVideoService] Granted {placement}: {result.Message}");
            return result;
        }

        [ContextMenu("Debug/Reset Daily Chest Cooldown")]
        private void DebugResetDailyChest()
        {
            PlayerPrefs.DeleteKey(DailyChestDateKey);
            PlayerPrefs.Save();
            StateChanged?.Invoke();
            Debug.Log("[RewardedVideoService] Daily chest cooldown reset.");
        }

        [ContextMenu("Debug/Test Decline Has Zero Penalty (SS-171)")]
        private void DebugVerifyDeclineZeroPenalty()
        {
            if (GameState.Instance == null)
            {
                Debug.LogWarning("[SS-171 Test] GameState.Instance is null.");
                return;
            }

            int coinsBefore = GameState.Instance.Coins;
            int energyBefore = GameState.Instance.Energy;
            int rvBefore = GameState.Instance.ResortValue;
            int matBefore = GameState.Instance.Materials;
            int gemsBefore = GameState.Instance.Gems;
            int repBefore = GameState.Instance.Reputation;
            int waveBefore = GameState.Instance.CurrentWaveNumber;
            ResortState stateBefore = GameState.Instance.CurrentState;

            foreach (RewardedAdPlacement placement in Enum.GetValues(typeof(RewardedAdPlacement)))
                DeclineOffer(placement);

            bool unchanged =
                GameState.Instance.Coins == coinsBefore &&
                GameState.Instance.Energy == energyBefore &&
                GameState.Instance.ResortValue == rvBefore &&
                GameState.Instance.Materials == matBefore &&
                GameState.Instance.Gems == gemsBefore &&
                GameState.Instance.Reputation == repBefore &&
                GameState.Instance.CurrentWaveNumber == waveBefore &&
                GameState.Instance.CurrentState == stateBefore;

            if (unchanged)
                Debug.Log("[SS-171 Test] PASSED: Declining all 4 rewarded video placements caused zero penalty to currencies, state, or progression.");
            else
                Debug.LogError("[SS-171 Test] FAILED: State changed after declining rewarded ads!");
        }
    }
}