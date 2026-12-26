using System;
using System.Threading;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public sealed class URPCameraStackRoutingSurface
        : IUIPresentationSurface,
          IUIPresentationVisibilitySurface,
          IUIPresentationPauseSurface,
          IUIPresentationRefreshSurface,
          IUIPresentationDiagnosticsSurface
    {
        private const string ThreadViolationDetail =
            "Camera stack routing surface requires the Unity main thread.";
        private const string DisposedDetail =
            "Camera stack routing surface has been disposed.";

        private readonly string slotId;
        private readonly URPCameraStackRouter router;
        private readonly RectTransform hostRoot;
        private readonly int renderLayer;
        private readonly URPCameraStackRoutingSettings settings;
        private readonly UIPresentationKeySet capabilities;
        private readonly int mainThreadId;

        private URPCameraStackRoute route;
        private UIPresentationSurfaceStatus status =
            UIPresentationSurfaceStatus.Inactive;
        private bool hostVisible = true;
        private bool paused;
        private bool disposed;
        private int refreshCount;
        private int redrawRequestCount;

        internal URPCameraStackRoutingSurface(
            string slotId,
            URPCameraStackRouter router,
            RectTransform hostRoot,
            int renderLayer,
            in URPCameraStackRoutingSettings settings,
            UIPresentationKeySet capabilities)
        {
            this.slotId = slotId;
            this.router = router;
            this.hostRoot = hostRoot;
            this.renderLayer = renderLayer;
            this.settings = settings;
            this.capabilities = capabilities;
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public string SlotId
        {
            get
            {
                EnsureMainThread();
                return slotId;
            }
        }

        public UIPresentationSurfaceStatus Status
        {
            get
            {
                EnsureMainThread();
                return status;
            }
        }

        public UIPresentationKeySet Capabilities
        {
            get
            {
                EnsureMainThread();
                return capabilities;
            }
        }

        public bool IsHostVisible
        {
            get
            {
                EnsureMainThread();
                return hostVisible;
            }
        }

        public bool IsPaused
        {
            get
            {
                EnsureMainThread();
                return paused;
            }
        }

        public int RefreshCount
        {
            get
            {
                EnsureMainThread();
                return refreshCount;
            }
        }

        public int RedrawRequestCount
        {
            get
            {
                EnsureMainThread();
                return redrawRequestCount;
            }
        }

        public bool IsRouted
        {
            get
            {
                EnsureMainThread();
                return route != null
                    && status == UIPresentationSurfaceStatus.Active;
            }
        }

        public Camera OverlayCamera
        {
            get
            {
                EnsureMainThread();
                return route != null && route.OverlayCamera != null
                    ? route.OverlayCamera
                    : null;
            }
        }

        public Canvas RoutedCanvas
        {
            get
            {
                EnsureMainThread();
                return route != null && route.RoutedCanvas != null
                    ? route.RoutedCanvas
                    : null;
            }
        }

        public RectTransform ViewportRoot
        {
            get
            {
                EnsureMainThread();
                return route != null ? route.ViewportRoot : null;
            }
        }

        public UIPresentationResult Activate()
        {
            if (!IsMainThread())
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ThreadViolation,
                    ThreadViolationDetail);
            }

            if (disposed)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (route != null
                && status == UIPresentationSurfaceStatus.Active)
            {
                return UIPresentationResult.Success;
            }

            if (!router.TryCreateRoute(
                    hostRoot,
                    renderLayer,
                    in settings,
                    out URPCameraStackRoute created,
                    out UIPresentationFailure failure))
            {
                status = UIPresentationSurfaceStatus.Rejected;
                return UIPresentationResult.Fail(failure);
            }

            route = created;
            status = UIPresentationSurfaceStatus.Active;
            refreshCount++;
            route.ApplyVisibility(hostVisible, paused);
            return UIPresentationResult.Success;
        }

        public void Release()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            DisposeRoute();
            if (!disposed)
            {
                status = UIPresentationSurfaceStatus.Inactive;
            }
        }

        public void SetHostVisible(bool visible)
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            hostVisible = visible;
            route?.ApplyVisibility(hostVisible, paused);
        }

        public void SetPaused(bool value)
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            paused = value;
            route?.ApplyVisibility(hostVisible, paused);
        }

        public void RequestRedraw()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            redrawRequestCount++;
            if (route != null
                && status == UIPresentationSurfaceStatus.Active)
            {
                refreshCount++;
            }
        }

        public UIPresentationSurfaceDiagnostics GetDiagnostics()
        {
            EnsureMainThread();
            return new UIPresentationSurfaceDiagnostics(
                slotId,
                status,
                capabilities,
                hostVisible,
                paused,
                refreshCount,
                redrawRequestCount,
                0,
                0,
                0,
                0,
                0,
                UIPresentationTargetToken.None,
                UIPresentationKey.None);
        }

        public void Dispose()
        {
            if (!IsMainThread() || disposed)
            {
                return;
            }

            DisposeRoute();
            disposed = true;
            status = UIPresentationSurfaceStatus.Disposed;
        }

        private void DisposeRoute()
        {
            URPCameraStackRoute current = route;
            route = null;
            if (current != null)
            {
                current.Dispose();
            }
        }

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }

        private void EnsureMainThread()
        {
            if (!IsMainThread())
            {
                throw new InvalidOperationException(ThreadViolationDetail);
            }
        }
    }
}
