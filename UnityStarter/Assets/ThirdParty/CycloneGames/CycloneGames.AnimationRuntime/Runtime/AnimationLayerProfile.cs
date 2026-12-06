using System;
using CycloneGames.AnimationRuntime.Core;
using UnityEngine;

namespace CycloneGames.AnimationRuntime
{
    /// <summary>
    /// Authored layer stack for a character archetype. Layer count and per-layer capacity are fixed at graph
    /// initialization and cannot change at runtime.
    ///
    /// Weight is explicit: 0 mutes a layer and 1 contributes the full authored layer.
    /// </summary>
    [CreateAssetMenu(menuName = "CycloneGames/Animation/Layer Profile", fileName = "AnimationLayerProfile")]
    public sealed class AnimationLayerProfile : ScriptableObject
    {
        [Serializable]
        public struct Layer
        {
            /// <summary>Authoring label shown by the default Inspector. Never read at runtime.</summary>
            public string Name;

            public AvatarMask Mask;
            public bool Additive;

            [Range(0f, 1f)]
            public float Weight;

            [Range(1, 8)]
            public byte Capacity;

            public bool ApplyFootIK;
            public bool ApplyPlayableIK;

            public AnimationRootMotionPolicy RootMotionPolicy;
            public WeightedBoneMask SoftMask;
            public AnimationSoftMaskQuality SoftMaskQuality;
        }

        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();

        public int LayerCount => _layers != null ? _layers.Length : 0;

        public bool TryGetLayer(int index, out Layer layer)
        {
            if (_layers == null || index < 0 || index >= _layers.Length)
            {
                layer = default;
                return false;
            }

            layer = _layers[index];
            return true;
        }

        /// <summary>Projects the asset into the engine-light descriptors the graph consumes. Allocates once, at init.</summary>
        public AnimationLayerDescriptor[] ToDescriptors()
        {
            if (_layers == null || _layers.Length == 0)
            {
                return new[] { AnimationLayerDescriptor.Default };
            }

            var descriptors = new AnimationLayerDescriptor[_layers.Length];
            for (int i = 0; i < _layers.Length; i++)
            {
                Layer layer = _layers[i];
                descriptors[i] = new AnimationLayerDescriptor(
                    layer.Mask,
                    layer.Additive,
                    layer.Weight,
                    layer.Capacity,
                    layer.ApplyFootIK,
                    layer.ApplyPlayableIK,
                    layer.RootMotionPolicy,
                    layer.SoftMask,
                    layer.SoftMaskQuality);
            }

            return descriptors;
        }

        /// <summary>Returns authoring problems for Editor tooling, or an empty string.</summary>
        public string GetValidationReport()
        {
            if (_layers == null || _layers.Length == 0)
            {
                return string.Empty;
            }

            var report = new System.Text.StringBuilder();
            if (_layers.Length > Core.AnimationRuntimeLimits.MaxLayers)
            {
                report.Append("Layer count ").Append(_layers.Length)
                    .Append(" exceeds the maximum of ").Append(Core.AnimationRuntimeLimits.MaxLayers)
                    .Append("; only the first layers will be built.\n");
            }

            for (int i = 0; i < _layers.Length; i++)
            {
                Layer layer = _layers[i];

                if (layer.Additive && layer.Mask == null)
                {
                    report.Append("Layer ").Append(i)
                        .Append(" is additive without an AvatarMask; a full-body additive pose needs an explicit reference pose.\n");
                }

                if (i == 0 && layer.SoftMask != null)
                {
                    report.Append("Layer 0 is the lower-stack authority and cannot use a per-bone soft mask.\n");
                }

                if (layer.SoftMask != null
                    && layer.SoftMaskQuality == AnimationSoftMaskQuality.Coarse
                    && layer.SoftMask.CoarseMask == null)
                {
                    report.Append("Layer ").Append(i)
                        .Append(" requests coarse soft-mask quality without a coarse AvatarMask; exact fallback will be used.\n");
                }

                if (layer.Capacity < Core.AnimationRuntimeLimits.MinLayerCapacity
                    || layer.Capacity > Core.AnimationRuntimeLimits.MaxLayerCapacity)
                {
                    report.Append("Layer ").Append(i).Append(" capacity ").Append(layer.Capacity)
                        .Append(" is outside [").Append(Core.AnimationRuntimeLimits.MinLayerCapacity)
                        .Append(", ").Append(Core.AnimationRuntimeLimits.MaxLayerCapacity)
                        .Append("]; re-save the asset to clamp it.\n");
                }

                if (float.IsNaN(layer.Weight) || layer.Weight < 0f || layer.Weight > 1f)
                {
                    report.Append("Layer ").Append(i).Append(" weight ").Append(layer.Weight)
                        .Append(" is outside [0, 1].\n");
                }

                if (string.IsNullOrEmpty(layer.Name))
                {
                    continue;
                }

                for (int j = 0; j < i; j++)
                {
                    if (string.Equals(layer.Name, _layers[j].Name, StringComparison.Ordinal))
                    {
                        report.Append("Layer ").Append(i).Append(" reuses the name '").Append(layer.Name)
                            .Append("' from layer ").Append(j).Append(".\n");
                        break;
                    }
                }
            }

            return report.ToString();
        }

        private void OnValidate()
        {
            if (_layers == null)
            {
                return;
            }

            for (int i = 0; i < _layers.Length; i++)
            {
                if (_layers[i].Capacity < Core.AnimationRuntimeLimits.MinLayerCapacity)
                {
                    _layers[i].Capacity = (byte)Core.AnimationRuntimeLimits.MinLayerCapacity;
                }
                else if (_layers[i].Capacity > Core.AnimationRuntimeLimits.MaxLayerCapacity)
                {
                    _layers[i].Capacity = (byte)Core.AnimationRuntimeLimits.MaxLayerCapacity;
                }

                _layers[i].Weight = AnimationWeightMath.SanitizeWeight01(_layers[i].Weight);
                _layers[i].RootMotionPolicy = _layers[i].RootMotionPolicy.Sanitized();
                if (_layers[i].SoftMaskQuality != AnimationSoftMaskQuality.Coarse)
                {
                    _layers[i].SoftMaskQuality = AnimationSoftMaskQuality.Exact;
                }
            }
        }
    }
}
