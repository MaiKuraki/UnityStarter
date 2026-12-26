namespace CycloneGames.UIFramework.Presentation
{
    public static class UIPresentationErrorKeys
    {
        public static readonly UIPresentationKey InvalidRequest =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.invalid-request");
        public static readonly UIPresentationKey UnknownProfile =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.unknown-profile");
        public static readonly UIPresentationKey UnknownBackend =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.unknown-backend");
        public static readonly UIPresentationKey BackendAlreadyRegistered =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.backend-already-registered");
        public static readonly UIPresentationKey MissingRequiredCapability =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.missing-required-capability");
        public static readonly UIPresentationKey InvalidConfiguration =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.invalid-configuration");
        public static readonly UIPresentationKey InvalidKey =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.invalid-key");
        public static readonly UIPresentationKey BudgetRejected =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.budget-rejected");
        public static readonly UIPresentationKey ResourceUnavailable =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.resource-unavailable");
        public static readonly UIPresentationKey Disposed =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.disposed");
        public static readonly UIPresentationKey ThreadViolation =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.thread-violation");
        public static readonly UIPresentationKey Cancelled =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.cancelled");
        public static readonly UIPresentationKey Unsupported =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.unsupported");
        public static readonly UIPresentationKey InvalidState =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.error.invalid-state");

    }
}
