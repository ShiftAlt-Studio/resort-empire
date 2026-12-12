using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.PlayMode
{
    public class InterruptionPlayModeTests : IslandSceneFixture
    {
        [UnityTest]
        public IEnumerator PauseAndSave_ThenSceneReload_RestoresWaveAndFinishesIt()
        {
            Assert.IsTrue(Game.TryStartWave());
            yield return WaitUntil(
                () => Game.CurrentState == ResortState.WAVE_INCOMING && Arrival.Elapsed > 1f,
                "arrival to progress");
            TryMoveAnyWorker();

            int waveBefore = Game.CurrentWaveNumber;
            int coinsBefore = Game.Coins;
            float elapsedBefore = Arrival.Elapsed;
            int servedBefore = TotalServed();

            WavePause.PauseAndSaveWave();
            Progress.SaveProgress();

            Assert.AreEqual(ResortState.WAVE_PAUSED, Game.CurrentState);
            Assert.IsTrue(WavePauseController.HasSavedWave());

            yield return ReloadIsland();

            Assert.IsTrue(
                Game.CurrentState == ResortState.WAVE_INCOMING || Game.CurrentState == ResortState.WAVE_ACTIVE,
                $"Unexpected state after restore: {Game.CurrentState}");
            Assert.AreEqual(waveBefore, Game.CurrentWaveNumber);
            Assert.AreEqual(coinsBefore, Game.Coins);
            Assert.GreaterOrEqual(Arrival.Elapsed, elapsedBefore - 0.05f);
            Assert.GreaterOrEqual(TotalServed(), servedBefore);

            yield return WaitForState(ResortState.WAVE_COMPLETE);

            Assert.IsTrue(WaveRewardSvc.HasUnclaimedRewards);
            Assert.AreEqual(waveBefore, WaveRewardSvc.LastSummary.WaveNumber);
            Assert.IsTrue(WaveRewardSvc.PlayerActedInCurrentWave);
        }

        [UnityTest]
        public IEnumerator PauseThenResume_ContinuesSameWaveWithoutRestart()
        {
            Assert.IsTrue(Game.TryStartWave());
            yield return WaitUntil(() => Arrival.Elapsed > 0.5f, "arrival to progress");

            Assert.IsTrue(Game.PauseWave());
            float frozen = Arrival.Elapsed;
            yield return new UnityEngine.WaitForSeconds(0.5f);
            Assert.AreEqual(frozen, Arrival.Elapsed, 0.01f);

            Assert.IsTrue(Game.ResumeWave());
            Assert.AreEqual(1, Game.CurrentWaveNumber);
            yield return WaitForState(ResortState.WAVE_COMPLETE);
            Assert.AreEqual(1, WaveRewardSvc.LastSummary.WaveNumber);
        }

        [UnityTest]
        public IEnumerator CompletedWaveRewards_SurviveSceneReload()
        {
            yield return PlayWaveToCompletion();
            WaveRewardSvc.ClaimRewards();
            int coinsAfterClaim = Game.Coins;
            Progress.SaveProgress();

            yield return ReloadIsland();

            Assert.AreEqual(ResortState.AWAITING_WAVE, Game.CurrentState);
            Assert.AreEqual(2, Game.CurrentWaveNumber);
            Assert.AreEqual(coinsAfterClaim, Game.Coins);
        }
    }
}
