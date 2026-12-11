using NUnit.Framework;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class CurrencyManagementTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void Coins_AddAndSpend_HandlesExactBalanceInsufficientFundsAndNegativeInput()
        {
            int initial = env.GameState.Coins; // 1000

            env.GameState.AddCoins(250);
            Assert.AreEqual(initial + 250, env.GameState.Coins);

            // Zero or negative additions do nothing
            env.GameState.AddCoins(0);
            env.GameState.AddCoins(-100);
            Assert.AreEqual(initial + 250, env.GameState.Coins);

            // Insufficient funds leaves balance intact
            Assert.IsFalse(env.GameState.TrySpendCoins(initial + 251));
            Assert.AreEqual(initial + 250, env.GameState.Coins);

            // Negative spend rejected
            Assert.IsFalse(env.GameState.TrySpendCoins(-10));
            Assert.AreEqual(initial + 250, env.GameState.Coins);

            // Exact balance succeeds and leaves 0
            Assert.IsTrue(env.GameState.TrySpendCoins(initial + 250));
            Assert.AreEqual(0, env.GameState.Coins);
        }

        [Test]
        public void EnergyMaterialsGemsReputation_AddAndSpend_BehaveConsistently()
        {
            // Energy
            Assert.IsFalse(env.GameState.TrySpendEnergy(999));
            Assert.IsTrue(env.GameState.TrySpendEnergy(15));
            Assert.AreEqual(30, env.GameState.Energy);
            env.GameState.AddEnergy(10);
            Assert.AreEqual(40, env.GameState.Energy);

            // Materials
            Assert.IsFalse(env.GameState.TrySpendMaterials(1));
            env.GameState.AddMaterials(5);
            Assert.IsTrue(env.GameState.TrySpendMaterials(3));
            Assert.AreEqual(2, env.GameState.Materials);

            // Gems & First Perfect Stay one-time bonus
            int bonus = env.GameState.GrantFirstPerfectStayGems();
            Assert.Greater(bonus, 0);
            Assert.AreEqual(bonus, env.GameState.Gems);
            Assert.AreEqual(0, env.GameState.GrantFirstPerfectStayGems());
            Assert.IsFalse(env.GameState.TrySpendGems(bonus + 1));
            Assert.IsTrue(env.GameState.TrySpendGems(bonus));
            Assert.AreEqual(0, env.GameState.Gems);

            // Reputation
            Assert.IsFalse(env.GameState.HasReputation(1));
            env.GameState.AddReputation(12);
            Assert.IsTrue(env.GameState.HasReputation(12));
        }

        [Test]
        public void ResortValue_CannotBeSpent()
        {
            int rvBefore = env.GameState.ResortValue;
            env.GameState.AddResortValue(50);
            Assert.AreEqual(rvBefore + 50, env.GameState.ResortValue);

            Assert.IsFalse(env.GameState.TrySpendResortValue(10));
            Assert.AreEqual(rvBefore + 50, env.GameState.ResortValue);
        }
    }
}