using NUnit.Framework;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class BuildingUpgradeAndAreaTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void BuildingUpgrade_EnforcesCoinsMaterialsMaxLevelAndWindow()
        {
            env.GameState.AddCoins(10000);

            // Lv1 -> Lv2 (500 coins, 0 materials)
            int seatsLv1 = env.Reception.Capacity;
            Assert.AreEqual(UpgradeResult.Success, env.BuildingUpgrade.TryUpgrade(env.Reception));
            Assert.AreEqual(2, env.Reception.Level);
            Assert.Greater(env.Reception.Capacity, seatsLv1);

            // Lv2 -> Lv3 (1200 coins, 0 materials)
            Assert.AreEqual(UpgradeResult.Success, env.BuildingUpgrade.TryUpgrade(env.Reception));
            Assert.AreEqual(3, env.Reception.Level);

            // Lv3 -> Lv4 requires 3 materials -> fails without spending coins if materials missing
            int coinsBeforeFail = env.GameState.Coins;
            Assert.AreEqual(UpgradeResult.NotEnoughMaterials, env.BuildingUpgrade.TryUpgrade(env.Reception));
            Assert.AreEqual(3, env.Reception.Level);
            Assert.AreEqual(coinsBeforeFail, env.GameState.Coins);

            // Add enough materials for Lv4 (3) and Lv5 (5)
            env.GameState.AddMaterials(8);
            Assert.AreEqual(UpgradeResult.Success, env.BuildingUpgrade.TryUpgrade(env.Reception));
            Assert.AreEqual(4, env.Reception.Level);
            Assert.AreEqual(5, env.GameState.Materials);

            Assert.AreEqual(UpgradeResult.Success, env.BuildingUpgrade.TryUpgrade(env.Reception));
            Assert.AreEqual(5, env.Reception.Level);
            Assert.AreEqual(0, env.GameState.Materials);

            // Max level reached
            Assert.AreEqual(UpgradeResult.MaxLevel, env.BuildingUpgrade.TryUpgrade(env.Reception));

            // Blocked during active wave
            env.GameState.TryStartWave();
            Assert.AreEqual(UpgradeResult.WaveInProgress, env.BuildingUpgrade.TryUpgrade(env.BeachBar));
        }

        [Test]
        public void AreaActivation_EnforcesWaveReputationCoinsAndGrantsWorker()
        {
            // Initially locked (wave 1, 0 completed waves)
            Assert.AreEqual(AreaState.Locked, env.AreaActivation.GetState(AreaType.Pool));
            Assert.AreEqual(PurchaseResult.NotEligible, env.AreaActivation.TryPurchase(AreaType.Pool));

            // Advance to wave 4 (3 completed waves -> Pool wave requirement met)
            env.GameState.RestoreSnapshot(4, 500, 45, 700, ResortState.AWAITING_WAVE);
            Assert.AreEqual(AreaState.NotAffordable, env.AreaActivation.GetState(AreaType.Pool));
            Assert.AreEqual(PurchaseResult.NotEnoughCoins, env.AreaActivation.TryPurchase(AreaType.Pool));

            // Add coins -> Available -> Purchase unlocks Pool, Relax need, and grants +1 Worker
            int workersBefore = env.GameState.AvailableWorkers;
            env.GameState.AddCoins(1000);
            Assert.AreEqual(AreaState.Available, env.AreaActivation.GetState(AreaType.Pool));

            Assert.AreEqual(PurchaseResult.Success, env.AreaActivation.TryPurchase(AreaType.Pool));
            Assert.AreEqual(AreaState.Unlocked, env.AreaActivation.GetState(AreaType.Pool));
            Assert.IsTrue(env.Pool.gameObject.activeSelf);
            Assert.IsTrue(env.GameState.IsNeedUnlocked(GuestNeedType.Relax));
            Assert.AreEqual(workersBefore + 1, env.GameState.AvailableWorkers);
            Assert.AreEqual(1, env.WorkerAllocation.GetWorkerCount(GuestNeedType.Relax));

            // Duplicate purchase blocked
            Assert.AreEqual(PurchaseResult.AlreadyUnlocked, env.AreaActivation.TryPurchase(AreaType.Pool));

            // Spa requires Reputation >= 1 and 4000 Coins, does NOT grant a worker
            Assert.AreEqual(AreaState.Locked, env.AreaActivation.GetState(AreaType.Spa));
            env.GameState.AddReputation(1);
            env.GameState.AddCoins(4000);
            int workersBeforeSpa = env.GameState.AvailableWorkers;

            Assert.AreEqual(PurchaseResult.Success, env.AreaActivation.TryPurchase(AreaType.Spa));
            Assert.IsTrue(env.AreaActivation.IsActivated(AreaType.Spa));
            Assert.AreEqual(workersBeforeSpa, env.GameState.AvailableWorkers);
        }
    }
}