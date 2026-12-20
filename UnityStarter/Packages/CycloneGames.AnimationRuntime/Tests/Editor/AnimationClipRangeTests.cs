using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationClipRangeTests : LoggedTestBase
    {
        [Test]
        public void DefaultRangeCoversTheWholeClip()
        {
            var range = default(AnimationClipRange);

            Assert.IsTrue(range.IsFull);
            Assert.AreEqual(0f, range.StartNormalized);
            Assert.AreEqual(1f, range.EndNormalized);
            Assert.AreEqual(2d, range.GetLogicalLength(2d), 1e-12d);
            Assert.AreEqual(1.25d, range.ResolveSourceTime(1.25d, 2d, AnimationLoopMode.Clamp), 1e-12d);
        }

        [Test]
        public void NormalizedEndpointsUseDeterministicQ16Storage()
        {
            var range = new AnimationClipRange(0.25f, 1f / 3f);

            Assert.AreEqual(0.25f, range.StartNormalized, 1f / 65535f);
            Assert.AreEqual(1f / 3f, range.EndNormalized, 1f / 65535f);
            Assert.AreEqual(4, AnimationClipRange.SizeBytes);
            Assert.AreEqual(1d, range.GetLogicalLength(12d), 12d / 65535d);
        }

        [Test]
        public void InvalidEndpointsSanitizeToAStableForwardRange()
        {
            var reversed = new AnimationClipRange(0.8f, 0.2f);
            var collapsed = new AnimationClipRange(0.5f, 0.5f);
            var nonFinite = new AnimationClipRange(float.NaN, float.PositiveInfinity);

            Assert.AreEqual(0.2f, reversed.StartNormalized, 1f / 65535f);
            Assert.AreEqual(0.8f, reversed.EndNormalized, 1f / 65535f);
            Assert.Greater(collapsed.EndNormalized, collapsed.StartNormalized);
            Assert.AreEqual(0f, nonFinite.StartNormalized);
            Assert.AreEqual(1f, nonFinite.EndNormalized);
        }

        [TestCase(AnimationLoopMode.Clamp, 0.6d, 0.6d)]
        [TestCase(AnimationLoopMode.Loop, 0.7d, 0.5d)]
        [TestCase(AnimationLoopMode.PingPong, 0.7d, 0.3d)]
        public void LogicalTimeFoldsInsideTheSelectedRange(
            AnimationLoopMode loop,
            double localTime,
            double expectedSourceTime)
        {
            var range = new AnimationClipRange(0.2f, 0.6f);

            Assert.AreEqual(
                expectedSourceTime,
                range.ResolveSourceTime(localTime, 1d, loop),
                2d / 65535d);
        }

        [Test]
        public void SourceTimeNormalizationUsesRangeRelativeProgress()
        {
            var range = new AnimationClipRange(0.25f, 0.75f);

            Assert.AreEqual(0f, range.NormalizeSourceTime(0.25d, 2d), 1e-6f);
            Assert.AreEqual(0.5f, range.NormalizeSourceTime(1d, 2d), 1e-6f);
            Assert.AreEqual(1f, range.NormalizeSourceTime(1.5d, 2d), 1e-6f);
        }
    }
}
