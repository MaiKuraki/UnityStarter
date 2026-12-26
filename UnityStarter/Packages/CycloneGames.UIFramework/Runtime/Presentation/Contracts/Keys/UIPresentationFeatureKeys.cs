namespace CycloneGames.UIFramework.Presentation
{
    public static class UIPresentationFeatureKeys
    {
        public static readonly UIPresentationKey FullScreenComposition =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.feature.fullscreen-composition");
        public static readonly UIPresentationKey SharedPostProcessing =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.feature.shared-post-processing");
        public static readonly UIPresentationKey DepthInterleaving =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.feature.depth-interleaving");
        public static readonly UIPresentationKey ScopedStyling =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.feature.scoped-styling");

    }
}
