using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ResortEmpire.Core;

namespace ResortEmpire.Tests.PlayMode
{
    public class VipPlayModeTests : IslandSceneFixture
    {
        private const float VipTimeScale = 20f;

        [UnityTest]
        public IEnumerator VipOffer_AppearsAfterThirdCompletedWave()
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                Assert.IsFalse(VipOffers.HasAvailableOffer, $"Offer appeared too early before wave {wave}");
                yield return PlayWaveToCompletion();
                WaveRewardSvc.ClaimRewards();
            }

            Assert.AreEqual(ResortState.AWAITING_WAVE, Game.CurrentState);
            Assert.IsTrue(VipOffers.HasAvailableOffer);
            Assert.IsNotNull(VipOffers.Current.Guest);
        }

        [UnityTest]
        public IEnumerator VipVisit_FromAcceptedOfferToClaimedRewards()
        {
            Assert.IsTrue(VipOffers.TryRefreshGuestOffer(out VipOffer offer));
            Assert.IsTrue(VipOffers.HasAvailableOffer);

            int reputationBefore = Game.Reputation;
            int coinsBefore = Game.Coins;
            Game.AddMaterials(30);

            VipVisitResult result = default;
            bool ended = false;
            VipVisits.VisitEnded += r =>
            {
                result = r;
                ended = true;
            };

            Assert.IsTrue(VipOffers.Accept());
            Assert.IsTrue(VipVisits.IsActive);
            Assert.AreEqual(offer.Guest.GuestName, VipVisits.Guest.GuestName);

            Assert.Greater(VipVisits.ServeAll(), 0);

            Time.timeScale = VipTimeScale;
            yield return WaitUntil(() => ended, "VIP visit to end", 90f);
            Time.timeScale = 1f;

            Assert.IsFalse(VipVisits.IsActive);
            Assert.IsFalse(result.TimedOut);
            Assert.AreEqual(result.TotalMain, result.CompletedMain);
            Assert.GreaterOrEqual(result.Stars, 1);

            Assert.IsTrue(VipRewards.HasUnclaimedRewards);
            VipRewardSummary summary = VipRewards.LastSummary;
            Assert.AreEqual(reputationBefore + summary.ReputationGranted, Game.Reputation);
            Assert.AreEqual(coinsBefore + summary.CoinsGranted, Game.Coins);

            VipRewards.ClaimRewards();
            Assert.IsFalse(VipRewards.HasUnclaimedRewards);
        }

        [UnityTest]
        public IEnumerator VipOffer_Declined_ClearsCurrentOfferWithoutStartingVisit()
        {
            Assert.IsTrue(VipOffers.TryRefreshGuestOffer(out VipOffer _));

            Assert.IsTrue(VipOffers.Decline());

            Assert.IsFalse(VipOffers.HasAvailableOffer);
            Assert.IsFalse(VipVisits.IsActive);
            yield return null;
        }
    }
}
