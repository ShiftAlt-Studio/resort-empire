using System.Reflection;
using NUnit.Framework;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class WaveRewardsTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void StaticCalculators_ComputeExpectedCoinsEnergyAndResortValue()
        {
            Assert.AreEqual(160, WaveRewards.CalculateCoins(10, WaveRating.FourStars)); // 10 * 16 * 1.0
            Assert.AreEqual(208, WaveRewards.CalculateCoins(10, WaveRating.Perfect));   // 10 * 16 * 1.3
            Assert.AreEqual(64, WaveRewards.CalculateCoins(10, WaveRating.OneStar));    // 10 * 16 * 0.4

            // Edge case: 0 wave units guarantees at least 1 coin
            Assert.AreEqual(1, WaveRewards.CalculateCoins(0, WaveRating.OneStar));

            Assert.AreEqual(0, WaveRewards.CalculateEnergy(WaveRating.OneStar));
            Assert.AreEqual(3, WaveRewards.CalculateEnergy(WaveRating.FourStars));
            Assert.AreEqual(5, WaveRewards.CalculateEnergy(WaveRating.Perfect));

            Assert.AreEqual(5, WaveRewards.CalculateResortValue(WaveRating.OneStar));
            Assert.AreEqual(15, WaveRewards.CalculateResortValue(WaveRating.FourStars));
            Assert.AreEqual(25, WaveRewards.CalculateResortValue(WaveRating.Perfect));
        }

        [Test]
        public void WaveRewardService_GrantsCurrenciesAndMaterials_OnPerfectWaveWithPlayerAction()
        {
            int coinsBefore = env.GameState.Coins;
            int energyBefore = env.GameState.Energy;
            int rvBefore = env.GameState.ResortValue;
            int matBefore = env.GameState.Materials;

            env.GameState.TryStartWave();

            // Simulate player action during active wave
            env.WorkerAllocation.TryMoveWorker(GuestNeedType.Drinks, GuestNeedType.Food);

            // Add and serve 10 units with 0s wait
            AddDemand(GuestNeedType.Rooms, 10);
            env.NeedAggregator.TryBeginService(GuestNeedType.Rooms, 10);
            env.NeedAggregator.CompleteService(GuestNeedType.Rooms, 10);

            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            Assert.IsTrue(env.WaveReward.HasUnclaimedRewards);
            Assert.AreEqual(WaveRating.Perfect, env.WaveReward.LastSummary.Rating);
            Assert.AreEqual(208, env.WaveReward.LastSummary.CoinsGranted);
            Assert.AreEqual(5, env.WaveReward.LastSummary.EnergyGranted);
            Assert.AreEqual(25, env.WaveReward.LastSummary.ResortValueGranted);
            Assert.AreEqual(3, env.WaveReward.LastSummary.MaterialsGranted);

            Assert.AreEqual(coinsBefore + 208, env.GameState.Coins);
            Assert.AreEqual(energyBefore + 5, env.GameState.Energy);
            Assert.AreEqual(rvBefore + 25, env.GameState.ResortValue);
            Assert.AreEqual(matBefore + 3, env.GameState.Materials);

            // Claiming advances wave and is idempotent
            env.WaveReward.ClaimRewards();
            Assert.IsFalse(env.WaveReward.HasUnclaimedRewards);
            Assert.AreEqual(2, env.GameState.CurrentWaveNumber);
            Assert.AreEqual(ResortState.AWAITING_WAVE, env.GameState.CurrentState);

            env.WaveReward.ClaimRewards();
            Assert.AreEqual(2, env.GameState.CurrentWaveNumber);
        }

        [Test]
        public void WaveRewardService_NoMaterialsGranted_BelowFourStars()
        {
            env.GameState.TryStartWave();
            // No player action -> capped at TwoStars -> 0 materials
            AddDemand(GuestNeedType.Rooms, 5);
            env.NeedAggregator.TryBeginService(GuestNeedType.Rooms, 5);
            env.NeedAggregator.CompleteService(GuestNeedType.Rooms, 5);

            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            Assert.AreEqual(WaveRating.TwoStars, env.WaveReward.LastSummary.Rating);
            Assert.AreEqual(0, env.WaveReward.LastSummary.MaterialsGranted);
            Assert.AreEqual(0, env.GameState.Materials);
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