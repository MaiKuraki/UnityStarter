using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// Authoring data for a continuous per-transform layer mask. Transform paths are relative to the Animator root.
    /// The optional coarse mask provides the native fast path and the quality fallback.
    /// </summary>
    [CreateAssetMenu(menuName = "CycloneGames/Animation/Weighted Bone Mask", fileName = "WeightedBoneMask")]
    public sealed class WeightedBoneMask : ScriptableObject
    {
        [Serializable]
        public struct BoneWeight
        {
            [SerializeField] private string _transformPath;
            [SerializeField, Range(0f, 1f)] private float _weight;

            public BoneWeight(string transformPath, float weight)
            {
                _transformPath = transformPath ?? string.Empty;
                _weight = AnimationWeightMath.SanitizeWeight01(weight);
            }

            public string TransformPath => _transformPath ?? string.Empty;
            public float Weight => _weight;
        }

        [SerializeField] private AvatarMask _coarseMask;
        [SerializeField] private BoneWeight[] _weights = Array.Empty<BoneWeight>();

        public AvatarMask CoarseMask => _coarseMask;
        public int WeightCount => _weights != null ? _weights.Length : 0;

        public BoneWeight GetWeight(int index)
        {
            return _weights != null && index >= 0 && index < _weights.Length
                ? _weights[index]
                : default;
        }

        public bool IsBinary
        {
            get
            {
                if (_weights == null)
                {
                    return true;
                }

                for (int i = 0; i < _weights.Length; i++)
                {
                    float weight = _weights[i].Weight;
                    if (weight > AnimationRuntimeLimits.WeightEpsilon
                        && weight < 1f - AnimationRuntimeLimits.WeightEpsilon)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Bones that require exact job evaluation because they are zero or fractional weight. Full-weight bones are
        /// already correct in the complete layer pose and are omitted.
        /// </summary>
        public int ExactBindingCount
        {
            get
            {
                if (_weights == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _weights.Length; i++)
                {
                    if (_weights[i].Weight < 1f - AnimationRuntimeLimits.WeightEpsilon)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Bones already correct in the full layer pose and therefore omitted from exact processing.</summary>
        public int OmittedFullWeightCount
        {
            get
            {
                if (_weights == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _weights.Length; i++)
                {
                    if (_weights[i].Weight >= 1f - AnimationRuntimeLimits.WeightEpsilon)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>True when zero or fractional bones exist and may require compact exact binding data.</summary>
        public bool HasExactBindings => ExactBindingCount > 0;

        /// <summary>Cold authoring or generated-data update. Copies the input so later mutations cannot alias the asset.</summary>
        public void SetWeights(BoneWeight[] weights)
        {
            _weights = weights == null ? Array.Empty<BoneWeight>() : (BoneWeight[])weights.Clone();
        }

        public void SetCoarseMask(AvatarMask mask)
        {
            _coarseMask = mask;
        }
    }
}
