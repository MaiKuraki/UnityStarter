using System;
using System.Collections.Generic;
using System.Threading;
using CycloneGames.UIFramework.Presentation.Composition;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public sealed class URPCompositionHandle
        : IUIPresentationCompositionHandle,
          IUIPresentationCompositionVisibilityControl,
          IUIPresentationCompositionRefreshControl,
          IUIPresentationCompositionRotationControl
    {
        private readonly URPCompositionHost host;
        private readonly IUIPresentationResourceProvider resourceProvider;
        private readonly UIPresentationCompositionRequest request;
        private readonly RectTransform hostRoot;
        private readonly UIPresentationViewportSize viewport;
        private readonly int mainThreadId;

        private URPCompositionSettings settings;
        private GameObject sceneRoot;
        private Camera presentationCamera;
        private UniversalAdditionalCameraData cameraData;
        private Volume postVolume;
        private VolumeProfile postProfile;
        private URPCompositionDriver driver;
        private RenderTexture target;
        private bool targetHdr;
        private RawImage presentationImage;
        private RectTransform viewportRoot;
        private Transform contentRoot;
        private IUIPresentationResourceLease stylizeLease;
        private Material stylizeMaterial;
        private bool active;
        private bool visible = true;
        private bool paused;
        private bool disposed;
        private bool renderRequested;
        private int frameCountdown = 1;
        private bool cameraEnabled;

        internal URPCompositionHandle(
            URPCompositionHost host,
            IUIPresentationResourceProvider resourceProvider,
            in UIPresentationCompositionRequest request)
        {
            this.host = host;
            this.resourceProvider = resourceProvider;
            this.request = request;
            hostRoot = request.HostRoot;
            viewport = request.Viewport;
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        public bool IsActive => active;

        public RectTransform ViewportRoot => viewportRoot;

        public Transform ContentRoot => contentRoot;

        public UIPresentationViewportSize Viewport => viewport;

        public bool IsCameraEnabled => cameraEnabled;

        internal bool IsVisible => visible;

        internal bool IsPaused => paused;

        internal bool Initialize(out UIPresentationFailure failure)
        {
            if (!IsMainThread())
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ThreadViolation,
                    "Composition presentation handle requires the Unity main thread.");
                return false;
            }

            if (!URPCompositionSettings.TryRead(
                    request.Parameters,
                    out settings))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    "URP composition parameters are missing or invalid.");
                return false;
            }

            if (!settings.TryValidate(out string settingsError))
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    settingsError);
                return false;
            }

            UIPresentationKey refreshMode = request.RefreshPolicy.Mode;
            if (refreshMode != UIPresentationRefreshModeKeys.Continuous
                && refreshMode != UIPresentationRefreshModeKeys.DirtyFrame
                && refreshMode != UIPresentationRefreshModeKeys.FrameLimited
                && refreshMode != UIPresentationRefreshModeKeys.Manual)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Unsupported,
                    "URP composition handle does not support the refresh mode key.");
                return false;
            }

            UIPresentationResourceLeaseResult resolved =
                resourceProvider.Resolve(
                    new UIPresentationResourceRequest(
                        request.ResourceBindingId,
                        URPCompositionResourceKeys.StylizeMaterial));
            if (!resolved.Succeeded)
            {
                failure = resolved.Failure.IsFailure
                    ? resolved.Failure
                    : new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        "Composition stylize material is unavailable.");
                return false;
            }

            if (resolved.Lease.Resource is not Material material)
            {
                resolved.Lease.Release();
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    "Composition stylize resource is not a material.");
                return false;
            }

            stylizeLease = resolved.Lease;
            stylizeMaterial = material;
            try
            {
                BuildScene();
                ApplyCompositionFeatures();
                active = true;
                renderRequested = true;
                frameCountdown = 1;
                Tick();
                failure = UIPresentationFailure.None;
                return true;
            }
            catch (Exception exception)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    "URP composition handle initialization failed: "
                    + exception.Message);
                return false;
            }
        }

        public void SetVisible(bool value)
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            visible = value;
            if (presentationImage != null)
            {
                presentationImage.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                SetCameraEnabled(false);
                return;
            }

            renderRequested = true;
            if (RefreshPolicyIsContinuous())
            {
                SetCameraEnabled(true);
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
            if (paused)
            {
                SetCameraEnabled(false);
                return;
            }

            if (active && visible)
            {
                renderRequested = true;
                if (RefreshPolicyIsContinuous())
                {
                    SetCameraEnabled(true);
                }
            }
        }

        public void RequestRedraw()
        {
            EnsureMainThread();
            if (disposed)
            {
                return;
            }

            renderRequested = true;
        }

        public bool RotateVisual(float yawDegrees)
        {
            if (disposed
                || !active
                || !IsMainThread()
                || yawDegrees == 0f
                || contentRoot == null)
            {
                return false;
            }

            contentRoot.Rotate(0f, yawDegrees, 0f, Space.World);
            return true;
        }

        public void Release()
        {
            Dispose();
        }

        public void Dispose()
        {
            if (!IsMainThread())
            {
                throw new InvalidOperationException(
                    "Composition presentation handle requires the Unity main thread.");
            }

            if (disposed)
            {
                return;
            }

            disposed = true;
            active = false;
            cameraEnabled = false;
            if (presentationCamera != null)
            {
                presentationCamera.enabled = false;
                presentationCamera.targetTexture = null;
            }

            if (target != null)
            {
                host.ReleaseTarget(target, targetHdr);
                target = null;
            }

            if (presentationImage != null)
            {
                presentationImage.material = null;
                presentationImage.texture = null;
                URPCompositionHost.DestroyObject(
                    presentationImage.gameObject);
                presentationImage = null;
            }

            if (sceneRoot != null)
            {
                URPCompositionHost.DestroyObject(sceneRoot);
                sceneRoot = null;
            }

            if (postProfile != null)
            {
                URPCompositionHost.DestroyObject(postProfile);
                postProfile = null;
            }

            IUIPresentationResourceLease lease = stylizeLease;
            stylizeLease = null;
            stylizeMaterial = null;
            if (lease != null)
            {
                lease.Release();
            }

            viewportRoot = null;
            contentRoot = null;
            presentationCamera = null;
            cameraData = null;
            postVolume = null;
            driver = null;
            host.NotifyHandleDisposed();
        }

        public void Tick()
        {
            if (!active || disposed)
            {
                return;
            }

            if (!visible || paused)
            {
                SetCameraEnabled(false);
                return;
            }

            UIPresentationKey refreshMode = request.RefreshPolicy.Mode;
            bool shouldRender;
            if (refreshMode == UIPresentationRefreshModeKeys.Continuous)
            {
                shouldRender = true;
            }
            else if (refreshMode == UIPresentationRefreshModeKeys.DirtyFrame
                || refreshMode == UIPresentationRefreshModeKeys.Manual)
            {
                shouldRender = renderRequested;
                renderRequested = false;
            }
            else if (refreshMode == UIPresentationRefreshModeKeys.FrameLimited)
            {
                if (renderRequested)
                {
                    shouldRender = true;
                    renderRequested = false;
                    frameCountdown = request.RefreshPolicy.IntervalFrames;
                }
                else if (frameCountdown <= 1)
                {
                    shouldRender = true;
                    frameCountdown = request.RefreshPolicy.IntervalFrames;
                }
                else
                {
                    frameCountdown--;
                    shouldRender = false;
                }
            }
            else
            {
                shouldRender = false;
            }

            SetCameraEnabled(shouldRender);
        }

        private void BuildScene()
        {
            sceneRoot = new GameObject("PresentationCompositionRoot");
            driver = sceneRoot.AddComponent<URPCompositionDriver>();
            driver.Bind(this);

            contentRoot = new GameObject("PresentationCompositionContent").transform;
            contentRoot.SetParent(sceneRoot.transform, false);

            var cameraGo = new GameObject("PresentationCompositionCamera");
            cameraGo.transform.SetParent(sceneRoot.transform, false);
            presentationCamera = cameraGo.AddComponent<Camera>();
            presentationCamera.clearFlags = CameraClearFlags.SolidColor;
            presentationCamera.backgroundColor = new Color(0.05f, 0.07f, 0.14f, 1f);
            presentationCamera.fieldOfView = 34f;
            presentationCamera.nearClipPlane = 0.1f;
            presentationCamera.farClipPlane = 50f;
            cameraGo.transform.position = new Vector3(0f, 1.25f, -5.0f);
            cameraGo.transform.LookAt(new Vector3(0f, 1.2f, 0f));
            cameraData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = false;
            cameraData.antialiasing = AntialiasingMode.None;
            cameraData.dithering = false;

            BuildVolume();
            BuildPresentationCanvas();
        }

        private void BuildVolume()
        {
            var volumeGo = new GameObject("PresentationCompositionVolume");
            volumeGo.transform.SetParent(sceneRoot.transform, false);
            postVolume = volumeGo.AddComponent<Volume>();
            postVolume.isGlobal = true;
            postVolume.priority = 10f;
            postProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = postProfile.Add<Bloom>(true);
            bloom.intensity.Override(settings.BloomIntensity);
            bloom.threshold.Override(settings.BloomThreshold);
            bloom.scatter.Override(settings.BloomScatter);
            ColorAdjustments color = postProfile.Add<ColorAdjustments>(true);
            color.postExposure.Override(settings.PostExposure);
            color.contrast.Override(settings.Contrast);
            color.saturation.Override(settings.Saturation);
            postVolume.sharedProfile = postProfile;
            postVolume.weight = 0f;
        }

        private void BuildPresentationCanvas()
        {
            var imageGo = new GameObject("PresentationImage", typeof(RawImage));
            presentationImage = imageGo.GetComponent<RawImage>();
            presentationImage.raycastTarget = false;
            RectTransform imageRect = presentationImage.rectTransform;
            imageRect.SetParent(hostRoot, false);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            viewportRoot = imageRect;
        }

        private void ApplyCompositionFeatures()
        {
            bool hdr = settings.IsHdr;
            if (target != null)
            {
                presentationCamera.targetTexture = null;
                host.ReleaseTarget(target, targetHdr);
                target = null;
            }

            target = host.AcquireTarget(
                viewport.Width,
                viewport.Height,
                viewport.Depth,
                hdr);
            if (target == null)
            {
                throw new InvalidOperationException(
                    "Composition render target could not be created.");
            }

            targetHdr = hdr;
            presentationCamera.targetTexture = target;
            presentationImage.texture = target;
            presentationImage.material = hdr ? stylizeMaterial : null;
            cameraData.renderPostProcessing = hdr;
            if (postVolume != null)
            {
                postVolume.weight = hdr ? 1f : 0f;
            }
        }

        private bool RefreshPolicyIsContinuous()
        {
            return request.RefreshPolicy.Mode
                == UIPresentationRefreshModeKeys.Continuous;
        }

        private void SetCameraEnabled(bool value)
        {
            cameraEnabled = value;
            if (presentationCamera != null
                && presentationCamera.enabled != value)
            {
                presentationCamera.enabled = value;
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
                throw new InvalidOperationException(
                    "Composition presentation handle requires the Unity main thread.");
            }
        }
    }
}
