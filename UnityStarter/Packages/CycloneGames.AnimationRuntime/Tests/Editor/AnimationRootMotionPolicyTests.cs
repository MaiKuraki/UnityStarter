using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class AnimationRootMotionPolicyTests
    {
        [Test]
        public void PolicySanitizesModeScalesAndNormalizedRange()
        {
            var policy = new AnimationRootMotionPolicy(
                (AnimationRootMotionMode)99,
                RootMotionAxis.All,
                float.NaN,
                float.PositiveInfinity,
                float.NaN,
                -1f);

            Assert.AreEqual(AnimationRootMotionMode.External, policy.Mode);
            Assert.AreEqual(0f, policy.PositionScale);
            Assert.AreEqual(1f, policy.RotationScale);
            Assert.AreEqual(0f, policy.StartNormalized);
            Assert.AreEqual(1f, policy.EndNormalized);

            var provide = new AnimationRootMotionPolicy(
                AnimationRootMotionMode.Provide,
                RootMotionAxis.Horizontal,
                -2f,
                2f,
                0.8f,
                0.2f);

            Assert.AreEqual(0f, provide.PositionScale);
            Assert.AreEqual(1f, provide.RotationScale);
            Assert.AreEqual(0.8f, provide.StartNormalized);
            Assert.AreEqual(0.8f, provide.EndNormalized);
            Assert.IsTrue(provide.ContainsNormalized(0.8f));
            Assert.IsFalse(provide.ContainsNormalized(0.79f));
        }

        [Test]
        public void FilterAppliesAxisPositionScaleAndRotationScale()
        {
            var filter = new AnimationRootMotionFilter(
                hasOverride: true,
                RootMotionAxis.X | RootMotionAxis.Z | RootMotionAxis.Rotation,
                positionScale: 0.5f,
                rotationScale: 0.25f);

            Vector3 position = filter.ApplyPosition(new Vector3(2f, 3f, 4f));
            Assert.AreEqual(new Vector3(1f, 0f, 2f), position);

            Quaternion source = Quaternion.AngleAxis(90f, Vector3.up);
            Quaternion rotation = filter.ApplyRotation(source);
            Assert.AreEqual(22.5f, Quaternion.Angle(Quaternion.identity, rotation), 0.001f);
        }

        [Test]
        public void ExternalFilterLeavesInputsUnchanged()
        {
            AnimationRootMotionFilter filter = default;
            var position = new Vector3(1f, 2f, 3f);
            Quaternion rotation = Quaternion.AngleAxis(35f, Vector3.right);

            Assert.AreEqual(position, filter.ApplyPosition(position));
            Assert.AreEqual(rotation, filter.ApplyRotation(rotation));
            Assert.IsFalse(filter.HasOverride);
        }

        [Test]
        public void RequestAndLayerCarryPoliciesWithExternalDefaults()
        {
            var request = new AnimationClipRequest(1, 0, 0, null, 0d, 1f);
            AnimationLayerDescriptor layer = AnimationLayerDescriptor.Default;
            Assert.AreEqual(AnimationRootMotionMode.External, request.RootMotionPolicy.Mode);
            Assert.AreEqual(AnimationRootMotionMode.External, layer.RootMotionPolicy.Mode);

            var provide = new AnimationRootMotionPolicy(
                AnimationRootMotionMode.Provide,
                RootMotionAxis.Horizontal,
                0.5f,
                0.25f,
                0.2f,
                0.8f);
            request = new AnimationClipRequest(
                1,
                0,
                0,
                null,
                0d,
                1f,
                rootMotionPolicy: provide);
            layer = new AnimationLayerDescriptor(
                null,
                false,
                1f,
                1,
                rootMotionPolicy: provide);

            Assert.AreEqual(provide, request.RootMotionPolicy);
            Assert.AreEqual(provide, layer.RootMotionPolicy);
        }

        [Test]
        public void BehaviourComposesBindingFilterBeforeRuntimePolicy()
        {
            var policyFilter = new AnimationRootMotionFilter(
                true,
                RootMotionAxis.Horizontal | RootMotionAxis.Rotation,
                0.5f,
                0.5f);

            AnimationRuntimeBehaviour.ResolveRootMotion(
                in policyFilter,
                new Vector3(2f, 4f, 6f),
                Quaternion.AngleAxis(90f, Vector3.up),
                RootMotionAxis.X | RootMotionAxis.Z | RootMotionAxis.Rotation,
                2f,
                out Vector3 position,
                out Quaternion rotation);

            Assert.AreEqual(new Vector3(2f, 0f, 6f), position);
            Assert.AreEqual(45f, Quaternion.Angle(Quaternion.identity, rotation), 0.001f);
        }

        [Test]
        public void BehaviourLeavesBindingOutputUnchangedWithoutRuntimeOverride()
        {
            var sourcePosition = new Vector3(1f, 2f, 3f);
            Quaternion sourceRotation = Quaternion.AngleAxis(25f, Vector3.right);

            AnimationRuntimeBehaviour.ResolveRootMotion(
                default,
                sourcePosition,
                sourceRotation,
                RootMotionAxis.All,
                1f,
                out Vector3 position,
                out Quaternion rotation);

            Assert.AreEqual(sourcePosition, position);
            Assert.AreEqual(sourceRotation, rotation);
        }
    }
}
