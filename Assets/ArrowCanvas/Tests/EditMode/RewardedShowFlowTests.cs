using System.Collections.Generic;
using ArrowCanvas.Ads;
using NUnit.Framework;

namespace ArrowCanvas.Tests.EditMode
{
    /// <summary>Ordering rules for one rewarded showing, independent of the ad SDK.</summary>
    public sealed class RewardedShowFlowTests
    {
        private RewardedShowFlow _flow;
        private List<RewardedOutcome> _outcomes;

        [SetUp]
        public void SetUp()
        {
            _flow = new RewardedShowFlow();
            _outcomes = new List<RewardedOutcome>();
            _flow.Begin(_outcomes.Add);
        }

        [Test]
        public void RewardThenClose_GrantsOnceWithoutWaiting()
        {
            _flow.Rewarded();
            Assert.IsEmpty(_outcomes, "nothing is reported before the ad closes");
            Assert.IsFalse(_flow.Closed(), "no grace wait needed once the reward arrived");
            CollectionAssert.AreEqual(new[] { RewardedOutcome.Rewarded }, _outcomes);
            Assert.IsFalse(_flow.IsActive);
        }

        [Test]
        public void RewardArrivingAfterClose_InsideGrace_StillGrants()
        {
            Assert.IsTrue(_flow.Closed(), "closing without a reward starts the grace wait");
            Assert.IsEmpty(_outcomes);
            _flow.Rewarded();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.Rewarded }, _outcomes);
            _flow.GraceExpired();
            Assert.AreEqual(1, _outcomes.Count, "grace expiry after the reward reports nothing more");
        }

        [Test]
        public void CloseWithoutReward_AfterGrace_IsDismissedEarly()
        {
            Assert.IsTrue(_flow.Closed());
            _flow.GraceExpired();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.DismissedEarly }, _outcomes);
        }

        [Test]
        public void LateRewardAfterGrace_IsIgnored()
        {
            _flow.Closed();
            _flow.GraceExpired();
            _flow.Rewarded();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.DismissedEarly }, _outcomes);
        }

        [Test]
        public void DisplayFailure_IsUnavailable_AndLaterCallbacksAreIgnored()
        {
            _flow.Failed();
            _flow.Rewarded();
            _flow.Closed();
            _flow.GraceExpired();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.Unavailable }, _outcomes);
        }

        [Test]
        public void DuplicateRewardCallbacks_GrantOnce()
        {
            _flow.Rewarded();
            _flow.Rewarded();
            _flow.Closed();
            _flow.Closed();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.Rewarded }, _outcomes);
        }

        [Test]
        public void FlowCanBeReusedForTheNextAd()
        {
            _flow.Rewarded();
            _flow.Closed();
            _flow.Begin(_outcomes.Add);
            Assert.IsTrue(_flow.IsActive);
            _flow.Closed();
            _flow.GraceExpired();
            CollectionAssert.AreEqual(new[] { RewardedOutcome.Rewarded, RewardedOutcome.DismissedEarly }, _outcomes);
        }
    }
}
