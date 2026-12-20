using System;
using System.Reflection;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationSerializationContractTests
    {
        [Test]
        public void UnitySerializationIsLimitedToPersistenceAndAuthoringValues()
        {
            AssertSerializable(typeof(AnimationClipReference));
            AssertSerializable(typeof(AnimationLayerProfile.Layer));
            AssertSerializable(typeof(AnimationRootMotionPolicy));
            AssertSerializable(typeof(WeightedBoneMask.BoneWeight));

            AssertNotSerializable(typeof(AnimationTick));
            AssertNotSerializable(typeof(AnimationClipRequest));
            AssertNotSerializable(typeof(AnimationFade));
            AssertNotSerializable(typeof(AnimationPlaybackHandle));
            AssertNotSerializable(typeof(AnimationPlaybackKey));
            AssertNotSerializable(typeof(AnimationClipEvent));
            AssertNotSerializable(typeof(AnimationExitTime));
            AssertNotSerializable(typeof(AnimationLayerDescriptor));
            AssertNotSerializable(typeof(AnimationPlaybackResult));
            AssertNotSerializable(typeof(AnimationRootMotionFilter));
            AssertNotSerializable(typeof(AnimationRuntimeStats));
            AssertNotSerializable(typeof(AnimationPlaybackSnapshot));
            AssertNotSerializable(typeof(AnimationClipRange));
            AssertNotSerializable(typeof(AnimationClipTransition));
        }

        private static void AssertSerializable(Type type)
        {
            Assert.That(type.GetCustomAttribute<SerializableAttribute>(), Is.Not.Null,
                type.FullName + " is a Unity persistence or authoring value");
        }

        private static void AssertNotSerializable(Type type)
        {
            Assert.That(type.GetCustomAttribute<SerializableAttribute>(), Is.Null,
                type.FullName + " is a runtime value and must not enter the Unity serialization surface");
        }
    }
}
