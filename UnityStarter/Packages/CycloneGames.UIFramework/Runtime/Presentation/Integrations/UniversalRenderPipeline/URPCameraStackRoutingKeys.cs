namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public static class URPCameraStackRoutingKeys
    {
        public static readonly UIPresentationKey Backend =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.backend.urp-camera-stack-routing");

        public static readonly UIPresentationKey CanvasPlaneDistance =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.camera-stack.canvas-plane-distance");

        public static readonly UIPresentationKey CullingMask =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.camera-stack.culling-mask");

        public static readonly UIPresentationKey RenderPostProcessing =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.camera-stack.render-post-processing");

        public static readonly UIPresentationKey ClearDepth =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.camera-stack.clear-depth");
    }
}
