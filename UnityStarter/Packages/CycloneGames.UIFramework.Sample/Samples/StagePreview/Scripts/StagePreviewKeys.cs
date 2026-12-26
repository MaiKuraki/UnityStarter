using CycloneGames.UIFramework.Presentation;

namespace CycloneGames.UIFramework.Samples.StagePreview
{
    public static class StagePreviewKeys
    {
        public static readonly UIPresentationKey StagePreviewBackend =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.backend.stage-preview");
        public static readonly UIPresentationKey StagePreviewCapability =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.capability.stage-preview");
        public static readonly UIPresentationKey SpinControl =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.capability.spin-control");
        public static readonly UIPresentationKey StageContent =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.content.stage-visual");
        public static readonly UIPresentationKey StageMaterial =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.resource.stage-material");
        public static readonly UIPresentationKey SpinSpeed =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.parameter.spin-speed-degrees");
        public static readonly UIPresentationKey BackgroundColor =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.parameter.background-color");
        public static readonly UIPresentationKey FieldOfView =
            UIPresentationKey.Create(
                "cyclone-games.ui.sample.parameter.field-of-view");
    }
}
