using System;
using System.Threading;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public sealed class UIPresentationCompositionBackend
        : IUIPresentationBackend
    {
        private const string ThreadViolationDetail =
            "Presentation backend requires the Unity main thread.";
        private const string InvalidConfigurationDetail =
            "Composition presentation backend requires a valid UIPresentationCompositionConfig.";
        private const string HostUnavailableDetail =
            "Composition host is not available.";
        private const string UnsupportedRequestDetail =
            "Composition presentation request is unsupported.";
        private const string CompositionCapabilityDetail =
            "Composition backend requires the negotiated fullscreen-composition capability.";

        private static readonly UIPresentationKeySet Declared =
            UIPresentationKeySet.Create(
                UIPresentationCapabilityKeys.ViewportIsolation,
                UIPresentationCapabilityKeys.InstanceBudget,
                UIPresentationCapabilityKeys.VisualRotation,
                UIPresentationCapabilityKeys.PointerForwarding,
                UIPresentationCapabilityKeys.HostVisibilitySuppression,
                UIPresentationCapabilityKeys.PauseControl,
                UIPresentationCapabilityKeys.FullScreenComposition,
                UIPresentationCapabilityKeys.SharedPostProcessing,
                UIPresentationCapabilityKeys.DepthInterleaving,
                UIPresentationCapabilityKeys.ScopedStyling);

        private readonly IUIPresentationCompositionHost host;
        private readonly int mainThreadId;

        public UIPresentationCompositionBackend(
            IUIPresentationCompositionHost host)
        {
            this.host = host
                ?? throw new ArgumentNullException(nameof(host));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationKey BackendKey =>
            UIPresentationBackendKeys.FullScreenComposition;

        public UIPresentationKeySet DeclaredCapabilities => Declared;

        public UIPresentationResult ValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config)
        {
            if (!IsMainThread())
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (!request.TryValidate(out UIPresentationFailure requestFailure))
            {
                return UIPresentationResult.Fail(requestFailure);
            }

            if (!TryCreateCompositionRequest(
                    in request,
                    config,
                    out UIPresentationCompositionRequest compositionRequest,
                    out UIPresentationFailure failure))
            {
                return UIPresentationResult.Fail(failure);
            }

            if (!host.IsAvailable)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    HostUnavailableDetail);
            }

            if (!host.Supports(in compositionRequest))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
            }

            return UIPresentationResult.Success;
        }

        public UIPresentationSurfaceResult CreateSurface(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config)
        {
            if (!IsMainThread())
            {
                return UIPresentationSurfaceResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ThreadViolation,
                        ThreadViolationDetail));
            }

            if (!request.TryValidate(out UIPresentationFailure requestFailure))
            {
                return UIPresentationSurfaceResult.Fail(requestFailure);
            }

            if (!TryCreateCompositionRequest(
                    in request,
                    config,
                    out UIPresentationCompositionRequest compositionRequest,
                    out UIPresentationFailure failure))
            {
                return UIPresentationSurfaceResult.Fail(failure);
            }

            if (!host.IsAvailable)
            {
                return UIPresentationSurfaceResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        HostUnavailableDetail));
            }

            if (!host.Supports(in compositionRequest))
            {
                return UIPresentationSurfaceResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.Unsupported,
                        UnsupportedRequestDetail));
            }

            var surface = new UIPresentationCompositionSurface(
                request.SlotId,
                in compositionRequest,
                host,
                Declared);
            return UIPresentationSurfaceResult.Success(surface);
        }

        private bool TryCreateCompositionRequest(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config,
            out UIPresentationCompositionRequest compositionRequest,
            out UIPresentationFailure failure)
        {
            compositionRequest = default;
            if (config is not UIPresentationCompositionConfig compositionConfig)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidConfigurationDetail);
                return false;
            }

            UIPresentationResult configuration = compositionConfig.Validate();
            if (!configuration.Succeeded)
            {
                failure = configuration.Failure;
                return false;
            }

            UIPresentationKeySet required = request.RequiredCapabilities;
            if (!required.MissingFrom(Declared).IsEmpty)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
                return false;
            }

            if (!required.Contains(
                    UIPresentationCapabilityKeys.FullScreenComposition))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.MissingRequiredCapability,
                    CompositionCapabilityDetail);
                return false;
            }

            if (required.Contains(
                    UIPresentationCapabilityKeys.DepthInterleaving)
                && request.ViewportSize.Depth < 24)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    "Depth interleaving requires a 24-bit viewport depth.");
                return false;
            }

            UIPresentationKeySet features = ResolveFeatures(required);
            var candidate = new UIPresentationCompositionRequest(
                request.HostRoot,
                request.ViewportSize,
                features,
                compositionConfig.CollectParameters(),
                request.Refresh,
                compositionConfig.ResourceBindingId);
            UIPresentationResult candidateResult = candidate.Validate();
            if (!candidateResult.Succeeded)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    candidateResult.Failure.Detail);
                return false;
            }

            compositionRequest = candidate;
            failure = UIPresentationFailure.None;
            return true;
        }

        private static UIPresentationKeySet ResolveFeatures(
            UIPresentationKeySet required)
        {
            int count = 0;
            if (required.Contains(UIPresentationCapabilityKeys.FullScreenComposition))
            {
                count++;
            }

            if (required.Contains(UIPresentationCapabilityKeys.SharedPostProcessing))
            {
                count++;
            }

            if (required.Contains(UIPresentationCapabilityKeys.DepthInterleaving))
            {
                count++;
            }

            if (required.Contains(UIPresentationCapabilityKeys.ScopedStyling))
            {
                count++;
            }

            if (count == 0)
            {
                return UIPresentationKeySet.Empty;
            }

            var features = new UIPresentationKey[count];
            int index = 0;
            if (required.Contains(UIPresentationCapabilityKeys.FullScreenComposition))
            {
                features[index++] = UIPresentationFeatureKeys.FullScreenComposition;
            }

            if (required.Contains(UIPresentationCapabilityKeys.SharedPostProcessing))
            {
                features[index++] = UIPresentationFeatureKeys.SharedPostProcessing;
            }

            if (required.Contains(UIPresentationCapabilityKeys.DepthInterleaving))
            {
                features[index++] = UIPresentationFeatureKeys.DepthInterleaving;
            }

            if (required.Contains(UIPresentationCapabilityKeys.ScopedStyling))
            {
                features[index++] = UIPresentationFeatureKeys.ScopedStyling;
            }

            return UIPresentationKeySet.Create(features);
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }
    }
}
