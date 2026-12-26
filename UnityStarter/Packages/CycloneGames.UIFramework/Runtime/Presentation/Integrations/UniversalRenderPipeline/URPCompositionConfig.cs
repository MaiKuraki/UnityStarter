using CycloneGames.UIFramework.Presentation.Composition;
using UnityEngine;

namespace CycloneGames.UIFramework.Presentation.UniversalRenderPipeline
{
    [CreateAssetMenu(
        menuName = "CycloneGames/UI/URP Presentation Composition Config",
        fileName = "URPCompositionConfig")]
    public class URPCompositionConfig
        : UIPresentationCompositionConfig
    {
        [SerializeField] private URPOutputFormat outputFormat =
            URPOutputFormat.LdrSrgb;
        [SerializeField] private URPAspectPolicy aspectPolicy =
            URPAspectPolicy.Fill;
        [SerializeField] private float bloomIntensity = 0.45f;
        [SerializeField] private float bloomThreshold = 1.0f;
        [SerializeField] private float bloomScatter = 0.55f;
        [SerializeField] private float postExposure = 0.15f;
        [SerializeField] private float contrast = 10f;
        [SerializeField] private float saturation = 25f;

        public URPOutputFormat OutputFormat => outputFormat;

        public URPAspectPolicy AspectPolicy => aspectPolicy;

        public URPCompositionSettings Settings =>
            new URPCompositionSettings(
                outputFormat,
                aspectPolicy,
                bloomIntensity,
                bloomThreshold,
                bloomScatter,
                postExposure,
                contrast,
                saturation);

        public override UIPresentationResult Validate()
        {
            UIPresentationResult baseResult = base.Validate();
            if (!baseResult.Succeeded)
            {
                return baseResult;
            }

            if (!Settings.TryValidate(out string error))
            {
                return UIPresentationResult.Fail(
                    UIPresentationErrorKeys.InvalidConfiguration,
                    error);
            }

            return UIPresentationResult.Success;
        }

        public override UIPresentationParameterSet CollectParameters()
        {
            return Settings.ToParameters();
        }
    }
}
