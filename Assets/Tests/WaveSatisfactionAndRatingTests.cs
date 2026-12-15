using System.Reflection;
using NUnit.Framework;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.EditMode
{
    public class WaveSatisfactionAndRatingTests
    {
        private TestHarness env;

        [SetUp]
        public void SetUp() => env = new TestHarness();

        [TearDown]
        public void TearDown() => env.Dispose();

        [Test]
        public void RatingCalculator_MapsBoundaryThresholdsCorrectly()
        {
            Assert.AreEqual(WaveRating.Perfect, WaveRatingCalculator.FromSatisfaction(100f));
            Assert.AreEqual(WaveRating.FiveStars, WaveRatingCalculator.FromSatisfaction(99.9f));
            Assert.AreEqual(WaveRating.FiveStars, WaveRatingCalculator.FromSatisfaction(90f));
            Assert.AreEqual(WaveRating.FourStars, WaveRatingCalculator.FromSatisfaction(89.9f));
            Assert.AreEqual(WaveRating.FourStars, WaveRatingCalculator.FromSatisfaction(80f));
            Assert.AreEqual(WaveRating.ThreeStars, WaveRatingCalculator.FromSatisfaction(79.9f));
            Assert.AreEqual(WaveRating.ThreeStars, WaveRatingCalculator.FromSatisfaction(70f));
            Assert.AreEqual(WaveRating.TwoStars, WaveRatingCalculator.FromSatisfaction(69.9f));
            Assert.AreEqual(WaveRating.TwoStars, WaveRatingCalculator.FromSatisfaction(55f));
            Assert.AreEqual(WaveRating.OneStar, WaveRatingCalculator.FromSatisfaction(54.9f));
            Assert.AreEqual(WaveRating.OneStar, WaveRatingCalculator.FromSatisfaction(0f));
        }

        [Test]
        public void RatingCalculator_WithoutPlayerAction_CapsAtTwoStars()
        {
            Assert.AreEqual(WaveRating.TwoStars, WaveRatingCalculator.FromSatisfaction(100f, hadPlayerAction: false));
            Assert.AreEqual(WaveRating.TwoStars, WaveRatingCalculator.FromSatisfaction(85f, hadPlayerAction: false));
            Assert.AreEqual(WaveRating.TwoStars, WaveRatingCalculator.FromSatisfaction(70f, hadPlayerAction: false));
            Assert.AreEqual(WaveRating.OneStar, WaveRatingCalculator.FromSatisfaction(45f, hadPlayerAction: false));
        }

        [Test]
        public void WaveSatisfaction_AllUnitsSeatedWithinGracePeriod_Gives100Percent()
        {
            env.GameState.TryStartWave();
            SimulateUnitSeated(GuestNeedType.Rooms, 0f);
            SimulateUnitSeated(GuestNeedType.Drinks, 5f);
            SimulateUnitSeated(GuestNeedType.Food, 10f);

            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            Assert.AreEqual(100f, env.WaveSatisfaction.LastResult, 0.01f);
        }

        [Test]
        public void WaveSatisfaction_ExcessiveWaitTime_NeverDropsBelowWaveFloor40Percent()
        {
            env.GameState.TryStartWave();
            SimulateUnitSeated(GuestNeedType.Rooms, 60f);
            SimulateUnitSeated(GuestNeedType.Drinks, 90f);

            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            // Unit floor is 0.25 (25%), clamped up to waveFloor (40%)
            Assert.AreEqual(40f, env.WaveSatisfaction.LastResult, 0.01f);
        }

        [Test]
        public void WaveSatisfaction_OceanViewWeightAndBuildingQualityBonus_AffectScore()
        {
            env.BuildingRegistry.Register(env.Bungalows);
            env.Bungalows.SetLevel(5); // +10% BaseQuality bonus

            env.GameState.TryStartWave();
            // Rooms: 20s wait -> midpoint between 10s (1.0) and 30s (0.25) = 0.625, weight 1.0
            SimulateUnitSeated(GuestNeedType.Rooms, 20f);
            // OceanView: 20s wait -> 0.625 + 0.10 quality bonus = 0.725, weight 1.5
            SimulateUnitSeated(GuestNeedType.OceanView, 20f);

            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            float expected = ((0.625f * 1.0f + 0.725f * 1.5f) / 2.5f) * 100f;
            Assert.AreEqual(expected, env.WaveSatisfaction.LastResult, 0.05f);
        }

        [Test]
        public void WaveSatisfaction_EmptyWaveWithZeroUnits_DefaultsTo100PercentWithoutNaN()
        {
            env.GameState.TryStartWave();
            env.GameState.FinishArrival();
            env.GameState.CompleteWave();

            Assert.AreEqual(100f, env.WaveSatisfaction.LastResult, 0.01f);
        }

        private void SimulateUnitSeated(GuestNeedType need, float waitSeconds)
        {
            MethodInfo method = typeof(WaveSatisfaction).GetMethod(
                "HandleUnitSeated",
                BindingFlags.Instance | BindingFlags.NonPublic);
            method.Invoke(env.WaveSatisfaction, new object[] { need, waitSeconds });
        }
    }
}