namespace CycloneGames.UIFramework.Presentation
{
    public static class UIPresentationCapabilityKeys
    {
        public static readonly UIPresentationKey ViewportIsolation =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.viewport-isolation");
        public static readonly UIPresentationKey TextureTierPooling =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.texture-tier-pooling");
        public static readonly UIPresentationKey RefreshContinuous =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.refresh-continuous");
        public static readonly UIPresentationKey RefreshDirtyFrame =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.refresh-dirty-frame");
        public static readonly UIPresentationKey RefreshFrameLimited =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.refresh-frame-limited");
        public static readonly UIPresentationKey InstanceBudget =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.instance-budget");
        public static readonly UIPresentationKey VisualMounting =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.visual-mounting");
        public static readonly UIPresentationKey VisualRotation =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.visual-rotation");
        public static readonly UIPresentationKey PointerForwarding =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.pointer-forwarding");
        public static readonly UIPresentationKey HostVisibilitySuppression =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.host-visibility-suppression");
        public static readonly UIPresentationKey PauseControl =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.pause-control");
        public static readonly UIPresentationKey FullScreenComposition =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.fullscreen-composition");
        public static readonly UIPresentationKey SharedPostProcessing =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.shared-post-processing");
        public static readonly UIPresentationKey DepthInterleaving =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.depth-interleaving");
        public static readonly UIPresentationKey ScopedStyling =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.scoped-styling");

        public static readonly UIPresentationKey CameraStackRouting =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.capability.camera-stack-routing");
    }
}
