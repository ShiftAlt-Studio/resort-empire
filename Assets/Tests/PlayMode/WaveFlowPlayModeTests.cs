using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.PlayMode
{
    public class WaveFlowPlayModeTests : IslandSceneFixture
    {
        [UnityTest]
        public IEnumerator Scene_StartsAwaitingFirstWave_WithStartingResources()
        {
            Assert.AreEqual(ResortState.AWAITING_WAVE, Game.CurrentState);
            Assert.AreEqual(1, Game.CurrentWaveNumber);
            Assert.Greater(Game.Coins, 0);
            Assert.IsFalse(WaveRewardSvc.HasUnclaimedRewards);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Wave_RunsFromStartToRewards_AndClaimAdvancesToNextWave()
        {
            int coinsBefore = Game.Coins;
            int materialsBefore = Game.Materials;

            yield return PlayWaveToCompletion();

            Assert.IsTrue(WaveRewardSvc.HasUnclaimedRewards);
            WaveRewardSummary summary = WaveRewardSvc.LastSummary;
            Assert.AreEqual(1, summary.WaveNumber);
            Assert.Greater(summary.TotalWaveUnits, 0);
            Assert.AreEqual(summary.TotalWaveUnits, summary.GuestsServed);
            Assert.Greater(summary.CoinsGranted, 0);
            Assert.AreEqual(coinsBefore + summary.CoinsGranted, Game.Coins);
            Assert.AreEqual(materialsBefore + summary.MaterialsGranted, Game.Materials);

            WaveRewardSvc.ClaimRewards();

            Assert.IsFalse(WaveRewardSvc.HasUnclaimedRewards);
            Assert.AreEqual(ResortState.AWAITING_WAVE, Game.CurrentState);
            Assert.AreEqual(2, Game.CurrentWaveNumber);
        }

        [UnityTest]
        public IEnumerator Wave_EndsOnlyAfterArrivalFinishedAndEveryGuestServed()
        {
            var states = new List<ResortState>();
            bool arrivalFinishedWhenActive = false;
            bool allServedWhenComplete = false;

            Game.OnStateChanged += state =>
            {
                states.Add(state);
                if (state == ResortState.WAVE_ACTIVE) arrivalFinishedWhenActive = Arrival.IsFinished;
                if (state == ResortState.WAVE_COMPLETE) allServedWhenComplete = Needs.AllServed;
            };

            yield return PlayWaveToCompletion();

            Assert.IsTrue(arrivalFinishedWhenActive);
            Assert.IsTrue(allServedWhenComplete);
            CollectionAssert.AreEqual(
                new[]
                {
                    ResortState.WAVE_INCOMING,
                    ResortState.WAVE_ACTIVE,
                    ResortState.WAVE_RESOLVING,
                    ResortState.WAVE_COMPLETE
                },
                states);
        }

        [UnityTest]
        public IEnumerator WaveWithoutPlayerAction_IsCappedAtTwoStars()
        {
            Assert.IsTrue(Game.TryStartWave());
            yield return WaitForState(ResortState.WAVE_COMPLETE);

            Assert.IsFalse(WaveRewardSvc.PlayerActedInCurrentWave);
            Assert.LessOrEqual((int)WaveRewardSvc.LastSummary.Rating, (int)WaveRating.TwoStars);
        }

        [UnityTest]
        public IEnumerator TwoConsecutiveWaves_BothGrantRewards()
        {
            yield return PlayWaveToCompletion();
            WaveRewardSvc.ClaimRewards();
            Assert.AreEqual(2, Game.CurrentWaveNumber);

            yield return PlayWaveToCompletion();

            Assert.IsTrue(WaveRewardSvc.HasUnclaimedRewards);
            Assert.AreEqual(2, WaveRewardSvc.LastSummary.WaveNumber);
            WaveRewardSvc.ClaimRewards();
            Assert.AreEqual(3, Game.CurrentWaveNumber);
        }
    }
}
