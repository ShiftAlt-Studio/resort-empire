using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class PersistentProgressSaveLoadTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void SaveAndLoad_RestoresCurrenciesBuildingsManagersSpecialistsAreasAndWorkers()
        {
            // Progress game state
            env.GameState.RestoreSnapshot(5, 3500, 32, 1250, ResortState.AWAITING_WAVE);
            env.GameState.AddMaterials(7);
            env.GameState.AddReputation(15);
            env.GameState.GrantFirstPerfectStayGems();

            // Unlock Pool & Spa
            Assert.AreEqual(PurchaseResult.Success, env.AreaActivation.TryPurchase(AreaType.Pool));
            env.GameState.AddCoins(4000);
            Assert.AreEqual(PurchaseResult.Success, env.AreaActivation.TryPurchase(AreaType.Spa));

            // Upgrade buildings and hire manager + specialist
            env.Reception.SetLevel(4);
            env.BeachBar.SetLevel(2);
            Assert.AreEqual(HireResult.Success, env.StaffHiring.TryHireManager(env.Reception));
            Assert.AreEqual(SpecialistHireResult.Success, env.Specialist.TryHire(SpecialistType.Butler));

            // Hire 1 extra worker (Pool gave +1 -> 3 assigned, Pool unlocked -> 4 slots, cap 3; upgrade Restaurant to 4 -> 5 slots, cap 4)
            env.Restaurant.SetLevel(4);
            Assert.AreEqual(HireResult.Success, env.StaffHiring.TryHireWorker(GuestNeedType.Food));

            int expectedCoins = env.GameState.Coins;
            int expectedEnergy = env.GameState.Energy;
            int expectedRv = env.GameState.ResortValue;
            int expectedMat = env.GameState.Materials;
            int expectedGems = env.GameState.Gems;
            int expectedRep = env.GameState.Reputation;
            int expectedWorkers = env.GameState.AvailableWorkers;
            int expectedWorkerCost = env.StaffHiring.WorkerCost;

            env.PersistentProgress.SaveProgress();

            // Tear down scene objects without clearing PlayerPrefs and boot fresh session
            env.DisposeSceneObjectsOnly();
            env = new TestHarness(clearSaveKeys: false);
            SaveLoadResult loadResult = env.PersistentProgress.LoadProgress();

            Assert.AreEqual(SaveLoadResult.Loaded, loadResult);
            Assert.AreEqual(5, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(expectedCoins, env.GameState.Coins);
            Assert.AreEqual(expectedEnergy, env.GameState.Energy);
            Assert.AreEqual(expectedRv, env.GameState.ResortValue);
            Assert.AreEqual(expectedMat, env.GameState.Materials);
            Assert.AreEqual(expectedGems, env.GameState.Gems);
            Assert.AreEqual(expectedRep, env.GameState.Reputation);
            Assert.IsTrue(env.GameState.FirstPerfectStayRewarded);
            Assert.AreEqual(expectedWorkers, env.GameState.AvailableWorkers);

            Assert.IsTrue(env.AreaActivation.IsActivated(AreaType.Pool));
            Assert.IsTrue(env.AreaActivation.IsActivated(AreaType.Spa));
            Assert.AreEqual(4, env.Reception.Level);
            Assert.AreEqual(2, env.BeachBar.Level);
            Assert.AreEqual(4, env.Restaurant.Level);
            Assert.IsTrue(env.Reception.HasManager);
            Assert.IsFalse(env.BeachBar.HasManager);
            Assert.IsTrue(env.Specialist.IsHired(SpecialistType.Butler));
            Assert.AreEqual(1, env.WorkerAllocation.GetWorkerCount(GuestNeedType.Food));
            Assert.AreEqual(expectedWorkerCost, env.StaffHiring.WorkerCost);
        }

        [Test]
        public void ActiveWaveInterruption_RestoresWaveStateQueuesBoostsAndVipVisit()
        {
            env.GameState.RestoreSnapshot(4, 2000, 40, 900, ResortState.AWAITING_WAVE);
            env.GameState.TryStartWave();

            // Activate speed-up boost on Rooms
            Assert.AreEqual(SpeedUpResult.Success, env.SpeedUp.TrySpeedUp(GuestNeedType.Rooms));
            float remainingBoost = env.SpeedUp.GetRemainingSeconds(GuestNeedType.Rooms);

            // Simulate wave progress
            AddDemand(GuestNeedType.Rooms, 6);
            env.NeedAggregator.TryBeginService(GuestNeedType.Rooms, 3);
            env.NeedAggregator.CompleteService(GuestNeedType.Rooms, 2);
            env.GameState.FinishArrival(); // WAVE_ACTIVE

            // Start a VIP visit and begin first request
            env.GameState.AddMaterials(20);
            var offer = new VipOffer(VipTable.Get(VipGuestType.TravelBlogger), 180f);
            MethodInfo acceptMethod = typeof(VipVisitService).GetMethod(
                "HandleOfferAccepted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            acceptMethod.Invoke(env.VipVisit, new object[] { offer });
            Assert.AreEqual(VipFixResult.Success, env.VipVisit.Fix(0));
            Assert.IsTrue(env.VipVisit.StartRequest(0));

            // Pause & save interrupted wave + persistent progress
            env.WavePause.PauseAndSaveWave();
            env.PersistentProgress.SaveProgress();

            // Reboot fresh session
            env.DisposeSceneObjectsOnly();
            env = new TestHarness(clearSaveKeys: false);

            Assert.AreEqual(SaveLoadResult.Loaded, env.PersistentProgress.LoadProgress());
            Assert.IsTrue(env.WavePause.TryRestoreSavedWave());

            Assert.AreEqual(4, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(ResortState.WAVE_ACTIVE, env.GameState.CurrentState);
            Assert.AreEqual(6, env.NeedAggregator.GetArrived(GuestNeedType.Rooms));
            Assert.AreEqual(2, env.NeedAggregator.GetServed(GuestNeedType.Rooms));
            Assert.AreEqual(1, env.NeedAggregator.GetInService(GuestNeedType.Rooms));
            Assert.AreEqual(3, env.NeedAggregator.GetWaiting(GuestNeedType.Rooms));

            Assert.AreEqual(SpeedUpState.Active, env.SpeedUp.GetState(GuestNeedType.Rooms));
            Assert.AreEqual(remainingBoost, env.SpeedUp.GetRemainingSeconds(GuestNeedType.Rooms), 0.01f);

            Assert.IsTrue(env.VipVisit.IsActive);
            Assert.AreEqual(VipGuestType.TravelBlogger, env.VipVisit.Guest.Type);
            Assert.AreEqual(VipRequestState.InProgress, env.VipVisit.Requests[0].State);
        }

        [Test]
        public void WaveCompleteBeforeClaim_RestoresWithoutDuplicateRewards()
        {
            int coinsBefore = env.GameState.Coins;

            env.GameState.TryStartWave();
            env.WorkerAllocation.TryMoveWorker(GuestNeedType.Drinks, GuestNeedType.Food);
            AddDemand(GuestNeedType.Rooms, 5);
            env.NeedAggregator.TryBeginService(GuestNeedType.Rooms, 5);
            env.NeedAggregator.CompleteService(GuestNeedType.Rooms, 5);
            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            int coinsAfterGrant = env.GameState.Coins;
            Assert.Greater(coinsAfterGrant, coinsBefore);
            Assert.IsTrue(env.WaveReward.HasUnclaimedRewards);

            // Player quits BEFORE clicking Claim
            env.PersistentProgress.SaveProgress();

            // Restart game
            env.DisposeSceneObjectsOnly();
            env = new TestHarness(clearSaveKeys: false);
            Assert.AreEqual(SaveLoadResult.Loaded, env.PersistentProgress.LoadProgress());

            // Must still be in WAVE_COMPLETE on Wave 1 with exact same coins (no double grant!)
            Assert.AreEqual(1, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(ResortState.WAVE_COMPLETE, env.GameState.CurrentState);
            Assert.AreEqual(coinsAfterGrant, env.GameState.Coins);
            Assert.IsTrue(env.WaveReward.HasUnclaimedRewards);

            // Claiming now advances to Wave 2 without granting coins again
            env.WaveReward.ClaimRewards();
            Assert.AreEqual(coinsAfterGrant, env.GameState.Coins);
            Assert.AreEqual(2, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(ResortState.AWAITING_WAVE, env.GameState.CurrentState);
        }

        [Test]
        public void MissingOrCorruptedSaveData_FallsBackSafelyWithoutExceptions()
        {
            // 1. Missing save data
            TestHarness.ClearSaveKeys();
            Assert.AreEqual(SaveLoadResult.NoSaveData, env.PersistentProgress.LoadProgress());
            Assert.AreEqual(1, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(1000, env.GameState.Coins);

            // 2. Malformed JSON string
            PlayerPrefs.SetString(PersistentProgressService.SaveKey, "{corrupted_json_data!!!");
            PlayerPrefs.SetString(WavePauseController.SaveKey, "not_valid_json");
            PlayerPrefs.Save();

            Assert.DoesNotThrow(() =>
            {
                SaveLoadResult res = env.PersistentProgress.LoadProgress();
                Assert.AreEqual(SaveLoadResult.CorruptedData, res);
                Assert.IsFalse(env.WavePause.TryRestoreSavedWave());
            });
            Assert.AreEqual(1, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(1000, env.GameState.Coins);

            // 3. Structurally valid JSON with tampered negative values
            PlayerPrefs.SetString(PersistentProgressService.SaveKey, "{\"waveNumber\":-5,\"coins\":-999}");
            PlayerPrefs.Save();

            Assert.AreEqual(SaveLoadResult.CorruptedData, env.PersistentProgress.LoadProgress());
            Assert.AreEqual(1000, env.GameState.Coins);
        }

        private void AddDemand(GuestNeedType need, int units)
        {
            MethodInfo method = typeof(NeedAggregator).GetMethod(
                "HandleDemandAdded",
                BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(env.NeedAggregator, new object[] { need, units });
        }
    }
}