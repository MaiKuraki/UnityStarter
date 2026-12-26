using System;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class StagePreviewBackend : IUIPresentationBackend
    {
        private const string ThreadViolationDetail =
            "Sample presentation backend requires the Unity main thread.";
        private const string InvalidConfigurationDetail =
            "Sample stage backend requires a valid StagePreviewConfig.";
        private const string UnsupportedRequestDetail =
            "Sample stage backend does not support the requested capability or refresh mode.";
        private const string ProviderUnavailableDetail =
            "Sample stage resource provider is not available.";

        private static readonly UIPresentationKeySet Declared =
            UIPresentationKeySet.Create(
                UIPresentationCapabilityKeys.VisualMounting,
                UIPresentationCapabilityKeys.VisualRotation,
                UIPresentationCapabilityKeys.PointerForwarding,
                UIPresentationCapabilityKeys.HostVisibilitySuppression,
                UIPresentationCapabilityKeys.PauseControl,
                UIPresentationCapabilityKeys.RefreshContinuous,
                UIPresentationCapabilityKeys.RefreshDirtyFrame,
                UIPresentationCapabilityKeys.RefreshFrameLimited,
                StagePreviewKeys.StagePreviewCapability,
                StagePreviewKeys.SpinControl);

        private readonly IUIPresentationResourceProvider resourceProvider;
        private readonly int mainThreadId;

        public StagePreviewBackend(
            IUIPresentationResourceProvider resourceProvider)
        {
            this.resourceProvider = resourceProvider
                ?? throw new ArgumentNullException(nameof(resourceProvider));
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public UIPresentationKey BackendKey =>
            StagePreviewKeys.StagePreviewBackend;

        public UIPresentationKeySet DeclaredCapabilities => Declared;

        public UIPresentationResult ValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config)
        {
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
            if (!TryValidateConfiguration(
                    in request,
                    config,
                    out UIPresentationFailure failure))
            {
                return UIPresentationSurfaceResult.Fail(failure);
            }

            var stageConfig = (StagePreviewConfig)config;
            var surface = new StagePreviewSurface(
                in request,
                stageConfig,
                resourceProvider,
                Declared);
            return UIPresentationSurfaceResult.Success(surface);
        }

        private bool TryValidateConfiguration(
            in UIPresentationRequest request,
            IUIPresentationBackendConfig config,
            out UIPresentationFailure failure)
        {
            if (!IsMainThread())
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
                return false;
            }

            if (!request.TryValidate(out failure))
            {
                return false;
            }

            if (config is not StagePreviewConfig stageConfig)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    InvalidConfigurationDetail);
                return false;
            }

            UIPresentationResult configuration = stageConfig.Validate();
            if (!configuration.Succeeded)
            {
                failure = configuration.Failure;
                return false;
            }

            if (!request.RequiredCapabilities.MissingFrom(Declared).IsEmpty)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
                return false;
            }

            UIPresentationKey mode = request.Refresh.Mode;
            if (mode != UIPresentationRefreshModeKeys.Continuous
                && mode != UIPresentationRefreshModeKeys.DirtyFrame
                && mode != UIPresentationRefreshModeKeys.FrameLimited)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    UnsupportedRequestDetail);
                return false;
            }

            if (resourceProvider == null || !resourceProvider.IsAvailable)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    ProviderUnavailableDetail);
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
