using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Presentation
{
    public sealed class RenderTextureStageSurface
        : IUIPresentationSurface,
          IUIPresentationVisibilitySurface,
          IUIPresentationPauseSurface,
          IUIPresentationRefreshSurface,
          IUIPresentationVisualMountSurface,
          IUIPresentationVisualRotationSurface,
          IUIPresentationPointerSurface,
          IUIPresentationDiagnosticsSurface,
          IUIPresentationTargetLabelResolver,
          IUI3DStageActivationClient
    {
        private const string ThreadViolationDetail =
            "Presentation surface requires the Unity main thread.";
        private const string DisposedDetail =
            "Presentation surface has been disposed.";
        private const string InvalidVisualDetail =
            "Presentation visual and role must be valid.";
        private const string InactiveDetail =
            "Presentation surface is not active.";
        private const string BudgetRejectedDetail =
            "Presentation surface activation was rejected by the instance budget.";
        private const string ActivationFailedDetail =
            "Presentation surface activation could not acquire stage resources.";
        private const string PoolDisposedDetail =
            "Presentation stage pool is not available.";
        private const string CloneSuffix = "(Clone)";

        private readonly UIEmbedded3DPanel panel;
        private readonly UI3DStagePool pool;
        private readonly UI3DStageConfig config;
        private readonly UIPresentationKeySet capabilities;
        private readonly UIPresentationRefreshPolicy refresh;
        private readonly int renderLayer;
        private readonly UIPresentationViewportSize viewportSize;
        private readonly string slotId;
        private readonly string stageKey;
        private readonly int maxActiveInstances;
        private readonly UI3DStageOverflowPolicy overflowPolicy;
        private readonly int idleRetention;
        private readonly float clickRotationDegrees;
        private readonly float dragDegreesPerUnit;
        private readonly int mainThreadId;
        private readonly List<GameObject> visuals = new List<GameObject>();

        private RenderTexture renderTexture;
        private UI3DStageTextureTier acquiredTier;
        private UIPresentationSurfaceStatus status =
            UIPresentationSurfaceStatus.Inactive;
        private IUIPresentationPointerListener pointerListener;
        private UIPresentationTargetToken lastTarget;
        private UIPresentationKey lastPointerPhase;
        private string lastClickedTarget;
        private bool disposed;
        private bool hostVisible = true;
        private bool renderPaused;
        private bool dirtyPending;
        private bool pointerCaptured;
        private int lastRenderFrame;
        private int refreshCount;
        private int redrawRequestCount;
        private int pointerDownCount;
        private int pointerDragCount;
        private int clickCount;
        private int visualAttachCount;

        internal RenderTextureStageSurface(
            in UIPresentationRequest request,
            UI3DStageConfig config,
            UIEmbedded3DPanel panel,
            UI3DStagePool pool,
            UIPresentationKeySet capabilities)
        {
            this.panel = panel
                ?? throw new ArgumentNullException(nameof(panel));
            this.config = config
                ?? throw new ArgumentNullException(nameof(config));
            this.pool = pool
                ?? throw new ArgumentNullException(nameof(pool));
            this.capabilities = capabilities;
            slotId = request.SlotId;
            stageKey = request.SlotId;
            refresh = request.Refresh;
            renderLayer = request.RenderLayer;
            viewportSize = request.ViewportSize;
            maxActiveInstances = config.MaxActiveInstances;
            overflowPolicy = config.OverflowPolicy;
            idleRetention = config.IdleTextureRetentionPerTier;
            clickRotationDegrees = panel.ClickRotationDegrees;
            dragDegreesPerUnit = panel.DragDegreesPerUnit;
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
            panel.BindSurface(this);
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
                return disposed
                    || status != UIPresentationSurfaceStatus.Active
                    || IsRenderingSuppressed();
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

        public int VisualCount
        {
            get
            {
                EnsureMainThread();
                return visuals.Count;
            }
        }

        internal RenderTexture TargetTexture => renderTexture;

        internal UI3DStagePool StagePool => pool;

        internal string LastClickedTarget => lastClickedTarget;

        internal int RenderLayer => renderLayer;

        internal UIPresentationKey RefreshModeKey => refresh.Mode;

        public UIPresentationResult Activate()
        {
            if (!TryEnsureMainThread(out UIPresentationResult failure))
            {
                return failure;
            }

            if (disposed || panel == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (status == UIPresentationSurfaceStatus.Active
                || status == UIPresentationSurfaceStatus.Queued)
            {
                return UIPresentationResult.Success;
            }

            if (pool.IsDisposed)
            {
                status = UIPresentationSurfaceStatus.Inactive;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    PoolDisposedDetail);
            }

            UI3DStageActivationStatus decision;
            try
            {
                decision = pool.RequestActivation(
                    this,
                    stageKey,
                    maxActiveInstances,
                    overflowPolicy);
            }
            catch (ObjectDisposedException)
            {
                status = UIPresentationSurfaceStatus.Inactive;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    PoolDisposedDetail);
            }
            catch (ArgumentException exception)
            {
                status = UIPresentationSurfaceStatus.Inactive;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    exception.Message);
            }

            if (decision == UI3DStageActivationStatus.Rejected)
            {
                status = UIPresentationSurfaceStatus.Rejected;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.BudgetRejected,
                    BudgetRejectedDetail);
            }

            if (decision == UI3DStageActivationStatus.Queued)
            {
                status = UIPresentationSurfaceStatus.Queued;
                return UIPresentationResult.Success;
            }

            if (!TryActivateGranted())
            {
                status = UIPresentationSurfaceStatus.Inactive;
                if (!pool.IsDisposed)
                {
                    pool.CompleteRelease(this, stageKey);
                }

                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    ActivationFailedDetail);
            }

            return UIPresentationResult.Success;
        }

        public void Release()
        {
            EnsureMainThread();
            if (disposed || status == UIPresentationSurfaceStatus.Disposed)
            {
                return;
            }

            pointerCaptured = false;
            dirtyPending = false;
            if (status == UIPresentationSurfaceStatus.Queued)
            {
                status = UIPresentationSurfaceStatus.Inactive;
                if (!pool.IsDisposed)
                {
                    pool.CancelPending(this);
                }

                return;
            }

            RenderTexture released = renderTexture;
            UI3DStageTextureTier releasedTier = acquiredTier;
            bool wasActive = status == UIPresentationSurfaceStatus.Active;
            status = UIPresentationSurfaceStatus.Inactive;
            renderTexture = null;
            if (panel != null)
            {
                Camera camera = panel.RenderCamera;
                if (camera != null)
                {
                    camera.enabled = false;
                    camera.targetTexture = null;
                }

                RawImage display = panel.DisplaySurface;
                if (display != null
                    && ReferenceEquals(display.texture, released))
                {
                    display.texture = null;
                }
            }

            if (released != null)
            {
                if (!pool.IsDisposed)
                {
                    pool.ReleaseTexture(
                        releasedTier,
                        released,
                        idleRetention);
                }
                else
                {
                    DestroyRenderTexture(released);
                }
            }

            if (wasActive && !pool.IsDisposed)
            {
                pool.CompleteRelease(this, stageKey);
            }
        }

        public void Dispose()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            Release();
            disposed = true;
            status = UIPresentationSurfaceStatus.Disposed;
            pointerCaptured = false;
            dirtyPending = false;
            pointerListener = null;
            visuals.Clear();
            if (panel != null)
            {
                panel.UnbindSurface(this);
            }
        }

        public void SetHostVisible(bool visible)
        {
            EnsureMainThread();
            if (disposed || hostVisible == visible)
            {
                return;
            }

            hostVisible = visible;
            ApplySuppression();
        }

        public void SetPaused(bool paused)
        {
            EnsureMainThread();
            if (disposed || renderPaused == paused)
            {
                return;
            }

            renderPaused = paused;
            ApplySuppression();
        }

        public void RequestRedraw()
        {
            EnsureMainThread();
            if (disposed
                || status != UIPresentationSurfaceStatus.Active
                || refresh.Mode != UIPresentationRefreshModeKeys.DirtyFrame)
            {
                return;
            }

            MarkDirtyForRedraw();
            redrawRequestCount++;
        }

        public UIPresentationResult AttachVisual(
            GameObject visual,
            Transform anchor,
            UIPresentationKey role)
        {
            if (!TryEnsureMainThread(out UIPresentationResult failure))
            {
                return failure;
            }

            if (disposed || panel == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (visual == null || !role.IsValid)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    InvalidVisualDetail);
            }

            if (status != UIPresentationSurfaceStatus.Active)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidState,
                    InactiveDetail);
            }

            Transform stageRoot = panel.StageRoot;
            if (stageRoot == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    ActivationFailedDetail);
            }

            Transform parent = anchor != null
                && (anchor == stageRoot || anchor.IsChildOf(stageRoot))
                ? anchor
                : stageRoot;
            Transform visualTransform = visual.transform;
            visualTransform.SetParent(parent, false);
            visualTransform.localPosition = Vector3.zero;
            visualTransform.localRotation = Quaternion.identity;
            visualTransform.localScale = Vector3.one;
            if (visualTransform.name.EndsWith(
                    CloneSuffix,
                    StringComparison.Ordinal))
            {
                visualTransform.name = visualTransform.name.Substring(
                    0,
                    visualTransform.name.Length - CloneSuffix.Length);
            }

            panel.SetLayerRecursive(visualTransform, renderLayer);
            MarkDirtyForRedraw();
            if (!ContainsVisual(visual))
            {
                visuals.Add(visual);
            }

            visualAttachCount++;
            return UIPresentationResult.Success;
        }

        public bool DetachVisual(GameObject visual)
        {
            EnsureMainThread();
            if (disposed || visual == null)
            {
                return false;
            }

            for (int index = 0; index < visuals.Count; index++)
            {
                if (ReferenceEquals(visuals[index], visual))
                {
                    visuals.RemoveAt(index);
                    return true;
                }
            }

            return false;
        }

        public bool RotateVisual(float yawDegrees)
        {
            EnsureMainThread();
            if (disposed
                || panel == null
                || status != UIPresentationSurfaceStatus.Active
                || yawDegrees == 0f
                || float.IsNaN(yawDegrees)
                || float.IsInfinity(yawDegrees))
            {
                return false;
            }

            Transform target = panel.RotationTarget;
            if (target == null)
            {
                return false;
            }

            target.Rotate(0f, yawDegrees, 0f, Space.Self);
            MarkDirtyForRedraw();
            return true;
        }

        public bool HandlePointerEvent(
            in UIPresentationPointerEvent pointerEvent)
        {
            EnsureMainThread();
            if (disposed || panel == null || !pointerEvent.Phase.IsValid)
            {
                return false;
            }

            UIPresentationKey phase = pointerEvent.Phase;
            if (phase == UIPresentationPointerKeys.PhaseDown)
            {
                if (status != UIPresentationSurfaceStatus.Active
                    || !pointerEvent.Target.IsValid
                    || !panel.TryRaycastStage(
                        pointerEvent.NormalizedPosition,
                        out RaycastHit _))
                {
                    return false;
                }

                pointerCaptured = true;
                pointerDownCount++;
                lastPointerPhase = phase;
                return true;
            }

            if (phase == UIPresentationPointerKeys.PhaseUp
                || phase == UIPresentationPointerKeys.PhaseCancel)
            {
                pointerCaptured = false;
                lastPointerPhase = phase;
                return false;
            }

            if (phase == UIPresentationPointerKeys.PhaseDrag)
            {
                if (status != UIPresentationSurfaceStatus.Active
                    || !pointerCaptured)
                {
                    return false;
                }

                Transform target = panel.RotationTarget;
                if (target == null)
                {
                    return false;
                }

                target.Rotate(
                    0f,
                    -pointerEvent.NormalizedDelta.x * dragDegreesPerUnit,
                    0f,
                    Space.Self);
                MarkDirtyForRedraw();
                pointerDragCount++;
                lastPointerPhase = phase;
                return true;
            }

            if (phase != UIPresentationPointerKeys.PhaseClick)
            {
                lastPointerPhase = phase;
                return false;
            }

            if (status != UIPresentationSurfaceStatus.Active
                || !pointerEvent.Target.IsValid)
            {
                return false;
            }

            if (!panel.TryRaycastStage(
                    pointerEvent.NormalizedPosition,
                    out RaycastHit raycastHit)
                || raycastHit.collider == null)
            {
                return false;
            }

            Transform clicked = raycastHit.collider.transform;
            clicked.Rotate(0f, clickRotationDegrees, 0f, Space.Self);
            clickCount++;
            lastTarget = pointerEvent.Target;
            lastPointerPhase = phase;
            lastClickedTarget = clicked.name;
            MarkDirtyForRedraw();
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
            if (disposed)
            {
                return;
            }

            pointerListener = value;
        }

        public UIPresentationSurfaceDiagnostics GetDiagnostics()
        {
            EnsureMainThread();
            return new UIPresentationSurfaceDiagnostics(
                slotId,
                status,
                capabilities,
                hostVisible,
                IsPaused,
                refreshCount,
                redrawRequestCount,
                pointerDownCount,
                pointerDragCount,
                clickCount,
                visualAttachCount,
                visuals.Count,
                lastTarget,
                lastPointerPhase);
        }

        public bool TryResolveTargetLabel(
            in UIPresentationTargetToken token,
            out string label)
        {
            label = string.Empty;
            if (disposed || panel == null || !token.IsValid)
            {
                return false;
            }

            Transform stageRoot = panel.StageRoot;
            if (stageRoot != null
                && TryFindTokenInHierarchy(stageRoot, in token, out string stageLabel))
            {
                label = stageLabel;
                return true;
            }

            for (int index = 0; index < visuals.Count; index++)
            {
                GameObject visual = visuals[index];
                if (visual != null
                    && TryFindTokenInHierarchy(
                        visual.transform,
                        in token,
                        out string visualLabel))
                {
                    label = visualLabel;
                    return true;
                }
            }

            return false;
        }

        bool IUI3DStageActivationClient.TryGrantQueuedActivation()
        {
            if (disposed
                || panel == null
                || status != UIPresentationSurfaceStatus.Queued
                || pool.IsDisposed)
            {
                status = UIPresentationSurfaceStatus.Inactive;
                return false;
            }

            bool granted = TryActivateGranted();
            if (!granted)
            {
                status = UIPresentationSurfaceStatus.Inactive;
            }

            return granted;
        }

        internal void NotifyPanelEnabled()
        {
            if (!disposed && status == UIPresentationSurfaceStatus.Active)
            {
                ApplySuppression();
            }
        }

        internal void TickRefresh()
        {
            if (disposed
                || panel == null
                || status != UIPresentationSurfaceStatus.Active)
            {
                return;
            }

            Camera camera = panel.RenderCamera;
            if (camera == null)
            {
                return;
            }

            if (IsRenderingSuppressed())
            {
                if (camera.enabled)
                {
                    camera.enabled = false;
                }

                return;
            }

            UIPresentationKey mode = refresh.Mode;
            if (mode == UIPresentationRefreshModeKeys.Continuous)
            {
                if (!camera.enabled)
                {
                    camera.enabled = true;
                }

                refreshCount++;
                return;
            }

            if (camera.enabled)
            {
                camera.enabled = false;
            }

            if (mode == UIPresentationRefreshModeKeys.DirtyFrame)
            {
                if (!dirtyPending)
                {
                    return;
                }

                dirtyPending = false;
                lastRenderFrame = Time.frameCount;
                camera.Render();
                refreshCount++;
                return;
            }

            if (mode == UIPresentationRefreshModeKeys.FrameLimited)
            {
                int interval = ResolveRefreshInterval();
                if (Time.frameCount - lastRenderFrame < interval)
                {
                    return;
                }

                lastRenderFrame = Time.frameCount;
                camera.Render();
                refreshCount++;
            }
        }

        private bool TryActivateGranted()
        {
            if (panel == null)
            {
                return false;
            }

            UI3DStageTextureTier tier = new UI3DStageTextureTier(
                viewportSize.Width,
                viewportSize.Height,
                viewportSize.Depth);
            RenderTexture acquired = null;
            try
            {
                acquired = pool.AcquireTexture(
                    tier,
                    UIPresentationObjectId.Of(panel.gameObject));
                if (acquired == null)
                {
                    status = UIPresentationSurfaceStatus.Inactive;
                    return false;
                }

                renderTexture = acquired;
                acquiredTier = tier;
                panel.ApplyStageConfiguration(config);
                panel.ApplyStageIsolation();
                panel.ApplyRenderLayer(renderLayer);
                RawImage display = panel.DisplaySurface;
                if (display != null)
                {
                    display.texture = acquired;
                }

                Camera camera = panel.RenderCamera;
                if (camera != null)
                {
                    camera.targetTexture = acquired;
                    camera.enabled = false;
                }

                ResetDiagnostics();
                lastRenderFrame =
                    Time.frameCount - ResolveRefreshInterval();
                status = UIPresentationSurfaceStatus.Active;
                ApplySuppression();
                return true;
            }
            catch (Exception)
            {
                Camera camera = panel.RenderCamera;
                if (camera != null)
                {
                    camera.enabled = false;
                    camera.targetTexture = null;
                }

                RawImage display = panel.DisplaySurface;
                if (display != null
                    && ReferenceEquals(display.texture, acquired))
                {
                    display.texture = null;
                }

                renderTexture = null;
                acquiredTier = default;
                if (acquired != null)
                {
                    if (!pool.IsDisposed)
                    {
                        pool.ReleaseTexture(tier, acquired, 0);
                    }
                    else
                    {
                        DestroyRenderTexture(acquired);
                    }
                }

                status = UIPresentationSurfaceStatus.Inactive;
                return false;
            }
        }

        private void ApplySuppression()
        {
            if (disposed
                || status != UIPresentationSurfaceStatus.Active
                || panel == null)
            {
                return;
            }

            Camera camera = panel.RenderCamera;
            if (camera == null)
            {
                return;
            }

            if (IsRenderingSuppressed())
            {
                camera.enabled = false;
                return;
            }

            UIPresentationKey mode = refresh.Mode;
            if (mode == UIPresentationRefreshModeKeys.Continuous)
            {
                camera.enabled = true;
                return;
            }

            camera.enabled = false;
            if (mode == UIPresentationRefreshModeKeys.DirtyFrame)
            {
                dirtyPending = true;
                return;
            }

            lastRenderFrame =
                Time.frameCount - ResolveRefreshInterval();
        }

        private bool IsRenderingSuppressed()
        {
            return renderPaused
                || !hostVisible
                || panel == null
                || !panel.isActiveAndEnabled;
        }

        private void MarkDirtyForRedraw()
        {
            if (refresh.Mode == UIPresentationRefreshModeKeys.DirtyFrame)
            {
                dirtyPending = true;
            }
        }

        private void ResetDiagnostics()
        {
            pointerCaptured = false;
            dirtyPending = true;
            refreshCount = 0;
            redrawRequestCount = 0;
            pointerDownCount = 0;
            pointerDragCount = 0;
            clickCount = 0;
            visualAttachCount = 0;
            lastTarget = UIPresentationTargetToken.None;
            lastPointerPhase = UIPresentationKey.None;
            lastClickedTarget = null;
            visuals.Clear();
        }

        private static bool TryFindTokenInHierarchy(
            Transform node,
            in UIPresentationTargetToken token,
            out string label)
        {
            label = string.Empty;
            if (node == null)
            {
                return false;
            }

            if (new UIPresentationTargetToken(
                    UIPresentationObjectId.TokenValueOf(node.gameObject)) == token)
            {
                label = node.name;
                return true;
            }

            for (int index = 0; index < node.childCount; index++)
            {
                if (TryFindTokenInHierarchy(
                        node.GetChild(index),
                        in token,
                        out label))
                {
                    return true;
                }
            }

            return false;
        }

        private int ResolveRefreshInterval()
        {
            return Mathf.Max(1, refresh.IntervalFrames);
        }

        private bool ContainsVisual(GameObject visual)
        {
            for (int index = 0; index < visuals.Count; index++)
            {
                if (ReferenceEquals(visuals[index], visual))
                {
                    return true;
                }
            }

            return false;
        }

        private static void DestroyRenderTexture(RenderTexture target)
        {
            if (target == null)
            {
                return;
            }

            target.Release();
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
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

        private bool TryEnsureMainThread(out UIPresentationResult failure)
        {
            if (IsMainThread())
            {
                failure = UIPresentationResult.Success;
                return true;
            }

            failure = UIPresentationResult.Fail(
                UIPresentationErrorKeys.ThreadViolation,
                ThreadViolationDetail);
            return false;
        }
    }
}
