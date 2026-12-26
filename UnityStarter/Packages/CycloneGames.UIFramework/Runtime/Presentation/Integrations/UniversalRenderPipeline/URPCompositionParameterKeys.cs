using System;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    public static class URPCompositionParameterKeys
    {
        public static readonly UIPresentationKey OutputFormat =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.output-format");
        public static readonly UIPresentationKey AspectPolicy =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.aspect-policy");
        public static readonly UIPresentationKey BloomIntensity =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.bloom-intensity");
        public static readonly UIPresentationKey BloomThreshold =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.bloom-threshold");
        public static readonly UIPresentationKey BloomScatter =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.bloom-scatter");
        public static readonly UIPresentationKey PostExposure =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.post-exposure");
        public static readonly UIPresentationKey Contrast =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.contrast");
        public static readonly UIPresentationKey Saturation =
            UIPresentationKey.Create(
                "cyclone-games.ui.presentation.parameter.saturation");

    }
}
