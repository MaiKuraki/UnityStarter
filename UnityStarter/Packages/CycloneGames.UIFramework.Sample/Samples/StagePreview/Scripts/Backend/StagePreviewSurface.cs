using System;
using System.Threading;
using CycloneGames.UIFramework.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public sealed class StagePreviewSurface
        : IUIPresentationSurface,
          IUIPresentationVisibilitySurface,
          IUIPresentationPauseSurface,
          IUIPresentationRefreshSurface,
          IUIPresentationVisualMountSurface,
          IUIPresentationVisualRotationSurface,
          IUIPresentationPointerSurface,
          IUIPresentationDiagnosticsSurface,
          IStagePreviewControlSurface
    {
        private const int MaximumRefreshIntervalFrames = 120;
        private const string ThreadViolationDetail =
            "Sample presentation surface requires the Unity main thread.";
        private const string DisposedDetail =
            "Sample presentation surface has been disposed.";
        private const string ActivationFailedDetail =
            "Sample stage preview activation failed.";
        private const string InvalidStateDetail =
            "Sample presentation surface is not active.";
        private const string MaterialUnavailableDetail =
            "Sample stage material is unavailable for visual mounting.";
        private const string VisualAlreadyAttachedDetail =
            "Sample presentation surface already has an attached visual.";
        private const string InvalidSpinSpeedDetail =
            "Spin speed must be finite and within 0..1440 degrees per second.";

        private readonly string slotId;
        private readonly RectTransform hostRoot;
        private readonly int width;
        private readonly int height;
        private readonly int depth;
        private readonly int renderLayer;
        private readonly UIPresentationKey refreshMode;
        private readonly int refreshIntervalFrames;
        private readonly string resourceBindingId;
        private readonly Color backgroundColor;
        private readonly float fieldOfView;
        private readonly IUIPresentationResourceProvider resourceProvider;
        private readonly UIPresentationKeySet capabilities;
        private readonly int mainThreadId;

        private UIPresentationSurfaceStatus status =
            UIPresentationSurfaceStatus.Inactive;
        private bool disposed;
        private bool hostVisible = true;
        private bool paused;
        private bool redrawPending;
        private int frameCounter;
        private int refreshCount;
        private int redrawRequestCount;
        private int pointerDownCount;
        private int pointerDragCount;
        private int clickCount;
        private int visualAttachCount;
        private float spinSpeedDegreesPerSecond;
        private UIPresentationTargetToken lastTarget;
        private UIPresentationKey lastPointerPhase;
        private IUIPresentationPointerListener pointerListener;
        private GameObject previewRoot;
        private RawImage previewImage;
        private RenderTexture targetTexture;
        private GameObject rigRoot;
        private Transform visualAnchor;
        private Camera renderCamera;
        private StagePreviewSurfaceDriver driver;
        private IUIPresentationResourceLease materialLease;
        private Material stageMaterial;
        private GameObject attachedVisual;
        private Renderer[] attachedRenderers;
        private Material[][] originalMaterials;

        internal StagePreviewSurface(
            in UIPresentationRequest request,
            StagePreviewConfig config,
            IUIPresentationResourceProvider resourceProvider,
            UIPresentationKeySet capabilities)
        {
            slotId = request.SlotId;
            hostRoot = request.HostRoot;
            width = request.ViewportSize.Width;
            height = request.ViewportSize.Height;
            depth = request.ViewportSize.Depth;
            renderLayer = request.RenderLayer;
            refreshMode = request.Refresh.Mode;
            refreshIntervalFrames = Mathf.Clamp(
                request.Refresh.IntervalFrames,
                1,
                MaximumRefreshIntervalFrames);
            resourceBindingId = config.ResourceBindingId;
            backgroundColor = config.BackgroundColor;
            fieldOfView = config.FieldOfView;
            spinSpeedDegreesPerSecond = config.SpinSpeedDegreesPerSecond;
            this.resourceProvider = resourceProvider;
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

        public int VisualCount
        {
            get
            {
                EnsureMainThread();
                return attachedVisual != null ? 1 : 0;
            }
        }

        public Transform VisualAnchor
        {
            get
            {
                EnsureMainThread();
                return visualAnchor;
            }
        }

        public float SpinSpeedDegreesPerSecond
        {
            get
            {
                EnsureMainThread();
                return spinSpeedDegreesPerSecond;
            }
        }

        public UIPresentationResult Activate()
        {
            if (!TryEnsureMainThread(out UIPresentationResult threadFailure))
            {
                return threadFailure;
            }

            if (disposed)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (status == UIPresentationSurfaceStatus.Active)
            {
                return UIPresentationResult.Success;
            }

            if (status == UIPresentationSurfaceStatus.Rejected)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidState,
                    InvalidStateDetail);
            }

            var resourceRequest = new UIPresentationResourceRequest(
                resourceBindingId,
                StagePreviewKeys.StageMaterial);
            UIPresentationResourceLeaseResult resolved =
                resourceProvider.Resolve(in resourceRequest);
            if (!resolved.Succeeded)
            {
                status = UIPresentationSurfaceStatus.Rejected;
                return UIPresentationResult.Fail(
                    resolved.Failure.IsFailure
                        ? resolved.Failure
                        : new UIPresentationFailure(
                            UIPresentationErrorKeys.ResourceUnavailable,
                            ActivationFailedDetail));
            }

            IUIPresentationResourceLease lease = resolved.Lease;
            if (lease == null || lease.Resource is not Material material)
            {
                lease?.Release();
                status = UIPresentationSurfaceStatus.Rejected;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    ActivationFailedDetail);
            }

            RenderTexture createdTexture = null;
            GameObject createdPreview = null;
            GameObject createdRig = null;
            GameObject createdCamera = null;
            try
            {
                createdTexture = new RenderTexture(
                    width,
                    height,
                    depth,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB)
                {
                    name = "StagePreviewTarget",
                    antiAliasing = 1,
                    filterMode = FilterMode.Bilinear,
                    useMipMap = false,
                    autoGenerateMips = false,
                };
                if (!createdTexture.Create())
                {
                    throw new InvalidOperationException(
                        "Render texture creation returned false.");
                }

                createdPreview = new GameObject(
                    "StagePreview",
                    typeof(RectTransform),
                    typeof(RawImage));
                createdPreview.layer = hostRoot.gameObject.layer;
                RectTransform previewRect =
                    createdPreview.GetComponent<RectTransform>();
                previewRect.SetParent(hostRoot, false);
                previewRect.anchorMin = Vector2.zero;
                previewRect.anchorMax = Vector2.one;
                previewRect.offsetMin = Vector2.zero;
                previewRect.offsetMax = Vector2.zero;
                previewRect.localScale = Vector3.one;
                previewRect.localRotation = Quaternion.identity;
                RawImage createdImage = createdPreview.GetComponent<RawImage>();
                createdImage.texture = createdTexture;
                createdImage.raycastTarget = false;

                createdRig = new GameObject("StagePreviewRig");
                createdRig.transform.SetParent(hostRoot, false);
                createdRig.transform.localPosition = Vector3.zero;
                createdRig.transform.localRotation = Quaternion.identity;
                createdRig.transform.localScale = Vector3.one;
                Transform createdAnchor =
                    new GameObject("SampleStageVisualAnchor").transform;
                createdAnchor.SetParent(createdRig.transform, false);

                createdCamera = new GameObject("StagePreviewCamera");
                createdCamera.transform.SetParent(createdRig.transform, false);
                createdCamera.transform.localPosition =
                    new Vector3(0f, 0.35f, -3.2f);
                createdCamera.transform.localRotation = Quaternion.identity;
                createdCamera.transform.LookAt(
                    createdAnchor.position,
                    Vector3.up);
                Camera createdCameraComponent =
                    createdCamera.AddComponent<Camera>();
                createdCameraComponent.clearFlags =
                    CameraClearFlags.SolidColor;
                createdCameraComponent.backgroundColor = backgroundColor;
                createdCameraComponent.cullingMask = 1 << renderLayer;
                createdCameraComponent.fieldOfView = fieldOfView;
                createdCameraComponent.nearClipPlane = 0.1f;
                createdCameraComponent.farClipPlane = 30f;
                createdCameraComponent.depth = -10f;
                createdCameraComponent.targetTexture = createdTexture;
                createdCameraComponent.enabled = true;

                StagePreviewSurfaceDriver createdDriver =
                    createdCamera.AddComponent<StagePreviewSurfaceDriver>();

                previewRoot = createdPreview;
                previewImage = createdImage;
                targetTexture = createdTexture;
                rigRoot = createdRig;
                visualAnchor = createdAnchor;
                renderCamera = createdCameraComponent;
                driver = createdDriver;
                materialLease = lease;
                stageMaterial = material;
                lease = null;
                status = UIPresentationSurfaceStatus.Active;
                createdDriver.Bind(this);
                ApplySuppression();
                return UIPresentationResult.Success;
            }
            catch (Exception exception)
            {
                DestroyObject(createdCamera);
                DestroyObject(createdRig);
                DestroyObject(createdPreview);
                DestroyTexture(createdTexture);
                lease?.Release();
                status = UIPresentationSurfaceStatus.Rejected;
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    ActivationFailedDetail + " " + exception.Message);
            }
        }

        public void Release()
        {
            EnsureMainThread();
            if (disposed || status == UIPresentationSurfaceStatus.Disposed)
            {
                return;
            }

            CleanupActivatedResources();
            status = UIPresentationSurfaceStatus.Inactive;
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
            pointerListener = null;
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

        public void SetPaused(bool value)
        {
            EnsureMainThread();
            if (disposed || paused == value)
            {
                return;
            }

            paused = value;
            ApplySuppression();
        }

        public void RequestRedraw()
        {
            EnsureMainThread();
            if (disposed
                || status != UIPresentationSurfaceStatus.Active
                || refreshMode != UIPresentationRefreshModeKeys.DirtyFrame)
            {
                return;
            }

            redrawPending = true;
            redrawRequestCount++;
        }

        public UIPresentationResult AttachVisual(
            GameObject visual,
            Transform anchor,
            UIPresentationKey role)
        {
            if (!TryEnsureMainThread(out UIPresentationResult threadFailure))
            {
                return threadFailure;
            }

            if (disposed)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (status != UIPresentationSurfaceStatus.Active
                || visualAnchor == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidState,
                    InvalidStateDetail);
            }

            if (visual == null || !role.IsValid)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    "Visual mount requires a visual instance and a valid role key.");
            }

            if (attachedVisual != null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidState,
                    VisualAlreadyAttachedDetail);
            }

            if (stageMaterial == null)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    MaterialUnavailableDetail);
            }

            Renderer[] renderers =
                visual.GetComponentsInChildren<Renderer>(true);
            var originalSets = new Material[renderers.Length][];
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                Material[] original = renderer.sharedMaterials;
                originalSets[index] = original;
                var replacement = new Material[original.Length];
                for (int materialIndex = 0;
                     materialIndex < replacement.Length;
                     materialIndex++)
                {
                    replacement[materialIndex] = stageMaterial;
                }

                renderer.sharedMaterials = replacement;
            }

            Transform[] transforms =
                visual.GetComponentsInChildren<Transform>(true);
            for (int index = 0; index < transforms.Length; index++)
            {
                transforms[index].gameObject.layer = renderLayer;
            }

            Transform mountAnchor = anchor != null ? anchor : visualAnchor;
            visual.transform.SetParent(mountAnchor, false);
            attachedVisual = visual;
            attachedRenderers = renderers;
            originalMaterials = originalSets;
            visualAttachCount++;
            return UIPresentationResult.Success;
        }

        public bool DetachVisual(GameObject visual)
        {
            if (!IsMainThread())
            {
                return false;
            }

            if (disposed
                || visual == null
                || !ReferenceEquals(attachedVisual, visual))
            {
                return false;
            }

            RestoreAttachedMaterials();
            attachedVisual = null;
            attachedRenderers = null;
            originalMaterials = null;
            return true;
        }

        public bool RotateVisual(float yawDegrees)
        {
            if (!IsMainThread())
            {
                return false;
            }

            if (disposed
                || status != UIPresentationSurfaceStatus.Active
                || attachedVisual == null
                || yawDegrees == 0f)
            {
                return false;
            }

            attachedVisual.transform.Rotate(0f, yawDegrees, 0f, Space.Self);
            return true;
        }

        public bool HandlePointerEvent(
            in UIPresentationPointerEvent pointerEvent)
        {
            if (!IsMainThread()
                || disposed
                || status != UIPresentationSurfaceStatus.Active
                || !pointerEvent.IsValid)
            {
                return false;
            }

            UIPresentationKey phase = pointerEvent.Phase;
            if (phase == UIPresentationPointerKeys.PhaseDown)
            {
                pointerDownCount++;
                return pointerEvent.Target.IsValid;
            }

            if (phase == UIPresentationPointerKeys.PhaseDrag)
            {
                pointerDragCount++;
                return pointerEvent.NormalizedDelta.sqrMagnitude > 0f;
            }

            if (phase != UIPresentationPointerKeys.PhaseClick)
            {
                return false;
            }

            clickCount++;
            if (!pointerEvent.Target.IsValid)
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
                attachedVisual != null ? 1 : 0,
                lastTarget,
                lastPointerPhase);
        }

        public UIPresentationResult SetSpinSpeed(float degreesPerSecond)
        {
            if (!TryEnsureMainThread(out UIPresentationResult threadFailure))
            {
                return threadFailure;
            }

            if (disposed)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
            }

            if (float.IsNaN(degreesPerSecond)
                || float.IsInfinity(degreesPerSecond)
                || degreesPerSecond < 0f
                || degreesPerSecond > 1440f)
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidRequest,
                    InvalidSpinSpeedDetail);
            }

            spinSpeedDegreesPerSecond = degreesPerSecond;
            return UIPresentationResult.Success;
        }

        public void Advance(float deltaTimeSeconds)
        {
            EnsureMainThread();
            if (disposed
                || status != UIPresentationSurfaceStatus.Active
                || paused
                || !hostVisible
                || float.IsNaN(deltaTimeSeconds)
                || float.IsInfinity(deltaTimeSeconds)
                || deltaTimeSeconds < 0f)
            {
                return;
            }

            bool shouldRefresh;
            if (refreshMode == UIPresentationRefreshModeKeys.Continuous)
            {
                shouldRefresh = true;
            }
            else if (refreshMode
                == UIPresentationRefreshModeKeys.DirtyFrame)
            {
                shouldRefresh = redrawPending;
                redrawPending = false;
            }
            else if (refreshMode
                == UIPresentationRefreshModeKeys.FrameLimited)
            {
                frameCounter++;
                shouldRefresh = frameCounter >= refreshIntervalFrames;
                if (shouldRefresh)
                {
                    frameCounter = 0;
                }
            }
            else
            {
                shouldRefresh = false;
            }

            if (!shouldRefresh)
            {
                return;
            }

            refreshCount++;
            if (attachedVisual != null
                && spinSpeedDegreesPerSecond > 0f
                && deltaTimeSeconds > 0f)
            {
                attachedVisual.transform.Rotate(
                    0f,
                    spinSpeedDegreesPerSecond * deltaTimeSeconds,
                    0f,
                    Space.Self);
            }
        }

        private void CleanupActivatedResources()
        {
            RestoreAttachedMaterials();
            if (attachedVisual != null
                && rigRoot != null
                && attachedVisual.transform.IsChildOf(rigRoot.transform))
            {
                attachedVisual.transform.SetParent(null, false);
            }

            attachedVisual = null;
            attachedRenderers = null;
            originalMaterials = null;
            redrawPending = false;

            StagePreviewSurfaceDriver currentDriver = driver;
            driver = null;
            if (currentDriver != null)
            {
                currentDriver.Bind(null);
                DestroyObject(currentDriver.gameObject);
            }

            DestroyObject(rigRoot);
            rigRoot = null;
            visualAnchor = null;
            renderCamera = null;

            if (previewImage != null)
            {
                previewImage.texture = null;
                previewImage = null;
            }

            DestroyObject(previewRoot);
            previewRoot = null;

            RenderTexture releasedTexture = targetTexture;
            targetTexture = null;
            DestroyTexture(releasedTexture);

            IUIPresentationResourceLease releasedLease = materialLease;
            materialLease = null;
            stageMaterial = null;
            releasedLease?.Release();
        }

        private void RestoreAttachedMaterials()
        {
            if (attachedRenderers == null || originalMaterials == null)
            {
                return;
            }

            for (int index = 0;
                 index < attachedRenderers.Length
                     && index < originalMaterials.Length;
                 index++)
            {
                Renderer renderer = attachedRenderers[index];
                if (renderer != null)
                {
                    renderer.sharedMaterials = originalMaterials[index];
                }
            }
        }

        private void ApplySuppression()
        {
            if (previewRoot != null)
            {
                previewRoot.SetActive(hostVisible);
            }

            if (renderCamera != null)
            {
                renderCamera.enabled = status
                    == UIPresentationSurfaceStatus.Active
                    && hostVisible
                    && !paused;
            }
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

        private bool IsMainThread()
        {
            return Thread.CurrentThread.ManagedThreadId == mainThreadId;
        }

        private static void DestroyObject(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void DestroyTexture(RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            if (texture.IsCreated())
            {
                texture.Release();
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
