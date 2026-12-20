using System;
using System.Reflection;
using System.Runtime.InteropServices;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationTickTests : LoggedTestBase
    {
        [Test]
        public void None_IsNotValid()
        {
            Assert.IsFalse(AnimationTick.None.IsValid);
        }

        [Test]
        public void FirstStep_IsValid()
        {
            Assert.IsTrue(new AnimationTick(0d, 0L, AnimationTimeSource.Update).IsValid);
        }

        [Test]
        public void NonFiniteClocks_AreClampedToZero()
        {
            var tick = new AnimationTick(double.NaN, double.PositiveInfinity, 1L, AnimationTimeSource.External);
            Assert.AreEqual(0d, tick.ClipTime);
            Assert.AreEqual(0d, tick.TransitionTime);
        }

        [Test]
        public void ConvenienceConstructor_UsesClipTimeAsTransitionTime()
        {
            var tick = new AnimationTick(12.5d, 42L, AnimationTimeSource.LateUpdate);
            Assert.AreEqual(12.5d, tick.ClipTime);
            Assert.AreEqual(12.5d, tick.TransitionTime);
            Assert.AreEqual(42L, tick.StepIndex);
            Assert.AreEqual(AnimationTimeSource.LateUpdate, tick.Source);
            Assert.IsFalse(tick.IsBackward);
            Assert.IsFalse(tick.SuppressEvents);
        }

        [Test]
        public void SeparateClocks_ArePreserved()
        {
            var tick = new AnimationTick(3d, 7d, 9L, AnimationTimeSource.Replay, true, true);
            Assert.AreEqual(3d, tick.ClipTime);
            Assert.AreEqual(7d, tick.TransitionTime);
            Assert.IsTrue(tick.IsBackward);
            Assert.IsTrue(tick.SuppressEvents);
        }

        [Test]
        public unsafe void PublicValueLayout_IsStableOn64BitEditor()
        {
            Assume.That(IntPtr.Size, Is.EqualTo(8), "the supported value layout targets the 64-bit Unity editor");

            Assert.AreEqual(32, sizeof(AnimationTick));
            Assert.AreEqual(24, sizeof(AnimationFade));
            Assert.AreEqual(12, sizeof(AnimationPlaybackHandle));
            Assert.AreEqual(12, sizeof(AnimationPlaybackKey));
            Assert.AreEqual(4, AnimationClipRange.SizeBytes);

            Assert.AreEqual(LayoutKind.Sequential, typeof(AnimationClipRequest).StructLayoutAttribute.Value);

            AssertPublicFieldOrder<AnimationTick>(
                nameof(AnimationTick.ClipTime),
                nameof(AnimationTick.TransitionTime),
                nameof(AnimationTick.StepIndex),
                nameof(AnimationTick.Source),
                nameof(AnimationTick.IsBackward),
                nameof(AnimationTick.SuppressEvents));
            AssertPublicFieldOrder<AnimationFade>(
                nameof(AnimationFade.Duration),
                nameof(AnimationFade.TargetWeight),
                nameof(AnimationFade.Easing),
                nameof(AnimationFade.AbsoluteStartTime));
            AssertPublicFieldOrder<AnimationClipRequest>(
                nameof(AnimationClipRequest.InstanceId),
                nameof(AnimationClipRequest.PlaybackChannel),
                nameof(AnimationClipRequest.ClipChannel),
                nameof(AnimationClipRequest.Layer),
                nameof(AnimationClipRequest.Clip),
                nameof(AnimationClipRequest.LocalTime),
                nameof(AnimationClipRequest.Weight),
                nameof(AnimationClipRequest.Speed),
                nameof(AnimationClipRequest.Loop),
                nameof(AnimationClipRequest.TimeMode),
                nameof(AnimationClipRequest.HoldLastFrame),
                nameof(AnimationClipRequest.RootMotionPolicy),
                nameof(AnimationClipRequest.Range));
        }

        [Test]
        public void Fade_InvalidInputs_AreSanitized()
        {
            var nonFinite = new AnimationFade(
                float.NaN,
                float.PositiveInfinity,
                double.NegativeInfinity,
                (AnimationFadeEasing)byte.MaxValue);

            Assert.AreEqual(0f, nonFinite.Duration);
            Assert.AreEqual(1f, nonFinite.TargetWeight);
            Assert.AreEqual(0d, nonFinite.AbsoluteStartTime);
            Assert.AreEqual(AnimationFadeEasing.Linear, nonFinite.Easing);
            Assert.IsTrue(nonFinite.IsInstant);

            Assert.AreEqual(0f, new AnimationFade(-1f, float.NegativeInfinity, double.NaN).TargetWeight);
            Assert.AreEqual(1f, new AnimationFade(1f, 4f, 0d).TargetWeight);
            Assert.AreEqual(0f, new AnimationFade(1f, -4f, 0d).TargetWeight);
        }

        [Test]
        public void ClipRequest_FiniteWeightAndInvalidClocks_AreSanitized()
        {
            var clip = new AnimationClip { name = "NormalisedTickClip" };
            try
            {
                var request = new AnimationClipRequest(
                    -2,
                    -3,
                    999,
                    clip,
                    double.NaN,
                    5f,
                    false,
                    -9,
                    float.PositiveInfinity,
                    (AnimationLoopMode)byte.MaxValue);

                Assert.AreEqual(0d, request.LocalTime);
                Assert.AreEqual(1f, request.Weight);
                Assert.AreEqual(1f, request.Speed);
                Assert.AreEqual(AnimationLoopMode.Clamp, request.Loop);
                Assert.AreEqual(0, request.ClipChannel);
                Assert.AreEqual(0, request.Key.ClipChannel);
                Assert.AreEqual((int)byte.MaxValue, request.Key.Layer);
                Assert.AreSame(clip, request.Clip);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void ClipRequest_NonFiniteWeight_UsesZeroFallback()
        {
            var clip = new AnimationClip { name = "NonFiniteWeightTickClip" };
            try
            {
                var request = new AnimationClipRequest(1, 0, 0, clip, 0d, float.NaN);
                Assert.AreEqual(0f, request.Weight,
                    "NaN weights must not cross the public request boundary into the Playable mixer");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void PlaybackKey_OutOfRangeParts_AreClamped()
        {
            var key = new AnimationPlaybackKey(4, 5, -7, 999);

            Assert.AreEqual(4, key.InstanceId);
            Assert.AreEqual(5, key.PlaybackChannel);
            Assert.AreEqual(0, key.Layer);
            Assert.AreEqual((int)byte.MaxValue, key.ClipChannel);
        }

        private static void AssertPublicFieldOrder<T>(params string[] expected)
        {
            FieldInfo[] fields = typeof(T).GetFields(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

            Assert.AreEqual(expected.Length, fields.Length, typeof(T).Name + " public field count changed");
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], fields[i].Name, typeof(T).Name + " public field order changed");
            }
        }
    }

    public sealed class AnimationRuntimeLimitsTests : LoggedTestBase
    {
        [Test]
        public void PlaybackStruct_FitsInOneCacheLine()
        {
            Assert.LessOrEqual(
                AnimationRuntimeGraph.PlaybackStructSize,
                64,
                "The playback struct must stay within one 64-byte cache line. Adding a field is a layout regression.");
        }

        [Test]
        public void LayerBudgets_AreStable()
        {
            Assert.AreEqual(8, AnimationRuntimeLimits.MaxLayers);
            Assert.AreEqual(8, AnimationRuntimeLimits.MaxLayerCapacity);
            Assert.AreEqual(4, AnimationRuntimeLimits.DefaultLayerCapacity);
        }

        [Test]
        public void RuntimeBudgets_AreStable()
        {
            Assert.AreEqual(64, AnimationRuntimeLimits.MaxSweepLegs);
            Assert.AreEqual(4096, AnimationRuntimeLimits.MaxPendingClipEventsPerCommit);
            Assert.AreEqual(32, AnimationRuntimeLimits.InitialClipEventQueueCapacity);
            Assert.GreaterOrEqual(AnimationRuntimeLimits.MaxPendingClipEventsPerCommit,
                AnimationRuntimeLimits.InitialClipEventQueueCapacity);
        }

        [Test]
        public void ClockMath_RejectsOverflowingProduct()
        {
            Assert.IsFalse(AnimationClockMath.TryUnwrapped(
                0d, 0d, 1e300d, float.MaxValue, out double unwrapped));
            Assert.AreEqual(0d, unwrapped);
        }

        [Test]
        public void ClockMath_AcceptsFiniteStep()
        {
            Assert.IsTrue(AnimationClockMath.TryUnwrapped(0.25d, 10d, 10.5d, 2d, out double unwrapped));
            Assert.AreEqual(1.25d, unwrapped, 1e-12d);
        }

        [Test]
        public void ClockMath_ClampFinite_NonFiniteDegradesToZero()
        {
            Assert.AreEqual(0d, AnimationClockMath.ClampFinite(double.NaN, 1f));
            Assert.AreEqual(0d, AnimationClockMath.ClampFinite(double.PositiveInfinity, 1f));
            Assert.AreEqual(0d, AnimationClockMath.ClampFinite(-1d, 1f));
            Assert.AreEqual(1d, AnimationClockMath.ClampFinite(4d, 1f));
        }

        [Test]
        public void PlaybackKey_EqualityUsesInstanceChannelClipAndLayer()
        {
            var a = new AnimationPlaybackKey(3, 1, 2);
            var b = new AnimationPlaybackKey(3, 1, 2);
            var differentInstance = new AnimationPlaybackKey(4, 1, 2);
            var differentChannel = new AnimationPlaybackKey(3, 2, 2);
            var differentClip = new AnimationPlaybackKey(3, 1, 2, 1);

            Assert.AreEqual(a, b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.AreNotEqual(a, differentInstance);
            Assert.AreNotEqual(a, differentChannel);
            Assert.AreNotEqual(a, differentClip);
        }
    }
}
