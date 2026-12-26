using System;
using System.Threading;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.Composition
{
    public sealed class UIPresentationCompositionSurface
        : IUIPresentationSurface,
          IUIPresentationVisibilitySurface,
          IUIPresentationPauseSurface,
          IUIPresentationRefreshSurface,
          IUIPresentationVisualRotationSurface,
          IUIPresentationPointerSurface,
          IUIPresentationDiagnosticsSurface
    {
        private const string ThreadViolationDetail =
            "Presentation surface requires the Unity main thread.";
        private const string DisposedDetail =
            "Presentation surface has been disposed.";
        private const string ActivationFailedDetail =
            "Composition presentation activation failed.";

        private readonly string slotId;
        private readonly UIPresentationCompositionRequest compositionRequest;
        private readonly IUIPresentationCompositionHost host;
        private readonly UIPresentationKeySet capabilities;
        private readonly int mainThreadId;

        private IUIPresentationCompositionHandle handle;
        private UIPresentationSurfaceStatus status =
            UIPresentationSurfaceStatus.Inactive;
        private bool disposed;
        private bool hostVisible = true;
        private bool paused;
        private int refreshCount;
        private int redrawRequestCount;
        private int pointerDownCount;
        private int pointerDragCount;
        private int clickCount;
        private int visualAttachCount;
        private UIPresentationTargetToken lastTarget;
        private UIPresentationKey lastPointerPhase;
        private IUIPresentationPointerListener pointerListener;

        internal UIPresentationCompositionSurface(
            string slotId,
            in UIPresentationCompositionRequest compositionRequest,
            IUIPresentationCompositionHost host,
            UIPresentationKeySet capabilities)
        {
            this.slotId = slotId;
            this.compositionRequest = compositionRequest;
            this.host = host;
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

        public int VisualAttachCount
        {
            get
            {
                EnsureMainThread();
                return visualAttachCount;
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

            if (handle != null && status == UIPresentationSurfaceStatus.Active)
            {
                return UIPresentationResult.Success;
            }

            UIPresentationCompositionHandleResult created =
                host.CreateHandle(in compositionRequest);
            if (!created.Succeeded)
            {
                status = UIPresentationSurfaceStatus.Rejected;
                UIPresentationFailure failure = created.Failure;
                return UIPresentationResult.Fail(
                    failure.IsFailure
                        ? failure
                        : new UIPresentationFailure(
                            UIPresentationErrorKeys.InvalidState,
                            ActivationFailedDetail));
            }

            handle = created.Handle;
            status = UIPresentationSurfaceStatus.Active;
            refreshCount++;
            if (handle is IUIPresentationCompositionVisibilityControl visibility)
            {
                visibility.SetVisible(hostVisible);
                visibility.SetPaused(paused);
            }

            return UIPresentationResult.Success;
        }

        public void Release()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            ReleaseHandle();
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
            if (handle is IUIPresentationCompositionVisibilityControl visibility)
            {
                visibility.SetVisible(visible);
            }
        }

        public void SetPaused(bool value)
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            paused = value;
            if (handle is IUIPresentationCompositionVisibilityControl visibility)
            {
                visibility.SetPaused(value);
            }
        }

        public void RequestRedraw()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            redrawRequestCount++;
            if (handle is IUIPresentationCompositionRefreshControl refresh)
            {
                refresh.RequestRedraw();
                refreshCount++;
            }
        }

        public bool RotateVisual(float yawDegrees)
        {
            if (!IsMainThread() || disposed || yawDegrees == 0f)
            {
                return false;
            }

            return handle != null
                && status == UIPresentationSurfaceStatus.Active
                && handle is IUIPresentationCompositionRotationControl rotation
                && rotation.RotateVisual(yawDegrees);
        }

        public bool HandlePointerEvent(
            in UIPresentationPointerEvent pointerEvent)
        {
            if (!IsMainThread() || disposed || !pointerEvent.Phase.IsValid)
            {
                return false;
            }

            UIPresentationKey phase = pointerEvent.Phase;
            if (phase == UIPresentationPointerKeys.PhaseDown)
            {
                pointerDownCount++;
                return pointerEvent.Target.IsValid
                    && status == UIPresentationSurfaceStatus.Active;
            }

            if (phase == UIPresentationPointerKeys.PhaseDrag)
            {
                pointerDragCount++;
                return pointerEvent.NormalizedDelta.sqrMagnitude > 0f
                    && status == UIPresentationSurfaceStatus.Active;
            }

            if (phase != UIPresentationPointerKeys.PhaseClick)
            {
                return false;
            }

            clickCount++;
            if (!pointerEvent.Target.IsValid
                || status != UIPresentationSurfaceStatus.Active)
            {
                return false;
            }

            lastTarget = pointerEvent.Target;
            lastPointerPhase = phase;
            IUIPresentationPointerListener listener = pointerListener;
            if (listener != null)
            {
                listener.OnPresentationPointerEvent(in pointerEvent);
            }

            return true;
        }

        public void SetPointerListener(IUIPresentationPointerListener value)
        {
            EnsureMainThread();
            pointerListener = disposed ? null : value;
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
                pointerDownCount,
                pointerDragCount,
                clickCount,
                visualAttachCount,
                0,
                lastTarget,
                lastPointerPhase);
        }

        public void Dispose()
        {
            if (!IsMainThread() || disposed)
            {
                return;
            }

            ReleaseHandle();
            disposed = true;
            pointerListener = null;
            status = UIPresentationSurfaceStatus.Disposed;
        }

        private void ReleaseHandle()
        {
            IUIPresentationCompositionHandle current = handle;
            handle = null;
            if (current != null)
            {
                current.Dispose();
            }

            lastTarget = UIPresentationTargetToken.None;
            lastPointerPhase = UIPresentationKey.None;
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
