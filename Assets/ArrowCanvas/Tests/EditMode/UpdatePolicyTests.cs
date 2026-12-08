using ArrowCanvas.Config;
using NUnit.Framework;

namespace ArrowCanvas.Tests.EditMode
{
    /// <summary>Store-update trigger rules driven by Remote Config.</summary>
    public sealed class UpdatePolicyTests
    {
        private const long Now = 1_800_000_000L;
        private const long Hour = 3600L;

        [TestCase("1.0.0", "1.0.0", 0)]
        [TestCase("1.0.9", "1.0.10", -1)]
        [TestCase("1.2", "1.2.0", 0)]
        [TestCase("2.0.0", "1.99.99", 1)]
        [TestCase("v1.3.0", "1.3.0", 0)]
        [TestCase("1.4.0-beta", "1.4.0", 0)]
        public void Versions_CompareNumerically(string a, string b, int expected)
        {
            Assert.IsTrue(AppVersion.TryParse(a, out var va));
            Assert.IsTrue(AppVersion.TryParse(b, out var vb));
            Assert.AreEqual(expected, System.Math.Sign(va.CompareTo(vb)));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("latest")]
        [TestCase(null)]
        public void MalformedVersions_AreRejected(string text) => Assert.IsFalse(AppVersion.TryParse(text, out _));

        [Test]
        public void NoRemoteValues_NeverPrompts() =>
            Assert.AreEqual(UpdateDecision.None, UpdatePolicy.Evaluate("1.0.0", "", "", "", 0, Now, 72));

        [Test]
        public void BelowMinimum_IsRequired_EvenIfRecentlyPrompted() =>
            Assert.AreEqual(UpdateDecision.Required, UpdatePolicy.Evaluate("1.0.0", "1.0.2", "1.1.0", "1.1.0", Now - 10, Now, 72));

        [Test]
        public void BelowLatest_IsOptional_TheFirstTime() =>
            Assert.AreEqual(UpdateDecision.Optional, UpdatePolicy.Evaluate("1.0.0", "", "1.0.1", "", 0, Now, 72));

        [Test]
        public void OptionalPrompt_IsSnoozed_ForTheInterval()
        {
            Assert.AreEqual(UpdateDecision.None, UpdatePolicy.Evaluate("1.0.0", "", "1.0.1", "1.0.1", Now - 71 * Hour, Now, 72));
            Assert.AreEqual(UpdateDecision.Optional, UpdatePolicy.Evaluate("1.0.0", "", "1.0.1", "1.0.1", Now - 72 * Hour, Now, 72));
        }

        [Test]
        public void NewerLatestVersion_PromptsAgainImmediately() =>
            Assert.AreEqual(UpdateDecision.Optional, UpdatePolicy.Evaluate("1.0.0", "", "1.0.2", "1.0.1", Now - Hour, Now, 72));

        [Test]
        public void UpToDate_NeverPrompts()
        {
            Assert.AreEqual(UpdateDecision.None, UpdatePolicy.Evaluate("1.1.0", "1.0.0", "1.1.0", "", 0, Now, 72));
            Assert.AreEqual(UpdateDecision.None, UpdatePolicy.Evaluate("1.2.0", "1.0.0", "1.1.0", "", 0, Now, 72), "newer than the store (internal build)");
        }

        [Test]
        public void MalformedRemoteValues_NeverBlockThePlayer() =>
            Assert.AreEqual(UpdateDecision.None, UpdatePolicy.Evaluate("1.0.0", "soon", "x.y", "", 0, Now, 72));
    }
}
