using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.PlayMode
{
    public class WorkersAndAreasPlayModeTests : IslandSceneFixture
    {
        [UnityTest]
        public IEnumerator WorkerMove_DuringActiveWave_SucceedsAndCountsAsPlayerAction()
        {
            int moves = 0;
            Workers.WorkerMoved += (a, b) => moves++;

            Assert.IsTrue(Game.TryStartWave());
            yield return WaitUntil(
                () => Game.CurrentState == ResortState.WAVE_INCOMING || Game.CurrentState == ResortState.WAVE_ACTIVE,
                "wave to begin");

            Assert.IsFalse(WaveRewardSvc.PlayerActedInCurrentWave);
            Assert.IsTrue(TryMoveAnyWorker(), "No valid worker move found");

            Assert.AreEqual(1, moves);
            Assert.IsTrue(WaveRewardSvc.PlayerActedInCurrentWave);

            yield return WaitForState(ResortState.WAVE_COMPLETE);
            Assert.IsTrue(WaveRewardSvc.HasUnclaimedRewards);
        }

        [UnityTest]
        public IEnumerator WorkerMove_ToSameBuilding_IsRejected()
        {
            Assert.AreEqual(MoveResult.SameBuilding, Workers.TryMoveWorker(GuestNeedType.Rooms, GuestNeedType.Rooms));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Area_LockedWithoutReputation_ThenPurchasableAndRegistered()
        {
            Assert.AreEqual(AreaState.Locked, Areas.GetState(AreaType.Spa));
            Assert.AreEqual(PurchaseResult.NotEligible, Areas.TryPurchase(AreaType.Spa));
            Assert.IsFalse(Areas.IsActivated(AreaType.Spa));

            Game.AddReputation(Areas.GetRequiredReputation(AreaType.Spa));
            Game.AddCoins(AreaActivationService.GetCost(AreaType.Spa));
            int coinsBefore = Game.Coins;

            Assert.AreEqual(AreaState.Available, Areas.GetState(AreaType.Spa));
            Assert.AreEqual(PurchaseResult.Success, Areas.TryPurchase(AreaType.Spa));

            Assert.IsTrue(Areas.IsActivated(AreaType.Spa));
            Assert.AreEqual(AreaState.Unlocked, Areas.GetState(AreaType.Spa));
            Assert.AreEqual(coinsBefore - AreaActivationService.GetCost(AreaType.Spa), Game.Coins);

            Building spa = Buildings.GetBuildingByType(BuildingType.Spa);
            Assert.IsNotNull(spa);
            Assert.IsTrue(spa.gameObject.activeInHierarchy);

            Assert.AreEqual(PurchaseResult.AlreadyUnlocked, Areas.TryPurchase(AreaType.Spa));
            yield return null;
        }

        [UnityTest]
        public IEnumerator Area_PurchaseIsBlocked_WhileWaveIsInProgress()
        {
            Game.AddReputation(Areas.GetRequiredReputation(AreaType.Spa));
            Game.AddCoins(AreaActivationService.GetCost(AreaType.Spa));

            Assert.IsTrue(Game.TryStartWave());
            yield return null;

            Assert.AreEqual(PurchaseResult.WaveInProgress, Areas.TryPurchase(AreaType.Spa));
            Assert.IsFalse(Areas.IsActivated(AreaType.Spa));
        }

        [UnityTest]
        public IEnumerator Area_UnlockedBeforeSave_IsRestoredAfterSceneReload()
        {
            Game.AddReputation(Areas.GetRequiredReputation(AreaType.Spa));
            Game.AddCoins(AreaActivationService.GetCost(AreaType.Spa));
            Assert.AreEqual(PurchaseResult.Success, Areas.TryPurchase(AreaType.Spa));

            Progress.SaveProgress();
            yield return ReloadIsland();

            Assert.IsTrue(Areas.IsActivated(AreaType.Spa));
        }

        [UnityTest]
        public IEnumerator Pool_UnlockedAfterThreeWaves_IsServedInNextWave()
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                yield return PlayWaveToCompletion();
                WaveRewardSvc.ClaimRewards();
            }

            Game.AddReputation(Areas.GetRequiredReputation(AreaType.Pool));
            Game.AddCoins(AreaActivationService.GetCost(AreaType.Pool));

            Assert.IsFalse(Game.IsNeedUnlocked(GuestNeedType.Relax));
            Assert.AreEqual(PurchaseResult.Success, Areas.TryPurchase(AreaType.Pool));
            Assert.IsTrue(Areas.IsActivated(AreaType.Pool));
            Assert.IsTrue(Game.IsNeedUnlocked(GuestNeedType.Relax));

            yield return PlayWaveToCompletion();

            Assert.AreEqual(4, WaveRewardSvc.LastSummary.WaveNumber);
            Assert.Greater(Needs.GetArrived(GuestNeedType.Relax), 0);
            Assert.AreEqual(Needs.GetArrived(GuestNeedType.Relax), Needs.GetServed(GuestNeedType.Relax));
        }
    }
}