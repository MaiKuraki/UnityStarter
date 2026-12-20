using System;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    public enum AnimationSoftMaskQuality : byte
    {
        Exact = 0,
        Coarse = 1
    }

    /// <summary>Root-motion axes the runtime is allowed to forward. <see cref="None"/> means "do not contribute".</summary>
    [Flags]
    public enum RootMotionAxis : byte
    {
        None = 0,
        X = 1,
        Y = 2,
        Z = 4,
        Rotation = 8,

        /// <summary>X and Z, the common case for ground locomotion.</summary>
        Horizontal = X | Z,

        /// <summary>Everything, equivalent to the engine default.</summary>
        All = X | Y | Z | Rotation
    }

    /// <summary>Immutable layer description consumed by <see cref="AnimationRuntimeGraph"/>.</summary>
    /// <remarks>A Playable output produces one root delta, so root motion is filtered on the binding.</remarks>
    public readonly struct AnimationLayerDescriptor
    {
        public readonly AvatarMask Mask;
        public readonly bool Additive;
        public readonly float Weight;
        public readonly byte Capacity;
        public readonly bool ApplyFootIK;
        public readonly bool ApplyPlayableIK;

        /// <summary>Default root-motion contribution inherited by playbacks on this layer.</summary>
        public readonly AnimationRootMotionPolicy RootMotionPolicy;

        /// <summary>Optional exact per-bone mask. Null keeps the native <see cref="Mask"/> path unchanged.</summary>
        public readonly WeightedBoneMask SoftMask;

        /// <summary>Selects the exact job path or the authored coarse AvatarMask fallback.</summary>
        public readonly AnimationSoftMaskQuality SoftMaskQuality;

        public AnimationLayerDescriptor(
            AvatarMask mask,
            bool additive,
            float weight,
            int capacity,
            bool applyFootIK = false,
            bool applyPlayableIK = false,
            AnimationRootMotionPolicy rootMotionPolicy = default,
            WeightedBoneMask softMask = null,
            AnimationSoftMaskQuality softMaskQuality = AnimationSoftMaskQuality.Exact)
        {
            Mask = mask;
            Additive = additive;
            Weight = Core.AnimationWeightMath.SanitizeWeight01(weight);
            Capacity = capacity < Core.AnimationRuntimeLimits.MinLayerCapacity
                ? (byte)Core.AnimationRuntimeLimits.MinLayerCapacity
                : (capacity > Core.AnimationRuntimeLimits.MaxLayerCapacity
                    ? (byte)Core.AnimationRuntimeLimits.MaxLayerCapacity
                    : (byte)capacity);
            ApplyFootIK = applyFootIK;
            ApplyPlayableIK = applyPlayableIK;
            RootMotionPolicy = rootMotionPolicy;
            SoftMask = softMask;
            SoftMaskQuality = softMaskQuality == AnimationSoftMaskQuality.Coarse
                ? AnimationSoftMaskQuality.Coarse
                : AnimationSoftMaskQuality.Exact;
        }

        /// <summary>Single full-body layer with four playback slots. Used when no profile is assigned.</summary>
        public static AnimationLayerDescriptor Default
        {
            get
            {
                return new AnimationLayerDescriptor(
                    null,
                    false,
                    1f,
                    Core.AnimationRuntimeLimits.DefaultLayerCapacity,
                    false,
                    false,
                    default,
                    null,
                    AnimationSoftMaskQuality.Exact);
            }
        }
    }
}
