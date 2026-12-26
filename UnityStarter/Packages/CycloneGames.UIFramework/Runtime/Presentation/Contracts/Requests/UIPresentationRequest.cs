using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation
{
    public readonly struct UIPresentationRequest
    {
        private const int MaximumIdentifierLength = 128;
        private const int MinimumRenderLayer = 0;
        private const int MaximumRenderLayer = 31;

        private readonly string profileId;
        private readonly string slotId;
        private readonly RectTransform hostRoot;
        private readonly UIPresentationViewportSize viewportSize;
        private readonly int renderLayer;
        private readonly UIPresentationRefreshPolicy refresh;
        private readonly UIPresentationKeySet requiredCapabilities;

        public UIPresentationRequest(
            string profileId,
            string slotId,
            RectTransform hostRoot,
            UIPresentationViewportSize viewportSize,
            int renderLayer,
            UIPresentationRefreshPolicy refresh,
            UIPresentationKeySet requiredCapabilities)
        {
            this.profileId = profileId;
            this.slotId = slotId;
            this.hostRoot = hostRoot;
            this.viewportSize = viewportSize;
            this.renderLayer = renderLayer;
            this.refresh = refresh;
            this.requiredCapabilities = requiredCapabilities;
        }

        public string ProfileId => profileId;

        public string SlotId => slotId;

        public RectTransform HostRoot => hostRoot;

        public UIPresentationViewportSize ViewportSize => viewportSize;

        public int RenderLayer => renderLayer;

        public UIPresentationRefreshPolicy Refresh => refresh;

        public UIPresentationKeySet RequiredCapabilities =>
            requiredCapabilities;

        public bool TryValidate(out UIPresentationFailure failure)
        {
            if (!IsValidIdentifier(profileId))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "ProfileId must be a non-empty trimmed identifier of at most 128 characters.");
                return false;
            }

            if (!IsValidIdentifier(slotId))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "SlotId must be a non-empty trimmed identifier of at most 128 characters.");
                return false;
            }

            if (hostRoot == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "HostRoot must reference an active RectTransform.");
                return false;
            }

            if (!viewportSize.IsValid)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Presentation viewport size is invalid.");
                return false;
            }

            if (renderLayer < MinimumRenderLayer
                || renderLayer > MaximumRenderLayer)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "RenderLayer must be within 0..31.");
                return false;
            }

            if (!refresh.IsValid)
            {
                failure = new UIPresentationFailure(
                    refresh.Mode.IsValid
                        ? UIPresentationErrorKeys.InvalidRequest
                        : UIPresentationErrorKeys.InvalidKey,
                    refresh.Mode.IsValid
                        ? "Presentation refresh interval must be within 1..120 frames."
                        : "Presentation refresh mode key is required.");
                return false;
            }

            failure = UIPresentationFailure.None;
            return true;
        }

        private static bool IsValidIdentifier(string value)
        {
            if (value == null
                || value.Length == 0
                || value.Length > MaximumIdentifierLength)
            {
                return false;
            }

            return !char.IsWhiteSpace(value[0])
                && !char.IsWhiteSpace(value[value.Length - 1]);
        }
    }
}
