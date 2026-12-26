using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public readonly struct UIPresentationCompositionRequest
    {
        private const int MaximumResourceBindingIdLength = 128;

        private readonly RectTransform hostRoot;
        private readonly UIPresentationViewportSize viewport;
        private readonly UIPresentationKeySet features;
        private readonly UIPresentationParameterSet parameters;
        private readonly UIPresentationRefreshPolicy refreshPolicy;
        private readonly string resourceBindingId;

        public UIPresentationCompositionRequest(
            RectTransform hostRoot,
            UIPresentationViewportSize viewport,
            UIPresentationKeySet features,
            UIPresentationParameterSet parameters,
            UIPresentationRefreshPolicy refreshPolicy,
            string resourceBindingId)
        {
            this.hostRoot = hostRoot;
            this.viewport = viewport;
            this.features = features;
            this.parameters = parameters;
            this.refreshPolicy = refreshPolicy;
            this.resourceBindingId = resourceBindingId ?? string.Empty;
        }

        public RectTransform HostRoot => hostRoot;

        public UIPresentationViewportSize Viewport => viewport;

        public UIPresentationKeySet Features => features;

        public UIPresentationParameterSet Parameters => parameters;

        public UIPresentationRefreshPolicy RefreshPolicy => refreshPolicy;

        public string ResourceBindingId => resourceBindingId ?? string.Empty;

        public UIPresentationResult Validate()
        {
            if (hostRoot == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Composition host root is required.");
            }

            if (!viewport.IsValid)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Composition viewport size is invalid.");
            }

            if (!refreshPolicy.IsValid)
            {
                return UIPresentationResult.Fail(
                    refreshPolicy.Mode.IsValid
                        ? UIPresentationErrorKeys.InvalidRequest
                        : UIPresentationErrorKeys.InvalidKey,
                    refreshPolicy.Mode.IsValid
                        ? "Composition refresh interval must be within 1..120 frames."
                        : "Composition refresh mode key is required.");
            }

            string binding = resourceBindingId ?? string.Empty;
            if (binding.Length > 0
                && (binding.Length > MaximumResourceBindingIdLength
                    || char.IsWhiteSpace(binding[0])
                    || char.IsWhiteSpace(binding[binding.Length - 1])))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    "Composition resource binding id must be trimmed and at most 128 characters.");
            }

            return UIPresentationResult.Success;
        }
    }
}
