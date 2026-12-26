using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public readonly struct URPCompositionSettings
    {
        public URPCompositionSettings(
            URPOutputFormat outputFormat,
            URPAspectPolicy aspectPolicy,
            float bloomIntensity,
            float bloomThreshold,
            float bloomScatter,
            float postExposure,
            float contrast,
            float saturation)
        {
            OutputFormat = outputFormat;
            AspectPolicy = aspectPolicy;
            BloomIntensity = bloomIntensity;
            BloomThreshold = bloomThreshold;
            BloomScatter = bloomScatter;
            PostExposure = postExposure;
            Contrast = contrast;
            Saturation = saturation;
        }

        public URPOutputFormat OutputFormat { get; }

        public URPAspectPolicy AspectPolicy { get; }

        public float BloomIntensity { get; }

        public float BloomThreshold { get; }

        public float BloomScatter { get; }

        public float PostExposure { get; }

        public float Contrast { get; }

        public float Saturation { get; }

        public bool IsHdr =>
            OutputFormat == URPOutputFormat.HdrLinear;

        public static URPCompositionSettings CreateDefault()
        {
            return new URPCompositionSettings(
                URPOutputFormat.LdrSrgb,
                URPAspectPolicy.Fill,
                0.45f,
                1.0f,
                0.55f,
                0.15f,
                10f,
                25f);
        }

        public bool TryValidate(out string error)
        {
            if (OutputFormat != URPOutputFormat.LdrSrgb
                && OutputFormat != URPOutputFormat.HdrLinear)
            {
                error = "Composition output format is invalid.";
                return false;
            }

            if (AspectPolicy != URPAspectPolicy.Fill
                && AspectPolicy != URPAspectPolicy.Fit)
            {
                error = "Composition aspect policy is invalid.";
                return false;
            }

            if (!IsFinite(BloomIntensity) || BloomIntensity < 0f || BloomIntensity > 10f)
            {
                error = "Bloom intensity must be between 0 and 10.";
                return false;
            }

            if (!IsFinite(BloomThreshold) || BloomThreshold < 0f || BloomThreshold > 10f)
            {
                error = "Bloom threshold must be between 0 and 10.";
                return false;
            }

            if (!IsFinite(BloomScatter) || BloomScatter < 0f || BloomScatter > 1f)
            {
                error = "Bloom scatter must be between 0 and 1.";
                return false;
            }

            if (!IsFinite(PostExposure) || PostExposure < -5f || PostExposure > 5f)
            {
                error = "Post exposure must be between -5 and 5.";
                return false;
            }

            if (!IsFinite(Contrast) || Contrast < -100f || Contrast > 100f)
            {
                error = "Contrast must be between -100 and 100.";
                return false;
            }

            if (!IsFinite(Saturation) || Saturation < -100f || Saturation > 100f)
            {
                error = "Saturation must be between -100 and 100.";
                return false;
            }

            error = null;
            return true;
        }

        public UIPresentationParameterSet ToParameters()
        {
            return UIPresentationParameterSet.Create(
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.OutputFormat,
                    UIPresentationParameterValue.FromInt64((long)OutputFormat)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.AspectPolicy,
                    UIPresentationParameterValue.FromInt64((long)AspectPolicy)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.BloomIntensity,
                    UIPresentationParameterValue.FromFloat(BloomIntensity)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.BloomThreshold,
                    UIPresentationParameterValue.FromFloat(BloomThreshold)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.BloomScatter,
                    UIPresentationParameterValue.FromFloat(BloomScatter)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.PostExposure,
                    UIPresentationParameterValue.FromFloat(PostExposure)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.Contrast,
                    UIPresentationParameterValue.FromFloat(Contrast)),
                new UIPresentationParameterEntry(
                    URPCompositionParameterKeys.Saturation,
                    UIPresentationParameterValue.FromFloat(Saturation)));
        }

        public static bool TryRead(
            UIPresentationParameterSet parameters,
            out URPCompositionSettings settings)
        {
            settings = default;
            if (!parameters.TryGetInt64(
                    URPCompositionParameterKeys.OutputFormat,
                    out long outputFormat)
                || !parameters.TryGetInt64(
                    URPCompositionParameterKeys.AspectPolicy,
                    out long aspectPolicy)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.BloomIntensity,
                    out float bloomIntensity)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.BloomThreshold,
                    out float bloomThreshold)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.BloomScatter,
                    out float bloomScatter)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.PostExposure,
                    out float postExposure)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.Contrast,
                    out float contrast)
                || !parameters.TryGetFloat(
                    URPCompositionParameterKeys.Saturation,
                    out float saturation))
            {
                return false;
            }

            if (outputFormat < 0 || outputFormat > 1
                || aspectPolicy < 0 || aspectPolicy > 1)
            {
                return false;
            }

            var candidate = new URPCompositionSettings(
                (URPOutputFormat)outputFormat,
                (URPAspectPolicy)aspectPolicy,
                bloomIntensity,
                bloomThreshold,
                bloomScatter,
                postExposure,
                contrast,
                saturation);
            if (!candidate.TryValidate(out _))
            {
                return false;
            }

            settings = candidate;
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
