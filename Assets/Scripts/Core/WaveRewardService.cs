using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    [Serializable]
    public struct WaveRewardSummary
    {
        public int WaveNumber;
        public float SatisfactionPercent;
        public WaveRating Rating;
        public int GuestsServed;
        public int TotalWaveUnits;
        public int CoinsGranted;
        public int EnergyGranted;
        public int ResortValueGranted;
        public int MaterialsGranted;
    }

    public class WaveRewardService : MonoBehaviour
    {
        [SerializeField] private WaveSatisfaction waveSatisfaction;
        [SerializeField] private NeedAggregator needAggregator;
        [SerializeField] private WorkerAllocation workerAllocation;
        [SerializeField] private SpeedUpService speedUpService;
        [Header("Materials drop (SS-152): only for 4★ and higher")]
        [SerializeField] private int materialsForFourStars = 1;
        [SerializeField] private int materialsForFiveStars = 2;
        [SerializeField] private int materialsForPerfect = 3;

        private static readonly GuestNeedType[] AllNeeds =
            (GuestNeedType[])Enum.GetValues(typeof(GuestNeedType));

        public WaveRewardSummary LastSummary { get; private set; }
        public bool HasUnclaimedRewards { get; private set; }
        public bool PlayerActedInCurrentWave => playerActedInCurrentWave;
        public int LastGrantedWaveNumber => lastGrantedWaveNumber;

        private bool playerActedInCurrentWave;
        private int lastGrantedWaveNumber = -1;
        private bool subscribed;

        public event Action<WaveRewardSummary> RewardsGranted;
        public event Action<WaveRewardSummary> RewardsClaimed;

        private void Start()
        {
            Initialize();
        }

        public void Initialize(
            WaveSatisfaction satisfaction = null,
            NeedAggregator aggregator = null,
            WorkerAllocation allocation = null,
            SpeedUpService speed = null)
        {
            Unsubscribe();

            if (satisfaction != null) waveSatisfaction = satisfaction;
            else if (waveSatisfaction == null) waveSatisfaction = FindAnyObjectByType<WaveSatisfaction>();

            if (aggregator != null) needAggregator = aggregator;
            else if (needAggregator == null) needAggregator = FindAnyObjectByType<NeedAggregator>();

            if (allocation != null) workerAllocation = allocation;
            else if (workerAllocation == null) workerAllocation = FindAnyObjectByType<WorkerAllocation>();

            if (speed != null) speedUpService = speed;
            else if (speedUpService == null) speedUpService = FindAnyObjectByType<SpeedUpService>();

            if (waveSatisfaction != null)
                waveSatisfaction.ResultReady += HandleResultReady;
            if (workerAllocation != null)
                workerAllocation.WorkerMoved += HandleWorkerMoved;
            if (speedUpService != null)
                speedUpService.SpeedUpChanged += HandleSpeedUpChanged;
            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged += HandleStateChanged;

            subscribed = true;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (waveSatisfaction != null)
                waveSatisfaction.ResultReady -= HandleResultReady;
            if (workerAllocation != null)
                workerAllocation.WorkerMoved -= HandleWorkerMoved;
            if (speedUpService != null)
                speedUpService.SpeedUpChanged -= HandleSpeedUpChanged;
            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged -= HandleStateChanged;
            subscribed = false;
        }

        public void RestoreState(
            WaveRewardSummary summary,
            bool hasUnclaimed,
            bool playerActed,
            int lastGrantedWave)
        {
            LastSummary = summary;
            HasUnclaimedRewards = hasUnclaimed;
            playerActedInCurrentWave = playerActed;
            lastGrantedWaveNumber = lastGrantedWave;
        }

        public void RestorePlayerActed(bool playerActed)
        {
            playerActedInCurrentWave = playerActed;
        }

        private void HandleStateChanged(ResortState state)
        {
            if (state == ResortState.WAVE_INCOMING &&
                (GameState.Instance == null || !GameState.Instance.IsResumingFromPause))
            {
                playerActedInCurrentWave = false;
            }
        }

        private void HandleWorkerMoved(GuestNeedType from, GuestNeedType to)
        {
            if (from != to && IsWaveInProgress())
                playerActedInCurrentWave = true;
        }

        private void HandleSpeedUpChanged(GuestNeedType need)
        {
            if (IsWaveInProgress() && speedUpService != null &&
                speedUpService.GetState(need) == SpeedUpState.Active)
            {
                playerActedInCurrentWave = true;
            }
        }

        private static bool IsWaveInProgress()
        {
            if (GameState.Instance == null) return false;
            ResortState s = GameState.Instance.CurrentState;
            return s == ResortState.WAVE_INCOMING || s == ResortState.WAVE_ACTIVE || s == ResortState.WAVE_PAUSED;
        }

        private void HandleResultReady(float satisfactionPercent)
        {
            if (GameState.Instance == null) return;

            int waveNum = GameState.Instance.CurrentWaveNumber;
            if (lastGrantedWaveNumber == waveNum)
            {
                Debug.LogWarning($"[WaveRewardService] Duplicate reward grant prevented for Wave {waveNum}.");
                return;
            }

            lastGrantedWaveNumber = waveNum;

            int totalUnits = 0;
            int servedUnits = 0;
            if (needAggregator != null)
            {
                foreach (GuestNeedType need in AllNeeds)
                {
                    totalUnits += needAggregator.GetArrived(need);
                    servedUnits += needAggregator.GetServed(need);
                }
            }

            WaveRating rating = WaveRatingCalculator.FromSatisfaction(satisfactionPercent, playerActedInCurrentWave);
            int coins = WaveRewards.CalculateCoins(totalUnits, rating);
            int energy = WaveRewards.CalculateEnergy(rating);
            int resortValue = WaveRewards.CalculateResortValue(rating);
            int materials = CalculateMaterials(rating);

            LastSummary = new WaveRewardSummary
            {
                WaveNumber = waveNum,
                SatisfactionPercent = satisfactionPercent,
                Rating = rating,
                GuestsServed = servedUnits,
                TotalWaveUnits = totalUnits,
                CoinsGranted = coins,
                EnergyGranted = energy,
                ResortValueGranted = resortValue,
                MaterialsGranted = materials
            };

            GameState.Instance.AddCoins(coins);
            GameState.Instance.AddEnergy(energy);
            GameState.Instance.AddResortValue(resortValue);
            GameState.Instance.AddMaterials(materials);

            HasUnclaimedRewards = true;

            Debug.Log($"[WaveRewardService] Wave {LastSummary.WaveNumber} rewards granted: " +
                      $"Rating={rating} ({satisfactionPercent:F0}%), action={playerActedInCurrentWave}, " +
                      $"+{coins} Coins, +{energy} Energy, +{resortValue} Resort Value, +{materials} Materials " +
                      $"(units: {servedUnits}/{totalUnits})");

            RewardsGranted?.Invoke(LastSummary);
        }

        private int CalculateMaterials(WaveRating rating)
        {
            switch (rating)
            {
                case WaveRating.FourStars: return materialsForFourStars;
                case WaveRating.FiveStars: return materialsForFiveStars;
                case WaveRating.Perfect: return materialsForPerfect;
                default: return 0;
            }
        }

        public void ClaimRewards()
        {
            if (!HasUnclaimedRewards) return;

            HasUnclaimedRewards = false;
            Debug.Log($"[WaveRewardService] Player claimed Wave {LastSummary.WaveNumber} rewards.");
            RewardsClaimed?.Invoke(LastSummary);

            if (GameState.Instance != null)
                GameState.Instance.CompleteClaimAndAdvanceWave();
        }
    }
}