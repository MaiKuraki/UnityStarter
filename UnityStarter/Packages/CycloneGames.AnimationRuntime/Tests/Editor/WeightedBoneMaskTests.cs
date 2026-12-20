using NUnit.Framework;
using UnityEngine;

namespace CycloneGames.AnimationRuntime.Tests
{
    public sealed class WeightedBoneMaskTests : LoggedTestBase
    {
        private WeightedBoneMask _mask;

        [SetUp]
        public void SetUp()
        {
            _mask = ScriptableObject.CreateInstance<WeightedBoneMask>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_mask != null)
            {
                Object.DestroyImmediate(_mask);
            }
        }

        [Test]
        public void WeightsSanitizeAndCopyTheirAuthoringInput()
        {
            var source = new[]
            {
                new WeightedBoneMask.BoneWeight(null, float.NaN),
                new WeightedBoneMask.BoneWeight("Bone", float.PositiveInfinity)
            };

            _mask.SetWeights(source);
            source[1] = new WeightedBoneMask.BoneWeight("Changed", 0f);

            Assert.AreEqual(string.Empty, _mask.GetWeight(0).TransformPath);
            Assert.AreEqual(0f, _mask.GetWeight(0).Weight);
            Assert.AreEqual("Bone", _mask.GetWeight(1).TransformPath);
            Assert.AreEqual(1f, _mask.GetWeight(1).Weight);
        }

        [Test]
        public void BinaryWeightsExposeCompactBindingsEvenWithACoarseMask()
        {
            AvatarMask coarse = new AvatarMask();
            try
            {
                _mask.SetWeights(new[]
                {
                    new WeightedBoneMask.BoneWeight("Bone", 0f),
                    new WeightedBoneMask.BoneWeight("Other", 1f)
                });

                Assert.IsTrue(_mask.IsBinary);
                Assert.IsTrue(_mask.HasExactBindings);

                _mask.SetCoarseMask(coarse);
                Assert.IsTrue(_mask.HasExactBindings);
            }
            finally
            {
                Object.DestroyImmediate(coarse);
            }
        }

        [Test]
        public void FractionalWeightExposesCompactBindings()
        {
            _mask.SetCoarseMask(new AvatarMask());
            _mask.SetWeights(new[]
            {
                new WeightedBoneMask.BoneWeight("Bone", 0.5f)
            });

            Assert.IsFalse(_mask.IsBinary);
            Assert.IsTrue(_mask.HasExactBindings);
            Object.DestroyImmediate(_mask.CoarseMask);
        }

        [Test]
        public void AllFullWeightsUseTheNativePathWithoutACoarseMask()
        {
            _mask.SetWeights(new[]
            {
                new WeightedBoneMask.BoneWeight("Bone", 1f),
                new WeightedBoneMask.BoneWeight("Other", 1f)
            });

            Assert.AreEqual(0, _mask.ExactBindingCount);
            Assert.AreEqual(2, _mask.OmittedFullWeightCount);
            Assert.IsFalse(_mask.HasExactBindings);
        }

        [Test]
        public void FullWeightBonesAreExcludedFromTheExactBindingCount()
        {
            _mask.SetWeights(new[]
            {
                new WeightedBoneMask.BoneWeight("FullA", 1f),
                new WeightedBoneMask.BoneWeight("Zero", 0f),
                new WeightedBoneMask.BoneWeight("Half", 0.5f),
                new WeightedBoneMask.BoneWeight("FullB", 1f)
            });

            Assert.AreEqual(2, _mask.ExactBindingCount);
            Assert.AreEqual(2, _mask.OmittedFullWeightCount);
            Assert.IsTrue(_mask.HasExactBindings);
        }
    }
}
