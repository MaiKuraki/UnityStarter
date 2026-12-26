using System;
using System.Threading;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class RenderTextureStageBackend : IUIPresentationBackend
    {
        private const string ThreadViolationDetail =
            "Presentation backend requires the Unity main thread.";
        private const string InvalidConfigurationDetail =
            "RenderTexture stage backend requires a valid UI3DStageConfig.";
        private const string UnsupportedRequestDetail =
            "RenderTexture stage backend does not support the requested capabilities or viewport tier.";
        private const string MissingStagePanelDetail =
            "Presentation host root does not contain an authored UIEmbedded3DPanel.";
        private const string PoolUnavailableDetail =
            "Presentation stage host pool is not available.";

        private static readonly UIPresentationKeySet Declared =
            UIPresentationKeySet.Create(
                UIPresentationCapabilityKeys.ViewportIsolation,
                UIPresentationCapabilityKeys.TextureTierPooling,
                UIPresentationCapabilityKeys.RefreshContinuous,
                UIPresentationCapabilityKeys.RefreshDirtyFrame,
                UIPresentationCapabilityKeys.RefreshFrameLimited,
                UIPresentationCapabilityKeys.InstanceBudget,
                UIPresentationCapabilityKeys.VisualMounting,
                UIPresentationCapabilityKeys.VisualRotation,
                UIPresentationCapabilityKeys.PointerForwarding,
                UIPresentationCapabilityKeys.HostVisibilitySuppression,
                UIPresentationCapabilityKeys.PauseControl);

        private readonly UI3DStageHost host;
        private readonly int mainThreadId;

        public RenderTextureStageBackend(UI3DStageHost host)
        {
            this.host = host
                ?? throw new ArgumentNullException(nameof(host));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationKey BackendKey =>
            UIPresentationBackendKeys.RenderTextureStage;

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

            if (!TryValidateConfiguration(
                    in request,
                    config,
                    out UIPresentationFailure failure))
            {
                return UIPresentationResult.Fail(failure);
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

            if (!TryValidateConfiguration(
                    in request,
                    config,
                    out UIPresentationFailure failure))
            {
                return UIPresentationSurfaceResult.Fail(failure);
            }

            if (host.Pool == null || host.Pool.IsDisposed)
            {
                return UIPresentationSurfaceResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.Disposed,
                        PoolUnavailableDetail));
            }

            UI3DStagePool pool = host.Pool;
            UIEmbedded3DPanel panel =
                request.HostRoot.GetComponentInChildren<UIEmbedded3DPanel>(true);
            if (panel == null)
            {
                return UIPresentationSurfaceResult.Fail(
                    new UIPresentationFailure(
                        UIPresentationErrorKeys.InvalidConfiguration,
                        MissingStagePanelDetail));
            }

            if (!panel.TryValidateRig(out UIPresentationFailure rigFailure))
            {
                return UIPresentationSurfaceResult.Fail(rigFailure);
            }

            var stageConfig = (UI3DStageConfig)config;
            var surface = new RenderTextureStageSurface(
                in request,
                stageConfig,
                panel,
                pool,
                Declared);
            return UIPresentationSurfaceResult.Success(surface);
        }

        private bool TryValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config,
            out UIPresentationFailure failure)
        {
            if (config is not UI3DStageConfig stageConfig)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidConfigurationDetail);
                return false;
            }

            UIPresentationResult validation = stageConfig.Validate();
            if (!validation.Succeeded)
            {
                failure = validation.Failure;
                return false;
            }

            if (!request.RequiredCapabilities.MissingFrom(Declared).IsEmpty)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
                return false;
            }

            if (!stageConfig.HasTextureTier(
                    request.ViewportSize.Width,
                    request.ViewportSize.Height,
                    request.ViewportSize.Depth))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
                return false;
            }

            if (string.IsNullOrWhiteSpace(request.SlotId))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Presentation slot id is required.");
                return false;
            }

            failure = UIPresentationFailure.None;
            return true;
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }
    }
}
