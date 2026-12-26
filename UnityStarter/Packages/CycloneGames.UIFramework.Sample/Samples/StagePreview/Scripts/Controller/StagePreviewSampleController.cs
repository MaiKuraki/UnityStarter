using System;
using System.Threading;
using CycloneGames.Logging;
using CycloneGames.UIFramework.Samples;
using CycloneGames.UIFramework.Presentation;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class StagePreviewSampleController : MonoBehaviour
    {
        private static readonly LogChannel Log = UIFrameworkSamplesLog.Channel;

        [SerializeField] private RectTransform hostRoot;
        [SerializeField] private StagePreviewProfile profile;
        [SerializeField] private StagePreviewResourceProvider resources;
        [SerializeField] private StagePreviewContentProvider content;
        [SerializeField] private int viewportWidth = 512;
        [SerializeField] private int viewportHeight = 512;
        [SerializeField] private int renderLayer = 5;

        private UIPresentationBackendRegistry registry;
        private UIPresentationSurfaceFactory factory;
        private IUIPresentationSurface surface;
        private IStagePreviewControlSurface previewSurface;
        private IUIPresentationContentSession contentSession;
        private bool initializing;
        private bool initialized;
        private bool disposed;

        public IUIPresentationSurface Surface => surface;

        public IUIPresentationContentSession ContentSession => contentSession;

        public UIPresentationKey BackendKey =>
            StagePreviewKeys.StagePreviewBackend;

        public bool IsReady =>
            initialized
            && !disposed
            && surface != null
            && surface.Status == UIPresentationSurfaceStatus.Active
            && contentSession != null
            && contentSession.IsMounted;

        private void Start()
        {
            if (Application.isPlaying)
            {
                InitializeAsync(this.GetCancellationTokenOnDestroy()).Forget();
            }
        }

        public async UniTask<bool> InitializeAsync(
            CancellationToken cancellationToken)
        {
            if (disposed
                || initializing
                || (initialized && surface != null))
            {
                return IsReady;
            }

            if (hostRoot == null
                || profile == null
                || resources == null
                || content == null)
            {
                Log.Error(
                    "[UIFrameworkSamples] Stage preview requires host root, profile, resources and content references.");
                return false;
            }

            if (profile.BackendConfig is not StagePreviewConfig stageConfig)
            {
                Log.Error(
                    "[UIFrameworkSamples] Stage preview profile must reference a StagePreviewConfig.");
                return false;
            }

            if (viewportWidth < 16
                || viewportWidth > 4096
                || viewportHeight < 16
                || viewportHeight > 4096)
            {
                Log.Error(
                    "[UIFrameworkSamples] Stage preview viewport dimensions are invalid.");
                return false;
            }

            initializing = true;
            IUIPresentationContentSession acquired = null;
            IUIPresentationSurface createdSurface = null;
            var createdRegistry = new UIPresentationBackendRegistry();
            UIPresentationSurfaceFactory createdFactory = null;
            bool ownershipTransferred = false;
            try
            {
                var failureSink = new StagePreviewFailureSink();
                var backend = new StagePreviewBackend(resources);
                UIPresentationResult registration =
                    createdRegistry.Register(backend);
                if (!registration.Succeeded)
                {
                    LogFailure("register backend", registration.Failure);
                    return false;
                }

                createdFactory = new UIPresentationSurfaceFactory(
                    createdRegistry,
                    failureSink);
                var spec = new UIPresentationSurfaceSpec(
                    "StagePreviewWindow",
                    profile,
                    "sample.ui.stage-preview",
                    hostRoot,
                    new UIPresentationViewportSize(
                        viewportWidth,
                        viewportHeight,
                        24),
                    renderLayer,
                    new UIPresentationRefreshPolicy(
                        UIPresentationRefreshModeKeys.Continuous,
                        1),
                    UIPresentationKeySet.Empty);
                UIPresentationSurfaceResult createResult =
                    createdFactory.CreateSurface(in spec);
                if (!createResult.Succeeded)
                {
                    LogFailure("create surface", createResult.Failure);
                    return false;
                }

                createdSurface = createResult.Surface;
                UIPresentationResult activation =
                    createdFactory.ActivateSurface(in spec, createdSurface);
                if (!activation.Succeeded)
                {
                    LogFailure("activate surface", activation.Failure);
                    return false;
                }

                if (!createdSurface.Capabilities.Contains(
                        StagePreviewKeys.StagePreviewCapability)
                    || createdSurface
                        is not IStagePreviewControlSurface samplePreview)
                {
                    Log.Error(
                        "[UIFrameworkSamples] Stage preview surface does not expose the sample capability interface.");
                    return false;
                }

                var contentRequest = new UIPresentationContentRequest(
                    StagePreviewKeys.StageContent,
                    content.ContentId,
                    samplePreview.VisualAnchor,
                    UIPresentationVisualRoleKeys.Model);
                UIPresentationContentResult contentResult =
                    await content.AcquireAsync(
                        contentRequest,
                        cancellationToken);
                if (!contentResult.Succeeded)
                {
                    LogFailure(
                        "acquire content",
                        contentResult.Failure);
                    return false;
                }

                acquired = contentResult.Session;
                UIPresentationResult mount = acquired.Mount(
                    samplePreview.VisualAnchor,
                    UIPresentationVisualRoleKeys.Model);
                if (!mount.Succeeded)
                {
                    LogFailure("mount content", mount.Failure);
                    return false;
                }

                if (createdSurface
                        is not IUIPresentationVisualMountSurface visualMount
                    || acquired.Root == null)
                {
                    Log.Error(
                        "[UIFrameworkSamples] Stage preview surface does not expose visual mounting.");
                    return false;
                }

                UIPresentationResult attach = visualMount.AttachVisual(
                    acquired.Root,
                    samplePreview.VisualAnchor,
                    UIPresentationVisualRoleKeys.Model);
                if (!attach.Succeeded)
                {
                    LogFailure("attach visual", attach.Failure);
                    return false;
                }

                UIPresentationResult spin = samplePreview.SetSpinSpeed(
                    stageConfig.SpinSpeedDegreesPerSecond);
                if (!spin.Succeeded)
                {
                    LogFailure("configure spin", spin.Failure);
                    return false;
                }

                surface = createdSurface;
                previewSurface = samplePreview;
                contentSession = acquired;
                registry = createdRegistry;
                factory = createdFactory;
                initialized = true;
                ownershipTransferred = true;
                Log.Info(
                    profile.ProfileId,
                    static (profileId, builder) => builder
                        .Append("[UIFrameworkSamples] Stage preview ready for profile '")
                        .Append(profileId)
                        .Append("'."));
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception exception)
            {
                Log.Error(
                    exception,
                    "[UIFrameworkSamples] Stage preview initialization failed.");
                return false;
            }
            finally
            {
                if (!ownershipTransferred)
                {
                    if (acquired != null)
                    {
                        acquired.Unmount();
                        acquired.Release();
                    }

                    if (createdSurface != null)
                    {
                        createdSurface.Dispose();
                    }

                    createdRegistry.Clear();
                }

                initializing = false;
            }
        }

        public void Shutdown()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            initialized = false;
            IStagePreviewControlSurface currentPreview = previewSurface;
            previewSurface = null;
            IUIPresentationSurface currentSurface = surface;
            surface = null;
            IUIPresentationContentSession currentContent = contentSession;
            contentSession = null;
            if (currentSurface
                    is IUIPresentationVisualMountSurface visualMount
                && currentContent != null
                && currentContent.Root != null)
            {
                visualMount.DetachVisual(currentContent.Root);
            }

            try
            {
                if (currentContent != null)
                {
                    currentContent.Unmount();
                    currentContent.Release();
                }
            }
            finally
            {
                if (currentSurface != null)
                {
                    currentSurface.Dispose();
                }

                UIPresentationBackendRegistry currentRegistry = registry;
                registry = null;
                factory = null;
                currentRegistry?.Clear();
                if (currentPreview != null)
                {
                    currentPreview.SetSpinSpeed(0f);
                }
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        public bool RotateVisual(float yawDegrees)
        {
            IUIPresentationSurface current = surface;
            IUIPresentationVisualRotationSurface rotation =
                current as IUIPresentationVisualRotationSurface;
            return rotation != null && rotation.RotateVisual(yawDegrees);
        }

        public bool SetSpinSpeed(float degreesPerSecond)
        {
            IStagePreviewControlSurface current = previewSurface;
            return current != null
                && current.SetSpinSpeed(degreesPerSecond).Succeeded;
        }

        public void SetPaused(bool paused)
        {
            if (surface is IUIPresentationPauseSurface pauseSurface)
            {
                pauseSurface.SetPaused(paused);
            }
        }

        public void SetHostVisible(bool visible)
        {
            if (surface is IUIPresentationVisibilitySurface visibilitySurface)
            {
                visibilitySurface.SetHostVisible(visible);
            }
        }

        public void RequestRedraw()
        {
            if (surface is IUIPresentationRefreshSurface refreshSurface)
            {
                refreshSurface.RequestRedraw();
            }
        }

        public bool DispatchPointerClick()
        {
            IUIPresentationPointerSurface pointerSurface =
                surface as IUIPresentationPointerSurface;
            if (pointerSurface == null || contentSession == null)
            {
                return false;
            }

            GameObject visual = contentSession.Root;
            if (visual == null)
            {
                return false;
            }

            ulong token = unchecked((ulong)(uint)visual.GetInstanceID());
            if (token == 0UL)
            {
                token = 1UL;
            }

            var pointerEvent = new UIPresentationPointerEvent(
                0,
                UIPresentationPointerKeys.PhaseClick,
                UIPresentationPointerKeys.ButtonPrimary,
                new UIPresentationTargetToken(token),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                0f,
                false);
            return pointerSurface.HandlePointerEvent(in pointerEvent);
        }

        public void AdvancePreview(float deltaTimeSeconds)
        {
            previewSurface?.Advance(deltaTimeSeconds);
        }

        private static void LogFailure(
            string stage,
            UIPresentationFailure failure)
        {
            string errorKey = failure.IsFailure
                ? failure.ErrorKey.Value
                : string.Empty;
            Log.Error(
                "[UIFrameworkSamples] Stage preview failed at '"
                + stage
                + "' error='"
                + errorKey
                + "' detail='"
                + failure.Detail
                + "'.");
        }

    }
}
