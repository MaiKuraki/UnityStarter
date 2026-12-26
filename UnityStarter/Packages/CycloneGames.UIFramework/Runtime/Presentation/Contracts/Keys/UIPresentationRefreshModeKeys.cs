namespace CycloneGames.UIFramework.Presentation
{
    public static class UIPresentationRefreshModeKeys
    {
        public static readonly UIPresentationKey Continuous =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.refresh-mode.continuous");
        public static readonly UIPresentationKey DirtyFrame =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.refresh-mode.dirty-frame");
        public static readonly UIPresentationKey FrameLimited =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.refresh-mode.frame-limited");
        public static readonly UIPresentationKey Manual =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.refresh-mode.manual");

    }
}
