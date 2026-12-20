using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationPlaybackTimeModeTests
    {
        [Test]
        public void ClipRequest_InvalidTimeModeFallsBackToInherit()
        {
            var request = new AnimationClipRequest(
                1,
                0,
                0,
                null,
                0d,
                1f,
                timeMode: (AnimationPlaybackTimeMode)byte.MaxValue);

            Assert.AreEqual(AnimationPlaybackTimeMode.Inherit, request.TimeMode);
        }

        [Test]
        public void ClipRequest_DefaultsToInheritAndCarriesAnExplicitMode()
        {
            var clip = new AnimationClip { name = "PlaybackTimeModeClip" };
            try
            {
                var inherited = new AnimationClipRequest(1, 0, 0, clip, 0d, 1f);
                var external = new AnimationClipRequest(
                    2,
                    0,
                    0,
                    clip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.External);
                var tickDriven = new AnimationClipRequest(
                    3,
                    0,
                    0,
                    clip,
                    0d,
                    1f,
                    timeMode: AnimationPlaybackTimeMode.TickDriven);

                Assert.AreEqual(AnimationPlaybackTimeMode.Inherit, inherited.TimeMode);
                Assert.AreEqual(AnimationPlaybackTimeMode.External, external.TimeMode);
                Assert.AreEqual(AnimationPlaybackTimeMode.TickDriven, tickDriven.TimeMode);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
