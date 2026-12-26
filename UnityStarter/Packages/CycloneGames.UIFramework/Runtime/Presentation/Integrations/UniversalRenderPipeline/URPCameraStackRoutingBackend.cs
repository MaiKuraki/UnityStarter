using System;
using System.Threading;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public sealed class URPCameraStackRoutingBackend
        : IUIPresentationBackend
    {
        private const string ThreadViolationDetail =
            "Camera stack routing backend requires the Unity main thread.";
        private const string InvalidConfigurationDetail =
            "Camera stack routing backend requires a valid URPCameraStackRoutingConfig.";
        private const string UnsupportedCapabilityDetail =
            "Camera stack routing backend does not declare every required capability.";
        private const string MissingRoutingCapabilityDetail =
            "Camera stack routing requires the negotiated camera-stack-routing capability.";
        private const string RouterUnavailableDetail =
            "Camera stack router is unavailable.";
        private const string CullingMaskDetail =
            "Camera stack culling mask must include the requested render layer.";

        private static readonly UIPresentationKeySet Declared =
            UIPresentationKeySet.Create(
                UIPresentationCapabilityKeys.CameraStackRouting,
                UIPresentationCapabilityKeys.ViewportIsolation,
                UIPresentationCapabilityKeys.HostVisibilitySuppression,
                UIPresentationCapabilityKeys.PauseControl);

        private readonly URPCameraStackRouter router;
        private readonly int mainThreadId;

        public URPCameraStackRoutingBackend(URPCameraStackRouter router)
        {
            this.router = router
                ?? throw new ArgumentNullException(nameof(router));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationKey BackendKey =>
            URPCameraStackRoutingKeys.Backend;

        public UIPresentationKeySet DeclaredCapabilities => Declared;

        public UIPresentationResult ValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config)
        {
            return TryResolve(
                in request,
                config,
                out _);
        }

        public UIPresentationSurfaceResult CreateSurface(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config)
        {
            UIPresentationResult validation = TryResolve(
                in request,
                config,
                out URPCameraStackRoutingSettings settings);
            if (!validation.Succeeded)
            {
                return UIPresentationSurfaceResult.Fail(
                    validation.Failure);
            }

            var surface = new URPCameraStackRoutingSurface(
                request.SlotId,
                router,
                request.HostRoot,
                request.RenderLayer,
                in settings,
                Declared);
            return UIPresentationSurfaceResult.Success(surface);
        }

        private UIPresentationResult TryResolve(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config,
            out URPCameraStackRoutingSettings settings)
        {
            settings = default;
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

            if (config is not URPCameraStackRoutingConfig routingConfig)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidConfigurationDetail);
            }

            UIPresentationResult configuration = routingConfig.Validate();
            if (!configuration.Succeeded)
            {
                return configuration;
            }

            if (!URPCameraStackRoutingSettings.TryRead(
                    routingConfig.CollectParameters(),
                    out settings))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidConfigurationDetail);
            }

            UIPresentationKeySet required = request.RequiredCapabilities;
            if (!required.MissingFrom(Declared).IsEmpty)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedCapabilityDetail);
            }

            if (!required.Contains(
                    UIPresentationCapabilityKeys.CameraStackRouting))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.MissingRequiredCapability,
                    MissingRoutingCapabilityDetail);
            }

            if ((settings.CullingMask & (1 << request.RenderLayer)) == 0)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    CullingMaskDetail);
            }

            if (!router.IsAvailable)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    RouterUnavailableDetail);
            }

            return UIPresentationResult.Success;
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }
    }
}
