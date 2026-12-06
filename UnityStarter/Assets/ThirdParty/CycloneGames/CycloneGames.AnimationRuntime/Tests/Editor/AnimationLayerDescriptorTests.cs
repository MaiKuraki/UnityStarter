using System.Reflection;
using CycloneGames.AnimationRuntime.Core;
using NUnit.Framework;

namespace CycloneGames.AnimationRuntime.Tests
{
    /// <summary>
    /// Clamps applied when an authored profile is projected into a graph descriptor.
    /// </summary>
    public sealed class AnimationLayerDescriptorTests : LoggedTestBase
    {
        [Test]
        public void Capacity_IsClampedToBudget()
        {
            var low = new AnimationLayerDescriptor(null, false, 1f, 0);
            var high = new AnimationLayerDescriptor(null, false, 1f, 999);

            Assert.AreEqual(AnimationRuntimeLimits.MinLayerCapacity, (int)low.Capacity);
            Assert.AreEqual(AnimationRuntimeLimits.MaxLayerCapacity, (int)high.Capacity);
        }

        [Test]
        public void Weight_IsClampedToUnitRange()
        {
            var negative = new AnimationLayerDescriptor(null, false, -5f, 4);
            var above = new AnimationLayerDescriptor(null, false, 1f, 4);
            var nan = new AnimationLayerDescriptor(null, false, float.NaN, 4);
            var positiveInfinity = new AnimationLayerDescriptor(null, false, float.PositiveInfinity, 4);
            var negativeInfinity = new AnimationLayerDescriptor(null, false, float.NegativeInfinity, 4);

            Assert.AreEqual(0f, negative.Weight, 1e-6f);
            Assert.AreEqual(1f, above.Weight, 1e-6f);
            Assert.AreEqual(0f, nan.Weight);
            Assert.AreEqual(1f, positiveInfinity.Weight);
            Assert.AreEqual(0f, negativeInfinity.Weight);
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(float.NegativeInfinity, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0.25f, 0.25f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        public void SanitizeWeight01_UsesOneFiniteUnitRange(float input, float expected)
        {
            Assert.AreEqual(expected, AnimationWeightMath.SanitizeWeight01(input));
        }

        [Test]
        public void Default_IsOneFullBodyLayerWithFourSlots()
        {
            AnimationLayerDescriptor descriptor = AnimationLayerDescriptor.Default;

            Assert.IsNull(descriptor.Mask);
            Assert.IsFalse(descriptor.Additive);
            Assert.AreEqual(1f, descriptor.Weight, 1e-6f);
            Assert.AreEqual(AnimationRuntimeLimits.DefaultLayerCapacity, (int)descriptor.Capacity);
            Assert.IsFalse(descriptor.ApplyFootIK);
            Assert.IsFalse(descriptor.ApplyPlayableIK);
        }

        [Test]
        public void Descriptor_CarriesOneRootMotionPolicy()
        {
            FieldInfo[] fields = typeof(AnimationLayerDescriptor).GetFields(BindingFlags.Public | BindingFlags.Instance);

            Assert.IsNotNull(
                System.Array.Find(fields, field => field.Name == nameof(AnimationLayerDescriptor.RootMotionPolicy)),
                "a layer owns one policy that playback requests inherit");
            Assert.IsNull(
                System.Array.Find(fields, field => field.Name == "RootMotion"),
                "the old unused scalar field must not return");
            Assert.IsNull(
                System.Array.Find(fields, field => field.Name == "RootMotionScale"),
                "scaling belongs to the root-motion policy, not a separate layer field");
        }

        [Test]
        public void RootMotionAxis_HorizontalCoversXAndZOnly()
        {
            Assert.AreEqual(RootMotionAxis.Horizontal, RootMotionAxis.X | RootMotionAxis.Z);
            Assert.AreEqual(0, (int)(RootMotionAxis.Horizontal & RootMotionAxis.Y));
            Assert.AreEqual(0, (int)(RootMotionAxis.Horizontal & RootMotionAxis.Rotation));
            Assert.AreEqual(
                RootMotionAxis.X | RootMotionAxis.Y | RootMotionAxis.Z | RootMotionAxis.Rotation,
                RootMotionAxis.All);
        }
    }
}
