using System;
using System.Collections;
using UnityEngine;

namespace ResortEmpire.Core
{
    [Serializable]
    public struct ComebackRewardOffer
    {
        public double AwayHours;
        public int Coins;
        public int Energy;
        public int Materials;
        public bool ProgressVerifiedIntact;
    }

    [Serializable]
    internal struct ProgressIntegritySnapshot
    {
        public int waveNumber;
        public int coins;
        public int energy;
        public int resortValue;
        public int materials;
        public int gems;
        public int reputation;
        public int workers;
        public int totalBuildingLevels;
    }

    public class ComebackRewardService : MonoBehaviour
    {
        private const string LastActiveUtcKey = "ResortEmpire.Comeback.LastActiveUtcTicks.v1";
        private const string SnapshotKey = "ResortEmpire.Comeback.IntegritySnapshot.v1";

        [Header("Inactivity Threshold (SS-175)")]
        [SerializeField, Min(0.01f)] private float minInactivityHours = 24f;

        [Header("Comeback Reward Amounts (SS-176)")]
        [SerializeField] private int baseCoins = 250;
        [SerializeField] private int baseEnergy = 20;
        [SerializeField] private int baseMaterials = 2;
        [SerializeField] private int extraCoinsPerExtraDay = 100;
        [SerializeField] private int maxScaledDays = 5;

        public bool HasPendingReward { get; private set; }
        public ComebackRewardOffer PendingOffer { get; private set; }

        public event Action<ComebackRewardOffer> ComebackRewardAvailable;
        public event Action<ComebackRewardOffer> ComebackRewardClaimed;

        private void Start()
        {
            StartCoroutine(EvaluateReturnAfterLoad());
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                RecordLastActiveTimestampAndSnapshot();
            else
                EvaluateReturn(DateTime.UtcNow);
        }

        private void OnApplicationQuit()
        {
            RecordLastActiveTimestampAndSnapshot();
        }

        private IEnumerator EvaluateReturnAfterLoad()
        {
            // Wait one frame so PersistentProgressService.LoadProgress() completes first
            yield return null;
            EvaluateReturn(DateTime.UtcNow);
        }

        public void EvaluateReturn(DateTime currentUtc)
        {
            string savedTicksRaw = PlayerPrefs.GetString(LastActiveUtcKey, string.Empty);
            if (!long.TryParse(savedTicksRaw, out long savedTicks) || savedTicks <= 0)
            {
                RecordLastActiveTimestampAndSnapshot(currentUtc);
                return;
            }

            DateTime lastActiveUtc = new DateTime(savedTicks, DateTimeKind.Utc);
            double awayHours = (currentUtc - lastActiveUtc).TotalHours;

            bool intact = VerifyNoDegradation(awayHours);

            if (awayHours >= minInactivityHours && !HasPendingReward)
            {
                PendingOffer = BuildOffer(awayHours, intact);
                HasPendingReward = true;

                Debug.Log(
                    $"[ComebackRewardService] Player returned after {awayHours:F1}h (threshold {minInactivityHours:F1}h). " +
                    $"Offer ready: +{PendingOffer.Coins} Coins, +{PendingOffer.Energy} Energy, +{PendingOffer.Materials} Materials.");

                ComebackRewardAvailable?.Invoke(PendingOffer);
            }

            RecordLastActiveTimestampAndSnapshot(currentUtc);
        }

        /// <summary>
        /// Grants the comeback reward in a single tap (SS-176 / SS-177).
        /// </summary>
        public bool ClaimReward()
        {
            if (!HasPendingReward) return false;

            ComebackRewardOffer offer = PendingOffer;
            HasPendingReward = false;

            if (GameState.Instance != null)
            {
                GameState.Instance.AddCoins(offer.Coins);
                GameState.Instance.AddEnergy(offer.Energy);
                GameState.Instance.AddMaterials(offer.Materials);
            }

            RecordLastActiveTimestampAndSnapshot(DateTime.UtcNow);
            Debug.Log($"[ComebackRewardService] Claimed comeback reward: +{offer.Coins} Coins, +{offer.Energy} Energy, +{offer.Materials} Materials.");
            ComebackRewardClaimed?.Invoke(offer);
            return true;
        }

        private ComebackRewardOffer BuildOffer(double awayHours, bool progressIntact)
        {
            int fullDays = Mathf.Clamp(Mathf.FloorToInt((float)(awayHours / 24.0)), 1, maxScaledDays);
            int extraDays = Mathf.Max(0, fullDays - 1);

            return new ComebackRewardOffer
            {
                AwayHours = awayHours,
                Coins = baseCoins + extraDays * extraCoinsPerExtraDay,
                Energy = baseEnergy,
                Materials = baseMaterials + (fullDays >= 3 ? 1 : 0),
                ProgressVerifiedIntact = progressIntact
            };
        }

        private void RecordLastActiveTimestampAndSnapshot()
        {
            RecordLastActiveTimestampAndSnapshot(DateTime.UtcNow);
        }

        private void RecordLastActiveTimestampAndSnapshot(DateTime utcTime)
        {
            PlayerPrefs.SetString(LastActiveUtcKey, utcTime.Ticks.ToString());

            if (GameState.Instance != null)
            {
                ProgressIntegritySnapshot snap = CaptureCurrentSnapshot();
                PlayerPrefs.SetString(SnapshotKey, JsonUtility.ToJson(snap));
            }

            PlayerPrefs.Save();
        }

        private bool VerifyNoDegradation(double awayHours)
        {
            if (GameState.Instance == null || !PlayerPrefs.HasKey(SnapshotKey))
                return true;

            string json = PlayerPrefs.GetString(SnapshotKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return true;

            ProgressIntegritySnapshot before = JsonUtility.FromJson<ProgressIntegritySnapshot>(json);
            ProgressIntegritySnapshot now = CaptureCurrentSnapshot();

            bool intact =
                now.waveNumber >= before.waveNumber &&
                now.coins >= before.coins &&
                now.energy >= before.energy &&
                now.resortValue >= before.resortValue &&
                now.materials >= before.materials &&
                now.gems >= before.gems &&
                now.reputation >= before.reputation &&
                now.workers >= before.workers &&
                now.totalBuildingLevels >= before.totalBuildingLevels;

            if (intact)
                Debug.Log($"[SS-178 / NFR-9] Progress integrity PASSED after {awayHours:F1}h absence: zero degradation.");
            else
                Debug.LogWarning($"[SS-178 / NFR-9] Progress snapshot mismatch detected after {awayHours:F1}h absence.");

            return intact;
        }

        private ProgressIntegritySnapshot CaptureCurrentSnapshot()
        {
            int levelSum = 0;
            Building[] buildings = FindObjectsByType<Building>(FindObjectsInactive.Include);
            foreach (Building b in buildings)
            {
                if (b != null) levelSum += b.Level;
            }

            return new ProgressIntegritySnapshot
            {
                waveNumber = GameState.Instance.CurrentWaveNumber,
                coins = GameState.Instance.Coins,
                energy = GameState.Instance.Energy,
                resortValue = GameState.Instance.ResortValue,
                materials = GameState.Instance.Materials,
                gems = GameState.Instance.Gems,
                reputation = GameState.Instance.Reputation,
                workers = GameState.Instance.AvailableWorkers,
                totalBuildingLevels = levelSum
            };
        }

        [ContextMenu("Debug/Simulate 24h Inactivity Return (SS-175..178)")]
        private void DebugSimulate24hReturn()
        {
            HasPendingReward = false;
            RecordLastActiveTimestampAndSnapshot(DateTime.UtcNow.AddHours(-26.0));
            EvaluateReturn(DateTime.UtcNow);
        }

        [ContextMenu("Debug/Simulate 72h Inactivity Return")]
        private void DebugSimulate72hReturn()
        {
            HasPendingReward = false;
            RecordLastActiveTimestampAndSnapshot(DateTime.UtcNow.AddHours(-74.0));
            EvaluateReturn(DateTime.UtcNow);
        }
    }
}