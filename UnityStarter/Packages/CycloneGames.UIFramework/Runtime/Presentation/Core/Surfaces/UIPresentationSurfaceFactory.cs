using System;
using System.Threading;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class UIPresentationSurfaceFactory
        : IUIPresentationSurfaceFactory
    {
        private const string ThreadViolationDetail =
            "Presentation surface factory requires the Unity main thread.";
        private const string UnknownProfileDetail =
            "Presentation profile is missing or failed validation.";
        private const string UnknownBackendDetail =
            "Presentation backend key is not registered.";
        private const string SurfaceRequiredDetail =
            "Presentation surface is required for activation.";

        private readonly UIPresentationBackendRegistry registry;
        private readonly IUIPresentationFailureSink failureSink;
        private readonly int mainThreadId;

        public UIPresentationSurfaceFactory(
            UIPresentationBackendRegistry registry,
            IUIPresentationFailureSink failureSink)
        {
            this.registry = registry
                ?? throw new ArgumentNullException(nameof(registry));
            this.failureSink = failureSink
                ?? throw new ArgumentNullException(nameof(failureSink));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationSurfaceResult CreateSurface(
            in UIPresentationSurfaceSpec spec)
        {
            UIPresentationProfile profile = spec.Profile;
            if (!IsMainThread())
            {
                return FailCreate(
                    in spec,
                    profile,
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (profile == null)
            {
                return FailCreate(
                    in spec,
                    null,
                    UIPresentationErrorKeys.UnknownProfile,
                    UnknownProfileDetail);
            }

            var request = new UIPresentationRequest(
                profile.ProfileId,
                spec.SlotId,
                spec.HostRoot,
                spec.ViewportSize,
                spec.RenderLayer,
                spec.Refresh,
                spec.RequiredCapabilities);
            if (!request.TryValidate(out UIPresentationFailure requestFailure))
            {
                ReportFailure(in spec, profile, requestFailure);
                return UIPresentationSurfaceResult.Fail(requestFailure);
            }

            UIPresentationResult profileResult = profile.Validate();
            if (!profileResult.Succeeded)
            {
                ReportFailure(in spec, profile, profileResult.Failure);
                return UIPresentationSurfaceResult.Fail(profileResult.Failure);
            }

            if (!profile.TryGetBackendKey(out UIPresentationKey backendKey)
                || !registry.TryGet(backendKey, out IUIPresentationBackend backend))
            {
                return FailCreate(
                    in spec,
                    profile,
                    UIPresentationErrorKeys.UnknownBackend,
                    UnknownBackendDetail);
            }

            if (!profile.TryGetCapabilitySets(
                    out UIPresentationKeySet required,
                    out UIPresentationKeySet optIn))
            {
                return FailCreate(
                    in spec,
                    profile,
                    UIPresentationErrorKeys.InvalidConfiguration,
                    UnknownProfileDetail);
            }

            UIPresentationKeySet negotiated = required
                .Union(optIn)
                .Union(request.RequiredCapabilities);
            UIPresentationResult negotiation = registry.Negotiate(
                backend,
                negotiated);
            if (!negotiation.Succeeded)
            {
                ReportFailure(in spec, profile, negotiation.Failure);
                return UIPresentationSurfaceResult.Fail(negotiation.Failure);
            }

            var negotiatedRequest = new UIPresentationRequest(
                request.ProfileId,
                request.SlotId,
                request.HostRoot,
                request.ViewportSize,
                request.RenderLayer,
                request.Refresh,
                negotiated);
            UIPresentationResult configuration =
                backend.ValidateConfiguration(
                    in negotiatedRequest,
                    profile.BackendConfig);
            if (!configuration.Succeeded)
            {
                ReportFailure(in spec, profile, configuration.Failure);
                return UIPresentationSurfaceResult.Fail(configuration.Failure);
            }

            UIPresentationSurfaceResult created = backend.CreateSurface(
                in negotiatedRequest,
                profile.BackendConfig);
            if (!created.Succeeded)
            {
                ReportFailure(in spec, profile, created.Failure);
            }

            return created;
        }

        public UIPresentationResult ActivateSurface(
            in UIPresentationSurfaceSpec spec,
            IUIPresentationSurface surface)
        {
            UIPresentationProfile profile = spec.Profile;
            if (!IsMainThread())
            {
                return FailActivation(
                    in spec,
                    profile,
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (profile == null)
            {
                return FailActivation(
                    in spec,
                    null,
                    UIPresentationErrorKeys.UnknownProfile,
                    UnknownProfileDetail);
            }

            var request = new UIPresentationRequest(
                profile.ProfileId,
                spec.SlotId,
                spec.HostRoot,
                spec.ViewportSize,
                spec.RenderLayer,
                spec.Refresh,
                spec.RequiredCapabilities);
            if (!request.TryValidate(out UIPresentationFailure requestFailure))
            {
                ReportFailure(in spec, profile, requestFailure);
                return UIPresentationResult.Fail(requestFailure);
            }

            if (surface == null)
            {
                return FailActivation(
                    in spec,
                    profile,
                    UIPresentationErrorKeys.InvalidRequest,
                    SurfaceRequiredDetail);
            }

            UIPresentationResult activation = surface.Activate();
            if (!activation.Succeeded)
            {
                ReportFailure(in spec, profile, activation.Failure);
            }

            return activation;
        }

        private UIPresentationSurfaceResult FailCreate(
            in UIPresentationSurfaceSpec spec,
            UIPresentationProfile profile,
            UIPresentationKey errorKey,
            string detail)
        {
            var failure = new UIPresentationFailure(errorKey, detail);
            ReportFailure(in spec, profile, failure);
            return UIPresentationSurfaceResult.Fail(failure);
        }

        private UIPresentationResult FailActivation(
            in UIPresentationSurfaceSpec spec,
            UIPresentationProfile profile,
            UIPresentationKey errorKey,
            string detail)
        {
            var failure = new UIPresentationFailure(errorKey, detail);
            ReportFailure(in spec, profile, failure);
            return UIPresentationResult.Fail(failure);
        }

        private void ReportFailure(
            in UIPresentationSurfaceSpec spec,
            UIPresentationProfile profile,
            UIPresentationFailure failure)
        {
            UIPresentationKey backendKey = UIPresentationKey.None;
            if (profile != null)
            {
                profile.TryGetBackendKey(out backendKey);
            }

            var report = new UIPresentationFailureReport(
                spec.WindowId,
                profile != null ? profile.ProfileId : string.Empty,
                backendKey,
                spec.SlotId,
                string.Empty,
                failure);
            failureSink.Report(in report);
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }
    }
}
