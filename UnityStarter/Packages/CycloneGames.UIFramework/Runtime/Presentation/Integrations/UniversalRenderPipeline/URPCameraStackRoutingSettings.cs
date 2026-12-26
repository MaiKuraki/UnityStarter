using System;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public readonly struct URPCameraStackRoutingSettings
    {
        public URPCameraStackRoutingSettings(
            float canvasPlaneDistance,
            int cullingMask,
            bool renderPostProcessing,
            bool clearDepth)
        {
            CanvasPlaneDistance = canvasPlaneDistance;
            CullingMask = cullingMask;
            RenderPostProcessing = renderPostProcessing;
            ClearDepth = clearDepth;
        }

        public float CanvasPlaneDistance { get; }

        public int CullingMask { get; }

        public bool RenderPostProcessing { get; }

        public bool ClearDepth { get; }

        public static URPCameraStackRoutingSettings CreateDefault()
        {
            return new URPCameraStackRoutingSettings(
                1f,
                -1,
                false,
                true);
        }

        public bool TryValidate(out string error)
        {
            if (!IsFinite(CanvasPlaneDistance)
                || CanvasPlaneDistance < 0.1f
                || CanvasPlaneDistance > 1000f)
            {
                error = "Camera stack canvas plane distance must be between 0.1 and 1000.";
                return false;
            }

            if (CullingMask == 0)
            {
                error = "Camera stack culling mask must include at least one layer.";
                return false;
            }

            error = null;
            return true;
        }

        public UIPresentationParameterSet ToParameters()
        {
            return UIPresentationParameterSet.Create(
                new UIPresentationParameterEntry(
                    URPCameraStackRoutingKeys.CanvasPlaneDistance,
                    UIPresentationParameterValue.FromFloat(CanvasPlaneDistance)),
                new UIPresentationParameterEntry(
                    URPCameraStackRoutingKeys.CullingMask,
                    UIPresentationParameterValue.FromInt64(CullingMask)),
                new UIPresentationParameterEntry(
                    URPCameraStackRoutingKeys.RenderPostProcessing,
                    UIPresentationParameterValue.FromBoolean(RenderPostProcessing)),
                new UIPresentationParameterEntry(
                    URPCameraStackRoutingKeys.ClearDepth,
                    UIPresentationParameterValue.FromBoolean(ClearDepth)));
        }

        public static bool TryRead(
            UIPresentationParameterSet parameters,
            out URPCameraStackRoutingSettings settings)
        {
            settings = default;
            if (!parameters.TryGetFloat(
                    URPCameraStackRoutingKeys.CanvasPlaneDistance,
                    out float canvasPlaneDistance)
                || !parameters.TryGetInt64(
                    URPCameraStackRoutingKeys.CullingMask,
                    out long cullingMask)
                || !parameters.TryGetBoolean(
                    URPCameraStackRoutingKeys.RenderPostProcessing,
                    out bool renderPostProcessing)
                || !parameters.TryGetBoolean(
                    URPCameraStackRoutingKeys.ClearDepth,
                    out bool clearDepth))
            {
                return false;
            }

            if (cullingMask < int.MinValue || cullingMask > int.MaxValue)
            {
                return false;
            }

            var candidate = new URPCameraStackRoutingSettings(
                canvasPlaneDistance,
                (int)cullingMask,
                renderPostProcessing,
                clearDepth);
            if (!candidate.TryValidate(out _))
            {
                return false;
            }

            settings = candidate;
            return true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
