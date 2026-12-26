using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    internal sealed class URPCameraStackRoute : IDisposable
    {
        private readonly URPCameraStackRouter router;
        private readonly UniversalAdditionalCameraData baseCameraData;
        private readonly Camera overlayCamera;
        private readonly Canvas routedCanvas;
        private readonly GameObject cameraObject;
        private readonly GameObject canvasObject;
        private bool disposed;

        internal URPCameraStackRoute(
            URPCameraStackRouter router,
            UniversalAdditionalCameraData baseCameraData,
            Camera overlayCamera,
            Canvas routedCanvas,
            GameObject cameraObject,
            GameObject canvasObject)
        {
            this.router = router;
            this.baseCameraData = baseCameraData;
            this.overlayCamera = overlayCamera;
            this.routedCanvas = routedCanvas;
            this.cameraObject = cameraObject;
            this.canvasObject = canvasObject;
        }

        internal Camera OverlayCamera => overlayCamera;

        internal Canvas RoutedCanvas => routedCanvas;

        internal RectTransform ViewportRoot =>
            routedCanvas != null ? routedCanvas.transform as RectTransform : null;

        internal void ApplyVisibility(bool visible, bool paused)
        {
            if (disposed)
            {
                return;
            }

            if (routedCanvas != null)
            {
                routedCanvas.enabled = visible;
            }

            if (overlayCamera != null)
            {
                overlayCamera.enabled = visible && !paused;
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            List<Camera> stack = URPCameraStackRouter.GetCameraStack(
                baseCameraData);
            if (stack != null && overlayCamera != null)
            {
                stack.Remove(overlayCamera);
            }

            URPCameraStackRouter.DestroyObject(canvasObject);
            URPCameraStackRouter.DestroyObject(cameraObject);
            router.NotifyRouteDisposed();
        }
    }
}
