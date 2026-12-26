using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public sealed class URPCameraStackRouter : IDisposable
    {
        private const int DefaultMaxActiveRoutes = 4;
        private const int MaximumActiveRouteBudget = 32;
        private const string UnavailableDetail =
            "Camera stack router is not available.";
        private const string BaseCameraMissingDetail =
            "Base camera reference is missing.";
        private const string BaseCameraDataMissingDetail =
            "Base camera does not have URP UniversalAdditionalCameraData.";
        private const string NotBaseCameraDetail =
            "Base camera render type must be Base.";
        private const string PipelineUnavailableDetail =
            "URP pipeline asset is not assigned or initialized.";
        private const string StackingUnsupportedDetail =
            "Base camera renderer does not support camera stacking.";
        private const string BudgetRejectedDetail =
            "Camera stack route budget exceeded.";
        private const string DisposedDetail =
            "Camera stack router has been disposed.";

        private readonly Camera baseCamera;
        private readonly int maxActiveRoutes;
        private int activeRoutes;
        private bool disposed;

        public URPCameraStackRouter(Camera baseCamera)
            : this(baseCamera, DefaultMaxActiveRoutes)
        {
        }

        public URPCameraStackRouter(Camera baseCamera, int maxActiveRoutes)
        {
            if (maxActiveRoutes < 1
                || maxActiveRoutes > MaximumActiveRouteBudget)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxActiveRoutes),
                    "Camera stack route budget must be within 1..32.");
            }

            this.baseCamera = baseCamera;
            this.maxActiveRoutes = maxActiveRoutes;
        }

        public bool IsAvailable =>
            !disposed
            && TryResolveBaseCamera(
                out _,
                out _,
                out _);

        public int ActiveRouteCount => activeRoutes;

        public int MaxActiveRoutes => maxActiveRoutes;

        public Camera BaseCamera => baseCamera != null ? baseCamera : null;

        internal bool TryCreateRoute(
            RectTransform hostRoot,
            int renderLayer,
            in URPCameraStackRoutingSettings settings,
            out URPCameraStackRoute route,
            out UIPresentationFailure failure)
        {
            route = null;
            if (!TryResolveBaseCamera(
                    out _,
                    out UniversalAdditionalCameraData baseData,
                    out failure))
            {
                return false;
            }

            if (hostRoot == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidRequest,
                    "HostRoot must reference an active RectTransform.");
                return false;
            }

            if (activeRoutes >= maxActiveRoutes)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.BudgetRejected,
                    BudgetRejectedDetail);
                return false;
            }

            GameObject cameraObject = null;
            GameObject canvasObject = null;
            bool stackAttached = false;
            try
            {
                cameraObject = new GameObject("URPCameraStackOverlayCamera");
                Camera overlayCamera =
                    cameraObject.AddComponent<Camera>();
                overlayCamera.orthographic = true;
                overlayCamera.orthographicSize = 5f;
                overlayCamera.nearClipPlane = 0.1f;
                overlayCamera.farClipPlane = 1000f;
                overlayCamera.clearFlags = settings.ClearDepth
                    ? CameraClearFlags.Depth
                    : CameraClearFlags.Nothing;
                overlayCamera.cullingMask = settings.CullingMask;
                overlayCamera.depth = 0f;
                overlayCamera.enabled = true;

                UniversalAdditionalCameraData overlayData =
                    cameraObject.AddComponent<
                        UniversalAdditionalCameraData>();
                overlayData.renderType = CameraRenderType.Overlay;
                overlayData.renderPostProcessing =
                    settings.RenderPostProcessing;

                canvasObject = new GameObject(
                    "URPCameraStackRoutedCanvas",
                    typeof(RectTransform),
                    typeof(Canvas));
                canvasObject.layer = renderLayer;
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = overlayCamera;
                canvas.planeDistance = settings.CanvasPlaneDistance;
                canvas.overrideSorting = false;
                canvas.sortingOrder = 0;
                canvas.additionalShaderChannels =
                    AdditionalCanvasShaderChannels.None;

                List<Camera> stack = GetCameraStack(baseData);
                if (stack == null)
                {
                    DestroyObject(canvasObject);
                    DestroyObject(cameraObject);
                    failure = new UIPresentationFailure(
                        UIPresentationErrorKeys.ResourceUnavailable,
                        StackingUnsupportedDetail);
                    return false;
                }

                stack.Add(overlayCamera);
                stackAttached = true;
                route = new URPCameraStackRoute(
                    this,
                    baseData,
                    overlayCamera,
                    canvas,
                    cameraObject,
                    canvasObject);
                activeRoutes++;
                failure = UIPresentationFailure.None;
                return true;
            }
            catch (Exception exception)
            {
                if (stackAttached)
                {
                    List<Camera> stack = GetCameraStack(baseData);
                    if (stack != null && cameraObject != null)
                    {
                        Camera createdCamera =
                            cameraObject.GetComponent<Camera>();
                        stack.Remove(createdCamera);
                    }
                }

                DestroyObject(canvasObject);
                DestroyObject(cameraObject);
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    "Camera stack route initialization failed: "
                    + exception.Message);
                return false;
            }
        }

        internal void NotifyRouteDisposed()
        {
            if (activeRoutes > 0)
            {
                activeRoutes--;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            activeRoutes = 0;
        }

        internal static List<Camera> GetCameraStack(
            UniversalAdditionalCameraData baseData)
        {
            if (baseData == null
                || baseData.renderType != CameraRenderType.Base
                || UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset == null)
            {
                return null;
            }

            return baseData.cameraStack;
        }

        internal static void DestroyObject(UnityEngine.Object target)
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

        private bool TryResolveBaseCamera(
            out Camera camera,
            out UniversalAdditionalCameraData baseData,
            out UIPresentationFailure failure)
        {
            camera = null;
            baseData = null;
            if (disposed)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.Disposed,
                    DisposedDetail);
                return false;
            }

            if (baseCamera == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    BaseCameraMissingDetail);
                return false;
            }

            if (!baseCamera.TryGetComponent(
                    out baseData)
                || baseData == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    BaseCameraDataMissingDetail);
                return false;
            }

            if (baseData.renderType != CameraRenderType.Base)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    NotBaseCameraDetail);
                return false;
            }

            if (UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    PipelineUnavailableDetail);
                return false;
            }

            List<Camera> stack = baseData.cameraStack;
            if (stack == null)
            {
                failure = new UIPresentationFailure(
                    UIPresentationErrorKeys.ResourceUnavailable,
                    StackingUnsupportedDetail);
                return false;
            }

            camera = baseCamera;
            failure = UIPresentationFailure.None;
            return true;
        }
    }
}
