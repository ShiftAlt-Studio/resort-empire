using System;
using System.Collections;
using UnityEngine;

namespace ResortEmpire.Core
{
    public enum RewardedAdPlacement
    {
        DoubleTips,
        EnergyRefill,
        ExtraDailyChest,
        RefreshGuests
    }

    public enum RewardedAdOutcome
    {
        Completed,
        Declined,
        Unavailable
    }

    public interface IRewardedAdProvider
    {
        bool IsAdReady(RewardedAdPlacement placement);
        void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdOutcome> onFinished);
    }

    /// <summary>
    /// Stub adapter layer for rewarded video ads (SS-169).
    /// Replace or inject a real ad network SDK implementing IRewardedAdProvider without changing gameplay code.
    /// </summary>
    public class StubRewardedAdProvider : MonoBehaviour, IRewardedAdProvider
    {
        [Header("Stub Simulation Settings")]
        [SerializeField] private bool adsAvailable = true;
        [SerializeField, Min(0f)] private float simulatedAdDurationSeconds = 1.5f;

        private Coroutine activeAdCoroutine;
        private Action<RewardedAdOutcome> activeCallback;

        public bool IsShowingAd => activeAdCoroutine != null;
        public float SimulatedDuration => simulatedAdDurationSeconds;

        public event Action<RewardedAdPlacement, float> StubAdStarted;
        public event Action<RewardedAdPlacement, RewardedAdOutcome> StubAdFinished;

        public bool IsAdReady(RewardedAdPlacement placement)
        {
            return adsAvailable && !IsShowingAd;
        }

        public void ShowRewardedAd(RewardedAdPlacement placement, Action<RewardedAdOutcome> onFinished)
        {
            if (!adsAvailable)
            {
                Debug.Log($"[StubRewardedAdProvider] Ad unavailable for {placement}.");
                onFinished?.Invoke(RewardedAdOutcome.Unavailable);
                return;
            }

            if (IsShowingAd)
            {
                onFinished?.Invoke(RewardedAdOutcome.Unavailable);
                return;
            }

            activeCallback = onFinished;
            activeAdCoroutine = StartCoroutine(PlayStubRoutine(placement));
        }

        /// <summary>
        /// Allows the player to cancel/decline a running stub ad with zero penalty.
        /// </summary>
        public void CancelActiveAd(RewardedAdPlacement placement)
        {
            if (activeAdCoroutine == null) return;

            StopCoroutine(activeAdCoroutine);
            activeAdCoroutine = null;

            Action<RewardedAdOutcome> cb = activeCallback;
            activeCallback = null;

            Debug.Log($"[StubRewardedAdProvider] Ad cancelled/declined for {placement} (zero penalty).");
            StubAdFinished?.Invoke(placement, RewardedAdOutcome.Declined);
            cb?.Invoke(RewardedAdOutcome.Declined);
        }

        private IEnumerator PlayStubRoutine(RewardedAdPlacement placement)
        {
            Debug.Log($"[StubRewardedAdProvider] Playing stub rewarded video for {placement} ({simulatedAdDurationSeconds:0.0}s)...");
            StubAdStarted?.Invoke(placement, simulatedAdDurationSeconds);

            if (simulatedAdDurationSeconds > 0f)
                yield return new WaitForSecondsRealtime(simulatedAdDurationSeconds);

            activeAdCoroutine = null;
            Action<RewardedAdOutcome> cb = activeCallback;
            activeCallback = null;

            Debug.Log($"[StubRewardedAdProvider] Stub rewarded video completed for {placement}.");
            StubAdFinished?.Invoke(placement, RewardedAdOutcome.Completed);
            cb?.Invoke(RewardedAdOutcome.Completed);
        }
    }
}