using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationClipTransitionTests : LoggedTestBase
    {
        [Test]
        public void TransitionAndDirectRequestCarryIdenticalPlaybackIntent()
        {
            var clip = new AnimationClip { name = "TransitionIntentClip" };
            try
            {
                var range = new AnimationClipRange(0.2f, 0.8f);
                var fade = new AnimationFade(0.25f, 0.75f, 3d, AnimationFadeEasing.SmoothStep);
                var rootMotion = new AnimationRootMotionPolicy(
                    AnimationRootMotionMode.Provide,
                    RootMotionAxis.Horizontal,
                    0.5f,
                    0.25f,
                    0.1f,
                    0.9f);
                var transition = new AnimationClipTransition(
                    clip,
                    fade,
                    range,
                    2f,
                    AnimationLoopMode.Loop,
                    rootMotion,
                    AnimationPlaybackTimeMode.TickDriven,
                    true);

                AnimationClipRequest fromTransition = transition.CreateRequest(
                    11,
                    12,
                    1,
                    0.4d,
                    0.6f,
                    7);
                var direct = new AnimationClipRequest(
                    11,
                    12,
                    1,
                    clip,
                    0.4d,
                    0.6f,
                    true,
                    7,
                    2f,
                    AnimationLoopMode.Loop,
                    rootMotion,
                    AnimationPlaybackTimeMode.TickDriven,
                    range);

                Assert.AreSame(direct.Clip, fromTransition.Clip);
                Assert.AreEqual(direct.Range.EndNormalized, fromTransition.Range.EndNormalized);
                Assert.AreEqual(direct.Speed, fromTransition.Speed);
                Assert.AreEqual(direct.Loop, fromTransition.Loop);
                Assert.AreEqual(direct.TimeMode, fromTransition.TimeMode);
                Assert.AreEqual(direct.HoldLastFrame, fromTransition.HoldLastFrame);
                Assert.AreEqual(direct.LocalTime, fromTransition.LocalTime);
                Assert.AreEqual(direct.Weight, fromTransition.Weight);
                Assert.AreEqual(direct.Key, fromTransition.Key);
                Assert.AreEqual(fade.Duration, transition.Fade.Duration);
                Assert.AreEqual(fade.TargetWeight, transition.Fade.TargetWeight);
                Assert.IsTrue(transition.HasFade);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
