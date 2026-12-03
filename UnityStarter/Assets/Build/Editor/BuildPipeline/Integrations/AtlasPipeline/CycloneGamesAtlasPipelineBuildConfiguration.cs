using UnityEngine;

namespace Build.Pipeline.Editor.Integrations.AtlasPipeline
{
    [AtlasPipelineProviderAuthoring(
        CycloneGamesAtlasPipelineProviderIds.CycloneGames,
        "CycloneGames Atlas Pipeline",
        Description = "Prepare SpriteAtlas content with the CycloneGames Atlas Pipeline editor package.",
        RequiredEditorTypeNames = new[]
        {
            "CycloneGames.AtlasPipeline.AtlasPipeline"
        },
        Order = 100)]
    [BuildConfigurationAuthoring(
        BuildConfigurationRole.StepConfiguration,
        OwnerStepTypeId = BuildStepTypeIds.AtlasPipeline,
        Purpose = "Controls validation and generation for the CycloneGames Atlas provider.",
        ParameterSource = "Atlas rules, packing settings, Manifest Path, and Default Rule Folder are owned by the project's AtlasPipelineSettings asset.",
        WiringHint = "Assign this asset to an 'atlas-pipeline' invocation. Add that invocation as a dependency of asset-content or Player when the corresponding build consumes Atlas output.")]
    [CreateAssetMenu(
        menuName = "CycloneGames/Build/Atlas/CycloneGames Atlas Pipeline",
        fileName = "CycloneGamesAtlasPipelineBuildConfiguration")]
    public sealed class CycloneGamesAtlasPipelineBuildConfiguration :
        AtlasPipelineBuildConfiguration
    {
        public override string ProviderId =>
            CycloneGamesAtlasPipelineProviderIds.CycloneGames;
    }
}
